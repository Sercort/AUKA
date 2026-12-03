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

    /// <summary>¿Puede citar al apoderado/a de este alumno/a? Dirección, UTP, inspectoría, o un profesor/a del curso (jefe o de asignatura).</summary>
    public static async Task<bool> PuedeCitarAsync(ApplicationDbContext db, ClaimsPrincipal u, int estudianteId)
    {
        if (u.IsInRole("SuperAdmin") || u.IsInRole("Director") || u.IsInRole("UTP") || u.IsInRole("Inspector")) return true;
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

    private IActionResult AFicha(int estudianteId) => Redirect($"/Cursos/Ficha/{estudianteId}#citaciones");

    // ================================================================ Personal del colegio
    [Authorize(Roles = RolesCitan)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(int estudianteId, DateOnly fecha, TimeOnly? hora, string? lugar, string? motivo)
    {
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
        var todas = Supervisa || User.IsInRole("Inspector");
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
