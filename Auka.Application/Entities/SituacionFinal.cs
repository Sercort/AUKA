namespace Auka.Application.Entities;

/// <summary>Resultado de fin de año que registra el director/a (Decreto 67, arts. 10 y 11).</summary>
public enum ResultadoFinal
{
    Promovido = 0,                 // pasa de curso
    Repite = 1,                    // repite (decisión del director/a con su equipo, art. 11)
    PromovidoConAutorizacion = 2   // pasa con autorización (asistencia bajo el mínimo, art. 10)
}

/// <summary>
/// Reglas de promoción del colegio. Si no existe la fila, se usan las del Decreto 67/2018.
/// Si el colegio las cambia, lo hace bajo su responsabilidad: queda en el historial y se avisa a AUKA.
/// </summary>
public class ReglasPromocion
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public decimal NotaMinima { get; set; } = 4.0m;
    public decimal PromedioUnaReprobada { get; set; } = 4.5m;
    public decimal PromedioDosReprobadas { get; set; } = 5.0m;
    public decimal AsistenciaMinima { get; set; } = 85m;
    // Por defecto AUKA NO redondea (el decreto dice "igual o superior al 85%")
    public bool RedondearAsistencia { get; set; }
    // Asignaturas que no inciden en la promoción, separadas por ";" (ej: Religión)
    public string? NoInciden { get; set; } = "Religión";
    // Período escolar adoptado (Decreto 67, art. 18 a): "Semestral" (2 períodos) o "Trimestral" (3)
    public string Regimen { get; set; } = "Semestral";
    public DateOnly? FinPeriodo1 { get; set; }
    public DateOnly? FinPeriodo2 { get; set; }
    // Cuándo se avisa a la familia que el alumno/a está en riesgo: "Cierre" (al cerrar cada período) o "Inmediato"
    public string AvisoFamilia { get; set; } = "Cierre";
    public int? ModificadoPorId { get; set; }
    public DateTime? ModificadoUtc { get; set; }
}

/// <summary>Cierre de un período (semestre o trimestre) de un curso: queda la foto y salen los avisos de riesgo.</summary>
public class CierrePeriodo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public int Anio { get; set; }
    public int Periodo { get; set; }               // 1, 2 o 3
    public int Alumnos { get; set; }
    public int EnRiesgo { get; set; }
    public int CerradoPorId { get; set; }
    public DateTime CerradoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Situación final de un alumno/a en riesgo de repitencia: informe de la UTP, decisión del director/a
/// y plan de acompañamiento (Decreto 67, arts. 10, 11 y 12). Los que cumplen pasan solos y no necesitan fila.
/// </summary>
public class SituacionFinal
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public Estudiante? Estudiante { get; set; }
    public int CursoId { get; set; }
    public int Anio { get; set; }

    // Foto de los números al momento del informe
    public decimal? Asistencia { get; set; }
    public decimal? PromedioGeneral { get; set; }
    public string? Reprobadas { get; set; }

    // Paso 2: informe de la UTP con el profesor/a jefe y los profesionales (art. 11)
    public string? Informe { get; set; }
    public string? VisionFamilia { get; set; }      // la visión del alumno/a y su apoderado/a
    public int? InformePorId { get; set; }
    public DateTime? InformeUtc { get; set; }

    // Decisión del director/a
    public ResultadoFinal? Resultado { get; set; }
    public string? Motivo { get; set; }
    public DateOnly? ConsultaConsejo { get; set; }  // fecha en que se consultó al Consejo de Profesores
    public string? OficioProvincial { get; set; }   // caso no previsto: lo resuelve el Depto. Provincial
    public int? DecididoPorId { get; set; }
    public DateTime? DecididoUtc { get; set; }

    // Paso 3: plan de acompañamiento (art. 12)
    public string? PlanAcompanamiento { get; set; }
    public DateTime? PlanUtc { get; set; }
}
