using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Libro de clases de un curso: pestañas Nómina · Asistencia · Notas · Hoja de vida · Retiros · Situación final.
/// La nómina trae el semáforo de cada alumno/a (asistencia, notas y conducta). Cada punto se puede tocar para ver
/// por qué está de ese color y "Registrar apoyo": una alerta sin acción no sirve (Alerta Escuela, Perú).
/// Lo ve el personal del colegio: el docente, solo los cursos donde hace clases o es profesor/a jefe.
/// </summary>
[Authorize(Roles = "SuperAdmin,Director,UTP,Docente,Inspector,Orientadora")]
public class LibroController : Controller
{
    private readonly ApplicationDbContext _context;
    public LibroController(ApplicationDbContext context) => _context = context;

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private bool VeTodo => User.IsInRole("SuperAdmin") || User.IsInRole("Director") || User.IsInRole("UTP") || User.IsInRole("Orientadora") || User.IsInRole("Inspector");

    private static readonly System.Globalization.CultureInfo Cl = new("es-CL");
    public static readonly string[] Senales = { "Asistencia", "Notas", "Conducta" };
    public static readonly string[] AccionesSugeridas =
    {
        "Conversé con el alumno/a", "Llamé al apoderado/a", "Cité al apoderado/a", "Derivé a reforzamiento",
        "Derivé a orientación / convivencia", "Acordamos un plan de trabajo"
    };

    public sealed record Luz(string Color, string Texto);   // Color: verde, amarillo, rojo, gris
    public sealed record FilaNomina(int Id, int Numero, string Nombre, string Rut, string? Titular, string? Telefono,
        Luz Asistencia, Luz Notas, Luz Conducta, List<ApoyoRegistrado> Apoyos);
    public sealed record FilaAnotacion(int Id, int EstudianteId, string Alumno, TipoAnotacion Tipo, string Detalle, DateTime Fecha, string Autor);

    private async Task<Curso?> CursoVisibleAsync(int cursoId)
    {
        var curso = await _context.Cursos.AsNoTracking().Include(c => c.ProfesorJefe).FirstOrDefaultAsync(c => c.Id == cursoId);
        if (curso == null) return null;
        if (VeTodo) return curso;
        var yo = UsuarioId();
        if (curso.ProfesorJefeId == yo || await _context.ClasesHorario.AnyAsync(c => c.CursoId == cursoId && c.ProfesorId == yo)) return curso;
        return null;
    }

    // ================================================================ Nómina con semáforo
    [HttpGet]
    public async Task<IActionResult> Nomina(int cursoId)
    {
        var curso = await CursoVisibleAsync(cursoId);
        if (curso == null) return RedirectToAction("AccesoDenegado", "Account");

        var hoy = AsistenciaController.Hoy;
        var estados = (await Promocion.CursoAsync(_context, curso, hoy)).ToDictionary(e => e.EstudianteId);
        var reglas = await Promocion.ReglasAsync(_context, curso.ColegioId);
        var alumnos = await _context.Estudiantes.AsNoTracking()
            .Where(e => e.CursoId == cursoId && e.Usuario != null && e.Usuario.Activo)
            .Select(e => new
            {
                e.Id, e.Usuario!.Nombre, e.Usuario.Apellido, e.Usuario.Rut,
                Titular = e.Apoderados.Where(a => a.EsSostenedorPrincipal && a.Apoderado != null && a.Apoderado.Usuario != null)
                    .Select(a => new { N = a.Apoderado!.Usuario!.Nombre + " " + a.Apoderado.Usuario.Apellido, T = a.Apoderado.TelefonoContacto }).FirstOrDefault()
            }).ToListAsync();
        var ids = alumnos.Select(a => a.Id).ToList();
        var hace30 = DateTime.UtcNow.AddDays(-30);
        var negativas = (await _context.Anotaciones.AsNoTracking()
                .Where(a => ids.Contains(a.EstudianteId) && a.Tipo == TipoAnotacion.Negativa && a.Fecha >= hace30)
                .Select(a => a.EstudianteId).ToListAsync())
            .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        var iniAnio = DateTime.SpecifyKind(new DateTime(curso.AnioAcademico, 1, 1), DateTimeKind.Utc);
        var apoyos = (await _context.ApoyosRegistrados.AsNoTracking().Where(a => ids.Contains(a.EstudianteId) && a.FechaUtc >= iniAnio)
                .OrderByDescending(a => a.FechaUtc).ToListAsync())
            .GroupBy(a => a.EstudianteId).ToDictionary(g => g.Key, g => g.ToList());

        var filas = new List<FilaNomina>();
        var n = 0;
        var sinNotas = Acceso.SoloInspectoria(User);   // inspectoría no ve notas
        foreach (var a in alumnos.OrderBy(a => a.Apellido).ThenBy(a => a.Nombre))
        {
            n++;
            var e = estados.GetValueOrDefault(a.Id);
            filas.Add(new FilaNomina(a.Id, n, $"{a.Apellido}, {a.Nombre}", a.Rut, a.Titular?.N, a.Titular?.T,
                LuzAsistencia(e, reglas), sinNotas ? new Luz("gris", "—") : LuzNotas(e, reglas), LuzConducta(negativas.GetValueOrDefault(a.Id)), apoyos.GetValueOrDefault(a.Id) ?? new()));
        }
        ViewBag.Curso = curso;
        ViewBag.EsJefe = curso.ProfesorJefeId == UsuarioId();
        return View(filas);
    }

