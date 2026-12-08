namespace Auka.Application.Entities;

/// <summary>
/// Historial de importaciones y exportaciones de datos (quién, qué, cuándo, cuántos y para qué).
/// Lo ve la dirección y el administrador/a; cada persona ve sus propios movimientos ("Mis descargas").
/// Ley 19.628 / 21.719: trazabilidad y registro de actividades sobre datos personales.
/// </summary>
public class MovimientoDatos
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int UsuarioId { get; set; }
    public string Accion { get; set; } = "Exportación";   // Importación, Exportación
    public string Que { get; set; } = string.Empty;       // "Notas", "Alumnos/as y apoderados/as"…
    public string? Alcance { get; set; }                  // "Todo el colegio", "3° Medio C", "Marzo 2026"
    public int Registros { get; set; }
    public int ConError { get; set; }
    public string? Motivo { get; set; }
    public string? Archivo { get; set; }
    public string? Detalle { get; set; }                  // errores de la importación o resultado
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}
