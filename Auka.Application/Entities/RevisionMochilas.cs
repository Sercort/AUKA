namespace Auka.Application.Entities;

/// <summary>
/// Ley 21.827 (Escuelas Protegidas) y Res. Ex. 808/2026 de la Superintendencia de Educación: revisión de mochilas, bolsos y otros
/// efectos personales. Solo si el reglamento interno lo incorpora; nunca en educación parvularia; solo personal autorizado y capacitado;
/// sin revisión corporal ni de la ropa que usa el alumno/a.
/// </summary>
public enum CategoriaHallazgo { ArmaFuego = 0, ArmaBlanca = 1, Explosivo = 2, Municion = 3, Otro = 4 }

public enum ResultadoRevision { EnCurso = 0, SinHallazgo = 1, ConHallazgo = 2, Negativa = 3, DetenidaPorProfesional = 4 }

/// <summary>Qué pasó cuando el alumno/a se negó (IV.3): a) espera al apoderado/a, b) vuelve sin sus pertenencias (custodia sin abrir), c) el adulto las retira.</summary>
public enum CaminoNegativa { Pendiente = 0, EsperaApoderado = 1, CustodiaSinAbrir = 2, RetiroPorAdulto = 3 }

/// <summary>Personal expresamente autorizado por el reglamento interno, con su capacitación acreditada.</summary>
public class AutorizadoRevision
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int UsuarioId { get; set; }
    public string Cargo { get; set; } = string.Empty;
    public bool EquipoConvivencia { get; set; }
    public DateOnly? CapacitacionFecha { get; set; }
    public string? CapacitacionDetalle { get; set; }
    public bool Activo { get; set; } = true;
}

/// <summary>Revisión general (preventiva, aleatoria o universal) con criterios previos y no discriminatorios. Registro escrito de cada aplicación.</summary>
public class RevisionGeneral
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    public string Cursos { get; set; } = string.Empty;
    public string Criterio { get; set; } = string.Empty;
    public string Personal { get; set; } = string.Empty;
    public bool HuboHallazgos { get; set; }
    public string? Resultado { get; set; }
    public int RegistradoPorId { get; set; }
}

/// <summary>Revisión excepcional e individual: motivos fundados, 2 adultos (uno de convivencia), lugar privado, registro firmado y copia a la familia.</summary>
public class RevisionExcepcional
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public DateTime InicioUtc { get; set; } = DateTime.UtcNow;
    public DateTime? TerminoUtc { get; set; }
    public string Lugar { get; set; } = string.Empty;
    public string Motivos { get; set; } = string.Empty;
    public int Adulto1Id { get; set; }
    public int Adulto2Id { get; set; }

    // Alumno/a con discapacidad, NEE, TEA, neurodivergencia o sensibilidad sensorial acreditada
    public bool NeeAcreditada { get; set; }
    public string? ProfesionalApoyo { get; set; }
    public string? OposicionProfesional { get; set; }        // si se opone fundadamente, la revisión termina

    public ResultadoRevision Resultado { get; set; } = ResultadoRevision.EnCurso;
    public string? Descripcion { get; set; }

    // Avisos
    public DateTime? ApoderadoAvisadoUtc { get; set; }
    public string? DenunciaInstitucion { get; set; }          // Carabineros o PDI
    public DateTime? DenunciaUtc { get; set; }
    public string? DenunciaDetalle { get; set; }

    // Negativa
    public CaminoNegativa Camino { get; set; } = CaminoNegativa.Pendiente;
    public string? OtroAdulto { get; set; }                   // adulto que autorizó el apoderado/a: nombre, RUT y vínculo
    public DateTime? InformadoOlnUtc { get; set; }            // Oficina Local de la Niñez (u OPD)

    // Copia al alumno/a y a su apoderado/a
    public DateTime? CopiaUtc { get; set; }
    public int RegistradoPorId { get; set; }
}

/// <summary>Arma o elemento de riesgo encontrado (para el reporte semestral a la Seremi, por categoría).</summary>
public class HallazgoRevision
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int? RevisionGeneralId { get; set; }
    public int? RevisionExcepcionalId { get; set; }
    public CategoriaHallazgo Categoria { get; set; }
    public int Cantidad { get; set; } = 1;
    public string? Descripcion { get; set; }
    public DateTime Utc { get; set; } = DateTime.UtcNow;
}