    // Asistencia: verde 85% o más · amarillo bajo 85% pero si no falta más todavía alcanza · rojo bajo 85% y ya no alcanza
    // (nunca se muestra "cuántos días puede faltar")
    private static Luz LuzAsistencia(Promocion.Estado? e, ReglasPromocion r)
    {
        if (e?.Asistencia is not decimal p) return new("gris", "Aún no hay listas de asistencia este año.");
        var txt = p.ToString("0.#", Cl) + $"% de asistencia (vino {e.DiasConLista - e.Faltas} de {e.DiasConLista} días con lista).";
        if (!e.RiesgoAsistencia) return new("verde", txt + $" Cumple el {r.AsistenciaMinima:0}%.");
        if (e.Alcanza) return new("amarillo", txt + $" Está bajo {r.AsistenciaMinima:0}%, pero todavía alcanza si asiste todos los días que quedan.");
        return new("rojo", txt + $" Está bajo {r.AsistenciaMinima:0}%"
            + (e.DiasRestantes > 0 ? " y no alcanza aunque venga todos los días que quedan" : "")
            + ". Necesita apoyo; al cierre lo revisa la UTP (Decreto 67, art. 10 y 11).");
    }

    // Notas: verde sin asignaturas bajo 4,0 · amarillo con 1 · rojo con 2 o más
    private static Luz LuzNotas(Promocion.Estado? e, ReglasPromocion r)
    {
        if (e == null || e.Promedios.Count == 0) return new("gris", "Aún no tiene notas.");
        var prom = e.PromedioGeneral is decimal g ? $"Promedio general {Csv.Nota1(g)}. " : "";
        var bajo = e.Promedios.Where(kv => kv.Value < r.NotaMinima).OrderBy(kv => kv.Key).ToList();
        if (bajo.Count == 0) return new("verde", prom + "Todas las asignaturas sobre " + Csv.Nota1(r.NotaMinima) + ".");
        var lista = string.Join(", ", bajo.Select(kv => $"{kv.Key} ({Csv.Nota1(kv.Value)})"));
        return new(bajo.Count == 1 ? "amarillo" : "rojo", prom + (bajo.Count == 1 ? "1 asignatura" : bajo.Count + " asignaturas") + " bajo " + Csv.Nota1(r.NotaMinima) + ": " + lista + ".");
    }

