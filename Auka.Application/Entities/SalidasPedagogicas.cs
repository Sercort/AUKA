namespace Auka.Application.Entities;

/// <summary>
/// Estado de una salida pedagógica. El profesor/a la crea (Borrador), la envía a UTP (EnRevision); UTP la aprueba
/// (Aprobada: recién ahí llega a los apoderados/as) o la devuelve con observaciones (Devuelta). También se puede cancelar.
/// </summary>
public enum EstadoSalida { Borrador = 0, EnRevision = 1, Aprobada = 2, Devuelta = 3, Cancelada = 4 }

/// <summary>Respuesta del apoderado/a a la salida pedagógica de su pupilo/a.</summary>
public enum RespuestaSalida { Pendiente = 0, Autoriza = 1, NoAutoriza = 2 }

/// <summary>
/// Salida pedagógica o actividad fuera del establecimiento (Circular Res. Ex. 482/2018 de la Superintendencia, vigente:
/// el reglamento interno fija la forma y plazo de la autorización escrita del apoderado/a; sin autorización el alumno/a
/// no participa y el colegio asegura la continuidad de su servicio educativo; los adultos acompañantes llevan credencial).
/// </summary>
public class SalidaPedagogica
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CreadaPorId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Asignatura { get; set; }
    public string Objetivo { get; set; } = string.Empty;
    public string Actividad { get; set; } = string.Empty;
    public string Lugar { get; set; } = string.Empty;
    public string? Direccion { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeSpan HoraSalida { get; set; }
    public TimeSpan HoraRegreso { get; set; }
    public string Transporte { get; set; } = string.Empty;
    public string? TransporteDetalle { get; set; }
    public string Acompanantes { get; set; } = string.Empty;
    public string? Costo { get; set; }
    public string? QueLlevar { get; set; }
    public string? ActividadQuienesQuedan { get; set; }
    public DateOnly PlazoRespuesta { get; set; }
    public EstadoSalida Estado { get; set; } = EstadoSalida.Borrador;
    public DateTime? EnviadaUtpUtc { get; set; }
    public int? RevisadaPorId { get; set; }
    public DateTime? RevisadaUtc { get; set; }
    public string? Observaciones { get; set; }
    public DateTime? RecordatorioUtc { get; set; }
    public DateTime CreadaUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Curso que participa en la salida.</summary>
public class SalidaPedagogicaCurso
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int SalidaId { get; set; }
    public int CursoId { get; set; }
}

/// <summary>Autorización del apoderado/a para un alumno/a (reemplaza el papel firmado; queda quién respondió y cuándo).</summary>
public class AutorizacionSalida
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int SalidaId { get; set; }
    public int EstudianteId { get; set; }
    public RespuestaSalida Respuesta { get; set; } = RespuestaSalida.Pendiente;
    public int? RespondidoPorId { get; set; }
    public DateTime? RespondidoUtc { get; set; }
    public string? Comentario { get; set; }
    /// <summary>Si la familia respondió en papel: foto o PDF del papel firmado, subido por el profesor/a.</summary>
    public string? PapelRuta { get; set; }
    public string? PapelNombre { get; set; }
    public int? PapelSubidoPorId { get; set; }
}

/// <summary>
/// El inspector/a de patio no cita: le avisa al inspector/a general con el motivo, y él o ella decide y cita.
/// </summary>
public class SolicitudCitacion
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public int SolicitadaPorId { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public DateTime Utc { get; set; } = DateTime.UtcNow;
    public DateTime? AtendidaUtc { get; set; }
    public int? AtendidaPorId { get; set; }
    /// <summary>"Citado" o "Sin citación" (con nota).</summary>
    public string? Resultado { get; set; }
}
