// Auka.Web/Controllers/SituacionFinalController.cs
// Situación final de cada curso según el Decreto 67/2018 (fiscaliza la Superintendencia de Educación).
// Paso 1: AUKA calcula (notas + asistencia por día). Si cumple, pasa solo.
// Paso 2: alumno/a en riesgo -> la UTP escribe el informe (con el profesor/a jefe y los profesionales, art. 11),
//         incluyendo la visión del alumno/a y su apoderado/a; el director/a registra la decisión.
//         Asistencia bajo el mínimo: el director/a con la UTP, consultando al Consejo de Profesores (art. 10).
// Paso 3: plan de acompañamiento (art. 12). Casos no previstos: los resuelve el Depto. Provincial (se anota el oficio).
// Reglas: por defecto el Decreto 67. El administrador puede cambiarlas bajo responsabilidad del colegio:
// queda en el historial del colegio y se avisa al dueño de AUKA.
using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

[Authorize]
[Auka.Web.Services.NoInspectoria]
public class SituacionFinalController : Controller
{
    private readonly ApplicationDbContext _context;
    public SituacionFinalController(ApplicationDbContext context) => _context = context;

    private int UsuarioId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    private int ColegioId() => int.TryParse(User.FindFirst("ColegioId")?.Value, out var id) ? id : 0;
    private static DateOnly Hoy() => DateOnly.FromDateTime(DateTime.Now);

    private bool EsAdmin => User.IsInRole("SuperAdmin");
    private bool VeTodo => EsAdmin || User.IsInRole("Director") || User.IsInRole("UTP") || User.IsInRole("Orientadora");
    private bool HaceInforme => EsAdmin || User.IsInRole("UTP");
    private bool Decide => EsAdmin || User.IsInRole("Director");

    public sealed class CursoVm
    {
        public Curso Curso { get; set; } = null!;
        public List<Promocion.Estado> Alumnos { get; set; } = new();
        public Dictionary<int, SituacionFinal> Fichas { get; set; } = new();
        public ReglasPromocion Reglas { get; set; } = new();
        public bool EsFinal { get; set; }
        public DateOnly? FinClases { get; set; }
        public bool PuedeInforme { get; set; }
        public bool PuedeDecidir { get; set; }
        public bool PuedePlan { get; set; }
        public Dictionary<int, string> Autores { get; set; } = new();
        public List<CierrePeriodo> Cierres { get; set; } = new();
        public bool PuedeCerrar { get; set; }
    }

    private Task<bool> PuedeVerAsync(Curso c) => Task.FromResult(VeTodo || (User.IsInRole("Docente") && c.ProfesorJefeId == UsuarioId()));

