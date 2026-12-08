using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Reuniones de apoderados/as por curso (Decreto 327: derecho a ser informados y a participar).
/// - Agenda: el profesor/a jefe de su curso, o la UTP, dirección o administración en cualquier curso.
/// - Aviso a las familias en AUKA y por correo; recordatorio el día anterior (aviso de las 00:00).
/// - Las familias responden "Asistiré" o "No podré" (el suplente puede ir por el titular).
/// - El día de la reunión se pasa lista por familia y se escribe el acta, que ven los apoderados/as del curso.
/// - La dirección ve el % de asistencia de apoderados/as por curso.
/// </summary>
[Authorize]
public class ReunionesController : Controller
{
    private readonly ApplicationDbContext _context;
    public ReunionesController(ApplicationDbContext context) { _context = context; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private bool EsDireccion => User.IsInRole("UTP") || User.IsInRole("Director") || User.IsInRole("SuperAdmin");
    private static string Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length > max ? s[..max] : s; }

    private async Task<bool> PuedeGestionarAsync(int cursoId) =>
        EsDireccion || await _context.Cursos.AnyAsync(c => c.Id == cursoId && c.ProfesorJefeId == UsuarioId());

    private async Task<List<(int Id, string Nombre)>> CursosQueGestionaAsync()
    {
        var yo = UsuarioId(); var anio = DateTime.Now.Year;
        var q = _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio && c.Nombre != "Pacientes");
        if (!EsDireccion) q = q.Where(c => c.ProfesorJefeId == yo);
        return (await q.ToListAsync()).OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).Select(c => (c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList();
    }

    public sealed record FilaReunionVm(ReunionApoderados R, string Curso, int Familias, int Confirman, int NoPueden, int Asistieron);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("Apoderado") && !User.IsInRole("Docente") && !EsDireccion) return RedirectToAction(nameof(Familia));
        var cursos = await CursosQueGestionaAsync();
        if (cursos.Count == 0 && !EsDireccion)
        {
            TempData["Error"] = "Las reuniones de apoderados las agenda el profesor/a jefe de cada curso (o la UTP y dirección).";
            return RedirectToAction("Index", "Home");
        }
        var ids = cursos.Select(c => c.Id).ToList();
        var reuniones = await _context.ReunionesApoderados.AsNoTracking().Where(r => ids.Contains(r.CursoId)).OrderByDescending(r => r.FechaHoraUtc).Take(200).ToListAsync();
        var rids = reuniones.Select(r => r.Id).ToList();
        var resp = await _context.AsistenciasReunion.AsNoTracking().Where(a => rids.Contains(a.ReunionId)).ToListAsync();
        var familias = await _context.Estudiantes.AsNoTracking().Where(e => ids.Contains(e.CursoId)).GroupBy(e => e.CursoId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var nombre = cursos.ToDictionary(c => c.Id, c => c.Nombre);
        ViewBag.Filas = reuniones.Select(r =>
        {
            var l = resp.Where(a => a.ReunionId == r.Id).ToList();
            return new FilaReunionVm(r, nombre.GetValueOrDefault(r.CursoId, "Curso"), familias.GetValueOrDefault(r.CursoId), l.Count(a => a.Respuesta == "Asistire"), l.Count(a => a.Respuesta == "NoPodre"), l.Count(a => a.Asistio == true));
        }).ToList();
        // % de asistencia de apoderados/as por curso (reuniones realizadas del año)
        ViewBag.PorCurso = cursos.Select(c =>
        {
            var hechas = reuniones.Where(r => r.CursoId == c.Id && r.Estado == EstadoReunion.Realizada).Select(r => r.Id).ToList();
            var posibles = hechas.Count * familias.GetValueOrDefault(c.Id);
            var vinieron = resp.Count(a => hechas.Contains(a.ReunionId) && a.Asistio == true);
            return (c.Nombre, Reuniones: hechas.Count, Pct: posibles == 0 ? (decimal?)null : Math.Floor(vinieron * 1000m / posibles) / 10m);
        }).ToList();
        ViewBag.Cursos = cursos.Select(c => new OpcionVm(c.Id, c.Nombre)).ToList();
        ViewBag.EsDireccion = EsDireccion;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(int cursoId, string? titulo, DateOnly? fecha, TimeOnly? hora, string? lugar, string? enlace, string? temas)
    {
        if (!await PuedeGestionarAsync(cursoId)) return RedirectToAction("AccesoDenegado", "Account");
        if (fecha == null || hora == null) { TempData["Error"] = "Elige la fecha y la hora."; return RedirectToAction(nameof(Index)); }
        var cuando = HoraChile.AUtc(fecha.Value.ToDateTime(hora.Value));
        if (cuando < DateTime.UtcNow) { TempData["Error"] = "La fecha ya pasó."; return RedirectToAction(nameof(Index)); }
        lugar = Corta(lugar, 120); enlace = Corta(enlace, 300);
        if (enlace.Length > 0 && !(Uri.TryCreate(enlace, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http"))) { TempData["Error"] = "El enlace debe empezar con https://"; return RedirectToAction(nameof(Index)); }
        if (lugar.Length == 0 && enlace.Length == 0) { TempData["Error"] = "Escribe el lugar o el enlace de la reunión en línea."; return RedirectToAction(nameof(Index)); }
        var r = new ReunionApoderados
        {
            CursoId = cursoId, Titulo = Corta(titulo, 120) is { Length: > 0 } t ? t : "Reunión de apoderados", FechaHoraUtc = cuando,
            Lugar = lugar.Length > 0 ? lugar : null, EnlaceEnLinea = enlace.Length > 0 ? enlace : null, Temas = Corta(temas, 2000) is { Length: > 0 } tm ? tm : null,
            CreadoPorId = UsuarioId(), CreadoUtc = DateTime.UtcNow
        };
        _context.ReunionesApoderados.Add(r);
        await _context.SaveChangesAsync();
        var curso = await _context.Cursos.AsNoTracking().Where(c => c.Id == cursoId).Select(c => c.Nombre + " " + c.Letra).FirstAsync();
        var n = await AvisarFamiliasAsync(cursoId, $"👪 {r.Titulo} · {curso.Trim()}",
            $"{HoraChile.ALocal(r.FechaHoraUtc):dddd d 'de' MMMM 'a las' HH:mm}".Replace("  ", " ") + (r.Lugar != null ? $", en {r.Lugar}" : ", en línea") + ". Confirma si asistirás.", $"/Reuniones/Familia", conCorreo: true);
        TempData["SuccessMessage"] = $"Reunión agendada. Se avisó a {n} apoderado/a(s) en AUKA y por correo.";
        return RedirectToAction(nameof(Ver), new { id = r.Id });
    }

    /// <summary>Aviso a los apoderados/as del curso. Con correo: queda en la cola de reintentos, que lo envía en minutos.</summary>
    private async Task<int> AvisarFamiliasAsync(int cursoId, string titulo, string mensaje, string enlace, bool conCorreo)
    {
        var usuarios = await _context.EstudiantesApoderados.AsNoTracking()
            .Where(x => x.Estudiante != null && x.Estudiante.CursoId == cursoId && x.Apoderado != null && x.Apoderado.Usuario != null && x.Apoderado.Usuario.Activo)
            .Select(x => x.Apoderado!.Usuario!).Distinct().ToListAsync();
        foreach (var u in usuarios.GroupBy(u => u.Id).Select(g => g.First()))
        {
            var destinos = conCorreo ? NotificacionService.Destinos(u) : new List<string>();
            _context.Notificaciones.Add(new Notificacion
            {
                UsuarioId = u.Id, Titulo = titulo, Mensaje = Corta(mensaje, 400), Enlace = enlace,
                CorreoDestino = destinos.Count > 0 ? string.Join(";", destinos) : null,
                EstadoCorreo = destinos.Count == 0 ? EstadoEnvioCorreo.SinCorreo : EstadoEnvioCorreo.Fallido
            });
        }
        await _context.SaveChangesAsync();
        return usuarios.Select(u => u.Id).Distinct().Count();
    }

    public sealed record FamiliaFilaVm(int EstudianteId, string Alumno, string Apoderados, AsistenciaReunion? A);

    [HttpGet]
    public async Task<IActionResult> Ver(int id)
    {
        var r = await _context.ReunionesApoderados.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        if (!await PuedeGestionarAsync(r.CursoId)) return RedirectToAction("AccesoDenegado", "Account");
        var resp = await _context.AsistenciasReunion.AsNoTracking().Where(a => a.ReunionId == id).ToDictionaryAsync(a => a.EstudianteId);
        var alumnos = await _context.Estudiantes.AsNoTracking().Where(e => e.CursoId == r.CursoId && e.Usuario != null)
            .Select(e => new { e.Id, A = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, Apo = e.Apoderados.Where(x => x.Apoderado != null && x.Apoderado.Usuario != null).Select(x => x.Apoderado!.Usuario!.Nombre + " " + x.Apoderado.Usuario.Apellido).ToList() })
            .ToListAsync();
        ViewBag.Familias = alumnos.OrderBy(a => a.A).Select(a => new FamiliaFilaVm(a.Id, a.A, string.Join(" · ", a.Apo), resp.GetValueOrDefault(a.Id))).ToList();
        ViewBag.Curso = await _context.Cursos.AsNoTracking().Where(c => c.Id == r.CursoId).Select(c => c.Nombre + " " + c.Letra).FirstAsync();
        return View(r);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PasarLista(int id, IFormCollection form)
    {
        var r = await _context.ReunionesApoderados.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        if (!await PuedeGestionarAsync(r.CursoId)) return RedirectToAction("AccesoDenegado", "Account");
        if (r.Estado == EstadoReunion.Cancelada) return RedirectToAction(nameof(Ver), new { id });
        if (HoraChile.ALocal(r.FechaHoraUtc).Date > HoraChile.ALocal(DateTime.UtcNow).Date) { TempData["Error"] = "La lista se pasa el día de la reunión."; return RedirectToAction(nameof(Ver), new { id }); }
        var alumnos = await _context.Estudiantes.AsNoTracking().Where(e => e.CursoId == r.CursoId).Select(e => e.Id).ToListAsync();
        var filas = await _context.AsistenciasReunion.Where(a => a.ReunionId == id).ToDictionaryAsync(a => a.EstudianteId);
        foreach (var est in alumnos)
        {
            var valor = form[$"q_{est}"].ToString();
            if (!filas.TryGetValue(est, out var a)) { a = new AsistenciaReunion { ReunionId = id, EstudianteId = est }; _context.AsistenciasReunion.Add(a); }
            a.Asistio = valor is "Titular" or "Suplente" or "Otro adulto";
            a.Quien = a.Asistio == true ? valor : null;
        }
        r.Estado = EstadoReunion.Realizada;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Lista guardada. Ahora puedes escribir el acta.";
        return Redirect(Url.Action(nameof(Ver), new { id }) + "#acta");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarActa(int id, string? acta)
    {
        var r = await _context.ReunionesApoderados.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        if (!await PuedeGestionarAsync(r.CursoId)) return RedirectToAction("AccesoDenegado", "Account");
        if (r.Estado == EstadoReunion.Cancelada) return RedirectToAction(nameof(Ver), new { id });
        if (HoraChile.ALocal(r.FechaHoraUtc).Date > HoraChile.ALocal(DateTime.UtcNow).Date) { TempData["Error"] = "El acta se escribe el día de la reunión o después."; return RedirectToAction(nameof(Ver), new { id }); }
        acta = Corta(acta, 6000);
        if (acta.Length < 10) { TempData["Error"] = "Escribe los acuerdos de la reunión."; return Redirect(Url.Action(nameof(Ver), new { id }) + "#acta"); }
        var primera = r.Acta == null;
        r.Acta = acta; r.ActaUtc = DateTime.UtcNow; r.Estado = EstadoReunion.Realizada;
        await _context.SaveChangesAsync();
        if (primera) await AvisarFamiliasAsync(r.CursoId, $"📄 Acta disponible: {r.Titulo}", "Ya puedes leer los acuerdos de la reunión.", "/Reuniones/Familia", conCorreo: false);
        TempData["SuccessMessage"] = "Acta guardada. La ven los apoderados/as del curso.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(int id, string? motivo)
    {
        var r = await _context.ReunionesApoderados.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        if (!await PuedeGestionarAsync(r.CursoId)) return RedirectToAction("AccesoDenegado", "Account");
        if (r.Estado != EstadoReunion.Programada) return RedirectToAction(nameof(Ver), new { id });
        motivo = Corta(motivo, 200);
        if (motivo.Length < 5) { TempData["Error"] = "Escribe el motivo: se les informa a las familias."; return RedirectToAction(nameof(Ver), new { id }); }
        r.Estado = EstadoReunion.Cancelada;
        await _context.SaveChangesAsync();
        await AvisarFamiliasAsync(r.CursoId, $"❌ Reunión cancelada: {r.Titulo}", $"La reunión del {HoraChile.Texto(r.FechaHoraUtc)} se canceló. Motivo: {motivo}", "/Reuniones/Familia", conCorreo: true);
        TempData["SuccessMessage"] = "Reunión cancelada y avisada a las familias.";
        return RedirectToAction(nameof(Index));
    }

    // ================================================================ Familia
    public sealed record ReunionFamiliaVm(ReunionApoderados R, string Curso, int EstudianteId, string Alumno, AsistenciaReunion? A);

    [HttpGet]
    [Authorize(Roles = "Apoderado")]
    public async Task<IActionResult> Familia()
    {
        var yo = UsuarioId();
        var hijos = await _context.EstudiantesApoderados.AsNoTracking()
            .Where(x => x.Apoderado != null && x.Apoderado.UsuarioId == yo && x.Estudiante != null && x.Estudiante.Usuario != null && x.Estudiante.Curso != null)
            .Select(x => new { x.EstudianteId, x.Estudiante!.CursoId, N = x.Estudiante.Usuario!.Nombre, C = x.Estudiante.Curso!.Nombre + " " + x.Estudiante.Curso.Letra }).Distinct().ToListAsync();
        var cursos = hijos.Select(h => h.CursoId).Distinct().ToList();
        var desde = DateTime.UtcNow.AddDays(-120);
        var reuniones = await _context.ReunionesApoderados.AsNoTracking().Where(r => cursos.Contains(r.CursoId) && r.FechaHoraUtc >= desde).OrderByDescending(r => r.FechaHoraUtc).ToListAsync();
        var rids = reuniones.Select(r => r.Id).ToList(); var hids = hijos.Select(h => h.EstudianteId).ToList();
        var resp = await _context.AsistenciasReunion.AsNoTracking().Where(a => rids.Contains(a.ReunionId) && hids.Contains(a.EstudianteId)).ToListAsync();
        var lista = new List<ReunionFamiliaVm>();
        foreach (var r in reuniones)
            foreach (var h in hijos.Where(h => h.CursoId == r.CursoId))
                lista.Add(new ReunionFamiliaVm(r, h.C.Trim(), h.EstudianteId, h.N, resp.FirstOrDefault(a => a.ReunionId == r.Id && a.EstudianteId == h.EstudianteId)));
        return View(lista);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Apoderado")]
    public async Task<IActionResult> Responder(int reunionId, int estudianteId, string? respuesta, string? motivo)
    {
        var yo = UsuarioId();
        var r = await _context.ReunionesApoderados.AsNoTracking().FirstOrDefaultAsync(x => x.Id == reunionId);
        if (r == null) return NotFound();
        if (!await _context.EstudiantesApoderados.AnyAsync(x => x.EstudianteId == estudianteId && x.Apoderado != null && x.Apoderado.UsuarioId == yo && x.Estudiante != null && x.Estudiante.CursoId == r.CursoId))
            return RedirectToAction("AccesoDenegado", "Account");
        if (r.Estado != EstadoReunion.Programada || r.FechaHoraUtc < DateTime.UtcNow) { TempData["Error"] = "Esa reunión ya no recibe respuestas."; return RedirectToAction(nameof(Familia)); }
        respuesta = respuesta == "NoPodre" ? "NoPodre" : "Asistire";
        motivo = Corta(motivo, 300);
        if (respuesta == "NoPodre" && motivo.Length < 3) { TempData["Error"] = "Cuéntale al profesor/a jefe por qué no podrás asistir."; return RedirectToAction(nameof(Familia)); }
        var a = await _context.AsistenciasReunion.FirstOrDefaultAsync(x => x.ReunionId == reunionId && x.EstudianteId == estudianteId);
        if (a == null) { a = new AsistenciaReunion { ReunionId = reunionId, EstudianteId = estudianteId }; _context.AsistenciasReunion.Add(a); }
        a.Respuesta = respuesta; a.Motivo = respuesta == "NoPodre" ? motivo : null; a.RespondioId = yo; a.RespondioUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = respuesta == "Asistire" ? "✅ Confirmaste tu asistencia. ¡Te esperamos!" : "Avisaste que no podrás asistir. El acta quedará disponible aquí.";
        return RedirectToAction(nameof(Familia));
    }
}
