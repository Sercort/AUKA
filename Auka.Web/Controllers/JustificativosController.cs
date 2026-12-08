using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Justificativos de ausencias y atrasos.
/// - El apoderado/a lo envía desde Familia, dentro del plazo que fija el colegio (por defecto 5 días hábiles).
/// - Lo revisa la UTP, o Inspectoría general si el administrador/a lo marca en Permisos. El profesor/a jefe ve los de su curso.
/// - Aprobado: el día queda "Justificado", que sigue contando como ausencia (Decreto 67). Rechazado: siempre con motivo.
/// - El archivo (por ejemplo, un certificado médico) es un dato de salud: lo ven solo quien revisa, la administración,
///   el profesor/a jefe y el apoderado/a que lo envió.
/// </summary>
[Authorize]
public class JustificativosController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public JustificativosController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private static string Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length > max ? s[..max] : s; }

    /// <summary>Primer día que todavía se puede justificar: hoy menos N días hábiles (lunes a viernes).</summary>
    public static DateOnly PrimerDiaPermitido(DateOnly hoy, int diasHabiles)
    {
        var d = hoy; var n = 0;
        while (n < diasHabiles)
        {
            d = d.AddDays(-1);
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) n++;
        }
        return d;
    }

    private Task<bool> EsRevisorAsync() => Permisos.PuedeAsync(_context, User, Permisos.Justificativos);

    private async Task<List<int>> RevisoresAsync()
    {
        var permitidos = (await Permisos.CargarAsync(_context, User)).GetValueOrDefault(Permisos.Justificativos) ?? new HashSet<string>();
        var col = ColegioId();
        return await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == col && u.Activo &&
                (u.Rol == RolUsuario.SuperAdmin
                 || (permitidos.Contains("UTP") && u.Rol == RolUsuario.UTP)
                 || (permitidos.Contains("InspectorGeneral") && u.EsInspectorGeneral)))
            .Select(u => u.Id).ToListAsync();
    }

    // ================================================================ Apoderado/a
    public sealed record FilaVm(Justificativo J, string Alumno, string Curso, string? Revisor);

    public sealed class FamiliaJustVm
    {
        public List<OpcionVm> Hijos { get; set; } = new();
        public int EstudianteId { get; set; }
        public string Nombre { get; set; } = "";
        public int Dias { get; set; }
        public DateOnly Desde { get; set; }
        public List<FilaVm> Historial { get; set; } = new();
    }

    [HttpGet]
    [Authorize(Roles = "Apoderado")]
    public async Task<IActionResult> Familia(int? estudianteId)
    {
        var yo = UsuarioId();
        var hijos = await _context.EstudiantesApoderados.AsNoTracking()
            .Where(x => x.Apoderado != null && x.Apoderado.UsuarioId == yo && x.Estudiante != null && x.Estudiante.Usuario != null)
            .Select(x => new { x.EstudianteId, N = x.Estudiante!.Usuario!.Nombre, A = x.Estudiante.Usuario.Apellido }).Distinct().ToListAsync();
        if (hijos.Count == 0) return RedirectToAction("Index", "Home");
        var h = hijos.FirstOrDefault(x => x.EstudianteId == estudianteId) ?? hijos.OrderBy(x => x.N).First();
        var dias = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.DiasJustificativo).FirstOrDefaultAsync();
        if (dias <= 0) dias = 5;
        var vm = new FamiliaJustVm
        {
            Hijos = hijos.OrderBy(x => x.N).Select(x => new OpcionVm(x.EstudianteId, x.N)).ToList(), EstudianteId = h.EstudianteId,
            Nombre = h.N + " " + h.A, Dias = dias, Desde = PrimerDiaPermitido(AsistenciaController.Hoy, dias)
        };
        var lista = await _context.Justificativos.AsNoTracking().Where(j => j.EstudianteId == h.EstudianteId).OrderByDescending(j => j.EnviadoUtc).Take(40).ToListAsync();
        vm.Historial = lista.Select(j => new FilaVm(j, vm.Nombre, "", null)).ToList();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Apoderado")]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> Enviar(int estudianteId, string? tipo, DateOnly? desde, DateOnly? hasta, string? motivo, IFormFile? archivo)
    {
        var yo = UsuarioId();
        if (!await _context.EstudiantesApoderados.AnyAsync(x => x.EstudianteId == estudianteId && x.Apoderado != null && x.Apoderado.UsuarioId == yo))
            return RedirectToAction("AccesoDenegado", "Account");
        IActionResult Volver(string error) { TempData["Error"] = error; return RedirectToAction(nameof(Familia), new { estudianteId }); }
        tipo = tipo == "Atraso" ? "Atraso" : "Ausencia";
        var hoy = AsistenciaController.Hoy;
        if (desde == null) return Volver("Elige el día.");
        hasta ??= desde;
        if (hasta < desde) return Volver("El día de término no puede ser antes del día de inicio.");
        if (hasta > hoy) return Volver("Solo se justifican días que ya pasaron (o el de hoy).");
        if (hasta.Value.DayNumber - desde.Value.DayNumber > 30) return Volver("Un justificativo puede cubrir hasta 31 días seguidos.");
        var dias = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.DiasJustificativo).FirstOrDefaultAsync();
        if (dias <= 0) dias = 5;
        var primero = PrimerDiaPermitido(hoy, dias);
        if (desde < primero) return Volver($"El plazo del colegio para justificar es de {dias} días hábiles (desde el {primero:dd-MM-yyyy}). Para días anteriores, conversa con el colegio.");
        motivo = Corta(motivo, 1000);
        if (motivo.Length < 5) return Volver("Escribe el motivo.");
        if (ArchivosAula.Problema(archivo) is string p) return Volver(p);
        var d1 = AsistenciaController.DiaUtc(desde.Value); var d2 = AsistenciaController.DiaUtc(hasta.Value);
        if (await _context.Justificativos.AnyAsync(j => j.EstudianteId == estudianteId && j.Estado != EstadoJustificativo.Rechazado && j.Tipo == tipo && j.Desde <= d2 && j.Hasta >= d1))
            return Volver("Ya hay un justificativo enviado para esos días.");
        var j = new Justificativo { EstudianteId = estudianteId, Tipo = tipo, Desde = d1, Hasta = d2, Motivo = motivo, EnviadoPorId = yo, EnviadoUtc = DateTime.UtcNow };
        if (archivo != null && archivo.Length > 0)
        {
            j.ArchivoRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "justificativos", archivo);
            j.ArchivoNombre = ArchivosAula.NombreLimpio(archivo.FileName);
        }
        _context.Justificativos.Add(j);
        var alumno = await _context.Estudiantes.AsNoTracking().Where(e => e.Id == estudianteId).Select(e => e.Usuario!.Nombre + " " + e.Usuario.Apellido).FirstAsync();
        foreach (var uid in await RevisoresAsync())
            _context.Notificaciones.Add(new Notificacion { UsuarioId = uid, Titulo = $"📝 Justificativo por revisar: {alumno}", Mensaje = $"{tipo} del {desde:dd-MM}" + (hasta != desde ? $" al {hasta:dd-MM}" : ""), Enlace = "/Justificativos", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "📨 Justificativo enviado. Te avisamos cuando lo revisen.";
        return RedirectToAction(nameof(Familia), new { estudianteId });
    }

    // ================================================================ Revisión (UTP o Inspectoría general) y profesor/a jefe
    [HttpGet]
    public async Task<IActionResult> Index(string? ver)
    {
        var yo = UsuarioId();
        var revisor = await EsRevisorAsync();
        var jefeDe = await _context.Cursos.AsNoTracking().Where(c => c.ProfesorJefeId == yo && c.AnioAcademico == DateTime.Now.Year).Select(c => c.Id).ToListAsync();
        if (!revisor && jefeDe.Count == 0)
        {
            if (!User.IsInRole("Docente") && !User.IsInRole("Inspector")) return RedirectToAction("AccesoDenegado", "Account");
            TempData["Error"] = "Los justificativos los revisa la UTP (o Inspectoría general, si el colegio lo decide). Como profesor/a jefe verías los de tu curso.";
            return RedirectToAction("Index", "Asistencia");
        }
        var q = _context.Justificativos.AsNoTracking().AsQueryable();
        if (!revisor) q = q.Where(j => _context.Estudiantes.Any(e => e.Id == j.EstudianteId && jefeDe.Contains(e.CursoId)));
        var pendientes = await q.Where(j => j.Estado == EstadoJustificativo.Pendiente).OrderBy(j => j.EnviadoUtc).Take(200).ToListAsync();
        var revisados = await q.Where(j => j.Estado != EstadoJustificativo.Pendiente).OrderByDescending(j => j.RevisadoUtc).Take(80).ToListAsync();
        var todos = pendientes.Concat(revisados).ToList();
        var est = todos.Select(j => j.EstudianteId).Distinct().ToList();
        var info = await _context.Estudiantes.AsNoTracking().Where(e => est.Contains(e.Id) && e.Usuario != null && e.Curso != null)
            .Select(e => new { e.Id, N = e.Usuario!.Nombre + " " + e.Usuario.Apellido, C = e.Curso!.Nombre + " " + e.Curso.Letra }).ToDictionaryAsync(x => x.Id);
        var revs = todos.Where(j => j.RevisadoPorId != null).Select(j => j.RevisadoPorId!.Value).Distinct().ToList();
        var nombres = await _context.Usuarios.AsNoTracking().Where(u => revs.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(x => x.Id, x => x.N);
        FilaVm Fila(Justificativo j) => new(j, info.TryGetValue(j.EstudianteId, out var i) ? i.N : "Alumno/a", info.TryGetValue(j.EstudianteId, out var i2) ? i2.C.Trim() : "", j.RevisadoPorId != null ? nombres.GetValueOrDefault(j.RevisadoPorId.Value) : null);
        ViewBag.Pendientes = pendientes.Select(Fila).ToList();
        ViewBag.Revisados = revisados.Select(Fila).ToList();
        ViewBag.EsRevisor = revisor;
        ViewBag.Dias = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.DiasJustificativo).FirstOrDefaultAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Revisar(int id, bool aprobar, string? respuesta)
    {
        if (!await EsRevisorAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var j = await _context.Justificativos.FirstOrDefaultAsync(x => x.Id == id);
        if (j == null) return NotFound();
        if (j.Estado != EstadoJustificativo.Pendiente) { TempData["Error"] = "Ese justificativo ya fue revisado."; return RedirectToAction(nameof(Index)); }
        respuesta = Corta(respuesta, 500);
        if (!aprobar && respuesta.Length < 5) { TempData["Error"] = "Para rechazar, escribe el motivo: se le informa al apoderado/a."; return RedirectToAction(nameof(Index)); }
        var yo = UsuarioId();
        var revisor = await _context.Usuarios.AsNoTracking().Where(u => u.Id == yo).Select(u => u.Nombre + " " + u.Apellido).FirstAsync();
        j.Estado = aprobar ? EstadoJustificativo.Aprobado : EstadoJustificativo.Rechazado;
        j.RevisadoPorId = yo; j.RevisadoUtc = DateTime.UtcNow; j.Respuesta = respuesta.Length > 0 ? respuesta : null;
        var marcados = 0;
        if (aprobar)
        {
            var nota = $"Justificado por el apoderado/a ({Corta(j.Motivo, 80)}). Aprobó: {revisor}.";
            var filas = await _context.Asistencias.Where(a => a.EstudianteId == j.EstudianteId && a.Fecha >= j.Desde && a.Fecha <= j.Hasta).ToListAsync();
            foreach (var a in filas)
            {
                if (j.Tipo == "Ausencia" && a.Estado == EstadoAsistencia.Ausente) { a.Estado = EstadoAsistencia.Justificado; a.Presente = false; a.Observacion = Corta(nota, 250); marcados++; }
                else if (j.Tipo == "Atraso" && a.Estado == EstadoAsistencia.Atrasado) { a.Observacion = Corta(nota, 250); marcados++; }
            }
            if (j.Tipo == "Atraso")
                foreach (var at in await _context.AtrasosLlegada.Where(x => x.EstudianteId == j.EstudianteId && x.Fecha >= j.Desde && x.Fecha <= j.Hasta).ToListAsync())
                { at.Justificado = true; marcados++; }
        }
        var alumno = await _context.Estudiantes.AsNoTracking().Where(e => e.Id == j.EstudianteId).Select(e => new { e.Usuario!.Nombre, e.CursoId }).FirstAsync();
        var dias = j.Desde == j.Hasta ? $"del {j.Desde:dd-MM}" : $"del {j.Desde:dd-MM} al {j.Hasta:dd-MM}";
        _context.Notificaciones.Add(new Notificacion
        {
            UsuarioId = j.EnviadoPorId, Enlace = $"/Justificativos/Familia?estudianteId={j.EstudianteId}", EstadoCorreo = EstadoEnvioCorreo.SinCorreo,
            Titulo = aprobar ? $"✅ Justificativo aprobado: {alumno.Nombre}" : $"❌ Justificativo rechazado: {alumno.Nombre}",
            Mensaje = Corta(aprobar ? $"{j.Tipo} {dias} quedó justificada." : $"{j.Tipo} {dias}. Motivo: {respuesta}", 400)
        });
        var jefe = await _context.Cursos.AsNoTracking().Where(c => c.Id == alumno.CursoId).Select(c => c.ProfesorJefeId).FirstOrDefaultAsync();
        if (aprobar && jefe is int jid && jid != yo)
            _context.Notificaciones.Add(new Notificacion { UsuarioId = jid, Titulo = $"📝 Justificativo aprobado: {alumno.Nombre}", Mensaje = $"{j.Tipo} {dias}.", Enlace = "/Justificativos", EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = aprobar
            ? $"Aprobado. {(marcados > 0 ? $"Se marcaron {marcados} registro(s) como justificados" : "Aún no hay registros de asistencia esos días")}. Recuerda: justificado sigue contando como ausencia (Decreto 67)."
            : "Rechazado. El apoderado/a recibió el motivo.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Archivo adjunto (dato sensible): quien revisa, la administración, el profesor/a jefe del curso y el apoderado/a que lo envió.</summary>
    [HttpGet]
    public async Task<IActionResult> Archivo(int id)
    {
        var j = await _context.Justificativos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (j?.ArchivoRuta == null) return NotFound();
        var yo = UsuarioId();
        var ok = j.EnviadoPorId == yo || User.IsInRole("SuperAdmin") || await EsRevisorAsync()
            || await _context.Estudiantes.AnyAsync(e => e.Id == j.EstudianteId && e.Curso != null && e.Curso.ProfesorJefeId == yo);
        if (!ok) return RedirectToAction("AccesoDenegado", "Account");
        if (ArchivosAula.Ruta(_env, j.ArchivoRuta) is not string abs) return NotFound();
        return PhysicalFile(abs, ArchivosAula.Tipo(j.ArchivoNombre ?? "archivo"), j.ArchivoNombre ?? "archivo");
    }
}
