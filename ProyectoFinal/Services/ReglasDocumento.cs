namespace ProyectoFinal.Services;

// CR-03 (OCP): cada tipo de documento es una estrategia. Para soportar un tipo nuevo
// se agrega una clase y se registra en Program.cs, sin tocar IdentificacionService.
public interface IReglaDocumento
{
    string Codigo { get; }
    int Longitud { get; }
    string MensajeError { get; }
    string MensajeProveedor { get; }
    bool EsValido(string? numero);
}

public abstract class ReglaDocumentoNumerica : IReglaDocumento
{
    public abstract string Codigo { get; }
    public abstract int Longitud { get; }
    public abstract string MensajeError { get; }
    public virtual string MensajeProveedor => $"Ingresa un documento de {Longitud} dígitos.";
    public bool EsValido(string? numero) => ValidadorDocumentoIdentidad.EsNumeroDeLongitud(numero, Longitud);
}

public sealed class ReglaDni : ReglaDocumentoNumerica
{
    public override string Codigo => "1";
    public override int Longitud => 8;
    public override string MensajeError => "Ingresa un DNI de 8 dígitos.";
}

public sealed class ReglaRuc : ReglaDocumentoNumerica
{
    public override string Codigo => "6";
    public override int Longitud => 11;
    public override string MensajeError => "Ingresa un RUC de 11 dígitos.";
    public override string MensajeProveedor => MensajeError;
}
