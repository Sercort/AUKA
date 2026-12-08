using System.Globalization;
using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Citación formal del colegio al apoderado/a (obligatoria). La hace el profesor/a, el profesor/a jefe, la UTP,
/// inspectoría o dirección desde la ficha del alumno/a, con fecha, hora, lugar y motivo.
/// - El apoderado/a confirma o propone otra fecha (no puede rechazarla: es obligatoria).
/// - El día anterior le llega un recordatorio (aviso de las 00:00).
/// - Después de la fecha, quien citó marca si asistió o no; también puede reprogramarla. Queda en la ficha.
/// Usa la misma tabla de citaciones del módulo psicosocial (Origen = "Colegio"), separada de las del equipo psicosocial.
/// </summary>
[Authorize]
public class CitacionFormalController : Controller
{
    public const string Origen = "Colegio";
    private const string RolesCitan = "SuperAdmin,Director,UTP,Inspector,Docente";
    private readonly ApplicationDbContext _context;
    private readonly INotificacionService _notif;
    private static readonly CultureInfo Cl = new("es-CL");

    public CitacionFormalController(ApplicationDbContext context, INotificacionService notif) { _context = context; _notif = notif; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private bool Supervisa => User.IsInRole("UTP") || User.IsInRole("Director") || User.IsInRole("SuperAdmin");

    public static string Cuando(Citacion c) => c.Fecha.ToString("dddd d 'de' MMMM", Cl) + (c.Hora.HasValue ? " a las " + c.Hora.Value.ToString("HH:mm") : "")
        + (string.IsNullOrEmpty(c.Lugar) ? "" : ", en " + c.Lugar);

    /// <summary>
    /// ¿Puede citar al apoderado/a de este alumno/a? Dirección, UTP, inspector/a general, o un profesor/a del curso (jefe o de asignatura).
    /// El inspector/a de patio no cita: le avisa al inspector/a general con el motivo (SolicitudCitacion).
    /// </summary>
    public static async Task<bool> PuedeCitarAsync(ApplicationDbContext db, ClaimsPrincipal u, int estudianteId)
    {
        if (u.IsInRole("SuperAdmin") || u.IsInRole("Director") || u.IsInRole("UTP")) return true;
        if (u.IsInRole("Inspector") && await Auka.Web.Services.Acceso.EsInspectorGeneralAsync(db, u)) return true;
        if (!u.IsInRole("Docente")) return false;
        _ = int.TryParse(u.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var yo);
        var cursoId = await db.Estudiantes.AsNoTracking().Where(e => e.Id == estudianteId).Select(e => (int?)e.CursoId).FirstOrDefaultAsync();
        if (cursoId == null) return false;
        return await db.Cursos.AnyAsync(c => c.Id == cursoId && c.ProfesorJefeId == yo)
            || await db.ClasesHorario.AnyAsync(c => c.CursoId == cursoId && c.ProfesorId == yo);
    }

    private bool PuedeGestionar(Citacion c) => c.CreadaPorId == UsuarioId() || Supervisa;

    private async Task<List<int>> ApoderadosDeAsync(int estudianteId) =>
        await _context.EstudiantesApoderados.AsNoTracking().Where(v => v.EstudianteId == estudianteId && v.Apoderado != null)
            .Select(v => v.Apoderado!.UsuarioId).Distinct().ToListAsync();

    private async Task AvisarApoderadosAsync(Citacion c, string titulo, string mensaje)
    {
        var ids = await ApoderadosDeAsync(c.EstudianteId);
        if (ids.Count == 0) return;
        try { await _notif.NotificarAsync(ids, titulo, mensaje, "/CitacionFormal/Familia?estudianteId=" + c.EstudianteId); }
        catch { /* el aviso nunca impide guardar */ }
    }

    private bool _volverLista;
    private IActionResult AFicha(int estudianteId) => _volverLista ? RedirectToAction(nameof(Index)) : Redirect($"/Cursos/Ficha/{estudianteId}#citaciones");

    /// <summary>Alumno/a elegido de la lista "Apellido, Nombre · Curso · RUT" (o solo el RUT).</summary>
    private async Task<int?> AlumnoPorTextoAsync(string texto)
    {
        var rutTxt = texto.Split('·').Last().Trim();
        if (!Auka.Web.Services.Rut.TryValidar(rutTxt, out var rut, out _)) return null;
        var anio = AsistenciaController.Hoy.Year;
        return (await _context.Estudiantes.AsNoTracking().Where(e => e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == anio)
                .Select(e => new { e.Id, e.Usuario!.Rut }).ToListAsync())
            .Where(e => Auka.Web.Services.Rut.Normalizar(e.Rut) == rut).Select(e => (int?)e.Id).FirstOrDefault();
    }

    private async Task<List<OpcionVm>> AlumnosAsync()
    {
        var anio = AsistenciaController.Hoy.Year;
        return await _context.Estudiantes.AsNoTracking()
            .Where(e => e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == anio)
            .OrderBy(e => e.Usuario!.Apellido).Select(e => new OpcionVm(e.Id, e.Usuario!.Apellido + ", " + e.Usuario.Nombre + " · " + e.Curso!.Nombre + " " + e.Curso.Letra + " · " + e.Usuario.Rut))
            .ToListAsync();
    }

    public sealed record FilaSolicitud(SolicitudCitacion S, string Alumno, string Curso, string Pidio);

    /// <summary>El inspector/a de patio avisa al inspector/a general para que cite, con el motivo.</summary>
    [Authorize(Roles = "Inspector")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Solicitar(string? alumno, string? motivo)
    {
        var id = string.IsNullOrWhiteSpace(alumno) ? null : await AlumnoPorTextoAsync(alumno);
        motivo = (motivo ?? "").Trim();
        if (id == null) { TempData["Error"] = "Elige al alumno/a de la lista (o escribe su RUT)."; return RedirectToAction(nameof(Index)); }
        if (motivo.Length < 5) { TempData["Error"] = "Escribe el motivo: qué pasó y por qué crees que hay que citar."; return RedirectToAction(nameof(Index)); }
        var s = new SolicitudCitacion { EstudianteId = id.Value, SolicitadaPorId = UsuarioId(), Motivo = motivo.Length > 1000 ? motivo[..1000] : motivo };
        _context.SolicitudesCitacion.Add(s);
        await _context.SaveChangesAsync();
        var generales = await _context.Usuarios.AsNoTracking().Where(u => u.Activo && u.EsInspectorGeneral).Select(u => u.Id).ToListAsync();
        var alumnoN = await _context.Estudiantes.AsNoTracking().Where(e => e.Id == id).Select(e => e.Usuario!.Nombre + " " + e.Usuario.Apellido).FirstOrDefaultAsync();
        if (generales.Count > 0)
            try { await _notif.NotificarAsync(generales, "📅 Te piden citar a un apoderado/a", $"{User.Identity?.Name} pide citar al apoderado/a de {alumnoN}. Motivo: {s.Motivo}", "/CitacionFormal"); }
            catch { /* el aviso nunca impide guardar */ }
        TempData["SuccessMessage"] = generales.Count > 0 ? "Aviso enviado al inspector/a general. Él o ella decide y cita." : "Aviso guardado. Ojo: el colegio aún no tiene inspector/a general designado (Personal → ⭐ Hacer General).";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>El inspector/a general (o dirección) cierra un aviso sin citar, dejando el motivo.</summary>
    [Authorize(Roles = RolesCitan)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CerrarSolicitud(int id, string? nota)
    {
        if (!Supervisa && !await Auka.Web.Services.Acceso.EsInspectorGeneralAsync(_context, User)) return RedirectToAction("AccesoDenegado", "Account");
        var s = await _context.SolicitudesCitacion.FirstOrDefaultAsync(x => x.Id == id && x.AtendidaUtc == null);
        if (s == null) return RedirectToAction(nameof(Index));
        nota = (nota ?? "").Trim();
        if (nota.Length < 3) { TempData["Error"] = "Escribe por qué no se cita (por ejemplo: se conversó con el alumno/a)."; return RedirectToAction(nameof(Index)); }
        s.AtendidaUtc = DateTime.UtcNow; s.AtendidaPorId = UsuarioId(); s.Resultado = "Sin citación: " + (nota.Length > 280 ? nota[..280] : nota);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Aviso cerrado sin citación.";
        return RedirectToAction(nameof(Index));
    }

    // ================================================================ Personal del colegio
    [Authorize(Roles = RolesCitan)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(int estudianteId, DateOnly fecha, TimeOnly? hora, string? lugar, string? motivo, string? alumno, int? solicitudId, string? volver)
    {
        // Desde la lista de citaciones se elige al alumno/a escribiendo su nombre (termina en el RUT)
        if (estudianteId == 0 && !string.IsNullOrWhiteSpace(alumno)) estudianteId = await AlumnoPorTextoAsync(alumno) ?? 0;
        if (volver == "lista") _volverLista = true;
        if (estudianteId == 0) { TempData["Error"] = "Elige al alumno/a de la lista (o escribe su RUT)."; return RedirectToAction(nameof(Index)); }
        if (!await PuedeCitarAsync(_context, User, estudianteId)) return RedirectToAction("AccesoDenegado", "Account");
        var est = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).FirstOrDefaultAsync(e => e.Id == estudianteId);
        if (est?.Usuario == null) return NotFound();
        var hoy = AsistenciaController.Hoy;
        motivo = (motivo ?? "").Trim();
        if (fecha < hoy) { TempData["Error"] = "La citación debe ser desde hoy en adelante."; return AFicha(estudianteId); }
        if (hora == null) { TempData["Error"] = "Indica la hora de la citación."; return AFicha(estudianteId); }
        if (motivo.Length < 3) { TempData["Error"] = "Escribe el motivo de la citación."; return AFicha(estudianteId); }
        if ((await ApoderadosDeAsync(estudianteId)).Count == 0)
        {
            TempData["Error"] = "Este alumno/a no tiene apoderado/a registrado en AUKA: no hay a quién citar.";
            return AFicha(estudianteId);
        }
        lugar = string.IsNullOrWhiteSpace(lugar) ? null : lugar.Trim()[..Math.Min(lugar.Trim().Length, 120)];
        var c = new Citacion
        {
            ColegioId = est.ColegioId, EstudianteId = est.Id, CitadoA = "Apoderado", Fecha = fecha, Hora = hora, Lugar = lugar,
            Motivo = motivo.Length > 500 ? motivo[..500] : motivo, Estado = EstadoCitacion.Pendiente, CreadaPorId = UsuarioId(), CreadaEnUtc = DateTime.UtcNow,
            Origen = Origen, Obligatoria = true,
            // Si es para hoy o mañana, este mismo aviso sirve de recordatorio
            RecordatorioEnviado = fecha <= hoy.AddDays(1)
        };
        _context.Citaciones.Add(c);
        if (solicitudId != null)
        {
            var sol = await _context.SolicitudesCitacion.FirstOrDefaultAsync(s => s.Id == solicitudId && s.EstudianteId == estudianteId && s.AtendidaUtc == null);
            if (sol != null) { sol.AtendidaUtc = DateTime.UtcNow; sol.AtendidaPorId = UsuarioId(); sol.Resultado = "Citado"; }
        }
        await _context.SaveChangesAsync();
        await AvisarApoderadosAsync(c, "📅 Citación obligatoria del colegio",
            $"{User.Identity?.Name} cita al apoderado/a de {est.Usuario.Nombre} {est.Usuario.Apellido} el {Cuando(c)}. Motivo: {c.Motivo}. Es obligatoria: confirma tu asistencia o propone otra fecha en AUKA.");
        TempData["SuccessMessage"] = "📅 Citación enviada. Al apoderado/a le llegó el aviso en AUKA y por correo.";
        return AFicha(estudianteId);
    }

    [Authorize(Roles = RolesCitan)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resultado(int id, bool asistio)
    {
        var c = await _context.Citaciones.FirstOrDefaultAsync(x => x.Id == id && x.Origen == Origen);
        if (c == null) return NotFound();
        if (!PuedeGestionar(c)) return RedirectToAction("AccesoDenegado", "Account");
        if (c.Fecha > AsistenciaController.Hoy) { TempData["Error"] = "Podrás marcar si asistió cuando llegue la fecha."; return AFicha(c.EstudianteId); }
        if (c.Estado == EstadoCitacion.Cancelada) { TempData["Error"] = "La citación está cancelada."; return AFicha(c.EstudianteId); }
        c.Estado = asistio ? EstadoCitacion.Realizada : EstadoCitacion.NoAsistio;
        c.ResultadoPorId = UsuarioId();
        c.ResultadoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = asistio ? "✅ Marcado: el apoderado/a asistió." : "Marcado: el apoderado/a no asistió. Puedes reprogramarla.";
        return AFicha(c.EstudianteId);
    }

    [Authorize(Roles = RolesCitan)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reprogramar(int id, DateOnly fecha, TimeOnly? hora, string? lugar)
    {
        var c = await _context.Citaciones.FirstOrDefaultAsync(x => x.Id == id && x.Origen == Origen);
        if (c == null) return NotFound();
        if (!PuedeGestionar(c)) return RedirectToAction("AccesoDenegado", "Account");
        var hoy = AsistenciaController.Hoy;
        if (fecha < hoy || hora == null) { TempData["Error"] = "Para reprogramar, elige una fecha desde hoy y una hora."; return AFicha(c.EstudianteId); }
        if (c.Estado is EstadoCitacion.Realizada or EstadoCitacion.Cancelada) { TempData["Error"] = "Esta citación ya está cerrada."; return AFicha(c.EstudianteId); }
        var antes = Cuando(c);
        c.Fecha = fecha; c.Hora = hora;
        if (!string.IsNullOrWhiteSpace(lugar)) c.Lugar = lugar.Trim()[..Math.Min(lugar.Trim().Length, 120)];
        c.Estado = EstadoCitacion.Pendiente;
        c.Reprogramaciones++;
        c.FechaPropuesta = null; c.HoraPropuesta = null;
        c.ResultadoPorId = null; c.ResultadoUtc = null;
        c.RecordatorioEnviado = fecha <= hoy.AddDays(1);
        await _context.SaveChangesAsync();
        await AvisarApoderadosAsync(c, "📅 Citación reprogramada", $"La citación obligatoria del {antes} se cambió al {Cuando(c)}. Motivo: {c.Motivo}. Confirma tu asistencia en AUKA.");
        TempData["SuccessMessage"] = "📅 Citación reprogramada. Se avisó al apoderado/a.";
        return AFicha(c.EstudianteId);
    }

    /// <summary>Acepta la fecha que propuso el apoderado/a.</summary>
    [Authorize(Roles = RolesCitan)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AceptarPropuesta(int id)
    {
        var c = await _context.Citaciones.FirstOrDefaultAsync(x => x.Id == id && x.Origen == Origen);
        if (c == null) return NotFound();
        if (!PuedeGestionar(c)) return RedirectToAction("AccesoDenegado", "Account");
        if (c.Estado != EstadoCitacion.OtraFecha || c.FechaPropuesta == null) { TempData["Error"] = "No hay una fecha propuesta para aceptar."; return AFicha(c.EstudianteId); }
        var hoy = AsistenciaController.Hoy;
        if (c.FechaPropuesta < hoy) { TempData["Error"] = "La fecha propuesta ya pasó. Reprográmala con otra fecha."; return AFicha(c.EstudianteId); }
        c.Fecha = c.FechaPropuesta.Value;
        if (c.HoraPropuesta != null) c.Hora = c.HoraPropuesta;
        c.Estado = EstadoCitacion.Confirmada;
        c.Reprogramaciones++;
        c.FechaPropuesta = null; c.HoraPropuesta = null;
        c.RecordatorioEnviado = c.Fecha <= hoy.AddDays(1);
        await _context.SaveChangesAsync();
        await AvisarApoderadosAsync(c, "📅 Nueva fecha aceptada", $"El colegio aceptó tu propuesta: la citación queda el {Cuando(c)}.");
        TempData["SuccessMessage"] = "✅ Fecha aceptada y confirmada. Se avisó al apoderado/a.";
        return AFicha(c.EstudianteId);
    }

    [Authorize(Roles = RolesCitan)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(int id)
    {
        var c = await _context.Citaciones.FirstOrDefaultAsync(x => x.Id == id && x.Origen == Origen);
        if (c == null) return NotFound();
        if (!PuedeGestionar(c)) return RedirectToAction("AccesoDenegado", "Account");
        if (c.Estado is EstadoCitacion.Realizada or EstadoCitacion.NoAsistio or EstadoCitacion.Cancelada) { TempData["Error"] = "Esta citación ya está cerrada."; return AFicha(c.EstudianteId); }
        c.Estado = EstadoCitacion.Cancelada;
        await _context.SaveChangesAsync();
        await AvisarApoderadosAsync(c, "📅 Citación cancelada", $"Se canceló la citación del {Cuando(c)}. No necesitas asistir.");
        TempData["SuccessMessage"] = "Citación cancelada. Se avisó al apoderado/a.";
        return AFicha(c.EstudianteId);
    }

    public sealed record FilaCitacion(Citacion C, string Alumno, string Curso, string CreadaPor);

    /// <summary>Mis citaciones (o todas, para dirección, UTP e inspectoría): próximas, por marcar y anteriores.</summary>
    [Authorize(Roles = RolesCitan)]
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var yo = UsuarioId();
        var esGeneral = User.IsInRole("Inspector") && await Auka.Web.Services.Acceso.EsInspectorGeneralAsync(_context, User);
        var esPatio = User.IsInRole("Inspector") && !esGeneral && !Supervisa && !User.IsInRole("Docente");
        var todas = Supervisa || esGeneral;
        var q = _context.Citaciones.AsNoTracking().Where(c => c.Origen == Origen);
        if (!todas) q = q.Where(c => c.CreadaPorId == yo);
        var lista = await q.OrderByDescending(c => c.Fecha).ThenByDescending(c => c.Hora).Take(200).ToListAsync();
        var est = lista.Select(c => c.EstudianteId).Distinct().ToList();
        var usu = lista.Select(c => c.CreadaPorId).Distinct().ToList();
        var nEst = await _context.Estudiantes.AsNoTracking().Where(e => est.Contains(e.Id) && e.Usuario != null)
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, C = e.Curso != null ? e.Curso.Nombre + " " + e.Curso.Letra : "" })
            .ToDictionaryAsync(e => e.Id, e => (e.N, e.C));
        var nUsu = await _context.Usuarios.AsNoTracking().Where(u => usu.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(u => u.Id, u => u.N);
        ViewBag.Todas = todas;
        ViewBag.EsPatio = esPatio;
        ViewBag.CitaDesdeLista = Supervisa || esGeneral;
        ViewBag.VeReuniones = Supervisa || User.IsInRole("Docente");
        if (Supervisa || esGeneral || esPatio)
        {
            ViewBag.Alumnos = await AlumnosAsync();
            var sq = _context.SolicitudesCitacion.AsNoTracking().AsQueryable();
            if (esPatio) sq = sq.Where(s => s.SolicitadaPorId == yo);
            else sq = sq.Where(s => s.AtendidaUtc == null);
            var sols = await sq.OrderByDescending(s => s.Utc).Take(60).ToListAsync();
            var sEst = sols.Select(s => s.EstudianteId).Distinct().ToList();
            var sUsu = sols.Select(s => s.SolicitadaPorId).Distinct().ToList();
            var nE = await _context.Estudiantes.AsNoTracking().Where(e => sEst.Contains(e.Id) && e.Usuario != null)
                .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, C = e.Curso != null ? e.Curso.Nombre + " " + e.Curso.Letra : "" }).ToListAsync();
            var nU = await _context.Usuarios.AsNoTracking().Where(u => sUsu.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToListAsync();
            ViewBag.Solicitudes = sols.Select(s => new FilaSolicitud(s, nE.FirstOrDefault(x => x.Id == s.EstudianteId)?.N ?? "—", (nE.FirstOrDefault(x => x.Id == s.EstudianteId)?.C ?? "").Trim(),
                nU.FirstOrDefault(x => x.Id == s.SolicitadaPorId)?.N ?? "—")).ToList();
        }
        return View(lista.Select(c => new FilaCitacion(c, nEst.GetValueOrDefault(c.EstudianteId).N ?? "—", (nEst.GetValueOrDefault(c.EstudianteId).C ?? "").Trim(), nUsu.GetValueOrDefault(c.CreadaPorId, "—"))).ToList());
    }

    // ================================================================ Apoderado/a
    [Authorize(Roles = "Apoderado")]
    [HttpGet]
    public async Task<IActionResult> Familia(int? estudianteId)
    {
        var yo = UsuarioId();
        var hijos = await _context.EstudiantesApoderados.AsNoTracking().Where(v => v.Apoderado != null && v.Apoderado.UsuarioId == yo && v.Estudiante != null && v.Estudiante.Usuario != null)
            .Select(v => new OpcionVm(v.EstudianteId, v.Estudiante!.Usuario!.Nombre + " " + v.Estudiante.Usuario.Apellido)).ToListAsync();
        var ids = hijos.Select(h => h.Id).ToList();
        var q = _context.Citaciones.AsNoTracking().Where(c => c.Origen == Origen && ids.Contains(c.EstudianteId));
        if (estudianteId is int e && ids.Contains(e)) q = q.Where(c => c.EstudianteId == e);
        var lista = await q.OrderByDescending(c => c.Fecha).Take(60).ToListAsync();
        ViewBag.Hijos = hijos.ToDictionary(h => h.Id, h => h.Nombre);
        return View(lista);
    }

    [Authorize(Roles = "Apoderado")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Responder(int id, string accion, DateOnly? fecha, TimeOnly? hora, string? comentario)
    {
        var yo = UsuarioId();
        var c = await _context.Citaciones.Include(x => x.Estudiante).ThenInclude(x => x!.Usuario).FirstOrDefaultAsync(x => x.Id == id && x.Origen == Origen);
        if (c == null || !await _context.EstudiantesApoderados.AnyAsync(v => v.EstudianteId == c.EstudianteId && v.Apoderado != null && v.Apoderado.UsuarioId == yo))
            return NotFound();
        var volver = RedirectToAction(nameof(Familia), new { estudianteId = c.EstudianteId });
        var hoy = AsistenciaController.Hoy;
        if (c.Fecha < hoy || c.Estado is not (EstadoCitacion.Pendiente or EstadoCitacion.Confirmada))
        {
            TempData["Error"] = "Esta citación ya no se puede responder.";
            return volver;
        }
        var alumno = c.Estudiante?.Usuario == null ? "el alumno/a" : $"{c.Estudiante.Usuario.Nombre} {c.Estudiante.Usuario.Apellido}";
        string titulo, mensaje;
        if (accion == "confirmar")
        {
            c.Estado = EstadoCitacion.Confirmada;
            titulo = "📅 Citación confirmada";
            mensaje = $"{User.Identity?.Name} confirmó que asistirá a la citación del {Cuando(c)} ({alumno}).";
            TempData["SuccessMessage"] = "✅ Confirmaste tu asistencia. Te recordaremos el día anterior.";
        }
        else if (accion == "otra")
        {
            comentario = (comentario ?? "").Trim();
            if (fecha == null || fecha < hoy) { TempData["Error"] = "Elige una fecha desde hoy para proponerla."; return volver; }
            if (comentario.Length < 3) { TempData["Error"] = "Cuéntanos brevemente por qué no puedes ese día."; return volver; }
            c.Estado = EstadoCitacion.OtraFecha;
            c.FechaPropuesta = fecha; c.HoraPropuesta = hora;
            c.Respuesta = comentario.Length > 300 ? comentario[..300] : comentario;
            titulo = "📅 El apoderado/a propone otra fecha";
            mensaje = $"{User.Identity?.Name} no puede el {Cuando(c)} ({alumno}) y propone el {fecha.Value.ToString("dddd d 'de' MMMM", Cl)}"
                + (hora != null ? $" a las {hora:HH\\:mm}" : "") + $". Motivo: {c.Respuesta}. Acéptala o reprograma desde la ficha del alumno/a.";
            TempData["SuccessMessage"] = "Enviamos tu propuesta. Te avisaremos cuando el colegio responda. Recuerda que la citación es obligatoria.";
        }
        else return BadRequest();
        c.ConfirmadaEnUtc = DateTime.UtcNow;
        c.ConfirmadaPorId = yo;
        await _context.SaveChangesAsync();
        try { await _notif.NotificarAsync(new[] { c.CreadaPorId }, titulo, mensaje, $"/Cursos/Ficha/{c.EstudianteId}#citaciones"); } catch { }
        return volver;
    }
}
