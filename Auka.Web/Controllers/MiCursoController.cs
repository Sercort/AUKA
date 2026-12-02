using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// "Mi curso" para el alumno/a y el apoderado/a (uno por cada hijo/a): asistencia del curso en el mes, profesor/a jefe,
/// compañeros/as solo con su nombre y "Pedir una cita". El apoderado/a la pide al profesor/a jefe (le llega el aviso con
/// sus datos de contacto); el alumno/a la pide desde "Pedir ayuda".
/// </summary>
[Authorize(Roles = "Estudiante,Apoderado")]
public class MiCursoController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly INotificacionService _notif;
    public MiCursoController(ApplicationDbContext context, INotificacionService notif) { _context = context; _notif = notif; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }

    public sealed record MiCursoVm(List<OpcionVm> Hijos, int EstudianteId, string Curso, int CursoId, string? Jefe, string? JefeCorreo,
        decimal? AsistenciaMes, string Mes, List<string> Companeros, bool EsApoderado);

    /// <summary>Alumnos/as que puede ver quien entra: el propio alumno/a, o los pupilos del apoderado/a.</summary>
    private async Task<List<Estudiante>> MisAlumnosAsync()
    {
        var yo = UsuarioId();
        var q = _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso).ThenInclude(c => c!.ProfesorJefe);
        var lista = User.IsInRole("Estudiante")
            ? await q.Where(e => e.UsuarioId == yo).ToListAsync()
            : await q.Where(e => e.Apoderados.Any(a => a.Apoderado != null && a.Apoderado.UsuarioId == yo)).ToListAsync();
        return lista.Where(e => e.Usuario != null && e.Curso != null).OrderBy(e => e.Usuario!.Nombre).ToList();
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? estudianteId)
    {
        var mios = await MisAlumnosAsync();
        if (mios.Count == 0) return RedirectToAction("Index", "Home");
        var e = mios.FirstOrDefault(x => x.Id == estudianteId) ?? mios[0];
        var c = e.Curso!;
        var hoy = AsistenciaController.Hoy;
        var ini = AsistenciaController.DiaUtc(new DateOnly(hoy.Year, hoy.Month, 1)).AddHours(-12);
        // Asistencia del curso en el mes, por día (un día cuenta presente si el alumno/a estuvo en alguna clase)
        var reg = await _context.Asistencias.AsNoTracking().Where(a => a.CursoId == c.Id && a.Fecha >= ini)
            .Select(a => new { a.EstudianteId, a.Fecha, a.Estado }).ToListAsync();
        var dias = reg.GroupBy(a => (a.EstudianteId, a.Fecha.Date)).ToList();
        decimal? pct = dias.Count == 0 ? null
            : Promocion.Pct(dias.Count(g => g.Any(a => a.Estado == EstadoAsistencia.Presente || a.Estado == EstadoAsistencia.Atrasado)), dias.Count);
        var companeros = await _context.Estudiantes.AsNoTracking()
            .Where(x => x.CursoId == c.Id && x.Usuario != null && x.Usuario.Activo)
            .OrderBy(x => x.Usuario!.Nombre).Select(x => x.Usuario!.Nombre + " " + x.Usuario.Apellido).ToListAsync();
        var jefe = c.ProfesorJefe;
        var correo = jefe?.Email is string m && !m.EndsWith("auka.cl", StringComparison.OrdinalIgnoreCase) ? m : null;
        var mes = new DateTime(hoy.Year, hoy.Month, 1).ToString("MMMM", new System.Globalization.CultureInfo("es-CL"));
        return View(new MiCursoVm(mios.Select(x => new OpcionVm(x.Id, x.Usuario!.Nombre)).ToList(), e.Id, (c.Nombre + " " + c.Letra).Trim(), c.Id,
            jefe == null ? null : jefe.Nombre + " " + jefe.Apellido, correo, pct, mes, companeros, User.IsInRole("Apoderado")));
    }

    /// <summary>El apoderado/a pide una cita al profesor/a jefe: le llega un aviso con el motivo, cuándo le acomoda y cómo contactarlo.</summary>
    [Authorize(Roles = "Apoderado")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PedirCita(int estudianteId, string? motivo, string? cuando)
    {
        var e = (await MisAlumnosAsync()).FirstOrDefault(x => x.Id == estudianteId);
        if (e?.Curso?.ProfesorJefeId is not int jefe) { TempData["Error"] = "El curso aún no tiene profesor/a jefe asignado."; return RedirectToAction(nameof(Index), new { estudianteId }); }
        motivo = (motivo ?? "").Trim();
        if (motivo.Length < 3) { TempData["Error"] = "Escribe el motivo de la cita."; return RedirectToAction(nameof(Index), new { estudianteId }); }
        var yo = await _context.Usuarios.AsNoTracking().FirstAsync(u => u.Id == UsuarioId());
        var fono = await _context.Apoderados.AsNoTracking().Where(a => a.UsuarioId == yo.Id).Select(a => a.TelefonoContacto).FirstOrDefaultAsync();
        var contacto = string.Join(" · ", new[] { string.IsNullOrWhiteSpace(fono) ? null : "📞 " + fono, yo.Email.EndsWith("auka.cl", StringComparison.OrdinalIgnoreCase) ? null : "✉️ " + yo.Email }.Where(x => x != null));
        var msg = $"{yo.Nombre} {yo.Apellido}, apoderado/a de {e.Usuario!.Nombre} {e.Usuario.Apellido}, pide una cita. Motivo: {Corta(motivo, 400)}."
            + (string.IsNullOrWhiteSpace(cuando) ? "" : $" Le acomoda: {Corta(cuando.Trim(), 200)}.")
            + (contacto.Length > 0 ? $" Contacto: {contacto}." : "");
        try { await _notif.NotificarAsync(new[] { jefe }, "📅 Un apoderado/a pide una cita", msg, $"/Cursos/Ficha/{e.Id}"); }
        catch { TempData["Error"] = "No se pudo enviar el aviso. Intenta de nuevo."; return RedirectToAction(nameof(Index), new { estudianteId }); }
        TempData["SuccessMessage"] = "📅 Listo: tu profesor/a jefe recibió tu pedido y te contactará para acordar el día.";
        return RedirectToAction(nameof(Index), new { estudianteId });
    }

    private static string Corta(string s, int max) => s.Length > max ? s[..max] : s;
}
