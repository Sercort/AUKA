using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Circular de registros de información (Superintendencia de Educación, Res. Ex. 30/2021, modificada por la Res. Ex. 432/2023):
/// registro general de matrícula (5), antecedentes generales por curso (6.2.a), control mensual de asistencia (6.2.c),
/// bajas con fecha, motivo y respaldo, certificado de baja (5.4), seguimiento de ausencia continua (Res. Ex. 432)
/// y trazabilidad de los cambios (5.1 y 6.1.b).
/// </summary>
[Authorize]
public class RegistrosController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public RegistrosController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private static string? Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }
    private bool EsGestion => User.IsInRole("SuperAdmin") || User.IsInRole("Director") || User.IsInRole("UTP");
    private bool EsDireccion => User.IsInRole("SuperAdmin") || User.IsInRole("Director");
    /// <summary>Puede hacer el seguimiento (llamar, registrar gestiones, cerrar): dirección, inspector/a general o coordinador/a de convivencia.</summary>
    private async Task<bool> SigueAusenciasAsync()
    {
        if (EsGestion || await Acceso.EsInspectorGeneralAsync(_context, User)) return true;
        var yo = UsuarioId();
        return await _context.Colegios.AnyAsync(c => c.Id == ColegioId() && c.CoordinadorConvivenciaId == yo);
    }

    /// <summary>Puede mirar las ausencias continuas: quien sigue, más los inspectores/as de patio (solo lectura).</summary>
    private async Task<bool> VeAusenciasAsync() => User.IsInRole("Inspector") || await SigueAusenciasAsync();

    public static readonly string[] TiposBaja =
    {
        "Retiro voluntario (padre, madre o apoderado/a)", "Traslado a otro colegio", "Expulsión o cancelación de matrícula",
        "No renovación del contrato de servicios", "Ausencia continua e inubicable (Res. Ex. 432)"
    };

    // ------------------------------------------------------------------ Registro general de matrícula
    public sealed record FilaMatricula(int EstudianteId, int? Numero, string Run, string Nombre, string? Sexo, DateOnly? Nacimiento, string Nivel, string Curso,
        DateTime FechaMatricula, string? Domicilio, string Apoderados, string? DomicilioApo, string? TelefonoApo, string? CorreoApo,
        DateOnly? FechaBaja, string? MotivoBaja, string? Observaciones, List<string> Faltan);

    private async Task<List<FilaMatricula>> FilasAsync(int anio, int? cursoId = null)
    {
        var q = _context.Estudiantes.AsNoTracking().Where(e => e.Curso != null && e.Curso.AnioAcademico == anio && e.Curso.Nombre != "Pacientes" && e.Usuario != null);
        if (cursoId != null) q = q.Where(e => e.CursoId == cursoId);
        var l = await q.Select(e => new
        {
            e.Id, e.NumeroMatricula, e.Usuario!.Rut, N = e.Usuario.Apellido + ", " + e.Usuario.Nombre, e.Sexo, e.FechaNacimiento, CN = e.Curso!.Nombre, CL = e.Curso.Letra,
            e.FechaMatricula, e.Direccion, e.DocumentoExtranjero, e.FechaBaja, e.TipoBaja, e.MotivoBaja, e.ObservacionesMatricula,
            Apo = e.Apoderados.Where(x => x.Apoderado != null && x.Apoderado.Usuario != null)
                .Select(x => new { x.Apoderado!.Usuario!.Nombre, x.Apoderado.Usuario.Apellido, x.Apoderado.Direccion, x.Apoderado.TelefonoContacto, x.Apoderado.Usuario.Email, x.Apoderado.Usuario.EmailPersonal }).ToList()
        }).ToListAsync();
        return l.Select(e =>
        {
            var a = e.Apo.FirstOrDefault();
            var correo = a == null ? null : (a.EmailPersonal ?? (a.Email.EndsWith("auka.cl") ? null : a.Email));
            var faltan = new List<string>();
            if (string.IsNullOrWhiteSpace(e.Rut) && e.DocumentoExtranjero == null) faltan.Add("RUN o IPE");
            if (e.Sexo == null) faltan.Add("sexo");
            if (e.FechaNacimiento == null) faltan.Add("fecha de nacimiento");
            if (string.IsNullOrWhiteSpace(e.Direccion)) faltan.Add("domicilio");
            if (a == null) faltan.Add("apoderado/a");
            else { if (string.IsNullOrWhiteSpace(a.Direccion)) faltan.Add("domicilio del apoderado/a"); if (string.IsNullOrWhiteSpace(a.TelefonoContacto)) faltan.Add("teléfono del apoderado/a"); }
            return new FilaMatricula(e.Id, e.NumeroMatricula, string.IsNullOrWhiteSpace(e.Rut) ? (e.DocumentoExtranjero ?? "") : e.Rut, e.N, e.Sexo, e.FechaNacimiento,
                e.CN, (e.CN + " " + e.CL).Trim(), e.FechaMatricula, e.Direccion, string.Join(" · ", e.Apo.Select(x => x.Nombre + " " + x.Apellido)),
                a?.Direccion, a?.TelefonoContacto, correo, e.FechaBaja, e.FechaBaja == null ? null : $"{e.TipoBaja}: {e.MotivoBaja}", e.ObservacionesMatricula, faltan);
        }).OrderBy(f => Niveles.Orden(f.Nivel)).ThenBy(f => f.Numero ?? int.MaxValue).ThenBy(f => f.FechaMatricula).ToList();
    }

    /// <summary>Numera a quienes no tienen número: correlativo por nivel, en orden cronológico de matrícula (5.1 a y b).</summary>
    private async Task NumerarAsync(int anio)
    {
        var est = await _context.Estudiantes.Where(e => e.Curso != null && e.Curso.AnioAcademico == anio && e.Curso.Nombre != "Pacientes")
            .Include(e => e.Curso).ToListAsync();
        var cambios = false;
        foreach (var g in est.GroupBy(e => Niveles.Normal(e.Curso!.Nombre)))
        {
            var max = g.Max(e => e.NumeroMatricula) ?? 0;
            foreach (var e in g.Where(e => e.NumeroMatricula == null).OrderBy(e => e.FechaMatricula).ThenBy(e => e.Id)) { e.NumeroMatricula = ++max; cambios = true; }
        }
        if (cambios) { _context.MotivoCambio = "Numeración correlativa del registro de matrícula"; await _context.SaveChangesAsync(); }
    }

    [HttpGet]
    public async Task<IActionResult> Matricula(int? anio, bool descargar = false)
    {
        // Dirección y UTP lo llevan; el inspector/a general lo mira (solo lectura) para asistencia, bajas y ausencias.
        var ig = !EsGestion && await Acceso.EsInspectorGeneralAsync(_context, User);
        if (!EsGestion && !ig) return RedirectToAction("AccesoDenegado", "Account");
        ViewBag.SoloLectura = !EsGestion;
        var a = anio ?? DateTime.Now.Year;
        if (EsGestion) await NumerarAsync(a);
        var filas = await FilasAsync(a);
        if (descargar)
        {
            var t = new List<List<string?>> { new() { "Nivel", "N° matrícula", "RUN / IPE", "Nombre", "Sexo", "Fecha de nacimiento", "Curso", "Fecha de matrícula", "Domicilio",
                "Padres o apoderados/as", "Domicilio apoderado/a", "Teléfono apoderado/a", "Correo apoderado/a", "Fecha de baja", "Motivo de baja", "Observaciones" } };
            t.AddRange(filas.Select(f => new List<string?> { f.Nivel, f.Numero?.ToString(), f.Run, f.Nombre, f.Sexo, f.Nacimiento?.ToString("dd-MM-yyyy"), f.Curso,
                HoraChile.ALocal(f.FechaMatricula).ToString("dd-MM-yyyy"), f.Domicilio, f.Apoderados, f.DomicilioApo, f.TelefonoApo, f.CorreoApo, f.FechaBaja?.ToString("dd-MM-yyyy"), f.MotivoBaja, f.Observaciones }));
            return File(Csv.Escribir(t), "text/csv", $"registro_general_matricula_{a}.csv");
        }
        ViewBag.Anio = a;
        return View(filas);
    }

    /// <summary>Antecedentes generales de los alumnos/as de un curso (libro de clases, 6.2.a).</summary>
    [HttpGet]
    public async Task<IActionResult> Antecedentes(int cursoId, bool descargar = false)
    {
        if (!Acceso.EsPersonal(User)) return RedirectToAction("AccesoDenegado", "Account");
        if (Acceso.SoloInspectoria(User) && !await Acceso.EsInspectorGeneralAsync(_context, User)) return RedirectToAction("AccesoDenegado", "Account");
        if (CursosController.SoloDocente(User))
        {
            var mios = await CursosController.CursosDelProfesorAsync(_context, UsuarioId());
            if (!mios.Contains(cursoId)) return RedirectToAction("AccesoDenegado", "Account");
        }
        var curso = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cursoId);
        if (curso == null) return NotFound();
        await NumerarAsync(curso.AnioAcademico);
        var filas = (await FilasAsync(curso.AnioAcademico, cursoId)).OrderBy(f => f.FechaBaja != null).ThenBy(f => f.Nombre).ToList();
        if (descargar)
        {
            var t = new List<List<string?>> { new() { "N° lista", "N° matrícula", "Nombre", "RUN / IPE", "Fecha de nacimiento", "Sexo", "Domicilio", "Apoderado/a", "Domicilio apoderado/a", "Teléfono apoderado/a", "Correo apoderado/a", "Baja" } };
            t.AddRange(filas.Select((f, i) => new List<string?> { (i + 1).ToString(), f.Numero?.ToString(), f.Nombre, f.Run, f.Nacimiento?.ToString("dd-MM-yyyy"), f.Sexo, f.Domicilio, f.Apoderados, f.DomicilioApo, f.TelefonoApo, f.CorreoApo, f.FechaBaja?.ToString("dd-MM-yyyy") }));
            return File(Csv.Escribir(t), "text/csv", $"antecedentes_{curso.Nombre}_{curso.Letra}.csv".Replace(' ', '_'));
        }
        ViewBag.Curso = $"{curso.Nombre} {curso.Letra}".Trim(); ViewBag.CursoId = cursoId;
        return View(filas);
    }

    // ------------------------------------------------------------------ Editar datos del registro
    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        var e = await _context.Estudiantes.AsNoTracking().Include(x => x.Usuario).Include(x => x.Curso).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        ViewBag.Apoderados = await _context.EstudiantesApoderados.AsNoTracking().Where(x => x.EstudianteId == id && x.Apoderado != null && x.Apoderado.Usuario != null)
            .Select(x => new { x.ApoderadoId, N = x.Apoderado!.Usuario!.Nombre + " " + x.Apoderado.Usuario.Apellido, x.Apoderado.Direccion, x.Apoderado.TelefonoContacto }).ToListAsync();
        return View(e);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(int id, string? sexo, DateOnly? nacimiento, string? domicilio, string? documento, string? observaciones, string? motivo,
        int[]? apoderadoId, string[]? apoDireccion, string[]? apoTelefono)
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        var e = await _context.Estudiantes.FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        e.Sexo = sexo is "Femenino" or "Masculino" ? sexo : null;
        e.FechaNacimiento = nacimiento; e.Direccion = Corta(domicilio, 200); e.DocumentoExtranjero = Corta(documento, 100); e.ObservacionesMatricula = Corta(observaciones, 1000);
        var vinc = await _context.EstudiantesApoderados.Where(x => x.EstudianteId == id).Select(x => x.ApoderadoId).ToListAsync();
        for (var i = 0; apoderadoId != null && i < apoderadoId.Length; i++)
        {
            if (!vinc.Contains(apoderadoId[i])) continue;
            var a = await _context.Apoderados.FirstOrDefaultAsync(x => x.Id == apoderadoId[i]);
            if (a == null) continue;
            a.Direccion = Corta(apoDireccion?.ElementAtOrDefault(i), 200);
            a.TelefonoContacto = Corta(apoTelefono?.ElementAtOrDefault(i), 40) ?? "";
        }
        _context.MotivoCambio = Corta(motivo, 300);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Datos del registro de matrícula guardados. El cambio queda en la trazabilidad.";
        return RedirectToAction(nameof(Editar), new { id });
    }

    // ------------------------------------------------------------------ Baja
    [HttpGet]
    public async Task<IActionResult> Baja(int id)
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        var e = await _context.Estudiantes.AsNoTracking().Include(x => x.Usuario).Include(x => x.Curso).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        ViewBag.Seguimiento = await _context.SeguimientosAusencia.AsNoTracking().Where(s => s.EstudianteId == id && s.Estado == "Inubicable" && s.RatificadoUtc != null).OrderByDescending(s => s.Id).FirstOrDefaultAsync();
        return View(e);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> Baja(int id, DateOnly? fecha, string? tipo, string? motivo, IFormFile? respaldo)
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        var e = await _context.Estudiantes.Include(x => x.Usuario).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        if (e.FechaBaja != null) { TempData["Error"] = "Este alumno/a ya tiene registrada su baja."; return RedirectToAction(nameof(Baja), new { id }); }
        motivo = Corta(motivo, 500);
        if (fecha == null || !TiposBaja.Contains(tipo) || motivo == null) { TempData["Error"] = "Indica la fecha, el tipo y el motivo de la baja."; return RedirectToAction(nameof(Baja), new { id }); }
        var porAusencia = tipo == TiposBaja[4];
        if (porAusencia && !await _context.SeguimientosAusencia.AnyAsync(s => s.EstudianteId == id && s.Estado == "Inubicable" && s.RatificadoUtc != null))
        { TempData["Error"] = "La baja por ausencia continua requiere el seguimiento completo y el informe ratificado por la dirección (Res. Ex. 432)."; return RedirectToAction(nameof(Baja), new { id }); }
        if (!porAusencia && (respaldo == null || respaldo.Length == 0))
        { TempData["Error"] = "Adjunta la declaración jurada simple del padre, madre o apoderado/a (o el documento que respalda la baja)."; return RedirectToAction(nameof(Baja), new { id }); }
        if (respaldo != null && respaldo.Length > 0)
        {
            if (ArchivosAula.Problema(respaldo) is string p) { TempData["Error"] = p; return RedirectToAction(nameof(Baja), new { id }); }
            e.BajaRespaldoRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "registros", respaldo);
            e.BajaRespaldoNombre = ArchivosAula.NombreLimpio(respaldo.FileName);
        }
        e.FechaBaja = fecha; e.TipoBaja = tipo; e.MotivoBaja = motivo; e.BajaRegistradaPorId = UsuarioId();
        if (e.Usuario != null) e.Usuario.Activo = false;      // deja de aparecer en listas y no entra a AUKA; su historia se conserva
        if (porAusencia)
        {
            var s = await _context.SeguimientosAusencia.Where(x => x.EstudianteId == id && x.Estado == "Inubicable").OrderByDescending(x => x.Id).FirstAsync();
            s.Estado = "Baja"; s.CerradoUtc = DateTime.UtcNow;
        }
        _context.MotivoCambio = $"Baja: {tipo}";
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Baja registrada. Recuerda informarla en el SIGE y entregar el certificado de baja y los documentos originales (no se puede condicionar a ningún pago).";
        return RedirectToAction(nameof(Baja), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Respaldo(int id)
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        var e = await _context.Estudiantes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (e?.BajaRespaldoRuta == null || ArchivosAula.Ruta(_env, e.BajaRespaldoRuta) is not string abs) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(abs, ArchivosAula.Tipo(e.BajaRespaldoNombre ?? abs), e.BajaRespaldoNombre);
    }

    /// <summary>Certificado de baja de matrícula (5.4): acredita el retiro y su fecha. Gratis siempre.</summary>
    [HttpGet]
    public async Task<IActionResult> CertificadoBaja(int id)
    {
        var e = await _context.Estudiantes.AsNoTracking().Include(x => x.Usuario).Include(x => x.Curso).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null || e.FechaBaja == null) return NotFound();
        var yo = UsuarioId();
        var esApoderado = await _context.EstudiantesApoderados.AnyAsync(x => x.EstudianteId == id && x.Apoderado != null && x.Apoderado.UsuarioId == yo);
        if (!EsGestion && !esApoderado && !await Acceso.EsInspectorGeneralAsync(_context, User)) return RedirectToAction("AccesoDenegado", "Account");
        var col = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == e.ColegioId);
        ViewBag.Colegio = col;
        ViewBag.Director = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == e.ColegioId && u.Activo && u.Rol == RolUsuario.Director).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();
        return View(e);
    }

    // ------------------------------------------------------------------ Ausencia continua (Res. Ex. 432)
    public sealed record AusenteVm(int EstudianteId, string Nombre, string Curso, int Dias, DateOnly Desde, SeguimientoAusencia? S);

    /// <summary>Días hábiles con clase seguidos en que el alumno/a estuvo ausente sin justificar (hasta hoy).</summary>
    public static async Task<Dictionary<int, (int Dias, DateOnly Desde)>> AusenciasContinuasAsync(ApplicationDbContext db, int minimo)
    {
        var desde = DateTime.UtcNow.Date.AddDays(-150);
        var dias = await db.Asistencias.AsNoTracking().Where(a => a.Fecha >= desde)
            .GroupBy(a => new { a.EstudianteId, a.Fecha })
            .Select(g => new { g.Key.EstudianteId, g.Key.Fecha, Falta = g.All(a => a.Estado == EstadoAsistencia.Ausente) })
            .ToListAsync();
        var r = new Dictionary<int, (int, DateOnly)>();
        foreach (var g in dias.GroupBy(d => d.EstudianteId))
        {
            var n = 0; DateOnly ultimo = default;
            foreach (var d in g.OrderByDescending(x => x.Fecha))
            {
                if (!d.Falta) break;
                n++; ultimo = DateOnly.FromDateTime(d.Fecha);
            }
            if (n >= minimo) r[g.Key] = (n, ultimo);
        }
        return r;
    }

    [HttpGet]
    public async Task<IActionResult> Ausencias()
    {
        if (!await VeAusenciasAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var cont = await AusenciasContinuasAsync(_context, 15);
        var abiertos = await _context.SeguimientosAusencia.AsNoTracking().Where(s => s.CerradoUtc == null).ToListAsync();
        var ids = cont.Keys.Concat(abiertos.Select(s => s.EstudianteId)).Distinct().ToList();
        var info = await _context.Estudiantes.AsNoTracking().Where(e => ids.Contains(e.Id) && e.Usuario != null)
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, C = e.Curso!.Nombre + " " + e.Curso.Letra }).ToDictionaryAsync(e => e.Id);
        var l = ids.Where(info.ContainsKey).Select(i =>
        {
            var c = cont.TryGetValue(i, out var x) ? x : (0, default);
            var s = abiertos.Where(a => a.EstudianteId == i).OrderByDescending(a => a.Id).FirstOrDefault();
            return new AusenteVm(i, info[i].N, info[i].C, c.Item1, c.Item1 > 0 ? c.Item2 : s?.DesdeFecha ?? c.Item2, s);
        }).OrderByDescending(a => a.Dias).ToList();
        ViewBag.VeMatricula = EsGestion || await Acceso.EsInspectorGeneralAsync(_context, User);
        ViewBag.PuedeSeguir = await SigueAusenciasAsync();
        return View(l);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AbrirSeguimiento(int estudianteId)
    {
        if (!await SigueAusenciasAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var ya = await _context.SeguimientosAusencia.FirstOrDefaultAsync(s => s.EstudianteId == estudianteId && s.CerradoUtc == null);
        if (ya != null) return RedirectToAction(nameof(Seguimiento), new { id = ya.Id });
        var cont = await AusenciasContinuasAsync(_context, 1);
        var desde = cont.TryGetValue(estudianteId, out var c) ? c.Desde : AsistenciaController.Hoy;
        var s = new SeguimientoAusencia { EstudianteId = estudianteId, DesdeFecha = desde };
        _context.SeguimientosAusencia.Add(s);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Seguimiento), new { id = s.Id });
    }

    public sealed record EtapaAusencia(string Que, DateOnly Desde, bool Hecha);

    public static List<EtapaAusencia> Etapas(SeguimientoAusencia s, List<GestionAusencia> g)
    {
        var dia20 = KarinController.SumarHabiles(s.DesdeFecha, 19);
        var dia30 = KarinController.SumarHabiles(dia20, 10);
        var dia40 = KarinController.SumarHabiles(dia30, 10);
        return new()
        {
            new("i. Llamar por teléfono al padre, madre o apoderado/a (más de 20 días hábiles de ausencia)", dia20, g.Any(x => x.Tipo == "Llamada")),
            new("ii. Sin contacto: pedir antecedentes por correo electrónico o carta certificada (dentro de 10 días hábiles)", dia20, g.Any(x => x.Tipo is "Correo" or "Carta certificada")),
            new("iii. Sin respuesta en 10 días hábiles: al menos una visita domiciliaria", dia30, g.Any(x => x.Tipo == "Visita domiciliaria")),
            new("Informe fundado ratificado por la dirección (con 40 días hábiles de ausencia e inubicable)", dia40, s.RatificadoUtc != null),
        };
    }

    [HttpGet]
    public async Task<IActionResult> Seguimiento(int id)
    {
        if (!await VeAusenciasAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var s = await _context.SeguimientosAusencia.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        // Si la ausencia continua empezó antes de abrir el seguimiento, los plazos se cuentan desde su primer día
        if ((await AusenciasContinuasAsync(_context, 1)).TryGetValue(s.EstudianteId, out var inicio) && inicio.Desde < s.DesdeFecha)
        { s.DesdeFecha = inicio.Desde; await _context.SaveChangesAsync(); }
        var g = await _context.GestionesAusencia.AsNoTracking().Where(x => x.SeguimientoId == id).OrderBy(x => x.FechaUtc).ToListAsync();
        ViewBag.Gestiones = g;
        ViewBag.Etapas = Etapas(s, g);
        var e = await _context.Estudiantes.AsNoTracking().Where(x => x.Id == s.EstudianteId)
            .Select(x => new { N = x.Usuario!.Nombre + " " + x.Usuario.Apellido, C = x.Curso!.Nombre + " " + x.Curso.Letra, x.Direccion }).FirstAsync();
        ViewBag.Alumno = e.N; ViewBag.Curso = e.C;
        ViewBag.Contactos = await _context.EstudiantesApoderados.AsNoTracking().Where(x => x.EstudianteId == s.EstudianteId && x.Apoderado != null && x.Apoderado.Usuario != null)
            .Select(x => x.Apoderado!.Usuario!.Nombre + " " + x.Apoderado.Usuario.Apellido + " · tel. " + x.Apoderado.TelefonoContacto + " · " + (x.Apoderado.Usuario.EmailPersonal ?? x.Apoderado.Usuario.Email) + (x.Apoderado.Direccion != null ? " · " + x.Apoderado.Direccion : "")).ToListAsync();
        ViewBag.DomicilioAlumno = e.Direccion;
        ViewBag.Dias = (await AusenciasContinuasAsync(_context, 1)).TryGetValue(s.EstudianteId, out var d) ? d.Dias : 0;
        ViewBag.EsDireccion = EsDireccion;
        ViewBag.PuedeSeguir = await SigueAusenciasAsync();
        return View(s);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> Gestion(int id, string? tipo, DateTime? fecha, string? medio, bool contacto, string? resultado, IFormFile? respaldo)
    {
        if (!await SigueAusenciasAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var s = await _context.SeguimientosAusencia.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null || s.CerradoUtc != null) return NotFound();
        if (tipo is not ("Llamada" or "Correo" or "Carta certificada" or "Visita domiciliaria" or "Otra") || Corta(medio, 200) == null)
        { TempData["Error"] = "Indica el tipo de gestión y el teléfono, correo o domicilio usado (el del registro de matrícula)."; return RedirectToAction(nameof(Seguimiento), new { id }); }
        var g = new GestionAusencia
        {
            SeguimientoId = id, Tipo = tipo, FechaUtc = fecha != null ? HoraChile.AUtc(fecha.Value) : DateTime.UtcNow, MedioUsado = Corta(medio, 200)!, Contacto = contacto,
            Resultado = Corta(resultado, 1000), RegistradoPorId = UsuarioId()
        };
        if (respaldo != null && respaldo.Length > 0)
        {
            if (ArchivosAula.Problema(respaldo) is string p) { TempData["Error"] = p; return RedirectToAction(nameof(Seguimiento), new { id }); }
            g.RespaldoRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "registros", respaldo); g.RespaldoNombre = ArchivosAula.NombreLimpio(respaldo.FileName);
        }
        _context.GestionesAusencia.Add(g);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = contacto ? "Gestión registrada. Si la familia no justifica la ausencia, aplica el protocolo de vulneración de derechos y denuncia a Tribunales de Familia: en ese caso no se da de baja." : "Gestión registrada.";
        return RedirectToAction(nameof(Seguimiento), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> GestionRespaldo(int id)
    {
        if (!await VeAusenciasAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var g = await _context.GestionesAusencia.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (g?.RespaldoRuta == null || ArchivosAula.Ruta(_env, g.RespaldoRuta) is not string abs) return NotFound();
        return PhysicalFile(abs, ArchivosAula.Tipo(g.RespaldoNombre ?? abs), g.RespaldoNombre);
    }

    /// <summary>Cierre del seguimiento: volvió, contactado sin justificación (protocolo + Tribunales de Familia, sin baja) o inubicable (informe).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resultado(int id, string? estado, string? informe, DateOnly? denunciaTribunal)
    {
        if (!await SigueAusenciasAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var s = await _context.SeguimientosAusencia.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null || s.CerradoUtc != null) return NotFound();
        var g = await _context.GestionesAusencia.AsNoTracking().Where(x => x.SeguimientoId == id).ToListAsync();
        switch (estado)
        {
            case "Volvió": s.Estado = "Volvió"; s.CerradoUtc = DateTime.UtcNow; break;
            case "Contactado sin justificación":
                if (denunciaTribunal == null) { TempData["Error"] = "Registra la fecha de la denuncia a Tribunales de Familia (y aplica el protocolo de vulneración de derechos)."; return RedirectToAction(nameof(Seguimiento), new { id }); }
                s.Estado = estado; s.DenunciaTribunalFecha = denunciaTribunal; s.CerradoUtc = DateTime.UtcNow; break;
            case "Inubicable":
                var etapas = Etapas(s, g);
                if (!etapas.Take(3).All(e => e.Hecha)) { TempData["Error"] = "Faltan gestiones: llamada, correo o carta certificada, y al menos una visita domiciliaria."; return RedirectToAction(nameof(Seguimiento), new { id }); }
                if (g.Any(x => x.Contacto)) { TempData["Error"] = "Hubo contacto con la familia: no corresponde la baja por inubicable."; return RedirectToAction(nameof(Seguimiento), new { id }); }
                var dias = (await AusenciasContinuasAsync(_context, 1)).TryGetValue(s.EstudianteId, out var d) ? d.Dias : 0;
                if (dias < 40) { TempData["Error"] = $"Lleva {dias} días hábiles de ausencia continua; se necesitan al menos 40."; return RedirectToAction(nameof(Seguimiento), new { id }); }
                if (Corta(informe, 4000) == null) { TempData["Error"] = "Escribe el informe fundado: alumno/a, apoderado/a, gestiones, medios usados y fecha y hora de la visita."; return RedirectToAction(nameof(Seguimiento), new { id }); }
                s.Estado = "Inubicable"; s.Informe = Corta(informe, 4000); s.InformeAutorId = UsuarioId(); s.InformeUtc = DateTime.UtcNow; break;
            default: return RedirectToAction(nameof(Seguimiento), new { id });
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = estado == "Inubicable" ? "Informe guardado. Falta que la dirección lo ratifique para poder dar la baja." : "Seguimiento cerrado.";
        return RedirectToAction(nameof(Seguimiento), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ratificar(int id)
    {
        if (!EsDireccion) return RedirectToAction("AccesoDenegado", "Account");
        var s = await _context.SeguimientosAusencia.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null || s.Estado != "Inubicable" || s.Informe == null) return NotFound();
        s.RatificadoPorId = UsuarioId(); s.RatificadoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Informe ratificado por la dirección. Ya se puede registrar la baja; los respaldos se guardan al menos 3 años.";
        return RedirectToAction(nameof(Seguimiento), new { id });
    }

    // ------------------------------------------------------------------ Trazabilidad
    [HttpGet]
    public async Task<IActionResult> Cambios(string? entidad, string? id, int? estudianteId, int pagina = 1)
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        var q = _context.RegistrosCambio.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entidad)) q = q.Where(r => r.Entidad == entidad);
        if (!string.IsNullOrWhiteSpace(id)) q = q.Where(r => r.EntidadId == id);
        if (estudianteId != null) { var s = estudianteId.Value.ToString(); q = q.Where(r => (r.Entidad == nameof(Estudiante) && r.EntidadId == s) || (r.Cambios != null && r.Cambios.Contains("EstudianteId: " + s + " "))); }
        pagina = Math.Max(1, pagina);
        var l = await q.OrderByDescending(r => r.Id).Skip((pagina - 1) * 100).Take(101).ToListAsync();
        var ids = l.Where(r => r.UsuarioId != null).Select(r => r.UsuarioId!.Value).Distinct().ToList();
        ViewBag.Nombres = await _context.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        ViewBag.HayMas = l.Count > 100; ViewBag.Pagina = pagina; ViewBag.Entidad = entidad; ViewBag.Id = id;
        return View(l.Take(100).ToList());
    }

    // ------------------------------------------------------------------ Control mensual de asistencia (6.2.c)
    [HttpGet]
    public async Task<IActionResult> Mensual(int cursoId, int? anio, int? mes, bool descargar = false)
    {
        if (!Acceso.EsPersonal(User)) return RedirectToAction("AccesoDenegado", "Account");
        if (CursosController.SoloDocente(User) && !(await CursosController.CursosDelProfesorAsync(_context, UsuarioId())).Contains(cursoId)) return RedirectToAction("AccesoDenegado", "Account");
        var curso = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cursoId);
        if (curso == null) return NotFound();
        var hoy = AsistenciaController.Hoy;
        var a = anio ?? hoy.Year; var m = mes is >= 1 and <= 12 ? mes.Value : hoy.Month;
        var primero = new DateOnly(a, m, 1); var dias = DateTime.DaysInMonth(a, m);
        var desde = AsistenciaController.DiaUtc(primero).Date; var hasta = AsistenciaController.DiaUtc(primero.AddMonths(1)).Date;
        var bloques = await _context.BloquesJornada.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.HoraInicio);
        var regs = await _context.Asistencias.AsNoTracking().Where(x => x.CursoId == cursoId && x.Fecha >= desde && x.Fecha < hasta)
            .Select(x => new { x.EstudianteId, x.Fecha, x.Estado, x.BloqueJornadaId }).ToListAsync();
        // La asistencia del día es la de la segunda hora de clases (circular 6.2.b y c.2); si ese día hubo una sola clase, la primera
        var estadoDia = new Dictionary<(int, int), bool>();
        foreach (var g in regs.GroupBy(r => (r.EstudianteId, DateOnly.FromDateTime(r.Fecha).Day)))
        {
            var orden = g.OrderBy(r => r.BloqueJornadaId != null && bloques.TryGetValue(r.BloqueJornadaId.Value, out var h) ? h : TimeSpan.Zero).ToList();
            var r2 = orden.Count >= 2 ? orden[1] : orden[0];
            estadoDia[g.Key] = r2.Estado != EstadoAsistencia.Ausente;
        }
        var conClase = regs.Select(r => DateOnly.FromDateTime(r.Fecha).Day).Distinct().OrderBy(d => d).ToList();
        var alumnos = (await FilasAsync(curso.AnioAcademico, cursoId)).OrderBy(f => f.Nombre).ToList();
        ViewBag.Curso = $"{curso.Nombre} {curso.Letra}".Trim(); ViewBag.CursoId = cursoId; ViewBag.Anio = a; ViewBag.Mes = m; ViewBag.Dias = dias;
        ViewBag.ConClase = conClase; ViewBag.Estado = estadoDia;
        if (descargar)
        {
            var cab = new List<string?> { "N°", "Alumno/a" }; cab.AddRange(Enumerable.Range(1, dias).Select(d => d.ToString())); cab.Add("Asist."); cab.Add("Inasist.");
            var t = new List<List<string?>> { cab };
            foreach (var (f, i) in alumnos.Select((f, i) => (f, i)))
            {
                var fila = new List<string?> { (i + 1).ToString(), f.Nombre };
                int si = 0, no = 0;
                for (var d = 1; d <= dias; d++)
                {
                    if (!estadoDia.TryGetValue((f.EstudianteId, d), out var p)) { fila.Add(""); continue; }
                    fila.Add(p ? "·" : "x"); if (p) si++; else no++;
                }
                fila.Add(si.ToString()); fila.Add(no.ToString()); t.Add(fila);
            }
            return File(Csv.Escribir(t), "text/csv", $"asistencia_mensual_{curso.Nombre}_{curso.Letra}_{a}_{m:00}.csv".Replace(' ', '_'));
        }
        return View(alumnos);
    }
}
