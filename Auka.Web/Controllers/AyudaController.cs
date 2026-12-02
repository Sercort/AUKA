using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Pedir ayuda (alumno/a) y convivencia (personal).
/// - El alumno/a elige con quién hablar (profesor/a jefe, otro profesor/a de confianza, orientación, psicología o el
///   Coordinador/a de Convivencia), con o sin su nombre. Siempre ve los teléfonos de ayuda.
/// - Quien lo recibe puede citarlo (fecha, hora, lugar, urgente) y, si se le escapa de las manos, derivarlo con un clic
///   al Coordinador/a de Convivencia (Ley 21.809) o a un profesional psicosocial. Al derivar, el caso pasa al otro
///   profesional y quien derivó deja de verlo: el registro queda solo en el área psicosocial.
/// - Señal de preocupación: cualquier persona del personal la registra (sobre un alumno/a, un nombre que escuchó o algo
///   general) y llega a psicología, trabajo social, orientación y convivencia. AUKA no calcula "riesgos".
/// Los avisos por correo nunca llevan el contenido, solo "entra a AUKA para verlo".
/// </summary>
[Authorize]
public class AyudaController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly INotificacionService _notif;
    public AyudaController(ApplicationDbContext context, INotificacionService notif) { _context = context; _notif = notif; }

    public const string RolesPersonal = AnotacionesController.RolesEscriben;
    public static readonly string[] MotivosAlumno = { "Me molestan o me hacen bullying", "Me siento mal / triste", "Problema en mi casa", "Vi que molestan a alguien", "Otro" };
    public static readonly string[] MotivosDerivacion = { "Acoso escolar o violencia entre estudiantes", "Salud mental o emocional", "Riesgo para su vida o su salud", "Problema familiar o vulneración de derechos", "Otro" };
    public static readonly (string Nombre, string Numero, string Detalle)[] Telefonos =
    {
        ("Línea de prevención del suicidio (Minsal)", "*4141", "Gratis desde celulares, todos los días"),
        ("Línea Libre (Fundación Paréntesis)", "1515", "Para niños, niñas y jóvenes"),
        ("Fono Infancia (Fundación Integra)", "800 200 818", "Gratis, orientación a familias, niños y niñas"),
        ("Carabineros", "133", "Emergencias")
    };
    private static readonly RolUsuario[] RolesPsicosocial = { RolUsuario.Psicologo, RolUsuario.TrabajadorSocial, RolUsuario.Orientadora, RolUsuario.Psicopedagogo };

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }

    private static string Rol(RolUsuario r) => r switch
    {
        RolUsuario.Psicologo => "Psicólogo/a", RolUsuario.Orientadora => "Orientador/a", RolUsuario.TrabajadorSocial => "Trabajador/a social",
        RolUsuario.Psicopedagogo => "Psicopedagogo/a", RolUsuario.Docente => "Profesor/a", RolUsuario.UTP => "UTP", RolUsuario.Director => "Director/a",
        RolUsuario.Inspector => "Inspector/a", _ => "Personal"
    };

    public sealed record Opcion(int Id, string Nombre, string Grupo);

    // ================================================================ Alumno/a: pedir ayuda
    [Authorize(Roles = "Estudiante")]
    [HttpGet]
    public async Task<IActionResult> Pedir(string? a)
    {
        var yo = UsuarioId();
        var est = await _context.Estudiantes.AsNoTracking().Include(e => e.Curso).FirstOrDefaultAsync(e => e.UsuarioId == yo);
        if (est?.Curso == null) return RedirectToAction("Index", "Home");
        ViewBag.Opciones = await OpcionesAsync(est);
        ViewBag.Preferido = a;
        ViewBag.Mios = await _context.SolicitudesAyuda.AsNoTracking().Where(s => s.EstudianteId == est.Id).OrderByDescending(s => s.CreadaUtc).Take(10).ToListAsync();
        return View();
    }

    private async Task<List<Opcion>> OpcionesAsync(Estudiante est)
    {
        var colegioId = est.ColegioId;
        var lista = new List<Opcion>();
        var curso = est.Curso!;
        var usuarios = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == colegioId && u.Activo).Select(u => new { u.Id, u.Nombre, u.Apellido, u.Rol }).ToListAsync();
        string N(int id) { var u = usuarios.FirstOrDefault(x => x.Id == id); return u == null ? "" : $"{u.Nombre} {u.Apellido}"; }
        if (curso.ProfesorJefeId is int j && usuarios.Any(u => u.Id == j)) lista.Add(new(j, N(j) + " (profesor/a jefe)", "Mi profesor/a jefe"));
        var coord = await _context.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.CoordinadorConvivenciaId).FirstOrDefaultAsync();
        foreach (var u in usuarios.Where(u => u.Rol is RolUsuario.Orientadora or RolUsuario.Psicologo).OrderBy(u => u.Rol))
            lista.Add(new(u.Id, $"{u.Nombre} {u.Apellido} ({Rol(u.Rol)})", "Orientación y psicología"));
        if (coord is int c && usuarios.Any(u => u.Id == c) && lista.All(x => x.Id != c)) lista.Add(new(c, N(c) + " (Coordinador/a de Convivencia)", "Convivencia escolar"));
        var profes = await _context.ClasesHorario.AsNoTracking().Where(x => x.CursoId == curso.Id && x.ProfesorId != null).Select(x => x.ProfesorId!.Value).Distinct().ToListAsync();
        foreach (var p in profes.Where(p => lista.All(x => x.Id != p) && usuarios.Any(u => u.Id == p)).OrderBy(N))
            lista.Add(new(p, N(p), "Otro profesor/a de confianza"));
        return lista;
    }

    [Authorize(Roles = "Estudiante")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pedir(int destinatarioId, string? motivo, string? mensaje, bool conNombre = true)
    {
        var yo = UsuarioId();
        var est = await _context.Estudiantes.AsNoTracking().Include(e => e.Curso).FirstOrDefaultAsync(e => e.UsuarioId == yo);
        if (est?.Curso == null) return RedirectToAction("Index", "Home");
        var opciones = await OpcionesAsync(est);
        if (opciones.All(o => o.Id != destinatarioId)) { TempData["Error"] = "Elige con quién quieres hablar."; return RedirectToAction(nameof(Pedir)); }
        mensaje = (mensaje ?? "").Trim();
        if (mensaje.Length > 2000) mensaje = mensaje[..2000];
        var s = new SolicitudAyuda
        {
            ColegioId = est.ColegioId, EstudianteId = conNombre ? est.Id : null, CursoId = est.CursoId, DestinatarioId = destinatarioId,
            Motivo = MotivosAlumno.Contains(motivo) ? motivo! : "Otro", Mensaje = mensaje, Estado = EstadoAyuda.Nueva, CreadaUtc = DateTime.UtcNow
        };
        _context.SolicitudesAyuda.Add(s);
        await _context.SaveChangesAsync();
        try { await _notif.NotificarAsync(new[] { destinatarioId }, "🆘 Un alumno/a te pidió ayuda", "Un alumno/a quiere hablar contigo. Entra a AUKA para verlo y responderle.", "/Ayuda"); }
        catch { /* el aviso nunca impide guardar el pedido */ }
        var quien = opciones.First(o => o.Id == destinatarioId).Nombre;
        TempData["SuccessMessage"] = conNombre
            ? $"💙 Listo. {quien} recibió tu mensaje y te va a citar. Aquí abajo verás cuándo y dónde."
            : $"💙 Listo. {quien} recibió tu mensaje sin tu nombre. Si quieres que te citen, envíalo con tu nombre.";
        return RedirectToAction(nameof(Pedir));
    }

    // ================================================================ Personal: bandeja de convivencia
    [Authorize(Roles = RolesPersonal)]
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var yo = UsuarioId();
        var colegioId = ColegioId();
        var pedidos = await _context.SolicitudesAyuda.AsNoTracking().Where(s => s.DestinatarioId == yo)
            .OrderBy(s => s.Estado == EstadoAyuda.Cerrada).ThenByDescending(s => s.Urgente).ThenByDescending(s => s.CreadaUtc).Take(100).ToListAsync();
        var estIds = pedidos.Where(p => p.EstudianteId != null).Select(p => p.EstudianteId!.Value).ToList();
        var cursoIds = pedidos.Where(p => p.CursoId != null).Select(p => p.CursoId!.Value).Distinct().ToList();
        ViewBag.NombresAl = await _context.Estudiantes.AsNoTracking().Where(e => estIds.Contains(e.Id) && e.Usuario != null)
            .Select(e => new { e.Id, N = e.Usuario!.Nombre + " " + e.Usuario.Apellido }).ToDictionaryAsync(e => e.Id, e => e.N);
        ViewBag.Cursos = await _context.Cursos.AsNoTracking().Where(c => cursoIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => (c.Nombre + " " + c.Letra).Trim());
        var derivadores = pedidos.Where(p => p.DerivadoPorId != null).Select(p => p.DerivadoPorId!.Value).Distinct().ToList();
        ViewBag.Derivadores = await _context.Usuarios.AsNoTracking().Where(u => derivadores.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);

        // A quién se puede derivar: Coordinador/a de Convivencia y el equipo psicosocial
        var coord = await _context.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.CoordinadorConvivenciaId).FirstOrDefaultAsync();
        var destinos = await _context.Usuarios.AsNoTracking()
            .Where(u => u.ColegioId == colegioId && u.Activo && u.Id != yo && (RolesPsicosocial.Contains(u.Rol) || u.Id == coord))
            .Select(u => new { u.Id, u.Nombre, u.Apellido, u.Rol }).ToListAsync();
        ViewBag.Destinos = destinos.OrderByDescending(u => u.Id == coord).ThenBy(u => u.Rol)
            .Select(u => new Opcion(u.Id, $"{u.Nombre} {u.Apellido} · " + (u.Id == coord ? "Coordinador/a de Convivencia" : Rol(u.Rol)), "")).ToList();
        ViewBag.SinCoordinador = coord == null;

        // Señales de preocupación: las ven psicología, trabajo social, orientación y el Coordinador/a de Convivencia
        var veSenales = User.IsInRole("Psicologo") || User.IsInRole("TrabajadorSocial") || User.IsInRole("Orientadora") || coord == yo;
        ViewBag.VeSenales = veSenales;
        if (veSenales)
        {
            var senales = await _context.SenalesPreocupacion.AsNoTracking().OrderBy(s => s.Atendida).ThenByDescending(s => s.CreadaUtc).Take(60).ToListAsync();
            var ids = senales.SelectMany(s => new[] { s.PorUsuarioId, s.AtendidaPorId ?? 0 }).Distinct().ToList();
            ViewBag.NombresUs = await _context.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
            var eIds = senales.Where(s => s.EstudianteId != null).Select(s => s.EstudianteId!.Value).ToList();
            ViewBag.NombresSen = await _context.Estudiantes.AsNoTracking().Where(e => eIds.Contains(e.Id) && e.Usuario != null)
                .Select(e => new { e.Id, N = e.Usuario!.Nombre + " " + e.Usuario.Apellido + (e.Curso != null ? " · " + e.Curso.Nombre + " " + e.Curso.Letra : "") })
                .ToDictionaryAsync(e => e.Id, e => e.N);
            ViewBag.Senales = senales;
        }
        ViewBag.Alumnos = await _context.Estudiantes.AsNoTracking()
            .Where(e => e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == DateTime.Now.Year)
            .OrderBy(e => e.Usuario!.Apellido)
            .Select(e => new OpcionVm(e.Id, e.Usuario!.Apellido + ", " + e.Usuario.Nombre + " · " + e.Curso!.Nombre + " " + e.Curso.Letra + " · " + e.Usuario.Rut))
            .ToListAsync();
        return View(pedidos);
    }

    private async Task<SolicitudAyuda?> MioAsync(int id) =>
        await _context.SolicitudesAyuda.FirstOrDefaultAsync(s => s.Id == id && s.DestinatarioId == UsuarioId());

    [Authorize(Roles = RolesPersonal)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Citar(int id, DateOnly fecha, TimeOnly hora, string? lugar, bool urgente = false)
    {
        var s = await MioAsync(id);
        if (s == null) return NotFound();
        if (s.EstudianteId == null) { TempData["Error"] = "Este pedido llegó sin nombre: no se puede citar. Si te preocupa, derívalo."; return RedirectToAction(nameof(Index)); }
        var cuando = fecha.ToDateTime(hora);
        if (cuando < DateTime.Now.AddMinutes(-5)) { TempData["Error"] = "La cita debe ser desde ahora en adelante."; return RedirectToAction(nameof(Index)); }
        s.CitaUtc = DateTime.SpecifyKind(cuando, DateTimeKind.Local).ToUniversalTime();
        s.LugarCita = string.IsNullOrWhiteSpace(lugar) ? null : lugar.Trim()[..Math.Min(lugar.Trim().Length, 120)];
        s.Urgente = urgente;
        s.Estado = EstadoAyuda.Citada;
        s.ActualizadaUtc = DateTime.UtcNow;
        var est = await _context.Estudiantes.AsNoTracking().FirstOrDefaultAsync(e => e.Id == s.EstudianteId);
        if (est != null)
            _context.Notificaciones.Add(new Notificacion
            {
                ColegioId = s.ColegioId, UsuarioId = est.UsuarioId, Titulo = "💙 Te citaron para conversar",
                Mensaje = $"{User.Identity?.Name} te espera el {cuando:dd-MM} a las {cuando:HH\\:mm}" + (s.LugarCita != null ? $" en {s.LugarCita}" : "") + ".",
                Enlace = "/Ayuda/Pedir", CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo
            });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "📅 Cita guardada. Al alumno/a le llegó el aviso en AUKA.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RolesPersonal)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Derivar(int id, int destinoId, string? motivo, string? detalle)
    {
        var s = await MioAsync(id);
        if (s == null) return NotFound();
        var colegioId = ColegioId();
        var coord = await _context.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.CoordinadorConvivenciaId).FirstOrDefaultAsync();
        var ok = await _context.Usuarios.AnyAsync(u => u.Id == destinoId && u.ColegioId == colegioId && u.Activo && u.Id != s.DestinatarioId
            && (RolesPsicosocial.Contains(u.Rol) || u.Id == coord));
        if (!ok || !MotivosDerivacion.Contains(motivo)) { TempData["Error"] = "Elige a quién derivar y el motivo."; return RedirectToAction(nameof(Index)); }
        var det = (detalle ?? "").Trim();
        s.MotivoDerivacion = motivo + (det.Length > 0 ? ": " + det : "");
        if (s.MotivoDerivacion.Length > 500) s.MotivoDerivacion = s.MotivoDerivacion[..500];
        s.DerivadoPorId = UsuarioId();
        s.DestinatarioId = destinoId;
        s.Estado = EstadoAyuda.Derivada;
        s.Urgente = s.Urgente || motivo == "Riesgo para su vida o su salud";
        s.ActualizadaUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        try { await _notif.NotificarAsync(new[] { destinoId }, (s.Urgente ? "🔴 Urgente · " : "") + "Te derivaron un pedido de ayuda", "Un caso de un alumno/a fue derivado a ti. Entra a AUKA para verlo.", "/Ayuda"); }
        catch { }
        TempData["SuccessMessage"] = "➡️ Derivado. Ahora lo sigue el profesional que elegiste; el registro queda en el área psicosocial.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RolesPersonal)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cerrar(int id)
    {
        var s = await MioAsync(id);
        if (s == null) return NotFound();
        s.Estado = EstadoAyuda.Cerrada;
        s.ActualizadaUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "✔️ Pedido cerrado.";
        return RedirectToAction(nameof(Index));
    }

    // ================================================================ Señal de preocupación
    [Authorize(Roles = RolesPersonal)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Senal(string tipo, string? alumno, string? nombre, string? lugar, string? detalle)
    {
        var colegioId = ColegioId();
        detalle = (detalle ?? "").Trim();
        if (detalle.Length < 5) { TempData["Error"] = "Cuenta brevemente qué viste o escuchaste."; return RedirectToAction(nameof(Index)); }
        var s = new SenalPreocupacion { ColegioId = colegioId, Detalle = detalle.Length > 2000 ? detalle[..2000] : detalle, PorUsuarioId = UsuarioId(), CreadaUtc = DateTime.UtcNow };
        if (tipo == "alumno")
        {
            var rutTxt = (alumno ?? "").Split('·').Last().Trim();
            if (!Rut.TryValidar(rutTxt, out var rut, out _)) { TempData["Error"] = "Elige al alumno/a de la lista."; return RedirectToAction(nameof(Index)); }
            var est = (await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Where(e => e.Usuario != null && e.Usuario.Activo).ToListAsync())
                .FirstOrDefault(e => Rut.Normalizar(e.Usuario!.Rut) == rut);
            if (est == null) { TempData["Error"] = "No encontré a ese alumno/a."; return RedirectToAction(nameof(Index)); }
            s.EstudianteId = est.Id;
        }
        else if (tipo == "nombre")
        {
            nombre = (nombre ?? "").Trim();
            if (nombre.Length < 2) { TempData["Error"] = "Escribe el nombre que escuchaste."; return RedirectToAction(nameof(Index)); }
            s.NombreMencionado = nombre.Length > 160 ? nombre[..160] : nombre;
        }
        else
        {
            lugar = (lugar ?? "").Trim();
            s.Lugar = lugar.Length == 0 ? null : lugar.Length > 160 ? lugar[..160] : lugar;
        }
        _context.SenalesPreocupacion.Add(s);
        await _context.SaveChangesAsync();

        var coord = await _context.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.CoordinadorConvivenciaId).FirstOrDefaultAsync();
        var destino = await _context.Usuarios.AsNoTracking()
            .Where(u => u.ColegioId == colegioId && u.Activo && (u.Rol == RolUsuario.Psicologo || u.Rol == RolUsuario.TrabajadorSocial || u.Rol == RolUsuario.Orientadora || u.Id == coord))
            .Select(u => u.Id).ToListAsync();
        if (destino.Count > 0)
        {
            try { await _notif.NotificarAsync(destino, "🚩 Nueva señal de preocupación", "Una persona del colegio registró una señal de preocupación. Entra a AUKA para verla.", "/Ayuda"); }
            catch { }
        }
        TempData["SuccessMessage"] = destino.Count > 0
            ? $"🚩 Gracias. La señal llegó a {destino.Count} {(destino.Count == 1 ? "persona" : "personas")} del equipo de convivencia y psicosocial."
            : "🚩 Señal guardada, pero el colegio aún no tiene psicólogo/a, trabajador/a social, orientador/a ni Coordinador/a de Convivencia. Avisa a dirección.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Psicologo,TrabajadorSocial,Orientadora," + RolesPersonal)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AtenderSenal(int id)
    {
        var colegioId = ColegioId();
        var coord = await _context.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.CoordinadorConvivenciaId).FirstOrDefaultAsync();
        var puede = User.IsInRole("Psicologo") || User.IsInRole("TrabajadorSocial") || User.IsInRole("Orientadora") || coord == UsuarioId();
        var s = puede ? await _context.SenalesPreocupacion.FirstOrDefaultAsync(x => x.Id == id) : null;
        if (s == null) return NotFound();
        s.Atendida = true; s.AtendidaPorId = UsuarioId(); s.AtendidaUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "✔️ Señal marcada como atendida.";
        return RedirectToAction(nameof(Index));
    }
}
