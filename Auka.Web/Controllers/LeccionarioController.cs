using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Leccionario: "¿Qué se vio hoy?". El profesor/a de la clase (o su reemplazo) lo escribe antes (programado), durante
/// o después de la clase; finalizar la clase no lo cierra y nunca toca la asistencia. No es obligatorio.
/// Lo ven: el personal en el libro de clases y los alumnos/as del curso desde el mismo día.
/// </summary>
[Authorize]
public class LeccionarioController : Controller
{
    private readonly ApplicationDbContext _context;
    public LeccionarioController(ApplicationDbContext context) => _context = context;

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }

    public const int DiasParaProgramar = 30;   // se puede dejar escrito hasta un mes antes

    /// <summary>¿Quién hace esta clase ese día? (reemplazo asignado por la UTP, o el profesor/a del horario)</summary>
    public static async Task<int?> ProfesorDeAsync(ApplicationDbContext db, int cursoId, int bloqueId, DateOnly dia)
    {
        var f = AsistenciaController.DiaUtc(dia);
        var reemplazo = await db.ReemplazosClase.AsNoTracking().Where(r => r.CursoId == cursoId && r.BloqueJornadaId == bloqueId && r.Fecha == f)
            .OrderByDescending(r => r.CreadoUtc).Select(r => (int?)r.ProfesorId).FirstOrDefaultAsync();
        if (reemplazo != null) return reemplazo;
        var dow = (int)dia.DayOfWeek;
        return await db.ClasesHorario.AsNoTracking().Where(c => c.CursoId == cursoId && c.BloqueJornadaId == bloqueId && c.Dia == dow)
            .Select(c => c.ProfesorId).FirstOrDefaultAsync();
    }

    /// <summary>Guarda (o borra, si viene vacío) el leccionario de una clase. Lo usan este controlador y la lista de asistencia.</summary>
    public static async Task<bool> GuardarAsync(ApplicationDbContext db, int colegioId, int cursoId, int bloqueId, DateOnly dia, int usuarioId, string? contenido, string? actividad)
    {
        contenido = (contenido ?? "").Trim();
        actividad = (actividad ?? "").Trim();
        if (contenido.Length > 1000) contenido = contenido[..1000];
        if (actividad.Length > 1000) actividad = actividad[..1000];
        var f = AsistenciaController.DiaUtc(dia);
        var reg = await db.RegistrosLeccionario.FirstOrDefaultAsync(r => r.CursoId == cursoId && r.BloqueJornadaId == bloqueId && r.Fecha == f);
        if (contenido.Length == 0 && actividad.Length == 0)
        {
            if (reg != null) { db.RegistrosLeccionario.Remove(reg); await db.SaveChangesAsync(); }
            return false;
        }
        if (contenido.Length == 0) contenido = "—";
        var dow = (int)dia.DayOfWeek;
        var asig = await db.ClasesHorario.AsNoTracking().Where(c => c.CursoId == cursoId && c.BloqueJornadaId == bloqueId && c.Dia == dow)
            .Select(c => c.Asignatura).FirstOrDefaultAsync() ?? "Clase";
        if (reg == null)
        {
            db.RegistrosLeccionario.Add(new RegistroLeccionario
            {
                ColegioId = colegioId, CursoId = cursoId, BloqueJornadaId = bloqueId, Fecha = f, Asignatura = asig,
                ProfesorId = usuarioId, Contenido = contenido, Actividad = actividad.Length == 0 ? null : actividad, CreadoUtc = DateTime.UtcNow
            });
        }
        else
        {
            reg.Contenido = contenido;
            reg.Actividad = actividad.Length == 0 ? null : actividad;
            reg.Asignatura = asig;
            reg.ProfesorId = usuarioId;
            reg.ModificadoUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
        return true;
    }

    private async Task<bool> PuedeEscribirAsync(int cursoId, int bloqueId, DateOnly dia) =>
        User.IsInRole("UTP") || (User.IsInRole("Docente") && await ProfesorDeAsync(_context, cursoId, bloqueId, dia) == UsuarioId());

    [Authorize(Roles = "Docente,UTP")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Guardar(int cursoId, int bloqueId, DateOnly fecha, string? contenido, string? actividad, string? volver)
    {
        var hoy = AsistenciaController.Hoy;
        if (fecha > hoy.AddDays(DiasParaProgramar) || fecha.Year < hoy.Year - 1)
        {
            TempData["Error"] = $"Se puede escribir desde el año pasado hasta {DiasParaProgramar} días adelante.";
            return Volver(volver, cursoId, bloqueId, fecha);
        }
        if (!await PuedeEscribirAsync(cursoId, bloqueId, fecha))
        {
            TempData["Error"] = "Solo el profesor/a de esa clase (o su reemplazo) puede escribir lo que se vio.";
            return Volver(volver, cursoId, bloqueId, fecha);
        }
        var hay = await GuardarAsync(_context, ColegioId(), cursoId, bloqueId, fecha, UsuarioId(), contenido, actividad);
        TempData["SuccessMessage"] = hay
            ? (fecha > hoy ? "📝 Leccionario programado. Los alumnos/as lo verán ese día." : "📝 Guardado lo que se vio en la clase. La asistencia no se tocó.")
            : "Leccionario vacío: se quitó.";
        return Volver(volver, cursoId, bloqueId, fecha);
    }

    private IActionResult Volver(string? volver, int cursoId, int bloqueId, DateOnly fecha) => volver == "lista"
        ? RedirectToAction("Lista", "Asistencia", new { cursoId, bloqueId, fecha = fecha.ToString("yyyy-MM-dd") })
        : RedirectToAction(nameof(Index), new { semana = fecha.ToString("yyyy-MM-dd") });

    public sealed record ClaseVm(DateOnly Dia, int CursoId, string Curso, int BloqueId, TimeSpan Inicio, TimeSpan Fin, string Asignatura, bool Reemplazo, RegistroLeccionario? Registro);

    /// <summary>Mis clases de la semana, con lo que se vio (o lo programado). Sirve para escribir al final del día o dejarlo listo antes.</summary>
    [Authorize(Roles = "Docente")]
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? semana)
    {
        var yo = UsuarioId();
        var dia = semana ?? AsistenciaController.Hoy;
        var lunes = dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));
        var viernes = lunes.AddDays(4);
        var fl = AsistenciaController.DiaUtc(lunes); var fv = AsistenciaController.DiaUtc(viernes);
        var horario = await _context.ClasesHorario.AsNoTracking().Include(c => c.Curso).Include(c => c.Bloque)
            .Where(c => c.ProfesorId == yo && c.Curso != null && c.Bloque != null).ToListAsync();
        var reemplazos = await _context.ReemplazosClase.AsNoTracking().Where(r => r.Fecha >= fl && r.Fecha <= fv).ToListAsync();
        var cursos = await _context.Cursos.AsNoTracking().ToDictionaryAsync(c => c.Id, c => (c.Nombre + " " + c.Letra).Trim());
        var bloques = await _context.BloquesJornada.AsNoTracking().ToDictionaryAsync(b => b.Id);
        var lista = new List<(DateOnly Dia, int CursoId, int BloqueId, string Asig, bool Reemp)>();
        for (var d = lunes; d <= viernes; d = d.AddDays(1))
        {
            var dow = (int)d.DayOfWeek;
            var fd = AsistenciaController.DiaUtc(d);
            foreach (var c in horario.Where(c => c.Dia == dow))
            {
                // Si la UTP asignó un reemplazo para esa clase, ese día la hace otra persona
                var r = reemplazos.Where(x => x.CursoId == c.CursoId && x.BloqueJornadaId == c.BloqueJornadaId && x.Fecha == fd).OrderByDescending(x => x.CreadoUtc).FirstOrDefault();
                if (r == null || r.ProfesorId == yo) lista.Add((d, c.CursoId, c.BloqueJornadaId, c.Asignatura, false));
            }
            foreach (var r in reemplazos.Where(x => x.Fecha == fd && x.ProfesorId == yo))
            {
                if (lista.Any(x => x.Dia == d && x.CursoId == r.CursoId && x.BloqueId == r.BloqueJornadaId)) continue;
                var asig = await _context.ClasesHorario.AsNoTracking().Where(c => c.CursoId == r.CursoId && c.BloqueJornadaId == r.BloqueJornadaId && c.Dia == dow)
                    .Select(c => c.Asignatura).FirstOrDefaultAsync() ?? "Clase";
                lista.Add((d, r.CursoId, r.BloqueJornadaId, asig, true));
            }
        }
        var cursoIds = lista.Select(x => x.CursoId).Distinct().ToList();
        var regs = await _context.RegistrosLeccionario.AsNoTracking().Where(r => cursoIds.Contains(r.CursoId) && r.Fecha >= fl && r.Fecha <= fv).ToListAsync();
        var vm = lista.Where(x => bloques.ContainsKey(x.BloqueId))
            .Select(x => new ClaseVm(x.Dia, x.CursoId, cursos.GetValueOrDefault(x.CursoId, "Curso"), x.BloqueId, bloques[x.BloqueId].HoraInicio, bloques[x.BloqueId].HoraFin, x.Asig, x.Reemp,
                regs.FirstOrDefault(r => r.CursoId == x.CursoId && r.BloqueJornadaId == x.BloqueId && r.Fecha == AsistenciaController.DiaUtc(x.Dia))))
            .OrderBy(x => x.Dia).ThenBy(x => x.Inicio).ToList();
        ViewBag.Lunes = lunes;
        return View(vm);
    }

    public sealed record VistaAlumnoVm(DateOnly Dia, string Asignatura, TimeSpan Inicio, string Contenido, string? Actividad);

    /// <summary>El alumno/a ve lo que se vio en cada asignatura de su curso (desde el mismo día; nunca lo programado a futuro).</summary>
    [Authorize(Roles = "Estudiante")]
    [HttpGet]
    public async Task<IActionResult> Alumno()
    {
        var yo = UsuarioId();
        var cursoId = await _context.Estudiantes.AsNoTracking().Where(e => e.UsuarioId == yo).Select(e => e.CursoId).FirstOrDefaultAsync();
        ViewBag.Lista = await DelCursoAsync(_context, cursoId, 14);
        return View();
    }

    /// <summary>Lo visto en un curso en los últimos días (hasta hoy).</summary>
    public static async Task<List<VistaAlumnoVm>> DelCursoAsync(ApplicationDbContext db, int cursoId, int dias)
    {
        var hoy = AsistenciaController.Hoy;
        var desde = AsistenciaController.DiaUtc(hoy.AddDays(-dias));
        var hasta = AsistenciaController.DiaUtc(hoy);
        var regs = await db.RegistrosLeccionario.AsNoTracking().Where(r => r.CursoId == cursoId && r.Fecha >= desde && r.Fecha <= hasta).ToListAsync();
        var bloques = await db.BloquesJornada.AsNoTracking().Where(b => regs.Select(r => r.BloqueJornadaId).Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.HoraInicio);
        return regs.Select(r => new VistaAlumnoVm(DateOnly.FromDateTime(r.Fecha), r.Asignatura, bloques.GetValueOrDefault(r.BloqueJornadaId), r.Contenido, r.Actividad))
            .OrderByDescending(r => r.Dia).ThenBy(r => r.Inicio).ToList();
    }
}
