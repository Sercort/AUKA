namespace Auka.Application.Entities;

/// <summary>
/// Calendario escolar de una región para un año, tal como lo publica el Mineduc (Seremi de Educación).
/// Lo carga una vez al año el dueño de la plataforma y les llega a todos los colegios de esa región.
/// No tiene ColegioId: es común a todos (no lo filtra el multitenant).
/// </summary>
public class CalendarioRegional
{
    public int Id { get; set; }
    public string Region { get; set; } = string.Empty;
    public int Anio { get; set; }
    public DateOnly? IngresoProfesores { get; set; }
    public DateOnly? InicioClases { get; set; }
    public DateOnly? FinPrimerSemestre { get; set; }
    public DateOnly? InicioVacacionesInvierno { get; set; }
    public DateOnly? FinVacacionesInvierno { get; set; }
    public DateOnly? FinClases { get; set; }
    // Resolución oficial en PDF (se guarda fuera de wwwroot y se descarga solo con sesión iniciada)
    public string? PdfArchivo { get; set; }
    public DateTime ActualizadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Configuración general de AUKA (una sola fila), que fija el dueño de la plataforma.
/// Por ahora: el aniversario de AUKA (cuándo se creó) y cuántos días dura su celebración; lo ven todos.
/// </summary>
public class ConfigPlataforma
{
    public int Id { get; set; }
    public DateOnly? AniversarioAuka { get; set; }
    public int DiasAniversarioAuka { get; set; } = 7;
}

/// <summary>Fecha propia del colegio u organización: aniversario, acto, jornada, reunión general, cambio de actividades...</summary>
public class FechaColegio
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public DateOnly Fecha { get; set; }
    public DateOnly? FechaFin { get; set; }          // si dura varios días
    public string Titulo { get; set; } = string.Empty;
    public string Tipo { get; set; } = "Actividad";   // Actividad | Acto | Jornada | Sin clases | Reunión
    public bool SoloPersonal { get; set; }            // true: no lo ven apoderados, alumnos ni pacientes
    public int CreadoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Historial de acuerdos sobre el horario de una persona: quién dijo qué y cuándo
/// ("de acuerdo", "no de acuerdo", "aprobado por UTP"), con su comentario y las horas de ese momento.
/// </summary>
public class RegistroHorario
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int UsuarioId { get; set; }                // de quién es el horario
    public int AutorId { get; set; }                  // quién dejó el registro
    public string Accion { get; set; } = string.Empty;
    public string? Comentario { get; set; }
    public int? HorasClase { get; set; }
    public int? HorasContrato { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}
