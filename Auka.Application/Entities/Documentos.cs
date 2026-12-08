namespace Auka.Application.Entities;

/// <summary>
/// Certificado emitido por AUKA (por ahora, de alumno regular). Cada emisión tiene un código verificador al azar
/// que cualquiera puede revisar en /Verificar (como los certificados del Mineduc). Guarda una foto de los datos
/// del momento (nombre, curso, año) para que la verificación muestre lo mismo que dice el papel.
/// También es el historial de documentos descargados.
/// </summary>
public class DocumentoEmitido
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public string Tipo { get; set; } = "Certificado de alumno regular";
    public int EstudianteId { get; set; }
    public string Codigo { get; set; } = string.Empty;      // XXXX-XXXX-XXXX (sin letras que se confunden)
    public string NombreAlumno { get; set; } = string.Empty;
    public string RutAlumno { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public int Anio { get; set; }
    public DateTime EmitidoUtc { get; set; } = DateTime.UtcNow;
    public DateTime VenceUtc { get; set; }                  // 90 días, como los del Mineduc
    public int EmitidoPorId { get; set; }                   // quién lo descargó (alumno/a, apoderado/a o dirección)
    public int? FirmanteId { get; set; }                    // director/a que firmaba cuando se emitió (si cambia, los antiguos conservan su firma)
    public bool Anulado { get; set; }
}

public enum EstadoJustificativo { Pendiente = 0, Aprobado = 1, Rechazado = 2 }

/// <summary>
/// Justificativo que envía el apoderado/a por una ausencia o un atraso, con motivo y archivo opcional
/// (por ejemplo, un certificado médico: dato de salud, lo ven solo quien revisa, la administración y el profesor/a jefe).
/// Lo revisa la UTP o Inspectoría general (lo decide el administrador/a en Permisos).
/// Aprobado: el día queda "Justificado", que sigue contando como ausencia (Decreto 67).
/// </summary>
public class Justificativo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public string Tipo { get; set; } = "Ausencia";          // Ausencia | Atraso
    public DateTime Desde { get; set; }                     // mediodía UTC del día
    public DateTime Hasta { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public string? ArchivoRuta { get; set; }
    public string? ArchivoNombre { get; set; }
    public int EnviadoPorId { get; set; }
    public DateTime EnviadoUtc { get; set; } = DateTime.UtcNow;
    public EstadoJustificativo Estado { get; set; } = EstadoJustificativo.Pendiente;
    public int? RevisadoPorId { get; set; }
    public DateTime? RevisadoUtc { get; set; }
    public string? Respuesta { get; set; }                  // motivo del rechazo u observación
}
