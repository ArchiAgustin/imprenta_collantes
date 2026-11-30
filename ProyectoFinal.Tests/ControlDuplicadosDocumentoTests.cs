using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using ProyectoFinal.Data;
using ProyectoFinal.Models;
using ProyectoFinal.Services;
using Xunit;

namespace ProyectoFinal.Tests;

// CR-02: cliente y proveedor comparten la misma regla de formato y de duplicados.
public sealed class ControlDuplicadosDocumentoTests
{
    [Fact]
    public async Task ClienteConDocumentoRepetidoMuestraMensajeDeDuplicado()
    {
        using var db = PrepararBase();
        db.Cliente.Add(new Cliente { IdCliente = 10, Nombre = "Existente", IdDocumentoIdentidadTipo = 1, NumeroDocumento = "12345678" });
        db.SaveChanges();
        var errors = new ModelStateDictionary();

        await Servicio(db).ValidarClienteAsync(
            new Cliente { Nombre = "Nuevo", IdDocumentoIdentidadTipo = 1, NumeroDocumento = "12345678" }, null, errors);

        Assert.Equal("Ya existe un cliente con este documento.", errors[nameof(Cliente.NumeroDocumento)]!.Errors[0].ErrorMessage);
    }

    [Fact]
    public async Task ClienteEditadoConSuMismoDocumentoNoEsDuplicado()
    {
        using var db = PrepararBase();
        db.Cliente.Add(new Cliente { IdCliente = 10, Nombre = "Existente", IdDocumentoIdentidadTipo = 1, NumeroDocumento = "12345678" });
        db.SaveChanges();
        var errors = new ModelStateDictionary();

        await Servicio(db).ValidarClienteAsync(
            new Cliente { IdCliente = 10, Nombre = "Existente", IdDocumentoIdentidadTipo = 1, NumeroDocumento = "12345678" }, 10, errors);

        Assert.True(errors.IsValid);
    }

    [Fact]
    public async Task ProveedorConDocumentoRepetidoMuestraMensajeDeDuplicado()
    {
        using var db = PrepararBase();
        db.Proveedor.Add(new Proveedor { IdProveedor = 20, Nombre = "Existente", IdDocumentoIdentidadTipo = 6, NumeroDocumento = "20123456789", Direccion = "Av. Uno", UbigeoCodigo = "150101" });
        db.SaveChanges();
        var errors = new ModelStateDictionary();

        await Servicio(db).ValidarProveedorAsync(
            new Proveedor { Nombre = "Nuevo", IdDocumentoIdentidadTipo = 6, NumeroDocumento = "20123456789", Direccion = "Av. Dos", UbigeoCodigo = "150101" }, null, errors);

        Assert.Equal("Ya existe un proveedor con este documento.", errors[nameof(Proveedor.NumeroDocumento)]!.Errors[0].ErrorMessage);
    }

    private static IdentificacionService Servicio(ApplicationDbContext db) => new(db, ReglasDePrueba.DniYRuc);

    private static ApplicationDbContext PrepararBase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var db = new ApplicationDbContext(options);
        db.DocumentoIdentidadTipos.AddRange(
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 1, Codigo = "1", Nombre = "DNI", Estado = true },
            new DocumentoIdentidadTipo { IdDocumentoIdentidadTipo = 6, Codigo = "6", Nombre = "RUC", Estado = true });
        db.Ubigeos.AddRange(
            new Ubigeo { IdUbigeo = 1, Codigo = "150000", Descripcion = "Lima", Parent = "000000", IdParent = 0 },
            new Ubigeo { IdUbigeo = 2, Codigo = "150100", Descripcion = "Lima", Parent = "150000", IdParent = 1 },
            new Ubigeo { IdUbigeo = 3, Codigo = "150101", Descripcion = "Lima", Parent = "150100", IdParent = 2 });
        db.SaveChanges();
        return db;
    }
}
