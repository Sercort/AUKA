namespace Auka.Application.Entities;

/// <summary>
/// Persona del equipo de un curso que no es el profesor/a jefe: hoy, las técnicos en párvulos (2 por curso en Superstark).
/// La educadora de párvulos queda como "profesora jefe" del curso (Curso.ProfesorJefeId).
/// Al quitarla no se borra: queda inactiva para el historial.
/// </summary>
public class CursoPersonal
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public Curso? Curso { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public string Funcion { get; set; } = "Técnico en párvulos";
    public bool Activo { get; set; } = true;
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public DateTime? QuitadoUtc { get; set; }
}

/// <summary>Registro de observaciones de párvulos (no son anotaciones): "se cayó en el patio", "hoy comió poco".</summary>
public class ObservacionParvulo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public Estudiante? Estudiante { get; set; }
    public int CursoId { get; set; }
    public DateTime Fecha { get; set; }                 // día (mediodía UTC, igual que la asistencia)
    public string Tipo { get; set; } = "Otro";          // Salud, Alimentación, Ánimo, Logro, Accidente, Higiene, Otro
    public string Texto { get; set; } = string.Empty;
    public bool AvisarApoderado { get; set; } = true;
    public int RegistradoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
}

public enum NivelLogro
{
    PorLograr = 1,
    EnDesarrollo = 2,
    Logrado = 3
}

/// <summary>Pauta de logros: un indicador (catálogo PautaParvulos) evaluado en un semestre. Solo la educadora lo edita.</summary>
public class LogroParvulo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public int Periodo { get; set; }                    // 1 o 2 (semestre)
    public int Anio { get; set; }
    public string Indicador { get; set; } = string.Empty;   // clave del catálogo, ej. "IA1"
    public NivelLogro Nivel { get; set; }
    public int RegistradoPorId { get; set; }
    public DateTime ActualizadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Aviso de la educadora a las familias de su curso: un aviso simple, material de apoyo (con archivo)
/// o un pedido de materiales con fecha límite, que cada apoderado/a responde (lo enviaré, ya lo envié, no puedo).
/// Al quitarlo no se borra: queda inactivo.
/// </summary>
public class AvisoParvulo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int CursoId { get; set; }
    public string Tipo { get; set; } = "Aviso";          // Aviso, Material, Pedido
    public string Titulo { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
    public DateOnly? FechaLimite { get; set; }          // pedidos: hasta cuándo traerlo
    public string? ArchivoRuta { get; set; }            // relativa a App_Data (nunca pública)
    public string? ArchivoNombre { get; set; }
    public int CreadoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public bool Activo { get; set; } = true;
}

/// <summary>Respuesta del apoderado/a a un pedido de materiales (una por niño/a; si responde de nuevo, se actualiza).</summary>
public class RespuestaAvisoParvulo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int AvisoId { get; set; }
    public int EstudianteId { get; set; }
    public int ApoderadoUsuarioId { get; set; }
    public string Estado { get; set; } = "Lo enviaré";  // Lo enviaré, Ya lo envié, No puedo
    public string? Comentario { get; set; }
    public DateTime RespondidoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Informe al hogar de un semestre: el comentario de la educadora y cuándo lo publicó al apoderado/a.</summary>
public class InformeParvulo
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int EstudianteId { get; set; }
    public int Periodo { get; set; }
    public int Anio { get; set; }
    public string? Comentario { get; set; }
    public DateTime? PublicadoUtc { get; set; }
    public int? PublicadoPorId { get; set; }
    public DateTime ActualizadoUtc { get; set; } = DateTime.UtcNow;
}