    // ---------------------------------------------------------------- Cursos (resumen) y un curso
    [HttpGet]
    public async Task<IActionResult> Index(int? cursoId)
    {
        if (cursoId == null)
        {
            var anio = DateTime.Now.Year;
            var q = _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio && c.Nombre != "Pacientes");
            if (!VeTodo) { var yo = UsuarioId(); q = q.Where(c => c.ProfesorJefeId == yo); }
            var cursos = (await q.ToListAsync()).Where(c => !PautaParvulos.EsParvulo(c.Nombre)).OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).ToList();
            if (cursos.Count == 0) return RedirectToAction("AccesoDenegado", "Account");
            if (cursos.Count == 1) return RedirectToAction(nameof(Index), new { cursoId = cursos[0].Id });
            var resumen = new List<(Curso C, int Alumnos, int Riesgo, int Pendientes)>();
            var fichas = await _context.SituacionesFinales.AsNoTracking().Where(s => s.Anio == anio).Select(s => new { s.CursoId, s.EstudianteId, s.Resultado }).ToListAsync();
            foreach (var c in cursos)
            {
                var est = await Promocion.CursoAsync(_context, c, Hoy());
                var riesgo = est.Where(e => e.EnRiesgo).Select(e => e.EstudianteId).ToList();
                resumen.Add((c, est.Count, riesgo.Count, riesgo.Count(id => !fichas.Any(f => f.EstudianteId == id && f.Resultado != null))));
            }
            ViewBag.Resumen = resumen;
            ViewBag.Reglas = await Promocion.ReglasAsync(_context, ColegioId());
            return View("Cursos");
        }

        var curso = await _context.Cursos.AsNoTracking().Include(c => c.ProfesorJefe).FirstOrDefaultAsync(c => c.Id == cursoId);
        if (curso == null) return NotFound();
        if (!await PuedeVerAsync(curso)) return RedirectToAction("AccesoDenegado", "Account");
        if (PautaParvulos.EsParvulo(curso.Nombre)) { TempData["SuccessMessage"] = "En prekínder y kínder no hay situación final: se usa la pauta de logros y el informe al hogar."; return RedirectToAction("Curso", "Parvulos", new { id = curso.Id }); }

        var vm = new CursoVm
        {
            Curso = curso,
            Alumnos = await Promocion.CursoAsync(_context, curso, Hoy()),
            Reglas = await Promocion.ReglasAsync(_context, curso.ColegioId),
            FinClases = await CalendarioEscolar.FinClasesAsync(_context, curso.ColegioId, curso.AnioAcademico),
            PuedeInforme = HaceInforme,
            PuedeDecidir = Decide,
            PuedePlan = HaceInforme || Decide || curso.ProfesorJefeId == UsuarioId()
        };
        vm.EsFinal = vm.FinClases is DateOnly f ? Hoy() >= f : Hoy().Month == 12;
        vm.Cierres = await _context.CierresPeriodo.AsNoTracking().Where(x => x.CursoId == curso.Id && x.Anio == curso.AnioAcademico).OrderBy(x => x.Periodo).ToListAsync();
        vm.PuedeCerrar = HaceInforme || curso.ProfesorJefeId == UsuarioId();
        vm.Fichas = await _context.SituacionesFinales.AsNoTracking().Where(s => s.CursoId == curso.Id && s.Anio == curso.AnioAcademico).ToDictionaryAsync(s => s.EstudianteId);
        var autores = vm.Fichas.Values.SelectMany(s => new[] { s.InformePorId, s.DecididoPorId }).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
        vm.Autores = await _context.Usuarios.AsNoTracking().Where(u => autores.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        return View("Curso", vm);
    }

    private async Task<(Curso? Curso, Promocion.Estado? Est, SituacionFinal Ficha)> CargarAsync(int estudianteId)
    {
        var est = await _context.Estudiantes.AsNoTracking().FirstOrDefaultAsync(e => e.Id == estudianteId);
        var curso = est == null ? null : await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(c => c.Id == est.CursoId);
        if (curso == null) return (null, null, new SituacionFinal());
        var estado = (await Promocion.CursoAsync(_context, curso, Hoy())).FirstOrDefault(x => x.EstudianteId == estudianteId);
        var ficha = await _context.SituacionesFinales.FirstOrDefaultAsync(s => s.EstudianteId == estudianteId && s.Anio == curso.AnioAcademico);
        if (ficha == null)
        {
            ficha = new SituacionFinal { ColegioId = curso.ColegioId, EstudianteId = estudianteId, CursoId = curso.Id, Anio = curso.AnioAcademico };
            _context.SituacionesFinales.Add(ficha);
        }
        return (curso, estado, ficha);
    }

    private static string Limpio(string? s, int max) => (s ?? "").Trim() is var t && t.Length > max ? t[..max] : (s ?? "").Trim();

    private void Avisar(int colegioId, int usuarioId, string titulo, string mensaje, string enlace) =>
        _context.Notificaciones.Add(new Notificacion { ColegioId = colegioId, UsuarioId = usuarioId, Titulo = titulo, Mensaje = mensaje, Enlace = enlace, CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });

    // ---------------------------------------------------------------- Paso 2: informe de la UTP
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Informe(int estudianteId, string? informe, string? visionFamilia)
    {
        if (!HaceInforme) return RedirectToAction("AccesoDenegado", "Account");
        var (curso, est, ficha) = await CargarAsync(estudianteId);
        if (curso == null || est == null) return NotFound();
        if (string.IsNullOrWhiteSpace(informe))
        {
            TempData["Error"] = "Escribe el informe antes de guardarlo.";
            return RedirectToAction(nameof(Index), new { cursoId = curso.Id });
        }
        ficha.Informe = Limpio(informe, 4000);
        ficha.VisionFamilia = Limpio(visionFamilia, 2000);
        ficha.Asistencia = est.Asistencia;
        ficha.PromedioGeneral = est.PromedioGeneral;
        ficha.Reprobadas = est.Reprobadas.Count > 0 ? Limpio(string.Join(", ", est.Reprobadas), 300) : null;
        ficha.InformePorId = UsuarioId();
        ficha.InformeUtc = DateTime.UtcNow;
        // El director/a recibe el aviso para decidir
        var directores = await _context.Usuarios.Where(u => u.ColegioId == curso.ColegioId && u.Activo && u.Rol == RolUsuario.Director).Select(u => u.Id).ToListAsync();
        foreach (var d in directores)
            Avisar(curso.ColegioId, d, "🎓 Informe de situación final listo", $"{est.Nombre} ({curso.Nombre} {curso.Letra}) tiene su informe. Falta tu decisión.", $"/SituacionFinal?cursoId={curso.Id}#a{estudianteId}");
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"📝 Informe de {est.Nombre} guardado. Se avisó a dirección.";
        return Redirect($"/SituacionFinal?cursoId={curso.Id}#a{estudianteId}");
    }

    // ---------------------------------------------------------------- Decisión del director/a
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decidir(int estudianteId, ResultadoFinal resultado, string? motivo, DateOnly? consultaConsejo, string? oficio)
    {
        if (!Decide) return RedirectToAction("AccesoDenegado", "Account");
        var (curso, est, ficha) = await CargarAsync(estudianteId);
        if (curso == null || est == null) return NotFound();
        string? error = null;
        if (string.IsNullOrWhiteSpace(ficha.Informe)) error = "Primero la UTP debe escribir el informe (Decreto 67, art. 11).";
        else if (string.IsNullOrWhiteSpace(motivo)) error = "Escribe el motivo de la decisión.";
        else if (resultado == ResultadoFinal.PromovidoConAutorizacion && consultaConsejo == null)
            error = "Para autorizar la promoción con menos asistencia, indica la fecha en que se consultó al Consejo de Profesores (art. 10).";
        if (error != null) { TempData["Error"] = error; return Redirect($"/SituacionFinal?cursoId={curso.Id}#a{estudianteId}"); }

        ficha.Resultado = resultado;
        ficha.Motivo = Limpio(motivo, 2000);
        ficha.ConsultaConsejo = consultaConsejo;
        ficha.OficioProvincial = string.IsNullOrWhiteSpace(oficio) ? null : Limpio(oficio, 80);
        ficha.DecididoPorId = UsuarioId();
        ficha.DecididoUtc = DateTime.UtcNow;
        var texto = resultado switch { ResultadoFinal.Repite => "repite", ResultadoFinal.PromovidoConAutorizacion => "pasa con autorización", _ => "pasa de curso" };
        var avisar = new List<int>();
        if (curso.ProfesorJefeId is int j) avisar.Add(j);
        avisar.AddRange(await _context.Usuarios.Where(u => u.ColegioId == curso.ColegioId && u.Activo && u.Rol == RolUsuario.UTP).Select(u => u.Id).ToListAsync());
        foreach (var u in avisar.Distinct())
            Avisar(curso.ColegioId, u, "🎓 Decisión de situación final", $"{est.Nombre} ({curso.Nombre} {curso.Letra}): {texto}. Falta el plan de acompañamiento.", $"/SituacionFinal?cursoId={curso.Id}#a{estudianteId}");
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"✅ Decisión registrada: {est.Nombre} {texto}.";
        return Redirect($"/SituacionFinal?cursoId={curso.Id}#a{estudianteId}");
    }

    // ---------------------------------------------------------------- Paso 3: plan de acompañamiento
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Plan(int estudianteId, string? plan)
    {
        var (curso, est, ficha) = await CargarAsync(estudianteId);
        if (curso == null || est == null) return NotFound();
        if (!(HaceInforme || Decide || curso.ProfesorJefeId == UsuarioId())) return RedirectToAction("AccesoDenegado", "Account");
        ficha.PlanAcompanamiento = Limpio(plan, 3000);
        ficha.PlanUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"🤝 Plan de acompañamiento de {est.Nombre} guardado.";
        return Redirect($"/SituacionFinal?cursoId={curso.Id}#a{estudianteId}");
    }

    // ---------------------------------------------------------------- Cerrar período (semestre o trimestre)
    /// <summary>
    /// El profesor/a jefe o la UTP cierra el período del curso: queda la foto (cuántos en riesgo) y salen los avisos.
    /// Avisos de riesgo: profesor/a jefe, profesor/a de cada asignatura bajo la nota mínima, UTP y (si el colegio lo
    /// tiene así) el alumno/a y su familia. Nunca se dice cuántos días puede faltar.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CerrarPeriodo(int cursoId, int periodo)
    {
        var curso = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cursoId);
        if (curso == null) return NotFound();
        if (!(HaceInforme || curso.ProfesorJefeId == UsuarioId())) return RedirectToAction("AccesoDenegado", "Account");
        var reglas = await Promocion.ReglasAsync(_context, curso.ColegioId);
        var max = reglas.Regimen == "Trimestral" ? 3 : 2;
        if (periodo < 1 || periodo > max) return BadRequest();
        if (await _context.CierresPeriodo.AnyAsync(x => x.CursoId == cursoId && x.Anio == curso.AnioAcademico && x.Periodo == periodo))
        {
            TempData["Error"] = "Ese período ya estaba cerrado.";
            return RedirectToAction(nameof(Index), new { cursoId });
        }
        var est = await Promocion.CursoAsync(_context, curso, Hoy());
        var riesgo = est.Where(e => e.EnRiesgo).ToList();
        _context.CierresPeriodo.Add(new CierrePeriodo { ColegioId = curso.ColegioId, CursoId = cursoId, Anio = curso.AnioAcademico, Periodo = periodo, Alumnos = est.Count, EnRiesgo = riesgo.Count, CerradoPorId = UsuarioId() });

        var nomPeriodo = Promocion.NombrePeriodo(reglas, periodo);
        var nomCurso = $"{curso.Nombre} {curso.Letra}".Trim();
        var enlace = $"/SituacionFinal?cursoId={cursoId}";
        var utps = await _context.Usuarios.Where(u => u.ColegioId == curso.ColegioId && u.Activo && u.Rol == RolUsuario.UTP).Select(u => u.Id).ToListAsync();
        var equipo = utps.ToList(); if (curso.ProfesorJefeId is int j) equipo.Add(j);
        foreach (var u in equipo.Distinct())
            Avisar(curso.ColegioId, u, $"📊 {nomCurso}: {nomPeriodo} cerrado", riesgo.Count == 0 ? "Ningún alumno/a en riesgo de repitencia." : $"{riesgo.Count} alumno/a(s) en riesgo: {string.Join(", ", riesgo.Take(8).Select(r => r.Nombre))}{(riesgo.Count > 8 ? "..." : "")}.", enlace);

        // Profesor/a de cada asignatura con alumnos/as bajo la nota mínima
        var asigs = await _context.Asignaturas.AsNoTracking().Where(a => a.CursoId == cursoId).Select(a => new { a.Nombre, a.DocenteId }).ToListAsync();
        foreach (var g in riesgo.SelectMany(r => r.Reprobadas.Select(a => (Asig: a, r.Nombre))).GroupBy(x => Csv.Clave(x.Asig)))
            foreach (var prof in asigs.Where(a => Csv.Clave(a.Nombre) == g.Key && a.DocenteId > 0).Select(a => a.DocenteId).Distinct())
                Avisar(curso.ColegioId, prof, $"📚 {g.First().Asig} · {nomCurso}: alumnos/as en riesgo", $"Bajo {reglas.NotaMinima:0.0} en {g.First().Asig}: {string.Join(", ", g.Select(x => x.Nombre))}. Están en riesgo de repitencia; revisa cómo apoyarlos.", $"/Notas/Libro?cursoId={cursoId}&ramo={Uri.EscapeDataString(g.First().Asig)}");

        // Familia y alumno/a: mensaje amable, sin números de días que puede faltar
        if (reglas.AvisoFamilia != "Manual")
            foreach (var r in riesgo)
            {
                var por = new List<string>();
                if (r.RiesgoAsistencia) por.Add($"asistencia de {r.Asistencia:0.0}%");
                if (r.RiesgoNotas) por.Add($"asignaturas bajo {reglas.NotaMinima:0.0}: {string.Join(", ", r.Reprobadas)}");
                var msg = $"Al cierre del {nomPeriodo.ToLower()}, {r.Nombre} necesita apoyo ({string.Join("; ", por)}). Conversa con su profesor/a jefe: todavía hay tiempo para mejorar.";
                var familia = await _context.EstudiantesApoderados.AsNoTracking().Where(x => x.EstudianteId == r.EstudianteId && x.Apoderado != null).Select(x => x.Apoderado!.UsuarioId).ToListAsync();
                foreach (var u in familia.Distinct()) Avisar(curso.ColegioId, u, "📚 Aviso de apoyo", msg, $"/SituacionFinal/Mia?estudianteId={r.EstudianteId}");
                var alumnoUid = await _context.Estudiantes.AsNoTracking().Where(e => e.Id == r.EstudianteId && e.AccesoPropio).Select(e => (int?)e.UsuarioId).FirstOrDefaultAsync();
                if (alumnoUid is int au) Avisar(curso.ColegioId, au, "📚 Vamos que se puede", $"Al cierre del {nomPeriodo.ToLower()} necesitas apoyo ({string.Join("; ", por)}). Habla con tu profesor/a jefe: todavía hay tiempo.", "/SituacionFinal/Mia");
            }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"🔒 {nomPeriodo} cerrado. {riesgo.Count} alumno/a(s) en riesgo; se enviaron los avisos.";
        return RedirectToAction(nameof(Index), new { cursoId });
    }

    // ---------------------------------------------------------------- Informe para imprimir o guardar en PDF
    [HttpGet]
    public async Task<IActionResult> Informe(int estudianteId)
    {
        var est = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).FirstOrDefaultAsync(e => e.Id == estudianteId);
        var curso = est == null ? null : await _context.Cursos.AsNoTracking().Include(c => c.ProfesorJefe).FirstOrDefaultAsync(c => c.Id == est.CursoId);
        if (est == null || curso == null) return NotFound();
        if (!await PuedeVerAsync(curso)) return RedirectToAction("AccesoDenegado", "Account");
        ViewBag.Estudiante = est; ViewBag.Curso = curso;
        ViewBag.Estado = (await Promocion.CursoAsync(_context, curso, Hoy())).FirstOrDefault(x => x.EstudianteId == estudianteId);
        ViewBag.Ficha = await _context.SituacionesFinales.AsNoTracking().FirstOrDefaultAsync(s => s.EstudianteId == estudianteId && s.Anio == curso.AnioAcademico);
        ViewBag.Reglas = await Promocion.ReglasAsync(_context, curso.ColegioId);
        var f = (SituacionFinal?)ViewBag.Ficha;
        var ids = new[] { f?.InformePorId, f?.DecididoPorId }.Where(x => x != null).Select(x => x!.Value).ToList();
        ViewBag.Autores = await _context.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        ViewBag.Colegio = User.FindFirst("ColegioNombre")?.Value ?? "";
        // Lo impreso lleva solo el logo del colegio (nunca el de AUKA)
        ViewBag.LogoColegio = await _context.Colegios.AsNoTracking().Where(c => c.Id == curso.ColegioId && c.LogoRuta != null).Select(c => (int?)c.Id).FirstOrDefaultAsync();
        return View();
    }

    // ---------------------------------------------------------------- Lo que ve el alumno/a y su familia
    /// <summary>
    /// Alumno/a (lo suyo) y apoderado/a (sus pupilos): cómo va el año, en tono positivo. Nunca cuántos días puede faltar.
    /// La decisión final se ve cuando el director/a la registra, junto con el plan de acompañamiento (art. 12).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Mia(int? estudianteId)
    {
        var uid = UsuarioId();
        Estudiante? est = null;
        if (User.IsInRole("Estudiante"))
            est = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).FirstOrDefaultAsync(e => e.UsuarioId == uid);
        else if (User.IsInRole("Apoderado"))
        {
            var hijos = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario)
                .Where(e => e.Apoderados.Any(x => x.Apoderado != null && x.Apoderado.UsuarioId == uid)).ToListAsync();
            est = hijos.FirstOrDefault(h => h.Id == estudianteId) ?? (estudianteId == null && hijos.Count > 0 ? hijos[0] : null);
            ViewBag.Hijos = hijos.Select(h => (h.Id, h.Usuario?.Nombre ?? "")).ToList();
        }
        if (est == null) return RedirectToAction("AccesoDenegado", "Account");
        var curso = await _context.Cursos.AsNoTracking().Include(c => c.ProfesorJefe).FirstOrDefaultAsync(c => c.Id == est.CursoId);
        if (curso == null) return NotFound();
        ViewBag.Estudiante = est; ViewBag.Curso = curso;
        ViewBag.Estado = (await Promocion.CursoAsync(_context, curso, Hoy())).FirstOrDefault(x => x.EstudianteId == est.Id);
        ViewBag.Ficha = await _context.SituacionesFinales.AsNoTracking().FirstOrDefaultAsync(s => s.EstudianteId == est.Id && s.Anio == curso.AnioAcademico && s.Resultado != null);
        ViewBag.Reglas = await Promocion.ReglasAsync(_context, curso.ColegioId);
        ViewBag.EsAlumno = User.IsInRole("Estudiante");
        return View();
    }

    // ---------------------------------------------------------------- Reglas de promoción del colegio
    [HttpGet]
    public async Task<IActionResult> Reglas()
    {
        if (!(EsAdmin || User.IsInRole("Director") || User.IsInRole("UTP"))) return RedirectToAction("AccesoDenegado", "Account");
        ViewBag.Puede = EsAdmin;
        var colegioId = ColegioId();
        ViewBag.Historial = await _context.HistorialColegios.AsNoTracking().Where(h => h.ColegioRefId == colegioId && h.Tipo == "Reglas de promoción")
            .OrderByDescending(h => h.FechaUtc).Take(10).ToListAsync();
        return View(await Promocion.ReglasAsync(_context, colegioId));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reglas(decimal notaMinima, decimal unaReprobada, decimal dosReprobadas, decimal asistenciaMinima,
        bool redondear, string? noInciden, bool acepto, string? regimen, DateOnly? finPeriodo1, DateOnly? finPeriodo2, string? avisoFamilia, bool restaurar = false)
    {
        if (!EsAdmin) return RedirectToAction("AccesoDenegado", "Account");
        var colegioId = ColegioId();
        var r = await _context.ReglasPromocion.FirstOrDefaultAsync(x => x.ColegioId == colegioId);
        if (r == null) { r = new ReglasPromocion { ColegioId = colegioId }; _context.ReglasPromocion.Add(r); }
        var antes = $"nota {r.NotaMinima:0.0}, 1 reprobada {r.PromedioUnaReprobada:0.0}, 2 reprobadas {r.PromedioDosReprobadas:0.0}, asistencia {r.AsistenciaMinima:0.#}%, redondeo {(r.RedondearAsistencia ? "sí" : "no")}, no inciden: {r.NoInciden}";
        if (restaurar)
        {
            var d = Promocion.Decreto67();
            r.NotaMinima = d.NotaMinima; r.PromedioUnaReprobada = d.PromedioUnaReprobada; r.PromedioDosReprobadas = d.PromedioDosReprobadas;
            r.AsistenciaMinima = d.AsistenciaMinima; r.RedondearAsistencia = false; r.NoInciden = d.NoInciden;
        }
        else
        {
            if (notaMinima is < 1 or > 7 || unaReprobada is < 1 or > 7 || dosReprobadas is < 1 or > 7 || asistenciaMinima is < 50 or > 100)
            { TempData["Error"] = "Revisa los valores: las notas van de 1,0 a 7,0 y la asistencia de 50% a 100%."; return RedirectToAction(nameof(Reglas)); }
            r.NotaMinima = Math.Round(notaMinima, 1); r.PromedioUnaReprobada = Math.Round(unaReprobada, 1); r.PromedioDosReprobadas = Math.Round(dosReprobadas, 1);
            r.AsistenciaMinima = Math.Round(asistenciaMinima, 1); r.RedondearAsistencia = redondear;
            r.NoInciden = string.IsNullOrWhiteSpace(noInciden) ? null : Limpio(noInciden, 300);
            if (!Promocion.EsDecreto67(r) && !acepto)
            {
                TempData["Error"] = "Estas reglas son distintas al Decreto 67. Para guardarlas, marca la casilla de responsabilidad del colegio.";
                return RedirectToAction(nameof(Reglas));
            }
        }
        // El período (semestral/trimestral) y los avisos no cambian el Decreto 67: los define el reglamento de cada colegio
        r.Regimen = regimen == "Trimestral" ? "Trimestral" : "Semestral";
        r.FinPeriodo1 = finPeriodo1;
        r.FinPeriodo2 = r.Regimen == "Trimestral" ? finPeriodo2 : null;
        r.AvisoFamilia = avisoFamilia == "Manual" ? "Manual" : "Cierre";
        r.ModificadoPorId = UsuarioId(); r.ModificadoUtc = DateTime.UtcNow;
        var ahora = $"nota {r.NotaMinima:0.0}, 1 reprobada {r.PromedioUnaReprobada:0.0}, 2 reprobadas {r.PromedioDosReprobadas:0.0}, asistencia {r.AsistenciaMinima:0.#}%, redondeo {(r.RedondearAsistencia ? "sí" : "no")}, no inciden: {r.NoInciden}";
        var propias = !Promocion.EsDecreto67(r);
        var nombre = User.FindFirst("ColegioNombre")?.Value ?? $"Colegio {colegioId}";
        _context.HistorialColegios.Add(new HistorialColegio
        {
            ColegioRefId = colegioId, Tipo = "Reglas de promoción", PorUsuarioId = UsuarioId(), FechaUtc = DateTime.UtcNow,
            Detalle = (propias ? "⚠️ Reglas propias, bajo responsabilidad del colegio. " : "✅ Decreto 67. ") + $"Antes: {antes}. Ahora: {ahora}."
        });
        // Aviso al dueño de AUKA (queda como respaldo)
        var duenos = await _context.Usuarios.IgnoreQueryFilters().Where(u => u.Activo && u.Rol == RolUsuario.AdminPlataforma).Select(u => new { u.Id, u.ColegioId }).ToListAsync();
        foreach (var d in duenos)
            _context.Notificaciones.Add(new Notificacion { ColegioId = d.ColegioId, UsuarioId = d.Id, Titulo = propias ? "⚠️ Colegio cambió las reglas de promoción" : "✅ Colegio volvió al Decreto 67",
                Mensaje = $"{nombre}: {ahora}." + (propias ? " Confirmó que lo hace bajo su responsabilidad." : ""), Enlace = "/Plataforma", CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = propias ? "⚠️ Reglas propias guardadas bajo responsabilidad del colegio. Quedó en el historial." : "✅ Reglas del Decreto 67 guardadas.";
        return RedirectToAction(nameof(Reglas));
    }
}
