using System.Text.RegularExpressions;

namespace ProyectoFinal.Services;

public static class ValidadorDocumentoIdentidad
{
    public static string? Normalizar(string? numero) => numero?.Trim();

    public static bool EsNumeroDeLongitud(string? numero, int longitud) =>
        numero is not null && Regex.IsMatch(numero, $@"^[0-9]{{{longitud}}}$", RegexOptions.CultureInvariant);
}
