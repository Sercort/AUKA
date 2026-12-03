namespace Auka.Application.Entities;

public enum EstadoMejoraNota
{
    Pendiente = 0,
    Aprobada = 1,
    Rechazada = 2
}

/// <summary>
/// Nota mejorada por trabajo: el profesor/a de la asignatura la pide, la UTP la aprueba o la rechaza (con motivo).
/// Si se aprueba, cambia la nota y el historial de cambios guarda la anterior y la nueva.
/// El alumno/a y su apoderado/a ven solo la nota final (no se les avisa del cambio).
/// </summary>
public class SolicitudMejoraNota
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public int EstudianteId { get; set; }
    public int CalificacionId { get; set; }
    public string Asignatura { get; set; } = string.Empty;
    public string Evaluacion { get; set; } = string.Empty;
    public decimal NotaAnterior { get; set; }
    public decimal NotaNueva { get; set; }
    public string Trabajo { get; set; } = string.Empty;        // qué trabajo hizo el alumno/a
    public EstadoMejoraNota Estado { get; set; } = EstadoMejoraNota.Pendiente;
    public int SolicitadaPorId { get; set; }
    public DateTime SolicitadaUtc { get; set; } = DateTime.UtcNow;
    public int? RevisadaPorId { get; set; }
    public DateTime? RevisadaUtc { get; set; }
    public string? MotivoRechazo { get; set; }
}

/// <summary>
/// Leccionario: "¿Qué se vio hoy?" en una clase (curso + bloque + día). Lo escribe el profesor/a de esa clase
/// (o su reemplazo) antes, durante o después de la clase, sin tocar la asistencia. Lo ven el personal en el libro
/// de clases y los alumnos/as del curso desde el mismo día (lo programado para días futuros no se les muestra).
/// </summary>
public class RegistroLeccionario
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public int BloqueJornadaId { get; set; }
    public DateTime Fecha { get; set; }                         // día (mediodía UTC, igual que la asistencia)
    public string Asignatura { get; set; } = string.Empty;
    public int ProfesorId { get; set; }                         // quien lo escribió por última vez
    public string Contenido { get; set; } = string.Empty;       // qué se vio
    public string? Actividad { get; set; }                      // qué actividad se hizo
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ModificadoUtc { get; set; }
}
