using System.Security.Claims;
using System.Text.RegularExpressions;
using Auka.Application.Entities;
using Auka.Application.Interfaces;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Paso 20 · Centro de importación y exportación.
/// Importar: plantilla Excel → subir (.xlsx o .csv, también de otras plataformas o del SIGE) → vista previa con revisión fila por fila
/// → "Importar solo las correctas" (las recibe el importador de siempre de cada pantalla) → historial.
/// Exportar: con la clave de ingreso otra vez y un motivo; queda en el historial y la dirección recibe un aviso.
/// Datos por completar: alumnos/as, apoderados/as y personal a los que les falta un dato importante.
/// Lo psicosocial nunca entra ni sale por aquí.
/// </summary>
[Authorize]
public class ImportarController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    private readonly INotificacionService _notif;
    public ImportarController(ApplicationDbContext context, IWebHostEnvironment env, INotificacionService notif) { _context = context; _env = env; _notif = notif; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private bool EsGestion => User.IsInRole("SuperAdmin") || User.IsInRole("Director") || User.IsInRole("UTP");
    private static string? Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }

    /// <summary>Dónde vive el importador de siempre de cada planilla (recibe un CSV con los encabezados de AUKA).</summary>
    public static readonly Dictionary<string, (string Url, string Pantalla, string Mano)> Destinos = new()
    {
        ["personal"] = ("/Personal/ImportarPersonal", "/Personal", "/Personal"),
        ["alumnos"] = ("/Cursos/ImportarAlumnos", "/Cursos", "/Cursos/AgregarAlumno"),
        ["jefes"] = ("/Cursos/ImportarJefes", "/Cursos", "/Cursos"),
        ["evaluaciones"] = ("/Evaluaciones/Importar", "/Evaluaciones", "/Evaluaciones"),
        ["notas"] = ("/Notas/Importar", "/Notas", "/Notas"),
        ["asistencia"] = ("/Asistencia/Importar", "/Asistencia", "/Asistencia"),
        ["anotaciones"] = ("/Anotaciones/Importar", "/Anotaciones", "/Anotaciones"),
        ["clubes"] = ("/Talleres/ImportarClubes", "/Talleres", "/Talleres"),
        ["inscripciones"] = ("/Talleres/ImportarInscripciones", "/Talleres", "/Talleres"),
    };

    // ================================================================ Centro
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!EsGestion) return RedirectToAction(nameof(Exportar));
        ViewBag.Faltan = await DatosPorCompletar.ContarAsync(_context, AsistenciaController.Hoy.Year);
        ViewBag.Recientes = await _context.MovimientosDatos.AsNoTracking().OrderByDescending(m => m.FechaUtc).Take(8).ToListAsync();
        ViewBag.Nombres = await NombresAsync(((List<MovimientoDatos>)ViewBag.Recientes).Select(m => m.UsuarioId));
        return View(Importaciones.Todos.Where(t => Importaciones.PuedeUsar(User, t)).ToList());
    }

    private async Task<Dictionary<int, string>> NombresAsync(IEnumerable<int> ids)
    {
        var l = ids.Distinct().ToList();
        return await _context.Usuarios.AsNoTracking().Where(u => l.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(u => u.Id, u => u.N);
    }

    [HttpGet]
    public IActionResult Plantilla(string id)
    {
        var t = Importaciones.Buscar(id);
        if (t == null) return NotFound();
        if (!Importaciones.PuedeUsar(User, t)) return RedirectToAction("AccesoDenegado", "Account");
        return File(Importaciones.Plantilla(t), Planillas.TipoXlsx, $"plantilla_{t.Clave}.xlsx");
    }

    // ---------------- Revisión (no guarda nada)
    private string CarpetaTemporal()
    {
        var dir = Path.Combine(_env.ContentRootPath, "App_Data", "importaciones", ColegioId().ToString());
        Directory.CreateDirectory(dir);
        // Limpieza: las revisiones de más de un día se borran solas
        try { foreach (var f in Directory.GetFiles(dir).Where(f => System.IO.File.GetCreationTimeUtc(f) < DateTime.UtcNow.AddDays(-1))) System.IO.File.Delete(f); } catch { }
        return dir;
    }

    private static (List<string> Enc, List<string[]> Filas) Leer(byte[] bytes)
    {
        if (Planillas.EsExcel(bytes)) return Planillas.LeerXlsx(bytes);
        var texto = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('﻿');
        var lineas = texto.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Where(l => l.Trim().Length > 0).ToList();
        if (lineas.Count == 0) return (new(), new());
        var sep = lineas[0].Count(c => c == ';') >= lineas[0].Count(c => c == ',') ? ';' : (lineas[0].Contains('\t') ? '\t' : ',');
        static string[] Partir(string l, char sep)
        {
            var r = new List<string>(); var sb = new System.Text.StringBuilder(); var q = false;
            for (var i = 0; i < l.Length; i++)
            {
                var ch = l[i];
                if (ch == '"') { if (q && i + 1 < l.Length && l[i + 1] == '"') { sb.Append('"'); i++; } else q = !q; }
                else if (ch == sep && !q) { r.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            r.Add(sb.ToString());
            return r.ToArray();
        }
        return (Partir(lineas[0], sep).Select(h => h.Trim()).ToList(), lineas.Skip(1).Take(60000).Select(l => Partir(l, sep)).ToList());
    }

    public sealed class RevisionVm
    {
        public Importaciones.Tipo Tipo { get; set; } = null!;
        public Importaciones.Revision Rev { get; set; } = null!;
        public string Token { get; set; } = "";
        public string Archivo { get; set; } = "";
        public string CsvBase64 { get; set; } = "";
        public string Destino { get; set; } = "";
        public string Mano { get; set; } = "";
        public int Total { get; set; }
        public List<(int Fila, string Quien, List<string> Problemas)> ConError { get; set; } = new();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Revisar(string tipo, IFormFile? archivo)
    {
        var t = Importaciones.Buscar(tipo);
        if (t == null) return NotFound();
        if (!Importaciones.PuedeUsar(User, t)) return RedirectToAction("AccesoDenegado", "Account");
        if (archivo == null || archivo.Length == 0) { TempData["Error"] = "Elige el archivo (Excel .xlsx o .csv)."; return RedirectToAction(nameof(Index)); }
        if (archivo.Length > 10 * 1024 * 1024) { TempData["Error"] = "El archivo pesa más de 10 MB. Divídelo en partes (por ejemplo, por nivel o por mes)."; return RedirectToAction(nameof(Index)); }
        var ext = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        if (ext is not (".xlsx" or ".csv" or ".txt")) { TempData["Error"] = "Usa un Excel (.xlsx) o un CSV. Si tienes un .xls antiguo, ábrelo en Excel y guárdalo como .xlsx."; return RedirectToAction(nameof(Index)); }
        byte[] bytes;
        using (var ms = new MemoryStream()) { await archivo.CopyToAsync(ms); bytes = ms.ToArray(); }
        List<string> enc; List<string[]> filas;
        try { (enc, filas) = Leer(bytes); }
        catch { TempData["Error"] = "No se pudo leer el archivo. Revisa que sea un Excel o CSV válido."; return RedirectToAction(nameof(Index)); }
        if (enc.Count == 0 || filas.Count == 0) { TempData["Error"] = "El archivo no tiene filas con datos."; return RedirectToAction(nameof(Index)); }
        if (filas.Count > t.MaxFilas) { TempData["Error"] = $"Máximo {t.MaxFilas:N0} filas por archivo para «{t.Titulo}». Divídelo en partes."; return RedirectToAction(nameof(Index)); }
        var token = Guid.NewGuid().ToString("N");
        var dir = CarpetaTemporal();
        await System.IO.File.WriteAllBytesAsync(Path.Combine(dir, token + ".bin"), bytes);
        await System.IO.File.WriteAllTextAsync(Path.Combine(dir, token + ".nom"), ArchivosAula.NombreLimpio(archivo.FileName));
        return View("Revisar", Armar(t, Importaciones.Revisar(t, enc, filas), token, ArchivosAula.NombreLimpio(archivo.FileName)));
    }

    private RevisionVm Armar(Importaciones.Tipo t, Importaciones.Revision rev, string token, string archivo)
    {
        var vm = new RevisionVm { Tipo = t, Rev = rev, Token = token, Archivo = archivo, Destino = Destinos[t.Clave].Url, Mano = Destinos[t.Clave].Mano, Total = rev.Filas.Count };
        var validas = rev.Filas.Where((f, i) => !rev.FilasConError.Contains(i)).ToList();
        vm.CsvBase64 = Convert.ToBase64String(Importaciones.CsvValidas(t, validas));
        // Quién es cada fila con error (para nombrarla en la recomendación)
        int Col(string n) => Array.FindIndex(t.Columnas, c => c.Nombre.StartsWith(n, StringComparison.OrdinalIgnoreCase));
        int iNom = new[] { "Nombres alumno", "Nombre", "Club", "RUT alumno", "RUT" }.Select(Col).FirstOrDefault(i => i >= 0, -1);
        int iApe = new[] { "Apellidos alumno", "Apellido" }.Select(Col).FirstOrDefault(i => i >= 0, -1);
        foreach (var i in rev.FilasConError.OrderBy(x => x))
        {
            var f = rev.Filas[i];
            var quien = ((iNom >= 0 ? f[iNom] : "") + " " + (iApe >= 0 ? f[iApe] : "")).Trim();
            var num = rev.NumeroFila[i];
            vm.ConError.Add((num, quien.Length > 0 ? quien : "fila " + num, rev.Errores.Where(e => e.Fila == num).Select(e => $"{e.Columna}: {e.Problema}{(e.Valor.Length > 0 ? " («" + e.Valor + "»)" : "")}").ToList()));
        }
        return vm;
    }

    private async Task<(Importaciones.Tipo? t, Importaciones.Revision? rev, string archivo)> ReabrirAsync(string tipo, string token)
    {
        var t = Importaciones.Buscar(tipo);
        if (t == null || !Importaciones.PuedeUsar(User, t) || !Regex.IsMatch(token ?? "", "^[a-f0-9]{32}$")) return (null, null, "");
        var ruta = Path.Combine(CarpetaTemporal(), token + ".bin");
        if (!System.IO.File.Exists(ruta)) return (t, null, "");
        var (enc, filas) = Leer(await System.IO.File.ReadAllBytesAsync(ruta));
        var nom = Path.Combine(CarpetaTemporal(), token + ".nom");
        return (t, Importaciones.Revisar(t, enc, filas), System.IO.File.Exists(nom) ? await System.IO.File.ReadAllTextAsync(nom) : "archivo");
    }

    /// <summary>Excel con solo las filas con error y la columna "Problema", para corregirlas y volver a importarlas.</summary>
    [HttpGet]
    public async Task<IActionResult> Errores(string tipo, string token)
    {
        var (t, rev, _) = await ReabrirAsync(tipo, token);
        if (t == null) return RedirectToAction("AccesoDenegado", "Account");
        if (rev == null) { TempData["Error"] = "La revisión venció (dura un día). Vuelve a subir el archivo."; return RedirectToAction(nameof(Index)); }
        var filas = rev.FilasConError.OrderBy(i => i).Select(i =>
        {
            var num = rev.NumeroFila[i];
            var prob = string.Join(" · ", rev.Errores.Where(e => e.Fila == num).Select(e => $"{e.Columna}: {e.Problema}"));
            return (IList<object?>)rev.Filas[i].Select(v => (object?)v).Append(prob).ToList();
        }).ToList();
        var enc = t.Columnas.Select(c => c.Nombre).Append("Problema").ToList();
        return File(Planillas.Escribir(new Planillas.Hoja("Filas con error", enc, filas, new[] { "Corrige cada fila según la columna «Problema», borra esa columna y vuelve a importar el archivo." })),
            Planillas.TipoXlsx, $"{t.Clave}_filas_con_error.xlsx");
    }

    /// <summary>Se anota en el historial justo antes de enviar las filas correctas al importador.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar(string tipo, string token)
    {
        var (t, rev, archivo) = await ReabrirAsync(tipo, token);
        if (t == null || rev == null) return BadRequest();
        var detalle = string.Join("\n", rev.Errores.Take(40).Select(e => $"Fila {e.Fila} · {e.Columna}: {e.Problema}{(e.Valor.Length > 0 ? " (" + e.Valor + ")" : "")}"));
        _context.MovimientosDatos.Add(new MovimientoDatos
        {
            UsuarioId = UsuarioId(), Accion = "Importación", Que = t.Titulo, Registros = rev.Validas, ConError = rev.FilasConError.Count,
            Archivo = archivo.Length > 200 ? archivo[..200] : archivo, Detalle = detalle.Length > 4000 ? detalle[..4000] : (detalle.Length == 0 ? null : detalle)
        });
        await _context.SaveChangesAsync();
        try { System.IO.File.Delete(Path.Combine(CarpetaTemporal(), token + ".bin")); System.IO.File.Delete(Path.Combine(CarpetaTemporal(), token + ".nom")); } catch { }
        return Ok();
    }

    // ================================================================ Historial
    [HttpGet]
    public async Task<IActionResult> Historial(bool mias = false)
    {
        var yo = UsuarioId();
        var direccion = User.IsInRole("SuperAdmin") || User.IsInRole("Director");
        var q = _context.MovimientosDatos.AsNoTracking().AsQueryable();
        if (!direccion || mias) q = q.Where(m => m.UsuarioId == yo);
        var l = await q.OrderByDescending(m => m.FechaUtc).Take(300).ToListAsync();
        ViewBag.Nombres = await NombresAsync(l.Select(m => m.UsuarioId));
        ViewBag.Todo = direccion && !mias;
        ViewBag.Direccion = direccion;
        return View(l);
    }

    // ================================================================ Exportar
    public sealed record OpcionExportar(string Clave, string Titulo, string Emoji, bool PideCurso, bool PideMes, string Descripcion);

    private async Task<(List<OpcionExportar> Tipos, List<OpcionVm> Cursos, bool TodoElColegio)> OpcionesAsync()
    {
        var yo = UsuarioId();
        var dir = User.IsInRole("SuperAdmin") || User.IsInRole("Director");
        var utp = User.IsInRole("UTP");
        var l = new List<OpcionExportar>();
        if (dir) l.Add(new("alumnos", "Alumnos/as y apoderados/as", "🎒", false, false, "La nómina del año con sus apoderados/as (mismos encabezados que para importar)."));
        if (dir) l.Add(new("personal", "Personal del colegio", "👥", false, false, "Funcionarios/as con su cargo y contacto (sin claves)."));
        l.Add(new("notas", "Notas", "📊", true, false, dir || utp ? "De un curso o de todo el colegio." : "De tus asignaturas (y de tu curso si eres profesor/a jefe)."));
        if (dir || utp || await _context.Cursos.AnyAsync(c => c.ProfesorJefeId == yo))
            l.Add(new("asistencia", "Asistencia", "✅", true, true, "Por curso y por mes (para no poner lento el sistema)."));
        if (dir || utp) l.Add(new("anotaciones", "Anotaciones", "📒", true, false, "Hoja de vida del curso o de todo el colegio."));
        var anio = AsistenciaController.Hoy.Year;
        var cursos = await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio && c.Nombre != "Pacientes").Select(c => new { c.Id, c.Nombre, c.Letra, c.ProfesorJefeId }).ToListAsync();
        if (!dir && !utp)
        {
            var mios = await CursosController.CursosDelProfesorAsync(_context, yo);
            cursos = cursos.Where(c => mios.Contains(c.Id) || c.ProfesorJefeId == yo).ToList();
        }
        return (l, cursos.OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).Select(c => new OpcionVm(c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList(), dir || utp);
    }

    [HttpGet]
    public async Task<IActionResult> Exportar()
    {
        if (!Acceso.EsPersonal(User) || Acceso.SoloInspectoria(User)) return RedirectToAction("AccesoDenegado", "Account");
        var (tipos, cursos, todo) = await OpcionesAsync();
        ViewBag.Tipos = tipos; ViewBag.Cursos = cursos; ViewBag.Todo = todo;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Exportar(string tipo, int? cursoId, string? mes, string? clave, string? motivo)
    {
        if (!Acceso.EsPersonal(User) || Acceso.SoloInspectoria(User)) return RedirectToAction("AccesoDenegado", "Account");
        var (tipos, cursos, todo) = await OpcionesAsync();
        var op = tipos.FirstOrDefault(x => x.Clave == tipo);
        if (op == null) return RedirectToAction("AccesoDenegado", "Account");
        motivo = Corta(motivo, 300);
        if (motivo == null || motivo.Length < 4) { TempData["Error"] = "Escribe para qué es la descarga (por ejemplo «respaldo de fin de año»)."; return RedirectToAction(nameof(Exportar)); }
        // La clave de ingreso otra vez (no la del módulo psicosocial)
        var yo = UsuarioId();
        var u = await _context.Usuarios.AsNoTracking().FirstAsync(x => x.Id == yo);
        var ok = false;
        try { var r = new PasswordHasher<string>().VerifyHashedPassword(u.Email, u.PasswordHash, (clave ?? "").Trim()); ok = r is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded; } catch { ok = false; }
        // Igual que el inicio de sesión: cuentas antiguas con la clave aún sin cifrar (se cifra en su próximo ingreso)
        if (!ok && !string.IsNullOrEmpty(clave) && u.PasswordHash == clave) ok = true;
        if (!ok) { TempData["Error"] = "La clave no es correcta. Si la olvidaste, recupérala con «¿Olvidaste tu clave?» en el inicio de sesión."; return RedirectToAction(nameof(Exportar)); }
        if (cursoId != null && cursos.All(c => c.Id != cursoId)) return RedirectToAction("AccesoDenegado", "Account");
        if (op.PideCurso && cursoId == null && (!todo || op.Clave == "asistencia")) { TempData["Error"] = "Elige el curso."; return RedirectToAction(nameof(Exportar)); }

        var nCurso = cursoId == null ? "Todo el colegio" : cursos.First(c => c.Id == cursoId).Nombre;
        List<string> enc; List<IList<object?>> filas; string alcance = nCurso;
        switch (op.Clave)
        {
            case "alumnos": (enc, filas) = await ExportarAlumnosAsync(); alcance = "Todo el colegio"; break;
            case "personal": (enc, filas) = await ExportarPersonalAsync(); alcance = "Todo el colegio"; break;
            case "notas": (enc, filas) = await ExportarNotasAsync(cursoId, todo); break;
            case "anotaciones": (enc, filas) = await ExportarAnotacionesAsync(cursoId); break;
            case "asistencia":
                if (!DateTime.TryParseExact(mes ?? "", "yyyy-MM", null, System.Globalization.DateTimeStyles.None, out var m)) { TempData["Error"] = "Elige el mes."; return RedirectToAction(nameof(Exportar)); }
                (enc, filas) = await ExportarAsistenciaAsync(cursoId!.Value, m.Year, m.Month);
                alcance = $"{nCurso} · {m.ToString("MMMM yyyy", new System.Globalization.CultureInfo("es-CL"))}";
                break;
            default: return NotFound();
        }
        _context.MovimientosDatos.Add(new MovimientoDatos { UsuarioId = yo, Accion = "Exportación", Que = op.Titulo, Alcance = alcance, Registros = filas.Count, Motivo = motivo });
        await _context.SaveChangesAsync();
        await AvisarDireccionAsync(u, op.Titulo, alcance, filas.Count, motivo);
        var nombre = $"auka_{op.Clave}_{Regex.Replace(Csv.Clave(alcance), "[^a-z0-9]+", "_").Trim('_')}_{DateTime.Now:yyyyMMdd}.xlsx";
        // La nota va en una hoja aparte: así la planilla se puede volver a importar tal cual
        return File(Planillas.Escribir(new Planillas.Hoja(op.Titulo, enc, filas),
            new Planillas.Hoja("Información", new List<string> { "Exportado de AUKA" }, new[]
            {
                (IList<object?>)new List<object?> { $"El {DateTime.Now:dd-MM-yyyy HH:mm} por {u.Nombre} {u.Apellido}. Motivo: {motivo}. Alcance: {alcance}. {filas.Count} registros." },
                new List<object?> { "Contiene datos personales: guárdalo en un lugar seguro y no lo compartas (Ley 19.628 y 21.719)." },
                new List<object?> { "Tiene los mismos encabezados que las plantillas de importar: sirve como respaldo o para el cambio de año." }
            })),
            Planillas.TipoXlsx, nombre);
    }

    /// <summary>
    /// Cuando el administrador/a, el director/a o la UTP exportan datos de alumnos/as, el aviso les llega solo a los otros dos de ese grupo
    /// (nunca a familias, profesores/as ni inspectoría). Así nadie descarga a escondidas.
    /// </summary>
    private async Task AvisarDireccionAsync(Usuario u, string que, string alcance, int n, string motivo)
    {
        if (u.Rol is not (RolUsuario.SuperAdmin or RolUsuario.Director or RolUsuario.UTP)) return;
        if (que == "Personal del colegio") return;
        var otros = await _context.Usuarios.AsNoTracking()
            .Where(x => x.Activo && x.Id != u.Id && (x.Rol == RolUsuario.SuperAdmin || x.Rol == RolUsuario.Director || x.Rol == RolUsuario.UTP)).Select(x => x.Id).ToListAsync();
        if (otros.Count == 0) return;
        var rol = u.Rol switch { RolUsuario.SuperAdmin => "Administración", RolUsuario.Director => "Dirección", _ => "UTP" };
        try { await _notif.NotificarAsync(otros, "📤 Exportación de datos", $"{u.Nombre} {u.Apellido} ({rol}) exportó {que} de {alcance}, {n:N0} registros. Motivo: {motivo}", "/Importar/Historial"); }
        catch { /* el aviso nunca impide la descarga */ }
    }

    private async Task<(List<string>, List<IList<object?>>)> ExportarAlumnosAsync()
    {
        var anio = AsistenciaController.Hoy.Year;
        var t = Importaciones.Buscar("alumnos")!;
        var l = await _context.Estudiantes.AsNoTracking().Where(e => e.Curso != null && e.Curso.AnioAcademico == anio && e.Curso.Nombre != "Pacientes" && e.Usuario != null && e.FechaBaja == null)
            .Select(e => new
            {
                e.Curso!.Nombre, e.Curso.Letra, e.Especialidad, e.Usuario!.Rut, N = e.Usuario.Nombre, A = e.Usuario.Apellido, e.Usuario.Email, e.FechaNacimiento, e.TipoMatricula,
                e.ColegioOrigen, e.RbdOrigen, e.ComunaOrigen, e.NecesidadesEducativas,
                Apos = e.Apoderados.Where(v => v.Apoderado != null && v.Apoderado.Usuario != null).OrderByDescending(v => v.EsSostenedorPrincipal)
                    .Select(v => new { v.Apoderado!.Usuario!.Rut, v.Apoderado.Usuario.Nombre, v.Apoderado.Usuario.Apellido, v.Apoderado.Usuario.Email, Tel = v.Apoderado.TelefonoContacto, v.Parentesco }).ToList()
            }).ToListAsync();
        var filas = new List<IList<object?>>();
        foreach (var e in l.OrderBy(x => Niveles.Orden(x.Nombre)).ThenBy(x => x.Letra).ThenBy(x => x.A))
        {
            var apos = e.Apos.Count == 0 ? new[] { (Rut: "", Nombre: "", Apellido: "", Email: "", Tel: "", Parentesco: "") }.ToList()
                : e.Apos.Select(a => (a.Rut, a.Nombre, a.Apellido, a.Email, a.Tel, a.Parentesco)).ToList();
            foreach (var a in apos)
                filas.Add(new List<object?>
                {
                    e.Nombre, e.Letra, e.Especialidad ?? "", e.Rut, e.N, e.A, e.Email.EndsWith("auka.cl") ? "" : e.Email, e.FechaNacimiento?.ToString("dd-MM-yyyy") ?? "",
                    a.Rut, a.Nombre, a.Apellido, (a.Email ?? "").EndsWith("auka.cl") ? "" : a.Email, a.Tel, a.Parentesco,
                    e.TipoMatricula.ToString(), e.ColegioOrigen ?? "", e.RbdOrigen ?? "", e.ComunaOrigen ?? "", e.NecesidadesEducativas ? "Sí" : "No"
                });
        }
        return (t.Columnas.Select(c => c.Nombre).ToList(), filas);
    }

    private async Task<(List<string>, List<IList<object?>>)> ExportarPersonalAsync()
    {
        var t = Importaciones.Buscar("personal")!;
        var l = await _context.Usuarios.AsNoTracking().Where(u => u.Activo && u.Rol != RolUsuario.Estudiante && u.Rol != RolUsuario.Apoderado && u.Rol != RolUsuario.AdminPlataforma)
            .OrderBy(u => u.Apellido).Select(u => new { u.Nombre, u.Apellido, u.Rut, u.Email, u.EmailPersonal, u.Telefono, u.Rol, u.CargoInstitucional, u.Asignaturas }).ToListAsync();
        return (t.Columnas.Select(c => c.Nombre).ToList(), l.Select(u => (IList<object?>)new List<object?>
            { u.Nombre, u.Apellido, u.Rut, u.Email, u.EmailPersonal ?? "", u.Telefono ?? "", u.CargoInstitucional ?? u.Rol.ToString(), u.Asignaturas ?? "" }).ToList());
    }

    private async Task<(List<string>, List<IList<object?>>)> ExportarNotasAsync(int? cursoId, bool todo)
    {
        var t = Importaciones.Buscar("notas")!;
        var yo = UsuarioId();
        var q = _context.Calificaciones.AsNoTracking().Where(c => c.Estudiante != null && c.Estudiante.Usuario != null && c.Asignatura != null && c.Evaluacion != null);
        if (cursoId != null) q = q.Where(c => c.Asignatura!.CursoId == cursoId);
        else if (!todo) q = q.Where(c => false);
        var l = await q.Select(c => new { c.Estudiante!.Usuario!.Rut, Asig = c.Asignatura!.Nombre, c.Asignatura.DocenteId, c.Asignatura.CursoId, Ev = c.Evaluacion!.Titulo, c.Nota, c.Fecha, c.Ponderacion, N = c.Estudiante.Usuario.Apellido }).ToListAsync();
        if (!todo)
        {
            // Profesor/a: sus asignaturas; si es jefe de ese curso, el curso completo
            var jefe = cursoId != null && await _context.Cursos.AnyAsync(c => c.Id == cursoId && c.ProfesorJefeId == yo);
            if (!jefe)
            {
                var mias = await _context.ClasesHorario.AsNoTracking().Where(c => c.ProfesorId == yo && c.CursoId == cursoId).Select(c => c.Asignatura).ToListAsync();
                var claves = mias.Select(Csv.Clave).ToHashSet();
                l = l.Where(x => x.DocenteId == yo || claves.Contains(Csv.Clave(x.Asig))).ToList();
            }
        }
        return (t.Columnas.Select(c => c.Nombre).ToList(), l.OrderBy(x => x.Asig).ThenBy(x => x.N).ThenBy(x => x.Fecha)
            .Select(x => (IList<object?>)new List<object?> { x.Rut, x.Asig, x.Ev, x.Nota, HoraChile.ALocal(x.Fecha).ToString("dd-MM-yyyy"), x.Ponderacion }).ToList());
    }

    private async Task<(List<string>, List<IList<object?>>)> ExportarAnotacionesAsync(int? cursoId)
    {
        var t = Importaciones.Buscar("anotaciones")!;
        var q = _context.Anotaciones.AsNoTracking().Where(a => a.Estudiante != null && a.Estudiante.Usuario != null);
        if (cursoId != null) q = q.Where(a => a.Estudiante!.CursoId == cursoId);
        var l = await q.OrderBy(a => a.Fecha).Select(a => new { a.Estudiante!.Usuario!.Rut, a.Tipo, a.Detalle, a.Fecha, Prof = a.Docente != null ? a.Docente.Rut : "" }).ToListAsync();
        return (t.Columnas.Select(c => c.Nombre).ToList(), l.Select(a => (IList<object?>)new List<object?>
            { a.Rut, a.Tipo == TipoAnotacion.Positiva ? "Positiva" : "Negativa", a.Detalle, HoraChile.ALocal(a.Fecha).ToString("dd-MM-yyyy"), a.Prof }).ToList());
    }

    /// <summary>Asistencia diaria del curso en un mes: si estuvo en alguna clase, presente (o atrasado); si no, ausente o justificado.</summary>
    private async Task<(List<string>, List<IList<object?>>)> ExportarAsistenciaAsync(int cursoId, int anio, int mes)
    {
        var t = Importaciones.Buscar("asistencia")!;
        var curso = await _context.Cursos.AsNoTracking().FirstAsync(c => c.Id == cursoId);
        var desde = AsistenciaController.DiaUtc(new DateOnly(anio, mes, 1)).AddHours(-14);
        var hasta = AsistenciaController.DiaUtc(new DateOnly(anio, mes, 1).AddMonths(1)).AddHours(-14);
        var l = await _context.Asistencias.AsNoTracking().Where(a => a.CursoId == cursoId && a.Fecha >= desde && a.Fecha < hasta && a.Estudiante != null && a.Estudiante.Usuario != null)
            .Select(a => new { a.EstudianteId, a.Estudiante!.Usuario!.Rut, N = a.Estudiante.Usuario.Apellido, a.Fecha, a.Estado, a.HoraLlegada, a.Observacion }).ToListAsync();
        var filas = l.GroupBy(a => (a.EstudianteId, Dia: DateOnly.FromDateTime(HoraChile.ALocal(a.Fecha)))).OrderBy(g => g.Key.Dia).ThenBy(g => g.First().N).Select(g =>
        {
            var x = g.ToList();
            var estado = x.Any(a => a.Estado == EstadoAsistencia.Presente) ? "Presente" : x.Any(a => a.Estado == EstadoAsistencia.Atrasado) ? "Atrasado"
                : x.All(a => a.Estado == EstadoAsistencia.Justificado) ? "Justificado" : "Ausente";
            var hora = estado == "Atrasado" ? x.Where(a => a.HoraLlegada != null).Select(a => a.HoraLlegada!.Value.ToString(@"hh\:mm")).FirstOrDefault() ?? "" : "";
            return (IList<object?>)new List<object?> { g.Key.Dia.ToString("dd-MM-yyyy"), curso.Nombre, curso.Letra, x[0].Rut, estado, hora, x.Select(a => a.Observacion).FirstOrDefault(o => !string.IsNullOrWhiteSpace(o)) ?? "" };
        }).ToList();
        return (t.Columnas.Select(c => c.Nombre).ToList(), filas);
    }

    // ================================================================ ⚠️ Datos por completar
    [HttpGet]
    public async Task<IActionResult> Faltan()
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        return View(await DatosPorCompletar.ListarAsync(_context, AsistenciaController.Hoy.Year));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Completar(string tipo, int id, DateOnly? nacimiento, string? telefono, string? correo, string? cargo,
        string? rutApo, string? nombresApo, string? apellidosApo, string? telApo, string? correoApo, string? parentesco)
    {
        if (!EsGestion) return RedirectToAction("AccesoDenegado", "Account");
        string? error = null, ok = null;
        switch (tipo)
        {
            case "nacimiento":
                var e = await _context.Estudiantes.FirstOrDefaultAsync(x => x.Id == id);
                if (e == null) return NotFound();
                if (nacimiento == null || nacimiento > AsistenciaController.Hoy || nacimiento < new DateOnly(1990, 1, 1)) error = "Fecha de nacimiento no válida.";
                else { e.FechaNacimiento = nacimiento; ok = "Fecha de nacimiento guardada."; }
                break;
            case "contacto":
                var a = await _context.Apoderados.Include(x => x.Usuario).FirstOrDefaultAsync(x => x.Id == id);
                if (a?.Usuario == null) return NotFound();
                telefono = Corta(telefono, 30); correo = Corta(correo, 150)?.ToLowerInvariant();
                if (telefono == null && correo == null) error = "Escribe un teléfono o un correo.";
                else if (correo != null && !Regex.IsMatch(correo, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) error = "El correo no es válido.";
                else if (correo != null && await _context.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email.ToLower() == correo && u.Id != a.UsuarioId)) error = "Ese correo ya lo usa otra cuenta.";
                else
                {
                    if (telefono != null) { a.TelefonoContacto = telefono; a.Usuario.Telefono = telefono; }
                    if (correo != null) a.Usuario.EmailPersonal = correo;
                    ok = "Contacto del apoderado/a guardado." + (correo != null ? " El correo queda como correo de contacto; su usuario para entrar no cambia." : "");
                }
                break;
            case "cargo":
                var u = await _context.Usuarios.FirstOrDefaultAsync(x => x.Id == id && x.Rol != RolUsuario.Estudiante && x.Rol != RolUsuario.Apoderado);
                if (u == null) return NotFound();
                cargo = Corta(cargo, 100);
                if (cargo == null) error = "Escribe el cargo.";
                else { u.CargoInstitucional = cargo; ok = "Cargo guardado."; }
                break;
            case "apoderado":
                (error, ok) = await AgregarApoderadoAsync(id, rutApo, nombresApo, apellidosApo, telApo, correoApo, parentesco);
                break;
            default: return BadRequest();
        }
        if (error != null) TempData["Error"] = error;
        else { await _context.SaveChangesAsync(); TempData["SuccessMessage"] = ok; }
        return RedirectToAction(nameof(Faltan));
    }

    private async Task<(string? error, string? ok)> AgregarApoderadoAsync(int estudianteId, string? rut, string? nombres, string? apellidos, string? tel, string? correo, string? parentesco)
    {
        var est = await _context.Estudiantes.Include(e => e.Usuario).FirstOrDefaultAsync(e => e.Id == estudianteId);
        if (est?.Usuario == null) return ("Alumno/a no encontrado.", null);
        if (!Rut.TryValidar(rut, out var rutN, out var rutFmt)) return ("RUT del apoderado/a no válido.", null);
        if (Rut.Normalizar(est.Usuario.Rut) == rutN) return ("El apoderado/a no puede tener el mismo RUT que el alumno/a.", null);
        nombres = Corta(nombres, 100); apellidos = Corta(apellidos, 100); tel = Corta(tel, 30); correo = Corta(correo, 150)?.ToLowerInvariant();
        var apoderados = await _context.Usuarios.Where(u => u.Rol == RolUsuario.Apoderado).ToListAsync();
        var uApo = apoderados.FirstOrDefault(u => Rut.Normalizar(u.Rut) == rutN);
        string? clave = null;
        if (uApo == null)
        {
            if (nombres == null) return ("Escribe los nombres del apoderado/a.", null);
            if (tel == null && correo == null) return ("Escribe un teléfono o un correo del apoderado/a.", null);
            if (correo != null && !Regex.IsMatch(correo, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return ("El correo no es válido.", null);
            var email = correo != null && !await _context.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email.ToLower() == correo) ? correo : $"{rutN.ToLowerInvariant()}@apoderados.auka.cl";
            const string alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
            clave = new string(Enumerable.Range(0, 8).Select(_ => alfabeto[System.Security.Cryptography.RandomNumberGenerator.GetInt32(alfabeto.Length)]).ToArray());
            uApo = new Usuario { Rut = rutFmt, Nombre = nombres, Apellido = apellidos ?? "", Email = email, Telefono = tel, Rol = RolUsuario.Apoderado, ColegioId = est.ColegioId, Activo = true, DebeCambiarPassword = true, FechaCreacion = DateTime.UtcNow };
            uApo.PasswordHash = new PasswordHasher<string>().HashPassword(email, clave);
            _context.Usuarios.Add(uApo);
            await _context.SaveChangesAsync();
        }
        var apo = await _context.Apoderados.FirstOrDefaultAsync(a => a.UsuarioId == uApo.Id);
        if (apo == null) { apo = new Apoderado { UsuarioId = uApo.Id, TelefonoContacto = tel ?? uApo.Telefono ?? "" }; _context.Apoderados.Add(apo); await _context.SaveChangesAsync(); }
        if (await _context.EstudiantesApoderados.AnyAsync(v => v.EstudianteId == est.Id && v.ApoderadoId == apo.Id)) return ("Ese apoderado/a ya está vinculado a este alumno/a.", null);
        var titular = await _context.EstudiantesApoderados.AnyAsync(v => v.EstudianteId == est.Id && v.EsSostenedorPrincipal);
        _context.EstudiantesApoderados.Add(new EstudianteApoderado { EstudianteId = est.Id, ApoderadoId = apo.Id, Parentesco = Corta(parentesco, 50) ?? "Apoderado/a", EsSostenedorPrincipal = !titular });
        return (null, $"Apoderado/a {uApo.Nombre} {uApo.Apellido} vinculado a {est.Usuario.Nombre} {est.Usuario.Apellido}."
            + (clave != null ? $" Usuario: {rutFmt} · clave provisoria: {clave} (anótala: no se vuelve a mostrar)." : ""));
    }
}
