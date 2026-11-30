using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using ProyectoFinal.Data;
using ProyectoFinal.Models;
using ProyectoFinal.Services;
using Xunit;

namespace ProyectoFinal.Tests;

// Reglas que usa la aplicación (Program.cs) y que reciben las pruebas del servicio.
internal static class ReglasDePrueba
{
    public static IReadOnlyList<IReglaDocumento> DniYRuc { get; } = [new ReglaDni(), new ReglaRuc()];
}

// CR-03: estrategias por tipo de documento (OCP) inyectadas en IdentificacionService (IoC).
public sealed class ReglasDocumentoTests
{
    [Theory]
    [InlineData("12345678", true)]
    [InlineData("1234567", false)]
    [InlineData("1234567A", false)]
    public void ReglaDniAceptaSoloOchoDigitos(string numero, bool esperado) =>
        Assert.Equal(esperado, new ReglaDni().EsValido(numero));

    [Theory]
    [InlineData("20123456789", true)]
    [InlineData("2012345678", false)]
    [InlineData(null, false)]
    public void ReglaRucAceptaSoloOnceDigitos(string? numero, bool esperado) =>
        Assert.Equal(esperado, new ReglaRuc().EsValido(numero));

    [Fact]
    public async Task ServicioUsaLaReglaInyectadaSegunElCodigoDelTipo()
    {
        using var db = PrepararBase();
        var servicio = new IdentificacionService(db, [new ReglaDni(), new ReglaRuc(), new ReglaFalsa()]);
        var errors = new ModelStateDictionary();

        await servicio.ValidarClienteAsync(
            new Cliente { Nombre = "Cliente", IdDocumentoIdentidadTipo = 9, NumeroDocumento = "123" }, null, errors);

        Assert.Equal("Mensaje de la regla falsa.", errors[nameof(Cliente.NumeroDocumento)]!.Errors[0].ErrorMessage);
    }

    [Fact]
    public async Task TipoSinReglaRegistradaNoSeAceptaNiSeOfrece()
    {
        using var db = PrepararBase();
        var servicio = new IdentificacionService(db, ReglasDePrueba.DniYRuc);
        var errors = new ModelStateDictionary();

        await servicio.ValidarClienteAsync(
            new Cliente { Nombre = "Cliente", IdDocumentoIdentidadTipo = 9, NumeroDocumento = "12345" }, null, errors);
        var catalogos = await servicio.CargarCatalogosAsync(null);

        Assert.Equal("Selecciona DNI o RUC.", errors[nameof(Cliente.IdDocumentoIdentidadTipo)]!.Errors[0].ErrorMessage);
        Assert.Equal(["1", "6"], catalogos.TiposDocumento.Select(tipo => tipo.Codigo));
    }

    // Doble de prueba: un tipo de documento inventado que el servicio no conoce de antemano.
    private sealed class ReglaFalsa : IReglaDocumento
    {
        public string Codigo => "9";
        public int Longitud => 5;
        public string MensajeError => "Mensaje de la regla falsa.";
        public string MensajeProveedor => MensajeError;
        public bool EsValido(string? numero) => numero?.Length == Longitud;
    }

    private static ApplicationDbContext PrepararBase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new ApplicationDbContext(options);
        db.DocumentoIdentidadTipos.AddRange(
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 1, Codigo = "1", Nombre = "DNI", Estado = true },
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 6, Codigo = "6", Nombre = "RUC", Estado = true },
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 9, Codigo = "9", Nombre = "Falso", Estado = true });
        db.SaveChanges();
        return db;
    }
}
