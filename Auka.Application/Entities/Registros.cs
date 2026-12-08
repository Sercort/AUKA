namespace Auka.Application.Entities;

/// <summary>
/// Trazabilidad de los registros oficiales (circular de registros, Res. Ex. 30/2021, puntos 5.1 y 6.1.b):
/// cada creación, modificación o eliminación queda con quién, cuándo y qué cambió.
/// </summary>
public class RegistroCambio
{
    public long Id { get; set; }
    public int ColegioId { get; set; }
    public DateTime Utc { get; set; } = DateTime.UtcNow;
    public int? UsuarioId { get; set; }
    public string Entidad { get; set; } = string.Empty;
    public string EntidadId { get; set; } = string.Empty;
    public string Accion { get; set; } = string.Empty;      // Creado | Modificado | Eliminado
    public string? Cambios { get; set; }                     // "Campo: antes → después; ..."
    public string? Motivo { get; set; }
}

/// <summary>Salida de un curso completo del colegio (salida pedagógica, actividad): curso, total de alumnos/as fuera y adulto a cargo (circular, punto 7).</summary>
public class SalidaCurso
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeSpan HoraSalida { get; set; }
    public TimeSpan? HoraRegreso { get; set; }
    public int TotalAlumnos { get; set; }
    public string ACargo { get; set; } = string.Empty;
    public string Destino { get; set; } = string.Empty;
    public string? Observaciones { get; set; }
    public int RegistradoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Seguimiento de un alumno/a ausente de forma continua (Res. Ex. 432/2023 que modifica la circular de registros, punto 5.4):
/// más de 20 días hábiles sin justificar → llamada; si no hay contacto, en 10 días hábiles correo o carta certificada;
/// sin respuesta en 10 días hábiles → visita domiciliaria. Con 40 días hábiles e inubicable, informe ratificado por la dirección → baja.
/// Si se contacta a la familia y no justifica: protocolo de vulneración de derechos y denuncia a Tribunales de Familia (sin baja).
/// </summary>
public class SeguimientoAusencia
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public DateOnly DesdeFecha { get; set; }                  // primer día de la ausencia continua
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public string Estado { get; set; } = "Abierto";           // Abierto | Volvió | Contactado sin justificación | Inubicable | Baja
    public string? Informe { get; set; }
    public int? InformeAutorId { get; set; }
    public DateTime? InformeUtc { get; set; }
    public int? RatificadoPorId { get; set; }
    public DateTime? RatificadoUtc { get; set; }
    public DateOnly? DenunciaTribunalFecha { get; set; }
    public DateTime? CerradoUtc { get; set; }
}

public class GestionAusencia
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int SeguimientoId { get; set; }
    public string Tipo { get; set; } = string.Empty;          // Llamada | Correo | Carta certificada | Visita domiciliaria | Otra
    public DateTime FechaUtc { get; set; }
    public string MedioUsado { get; set; } = string.Empty;    // teléfono, correo o domicilio usado (debe coincidir con el registro)
    public bool Contacto { get; set; }
    public string? Resultado { get; set; }
    public string? RespaldoRuta { get; set; }
    public string? RespaldoNombre { get; set; }
    public int RegistradoPorId { get; set; }
}
