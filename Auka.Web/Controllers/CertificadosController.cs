using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Certificado de alumno regular con código verificador (como los del Mineduc: cualquiera lo comprueba en /Verificar, vigencia de 90 días).
/// - Lo emiten: el propio alumno/a, su apoderado/a (solo de sus hijos/as) y la dirección, UTP o administración (de cualquier alumno/a).
/// - Cada emisión queda en el historial: el alumno/a y el apoderado/a ven las suyas; la dirección ve todas.
/// Es una verificación simple (no es firma electrónica avanzada de la Ley 19.799).
/// </summary>
[Authorize]
public class CertificadosController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public CertificadosController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private bool EsDireccion => User.IsInRole("SuperAdmin") || User.IsInRole("Director") || User.IsInRole("UTP") || User.IsInRole("Administrador");
    public const int DiasVigencia = 90;

    /// <summary>Código al azar de 12 caracteres sin letras que se confunden (0/O, 1/I/L): XXXX-XXXX-XXXX.</summary>
    public static string NuevoCodigo()
    {
        const string abc = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        var c = new char[12];
        for (var i = 0; i < c.Length; i++) c[i] = abc[RandomNumberGenerator.GetInt32(abc.Length)];
        var s = new string(c);
        return $"{s[..4]}-{s[4..8]}-{s[8..]}";
    }

    /// <summary>"12121212-9" → "12.121.212-9" (como se escribe en un certificado).</summary>
    public static string FormatoRut(string? rut)
    {
        var s = new string((rut ?? "").ToUpperInvariant().Where(ch => char.IsDigit(ch) || ch == 'K').ToArray());
        if (s.Length < 2) return rut ?? "";
        var cuerpo = s[..^1]; var dv = s[^1];
        return long.TryParse(cuerpo, out var n) ? n.ToString("#,0", new System.Globalization.CultureInfo("es-CL")) + "-" + dv : rut ?? "";
    }

    public static string Normalizar(string? c) =>
        new string((c ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray()) is { Length: 12 } s ? $"{s[..4]}-{s[4..8]}-{s[8..]}" : "";

    /// <summary>¿Puede emitir o ver el certificado de este alumno/a?</summary>
    private async Task<bool> PuedeAsync(int estudianteId)
    {
        var yo = UsuarioId();
        if (EsDireccion) return await _context.Estudiantes.AnyAsync(e => e.Id == estudianteId);
        if (User.IsInRole("Estudiante") && await _context.Estudiantes.AnyAsync(e => e.Id == estudianteId && e.UsuarioId == yo)) return true;
        if (User.IsInRole("Apoderado") && await _context.EstudiantesApoderados.AnyAsync(x => x.EstudianteId == estudianteId && x.Apoderado != null && x.Apoderado.UsuarioId == yo)) return true;
        return false;
    }

    public sealed record AlumnoOpcion(int Id, string Nombre, string Curso);
    public sealed record EmitidoVm(string Codigo, string Tipo, string Alumno, string Curso, DateTime EmitidoUtc, DateTime VenceUtc, string Por, bool Anulado);

    [HttpGet]
    public async Task<IActionResult> Index(int? estudianteId, int? cursoId)
    {
        var yo = UsuarioId();
        var anio = DateTime.Now.Year;
        List<AlumnoOpcion> alumnos;
        if (EsDireccion)
        {
            ViewBag.Cursos = (await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio && c.Nombre != "Pacientes").ToListAsync())
                .OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).Select(c => new OpcionVm(c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList();
            ViewBag.CursoId = cursoId;
            alumnos = cursoId == null && estudianteId == null ? new() : await _context.Estudiantes.AsNoTracking()
                .Where(e => e.Usuario != null && e.Curso != null && (estudianteId != null ? e.Id == estudianteId : e.CursoId == cursoId))
                .OrderBy(e => e.Usuario!.Apellido).ThenBy(e => e.Usuario!.Nombre)
                .Select(e => new AlumnoOpcion(e.Id, e.Usuario!.Apellido + ", " + e.Usuario.Nombre, e.Curso!.Nombre + " " + e.Curso.Letra)).ToListAsync();
        }
        else if (User.IsInRole("Estudiante"))
            alumnos = await _context.Estudiantes.AsNoTracking().Where(e => e.UsuarioId == yo && e.Usuario != null && e.Curso != null)
                .Select(e => new AlumnoOpcion(e.Id, e.Usuario!.Nombre + " " + e.Usuario.Apellido, e.Curso!.Nombre + " " + e.Curso.Letra)).ToListAsync();
        else if (User.IsInRole("Apoderado"))
            alumnos = await _context.EstudiantesApoderados.AsNoTracking()
                .Where(x => x.Apoderado != null && x.Apoderado.UsuarioId == yo && x.Estudiante != null && x.Estudiante.Usuario != null && x.Estudiante.Curso != null)
                .Select(x => new AlumnoOpcion(x.EstudianteId, x.Estudiante!.Usuario!.Nombre + " " + x.Estudiante.Usuario.Apellido, x.Estudiante.Curso!.Nombre + " " + x.Estudiante.Curso.Letra))
                .Distinct().ToListAsync();
        else return RedirectToAction("AccesoDenegado", "Account");
        ViewBag.Alumnos = alumnos;

        // Historial: la dirección ve todo; el alumno/a y el apoderado/a, los de sus hijos/as (también los que emitió el colegio)
        var q = _context.DocumentosEmitidos.AsNoTracking().AsQueryable();
        if (!EsDireccion) { var ids = alumnos.Select(a => a.Id).ToList(); q = q.Where(d => ids.Contains(d.EstudianteId)); }
        var lista = await q.OrderByDescending(d => d.EmitidoUtc).Take(EsDireccion ? 300 : 60).ToListAsync();
        var autores = lista.Select(d => d.EmitidoPorId).Distinct().ToList();
        var nombres = await _context.Usuarios.AsNoTracking().Where(u => autores.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(x => x.Id, x => x.N);
        ViewBag.Historial = lista.Select(d => new EmitidoVm(d.Codigo, d.Tipo, d.NombreAlumno, d.Curso, d.EmitidoUtc, d.VenceUtc,
            d.EmitidoPorId == yo ? "Tú" : nombres.GetValueOrDefault(d.EmitidoPorId, "—"), d.Anulado)).ToList();
        ViewBag.EsDireccion = EsDireccion;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Emitir(int estudianteId)
    {
        if (!await PuedeAsync(estudianteId)) return RedirectToAction("AccesoDenegado", "Account");
        var e = await _context.Estudiantes.AsNoTracking().Include(x => x.Usuario).Include(x => x.Curso).FirstOrDefaultAsync(x => x.Id == estudianteId);
        if (e?.Usuario == null || e.Curso == null) return NotFound();
        if (!e.Usuario.Activo || e.Curso.AnioAcademico != DateTime.Now.Year)
        {
            TempData["Error"] = "Según AUKA, este alumno/a no está matriculado este año: no se puede emitir el certificado de alumno regular. Consulta en el colegio.";
            return RedirectToAction(nameof(Index), new { estudianteId });
        }
        // Una emisión al día por alumno/a basta: si ya hay una vigente de hoy, se reutiliza (así recargar no llena el historial)
        var hoy = DateTime.UtcNow.AddHours(-20);
        var reciente = await _context.DocumentosEmitidos.AsNoTracking()
            .Where(d => d.EstudianteId == estudianteId && d.EmitidoPorId == UsuarioId() && !d.Anulado && d.EmitidoUtc >= hoy).OrderByDescending(d => d.EmitidoUtc).FirstOrDefaultAsync();
        if (reciente != null) return RedirectToAction(nameof(Ver), new { id = reciente.Codigo });
        string codigo;
        do codigo = NuevoCodigo(); while (await _context.DocumentosEmitidos.IgnoreQueryFilters().AnyAsync(d => d.Codigo == codigo));
        var curso = await Jefaturas.NombreConEspecialidadAsync(_context, e.Curso);
        var firmante = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == e.Curso.ColegioId && u.Activo && u.Rol == RolUsuario.Director)
            .OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync();
        var doc = new DocumentoEmitido
        {
            Tipo = "Certificado de alumno regular", EstudianteId = e.Id, Codigo = codigo,
            NombreAlumno = (e.Usuario.Nombre + " " + e.Usuario.Apellido).Trim(), RutAlumno = FormatoRut(e.Usuario.Rut),
            Curso = curso, Anio = e.Curso.AnioAcademico, EmitidoUtc = DateTime.UtcNow, VenceUtc = DateTime.UtcNow.AddDays(DiasVigencia), EmitidoPorId = UsuarioId(), FirmanteId = firmante
        };
        _context.DocumentosEmitidos.Add(doc);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Ver), new { id = codigo });
    }

    public sealed class CertificadoVm
    {
        public DocumentoEmitido Doc { get; set; } = null!;
        public Colegio Colegio { get; set; } = null!;
        public string? Director { get; set; }
        public bool ConFirma { get; set; }
        public string UrlVerificar { get; set; } = "";
    }

    [HttpGet]
    public async Task<IActionResult> Ver(string id)
    {
        var codigo = Normalizar(id);
        var d = await _context.DocumentosEmitidos.AsNoTracking().FirstOrDefaultAsync(x => x.Codigo == codigo);
        if (d == null) return NotFound();
        if (!await PuedeAsync(d.EstudianteId)) return RedirectToAction("AccesoDenegado", "Account");
        var vm = new CertificadoVm
        {
            Doc = d,
            Colegio = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == d.ColegioId),
            // Quien firmaba cuando se emitió (si después cambió el director/a, el certificado conserva su firmante)
            Director = d.FirmanteId != null
                ? await _context.Usuarios.AsNoTracking().Where(u => u.Id == d.FirmanteId).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync()
                : await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == d.ColegioId && u.Activo && u.Rol == RolUsuario.Director)
                    .OrderBy(u => u.Id).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync(),
            ConFirma = d.FirmanteId != null && await _context.Usuarios.AsNoTracking().AnyAsync(u => u.Id == d.FirmanteId && u.FirmaRuta != null),
            UrlVerificar = $"{Request.Scheme}://{Request.Host}/Verificar"
        };
        return View(vm);
    }

    /// <summary>Firma del director/a de ESE certificado: solo para quien puede abrir el certificado (nunca pública).</summary>
    [HttpGet]
    public async Task<IActionResult> Firma(string id)
    {
        var d = await _context.DocumentosEmitidos.AsNoTracking().FirstOrDefaultAsync(x => x.Codigo == Normalizar(id));
        if (d?.FirmanteId == null || !await PuedeAsync(d.EstudianteId)) return NotFound();
        var ruta = await _context.Usuarios.AsNoTracking().Where(u => u.Id == d.FirmanteId).Select(u => u.FirmaRuta).FirstOrDefaultAsync();
        if (ArchivosAula.Ruta(_env, ruta) is not string abs) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(abs, ArchivosAula.Tipo(abs));
    }

    [HttpGet]
    public async Task<IActionResult> Timbre(string id)
    {
        var d = await _context.DocumentosEmitidos.AsNoTracking().FirstOrDefaultAsync(x => x.Codigo == Normalizar(id));
        if (d == null || !await PuedeAsync(d.EstudianteId)) return NotFound();
        var ruta = await _context.Colegios.AsNoTracking().Where(c => c.Id == d.ColegioId).Select(c => c.TimbreRuta).FirstOrDefaultAsync();
        if (ArchivosAula.Ruta(_env, ruta) is not string abs) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(abs, ArchivosAula.Tipo(abs));
    }

    /// <summary>La dirección anula un certificado (por ejemplo, si el alumno/a se retiró). La verificación lo mostrará como anulado.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Director,UTP,Administrador")]
    public async Task<IActionResult> Anular(string codigo)
    {
        var d = await _context.DocumentosEmitidos.FirstOrDefaultAsync(x => x.Codigo == Normalizar(codigo));
        if (d == null) return NotFound();
        d.Anulado = true;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Certificado {d.Codigo} anulado.";
        return RedirectToAction(nameof(Index));
    }

    // ================================================================ Verificación pública
    private static readonly ConcurrentDictionary<string, (DateTime Desde, int N)> _intentos = new();

    public sealed record VerificacionVm(string? Codigo, string? Resultado, DocumentoEmitido? Doc, string? Colegio, int? LogoColegio, bool Limite);

    /// <summary>
    /// Página pública (sin iniciar sesión): quien recibe el certificado escribe el código y ve si es válido,
    /// el nombre del alumno/a, el curso y las fechas. No muestra el RUT ni otros datos. Máximo 30 consultas cada 10 minutos por conexión.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [Route("Verificar")]
    public async Task<IActionResult> Verificar(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return View(new VerificacionVm(null, null, null, null, null, false));
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "?";
        var ahora = DateTime.UtcNow;
        var it = _intentos.AddOrUpdate(ip, _ => (ahora, 1), (_, v) => ahora - v.Desde > TimeSpan.FromMinutes(10) ? (ahora, 1) : (v.Desde, v.N + 1));
        if (_intentos.Count > 5000) _intentos.Clear();
        if (it.N > 30) return View(new VerificacionVm(codigo, null, null, null, null, true));
        var c = Normalizar(codigo);
        var d = c.Length == 0 ? null : await _context.DocumentosEmitidos.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Codigo == c);
        if (d == null) return View(new VerificacionVm(codigo, "noexiste", null, null, null, false));
        var col = await _context.Colegios.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == d.ColegioId).Select(x => new { x.Nombre, x.LogoRuta }).FirstAsync();
        var res = d.Anulado ? "anulado" : d.VenceUtc < ahora ? "vencido" : "valido";
        return View(new VerificacionVm(c, res, d, col.Nombre, col.LogoRuta != null ? d.ColegioId : null, false));
    }
}
