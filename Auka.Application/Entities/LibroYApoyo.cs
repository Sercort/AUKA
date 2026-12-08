namespace Auka.Application.Entities;

/// <summary>
/// Historial de cambios de notas ya puestas (siempre con motivo). Lo ven la UTP, el director/a, el profesor/a jefe
/// del curso y quien hizo el cambio. Nunca alumnos/as ni apoderados/as.
/// </summary>
public class CambioNota
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public string Asignatura { get; set; } = string.Empty;
    public string Detalle { get; set; } = string.Empty;   // "Florencia Miranda N2: 3,5 → 4,2; ..."
    public string Motivo { get; set; } = string.Empty;
    public int PorUsuarioId { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Quién abrió la ficha de un alumno/a y cuándo (aparte de los accesos al expediente psicosocial).</summary>
public class AccesoFicha
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Acción de apoyo registrada desde el semáforo del libro (una alerta sin acción no sirve).</summary>
public class ApoyoRegistrado
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public string Senal { get; set; } = "Asistencia";      // Asistencia, Notas, Conducta
    public string Detalle { get; set; } = string.Empty;    // "Conversé con el apoderado", "Derivé a reforzamiento"...
    public int PorUsuarioId { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

public enum EstadoAyuda
{
    Nueva = 0,
    Citada = 1,
    Derivada = 2,
    Cerrada = 3
}

/// <summary>
/// Pedido de ayuda de un alumno/a (acoso, se siente mal, problema en la casa...). Elige con quién hablar.
/// Si es sin nombre, no se guarda quién lo pidió. Al derivarlo, pasa al profesional y deja de verlo quien derivó:
/// el registro queda en el área psicosocial (Ley 21.809: se informa al Coordinador/a de Convivencia).
/// </summary>
public class SolicitudAyuda
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int? EstudianteId { get; set; }        // null = sin nombre
    public int? CursoId { get; set; }             // curso (también en los anónimos, para orientar)
    public int DestinatarioId { get; set; }       // quién lo atiende ahora
    public string Motivo { get; set; } = "Otro";  // Acoso, Me siento mal, Problema en mi casa, Otro
    public string Mensaje { get; set; } = string.Empty;
    public EstadoAyuda Estado { get; set; } = EstadoAyuda.Nueva;
    public bool Urgente { get; set; }
    public DateTime? CitaUtc { get; set; }
    public string? LugarCita { get; set; }
    public int? DerivadoPorId { get; set; }
    public string? MotivoDerivacion { get; set; }
    public DateTime CreadaUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ActualizadaUtc { get; set; }
}

/// <summary>
/// Señal de preocupación que registra cualquier adulto del colegio ("no lo vi", "vi algo raro").
/// Puede ser de un alumno/a, de alguien de quien solo sabe el nombre, o general (un lugar).
/// Llega a psicología, trabajo social, orientación y Coordinador/a de Convivencia. AUKA no calcula "riesgos".
/// </summary>
public class SenalPreocupacion
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int? EstudianteId { get; set; }
    public string? NombreMencionado { get; set; }   // "me dijo que se llamaba Gustavo, de 3° medio"
    public string? Lugar { get; set; }
    public string Detalle { get; set; } = string.Empty;
    public int PorUsuarioId { get; set; }
    public DateTime CreadaUtc { get; set; } = DateTime.UtcNow;
    public bool Atendida { get; set; }
    public int? AtendidaPorId { get; set; }
    public DateTime? AtendidaUtc { get; set; }
}

/// <summary>Aviso del apoderado/a titular: "hoy retira a Tomás: Juan Pérez" (persona que no es titular, suplente ni autorizada).</summary>
public class AvisoRetiro
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public DateOnly Fecha { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Rut { get; set; } = string.Empty;
    public string? Parentesco { get; set; }
    public string? Motivo { get; set; }
    public int CreadoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public bool Anulado { get; set; }
}

/// <summary>Retiro de un alumno/a durante la jornada, registrado por inspectoría.</summary>
public class RetiroEstudiante
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    public string RetiradoPor { get; set; } = string.Empty;
    public string Rut { get; set; } = string.Empty;
    public string Calidad { get; set; } = "Titular";   // Titular, Suplente, Autorizado, Aviso del titular
    public string Motivo { get; set; } = "Otro";        // Médico, Familiar, Malestar, Otro
    public string? Detalle { get; set; }
    public int? AvisoRetiroId { get; set; }
    public TimeSpan? HoraRegreso { get; set; }           // si vuelve el mismo día (circular de registros, punto 7)
    public int RegistradoPorId { get; set; }
}
