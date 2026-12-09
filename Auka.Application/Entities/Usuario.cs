namespace Auka.Application.Entities;

public enum RolUsuario
{
    SuperAdmin = 1,          // Administrador de cada colegio
    Director = 2,
    UTP = 3,
    Docente = 4,
    Inspector = 5,
    Psicologo = 6,
    Psicopedagogo = 7,
    Apoderado = 8,
    Estudiante = 9,
    TrabajadorSocial = 10,   // Módulo Psicosocial
    Orientadora = 11,        // Módulo Psicosocial
    EducadoraParvulos = 12,  // Educadora de párvulos: a cargo de su curso de prekínder o kínder (como profesora jefe)
    TecnicoParvulos = 13,    // Técnico en párvulos: apoya en su curso (pasa lista y registra observaciones)
    AdminPlataforma = 99     // Dueño de la plataforma Auka: administra colegios y planes
}

public class Usuario
{
    public int Id { get; set; }
    public string Rut { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;

    // Correo oficial del colegio para entrar a AUKA
    public string Email { get; set; } = string.Empty;

    // Correo personal externo solo para recuperación en caso de olvido
    public string? EmailPersonal { get; set; }
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public string PasswordHash { get; set; } = string.Empty;

    public RolUsuario Rol { get; set; }
    public string? CargoInstitucional { get; set; }
    public bool EsInspectorGeneral { get; set; } = false;
    // Firma escaneada (la sube solo la propia persona; hoy, el director/a para los certificados). Nunca es pública.
    public string? FirmaRuta { get; set; }
    public DateTime? FirmaActualizadaUtc { get; set; }

    // Departamento o asignatura principal del docente (Matemática, Lenguaje, Ciencias...): ordena el listado de horarios
    public string? Departamento { get; set; }
    // Horas de clase a la semana según contrato (bloques). Si se pasa, el horario avisa.
    public int? HorasContrato { get; set; }
    // Cuándo el docente confirmó que está de acuerdo con su horario (si después cambia, se le pide confirmar de nuevo)
    public DateTime? HorarioConfirmadoUtc { get; set; }
    // La UTP aprueba el horario ya confirmado por el docente: queda bloqueado (el automático no lo mueve
    // y para cambiarlo se pide un intercambio o se desbloquea)
    public DateTime? HorarioAprobadoUtc { get; set; }
    public bool HorarioBloqueado { get; set; }
    // Si el docente no está de acuerdo con su horario, aquí queda lo que le complica
    public string? HorarioObservacion { get; set; }
    // Jornada en el colegio de directivos y personal sin clases (la arma el administrador): JSON con entrada y salida por día
    public string? JornadaPersonal { get; set; }
    // Cuándo vio (o se saltó) la guía de bienvenida de AUKA; null = todavía no (se muestra al entrar)
    public DateTime? GuiaVistaUtc { get; set; }
    // Guías por pantalla ya vistas u omitidas (claves "Controlador/Vista" separadas por coma) y si la persona las apagó todas
    public string? GuiasVistas { get; set; }
    public bool GuiasApagadas { get; set; }
    // "Estoy en el colegio" / "No estoy" (botón del administrador); vale solo por el día en que se marcó
    public bool? EnColegio { get; set; }
    public DateTime? EnColegioUtc { get; set; }
    public string? Asignaturas { get; set; }

    public int ColegioId { get; set; }
    public bool Activo { get; set; } = true;

    // Flag clave: 'true' fuerza el cambio de contraseña en el primer login
    public bool DebeCambiarPassword { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    // Segunda clave para abrir fichas confidenciales (la crea cada profesional; se guarda cifrada)
    public string? ClaveFichaHash { get; set; }
    public int ClaveFichaIntentos { get; set; } = 0;
    public DateTime? ClaveFichaBloqueadaHasta { get; set; }

    // Ley 21.719: cuándo aceptó la Política de privacidad y los Términos, y qué versión
    public DateTime? AceptoTerminosUtc { get; set; }
    public string? VersionTerminosAceptada { get; set; }
}
