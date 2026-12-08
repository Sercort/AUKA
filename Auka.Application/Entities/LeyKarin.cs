namespace Auka.Application.Entities;

/// <summary>Ley 21.643 (Ley Karin): acoso laboral, acoso sexual y violencia en el trabajo.</summary>
public enum TipoKarin { AcosoLaboral = 0, AcosoSexual = 1, ViolenciaTrabajo = 2 }

/// <summary>De quién viene la conducta: otra persona del colegio o alguien externo (apoderado/a, alumno/a u otra persona).</summary>
public enum OrigenKarin { Personal = 0, Apoderado = 1, Alumno = 2, Otra = 3 }

public enum EstadoKarin { Recibida = 0, EnInvestigacion = 1, DerivadaDT = 2, InformeListo = 3, EnviadaDT = 4, MedidasAplicadas = 5, Cerrada = 6 }

/// <summary>
/// Denuncia Ley Karin. La ven solo quienes la reciben (encargado/a Ley Karin y director/a), nunca la persona denunciada.
/// Plazos (Código del Trabajo art. 211-A y ss., Decreto 21/2024): 3 días hábiles para medidas de resguardo y decidir si investiga
/// el colegio o deriva a la Dirección del Trabajo; 30 días hábiles para la investigación; 2 días hábiles para enviar el informe a la DT;
/// la DT tiene 30 días hábiles para pronunciarse; luego 15 días corridos para aplicar las medidas e informar a las partes.
/// </summary>
public class DenunciaKarin
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public string Folio { get; set; } = string.Empty;          // LK-2026-001
    public DateTime RecibidaUtc { get; set; } = DateTime.UtcNow;
    public bool EnPersona { get; set; }                         // la registró quien la recibió en persona (acta)
    public int RegistradaPorId { get; set; }

    // Quién denuncia y quién es la persona afectada
    public int? DenuncianteId { get; set; }
    public string DenuncianteNombre { get; set; } = string.Empty;
    public string? DenuncianteCargo { get; set; }
    public bool DenuncianteEsAfectado { get; set; } = true;
    public string? AfectadoNombre { get; set; }

    // Contra quién
    public OrigenKarin Origen { get; set; }
    public int? DenunciadoUsuarioId { get; set; }
    public string DenunciadoNombre { get; set; } = string.Empty;
    public string? DenunciadoCargo { get; set; }

    // Los hechos
    public TipoKarin Tipo { get; set; }
    public string Hechos { get; set; } = string.Empty;
    public string? FechasHechos { get; set; }
    public string? Lugar { get; set; }
    public string? Testigos { get; set; }

    public EstadoKarin Estado { get; set; } = EstadoKarin.Recibida;

    // 1. Medidas de resguardo (de inmediato; a más tardar 3 días hábiles)
    public string? Medidas { get; set; }                        // claves separadas por coma
    public string? MedidasDetalle { get; set; }
    public DateTime? MedidasUtc { get; set; }

    // 2. ¿Investiga el colegio o se deriva a la DT? (3 días hábiles)
    public bool? InvestigaColegio { get; set; }
    public DateTime? DecisionUtc { get; set; }
    public DateOnly? AvisoDtFecha { get; set; }                 // aviso de inicio o derivación en el portal MiDT
    public string? Investigador { get; set; }

    // 3. Informe (30 días hábiles desde la denuncia)
    public string? Conclusiones { get; set; }
    public string? MedidasCorrectivas { get; set; }
    public DateTime? InformeUtc { get; set; }

    // 4. Envío del informe a la DT (2 días hábiles) y pronunciamiento (30 días hábiles)
    public DateOnly? EnvioDtFecha { get; set; }
    public DateOnly? PronunciamientoDtFecha { get; set; }

    // 5. Medidas o sanciones aplicadas e informadas a las partes (15 días corridos)
    public string? MedidasFinales { get; set; }
    public DateOnly? MedidasFinalesFecha { get; set; }
    public DateOnly? InformadoPartesFecha { get; set; }
    public DateTime? CerradaUtc { get; set; }

    public DateTime? UltimoRecordatorioUtc { get; set; }
}

/// <summary>Bitácora reservada de la denuncia: cada paso queda por escrito con fecha y autor/a.</summary>
public class DenunciaKarinNota
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int DenunciaId { get; set; }
    public int AutorId { get; set; }
    public DateTime Utc { get; set; } = DateTime.UtcNow;
    public string Texto { get; set; } = string.Empty;
}

/// <summary>Archivo de la denuncia (antecedentes, actas firmadas, comprobantes de la DT). Fuera del sitio público.</summary>
public class DenunciaKarinArchivo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int DenunciaId { get; set; }
    public string Ruta { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public long Bytes { get; set; }
    public int SubidoPorId { get; set; }
    public DateTime Utc { get; set; } = DateTime.UtcNow;
}
