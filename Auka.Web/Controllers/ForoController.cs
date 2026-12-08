using System.Globalization;
using System.Security.Claims;
using System.Text;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Foro del curso y de cada asignatura (Ley 21.430: derecho a ser oído; Ley 20.536: prevenir el acoso, también por medios tecnológicos).
/// - Sin mensajes privados entre alumnos/as: todo queda a la vista del curso y del profesor/a.
/// - Solo texto para los alumnos/as (sin fotos ni archivos); el profesor/a puede poner enlaces.
/// - Siempre abierto. Cuidado: moderación del profesor/a, filtro de groserías, reportes y máximo 20 mensajes por hora por alumno/a.
/// - Modera el profesor/a jefe y los profesores/as del curso o de la asignatura; Convivencia y dirección pueden ocultar.
/// - "Reportar" llega a Convivencia y al profesor/a jefe. Al ocultar queda registro de quién lo escribió.
/// - Filtro de groserías antes de publicar (el colegio agrega palabras). El apoderado/a no ve el foro.
/// </summary>
[Authorize]
public class ForoController : Controller
{
    private readonly ApplicationDbContext _context;
    public ForoController(ApplicationDbContext context) { _context = context; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private static string Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length > max ? s[..max] : s; }
    private bool EsDireccion => User.IsInRole("UTP") || User.IsInRole("Director") || User.IsInRole("SuperAdmin");

    public enum Papel { Ninguno, Alumno, Moderador }

