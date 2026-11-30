namespace ProyectoFinal.Services;

// CR-04: carné de extranjería (código 4 del catálogo 06 de SUNAT). Es una estrategia nueva:
// basta con registrarla en Program.cs, sin modificar IdentificacionService, ReglaDni ni ReglaRuc.
// Formato: 9 dígitos, el número que emite Migraciones y la longitud que el sistema ya usaba para proveedores.
public sealed class ReglaCarneExtranjeria : ReglaDocumentoNumerica
{
    public override string Codigo => "4";
    public override int Longitud => 9;
    public override string MensajeError => "Ingresa un carné de extranjería de 9 dígitos.";
}