    // Conducta: anotaciones negativas del último mes · verde ninguna · amarillo 1 o 2 · rojo 3 o más
    private static Luz LuzConducta(int neg) => neg == 0
        ? new("verde", "Sin anotaciones negativas en el último mes.")
        : new(neg >= 3 ? "rojo" : "amarillo", $"{neg} {(neg == 1 ? "anotación negativa" : "anotaciones negativas")} en el último mes.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarApoyo(int cursoId, int estudianteId, string? senal, string? detalle)
    {
        if (await CursoVisibleAsync(cursoId) == null) return RedirectToAction("AccesoDenegado", "Account");
        if (!await _context.Estudiantes.AnyAsync(e => e.Id == estudianteId && e.CursoId == cursoId)) return NotFound();
        detalle = (detalle ?? "").Trim();
        if (detalle.Length < 3)
        {
            TempData["Error"] = "Escribe qué apoyo se hizo (por ejemplo: \"Llamé al apoderado/a\").";
            return Redirect($"/Libro/Nomina?cursoId={cursoId}#a{estudianteId}");
        }
        _context.ApoyosRegistrados.Add(new ApoyoRegistrado
        {
            ColegioId = ColegioId(), EstudianteId = estudianteId, Senal = Senales.Contains(senal) ? senal! : "Asistencia",
            Detalle = detalle.Length > 500 ? detalle[..500] : detalle, PorUsuarioId = UsuarioId(), FechaUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "🤝 Apoyo registrado.";
        return Redirect($"/Libro/Nomina?cursoId={cursoId}#a{estudianteId}");
    }

    // ================================================================ Hoja de vida del curso
    [HttpGet]
    public async Task<IActionResult> HojaVida(int cursoId, string? tipo)
    {
        var curso = await CursoVisibleAsync(cursoId);
        if (curso == null) return RedirectToAction("AccesoDenegado", "Account");
        var ini = DateTime.SpecifyKind(new DateTime(curso.AnioAcademico, 1, 1), DateTimeKind.Utc);
        var q = _context.Anotaciones.AsNoTracking().Where(a => a.Estudiante != null && a.Estudiante.CursoId == cursoId && a.Fecha >= ini);
        if (tipo == "Positiva") q = q.Where(a => a.Tipo == TipoAnotacion.Positiva);
        if (tipo == "Negativa") q = q.Where(a => a.Tipo == TipoAnotacion.Negativa);
        var lista = await q.OrderByDescending(a => a.Fecha).Take(300)
            .Select(a => new { a.Id, a.EstudianteId, Al = a.Estudiante!.Usuario!.Apellido + ", " + a.Estudiante.Usuario.Nombre, a.Tipo, a.Detalle, a.Fecha, a.DocenteId })
            .ToListAsync();
        var autores = lista.Select(a => a.DocenteId).Distinct().ToList();
        var nombres = await _context.Usuarios.AsNoTracking().Where(u => autores.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        ViewBag.Curso = curso;
        ViewBag.Tipo = tipo;
        ViewBag.Alumnos = await _context.Estudiantes.AsNoTracking().Where(e => e.CursoId == cursoId && e.Usuario != null && e.Usuario.Activo)
            .OrderBy(e => e.Usuario!.Apellido).ThenBy(e => e.Usuario!.Nombre)
            .Select(e => new OpcionVm(e.Id, e.Usuario!.Apellido + ", " + e.Usuario.Nombre)).ToListAsync();
        ViewBag.PuedeEscribir = AnotacionesController.RolesEscriben.Split(',').Any(User.IsInRole);
        return View(lista.Select(a => new FilaAnotacion(a.Id, a.EstudianteId, a.Al, a.Tipo, a.Detalle, a.Fecha, nombres.GetValueOrDefault(a.DocenteId, "—"))).ToList());
    }

    // ================================================================ Leccionario del curso
    public sealed record FilaLeccionario(DateOnly Dia, TimeSpan Inicio, string Asignatura, string? Profesor, RegistroLeccionario? Registro, bool HuboClase);

    /// <summary>Semana del curso: cada clase del horario con lo que se vio. "Sin registro" solo en clases que ya pasaron y tuvieron lista.</summary>
    [HttpGet]
    public async Task<IActionResult> Leccionario(int cursoId, DateOnly? semana)
    {
        // Inspector/a de patio: no ve el leccionario (el general sí, para controlar que esté al día)
        if (Acceso.SoloInspectoria(User) && !await Acceso.EsInspectorGeneralAsync(_context, User)) return RedirectToAction("AccesoDenegado", "Account");
        var curso = await CursoVisibleAsync(cursoId);
        if (curso == null) return RedirectToAction("AccesoDenegado", "Account");
        var dia = semana ?? AsistenciaController.Hoy;
        var lunes = dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));
        var viernes = lunes.AddDays(4);
        var fl = AsistenciaController.DiaUtc(lunes); var fv = AsistenciaController.DiaUtc(viernes);
        var horario = await _context.ClasesHorario.AsNoTracking().Include(c => c.Bloque).Include(c => c.Profesor)
            .Where(c => c.CursoId == cursoId && c.Bloque != null).ToListAsync();
        var regs = await _context.RegistrosLeccionario.AsNoTracking().Where(r => r.CursoId == cursoId && r.Fecha >= fl && r.Fecha <= fv).ToListAsync();
        var conLista = (await _context.Asistencias.AsNoTracking().Where(a => a.CursoId == cursoId && a.Fecha >= fl && a.Fecha <= fv)
            .Select(a => new { a.Fecha, a.BloqueJornadaId }).Distinct().ToListAsync()).Select(x => (x.Fecha, x.BloqueJornadaId)).ToHashSet();
        var autores = regs.Select(r => r.ProfesorId).Distinct().ToList();
        var nombres = await _context.Usuarios.AsNoTracking().Where(u => autores.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(u => u.Id, u => u.N);
        var filas = new List<FilaLeccionario>();
        for (var d = lunes; d <= viernes; d = d.AddDays(1))
        {
            var fd = AsistenciaController.DiaUtc(d);
            var dow = (int)d.DayOfWeek;
            foreach (var c in horario.Where(c => c.Dia == dow).OrderBy(c => c.Bloque!.HoraInicio))
            {
                if (string.IsNullOrWhiteSpace(c.Asignatura)) continue;
                var r = regs.FirstOrDefault(x => x.BloqueJornadaId == c.BloqueJornadaId && x.Fecha == fd);
                var prof = r != null ? nombres.GetValueOrDefault(r.ProfesorId) : c.Profesor == null ? null : c.Profesor.Nombre + " " + c.Profesor.Apellido;
                filas.Add(new FilaLeccionario(d, c.Bloque!.HoraInicio, c.Asignatura, prof, r, conLista.Contains((fd, c.BloqueJornadaId))));
            }
        }
        ViewBag.Curso = curso;
        ViewBag.Lunes = lunes;
        return View(filas);
    }

    // ================================================================ Retiros del curso
    [HttpGet]
    public async Task<IActionResult> Retiros(int cursoId)
    {
        var curso = await CursoVisibleAsync(cursoId);
        if (curso == null) return RedirectToAction("AccesoDenegado", "Account");
        var ini = DateTime.SpecifyKind(new DateTime(curso.AnioAcademico, 1, 1), DateTimeKind.Utc);
        var ids = await _context.Estudiantes.Where(e => e.CursoId == cursoId).Select(e => e.Id).ToListAsync();
        var retiros = await _context.RetirosEstudiante.AsNoTracking().Where(r => ids.Contains(r.EstudianteId) && r.FechaUtc >= ini)
            .OrderByDescending(r => r.FechaUtc).ToListAsync();
        var nombres = await _context.Estudiantes.AsNoTracking().Where(e => ids.Contains(e.Id) && e.Usuario != null)
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre }).ToDictionaryAsync(e => e.Id, e => e.N);
        ViewBag.Curso = curso;
        ViewBag.Nombres = nombres;
        return View(retiros);
    }
}
