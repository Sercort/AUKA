using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Inspectoría: registro de atrasos en la entrada, en la mañana. Después de la hora de cierre el registro del día queda
/// solo para mirar. Lo registrado llega solo a la lista de cada clase (atrasado si llegó durante la clase,
/// ausente por atraso si llegó después) y a la ficha del alumno/a. Inspectoría no ve ni corrige la asistencia de las clases.
/// </summary>
[Authorize(Roles = "Inspector,UTP,SuperAdmin,Director")]
public class InspectoriaController : Controller
{
    private readonly ApplicationDbContext _context;
    public InspectoriaController(ApplicationDbContext context) => _context = context;

    /// <summary>Hasta esta hora se registran atrasos de llegada (después el registro de la mañana se cierra).</summary>
    public static readonly TimeSpan HoraCierre = new(13, 0, 0);
    public static readonly string[] Motivos = { "Locomoción / tráfico", "Se quedó dormido/a", "Hora médica", "Trámite familiar", "Sin justificar" };

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }

    public sealed record PanelVm(string Nombre, bool EsGeneral, int Atrasos, int Retiros, int Avisos, int SalidasCurso, int SolicitudesPendientes,
        int MisSolicitudesPendientes, List<(int Id, string Titulo, DateOnly Fecha, TimeSpan Hora, string Lugar, string Cursos, int Autorizan)> Salidas,
        List<(string Alumno, string Hora, string Motivo)> CitacionesHoy, bool Mochilas);

    /// <summary>Inicio de inspectoría: lo del día (atrasos, retiros, salidas) y los accesos a su trabajo.</summary>
    [HttpGet]
    public async Task<IActionResult> Panel()
    {
        if (!User.IsInRole("Inspector")) return RedirectToAction("Index", "Home");
        var yo = UsuarioId();
        var hoy = AsistenciaController.Hoy;
        var f = AsistenciaController.DiaUtc(hoy);
        var esGeneral = await Acceso.EsInspectorGeneralAsync(_context, User);
        var nombre = await _context.Usuarios.AsNoTracking().Where(u => u.Id == yo).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync() ?? "";
        var desde = f.AddHours(-16);
        var retiros = (await _context.RetirosEstudiante.AsNoTracking().Where(r => r.FechaUtc >= desde).Select(r => r.FechaUtc).ToListAsync())
            .Count(r => DateOnly.FromDateTime(HoraChile.ALocal(r)) == hoy);
        var proximas = await _context.SalidasPedagogicas.AsNoTracking().Where(s => s.Estado == EstadoSalida.Aprobada && s.Fecha >= hoy && s.Fecha <= hoy.AddDays(7))
            .OrderBy(s => s.Fecha).ThenBy(s => s.HoraSalida).Take(10).ToListAsync();
        var ids = proximas.Select(s => s.Id).ToList();
        var sc = await _context.SalidasPedagogicasCursos.AsNoTracking().Where(c => ids.Contains(c.SalidaId)).ToListAsync();
        var cIds = sc.Select(c => c.CursoId).Distinct().ToList();
        var nC = (await _context.Cursos.AsNoTracking().Where(c => cIds.Contains(c.Id)).Select(c => new { c.Id, c.Nombre, c.Letra }).ToListAsync()).ToDictionary(c => c.Id, c => (c.Nombre + " " + c.Letra).Trim());
        var aut = await _context.AutorizacionesSalida.AsNoTracking().Where(a => ids.Contains(a.SalidaId) && a.Respuesta == RespuestaSalida.Autoriza).GroupBy(a => a.SalidaId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var citHoy = new List<(string, string, string)>();
        if (esGeneral)
        {
            var c = await _context.Citaciones.AsNoTracking().Where(x => x.Fecha == hoy && x.Estado != EstadoCitacion.Cancelada).OrderBy(x => x.Hora)
                .Select(x => new { x.Hora, x.Motivo, N = _context.Estudiantes.Where(e => e.Id == x.EstudianteId).Select(e => e.Usuario!.Nombre + " " + e.Usuario.Apellido).FirstOrDefault() }).ToListAsync();
            citHoy = c.Select(x => (x.N ?? "—", x.Hora?.ToString("HH:mm") ?? "", x.Motivo)).ToList();
        }
        var vm = new PanelVm(nombre, esGeneral,
            await _context.AtrasosLlegada.AsNoTracking().CountAsync(a => a.Fecha == f), retiros,
            await _context.AvisosRetiro.AsNoTracking().CountAsync(a => a.Fecha == hoy && !a.Anulado),
            await _context.SalidasCurso.AsNoTracking().CountAsync(s => s.Fecha == hoy),
            esGeneral ? await _context.SolicitudesCitacion.AsNoTracking().CountAsync(s => s.AtendidaUtc == null) : 0,
            esGeneral ? 0 : await _context.SolicitudesCitacion.AsNoTracking().CountAsync(s => s.SolicitadaPorId == yo && s.AtendidaUtc == null),
            proximas.Select(s => (s.Id, s.Titulo, s.Fecha, s.HoraSalida, s.Lugar, string.Join(", ", sc.Where(c => c.SalidaId == s.Id).Select(c => nC.GetValueOrDefault(c.CursoId, ""))),
                aut.FirstOrDefault(a => a.Key == s.Id)?.N ?? 0)).ToList(),
            citHoy,
            await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.RevisionMochilasActiva).FirstOrDefaultAsync());
        return View(vm);
    }

    public sealed record FilaAtraso(int Id, int EstudianteId, string Nombre, string Curso, TimeSpan Hora, string Motivo, bool Justificado, int DiasMes);

    [HttpGet]
    public async Task<IActionResult> Atrasos(DateOnly? fecha)
    {
        var colegioId = ColegioId();
        var dia = fecha ?? AsistenciaController.Hoy;
        var f = AsistenciaController.DiaUtc(dia);
        var hoy = await _context.AtrasosLlegada.AsNoTracking().Include(a => a.Estudiante).ThenInclude(e => e!.Usuario).Include(a => a.Estudiante).ThenInclude(e => e!.Curso)
            .Where(a => a.Fecha == f).OrderByDescending(a => a.Hora).ToListAsync();
        var inicioMes = AsistenciaController.DiaUtc(new DateOnly(dia.Year, dia.Month, 1));
        var ids = hoy.Select(a => a.EstudianteId).ToList();
        var mes = (await _context.AtrasosLlegada.AsNoTracking().Where(a => ids.Contains(a.EstudianteId) && a.Fecha >= inicioMes).Select(a => new { a.EstudianteId, a.Fecha }).ToListAsync())
            .GroupBy(x => x.EstudianteId).ToDictionary(g => g.Key, g => g.Select(x => x.Fecha).Distinct().Count());
        ViewBag.Fecha = dia;
        ViewBag.Abierto = dia == AsistenciaController.Hoy && DateTime.Now.TimeOfDay < HoraCierre;
        ViewBag.Alumnos = await _context.Estudiantes.AsNoTracking()
            .Where(e => e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == dia.Year)
            .OrderBy(e => e.Usuario!.Apellido).Select(e => new OpcionVm(e.Id, e.Usuario!.Apellido + ", " + e.Usuario.Nombre + " · " + e.Curso!.Nombre + " " + e.Curso.Letra + " · " + e.Usuario.Rut))
            .ToListAsync();
        return View(hoy.Select(a => new FilaAtraso(a.Id, a.EstudianteId, $"{a.Estudiante?.Usuario?.Apellido}, {a.Estudiante?.Usuario?.Nombre}",
            $"{a.Estudiante?.Curso?.Nombre} {a.Estudiante?.Curso?.Letra}".Trim(), a.Hora, a.Motivo, a.Justificado, mes.GetValueOrDefault(a.EstudianteId))).ToList());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar(string? alumno, TimeSpan? hora, string? motivo, bool justificado = false)
    {
        if (DateTime.Now.TimeOfDay >= HoraCierre && !User.IsInRole("UTP"))
        {
            TempData["Error"] = $"El registro de atrasos de la mañana se cerró a las {HoraCierre:hh\\:mm}.";
            return RedirectToAction(nameof(Atrasos));
        }
        // El alumno/a viene como "Apellido, Nombre · Curso · RUT" (lista de sugerencias) o solo su RUT
        var rutTxt = (alumno ?? "").Split('·').Last().Trim();
        if (!Rut.TryValidar(rutTxt, out var rut, out _)) { TempData["Error"] = "Elige al alumno/a de la lista (o escribe su RUT)."; return RedirectToAction(nameof(Atrasos)); }
        var est = (await _context.Estudiantes.Include(e => e.Usuario).Include(e => e.Curso)
                .Where(e => e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == DateTime.Now.Year).ToListAsync())
            .FirstOrDefault(e => Rut.Normalizar(e.Usuario!.Rut) == rut);
        if (est == null) { TempData["Error"] = "No hay alumno/a con ese RUT este año."; return RedirectToAction(nameof(Atrasos)); }
        var dia = AsistenciaController.DiaUtc(AsistenciaController.Hoy);
        if (await _context.AtrasosLlegada.AnyAsync(a => a.EstudianteId == est.Id && a.Fecha == dia))
        {
            TempData["Error"] = $"{est.Usuario!.Nombre} {est.Usuario.Apellido} ya tiene su atraso registrado hoy.";
            return RedirectToAction(nameof(Atrasos));
        }
        motivo = string.IsNullOrWhiteSpace(motivo) ? "Sin justificar" : motivo.Trim()[..Math.Min(motivo.Trim().Length, 200)];
        var h = hora ?? new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0);
        _context.AtrasosLlegada.Add(new AtrasoLlegada { ColegioId = ColegioId(), EstudianteId = est.Id, Fecha = dia, Hora = h, Motivo = motivo, Justificado = justificado, RegistradoPorId = UsuarioId() });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"🚪 Atraso de {est.Usuario!.Nombre} {est.Usuario.Apellido} ({est.Curso!.Nombre} {est.Curso.Letra}) registrado a las {h:hh\\:mm}. Ya aparece en la lista de su clase.";
        return RedirectToAction(nameof(Atrasos));
    }

    // ================================================================ Retiros durante la jornada
    // Retiran sin aviso: titular, suplente y personas autorizadas (máx. 3). Otra persona solo con aviso del titular en AUKA
    // (con RUT), si el colegio lo permite. Sin aviso, el alumno/a no se entrega. Inspectoría verifica el carnet y registra.
    public static readonly string[] MotivosRetiro = { "Hora médica o dental", "Se sintió mal", "Trámite o asunto familiar", "Otro" };

    public sealed record Persona(string Clave, string Nombre, string Rut, string Calidad, string? Detalle);
    public sealed record FilaRetiro(int Id, int EstudianteId, string Alumno, string Curso, DateTime Hora, string RetiradoPor, string Calidad, string Motivo, string? Detalle, TimeSpan? Regreso = null);

    [HttpGet]
    public async Task<IActionResult> Retiros(string? alumno)
    {
        var hoy = AsistenciaController.Hoy;
        var desde = AsistenciaController.DiaUtc(hoy).AddHours(-16);   // 00:00 hora de Chile, aprox. (se filtra abajo por día local)
        var deHoy = (await _context.RetirosEstudiante.AsNoTracking().Where(r => r.FechaUtc >= desde).OrderByDescending(r => r.FechaUtc).ToListAsync())
            .Where(r => DateOnly.FromDateTime(r.FechaUtc.ToLocalTime()) == hoy).ToList();
        var hace30 = DateTime.UtcNow.AddDays(-30);
        var frecuentes = (await _context.RetirosEstudiante.AsNoTracking().Where(r => r.FechaUtc >= hace30).Select(r => r.EstudianteId).ToListAsync())
            .GroupBy(x => x).Where(g => g.Count() >= 3).ToDictionary(g => g.Key, g => g.Count());
        var avisos = await _context.AvisosRetiro.AsNoTracking().Where(a => a.Fecha == hoy && !a.Anulado).ToListAsync();
        var ids = deHoy.Select(r => r.EstudianteId).Concat(frecuentes.Keys).Concat(avisos.Select(a => a.EstudianteId)).Distinct().ToList();
        var info = await _context.Estudiantes.AsNoTracking().Where(e => ids.Contains(e.Id) && e.Usuario != null)
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, C = e.Curso != null ? e.Curso.Nombre + " " + e.Curso.Letra : "" })
            .ToDictionaryAsync(e => e.Id, e => (e.N, e.C));
        ViewBag.Frecuentes = frecuentes.OrderByDescending(f => f.Value).Select(f => (Id: f.Key, Nombre: info.GetValueOrDefault(f.Key).N ?? "—", Curso: info.GetValueOrDefault(f.Key).C ?? "", Veces: f.Value)).ToList();
        ViewBag.Avisos = avisos.Select(a => (Aviso: a, Alumno: info.GetValueOrDefault(a.EstudianteId).N ?? "—", Curso: info.GetValueOrDefault(a.EstudianteId).C ?? "")).ToList();
        ViewBag.Alumnos = await _context.Estudiantes.AsNoTracking()
            .Where(e => e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == hoy.Year)
            .OrderBy(e => e.Usuario!.Apellido).Select(e => new OpcionVm(e.Id, e.Usuario!.Apellido + ", " + e.Usuario.Nombre + " · " + e.Curso!.Nombre + " " + e.Curso.Letra + " · " + e.Usuario.Rut))
            .ToListAsync();
        ViewBag.Permite = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.PermiteAvisoRetiroTercero).FirstOrDefaultAsync();
        ViewBag.PuedeConfigurar = User.IsInRole("SuperAdmin") || User.IsInRole("Director");
        // Salidas de cursos completos (salidas pedagógicas o actividades) — circular de registros, punto 7
        var salidas = await _context.SalidasCurso.AsNoTracking().Where(s => s.Fecha == hoy).OrderBy(s => s.HoraSalida).ToListAsync();
        var cursosHoy = await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == hoy.Year && c.Nombre != "Pacientes").Select(c => new { c.Id, c.Nombre, c.Letra }).ToListAsync();
        ViewBag.Cursos = cursosHoy.OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).Select(c => new OpcionVm(c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList();
        ViewBag.SalidasPed = await _context.SalidasPedagogicas.AsNoTracking().Where(s => s.Estado == EstadoSalida.Aprobada && s.Fecha == hoy)
            .OrderBy(s => s.HoraSalida).Select(s => new OpcionVm(s.Id, s.HoraSalida.Hours.ToString("00") + ":" + s.HoraSalida.Minutes.ToString("00") + " · " + s.Titulo + " · " + s.Lugar)).ToListAsync();
        ViewBag.Salidas = salidas.Select(s => (S: s, Curso: cursosHoy.Where(c => c.Id == s.CursoId).Select(c => (c.Nombre + " " + c.Letra).Trim()).FirstOrDefault() ?? "")).ToList();

        // Alumno/a elegido: quién puede retirarlo hoy
        if (!string.IsNullOrWhiteSpace(alumno))
        {
            var est = await BuscarAlumnoAsync(alumno);
            if (est == null) TempData["Error"] = "Elige al alumno/a de la lista (o escribe su RUT).";
            else
            {
                ViewBag.Elegido = est;
                ViewBag.Personas = await PersonasAsync(est.Id, hoy);
            }
        }
        return View(deHoy.Select(r => new FilaRetiro(r.Id, r.EstudianteId, info.GetValueOrDefault(r.EstudianteId).N ?? "—", info.GetValueOrDefault(r.EstudianteId).C ?? "",
            r.FechaUtc.ToLocalTime(), r.RetiradoPor, r.Calidad, r.Motivo, r.Detalle, r.HoraRegreso)).ToList());
    }

    private async Task<Estudiante?> BuscarAlumnoAsync(string alumno)
    {
        var rutTxt = alumno.Split('·').Last().Trim();
        if (!Rut.TryValidar(rutTxt, out var rut, out _)) return null;
        return (await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso)
                .Where(e => e.Usuario != null && e.Usuario.Activo && e.Curso != null && e.Curso.AnioAcademico == DateTime.Now.Year).ToListAsync())
            .FirstOrDefault(e => Rut.Normalizar(e.Usuario!.Rut) == rut);
    }

    /// <summary>Personas que pueden retirar hoy: titular, suplente, autorizados y quien tenga aviso del titular para hoy.</summary>
    private async Task<List<Persona>> PersonasAsync(int estudianteId, DateOnly dia)
    {
        var lista = new List<Persona>();
        var vinculos = await _context.EstudiantesApoderados.AsNoTracking().Include(v => v.Apoderado).ThenInclude(a => a!.Usuario)
            .Where(v => v.EstudianteId == estudianteId && (v.EsSostenedorPrincipal || v.EsSuplente)).ToListAsync();
        foreach (var v in vinculos.Where(v => v.Apoderado?.Usuario != null).OrderByDescending(v => v.EsSostenedorPrincipal))
            lista.Add(new($"V:{v.Id}", $"{v.Apoderado!.Usuario!.Nombre} {v.Apoderado.Usuario.Apellido}", v.Apoderado.Usuario.Rut, v.EsSostenedorPrincipal ? "Titular" : "Suplente", v.Parentesco));
        foreach (var a in await _context.AutorizadosRetiro.AsNoTracking().Where(a => a.EstudianteId == estudianteId && a.Activo).OrderBy(a => a.CreadoUtc).ToListAsync())
            lista.Add(new($"A:{a.Id}", a.Nombre, a.Rut, "Autorizado/a", a.Parentesco));
        foreach (var a in await _context.AvisosRetiro.AsNoTracking().Where(a => a.EstudianteId == estudianteId && a.Fecha == dia && !a.Anulado).ToListAsync())
            lista.Add(new($"R:{a.Id}", a.Nombre, a.Rut, "Aviso del titular", a.Parentesco + (a.Motivo != null ? " · " + a.Motivo : "")));
        return lista;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarRetiro(int estudianteId, string? persona, TimeSpan? hora, string? motivo, string? detalle)
    {
        var hoy = AsistenciaController.Hoy;
        var est = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso).FirstOrDefaultAsync(e => e.Id == estudianteId);
        if (est?.Usuario == null) return NotFound();
        var volver = $"{est.Usuario.Apellido}, {est.Usuario.Nombre} · {est.Curso?.Nombre} {est.Curso?.Letra} · {est.Usuario.Rut}";
        var p = (await PersonasAsync(estudianteId, hoy)).FirstOrDefault(x => x.Clave == persona);
        if (p == null)
        {
            TempData["Error"] = "✋ Elige a una persona de la lista. Si quien viene no está en la lista ni tiene aviso del titular para hoy, el alumno/a no se entrega.";
            return RedirectToAction(nameof(Retiros), new { alumno = volver });
        }
        var h = hora ?? new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0);
        var local = hoy.ToDateTime(TimeOnly.FromTimeSpan(h));
        var r = new RetiroEstudiante
        {
            ColegioId = est.ColegioId, EstudianteId = est.Id, FechaUtc = DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime(),
            RetiradoPor = p.Nombre, Rut = p.Rut, Calidad = p.Calidad, Motivo = MotivosRetiro.Contains(motivo) ? motivo! : "Otro",
            Detalle = string.IsNullOrWhiteSpace(detalle) ? null : detalle.Trim()[..Math.Min(detalle.Trim().Length, 300)],
            AvisoRetiroId = p.Clave.StartsWith("R:") ? int.Parse(p.Clave[2..]) : null, RegistradoPorId = UsuarioId()
        };
        _context.RetirosEstudiante.Add(r);

        // Avisos: apoderados/as del alumno/a y profesor/a jefe (para que sepa por qué no está en las clases que siguen)
        var texto = $"{est.Usuario.Nombre} {est.Usuario.Apellido} fue retirado/a del colegio hoy a las {h:hh\\:mm} por {p.Nombre} ({p.Calidad.ToLower()}). Motivo: {r.Motivo}.";
        var destinos = await _context.EstudiantesApoderados.AsNoTracking().Where(v => v.EstudianteId == est.Id && v.Apoderado != null).Select(v => v.Apoderado!.UsuarioId).ToListAsync();
        foreach (var id in destinos.Distinct())
            _context.Notificaciones.Add(new Notificacion { ColegioId = est.ColegioId, UsuarioId = id, Titulo = "🚸 Retiro registrado", Mensaje = texto, Enlace = "/Familia?hijo=" + est.Id, CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        if (est.Curso?.ProfesorJefeId is int jefe)
            _context.Notificaciones.Add(new Notificacion { ColegioId = est.ColegioId, UsuarioId = jefe, Titulo = "🚸 Retiro de un alumno/a de tu jefatura", Mensaje = texto, Enlace = "/Libro/Retiros?cursoId=" + est.CursoId, CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"🚸 Retiro de {est.Usuario.Nombre} {est.Usuario.Apellido} registrado a las {h:hh\\:mm}. Se avisó a su familia y a su profesor/a jefe.";
        return RedirectToAction(nameof(Retiros));
    }

    /// <summary>El alumno/a volvió el mismo día: hora de regreso (circular de registros, punto 7).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Regreso(int id, TimeSpan? hora)
    {
        var r = await _context.RetirosEstudiante.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        r.HoraRegreso = hora ?? new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Regreso registrado a las {r.HoraRegreso:hh\\:mm}.";
        return RedirectToAction(nameof(Retiros));
    }

    /// <summary>Salida de un curso completo: curso, total de alumnos/as fuera y adulto a cargo (circular de registros, punto 7).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SalidaCurso(int cursoId, int total, string? aCargo, string? destino, TimeSpan? hora, string? observaciones)
    {
        var curso = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cursoId);
        aCargo = (aCargo ?? "").Trim(); destino = (destino ?? "").Trim();
        if (curso == null || total <= 0 || aCargo.Length == 0 || destino.Length == 0)
        { TempData["Error"] = "Para la salida de un curso indica el curso, cuántos alumnos/as salen, quién va a cargo y adónde."; return RedirectToAction(nameof(Retiros)); }
        _context.SalidasCurso.Add(new SalidaCurso
        {
            CursoId = cursoId, Fecha = AsistenciaController.Hoy, HoraSalida = hora ?? new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0), TotalAlumnos = Math.Min(total, 200),
            ACargo = aCargo.Length > 150 ? aCargo[..150] : aCargo, Destino = destino.Length > 200 ? destino[..200] : destino,
            Observaciones = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim()[..Math.Min(observaciones.Trim().Length, 500)], RegistradoPorId = UsuarioId()
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Salida del curso registrada.";
        return RedirectToAction(nameof(Retiros));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegresoCurso(int id, TimeSpan? hora)
    {
        var s = await _context.SalidasCurso.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        s.HoraRegreso = hora ?? new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Retiros));
    }

    /// <summary>Dirección decide si el titular puede avisar que retira otra persona.</summary>
    [Authorize(Roles = "SuperAdmin,Director")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfigRetiro(bool permite)
    {
        var col = await _context.Colegios.FirstOrDefaultAsync(c => c.Id == ColegioId());
        if (col != null)
        {
            col.PermiteAvisoRetiroTercero = permite;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = permite ? "Listo: el titular puede avisar desde AUKA que retira otra persona." : "Listo: solo retiran el titular, el suplente y los autorizados.";
        }
        return RedirectToAction(nameof(Retiros));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Quitar(int id)
    {
        var a = await _context.AtrasosLlegada.FirstOrDefaultAsync(x => x.Id == id);
        if (a != null && (a.Fecha == AsistenciaController.DiaUtc(AsistenciaController.Hoy) || User.IsInRole("UTP")))
        {
            _context.AtrasosLlegada.Remove(a);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Registro quitado.";
        }
        return RedirectToAction(nameof(Atrasos));
    }
}