    /// <summary>Qué puede hacer esta persona en el foro de ese curso (y asignatura, si es el foro de una asignatura).</summary>
    private async Task<Papel> PapelAsync(int cursoId, int? asignaturaId)
    {
        var yo = UsuarioId();
        if (User.IsInRole("Estudiante") && await _context.Estudiantes.AnyAsync(e => e.UsuarioId == yo && e.CursoId == cursoId)) return Papel.Alumno;
        if (EsDireccion) return Papel.Moderador;
        if (await _context.Colegios.AnyAsync(c => c.Id == ColegioId() && c.CoordinadorConvivenciaId == yo)) return Papel.Moderador;
        if (User.IsInRole("Docente"))
        {
            if (await _context.Cursos.AnyAsync(c => c.Id == cursoId && c.ProfesorJefeId == yo)) return Papel.Moderador;
            if (asignaturaId == null) { if (await _context.ClasesHorario.AnyAsync(c => c.CursoId == cursoId && c.ProfesorId == yo)) return Papel.Moderador; }
            else
            {
                var a = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == asignaturaId && x.CursoId == cursoId);
                if (a != null && (a.DocenteId == yo || (await _context.ClasesHorario.AsNoTracking().Where(c => c.CursoId == cursoId && c.ProfesorId == yo).Select(c => c.Asignatura).ToListAsync()).Any(n => Csv.Clave(n) == Csv.Clave(a.Nombre))))
                    return Papel.Moderador;
            }
        }
        return Papel.Ninguno;
    }

    /// <summary>
    /// El foro está siempre abierto (decisión del colegio/AUKA, 8-dic-2026). Se deja este punto único por si un colegio
    /// quisiera horarios en el futuro. El cuidado está en la moderación, el filtro, los reportes y el límite de 20 mensajes por hora.
    /// </summary>
    public static Task<(bool abierto, string? motivo)> AbiertoAsync(ApplicationDbContext db, int cursoId, DateTime utc)
        => Task.FromResult<(bool, string?)>((true, null));

    // ---------------------------------------------------------------- Filtro de groserías
    private static readonly string[] Groserias =
    {
        "weon", "weona", "weones", "wea", "weas", "hueon", "hueona", "huevon", "huevona", "aweonao", "aweonaos", "aweonado", "aweonada", "sacowea",
        "conchetumare", "conchetumadre", "conchesumare", "chuchetumare", "ctm", "csm", "hdp", "qliao", "ql", "culiao", "culiaos", "culiado", "culia",
        "puta", "putas", "puto", "putos", "mierda", "mierdas", "maricon", "maricona", "maraco", "maraca", "perra", "zorra", "pichula",
        "imbecil", "imbeciles", "idiota", "idiotas", "estupido", "estupida", "estupidos", "tarado", "tarada", "pendejo", "pendeja", "chucha", "pajero", "pajera"
    };

    public static string Normalizar(string texto)
    {
        var d = texto.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        char prev = '\0';
        foreach (var ch0 in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch0) == UnicodeCategory.NonSpacingMark) continue;
            var ch = ch0 switch { '0' => 'o', '1' => 'i', '3' => 'e', '4' => 'a', '@' => 'a', '$' => 's', '5' => 's', _ => ch0 };
            if (!char.IsLetter(ch)) ch = ' ';
            if (ch == prev && ch != ' ') continue;   // "weeeon" -> "weon"
            sb.Append(ch); prev = ch;
        }
        return sb.ToString();
    }

    /// <summary>Devuelve la palabra que no se permite, o null si el texto está bien.</summary>
    public static string? Grosera(string texto, string? extras)
    {
        var lista = Groserias.Concat((extras ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Normalizar).Select(x => x.Trim()))
            .Where(x => x.Length > 1).Select(x => Normalizar(x).Trim()).ToHashSet();
        var palabras = Normalizar(texto).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in palabras) if (lista.Contains(p)) return p;
        var junto = string.Join("", palabras);
        foreach (var g in lista.Where(g => g.Length >= 8)) if (junto.Contains(g)) return g;   // "con che tu mare"
        return null;
    }

    private async Task<string?> RevisarTextoAsync(string texto)
    {
        var extras = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.PalabrasFiltro).FirstOrDefaultAsync();
        return Grosera(texto, extras) is null ? null
            : "Tu mensaje tiene una palabra que no corresponde en el foro del curso. Escríbelo de otra forma: aquí nos tratamos con respeto. 🙂";
    }

    // ---------------------------------------------------------------- Lista de temas
    public sealed record ForoOpcion(int? AsignaturaId, string Nombre);
    public sealed record TemaFilaVm(ForoTema T, string Autor, int Respuestas, bool Reportado);

    public sealed class ForoVm
    {
        public int CursoId { get; set; }
        public int? AsignaturaId { get; set; }
        public string Curso { get; set; } = "";
        public string Nombre { get; set; } = "";
        public Papel Papel { get; set; }
        public bool Abierto { get; set; }
        public string? MotivoCerrado { get; set; }
        public List<ForoOpcion> Foros { get; set; } = new();
        public List<TemaFilaVm> Temas { get; set; } = new();
        public List<OpcionVm> Cursos { get; set; } = new();
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? cursoId, int? asignaturaId)
    {
        if (User.IsInRole("Apoderado") && !User.IsInRole("Docente") && !EsDireccion) return RedirectToAction("Index", "Home");
        var yo = UsuarioId();
        if (User.IsInRole("Estudiante"))
            cursoId = await _context.Estudiantes.Where(e => e.UsuarioId == yo).Select(e => (int?)e.CursoId).FirstOrDefaultAsync();
        var cursos = new List<OpcionVm>();
        if (!User.IsInRole("Estudiante"))
        {
            var anio = DateTime.Now.Year;
            var todos = await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio && c.Nombre != "Pacientes").ToListAsync();
            HashSet<int>? mios = CursosController.SoloDocente(User) ? await CursosController.CursosDelProfesorAsync(_context, yo) : null;
            cursos = todos.Where(c => mios == null || mios.Contains(c.Id)).OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra)
                .Select(c => new OpcionVm(c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList();
            cursoId ??= cursos.FirstOrDefault()?.Id;
        }
        if (cursoId == null) return RedirectToAction("Index", "Home");
        var papel = await PapelAsync(cursoId.Value, asignaturaId);
        if (papel == Papel.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var curso = await _context.Cursos.AsNoTracking().FirstAsync(c => c.Id == cursoId);
        var ramos = await AulaController.AsignaturasDelCursoAsync(_context, curso);
        var vm = new ForoVm
        {
            CursoId = curso.Id, AsignaturaId = asignaturaId, Curso = (curso.Nombre + " " + curso.Letra).Trim(), Papel = papel, Cursos = cursos,
            Foros = new List<ForoOpcion> { new(null, "Foro del curso") }.Concat(ramos.Select(r => new ForoOpcion(r.Id, r.Nombre))).ToList()
        };
        vm.Nombre = asignaturaId == null ? "Foro del curso" : ramos.FirstOrDefault(r => r.Id == asignaturaId)?.Nombre ?? "Asignatura";
        (vm.Abierto, vm.MotivoCerrado) = await AbiertoAsync(_context, curso.Id, DateTime.UtcNow);
        var q = _context.ForoTemas.AsNoTracking().Where(t => t.CursoId == curso.Id && t.AsignaturaId == asignaturaId);
        if (papel == Papel.Alumno) q = q.Where(t => !t.Oculto);
        var temas = await q.OrderByDescending(t => t.Fijado).ThenByDescending(t => t.UltimaActividadUtc).Take(80).ToListAsync();
        var ids = temas.Select(t => t.Id).ToList();
        var resp = await _context.ForoMensajes.AsNoTracking().Where(m => ids.Contains(m.TemaId) && (papel != Papel.Alumno || !m.Oculto))
            .GroupBy(m => m.TemaId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var rep = papel == Papel.Moderador ? await _context.ForoReportes.AsNoTracking().Where(r => ids.Contains(r.TemaId) && !r.Resuelto).Select(r => r.TemaId).Distinct().ToListAsync() : new List<int>();
        var nombres = await NombresAsync(temas.Select(t => t.AutorId));
        vm.Temas = temas.Select(t => new TemaFilaVm(t, nombres.GetValueOrDefault(t.AutorId, "—"), resp.GetValueOrDefault(t.Id), rep.Contains(t.Id))).ToList();
        return View(vm);
    }

    /// <summary>Cómo se muestra cada autor/a: alumno/a "Nombre A." y personal "Prof. Nombre Apellido".</summary>
    private async Task<Dictionary<int, string>> NombresAsync(IEnumerable<int> ids)
    {
        var l = ids.Distinct().ToList();
        return (await _context.Usuarios.AsNoTracking().Where(u => l.Contains(u.Id)).Select(u => new { u.Id, u.Nombre, u.Apellido, u.Rol }).ToListAsync())
            .ToDictionary(u => u.Id, u => u.Rol == RolUsuario.Estudiante
                ? $"{u.Nombre.Split(' ')[0]} {(string.IsNullOrEmpty(u.Apellido) ? "" : u.Apellido[0] + ".")}".Trim()
                : $"{(u.Rol == RolUsuario.Docente ? "Prof. " : "")}{u.Nombre} {u.Apellido}".Trim());
    }

    private async Task<IActionResult?> PuedeEscribirAsync(int cursoId, int? asignaturaId, Papel papel)
    {
        if (papel == Papel.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        if (papel == Papel.Alumno)
        {
            var (abierto, motivo) = await AbiertoAsync(_context, cursoId, DateTime.UtcNow);
            if (!abierto) { TempData["Error"] = motivo; return RedirectToAction(nameof(Index), new { cursoId, asignaturaId }); }
            var hace = DateTime.UtcNow.AddHours(-1); var yo = UsuarioId();
            var n = await _context.ForoMensajes.CountAsync(m => m.AutorId == yo && m.CreadoUtc >= hace) + await _context.ForoTemas.CountAsync(t => t.AutorId == yo && t.CreadoUtc >= hace);
            if (n >= 20) { TempData["Error"] = "Escribiste muchos mensajes en la última hora. Tómate un descanso y vuelve más tarde."; return RedirectToAction(nameof(Index), new { cursoId, asignaturaId }); }
        }
        return null;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NuevoTema(int cursoId, int? asignaturaId, string? titulo, string? texto)
    {
        var papel = await PapelAsync(cursoId, asignaturaId);
        if (await PuedeEscribirAsync(cursoId, asignaturaId, papel) is IActionResult fuera) return fuera;
        titulo = Corta(titulo, 120); texto = Corta(texto, 2000);
        if (titulo.Length < 3 || texto.Length < 2) { TempData["Error"] = "Escribe un título y tu pregunta o comentario."; return RedirectToAction(nameof(Index), new { cursoId, asignaturaId }); }
        if (await RevisarTextoAsync(titulo + " " + texto) is string aviso) { TempData["Error"] = aviso; TempData["Borrador"] = texto; return RedirectToAction(nameof(Index), new { cursoId, asignaturaId }); }
        var t = new ForoTema { CursoId = cursoId, AsignaturaId = asignaturaId, Titulo = titulo, Texto = texto, AutorId = UsuarioId(), CreadoUtc = DateTime.UtcNow, UltimaActividadUtc = DateTime.UtcNow };
        _context.ForoTemas.Add(t);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Tema), new { id = t.Id });
    }

    // ---------------------------------------------------------------- Un tema
    public sealed record MensajeVm(ForoMensaje M, string Autor, bool DelPersonal, bool Reportado);

    public sealed class TemaVm
    {
        public ForoTema Tema { get; set; } = null!;
        public string Autor { get; set; } = "";
        public bool AutorPersonal { get; set; }
        public string Foro { get; set; } = "";
        public string Curso { get; set; } = "";
        public Papel Papel { get; set; }
        public bool Abierto { get; set; }
        public string? MotivoCerrado { get; set; }
        public List<MensajeVm> Mensajes { get; set; } = new();
        public bool TemaReportado { get; set; }
        public Dictionary<int, string> Ocultadores { get; set; } = new();
    }

    [HttpGet]
    public async Task<IActionResult> Tema(int id)
    {
        var t = await _context.ForoTemas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        var papel = await PapelAsync(t.CursoId, t.AsignaturaId);
        if (papel == Papel.Ninguno || (papel == Papel.Alumno && t.Oculto)) return RedirectToAction("AccesoDenegado", "Account");
        var msgs = await _context.ForoMensajes.AsNoTracking().Where(m => m.TemaId == id).OrderBy(m => m.CreadoUtc).ToListAsync();
        var autores = msgs.Select(m => m.AutorId).Append(t.AutorId).ToList();
        var nombres = await NombresAsync(autores);
        var personal = await _context.Usuarios.AsNoTracking().Where(u => autores.Contains(u.Id) && u.Rol != RolUsuario.Estudiante).Select(u => u.Id).ToListAsync();
        var reportados = papel == Papel.Moderador ? await _context.ForoReportes.AsNoTracking().Where(r => r.TemaId == id && !r.Resuelto).ToListAsync() : new List<ForoReporte>();
        var vm = new TemaVm
        {
            Tema = t, Autor = nombres.GetValueOrDefault(t.AutorId, "—"), AutorPersonal = personal.Contains(t.AutorId), Papel = papel,
            Curso = await _context.Cursos.AsNoTracking().Where(c => c.Id == t.CursoId).Select(c => c.Nombre + " " + c.Letra).FirstAsync(),
            Foro = t.AsignaturaId == null ? "Foro del curso" : await _context.Asignaturas.AsNoTracking().Where(a => a.Id == t.AsignaturaId).Select(a => a.Nombre).FirstOrDefaultAsync() ?? "Asignatura",
            Mensajes = msgs.Select(m => new MensajeVm(m, nombres.GetValueOrDefault(m.AutorId, "—"), personal.Contains(m.AutorId), reportados.Any(r => r.MensajeId == m.Id))).ToList(),
            TemaReportado = reportados.Any(r => r.MensajeId == null)
        };
        if (papel == Papel.Moderador)
            vm.Ocultadores = await NombresAsync(msgs.Where(m => m.OcultoPorId != null).Select(m => m.OcultoPorId!.Value).Append(t.OcultoPorId ?? 0));
        (vm.Abierto, vm.MotivoCerrado) = await AbiertoAsync(_context, t.CursoId, DateTime.UtcNow);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Responder(int temaId, string? texto)
    {
        var t = await _context.ForoTemas.FirstOrDefaultAsync(x => x.Id == temaId);
        if (t == null) return NotFound();
        var papel = await PapelAsync(t.CursoId, t.AsignaturaId);
        if (papel == Papel.Alumno && t.Oculto) return RedirectToAction("AccesoDenegado", "Account");
        if (await PuedeEscribirAsync(t.CursoId, t.AsignaturaId, papel) is IActionResult fuera) return RedirectToAction(nameof(Tema), new { id = temaId });
        texto = Corta(texto, 1500);
        if (texto.Length < 1) { TempData["Error"] = "Escribe tu respuesta."; return RedirectToAction(nameof(Tema), new { id = temaId }); }
        if (await RevisarTextoAsync(texto) is string aviso) { TempData["Error"] = aviso; TempData["Borrador"] = texto; return Redirect(Url.Action(nameof(Tema), new { id = temaId }) + "#responder"); }
        var yo = UsuarioId();
        _context.ForoMensajes.Add(new ForoMensaje { TemaId = temaId, Texto = texto, AutorId = yo, CreadoUtc = DateTime.UtcNow });
        t.UltimaActividadUtc = DateTime.UtcNow;
        if (t.AutorId != yo)
            _context.Notificaciones.Add(new Notificacion { UsuarioId = t.AutorId, Titulo = "💬 Respondieron en el foro", Mensaje = Corta(t.Titulo, 200), Enlace = $"/Foro/Tema/{t.Id}", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        return Redirect(Url.Action(nameof(Tema), new { id = temaId }) + "#fin");
    }

    // ---------------------------------------------------------------- Moderación y reportes
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ocultar(int temaId, int? mensajeId, bool ocultar = true, bool fijar = false)
    {
        var t = await _context.ForoTemas.FirstOrDefaultAsync(x => x.Id == temaId);
        if (t == null) return NotFound();
        if (await PapelAsync(t.CursoId, t.AsignaturaId) != Papel.Moderador) return RedirectToAction("AccesoDenegado", "Account");
        var yo = UsuarioId();
        if (fijar) { t.Fijado = !t.Fijado; }
        else if (mensajeId != null)
        {
            var m = await _context.ForoMensajes.FirstOrDefaultAsync(x => x.Id == mensajeId && x.TemaId == temaId);
            if (m == null) return NotFound();
            m.Oculto = ocultar; m.OcultoPorId = ocultar ? yo : null; m.OcultoUtc = ocultar ? DateTime.UtcNow : null;
        }
        else { t.Oculto = ocultar; t.OcultoPorId = ocultar ? yo : null; }
        // Ocultar resuelve los reportes de ese mensaje o tema
        if (ocultar && !fijar)
            foreach (var r in await _context.ForoReportes.Where(r => r.TemaId == temaId && r.MensajeId == mensajeId && !r.Resuelto).ToListAsync())
            { r.Resuelto = true; r.ResueltoPorId = yo; r.ResueltoUtc = DateTime.UtcNow; }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = fijar ? (t.Fijado ? "📌 Tema fijado arriba." : "Tema desfijado.") : ocultar ? "Oculto para los alumnos/as. Queda registro de quién lo escribió." : "Visible otra vez.";
        return RedirectToAction(nameof(Tema), new { id = temaId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reportar(int temaId, int? mensajeId, string? motivo)
    {
        var t = await _context.ForoTemas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == temaId);
        if (t == null) return NotFound();
        if (await PapelAsync(t.CursoId, t.AsignaturaId) == Papel.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var yo = UsuarioId();
        if (await _context.ForoReportes.AnyAsync(r => r.TemaId == temaId && r.MensajeId == mensajeId && r.ReportadoPorId == yo && !r.Resuelto))
        { TempData["SuccessMessage"] = "Ya lo habías reportado. Convivencia lo está revisando."; return RedirectToAction(nameof(Tema), new { id = temaId }); }
        motivo = Corta(motivo, 300);
        _context.ForoReportes.Add(new ForoReporte { TemaId = temaId, MensajeId = mensajeId, ReportadoPorId = yo, Motivo = motivo.Length > 0 ? motivo : "Sin motivo", CreadoUtc = DateTime.UtcNow });
        var col = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.CoordinadorConvivenciaId).FirstOrDefaultAsync();
        var jefe = await _context.Cursos.AsNoTracking().Where(c => c.Id == t.CursoId).Select(c => c.ProfesorJefeId).FirstOrDefaultAsync();
        foreach (var uid in new[] { col, jefe }.Where(x => x != null).Select(x => x!.Value).Distinct())
            _context.Notificaciones.Add(new Notificacion { UsuarioId = uid, Titulo = "🚩 Reporte en el foro", Mensaje = Corta($"«{t.Titulo}»: {motivo}", 300), Enlace = $"/Foro/Tema/{t.Id}", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "🚩 Gracias por avisar. Convivencia y tu profesor/a jefe lo van a revisar. Nadie sabrá que fuiste tú.";
        return RedirectToAction(nameof(Tema), new { id = temaId });
    }

    public sealed record ReporteVm(ForoReporte R, string Tema, string Curso, string Texto, string Autor);

    /// <summary>Reportes pendientes: Convivencia y dirección ven todos; el profesor/a jefe, los de su curso.</summary>
    [HttpGet]
    public async Task<IActionResult> Reportes()
    {
        var yo = UsuarioId();
        var esConv = await _context.Colegios.AnyAsync(c => c.Id == ColegioId() && c.CoordinadorConvivenciaId == yo);
        var jefeDe = await _context.Cursos.AsNoTracking().Where(c => c.ProfesorJefeId == yo).Select(c => c.Id).ToListAsync();
        if (!EsDireccion && !esConv && jefeDe.Count == 0) return RedirectToAction("AccesoDenegado", "Account");
        var q = _context.ForoReportes.AsNoTracking().Where(r => !r.Resuelto);
        if (!EsDireccion && !esConv) q = q.Where(r => _context.ForoTemas.Any(t => t.Id == r.TemaId && jefeDe.Contains(t.CursoId)));
        var reps = await q.OrderBy(r => r.CreadoUtc).Take(200).ToListAsync();
        var tids = reps.Select(r => r.TemaId).Distinct().ToList(); var mids = reps.Where(r => r.MensajeId != null).Select(r => r.MensajeId!.Value).ToList();
        var temas = await _context.ForoTemas.AsNoTracking().Where(t => tids.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var msgs = await _context.ForoMensajes.AsNoTracking().Where(m => mids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        var cursos = await _context.Cursos.AsNoTracking().Select(c => new { c.Id, N = c.Nombre + " " + c.Letra }).ToDictionaryAsync(c => c.Id, c => c.N);
        var nombres = await NombresAsync(temas.Values.Select(t => t.AutorId).Concat(msgs.Values.Select(m => m.AutorId)));
        ViewBag.Reportes = reps.Select(r =>
        {
            var t = temas[r.TemaId];
            var (texto, autor) = r.MensajeId != null && msgs.TryGetValue(r.MensajeId.Value, out var m) ? (m.Texto, m.AutorId) : (t.Titulo + ": " + t.Texto, t.AutorId);
            return new ReporteVm(r, t.Titulo, cursos.GetValueOrDefault(t.CursoId, ""), texto, nombres.GetValueOrDefault(autor, "—"));
        }).ToList();
        ViewBag.PuedeFiltro = EsDireccion || esConv;
        ViewBag.Palabras = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.PalabrasFiltro).FirstOrDefaultAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolver(int id)
    {
        var r = await _context.ForoReportes.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        var t = await _context.ForoTemas.AsNoTracking().FirstAsync(x => x.Id == r.TemaId);
        if (await PapelAsync(t.CursoId, t.AsignaturaId) != Papel.Moderador) return RedirectToAction("AccesoDenegado", "Account");
        r.Resuelto = true; r.ResueltoPorId = UsuarioId(); r.ResueltoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Reporte marcado como revisado.";
        return RedirectToAction(nameof(Reportes));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarFiltro(string? palabras)
    {
        var yo = UsuarioId();
        var c = await _context.Colegios.FirstOrDefaultAsync(x => x.Id == ColegioId());
        if (c == null) return NotFound();
        if (!EsDireccion && c.CoordinadorConvivenciaId != yo) return RedirectToAction("AccesoDenegado", "Account");
        c.PalabrasFiltro = Corta(palabras, 2000) is { Length: > 0 } p ? p : null;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Palabras del filtro guardadas.";
        return RedirectToAction(nameof(Reportes));
    }
}
