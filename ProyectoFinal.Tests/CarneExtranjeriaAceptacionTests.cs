using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ProyectoFinal.Data;
using ProyectoFinal.Models;
using ProyectoFinal.Services;
using Xunit;

namespace ProyectoFinal.Tests;

// CR-04: aceptación del carné de extranjería (CE, código 4, 9 dígitos).
public sealed class CarneExtranjeriaAceptacionTests
{
    private static IReadOnlyList<IReglaDocumento> ReglasConCe { get; } = [new ReglaDni(), new ReglaRuc(), new ReglaCarneExtranjeria()];

    [Fact]
    public async Task CeDeNueveDigitosEsValido()
    {
        using var db = PrepararBase();
        var errors = new ModelStateDictionary();

        var (tipo, numero) = await new IdentificacionService(db, ReglasConCe).ValidarClienteAsync(
            new Cliente { Nombre = "Cliente extranjero", IdDocumentoIdentidadTipo = 4, NumeroDocumento = " 001234567 " }, null, errors);

        Assert.True(errors.IsValid);
        Assert.Equal("4", tipo?.Codigo);
        Assert.Equal("001234567", numero);
    }

    [Theory]
    [InlineData("12345678")]
    [InlineData("1234567890")]
    [InlineData("00123456A")]
    public async Task CeConFormatoIncorrectoMuestraSuMensaje(string numero)
    {
        using var db = PrepararBase();
        var errors = new ModelStateDictionary();

        await new IdentificacionService(db, ReglasConCe).ValidarClienteAsync(
            new Cliente { Nombre = "Cliente extranjero", IdDocumentoIdentidadTipo = 4, NumeroDocumento = numero }, null, errors);

        Assert.Equal("Ingresa un carné de extranjería de 9 dígitos.", errors[nameof(Cliente.NumeroDocumento)]!.Errors[0].ErrorMessage);
    }

    [Fact]
    public async Task ProveedorConCeConservaSuMensajeAnterior()
    {
        using var db = PrepararBase();
        var errors = new ModelStateDictionary();

        await new IdentificacionService(db, ReglasConCe).ValidarProveedorAsync(
            new Proveedor { Nombre = "Proveedor", IdDocumentoIdentidadTipo = 4, NumeroDocumento = "12345", Direccion = "Av. Uno", UbigeoCodigo = "150101" }, null, errors);

        Assert.Equal("Ingresa un documento de 9 dígitos.", errors[nameof(Proveedor.NumeroDocumento)]!.Errors[0].ErrorMessage);
    }

    [Fact]
    public async Task UsuarioRegistraUnClienteConCeDesdeElFormulario()
    {
        using var factory = CrearAplicacion();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using (var scope = factory.Services.CreateScope())
        {
            var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var usuario = new IdentityUser { UserName = "ce@example.test", Email = "ce@example.test" };
            Assert.True((await usuarios.CreateAsync(usuario, "TestPassword123!")).Succeeded);
            Assert.True((await usuarios.AddToRoleAsync(usuario, "Admin")).Succeeded);
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.DocumentoIdentidadTipos.AddRange(
                new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 2, Codigo = "1", Nombre = "Documento nacional de identidad", Abreviatura = "DNI", Estado = true, FechaCrea = DateTime.UtcNow },
                new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 5, Codigo = "4", Nombre = "Carné de extranjería", Abreviatura = "CE", Estado = true, FechaCrea = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var login = await client.GetStringAsync("/Identity/Account/Login");
        var loginResponse = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "ce@example.test",
            ["Input.Password"] = "TestPassword123!",
            ["__RequestVerificationToken"] = Token(login)
        }));
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);

        var formulario = await client.GetStringAsync("/Clientes/Create");
        Assert.Contains("data-codigo=\"4\"", formulario);
        var respuesta = await client.PostAsync("/Clientes/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Nombre"] = "Cliente extranjero",
            ["IdDocumentoIdentidadTipo"] = "5",
            ["NumeroDocumento"] = "001234567",
            ["__RequestVerificationToken"] = Token(formulario)
        }));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        using var verificacion = factory.Services.CreateScope();
        var guardado = verificacion.ServiceProvider.GetRequiredService<ApplicationDbContext>().Cliente.Single();
        Assert.Equal("001234567", guardado.NumeroDocumento);
        Assert.Equal(5, guardado.IdDocumentoIdentidadTipo);
        Assert.Null(guardado.Dni);
    }

    private static WebApplicationFactory<Program> CrearAplicacion()
    {
        var database = Guid.NewGuid().ToString();
        var keys = Path.Combine(Path.GetTempPath(), "ProyectoFinal.Tests.Keys", Environment.ProcessId.ToString());
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DataProtection:KeysPath", keys);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=Unused;TrustServerCertificate=True",
                ["DataProtection:KeysPath"] = keys,
                ["BootstrapAdmin:Email"] = "",
                ["BootstrapAdmin:Password"] = ""
            }));
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<KeyManagementOptions>(options => options.XmlEncryptor = null);
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(database));
            });
        });
    }

    private static string Token(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "El formulario debe tener token antifalsificación.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static ApplicationDbContext PrepararBase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new ApplicationDbContext(options);
        db.DocumentoIdentidadTipos.AddRange(
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 1, Codigo = "1", Nombre = "DNI", Estado = true },
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 4, Codigo = "4", Nombre = "Carné de extranjería", Estado = true },
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 6, Codigo = "6", Nombre = "RUC", Estado = true });
        db.Ubigeos.AddRange(
            new Ubigeo { IdUbigeo = 1, Codigo = "150000", Descripcion = "Lima", Parent = "000000", IdParent = 0 },
            new Ubigeo { IdUbigeo = 2, Codigo = "150100", Descripcion = "Lima", Parent = "150000", IdParent = 1 },
            new Ubigeo { IdUbigeo = 3, Codigo = "150101", Descripcion = "Lima", Parent = "150100", IdParent = 2 });
        db.SaveChanges();
        return db;
    }
}
