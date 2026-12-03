using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Aula de la asignatura: unidades con sus semanas, materiales, enlaces, tareas y consultas al profesor/a.
/// - Edita: el profesor/a de la asignatura en ese curso.
/// - Lee: la UTP, la dirección y el profesor/a jefe del curso.
/// - Alumno/a: lo visible de su curso; entrega tareas y hace consultas.
/// - Apoderado/a: tareas con su estado, evaluaciones con sus criterios (Decreto 67) y lo que se vio en clases (LGE art. 10 b).
/// Los límites de tareas por semana los fija la UTP: AUKA avisa, pero no bloquea.
/// </summary>
[Authorize]
public class AulaController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public AulaController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private bool EsDireccion => User.IsInRole("UTP") || User.IsInRole("Director") || User.IsInRole("SuperAdmin");

    public static readonly string[] Visibilidades = { "Visible", "Oculto", "Programado" };

    /// <summary>¿Lo ve el alumno/a hoy? Visible, o programado y ya llegó el día.</summary>
    public static bool Publicado(string vis, DateTime? desde) =>
        vis == "Visible" || (vis == "Programado" && desde != null && desde.Value <= AsistenciaController.DiaUtc(AsistenciaController.Hoy));

    private static DateTime? DiaOpcional(DateOnly? d) => d == null ? null : AsistenciaController.DiaUtc(d.Value);
    private static string Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length > max ? s[..max] : s; }

    // ================================================================ Permisos
    public enum Acceso { Ninguno, Alumno, Lectura, Edita }

    private async Task<Acceso> AccesoAsync(Asignatura a)
    {
        var yo = UsuarioId();
        if (User.IsInRole("Docente"))
        {
            if (a.DocenteId == yo) return Acceso.Edita;
            var clave = Csv.Clave(a.Nombre);
            var nombres = await _context.ClasesHorario.AsNoTracking().Where(c => c.CursoId == a.CursoId && c.ProfesorId == yo).Select(c => c.Asignatura).ToListAsync();
            if (nombres.Any(n => Csv.Clave(n) == clave)) return Acceso.Edita;
        }
        if (EsDireccion) return Acceso.Lectura;
        if (User.IsInRole("Docente") && await _context.Cursos.AnyAsync(c => c.Id == a.CursoId && c.ProfesorJefeId == yo)) return Acceso.Lectura;
        if (User.IsInRole("Estudiante") && await _context.Estudiantes.AnyAsync(e => e.UsuarioId == yo && e.CursoId == a.CursoId)) return Acceso.Alumno;
        return Acceso.Ninguno;
    }

    private Task<Estudiante?> YoAlumnoAsync() { var yo = UsuarioId(); return _context.Estudiantes.AsNoTracking().FirstOrDefaultAsync(e => e.UsuarioId == yo); }

    /// <summary>Las asignaturas del curso según el horario (crea la ficha de la asignatura si aún no existe).</summary>
    public static async Task<List<Asignatura>> AsignaturasDelCursoAsync(ApplicationDbContext db, Curso curso)
    {
        var lista = await db.Asignaturas.Where(a => a.CursoId == curso.Id).ToListAsync();
        var horario = await db.ClasesHorario.AsNoTracking().Where(c => c.CursoId == curso.Id).Select(c => new { c.Asignatura, c.ProfesorId }).ToListAsync();
        var nuevas = false;
        foreach (var g in horario.Where(h => !string.IsNullOrWhiteSpace(h.Asignatura) && !HorariosController.EsDeJefatura(h.Asignatura)).GroupBy(h => Csv.Clave(h.Asignatura)))
        {
            if (lista.Any(a => Csv.Clave(a.Nombre) == g.Key)) continue;
            var prof = g.Where(x => x.ProfesorId != null).GroupBy(x => x.ProfesorId).OrderByDescending(x => x.Count()).Select(x => x.Key).FirstOrDefault();
            var a = new Asignatura { Nombre = g.First().Asignatura.Trim(), Codigo = "", CursoId = curso.Id, DocenteId = prof ?? curso.ProfesorJefeId ?? 0 };
            if (a.DocenteId == 0) continue;
            db.Asignaturas.Add(a); lista.Add(a); nuevas = true;
        }
        if (nuevas) await db.SaveChangesAsync();
        return lista.OrderBy(a => a.Nombre).ToList();
    }

    /// <summary>Tareas del curso con fecha límite en la semana de ese día (todas las asignaturas).</summary>
    public static async Task<int> TareasDeLaSemanaAsync(ApplicationDbContext db, int cursoId, DateTime limiteUtc, int? sinContar = null)
    {
        var dia = DateOnly.FromDateTime(HoraChile.ALocal(limiteUtc));
        var lunes = dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));
        var ini = HoraChile.AUtc(lunes.ToDateTime(TimeOnly.MinValue));
        var fin = HoraChile.AUtc(lunes.AddDays(7).ToDateTime(TimeOnly.MinValue));
        return await db.RecursosAula.AsNoTracking().CountAsync(r => r.CursoId == cursoId && r.Tipo == "Tarea" && r.Visibilidad != "Oculto"
            && r.FechaLimiteUtc >= ini && r.FechaLimiteUtc < fin && r.Id != sinContar);
    }

    // ================================================================ Entrada
    public sealed record RamoVm(int Id, string Nombre, string Curso, int CursoId, string? Profesor, bool Edita, int Pendientes, int Consultas);

    [HttpGet]
    public async Task<IActionResult> Index(int? cursoId)
    {
        var yo = UsuarioId();
        if (User.IsInRole("Apoderado") && !User.IsInRole("Docente") && !EsDireccion) return RedirectToAction(nameof(Familia));
        var lista = new List<RamoVm>();
        var cursos = await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == DateTime.Now.Year && c.Nombre != "Pacientes").ToListAsync();
        string NomCurso(int id) => cursos.Where(c => c.Id == id).Select(c => (c.Nombre + " " + c.Letra).Trim()).FirstOrDefault() ?? "Curso";

        if (User.IsInRole("Estudiante"))
        {
            var al = await YoAlumnoAsync();
            var curso = al == null ? null : await _context.Cursos.FirstOrDefaultAsync(c => c.Id == al.CursoId);
            if (al == null || curso == null) return RedirectToAction("Index", "Home");
            var ramos = await AsignaturasDelCursoAsync(_context, curso);
            var ahora = DateTime.UtcNow;
            var ids = ramos.Select(r => r.Id).ToList();
            var tareas = await _context.RecursosAula.AsNoTracking().Where(r => r.CursoId == curso.Id && r.Tipo == "Tarea" && ids.Contains(r.AsignaturaId)).ToListAsync();
            var unidades = await _context.UnidadesAula.AsNoTracking().Where(u => u.CursoId == curso.Id).ToDictionaryAsync(u => u.Id);
            var mias = await _context.EntregasTarea.AsNoTracking().Where(e => e.EstudianteId == al.Id && e.EntregadaUtc != null).Select(e => e.RecursoId).ToListAsync();
            var profes = await _context.Usuarios.AsNoTracking().Where(u => ramos.Select(r => r.DocenteId).Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
            foreach (var r in ramos)
            {
                var pend = tareas.Count(t => t.AsignaturaId == r.Id && Publicado(t.Visibilidad, t.PublicarDesde) && unidades.TryGetValue(t.UnidadId, out var u)
                    && Publicado(u.Visibilidad, u.PublicarDesde) && !mias.Contains(t.Id) && (t.FechaLimiteUtc == null || t.FechaLimiteUtc > ahora.AddDays(-7)));
                lista.Add(new RamoVm(r.Id, r.Nombre, NomCurso(curso.Id), curso.Id, profes.GetValueOrDefault(r.DocenteId), false, pend, 0));
            }
            ViewBag.Titulo = "Mis asignaturas";
            return View(lista);
        }

        if (User.IsInRole("Docente"))
        {
            var clases = await _context.ClasesHorario.AsNoTracking().Where(c => c.ProfesorId == yo).Select(c => new { c.CursoId, c.Asignatura }).Distinct().ToListAsync();
            foreach (var cid in clases.Select(c => c.CursoId).Distinct().Where(id => cursos.Any(c => c.Id == id)))
            {
                var ramos = await AsignaturasDelCursoAsync(_context, cursos.First(c => c.Id == cid));
                foreach (var r in ramos.Where(r => r.DocenteId == yo || clases.Any(c => c.CursoId == cid && Csv.Clave(c.Asignatura) == Csv.Clave(r.Nombre))))
                    lista.Add(new RamoVm(r.Id, r.Nombre, NomCurso(cid), cid, null, true, 0, 0));
            }
            var ramoIds = lista.Select(l => l.Id).ToList();
            var sinResp = await _context.ConsultasAula.AsNoTracking().Where(c => ramoIds.Contains(c.AsignaturaId) && c.Respuesta == null)
                .GroupBy(c => c.AsignaturaId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            lista = lista.Select(l => l with { Consultas = sinResp.GetValueOrDefault(l.Id) }).ToList();
            // Su jefatura: lo ve en lectura
            var jefe = cursos.FirstOrDefault(c => c.ProfesorJefeId == yo);
            if (jefe != null && cursoId == null) cursoId = jefe.Id;
        }

        if ((EsDireccion || User.IsInRole("Docente")) && cursoId != null)
        {
            var curso = cursos.FirstOrDefault(c => c.Id == cursoId);
            if (curso != null && (EsDireccion || curso.ProfesorJefeId == yo))
            {
                var ramos = await AsignaturasDelCursoAsync(_context, curso);
                var profes = await _context.Usuarios.AsNoTracking().Where(u => ramos.Select(r => r.DocenteId).Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
                ViewBag.CursoLectura = (curso.Id, NomCurso(curso.Id),
                    ramos.Where(r => !lista.Any(l => l.Id == r.Id)).Select(r => new RamoVm(r.Id, r.Nombre, NomCurso(curso.Id), curso.Id, profes.GetValueOrDefault(r.DocenteId), false, 0, 0)).ToList());
            }
        }
        if (EsDireccion)
            ViewBag.Cursos = cursos.OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).Select(c => new OpcionVm(c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList();
        ViewBag.CursoId = cursoId;
        ViewBag.Titulo = User.IsInRole("Docente") ? "Mis aulas" : "Aulas de los cursos";
        return View(lista.OrderBy(l => l.Curso).ThenBy(l => l.Nombre).ToList());
    }

    // ================================================================ Aula de una asignatura
    public sealed record EntregaVm(int RecursoId, bool Entregada, bool Atrasada, bool Revisada, DateTime? Plazo);

    public sealed class AulaVm
    {
        public Asignatura Ramo { get; set; } = null!;
        public string Curso { get; set; } = "";
        public string? Profesor { get; set; }
        public Acceso Acceso { get; set; }
        public List<UnidadAula> Unidades { get; set; } = new();
        public List<RecursoAula> Recursos { get; set; } = new();
        public List<Evaluacion> Evaluaciones { get; set; } = new();
        public List<ConsultaAula> Consultas { get; set; } = new();
        public Dictionary<int, EntregaVm> MisEntregas { get; set; } = new();
        public Dictionary<int, int> EntregasPorTarea { get; set; } = new();
        public int Alumnos { get; set; }
        public int TareasSemana { get; set; }
        public int MaxTareasSemana { get; set; }
        public Dictionary<int, string> Nombres { get; set; } = new();
        public int? EstudianteId { get; set; }
    }

    [HttpGet]
    public async Task<IActionResult> Ramo(int id)
    {
        var a = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();
        var acc = await AccesoAsync(a);
        if (acc == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var curso = await _context.Cursos.AsNoTracking().FirstAsync(c => c.Id == a.CursoId);
        var vm = new AulaVm { Ramo = a, Curso = (curso.Nombre + " " + curso.Letra).Trim(), Acceso = acc };
        vm.Profesor = await _context.Usuarios.AsNoTracking().Where(u => u.Id == a.DocenteId).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();
        vm.Unidades = await _context.UnidadesAula.AsNoTracking().Where(u => u.AsignaturaId == id).OrderBy(u => u.Numero).ThenBy(u => u.Id).ToListAsync();
        vm.Recursos = await _context.RecursosAula.AsNoTracking().Where(r => r.AsignaturaId == id).OrderBy(r => r.CreadoUtc).ToListAsync();
        vm.Evaluaciones = await _context.Evaluaciones.AsNoTracking().Where(e => e.AsignaturaId == id).OrderBy(e => e.Fecha).ToListAsync();
        if (acc == Acceso.Alumno)
        {
            vm.Unidades = vm.Unidades.Where(u => Publicado(u.Visibilidad, u.PublicarDesde)).ToList();
            var visibles = vm.Unidades.Select(u => u.Id).ToHashSet();
            vm.Recursos = vm.Recursos.Where(r => visibles.Contains(r.UnidadId) && Publicado(r.Visibilidad, r.PublicarDesde)).ToList();
            var al = await YoAlumnoAsync();
            vm.EstudianteId = al?.Id;
            var tareas = vm.Recursos.Where(r => r.Tipo == "Tarea").Select(r => r.Id).ToList();
            vm.MisEntregas = (await _context.EntregasTarea.AsNoTracking().Where(e => e.EstudianteId == al!.Id && tareas.Contains(e.RecursoId)).ToListAsync())
                .ToDictionary(e => e.RecursoId, e => new EntregaVm(e.RecursoId, e.EntregadaUtc != null, e.Atrasada, e.Comentario != null, e.PlazoEspecialUtc));
            // Las propias y las que el profesor/a marcó "útil para el curso" (sin el nombre de quien preguntó)
            vm.Consultas = await _context.ConsultasAula.AsNoTracking().Where(c => c.AsignaturaId == id && (c.EstudianteId == al!.Id || (c.UtilParaCurso && c.Respuesta != null)))
                .OrderByDescending(c => c.CreadaUtc).Take(40).ToListAsync();
        }
        else
        {
            vm.Consultas = await _context.ConsultasAula.AsNoTracking().Where(c => c.AsignaturaId == id).OrderBy(c => c.Respuesta != null).ThenByDescending(c => c.CreadaUtc).Take(60).ToListAsync();
            var ests = vm.Consultas.Select(c => c.EstudianteId).Distinct().ToList();
            vm.Nombres = await _context.Estudiantes.AsNoTracking().Where(e => ests.Contains(e.Id) && e.Usuario != null)
                .Select(e => new { e.Id, N = e.Usuario!.Nombre + " " + e.Usuario.Apellido }).ToDictionaryAsync(x => x.Id, x => x.N);
            var tareas = vm.Recursos.Where(r => r.Tipo == "Tarea").Select(r => r.Id).ToList();
            vm.EntregasPorTarea = await _context.EntregasTarea.AsNoTracking().Where(e => tareas.Contains(e.RecursoId) && e.EntregadaUtc != null)
                .GroupBy(e => e.RecursoId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            vm.Alumnos = await _context.Estudiantes.CountAsync(e => e.CursoId == a.CursoId);
            var col = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.MaxTareasSemana).FirstOrDefaultAsync();
            vm.MaxTareasSemana = col > 0 ? col : 3;
            vm.TareasSemana = await TareasDeLaSemanaAsync(_context, a.CursoId, DateTime.UtcNow);
        }
        return View(vm);
    }

    // ================================================================ Unidades (profesor/a)
    private async Task<(Asignatura? a, IActionResult? fuera)> EditableAsync(int asignaturaId)
    {
        var a = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == asignaturaId);
        if (a == null) return (null, NotFound());
        if (await AccesoAsync(a) != Acceso.Edita) return (null, RedirectToAction("AccesoDenegado", "Account"));
        return (a, null);
    }

    private IActionResult VolverRamo(int asignaturaId, string? ancla = null) => Redirect(Url.Action(nameof(Ramo), new { id = asignaturaId }) + (ancla == null ? "" : "#" + ancla));

    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarUnidad(int asignaturaId, int? unidadId, string? titulo, string? descripcion, DateOnly? desde, DateOnly? hasta, string? visibilidad, DateOnly? publicarDesde)
    {
        var (a, fuera) = await EditableAsync(asignaturaId);
        if (fuera != null) return fuera;
        titulo = Corta(titulo, 120);
        if (titulo.Length == 0) { TempData["Error"] = "Escribe el nombre de la unidad."; return VolverRamo(asignaturaId); }
        if (desde != null && hasta != null && hasta < desde) { TempData["Error"] = "La semana de término no puede ser antes del inicio."; return VolverRamo(asignaturaId); }
        var vis = Visibilidades.Contains(visibilidad) ? visibilidad! : "Visible";
        if (vis == "Programado" && publicarDesde == null) { TempData["Error"] = "Elige el día en que se publica la unidad."; return VolverRamo(asignaturaId); }
        UnidadAula? u;
        if (unidadId != null)
        {
            u = await _context.UnidadesAula.FirstOrDefaultAsync(x => x.Id == unidadId && x.AsignaturaId == asignaturaId);
            if (u == null) return NotFound();
        }
        else
        {
            var n = await _context.UnidadesAula.Where(x => x.AsignaturaId == asignaturaId).Select(x => (int?)x.Numero).MaxAsync() ?? 0;
            u = new UnidadAula { AsignaturaId = asignaturaId, CursoId = a!.CursoId, Numero = n + 1, CreadoPorId = UsuarioId(), CreadoUtc = DateTime.UtcNow };
            _context.UnidadesAula.Add(u);
        }
        u.Titulo = titulo; u.Descripcion = Corta(descripcion, 1000) is { Length: > 0 } d ? d : null;
        u.Desde = DiaOpcional(desde); u.Hasta = DiaOpcional(hasta);
        u.Visibilidad = vis; u.PublicarDesde = vis == "Programado" ? DiaOpcional(publicarDesde) : null;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = unidadId == null ? $"Unidad {u.Numero} creada." : "Unidad guardada.";
        return VolverRamo(asignaturaId, $"u{u.Id}");
    }

    /// <summary>Solo se quita una unidad vacía; si tiene contenido, el profesor/a puede ocultarla (así no se pierde nada).</summary>
    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarUnidad(int unidadId)
    {
        var u = await _context.UnidadesAula.FirstOrDefaultAsync(x => x.Id == unidadId);
        if (u == null) return NotFound();
        var (_, fuera) = await EditableAsync(u.AsignaturaId);
        if (fuera != null) return fuera;
        if (await _context.RecursosAula.AnyAsync(r => r.UnidadId == unidadId))
        {
            TempData["Error"] = "La unidad tiene materiales o tareas: no se quita. Si no quieres que se vea, déjala Oculta.";
            return VolverRamo(u.AsignaturaId, $"u{u.Id}");
        }
        _context.UnidadesAula.Remove(u);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Unidad vacía quitada.";
        return VolverRamo(u.AsignaturaId);
    }

    // ================================================================ Materiales, enlaces y tareas (profesor/a)
    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> AgregarRecurso(int unidadId, string? tipo, string? titulo, string? descripcion, string? url, IFormFile? archivo,
        string? visibilidad, DateOnly? publicarDesde, DateTime? fechaLimite, string? alVencer)
    {
        var u = await _context.UnidadesAula.AsNoTracking().FirstOrDefaultAsync(x => x.Id == unidadId);
        if (u == null) return NotFound();
        var (a, fuera) = await EditableAsync(u.AsignaturaId);
        if (fuera != null) return fuera;
        var ancla = $"u{u.Id}";
        tipo = tipo is "Material" or "Enlace" or "Tarea" ? tipo : "Material";
        titulo = Corta(titulo, 120);
        if (titulo.Length == 0) { TempData["Error"] = "Escribe un título."; return VolverRamo(u.AsignaturaId, ancla); }
        var vis = Visibilidades.Contains(visibilidad) ? visibilidad! : "Visible";
        if (vis == "Programado" && publicarDesde == null) { TempData["Error"] = "Elige el día en que se publica."; return VolverRamo(u.AsignaturaId, ancla); }
        var r = new RecursoAula
        {
            UnidadId = u.Id, CursoId = u.CursoId, AsignaturaId = u.AsignaturaId, Tipo = tipo, Titulo = titulo,
            Descripcion = Corta(descripcion, 2000) is { Length: > 0 } d ? d : null, Visibilidad = vis,
            PublicarDesde = vis == "Programado" ? DiaOpcional(publicarDesde) : null, CreadoPorId = UsuarioId(), CreadoUtc = DateTime.UtcNow
        };
        if (tipo == "Enlace" || !string.IsNullOrWhiteSpace(url))
        {
            url = (url ?? "").Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            { if (tipo == "Enlace") { TempData["Error"] = "El enlace debe empezar con https://"; return VolverRamo(u.AsignaturaId, ancla); } }
            else r.Url = Corta(uri.ToString(), 500);
        }
        if (archivo != null && archivo.Length > 0)
        {
            if (ArchivosAula.Problema(archivo) is string p) { TempData["Error"] = p; return VolverRamo(u.AsignaturaId, ancla); }
            r.ArchivoRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "aula", archivo);
            r.ArchivoNombre = ArchivosAula.NombreLimpio(archivo.FileName);
            r.ArchivoBytes = archivo.Length;
        }
        if (tipo == "Material" && r.ArchivoRuta == null && r.Descripcion == null) { TempData["Error"] = "Sube un archivo o escribe el contenido del material."; return VolverRamo(u.AsignaturaId, ancla); }
        string? aviso = null;
        if (tipo == "Tarea")
        {
            if (fechaLimite != null)
            {
                r.FechaLimiteUtc = HoraChile.AUtc(fechaLimite.Value);
                if (r.FechaLimiteUtc < DateTime.UtcNow) { TempData["Error"] = "La fecha límite ya pasó."; return VolverRamo(u.AsignaturaId, ancla); }
                r.CierraSola = alVencer == "cerrar";
                r.AceptaAtrasadas = !r.CierraSola;
                var max = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.MaxTareasSemana).FirstOrDefaultAsync();
                if (max <= 0) max = 3;
                var ya = await TareasDeLaSemanaAsync(_context, u.CursoId, r.FechaLimiteUtc.Value);
                if (vis != "Oculto" && ya >= max)
                    aviso = $"⚠️ Ojo: el curso ya tiene {ya} tarea(s) esa semana y la UTP fijó un máximo de {max}. La tarea se guardó igual; considera moverla de semana.";
            }
            else { r.CierraSola = false; r.AceptaAtrasadas = true; }
        }
        _context.RecursosAula.Add(r);
        await _context.SaveChangesAsync();
        if (tipo == "Tarea" && Publicado(r.Visibilidad, r.PublicarDesde) && Publicado(u.Visibilidad, u.PublicarDesde))
            await AvisarCursoAsync(u.CursoId, $"📚 Nueva tarea de {a!.Nombre}", $"{r.Titulo}" + (r.FechaLimiteUtc != null ? $" · entrega hasta el {HoraChile.Texto(r.FechaLimiteUtc.Value)}" : ""), $"/Aula/Tarea/{r.Id}");
        TempData["SuccessMessage"] = tipo switch { "Tarea" => "📌 Tarea publicada.", "Enlace" => "🔗 Enlace agregado.", _ => "📎 Material agregado." }
            + (vis == "Oculto" ? " Quedó oculta: los alumnos/as aún no la ven." : vis == "Programado" ? $" Se publica el {publicarDesde:dd-MM-yyyy}." : "");
        if (aviso != null) TempData["Error"] = aviso;
        return VolverRamo(u.AsignaturaId, ancla);
    }

    /// <summary>Aviso dentro de AUKA a los alumnos/as del curso (sin correo: son muchos y son menores).</summary>
    private async Task AvisarCursoAsync(int cursoId, string titulo, string mensaje, string enlace)
    {
        var usuarios = await _context.Estudiantes.AsNoTracking().Where(e => e.CursoId == cursoId && e.Usuario != null && e.Usuario.Activo).Select(e => e.UsuarioId).ToListAsync();
        foreach (var uid in usuarios)
            _context.Notificaciones.Add(new Notificacion { UsuarioId = uid, Titulo = titulo, Mensaje = Corta(mensaje, 400), Enlace = enlace, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
    }

    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Visibilidad(int recursoId, string? visibilidad, DateOnly? publicarDesde)
    {
        var r = await _context.RecursosAula.FirstOrDefaultAsync(x => x.Id == recursoId);
        if (r == null) return NotFound();
        var (_, fuera) = await EditableAsync(r.AsignaturaId);
        if (fuera != null) return fuera;
        var vis = Visibilidades.Contains(visibilidad) ? visibilidad! : "Visible";
        if (vis == "Programado" && publicarDesde == null) { TempData["Error"] = "Elige el día en que se publica."; return VolverRamo(r.AsignaturaId, $"r{r.Id}"); }
        r.Visibilidad = vis; r.PublicarDesde = vis == "Programado" ? DiaOpcional(publicarDesde) : null;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = vis == "Oculto" ? "Quedó oculto para los alumnos/as." : vis == "Visible" ? "Ya lo ven los alumnos/as." : $"Se publica el {publicarDesde:dd-MM-yyyy}.";
        return VolverRamo(r.AsignaturaId, $"r{r.Id}");
    }

    /// <summary>Quita un material o enlace. Una tarea con entregas no se quita (se puede ocultar): así no se pierde el trabajo de los alumnos/as.</summary>
    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarRecurso(int recursoId)
    {
        var r = await _context.RecursosAula.FirstOrDefaultAsync(x => x.Id == recursoId);
        if (r == null) return NotFound();
        var (_, fuera) = await EditableAsync(r.AsignaturaId);
        if (fuera != null) return fuera;
        if (await _context.EntregasTarea.AnyAsync(e => e.RecursoId == r.Id && e.EntregadaUtc != null))
        {
            TempData["Error"] = "Esta tarea ya tiene entregas de alumnos/as: no se quita. Si no quieres que se vea, déjala Oculta.";
            return VolverRamo(r.AsignaturaId, $"r{r.Id}");
        }
        _context.EntregasTarea.RemoveRange(_context.EntregasTarea.Where(e => e.RecursoId == r.Id));
        _context.RecursosAula.Remove(r);
        await _context.SaveChangesAsync();
        if (ArchivosAula.Ruta(_env, r.ArchivoRuta) is string abs) { try { System.IO.File.Delete(abs); } catch { /* queda en disco; no afecta */ } }
        TempData["SuccessMessage"] = "Quitado del aula.";
        return VolverRamo(r.AsignaturaId, $"u{r.UnidadId}");
    }

    // ================================================================ Descargas (siempre revisando quién pide)
    [HttpGet]
    public async Task<IActionResult> Archivo(int id)
    {
        var r = await _context.RecursosAula.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (r?.ArchivoRuta == null) return NotFound();
        var a = await _context.Asignaturas.AsNoTracking().FirstAsync(x => x.Id == r.AsignaturaId);
        var acc = await AccesoAsync(a);
        if (acc == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        if (acc == Acceso.Alumno)
        {
            var u = await _context.UnidadesAula.AsNoTracking().FirstAsync(x => x.Id == r.UnidadId);
            if (!Publicado(u.Visibilidad, u.PublicarDesde) || !Publicado(r.Visibilidad, r.PublicarDesde)) return NotFound();
        }
        if (ArchivosAula.Ruta(_env, r.ArchivoRuta) is not string abs) return NotFound();
        return PhysicalFile(abs, ArchivosAula.Tipo(r.ArchivoNombre ?? "archivo"), r.ArchivoNombre ?? "archivo");
    }

    [HttpGet]
    public async Task<IActionResult> ArchivoEntrega(int id)
    {
        var e = await _context.EntregasTarea.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (e?.ArchivoRuta == null) return NotFound();
        var r = await _context.RecursosAula.AsNoTracking().FirstAsync(x => x.Id == e.RecursoId);
        var a = await _context.Asignaturas.AsNoTracking().FirstAsync(x => x.Id == r.AsignaturaId);
        var acc = await AccesoAsync(a);
        var ok = acc is Acceso.Edita or Acceso.Lectura || (acc == Acceso.Alumno && (await YoAlumnoAsync())?.Id == e.EstudianteId);
        if (!ok) return RedirectToAction("AccesoDenegado", "Account");
        if (ArchivosAula.Ruta(_env, e.ArchivoRuta) is not string abs) return NotFound();
        return PhysicalFile(abs, ArchivosAula.Tipo(e.ArchivoNombre ?? "entrega"), e.ArchivoNombre ?? "entrega");
    }

    // ================================================================ Tareas: entregar, revisar, reabrir
    public sealed record FilaEntregaVm(int EstudianteId, string Nombre, EntregaTarea? Entrega);

    public sealed class TareaVm
    {
        public RecursoAula Tarea { get; set; } = null!;
        public Asignatura Ramo { get; set; } = null!;
        public string Curso { get; set; } = "";
        public Acceso Acceso { get; set; }
        public EntregaTarea? Mia { get; set; }
        public bool PuedeEntregar { get; set; }
        public string? Estado { get; set; }
        public List<FilaEntregaVm> Filas { get; set; } = new();
    }

    /// <summary>¿Puede entregar ahora? Abierta, o vencida pero "sigue abierta", o el profesor/a le dio un plazo especial.</summary>
    public static (bool puede, bool atrasada) Plazo(RecursoAula t, EntregaTarea? e, DateTime ahora)
    {
        if (e?.PlazoEspecialUtc is DateTime pe && ahora <= pe) return (true, false);
        if (t.FechaLimiteUtc == null || ahora <= t.FechaLimiteUtc) return (true, false);
        return t.CierraSola ? (false, true) : (true, true);
    }

    [HttpGet]
    public async Task<IActionResult> Tarea(int id)
    {
        var t = await _context.RecursosAula.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Tipo == "Tarea");
        if (t == null) return NotFound();
        var a = await _context.Asignaturas.AsNoTracking().FirstAsync(x => x.Id == t.AsignaturaId);
        var acc = await AccesoAsync(a);
        if (acc == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var curso = await _context.Cursos.AsNoTracking().FirstAsync(c => c.Id == t.CursoId);
        var vm = new TareaVm { Tarea = t, Ramo = a, Curso = (curso.Nombre + " " + curso.Letra).Trim(), Acceso = acc };
        if (acc == Acceso.Alumno)
        {
            var u = await _context.UnidadesAula.AsNoTracking().FirstAsync(x => x.Id == t.UnidadId);
            if (!Publicado(u.Visibilidad, u.PublicarDesde) || !Publicado(t.Visibilidad, t.PublicarDesde)) return NotFound();
            var al = await YoAlumnoAsync();
            vm.Mia = await _context.EntregasTarea.AsNoTracking().FirstOrDefaultAsync(e => e.RecursoId == id && e.EstudianteId == al!.Id);
            var (puede, atrasada) = Plazo(t, vm.Mia, DateTime.UtcNow);
            vm.PuedeEntregar = puede;
            vm.Estado = vm.Mia?.EntregadaUtc != null ? (vm.Mia.Atrasada ? "Entregada (atrasada)" : "Entregada")
                : !puede ? "Cerrada" : atrasada ? "Atrasada: aún puedes entregar" : "Pendiente";
        }
        else
        {
            var entregas = await _context.EntregasTarea.AsNoTracking().Where(e => e.RecursoId == id).ToListAsync();
            vm.Filas = (await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Where(e => e.CursoId == t.CursoId && e.Usuario != null).ToListAsync())
                .OrderBy(e => e.Usuario!.Apellido).ThenBy(e => e.Usuario!.Nombre)
                .Select(e => new FilaEntregaVm(e.Id, e.Usuario!.Apellido + ", " + e.Usuario.Nombre, entregas.FirstOrDefault(x => x.EstudianteId == e.Id))).ToList();
        }
        return View(vm);
    }

    [Authorize(Roles = "Estudiante")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> Entregar(int recursoId, string? texto, IFormFile? archivo)
    {
        var t = await _context.RecursosAula.AsNoTracking().FirstOrDefaultAsync(x => x.Id == recursoId && x.Tipo == "Tarea");
        if (t == null) return NotFound();
        var a = await _context.Asignaturas.AsNoTracking().FirstAsync(x => x.Id == t.AsignaturaId);
        if (await AccesoAsync(a) != Acceso.Alumno) return RedirectToAction("AccesoDenegado", "Account");
        var u = await _context.UnidadesAula.AsNoTracking().FirstAsync(x => x.Id == t.UnidadId);
        if (!Publicado(u.Visibilidad, u.PublicarDesde) || !Publicado(t.Visibilidad, t.PublicarDesde)) return NotFound();
        var al = (await YoAlumnoAsync())!;
        var e = await _context.EntregasTarea.FirstOrDefaultAsync(x => x.RecursoId == recursoId && x.EstudianteId == al.Id);
        var (puede, atrasada) = Plazo(t, e, DateTime.UtcNow);
        if (!puede) { TempData["Error"] = "La tarea ya se cerró. Si necesitas más plazo, pídeselo a tu profesor/a (puede reabrírtela)."; return RedirectToAction(nameof(Tarea), new { id = recursoId }); }
        texto = Corta(texto, 4000);
        if (texto.Length == 0 && (archivo == null || archivo.Length == 0)) { TempData["Error"] = "Escribe tu respuesta o adjunta un archivo."; return RedirectToAction(nameof(Tarea), new { id = recursoId }); }
        if (ArchivosAula.Problema(archivo) is string p) { TempData["Error"] = p; return RedirectToAction(nameof(Tarea), new { id = recursoId }); }
        if (e == null) { e = new EntregaTarea { RecursoId = recursoId, EstudianteId = al.Id }; _context.EntregasTarea.Add(e); }
        if (texto.Length > 0) e.Texto = texto;
        if (archivo != null && archivo.Length > 0)
        {
            var anterior = e.ArchivoRuta;
            e.ArchivoRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "entregas", archivo);
            e.ArchivoNombre = ArchivosAula.NombreLimpio(archivo.FileName);
            if (ArchivosAula.Ruta(_env, anterior) is string abs) { try { System.IO.File.Delete(abs); } catch { } }
        }
        e.EntregadaUtc = DateTime.UtcNow;
        e.Atrasada = atrasada;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = atrasada ? "✅ Entregada (quedó marcada como atrasada)." : "✅ ¡Tarea entregada!";
        return RedirectToAction(nameof(Tarea), new { id = recursoId });
    }

    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Revisar(int recursoId, int estudianteId, string? comentario)
    {
        var t = await _context.RecursosAula.AsNoTracking().FirstOrDefaultAsync(x => x.Id == recursoId && x.Tipo == "Tarea");
        if (t == null) return NotFound();
        var (a, fuera) = await EditableAsync(t.AsignaturaId);
        if (fuera != null) return fuera;
        var e = await _context.EntregasTarea.FirstOrDefaultAsync(x => x.RecursoId == recursoId && x.EstudianteId == estudianteId);
        if (e?.EntregadaUtc == null) { TempData["Error"] = "Ese alumno/a aún no entrega."; return RedirectToAction(nameof(Tarea), new { id = recursoId }); }
        comentario = Corta(comentario, 1000);
        e.Comentario = comentario.Length > 0 ? comentario : "Revisada.";
        e.RevisadaPorId = UsuarioId(); e.RevisadaUtc = DateTime.UtcNow;
        var uid = await _context.Estudiantes.AsNoTracking().Where(x => x.Id == estudianteId).Select(x => x.UsuarioId).FirstAsync();
        _context.Notificaciones.Add(new Notificacion { UsuarioId = uid, Titulo = $"💬 Tu profesor/a revisó tu tarea de {a!.Nombre}", Mensaje = Corta($"{t.Titulo}: {e.Comentario}", 400), Enlace = $"/Aula/Tarea/{t.Id}", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Comentario guardado. Si quieres ponerle nota, regístrala en el libro de notas.";
        return RedirectToAction(nameof(Tarea), new { id = recursoId });
    }

    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reabrir(int recursoId, int estudianteId, DateTime? hasta)
    {
        var t = await _context.RecursosAula.AsNoTracking().FirstOrDefaultAsync(x => x.Id == recursoId && x.Tipo == "Tarea");
        if (t == null) return NotFound();
        var (a, fuera) = await EditableAsync(t.AsignaturaId);
        if (fuera != null) return fuera;
        if (!await _context.Estudiantes.AnyAsync(x => x.Id == estudianteId && x.CursoId == t.CursoId)) return NotFound();
        if (hasta == null || HoraChile.AUtc(hasta.Value) <= DateTime.UtcNow) { TempData["Error"] = "Elige hasta cuándo se reabre (una fecha futura)."; return RedirectToAction(nameof(Tarea), new { id = recursoId }); }
        var e = await _context.EntregasTarea.FirstOrDefaultAsync(x => x.RecursoId == recursoId && x.EstudianteId == estudianteId);
        if (e == null) { e = new EntregaTarea { RecursoId = recursoId, EstudianteId = estudianteId }; _context.EntregasTarea.Add(e); }
        e.PlazoEspecialUtc = HoraChile.AUtc(hasta.Value);
        var uid = await _context.Estudiantes.AsNoTracking().Where(x => x.Id == estudianteId).Select(x => x.UsuarioId).FirstAsync();
        _context.Notificaciones.Add(new Notificacion { UsuarioId = uid, Titulo = $"⏰ Se te reabrió una tarea de {a!.Nombre}", Mensaje = $"{t.Titulo}: puedes entregarla hasta el {HoraChile.Texto(e.PlazoEspecialUtc.Value)}.", Enlace = $"/Aula/Tarea/{t.Id}", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Tarea reabierta para ese alumno/a hasta el {HoraChile.Texto(e.PlazoEspecialUtc.Value)}.";
        return RedirectToAction(nameof(Tarea), new { id = recursoId });
    }

    // ================================================================ Consultas al profesor/a
    [Authorize(Roles = "Estudiante")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preguntar(int asignaturaId, string? pregunta)
    {
        var a = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == asignaturaId);
        if (a == null) return NotFound();
        if (await AccesoAsync(a) != Acceso.Alumno) return RedirectToAction("AccesoDenegado", "Account");
        pregunta = Corta(pregunta, 1000);
        if (pregunta.Length < 5) { TempData["Error"] = "Escribe tu duda con un poco más de detalle."; return VolverRamo(asignaturaId, "consultas"); }
        var al = (await YoAlumnoAsync())!;
        var hoy = DateTime.UtcNow.AddHours(-24);
        if (await _context.ConsultasAula.CountAsync(c => c.EstudianteId == al.Id && c.CreadaUtc >= hoy) >= 10)
        { TempData["Error"] = "Ya hiciste varias consultas hoy. Espera las respuestas o pregúntale en la próxima clase."; return VolverRamo(asignaturaId, "consultas"); }
        _context.ConsultasAula.Add(new ConsultaAula { CursoId = a.CursoId, AsignaturaId = a.Id, EstudianteId = al.Id, Pregunta = pregunta, CreadaUtc = DateTime.UtcNow });
        var nombre = await _context.Usuarios.AsNoTracking().Where(u => u.Id == al.UsuarioId).Select(u => u.Nombre + " " + u.Apellido).FirstAsync();
        _context.Notificaciones.Add(new Notificacion { UsuarioId = a.DocenteId, Titulo = $"❓ Consulta en {a.Nombre}", Mensaje = Corta($"{nombre}: {pregunta}", 400), Enlace = $"/Aula/Ramo/{a.Id}#consultas", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "📨 Consulta enviada a tu profesor/a. Te avisamos cuando responda.";
        return VolverRamo(asignaturaId, "consultas");
    }

    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Responder(int consultaId, string? respuesta, bool util = false)
    {
        var c = await _context.ConsultasAula.FirstOrDefaultAsync(x => x.Id == consultaId);
        if (c == null) return NotFound();
        var (a, fuera) = await EditableAsync(c.AsignaturaId);
        if (fuera != null) return fuera;
        respuesta = Corta(respuesta, 2000);
        if (respuesta.Length == 0) { TempData["Error"] = "Escribe la respuesta."; return VolverRamo(c.AsignaturaId, "consultas"); }
        var primera = c.Respuesta == null;
        c.Respuesta = respuesta; c.UtilParaCurso = util; c.RespondidaPorId = UsuarioId(); c.RespondidaUtc = DateTime.UtcNow;
        if (primera)
        {
            var uid = await _context.Estudiantes.AsNoTracking().Where(x => x.Id == c.EstudianteId).Select(x => x.UsuarioId).FirstAsync();
            _context.Notificaciones.Add(new Notificacion { UsuarioId = uid, Titulo = $"💬 Tu profesor/a de {a!.Nombre} respondió tu consulta", Mensaje = Corta(respuesta, 400), Enlace = $"/Aula/Ramo/{a.Id}#consultas", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = util ? "Respondida. Todo el curso la ve, sin el nombre de quien preguntó." : "Respondida. Solo la ve quien preguntó.";
        return VolverRamo(c.AsignaturaId, "consultas");
    }

    // ================================================================ Apoderado/a
    public sealed record TareaFamiliaVm(int Id, string Asignatura, string Titulo, DateTime? Limite, string Estado);
    public sealed record EvalFamiliaVm(DateTime Fecha, string Asignatura, string Titulo, string? Tipo, decimal Ponderacion, string? Contenido, string? Criterios);

    public sealed class FamiliaAulaVm
    {
        public List<OpcionVm> Hijos { get; set; } = new();
        public int EstudianteId { get; set; }
        public string Nombre { get; set; } = "";
        public string Curso { get; set; } = "";
        public List<TareaFamiliaVm> Tareas { get; set; } = new();
        public List<EvalFamiliaVm> Evaluaciones { get; set; } = new();
        public List<LeccionarioController.VistaAlumnoVm> Leccionario { get; set; } = new();
    }

    /// <summary>
    /// El apoderado/a ve, por cada hijo/a: tareas y su estado, evaluaciones con sus formas y criterios (Decreto 67)
    /// y lo que se vio en clases (LGE art. 10 b: derecho a ser informado del proceso educativo). No ve los materiales.
    /// </summary>
    [Authorize(Roles = "Apoderado")]
    [HttpGet]
    public async Task<IActionResult> Familia(int? estudianteId)
    {
        var yo = UsuarioId();
        var hijos = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso)
            .Where(e => e.Apoderados.Any(a => a.Apoderado != null && a.Apoderado.UsuarioId == yo) && e.Usuario != null && e.Curso != null)
            .OrderBy(e => e.Usuario!.Nombre).ToListAsync();
        if (hijos.Count == 0) return RedirectToAction("Index", "Home");
        var h = hijos.FirstOrDefault(x => x.Id == estudianteId) ?? hijos[0];
        var vm = new FamiliaAulaVm
        {
            Hijos = hijos.Select(x => new OpcionVm(x.Id, x.Usuario!.Nombre)).ToList(), EstudianteId = h.Id,
            Nombre = h.Usuario!.Nombre + " " + h.Usuario.Apellido, Curso = (h.Curso!.Nombre + " " + h.Curso.Letra).Trim()
        };
        var ramos = await _context.Asignaturas.AsNoTracking().Where(a => a.CursoId == h.CursoId).ToDictionaryAsync(a => a.Id, a => a.Nombre);
        var ahora = DateTime.UtcNow;
        var desde = ahora.AddDays(-21);
        var unidades = await _context.UnidadesAula.AsNoTracking().Where(u => u.CursoId == h.CursoId).ToDictionaryAsync(u => u.Id);
        var tareas = (await _context.RecursosAula.AsNoTracking().Where(r => r.CursoId == h.CursoId && r.Tipo == "Tarea" && (r.FechaLimiteUtc == null || r.FechaLimiteUtc >= desde)).ToListAsync())
            .Where(r => Publicado(r.Visibilidad, r.PublicarDesde) && unidades.TryGetValue(r.UnidadId, out var u) && Publicado(u.Visibilidad, u.PublicarDesde)).ToList();
        var entregas = await _context.EntregasTarea.AsNoTracking().Where(e => e.EstudianteId == h.Id).ToDictionaryAsync(e => e.RecursoId);
        vm.Tareas = tareas.Select(t =>
        {
            entregas.TryGetValue(t.Id, out var e);
            var (puede, atrasada) = Plazo(t, e, ahora);
            var estado = e?.EntregadaUtc != null ? (e.Atrasada ? "Entregada atrasada" : "Entregada") : !puede ? "No entregada" : atrasada ? "Atrasada" : "Pendiente";
            return new TareaFamiliaVm(t.Id, ramos.GetValueOrDefault(t.AsignaturaId, "Asignatura"), t.Titulo, t.FechaLimiteUtc, estado);
        }).OrderBy(t => t.Estado == "Entregada" || t.Estado == "Entregada atrasada").ThenBy(t => t.Limite ?? DateTime.MaxValue).ToList();
        var ini = AsistenciaController.DiaUtc(AsistenciaController.Hoy.AddDays(-14));
        vm.Evaluaciones = (await _context.Evaluaciones.AsNoTracking().Where(e => (e.CursoId == h.CursoId || (e.Asignatura != null && e.Asignatura.CursoId == h.CursoId)) && e.Fecha >= ini)
            .OrderBy(e => e.Fecha).Take(60).ToListAsync())
            .Select(e => new EvalFamiliaVm(e.Fecha, ramos.GetValueOrDefault(e.AsignaturaId, "Asignatura"), e.Titulo, e.Descripcion, e.Ponderacion, e.Contenido, e.Criterios)).ToList();
        vm.Leccionario = await LeccionarioController.DelCursoAsync(_context, h.CursoId, 14);
        return View(vm);
    }

    // ================================================================ Reglas de la UTP
    [Authorize(Roles = "UTP,Director,SuperAdmin")]
    [HttpGet]
    public async Task<IActionResult> Reglas()
    {
        var c = await _context.Colegios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == ColegioId());
        if (c == null) return NotFound();
        ViewBag.PuedeEditar = User.IsInRole("UTP");
        return View(c);
    }

    [Authorize(Roles = "UTP")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reglas(int maxPruebasDia, int maxTareasSemana)
    {
        var c = await _context.Colegios.FirstOrDefaultAsync(x => x.Id == ColegioId());
        if (c == null) return NotFound();
        c.MaxPruebasDia = Math.Clamp(maxPruebasDia, 1, 6);
        c.MaxTareasSemana = Math.Clamp(maxTareasSemana, 1, 15);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Listo: máximo {c.MaxPruebasDia} prueba(s) por día y {c.MaxTareasSemana} tarea(s) por semana por curso. AUKA avisa al profesor/a si se pasa, sin bloquearlo.";
        return RedirectToAction(nameof(Reglas));
    }
}
