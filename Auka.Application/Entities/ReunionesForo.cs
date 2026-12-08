namespace Auka.Application.Entities;

public enum EstadoReunion { Programada = 0, Realizada = 1, Cancelada = 2 }

/// <summary>
/// Reunión de apoderados/as de un curso. La agenda el profesor/a jefe (o la UTP o dirección).
/// Los apoderados/as responden si asistirán; el día de la reunión se pasa lista por familia y se escribe el acta,
/// que ven los apoderados/as de ese curso.
/// </summary>
public class ReunionApoderados
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public string Titulo { get; set; } = "Reunión de apoderados";
    public DateTime FechaHoraUtc { get; set; }
    public string? Lugar { get; set; }
    public string? EnlaceEnLinea { get; set; }
    public string? Temas { get; set; }
    public EstadoReunion Estado { get; set; } = EstadoReunion.Programada;
    public string? Acta { get; set; }
    public DateTime? ActaUtc { get; set; }
    public bool RecordatorioEnviado { get; set; }
    public int CreadoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Respuesta y asistencia de cada familia (una fila por alumno/a del curso).</summary>
public class AsistenciaReunion
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int ReunionId { get; set; }
    public int EstudianteId { get; set; }
    public string? Respuesta { get; set; }        // Asistire | NoPodre
    public string? Motivo { get; set; }
    public int? RespondioId { get; set; }
    public DateTime? RespondioUtc { get; set; }
    public bool? Asistio { get; set; }             // lo marca quien pasa lista
    public string? Quien { get; set; }             // Titular | Suplente | Otro adulto
}

/// <summary>
/// Foro del curso (AsignaturaId null) o de una asignatura. Solo texto, sin mensajes privados entre alumnos/as.
/// Se cierra durante las horas de clase del curso y de noche (21:00 a 07:00). Lo modera el profesor/a.
/// </summary>
public class ForoTema
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public int? AsignaturaId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
    public int AutorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public DateTime UltimaActividadUtc { get; set; } = DateTime.UtcNow;
    public bool Oculto { get; set; }
    public int? OcultoPorId { get; set; }
    public bool Fijado { get; set; }
}

public class ForoMensaje
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int TemaId { get; set; }
    public string Texto { get; set; } = string.Empty;
    public int AutorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public bool Oculto { get; set; }
    public int? OcultoPorId { get; set; }
    public DateTime? OcultoUtc { get; set; }
}

/// <summary>Reporte de un tema o mensaje del foro: llega a Convivencia y al profesor/a jefe.</summary>
public class ForoReporte
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int TemaId { get; set; }
    public int? MensajeId { get; set; }
    public int ReportadoPorId { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public bool Resuelto { get; set; }
    public int? ResueltoPorId { get; set; }
    public DateTime? ResueltoUtc { get; set; }
}
