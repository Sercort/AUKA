using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Salidas pedagógicas y actividades fuera del establecimiento, con la autorización del apoderado/a en AUKA (reemplaza el papel).
/// Norma: Circular de reglamentos internos (Res. Ex. 482/2018 de la Superintendencia, vigente por Res. Ex. 324/2026):
///  - autorización escrita de cada apoderado/a, con la forma y plazo que fije el reglamento interno;
///  - sin autorización el alumno/a no participa, y el colegio asegura la continuidad de su servicio educativo;
///  - el personal y los apoderados/as que acompañan llevan credencial con nombre y apellido.
/// Flujo: el profesor/a la crea → UTP la aprueba (o la devuelve) → llega a los apoderados/as → autorizan o no →
/// el día de la salida inspectoría registra la salida del curso solo con los autorizados.
/// </summary>
[Authorize]
public class SalidasController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly INotificacionService _notif;
    private readonly IWebHostEnvironment _env;
    public SalidasController(ApplicationDbContext context, INotificacionService notif, IWebHostEnvironment env) { _context = context; _notif = notif; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private static string? Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }

    private bool EsUtp => User.IsInRole("UTP") || User.IsInRole("SuperAdmin");
    private bool EsDireccion => User.IsInRole("Director") || User.IsInRole("SuperAdmin") || User.IsInRole("UTP");
    private bool Crea => User.IsInRole("Docente") || EsUtp;
    private bool EsInspector => User.IsInRole("Inspector");

    public static string EstadoTexto(EstadoSalida e) => e switch
    {
        EstadoSalida.Borrador => "Borrador", EstadoSalida.EnRevision => "En revisión de UTP", EstadoSalida.Aprobada => "Aprobada",
        EstadoSalida.Devuelta => "Devuelta con observaciones", _ => "Cancelada"
    };
    public static string EstadoColor(EstadoSalida e) => e switch
    {
        EstadoSalida.Aprobada => "verde", EstadoSalida.EnRevision => "sol", EstadoSalida.Devuelta => "coral", _ => ""
    };
    public static readonly string[] Transportes = { "A pie", "Bus contratado", "Transporte público", "Vehículo del colegio", "Otro" };

    public sealed record CursoVm(int Id, string Nombre);
    public sealed record FilaSalida(SalidaPedagogica S, string Cursos, string Profesor, int Alumnos, int Autorizan, int NoAutorizan, int Pendientes);
    public sealed record FilaAutorizacion(AutorizacionSalida A, string Alumno, string Rut, string Curso, string? Respondio);

    private async Task<string> NombreUsuarioAsync(int id) =>
        await _context.Usuarios.AsNoTracking().Where(u => u.Id == id).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync() ?? "—";

    private async Task<List<CursoVm>> CursosPosiblesAsync()
    {
        var anio = AsistenciaController.Hoy.Year;
        var l = await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio && c.Nombre != "Pacientes").Select(c => new { c.Id, c.Nombre, c.Letra }).ToListAsync();
        if (CursosController.SoloDocente(User))
        {
            var mios = await CursosController.CursosDelProfesorAsync(_context, UsuarioId());
            l = l.Where(c => mios.Contains(c.Id)).ToList();
        }
        return l.OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).Select(c => new CursoVm(c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList();
    }

    private async Task<Dictionary<int, string>> NombresCursosAsync(IEnumerable<int> ids)
    {
        var l = ids.Distinct().ToList();
        return (await _context.Cursos.AsNoTracking().Where(c => l.Contains(c.Id)).Select(c => new { c.Id, c.Nombre, c.Letra }).ToListAsync())
            .ToDictionary(c => c.Id, c => (c.Nombre + " " + c.Letra).Trim());
    }

    /// <summary>¿Puede ver esta salida? Quien la creó, dirección/UTP, inspectoría (cuando está aprobada) o un profesor/a de esos cursos.</summary>
    private async Task<bool> PuedeVerAsync(SalidaPedagogica s)
    {
        if (s.CreadaPorId == UsuarioId() || EsDireccion) return true;
        if (EsInspector && s.Estado == EstadoSalida.Aprobada) return true;
        if (User.IsInRole("Docente") || User.IsInRole("Orientadora"))
        {
            var cursos = await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => c.SalidaId == s.Id).Select(c => c.CursoId).ToListAsync();
            if (!CursosController.SoloDocente(User)) return true;
            var mios = await CursosController.CursosDelProfesorAsync(_context, UsuarioId());
            return cursos.Any(mios.Contains);
        }
        return false;
    }

    private async Task<List<FilaSalida>> FilasAsync(IQueryable<SalidaPedagogica> q)
    {
        var l = await q.OrderByDescending(s => s.Fecha).ThenBy(s => s.HoraSalida).Take(150).ToListAsync();
        var ids = l.Select(s => s.Id).ToList();
        var cursos = await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => ids.Contains(c.SalidaId)).ToListAsync();
        var nC = await NombresCursosAsync(cursos.Select(c => c.CursoId));
        var aut = await _context.AutorizacionesSalida.AsNoTracking().Where(a => ids.Contains(a.SalidaId)).GroupBy(a => new { a.SalidaId, a.Respuesta })
            .Select(g => new { g.Key.SalidaId, g.Key.Respuesta, N = g.Count() }).ToListAsync();
        var profes = l.Select(s => s.CreadaPorId).Distinct().ToList();
        var nP = await _context.Usuarios.AsNoTracking().Where(u => profes.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(u => u.Id, u => u.N);
        int Cuenta(int id, RespuestaSalida r) => aut.Where(a => a.SalidaId == id && a.Respuesta == r).Sum(a => a.N);
        return l.Select(s => new FilaSalida(s, string.Join(", ", cursos.Where(c => c.SalidaId == s.Id).Select(c => nC.GetValueOrDefault(c.CursoId, "")).OrderBy(x => x)),
            nP.GetValueOrDefault(s.CreadaPorId, "—"), aut.Where(a => a.SalidaId == s.Id).Sum(a => a.N),
            Cuenta(s.Id, RespuestaSalida.Autoriza), Cuenta(s.Id, RespuestaSalida.NoAutoriza), Cuenta(s.Id, RespuestaSalida.Pendiente))).ToList();
    }

    // ================================================================ Lista
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("Apoderado") && !Acceso.EsPersonal(User)) return RedirectToAction(nameof(Familia));
        if (!Acceso.EsPersonal(User)) return RedirectToAction("AccesoDenegado", "Account");
        var yo = UsuarioId();
        var q = _context.SalidasPedagogicas.AsNoTracking().AsQueryable();
        if (!EsDireccion)
        {
            if (EsInspector && !User.IsInRole("Docente")) q = q.Where(s => s.Estado == EstadoSalida.Aprobada);
            else if (CursosController.SoloDocente(User))
            {
                var mios = (await CursosController.CursosDelProfesorAsync(_context, yo)).ToList();
                var deMisCursos = _context.SalidasPedagogicasCursos.Where(c => mios.Contains(c.CursoId)).Select(c => c.SalidaId);
                q = q.Where(s => s.CreadaPorId == yo || (s.Estado == EstadoSalida.Aprobada && deMisCursos.Contains(s.Id)));
            }
        }
        ViewBag.PuedeCrear = Crea;
        ViewBag.EsUtp = EsUtp;
        ViewBag.EsInspector = EsInspector;
        return View(await FilasAsync(q));
    }

    // ================================================================ Crear / editar (profesor/a)
    [HttpGet]
    public async Task<IActionResult> Nueva(int? id)
    {
        if (!Crea) return RedirectToAction("AccesoDenegado", "Account");
        var s = id == null ? new SalidaPedagogica { Fecha = AsistenciaController.Hoy.AddDays(14), HoraSalida = new TimeSpan(9, 0, 0), HoraRegreso = new TimeSpan(13, 0, 0), PlazoRespuesta = AsistenciaController.Hoy.AddDays(7) }
            : await _context.SalidasPedagogicas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        if (s.Id != 0 && (s.CreadaPorId != UsuarioId() && !EsUtp || s.Estado is not (EstadoSalida.Borrador or EstadoSalida.Devuelta)))
        { TempData["Error"] = "Solo se puede editar un borrador o una salida devuelta por UTP."; return RedirectToAction(nameof(Ver), new { id }); }
        ViewBag.Cursos = await CursosPosiblesAsync();
        ViewBag.Elegidos = s.Id == 0 ? new List<int>() : await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => c.SalidaId == s.Id).Select(c => c.CursoId).ToListAsync();
        return View(s);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Guardar(int id, string? titulo, string? asignatura, string? objetivo, string? actividad, string? lugar, string? direccion,
        DateOnly? fecha, TimeSpan? horaSalida, TimeSpan? horaRegreso, string? transporte, string? transporteDetalle, string? acompanantes, string? costo,
        string? queLlevar, string? actividadQuienesQuedan, DateOnly? plazo, int[]? cursos, bool enviar = false)
    {
        if (!Crea) return RedirectToAction("AccesoDenegado", "Account");
        SalidaPedagogica? s;
        if (id == 0) { s = new SalidaPedagogica { CreadaPorId = UsuarioId() }; }
        else
        {
            s = await _context.SalidasPedagogicas.FirstOrDefaultAsync(x => x.Id == id);
            if (s == null) return NotFound();
            if ((s.CreadaPorId != UsuarioId() && !EsUtp) || s.Estado is not (EstadoSalida.Borrador or EstadoSalida.Devuelta)) return RedirectToAction("AccesoDenegado", "Account");
        }
        var posibles = (await CursosPosiblesAsync()).Select(c => c.Id).ToHashSet();
        var elegidos = (cursos ?? Array.Empty<int>()).Where(posibles.Contains).Distinct().ToList();
        var hoy = AsistenciaController.Hoy;
        s.Titulo = Corta(titulo, 150) ?? ""; s.Asignatura = Corta(asignatura, 100); s.Objetivo = Corta(objetivo, 1000) ?? ""; s.Actividad = Corta(actividad, 2000) ?? "";
        s.Lugar = Corta(lugar, 200) ?? ""; s.Direccion = Corta(direccion, 250); s.Transporte = Corta(transporte, 100) ?? ""; s.TransporteDetalle = Corta(transporteDetalle, 300);
        s.Acompanantes = Corta(acompanantes, 1000) ?? ""; s.Costo = Corta(costo, 150); s.QueLlevar = Corta(queLlevar, 500); s.ActividadQuienesQuedan = Corta(actividadQuienesQuedan, 1000);
        if (fecha != null) s.Fecha = fecha.Value;
        if (horaSalida != null) s.HoraSalida = horaSalida.Value;
        if (horaRegreso != null) s.HoraRegreso = horaRegreso.Value;
        if (plazo != null) s.PlazoRespuesta = plazo.Value;

        string? error = null;
        if (s.Titulo.Length == 0 || s.Lugar.Length == 0) error = "Escribe el nombre de la actividad y el lugar.";
        else if (elegidos.Count == 0) error = "Marca al menos un curso.";
        else if (fecha == null || s.Fecha <= hoy) error = "La salida debe ser en una fecha futura.";
        else if (s.HoraRegreso <= s.HoraSalida) error = "La hora de regreso debe ser después de la de salida.";
        else if (plazo == null || s.PlazoRespuesta < hoy || s.PlazoRespuesta >= s.Fecha) error = "El plazo para responder debe ser antes del día de la salida (y desde hoy).";
        else if (enviar && (s.Objetivo.Length < 5 || s.Actividad.Length < 5 || s.Transporte.Length == 0 || s.Acompanantes.Length < 3 || Corta(actividadQuienesQuedan, 10) == null))
            error = "Para enviar a UTP completa el objetivo pedagógico, la actividad, el transporte, los adultos que acompañan y qué harán los alumnos/as que no vayan.";
        if (s.Titulo.Length == 0 || s.Lugar.Length == 0 || elegidos.Count == 0)
        {
            TempData["Error"] = error;
            return id == 0 ? RedirectToAction(nameof(Nueva)) : RedirectToAction(nameof(Nueva), new { id });
        }

        if (id == 0) _context.SalidasPedagogicas.Add(s);
        await _context.SaveChangesAsync();
        var actuales = await _context.SalidasPedagogicasCursos.Where(c => c.SalidaId == s.Id).ToListAsync();
        _context.SalidasPedagogicasCursos.RemoveRange(actuales.Where(c => !elegidos.Contains(c.CursoId)));
        foreach (var c in elegidos.Where(c => actuales.All(a => a.CursoId != c)))
            _context.SalidasPedagogicasCursos.Add(new SalidaPedagogicaCurso { SalidaId = s.Id, CursoId = c });
        if (enviar && error == null)
        {
            s.Estado = EstadoSalida.EnRevision; s.EnviadaUtpUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            var utps = await _context.Usuarios.AsNoTracking().Where(u => u.Activo && u.Rol == RolUsuario.UTP).Select(u => u.Id).ToListAsync();
            if (utps.Count > 0)
                try { await _notif.NotificarAsync(utps, "🚌 Salida pedagógica por revisar", $"{User.Identity?.Name} pide aprobar «{s.Titulo}» ({s.Fecha:dd-MM-yyyy}, {s.Lugar}).", "/Salidas/Ver/" + s.Id); }
                catch { /* el aviso nunca impide guardar */ }
            TempData["SuccessMessage"] = "Salida enviada a UTP. Cuando la apruebe, les llega a los apoderados/as para que autoricen.";
        }
        else
        {
            await _context.SaveChangesAsync();
            if (error == null) TempData["SuccessMessage"] = enviar ? "Salida enviada." : "Borrador guardado. Cuando esté listo, envíalo a UTP.";
            else TempData["Error"] = "Quedó guardado como borrador, pero falta algo: " + error;
        }
        return RedirectToAction(nameof(Ver), new { id = s.Id });
    }

    // ================================================================ Ver
    [HttpGet]
    public async Task<IActionResult> Ver(int id)
    {
        var s = await _context.SalidasPedagogicas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        if (!Acceso.EsPersonal(User) || !await PuedeVerAsync(s)) return RedirectToAction("AccesoDenegado", "Account");
        var cursos = await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => c.SalidaId == id).Select(c => c.CursoId).ToListAsync();
        var nC = await NombresCursosAsync(cursos);
        ViewBag.Cursos = cursos.Select(c => nC.GetValueOrDefault(c, "")).OrderBy(x => x).ToList();
        ViewBag.Profesor = await NombreUsuarioAsync(s.CreadaPorId);
        ViewBag.Revisor = s.RevisadaPorId == null ? null : await NombreUsuarioAsync(s.RevisadaPorId.Value);
        ViewBag.Autorizaciones = await AutorizacionesAsync(id);
        ViewBag.EsDuenio = s.CreadaPorId == UsuarioId() || EsUtp;
        ViewBag.EsUtp = EsUtp;
        ViewBag.EsInspector = EsInspector;
        ViewBag.Registrada = s.Estado == EstadoSalida.Aprobada && await _context.SalidasCurso.AnyAsync(x => x.Fecha == s.Fecha && cursos.Contains(x.CursoId) && x.Destino == s.Lugar);
        return View(s);
    }

    private async Task<List<FilaAutorizacion>> AutorizacionesAsync(int salidaId)
    {
        var l = await _context.AutorizacionesSalida.AsNoTracking().Where(a => a.SalidaId == salidaId).ToListAsync();
        var est = l.Select(a => a.EstudianteId).ToList();
        var info = await _context.Estudiantes.AsNoTracking().Where(e => est.Contains(e.Id) && e.Usuario != null)
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, e.Usuario.Rut, C = e.Curso != null ? e.Curso.Nombre + " " + e.Curso.Letra : "" }).ToListAsync();
        var resp = l.Where(a => a.RespondidoPorId != null).Select(a => a.RespondidoPorId!.Value).Distinct().ToList();
        var nR = await _context.Usuarios.AsNoTracking().Where(u => resp.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(u => u.Id, u => u.N);
        return l.Select(a =>
        {
            var i = info.FirstOrDefault(x => x.Id == a.EstudianteId);
            return new FilaAutorizacion(a, i?.N ?? "—", i?.Rut ?? "", (i?.C ?? "").Trim(), a.RespondidoPorId == null ? null : nR.GetValueOrDefault(a.RespondidoPorId.Value));
        }).OrderBy(f => f.Curso).ThenBy(f => f.Alumno).ToList();
    }

    // ================================================================ UTP: aprobar o devolver
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Revisar(int id, bool aprobar, string? observaciones)
    {
        if (!EsUtp) return RedirectToAction("AccesoDenegado", "Account");
        var s = await _context.SalidasPedagogicas.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        if (s.Estado != EstadoSalida.EnRevision) { TempData["Error"] = "Esta salida no está esperando revisión."; return RedirectToAction(nameof(Ver), new { id }); }
        var hoy = AsistenciaController.Hoy;
        observaciones = Corta(observaciones, 1000);
        if (!aprobar && observaciones == null) { TempData["Error"] = "Escribe qué hay que corregir."; return RedirectToAction(nameof(Ver), new { id }); }
        if (aprobar && s.Fecha <= hoy) { TempData["Error"] = "La fecha de la salida ya pasó o es hoy: no alcanza a pedir autorizaciones."; return RedirectToAction(nameof(Ver), new { id }); }
        s.RevisadaPorId = UsuarioId(); s.RevisadaUtc = DateTime.UtcNow; s.Observaciones = observaciones;
        if (!aprobar)
        {
            s.Estado = EstadoSalida.Devuelta;
            await _context.SaveChangesAsync();
            try { await _notif.NotificarAsync(new[] { s.CreadaPorId }, "🚌 UTP devolvió tu salida pedagógica", $"«{s.Titulo}»: {observaciones}", "/Salidas/Ver/" + s.Id); } catch { }
            TempData["SuccessMessage"] = "Salida devuelta al profesor/a con tus observaciones.";
            return RedirectToAction(nameof(Ver), new { id });
        }
        if (s.PlazoRespuesta < hoy) s.PlazoRespuesta = hoy;
        s.Estado = EstadoSalida.Aprobada;
        // Una autorización por alumno/a activo de los cursos
        var cursos = await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => c.SalidaId == id).Select(c => c.CursoId).ToListAsync();
        var alumnos = await _context.Estudiantes.AsNoTracking().Where(e => cursos.Contains(e.CursoId) && e.FechaBaja == null && e.Usuario != null && e.Usuario.Activo).Select(e => e.Id).ToListAsync();
        var ya = await _context.AutorizacionesSalida.Where(a => a.SalidaId == id).Select(a => a.EstudianteId).ToListAsync();
        foreach (var e in alumnos.Except(ya)) _context.AutorizacionesSalida.Add(new AutorizacionSalida { SalidaId = id, EstudianteId = e });
        await _context.SaveChangesAsync();
        var apos = await _context.EstudiantesApoderados.AsNoTracking().Where(v => alumnos.Contains(v.EstudianteId) && v.Apoderado != null).Select(v => v.Apoderado!.UsuarioId).Distinct().ToListAsync();
        try
        {
            if (apos.Count > 0)
                await _notif.NotificarAsync(apos, "🚌 Salida pedagógica: ¿autorizas?", $"«{s.Titulo}» el {s.Fecha:dd-MM-yyyy} ({s.HoraSalida:hh\\:mm} a {s.HoraRegreso:hh\\:mm}) en {s.Lugar}. Responde en AUKA hasta el {s.PlazoRespuesta:dd-MM-yyyy}.", "/Salidas/Familia");
            await _notif.NotificarAsync(new[] { s.CreadaPorId }, "🚌 UTP aprobó tu salida pedagógica", $"«{s.Titulo}» ya les llegó a los apoderados/as.", "/Salidas/Ver/" + s.Id);
        }
        catch { /* el aviso nunca impide guardar */ }
        TempData["SuccessMessage"] = $"Salida aprobada. Les llegó a {apos.Count} apoderado/a(s) para que autoricen.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(int id, string? motivo)
    {
        var s = await _context.SalidasPedagogicas.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        if (s.CreadaPorId != UsuarioId() && !EsUtp) return RedirectToAction("AccesoDenegado", "Account");
        if (s.Estado == EstadoSalida.Cancelada) return RedirectToAction(nameof(Ver), new { id });
        motivo = Corta(motivo, 500);
        if (motivo == null) { TempData["Error"] = "Escribe por qué se cancela."; return RedirectToAction(nameof(Ver), new { id }); }
        var estabaAprobada = s.Estado == EstadoSalida.Aprobada;
        s.Estado = EstadoSalida.Cancelada; s.Observaciones = "Cancelada: " + motivo;
        await _context.SaveChangesAsync();
        if (estabaAprobada)
        {
            var est = await _context.AutorizacionesSalida.AsNoTracking().Where(a => a.SalidaId == id).Select(a => a.EstudianteId).ToListAsync();
            var apos = await _context.EstudiantesApoderados.AsNoTracking().Where(v => est.Contains(v.EstudianteId) && v.Apoderado != null).Select(v => v.Apoderado!.UsuarioId).Distinct().ToListAsync();
            try { if (apos.Count > 0) await _notif.NotificarAsync(apos, "🚌 Se canceló una salida pedagógica", $"«{s.Titulo}» del {s.Fecha:dd-MM-yyyy} se canceló: {motivo}", "/Salidas/Familia"); } catch { }
        }
        TempData["SuccessMessage"] = "Salida cancelada" + (estabaAprobada ? " y avisada a los apoderados/as." : ".");
        return RedirectToAction(nameof(Ver), new { id });
    }

    /// <summary>Recordatorio a quienes no han respondido (una vez al día).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Recordar(int id)
    {
        var s = await _context.SalidasPedagogicas.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        if (s.CreadaPorId != UsuarioId() && !EsUtp) return RedirectToAction("AccesoDenegado", "Account");
        if (s.Estado != EstadoSalida.Aprobada || s.PlazoRespuesta < AsistenciaController.Hoy) { TempData["Error"] = "El plazo para responder ya terminó."; return RedirectToAction(nameof(Ver), new { id }); }
        if (s.RecordatorioUtc != null && s.RecordatorioUtc > DateTime.UtcNow.AddHours(-20)) { TempData["Error"] = "Ya se envió un recordatorio hoy."; return RedirectToAction(nameof(Ver), new { id }); }
        var est = await _context.AutorizacionesSalida.AsNoTracking().Where(a => a.SalidaId == id && a.Respuesta == RespuestaSalida.Pendiente).Select(a => a.EstudianteId).ToListAsync();
        var apos = await _context.EstudiantesApoderados.AsNoTracking().Where(v => est.Contains(v.EstudianteId) && v.Apoderado != null).Select(v => v.Apoderado!.UsuarioId).Distinct().ToListAsync();
        s.RecordatorioUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        try { if (apos.Count > 0) await _notif.NotificarAsync(apos, "🚌 Falta tu respuesta: salida pedagógica", $"«{s.Titulo}» el {s.Fecha:dd-MM-yyyy}. Puedes responder hasta el {s.PlazoRespuesta:dd-MM-yyyy}.", "/Salidas/Familia"); } catch { }
        TempData["SuccessMessage"] = $"Recordatorio enviado a {apos.Count} apoderado/a(s).";
        return RedirectToAction(nameof(Ver), new { id });
    }

    /// <summary>Si la familia respondió en papel: el profesor/a marca la respuesta y sube la foto del papel firmado.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> Papel(int id, RespuestaSalida respuesta, IFormFile? papel)
    {
        var a = await _context.AutorizacionesSalida.FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();
        var s = await _context.SalidasPedagogicas.FirstAsync(x => x.Id == a.SalidaId);
        if (s.CreadaPorId != UsuarioId() && !EsUtp) return RedirectToAction("AccesoDenegado", "Account");
        if (s.Estado != EstadoSalida.Aprobada || s.Fecha < AsistenciaController.Hoy) { TempData["Error"] = "La salida ya no recibe respuestas."; return RedirectToAction(nameof(Ver), new { id = s.Id }); }
        if (respuesta == RespuestaSalida.Pendiente || !Enum.IsDefined(respuesta)) { TempData["Error"] = "Marca si autoriza o no."; return RedirectToAction(nameof(Ver), new { id = s.Id }); }
        if (papel == null) { TempData["Error"] = "Sube la foto o el PDF del papel firmado por el apoderado/a."; return RedirectToAction(nameof(Ver), new { id = s.Id }); }
        if (ArchivosAula.Problema(papel) is string p) { TempData["Error"] = p; return RedirectToAction(nameof(Ver), new { id = s.Id }); }
        a.PapelRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "salidas", papel);
        a.PapelNombre = ArchivosAula.NombreLimpio(papel.FileName);
        a.PapelSubidoPorId = UsuarioId();
        a.Respuesta = respuesta; a.RespondidoUtc = DateTime.UtcNow; a.RespondidoPorId = null; a.Comentario = "Respondió en papel";
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Respuesta en papel registrada.";
        return RedirectToAction(nameof(Ver), new { id = s.Id });
    }

    [HttpGet]
    public async Task<IActionResult> PapelArchivo(int id)
    {
        var a = await _context.AutorizacionesSalida.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (a?.PapelRuta == null || ArchivosAula.Ruta(_env, a.PapelRuta) is not string abs) return NotFound();
        var s = await _context.SalidasPedagogicas.AsNoTracking().FirstAsync(x => x.Id == a.SalidaId);
        if (!Acceso.EsPersonal(User) || !await PuedeVerAsync(s)) return RedirectToAction("AccesoDenegado", "Account");
        return PhysicalFile(abs, ArchivosAula.Tipo(a.PapelNombre ?? abs), a.PapelNombre);
    }

    /// <summary>Formulario impreso: datos de la salida y la lista de autorizaciones (respaldo para el colegio y para la fiscalización).</summary>
    [HttpGet]
    public async Task<IActionResult> Imprimir(int id)
    {
        var s = await _context.SalidasPedagogicas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        if (!Acceso.EsPersonal(User) || !await PuedeVerAsync(s)) return RedirectToAction("AccesoDenegado", "Account");
        var cursos = await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => c.SalidaId == id).Select(c => c.CursoId).ToListAsync();
        var nC = await NombresCursosAsync(cursos);
        ViewBag.Cursos = cursos.Select(c => nC.GetValueOrDefault(c, "")).OrderBy(x => x).ToList();
        ViewBag.Profesor = await NombreUsuarioAsync(s.CreadaPorId);
        ViewBag.Revisor = s.RevisadaPorId == null ? null : await NombreUsuarioAsync(s.RevisadaPorId.Value);
        ViewBag.Autorizaciones = await AutorizacionesAsync(id);
        ViewBag.Colegio = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == s.ColegioId);
        ViewBag.Director = await _context.Usuarios.AsNoTracking().Where(u => u.Activo && u.Rol == RolUsuario.Director).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();
        return View(s);
    }

    // ================================================================ Inspectoría: el día de la salida
    /// <summary>Registra la salida de cada curso (registro de salidas, circular de registros punto 7) solo con los autorizados.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarSalida(int id)
    {
        if (!EsInspector && !EsDireccion) return RedirectToAction("AccesoDenegado", "Account");
        var s = await _context.SalidasPedagogicas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        if (s.Estado != EstadoSalida.Aprobada || s.Fecha != AsistenciaController.Hoy) { TempData["Error"] = "Solo se registra el mismo día de una salida aprobada."; return RedirectToAction(nameof(Ver), new { id }); }
        var cursos = await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => c.SalidaId == id).Select(c => c.CursoId).ToListAsync();
        if (await _context.SalidasCurso.AnyAsync(x => x.Fecha == s.Fecha && cursos.Contains(x.CursoId) && x.Destino == s.Lugar))
        { TempData["Error"] = "Esta salida ya está registrada."; return RedirectToAction(nameof(Ver), new { id }); }
        var porCurso = await _context.AutorizacionesSalida.AsNoTracking().Where(a => a.SalidaId == id && a.Respuesta == RespuestaSalida.Autoriza)
            .Join(_context.Estudiantes, a => a.EstudianteId, e => e.Id, (a, e) => e.CursoId).GroupBy(c => c).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var profe = await NombreUsuarioAsync(s.CreadaPorId);
        var ahora = DateTime.Now.TimeOfDay;
        foreach (var c in porCurso.Where(p => p.N > 0))
            _context.SalidasCurso.Add(new SalidaCurso
            {
                CursoId = c.Key, Fecha = s.Fecha, HoraSalida = new TimeSpan(ahora.Hours, ahora.Minutes, 0), TotalAlumnos = c.N,
                ACargo = profe.Length > 150 ? profe[..150] : profe, Destino = s.Lugar, Observaciones = $"Salida pedagógica «{s.Titulo}» (solo alumnos/as autorizados)", RegistradoPorId = UsuarioId()
            });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = porCurso.Count == 0 ? "Nadie tiene autorización: no sale ningún alumno/a." : "Salida registrada en inspectoría. Al volver, marca el regreso en Retiros.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    // ================================================================ Apoderado/a
    public sealed record FilaFamilia(AutorizacionSalida A, SalidaPedagogica S, string Alumno, string Profesor);

    private async Task<List<int>> MisPupilosAsync()
    {
        var yo = UsuarioId();
        return await _context.EstudiantesApoderados.AsNoTracking().Where(v => v.Apoderado != null && v.Apoderado.UsuarioId == yo).Select(v => v.EstudianteId).Distinct().ToListAsync();
    }

    [Authorize(Roles = "Apoderado")]
    [HttpGet]
    public async Task<IActionResult> Familia()
    {
        var hijos = await MisPupilosAsync();
        var desde = AsistenciaController.Hoy.AddDays(-60);
        var l = await _context.AutorizacionesSalida.AsNoTracking().Where(a => hijos.Contains(a.EstudianteId))
            .Join(_context.SalidasPedagogicas.Where(s => s.Estado == EstadoSalida.Aprobada || s.Estado == EstadoSalida.Cancelada), a => a.SalidaId, s => s.Id, (a, s) => new { a, s })
            .Where(x => x.s.Fecha >= desde).OrderBy(x => x.s.Fecha).ToListAsync();
        var nE = await _context.Estudiantes.AsNoTracking().Where(e => hijos.Contains(e.Id) && e.Usuario != null).Select(e => new { e.Id, N = e.Usuario!.Nombre + " " + e.Usuario.Apellido }).ToDictionaryAsync(e => e.Id, e => e.N);
        var profes = l.Select(x => x.s.CreadaPorId).Distinct().ToList();
        var nP = await _context.Usuarios.AsNoTracking().Where(u => profes.Contains(u.Id)).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToDictionaryAsync(u => u.Id, u => u.N);
        return View(l.Select(x => new FilaFamilia(x.a, x.s, nE.GetValueOrDefault(x.a.EstudianteId, "—"), nP.GetValueOrDefault(x.s.CreadaPorId, "—"))).ToList());
    }

    [Authorize(Roles = "Apoderado")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Responder(int id, RespuestaSalida respuesta, string? comentario)
    {
        var hijos = await MisPupilosAsync();
        var a = await _context.AutorizacionesSalida.FirstOrDefaultAsync(x => x.Id == id && hijos.Contains(x.EstudianteId));
        if (a == null) return NotFound();
        var s = await _context.SalidasPedagogicas.AsNoTracking().FirstAsync(x => x.Id == a.SalidaId);
        if (s.Estado != EstadoSalida.Aprobada || s.PlazoRespuesta < AsistenciaController.Hoy) { TempData["Error"] = "El plazo para responder ya terminó. Si necesitas cambiar tu respuesta, habla con el profesor/a."; return RedirectToAction(nameof(Familia)); }
        if (respuesta is not (RespuestaSalida.Autoriza or RespuestaSalida.NoAutoriza)) { TempData["Error"] = "Elige si autorizas o no."; return RedirectToAction(nameof(Familia)); }
        a.Respuesta = respuesta; a.RespondidoPorId = UsuarioId(); a.RespondidoUtc = DateTime.UtcNow; a.Comentario = Corta(comentario, 500);
        a.PapelRuta = null; a.PapelNombre = null; a.PapelSubidoPorId = null;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = respuesta == RespuestaSalida.Autoriza ? "✅ Autorización registrada. Gracias." : "Respuesta registrada: no autorizas. Tu pupilo/a se queda en el colegio con una actividad.";
        return RedirectToAction(nameof(Familia));
    }

    /// <summary>Cuántas salidas esperan la respuesta de este apoderado/a (para su inicio).</summary>
    public static async Task<int> PendientesFamiliaAsync(ApplicationDbContext db, int usuarioId)
    {
        var hoy = AsistenciaController.Hoy;
        var hijos = db.EstudiantesApoderados.Where(v => v.Apoderado != null && v.Apoderado.UsuarioId == usuarioId).Select(v => v.EstudianteId);
        return await db.AutorizacionesSalida.Where(a => hijos.Contains(a.EstudianteId) && a.Respuesta == RespuestaSalida.Pendiente)
            .Join(db.SalidasPedagogicas, a => a.SalidaId, s => s.Id, (a, s) => s).CountAsync(s => s.Estado == EstadoSalida.Aprobada && s.PlazoRespuesta >= hoy);
    }
}
