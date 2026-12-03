namespace Auka.Application.Entities;

/// <summary>
/// Aula de la asignatura: el profesor/a ordena su asignatura en unidades (con sus semanas) y dentro de cada unidad
/// deja materiales, enlaces y tareas. Cada cosa queda Visible, Oculta o "Se publica el día X".
/// Ven: alumnos/as del curso (unidades, materiales, tareas); apoderados/as las tareas con su estado; la UTP todo en lectura.
/// </summary>
public class UnidadAula
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public int AsignaturaId { get; set; }
    public int Numero { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public DateTime? Desde { get; set; }          // semana de inicio (mediodía UTC)
    public DateTime? Hasta { get; set; }
    public string Visibilidad { get; set; } = "Visible";   // Visible | Oculto | Programado
    public DateTime? PublicarDesde { get; set; }  // si es Programado (mediodía UTC del día)
    public int CreadoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Material (archivo), enlace o tarea dentro de una unidad del aula.</summary>
public class RecursoAula
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int UnidadId { get; set; }
    public int CursoId { get; set; }
    public int AsignaturaId { get; set; }
    public string Tipo { get; set; } = "Material";   // Material | Enlace | Tarea
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string? Url { get; set; }
    public string? ArchivoRuta { get; set; }          // ruta interna en App_Data (nunca se publica)
    public string? ArchivoNombre { get; set; }
    public long ArchivoBytes { get; set; }
    public string Visibilidad { get; set; } = "Visible";
    public DateTime? PublicarDesde { get; set; }
    // Solo tareas
    public DateTime? FechaLimiteUtc { get; set; }
    public bool CierraSola { get; set; }              // el profesor/a decide si se cierra sola al llegar la hora
    public bool AceptaAtrasadas { get; set; }
    public int CreadoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Entrega de una tarea por un alumno/a (texto, archivo o ambos), con el comentario del profesor/a.</summary>
public class EntregaTarea
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int RecursoId { get; set; }
    public int EstudianteId { get; set; }
    public string? Texto { get; set; }
    public string? ArchivoRuta { get; set; }
    public string? ArchivoNombre { get; set; }
    public DateTime? EntregadaUtc { get; set; }
    public bool Atrasada { get; set; }
    public DateTime? PlazoEspecialUtc { get; set; }   // el profesor/a le reabrió la tarea a este alumno/a hasta esta hora
    public string? Comentario { get; set; }
    public int? RevisadaPorId { get; set; }
    public DateTime? RevisadaUtc { get; set; }
}

/// <summary>
/// Consulta al profesor/a: el alumno/a pregunta una duda de la clase y el profesor/a de la asignatura responde.
/// Si la marca "útil para el curso", la ve todo el curso sin el nombre de quien preguntó.
/// </summary>
public class ConsultaAula
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public int AsignaturaId { get; set; }
    public int EstudianteId { get; set; }
    public string Pregunta { get; set; } = string.Empty;
    public DateTime CreadaUtc { get; set; } = DateTime.UtcNow;
    public string? Respuesta { get; set; }
    public int? RespondidaPorId { get; set; }
    public DateTime? RespondidaUtc { get; set; }
    public bool UtilParaCurso { get; set; }
}

/// <summary>
/// Documentos del colegio para la comunidad (Decreto 67: el reglamento de evaluación se comunica al matricular):
/// reglamento de evaluación, reglamento interno, protocolos. Los ven todo el personal, alumnos/as y apoderados/as.
/// </summary>
public class DocumentoColegio
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Tipo { get; set; } = "Otro";        // Reglamento de evaluación | Reglamento interno | Protocolo | Otro
    public string ArchivoRuta { get; set; } = string.Empty;
    public string ArchivoNombre { get; set; } = string.Empty;
    public long ArchivoBytes { get; set; }
    public int SubidoPorId { get; set; }
    public DateTime SubidoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Cambio de fecha o porcentaje de una evaluación ya programada: queda el motivo y se avisa al alumno/a y al apoderado/a.</summary>
public class CambioEvaluacion
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EvaluacionId { get; set; }
    public DateTime FechaAnterior { get; set; }
    public DateTime FechaNueva { get; set; }
    public decimal PonderacionAnterior { get; set; }
    public decimal PonderacionNueva { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public int PorId { get; set; }
    public DateTime Utc { get; set; } = DateTime.UtcNow;
}
