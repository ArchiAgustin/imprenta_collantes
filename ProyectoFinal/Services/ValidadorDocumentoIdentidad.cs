using System.Text.RegularExpressions;

namespace ProyectoFinal.Services;

public static class ValidadorDocumentoIdentidad
{
    public static string? Normalizar(string? numero) => numero?.Trim();

    // Regla única de longitud por código SUNAT: DNI (1) = 8, CE (4) = 9, RUC (6) = 11.
    public static int Longitud(string codigo) => codigo switch { "1" => 8, "4" => 9, _ => 11 };

    public static bool EsValido(string? numero, string codigo) =>
        numero is not null && Regex.IsMatch(numero, $@"^[0-9]{{{Longitud(codigo)}}}$", RegexOptions.CultureInvariant);
}
