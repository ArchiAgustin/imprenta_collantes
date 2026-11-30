using Microsoft.EntityFrameworkCore;
using ProyectoFinal.Data;
using ProyectoFinal.Models;

namespace ProyectoFinal.Services;

public sealed class IdentificacionService(ApplicationDbContext db, IEnumerable<IReglaDocumento> reglas) : IUbigeoConsultaService
{
    // La regla se elige por código desde las estrategias registradas (sin switch).
    private readonly Dictionary<string, IReglaDocumento> _reglas = reglas.ToDictionary(regla => regla.Codigo);
    private List<string> CodigosPermitidos => _reglas.Keys.ToList();

    public async Task<IReadOnlyList<UbigeoHijo>?> HijosAsync(string parent)
    {
        if (!await db.Ubigeos.AnyAsync(item => item.Codigo == parent)) return null;
        return await db.Ubigeos.AsNoTracking().Where(item => item.Parent == parent)
            .OrderBy(item => item.Descripcion)
            .Select(item => new UbigeoHijo(item.Codigo, item.Descripcion)).ToListAsync();
    }
    public async Task<(DocumentoIdentidadTipo? Tipo, string? Numero)> ValidarClienteAsync(Cliente cliente, int? excluirId, Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary errors)
    {
        cliente.Nombre = cliente.Nombre?.Trim();
        cliente.Correo = string.IsNullOrWhiteSpace(cliente.Correo) ? null : cliente.Correo.Trim();
        cliente.Telefono = string.IsNullOrWhiteSpace(cliente.Telefono) ? null : cliente.Telefono.Trim();
        cliente.Direccion = cliente.Direccion?.Trim();
        cliente.NumeroDocumento = ValidadorDocumentoIdentidad.Normalizar(cliente.NumeroDocumento);
        cliente.UbigeoCodigo = string.IsNullOrWhiteSpace(cliente.UbigeoCodigo) ? null : cliente.UbigeoCodigo.Trim();

        if (string.IsNullOrWhiteSpace(cliente.Nombre))
            errors.AddModelError(nameof(cliente.Nombre), "Ingresa el nombre o la razón social.");
        var tipo = await BuscarTipoPermitidoAsync(cliente.IdDocumentoIdentidadTipo);
        if (tipo is null)
            errors.AddModelError(nameof(cliente.IdDocumentoIdentidadTipo), "Selecciona DNI o RUC.");
        else
        {
            var regla = _reglas[tipo.Codigo];
            await ValidarNumeroDocumentoAsync(cliente.NumeroDocumento, regla,
                () => db.Cliente.AnyAsync(item => item.IdDocumentoIdentidadTipo == tipo.IdDocumentoIdentidadTipo
                    && item.NumeroDocumento == cliente.NumeroDocumento && item.IdCliente != excluirId),
                regla.MensajeError, "Ya existe un cliente con este documento.", errors);
        }

        if (tipo?.Codigo == "6" && string.IsNullOrWhiteSpace(cliente.Direccion))
            errors.AddModelError(nameof(cliente.Direccion), "La dirección es obligatoria para clientes con RUC.");
        await ValidarUbigeoAsync(cliente.UbigeoCodigo, tipo?.Codigo == "6", errors);
        return (tipo, cliente.NumeroDocumento);
    }

    public async Task ValidarProveedorAsync(Proveedor proveedor, int? excluirId, Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary errors)
    {
        proveedor.Nombre = proveedor.Nombre?.Trim();
        proveedor.Direccion = proveedor.Direccion?.Trim();
        proveedor.NumeroDocumento = ValidadorDocumentoIdentidad.Normalizar(proveedor.NumeroDocumento);
        proveedor.Ruc = ValidadorDocumentoIdentidad.Normalizar(proveedor.Ruc);
        proveedor.UbigeoCodigo = string.IsNullOrWhiteSpace(proveedor.UbigeoCodigo) ? null : proveedor.UbigeoCodigo.Trim();
        if (string.IsNullOrWhiteSpace(proveedor.Nombre))
            errors.AddModelError(nameof(proveedor.Nombre), "Ingresa el nombre del proveedor.");
        // Accept legacy posts/integrations that still submit only Ruc.
        if (proveedor.IdDocumentoIdentidadTipo is null && !string.IsNullOrWhiteSpace(proveedor.Ruc))
        {
            proveedor.NumeroDocumento = proveedor.Ruc;
            proveedor.IdDocumentoIdentidadTipo = await db.DocumentoIdentidadTipos.AsNoTracking()
                .Where(item => item.Codigo == "6" && item.Estado && !item.Eliminado)
                .Select(item => (int?)item.IdDocumentoIdentidadTipo).FirstOrDefaultAsync();
        }
        var tipo = await BuscarTipoPermitidoAsync(proveedor.IdDocumentoIdentidadTipo);
        if (tipo is null)
            errors.AddModelError(nameof(proveedor.NumeroDocumento), "Selecciona un tipo de documento e ingresa un RUC de 11 dígitos.");
        else
        {
            var regla = _reglas[tipo.Codigo];
            await ValidarNumeroDocumentoAsync(proveedor.NumeroDocumento, regla,
                () => db.Proveedor.AnyAsync(item => item.IdDocumentoIdentidadTipo == tipo.IdDocumentoIdentidadTipo
                    && item.NumeroDocumento == proveedor.NumeroDocumento && item.IdProveedor != excluirId),
                regla.MensajeProveedor, "Ya existe un proveedor con este documento.", errors);
            proveedor.Ruc = tipo.Codigo == "6" ? proveedor.NumeroDocumento : null;
        }
        if (string.IsNullOrWhiteSpace(proveedor.Direccion))
            errors.AddModelError(nameof(proveedor.Direccion), "Ingresa la dirección del proveedor.");
        await ValidarUbigeoAsync(proveedor.UbigeoCodigo, true, errors);
    }

