using ProyectoFinal.Models;

namespace ProyectoFinal.Services;

// CR-03 (IoC): el servicio devuelve datos tipados; el controlador decide cómo pasarlos a la vista.
public sealed record CatalogosIdentificacion(
    IReadOnlyList<DocumentoIdentidadTipo> TiposDocumento,
    IReadOnlyList<Ubigeo> Departamentos,
    IReadOnlyList<Ubigeo> Provincias,
    IReadOnlyList<Ubigeo> Distritos,
    string? DepartamentoSeleccionado,
    string? ProvinciaSeleccionada,
    string? DistritoSeleccionado)
{
    public const string ClaveVista = nameof(CatalogosIdentificacion);
}