    // Regla común (DRY) para cliente y proveedor: primero el formato y, solo si es válido, el duplicado.
    private static async Task ValidarNumeroDocumentoAsync(string? numero, IReglaDocumento regla, Func<Task<bool>> existeDuplicado,
        string mensajeFormato, string mensajeDuplicado, Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary errors)
    {
        if (!regla.EsValido(numero))
            errors.AddModelError(nameof(Cliente.NumeroDocumento), mensajeFormato);
        else if (await existeDuplicado())
            errors.AddModelError(nameof(Cliente.NumeroDocumento), mensajeDuplicado);
    }

    private async Task ValidarUbigeoAsync(string? codigo, bool obligatorio, Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary errors)
    {
        if (codigo is null)
        {
            if (obligatorio) errors.AddModelError("UbigeoCodigo", "Selecciona departamento, provincia y distrito.");
            return;
        }
        var item = await db.Ubigeos.AsNoTracking().FirstOrDefaultAsync(location => location.Codigo == codigo);
        if (item is null || item.IdParent is null or 0
            || !await db.Ubigeos.AnyAsync(parent => parent.IdUbigeo == item.IdParent && parent.IdParent != null && parent.IdParent != 0))
            errors.AddModelError("UbigeoCodigo", "Selecciona un distrito válido del catálogo.");
    }

    private Task<DocumentoIdentidadTipo?> BuscarTipoPermitidoAsync(int? idTipo)
    {
        var codigos = CodigosPermitidos;
        return db.DocumentoIdentidadTipos.AsNoTracking()
            .FirstOrDefaultAsync(item => item.IdDocumentoIdentidadTipo == idTipo
                && item.Estado && !item.Eliminado && codigos.Contains(item.Codigo));
    }

    public async Task<CatalogosIdentificacion> CargarCatalogosAsync(string? codigo)
    {
        var codigos = CodigosPermitidos;
        var tipos = await db.DocumentoIdentidadTipos.AsNoTracking()
            .Where(item => item.Estado && !item.Eliminado && codigos.Contains(item.Codigo))
            .OrderBy(item => item.Codigo).ToListAsync();

        var seleccionado = codigo is null ? null : await db.Ubigeos.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Codigo == codigo);
        var provincia = seleccionado is null ? null : await db.Ubigeos.AsNoTracking()
            .FirstOrDefaultAsync(item => item.IdUbigeo == seleccionado.IdParent);
        var departamento = provincia is null ? null : await db.Ubigeos.AsNoTracking()
            .FirstOrDefaultAsync(item => item.IdUbigeo == provincia.IdParent);
        var departamentos = await db.Ubigeos.AsNoTracking()
            .Where(item => item.IdParent == 0).OrderBy(item => item.Descripcion).ToListAsync();
        var provincias = departamento is null ? new List<Ubigeo>() : await db.Ubigeos.AsNoTracking()
            .Where(item => item.IdParent == departamento.IdUbigeo).OrderBy(item => item.Descripcion).ToListAsync();
        var distritos = provincia is null ? new List<Ubigeo>() : await db.Ubigeos.AsNoTracking()
            .Where(item => item.IdParent == provincia.IdUbigeo).OrderBy(item => item.Descripcion).ToListAsync();
        return new CatalogosIdentificacion(tipos, departamentos, provincias, distritos,
            departamento?.Codigo, provincia?.Codigo, seleccionado?.Codigo);
    }
}
