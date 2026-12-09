// Auka.Web/Controllers/FamiliaController.cs
// Inicio del apoderado/a (Plan Premium): vista "Todos mis pupilos" y detalle de un pupilo.
// Solo LEE datos que ya existen (asistencia, notas, anotaciones, citaciones, horario, evaluaciones). No crea ni borra nada.
using System.Globalization;
using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

public class FamiliaHijoVm
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Corto { get; set; } = "";
    public string Inicial { get; set; } = "";
    public string Color { get; set; } = "#2459b0";
    public string Curso { get; set; } = "";
    public int CursoId { get; set; }
    public string ProfesorJefe { get; set; } = "";
    public decimal? Asistencia { get; set; }          // % del año; null = aún no hay registros
    public decimal? Promedio { get; set; }            // promedio general del año
    public int AsignaturasRojas { get; set; }         // asignaturas con promedio bajo 4,0
    public int Positivas { get; set; }                // anotaciones del mes
    public int Negativas { get; set; }
    public int CitacionesPendientes { get; set; }
    public bool AccesoPropio { get; set; } = true;
    // Prekínder o kínder: sin notas ni "pasa de curso"; tiene observaciones e informe al hogar
    public bool Parvulo { get; set; }
}

public record FamiliaFilaVm(int HijoId, string Titulo, string Detalle, bool PuedeResponder, string? Enlace = null);
public record FamiliaEventoVm(int HijoId, DateTime Fecha, string Titulo);
public record FamiliaClaseVm(string Hora, string Asignatura, string Profesor, string Sala, string Estado);
public record FamiliaNotaVm(string Asignatura, string Notas, decimal Promedio);

public class FamiliaVm
{
    public string NombreApoderado { get; set; } = "";
    public List<FamiliaHijoVm> Hijos { get; set; } = new();
    public FamiliaHijoVm? Seleccionado { get; set; }        // null = vista "Todos"
    public List<FamiliaFilaVm> Pendientes { get; set; } = new();
    public List<FamiliaFilaVm> Alertas { get; set; } = new();
    public List<FamiliaEventoVm> Proximos { get; set; } = new();
    public List<FamiliaClaseVm> HorarioHoy { get; set; } = new();
    public List<FamiliaNotaVm> Notas { get; set; } = new();
    public bool PuedeIrAlPortafolio { get; set; }
    public bool EsPremium { get; set; } = true;             // false = Plan Psicosocial: sin notas, horario ni evaluaciones           // el portal de citaciones existe si el colegio tiene el módulo psicosocial
    public FamiliaHijoVm Hijo(int id) => Hijos.First(h => h.Id == id);
}

[Authorize(Roles = "Apoderado")]
public class FamiliaController : Controller
{
    // Regla de promoción (Decreto 67): con 85% o más pasa de curso; con menos, repite.
    public const decimal MinimoAsistencia = 85m;
    private static readonly string[] Colores = { "#6c5ce7", "#c2580a", "#0c6f7a", "#2459b0", "#b03a37" };

    private readonly ApplicationDbContext _context;
    public FamiliaController(ApplicationDbContext context) => _context = context;

    private int UsuarioActualId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

    // GET: /Familia            -> vista "Todos"
    // GET: /Familia?hijo=12    -> detalle de un pupilo
    [HttpGet]
    public async Task<IActionResult> Index(int? hijo)
    {
        var uid = UsuarioActualId();
        var hoy = AsistenciaController.Hoy;
        var anio = hoy.Year;
        var iniAnio = AsistenciaController.DiaUtc(new DateOnly(anio, 1, 1));
        var iniMes = AsistenciaController.DiaUtc(new DateOnly(anio, hoy.Month, 1));
        var hoyUtc = AsistenciaController.DiaUtc(hoy);
        var hace7 = hoyUtc.AddDays(-7);

        // 1) Mis pupilos (el filtro por colegio ya lo aplica el DbContext)
        var ests = await _context.Estudiantes.AsNoTracking()
            .Include(e => e.Usuario).Include(e => e.Curso).ThenInclude(c => c!.ProfesorJefe)
            .Where(e => e.Apoderados.Any(x => x.Apoderado != null && x.Apoderado.UsuarioId == uid))
            .ToListAsync();
        ests = ests.Where(e => e.Usuario != null).GroupBy(e => e.Id).Select(g => g.First())
            .OrderBy(e => e.Usuario!.Nombre).ToList();

        var yo = await _context.Usuarios.AsNoTracking().Where(u => u.Id == uid).Select(u => u.Nombre).FirstOrDefaultAsync();
        var vm = new FamiliaVm
        {
            NombreApoderado = yo ?? "",
            PuedeIrAlPortafolio = User.FindFirst("PlanPsicosocial")?.Value == "true",
            EsPremium = User.FindFirst("PlanPremium")?.Value != "false"
        };
        if (ests.Count == 0) return View(vm);

        var ids = ests.Select(e => e.Id).ToList();
        var cursoIds = ests.Select(e => e.CursoId).Distinct().ToList();

        // 2) Números del año y del mes, en pocas consultas
        // Asistencia por día (igual que el Decreto 67 y "Cómo va el año"): un día cuenta presente si estuvo en alguna clase
        var asis = (await _context.Asistencias.AsNoTracking()
                .Where(a => ids.Contains(a.EstudianteId) && a.Fecha >= iniAnio)
                .Select(a => new { a.EstudianteId, a.Fecha, a.Estado }).ToListAsync())
            .GroupBy(a => a.EstudianteId)
            .ToDictionary(g => g.Key, g =>
            {
                var dias = g.GroupBy(x => x.Fecha.Date).ToList();
                return (P: dias.Count(d => d.Any(x => x.Estado == EstadoAsistencia.Presente || x.Estado == EstadoAsistencia.Atrasado)), T: dias.Count);
            });

        var notas = await _context.Calificaciones.AsNoTracking().Include(c => c.Asignatura)
            .Where(c => ids.Contains(c.EstudianteId) && c.Fecha >= iniAnio)
            .Select(c => new { c.EstudianteId, Ramo = c.Asignatura != null ? c.Asignatura.Nombre : "Asignatura", c.Nota, c.Fecha })
            .ToListAsync();

        var anot = await _context.Anotaciones.AsNoTracking()
            .Where(a => ids.Contains(a.EstudianteId) && a.Fecha >= iniAnio)
            .Select(a => new { a.EstudianteId, a.Tipo, a.Fecha, a.Detalle })
            .ToListAsync();

        var citas = await _context.Citaciones.AsNoTracking()
            .Where(c => ids.Contains(c.EstudianteId) && c.Fecha >= hoy
                        && (c.Estado == EstadoCitacion.Pendiente || c.Estado == EstadoCitacion.OtraFecha))
            .OrderBy(c => c.Fecha).ThenBy(c => c.Hora)
            .ToListAsync();

        // 3) Tarjeta de cada pupilo (cada uno con su color e inicial: nunca se mezclan los números)
        for (var i = 0; i < ests.Count; i++)
        {
            var e = ests[i];
            var (p, t) = asis.GetValueOrDefault(e.Id);
            var porRamo = notas.Where(n => n.EstudianteId == e.Id).GroupBy(n => n.Ramo)
                .Select(g => Math.Round(g.Average(x => x.Nota), 1, MidpointRounding.AwayFromZero)).ToList();
            var visibles = citas.Where(c => c.EstudianteId == e.Id && Citaciones.LaVe(c, true, false, e.AccesoPropio)).ToList();

            vm.Hijos.Add(new FamiliaHijoVm
            {
                Id = e.Id,
                Nombre = $"{e.Usuario!.Nombre} {e.Usuario.Apellido}".Trim(),
                Corto = e.Usuario.Nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? e.Usuario.Nombre,
                Inicial = string.IsNullOrEmpty(e.Usuario.Nombre) ? "?" : e.Usuario.Nombre[..1].ToUpperInvariant(),
                Color = Colores[i % Colores.Length],
                Curso = e.Curso == null ? "" : $"{e.Curso.Nombre} {e.Curso.Letra}".Trim(),
                CursoId = e.CursoId,
                ProfesorJefe = e.Curso?.ProfesorJefe == null ? "" : $"{e.Curso.ProfesorJefe.Nombre} {e.Curso.ProfesorJefe.Apellido}".Trim(),
                Asistencia = t == 0 ? null : Promocion.Pct(p, t),
                Promedio = porRamo.Count == 0 ? null : Math.Round(porRamo.Average(), 1, MidpointRounding.AwayFromZero),
                AsignaturasRojas = porRamo.Count(x => x < 4.0m),
                Positivas = anot.Count(a => a.EstudianteId == e.Id && a.Fecha >= iniMes && a.Tipo == TipoAnotacion.Positiva),
                Negativas = anot.Count(a => a.EstudianteId == e.Id && a.Fecha >= iniMes && a.Tipo == TipoAnotacion.Negativa),
                CitacionesPendientes = visibles.Count(c => Citaciones.PuedeResponder(c, true, false, e.AccesoPropio)),
                AccesoPropio = e.AccesoPropio,
                Parvulo = Auka.Web.Services.PautaParvulos.EsParvulo(e.Curso?.Nombre)
            });

            // Por responder: citaciones que le tocan al apoderado/a
            foreach (var c in visibles.Where(c => Citaciones.PuedeResponder(c, true, false, e.AccesoPropio)))
                vm.Pendientes.Add(new FamiliaFilaVm(e.Id, (c.Origen == "Colegio" ? "Citación del colegio (obligatoria): " : "Citación: ") + c.Motivo,
                    $"{c.Fecha.ToString("dddd d 'de' MMMM", new CultureInfo("es-CL"))}{(c.Hora.HasValue ? " · " + c.Hora.Value.ToString("HH:mm") : "")}{(string.IsNullOrEmpty(c.Lugar) ? "" : " · " + c.Lugar)}", true,
                    c.Origen == "Colegio" ? "/CitacionFormal/Familia?estudianteId=" + e.Id : null));
        }

        // 4) Ojo con esto: asistencia bajo 85% y anotaciones negativas de la última semana
        foreach (var h in vm.Hijos.Where(h => vm.EsPremium && !h.Parvulo && h.Asistencia.HasValue && h.Asistencia < MinimoAsistencia))
            vm.Alertas.Add(new FamiliaFilaVm(h.Id, $"Asistencia en {h.Asistencia:0.#}%",
                "Está bajo 85%: necesita apoyo para ponerse al día. Conversa con su profesor/a jefe.", false));
        foreach (var a in anot.Where(a => a.Tipo == TipoAnotacion.Negativa && a.Fecha >= hace7).OrderByDescending(a => a.Fecha))
            vm.Alertas.Add(new FamiliaFilaVm(a.EstudianteId, "Nueva anotación negativa", a.Detalle, false));

        // 5) Lo que viene esta semana: evaluaciones de los cursos de mis pupilos
        var hasta = hoyUtc.AddDays(8);
        var evals = await _context.Evaluaciones.AsNoTracking().Include(v => v.Asignatura)
            .Where(v => vm.EsPremium && cursoIds.Contains(v.CursoId) && v.Fecha >= hoyUtc.AddHours(-12) && v.Fecha < hasta)
            .OrderBy(v => v.Fecha).ToListAsync();
        foreach (var v in evals)
            foreach (var h in vm.Hijos.Where(h => h.CursoId == v.CursoId))
                vm.Proximos.Add(new FamiliaEventoVm(h.Id, v.Fecha, $"{v.Asignatura?.Nombre ?? "Evaluación"}: {v.Titulo}"));

        // Con un solo pupilo no hace falta elegir: se muestra su detalle directo
        if (!hijo.HasValue && vm.Hijos.Count == 1) hijo = vm.Hijos[0].Id;

        // 6) Detalle de un pupilo (solo si es uno de los míos)
        if (hijo.HasValue && vm.Hijos.Any(h => h.Id == hijo.Value))
        {
            var sel = vm.Hijo(hijo.Value);
            vm.Seleccionado = sel;

            var dia = (int)hoy.DayOfWeek;   // 1 = lunes ... 5 = viernes
            if (vm.EsPremium && dia >= 1 && dia <= 5)
            {
                var ahora = DateTime.Now.TimeOfDay;
                var clases = await _context.ClasesHorario.AsNoTracking().Include(c => c.Bloque).Include(c => c.Profesor)
                    .Where(c => c.CursoId == sel.CursoId && c.Dia == dia).ToListAsync();
                vm.HorarioHoy = clases.Where(c => c.Bloque != null).OrderBy(c => c.Bloque!.HoraInicio)
                    .Select(c => new FamiliaClaseVm(
                        $"{c.Bloque!.HoraInicio:hh\\:mm} – {c.Bloque.HoraFin:hh\\:mm}",
                        c.Asignatura,
                        c.Profesor == null ? "" : $"{c.Profesor.Nombre} {c.Profesor.Apellido}".Trim(),
                        c.Sala ?? "",
                        ahora >= c.Bloque.HoraFin ? "Terminó" : ahora >= c.Bloque.HoraInicio ? "En clase ahora" : "Más tarde"))
                    .ToList();
            }

            vm.Notas = notas.Where(n => vm.EsPremium && n.EstudianteId == sel.Id).GroupBy(n => n.Ramo).OrderBy(g => g.Key)
                .Select(g => new FamiliaNotaVm(g.Key,
                    string.Join(" · ", g.OrderBy(x => x.Fecha).Select(x => x.Nota.ToString("0.0", new CultureInfo("es-CL")))),
                    Math.Round(g.Average(x => x.Nota), 1, MidpointRounding.AwayFromZero)))
                .ToList();

            // Retiros: quién puede retirar, avisos del titular y retiros del año
            var vinculos = await _context.EstudiantesApoderados.AsNoTracking().Include(v => v.Apoderado).ThenInclude(a => a!.Usuario)
                .Where(v => v.EstudianteId == sel.Id).ToListAsync();
            var colRet = await _context.Colegios.AsNoTracking().Where(c => c.Id == ests[0].ColegioId).Select(c => c.PermiteAvisoRetiroTercero).FirstOrDefaultAsync();
            ViewBag.RetEsTitular = vinculos.Any(v => v.EsSostenedorPrincipal && v.Apoderado?.UsuarioId == uid);
            ViewBag.RetPermite = colRet;
            ViewBag.RetPueden = vinculos.Where(v => (v.EsSostenedorPrincipal || v.EsSuplente) && v.Apoderado?.Usuario != null)
                .OrderByDescending(v => v.EsSostenedorPrincipal)
                .Select(v => $"{v.Apoderado!.Usuario!.Nombre} {v.Apoderado.Usuario.Apellido} ({(v.EsSostenedorPrincipal ? "titular" : "suplente")})").ToList()
                .Concat(await _context.AutorizadosRetiro.AsNoTracking().Where(a => a.EstudianteId == sel.Id && a.Activo)
                    .Select(a => a.Nombre + " (autorizado/a" + (a.Parentesco != null && a.Parentesco != "" ? ", " + a.Parentesco : "") + ")").ToListAsync()).ToList();
            ViewBag.RetAvisos = await _context.AvisosRetiro.AsNoTracking().Where(a => a.EstudianteId == sel.Id && !a.Anulado && a.Fecha >= hoy)
                .OrderBy(a => a.Fecha).ToListAsync();
            ViewBag.RetRetiros = await _context.RetirosEstudiante.AsNoTracking().Where(r => r.EstudianteId == sel.Id && r.FechaUtc >= iniAnio)
                .OrderByDescending(r => r.FechaUtc).Take(10).ToListAsync();

            vm.Pendientes = vm.Pendientes.Where(p => p.HijoId == sel.Id).ToList();
            vm.Alertas = vm.Alertas.Where(p => p.HijoId == sel.Id).ToList();
            vm.Proximos = vm.Proximos.Where(p => p.HijoId == sel.Id).ToList();
        }

        return View(vm);
    }

    // ================================================================ Retiros: aviso del titular
    /// <summary>
    /// Solo el apoderado/a titular avisa que hoy (o un día de las próximas 2 semanas) retira otra persona que no es titular,
    /// suplente ni autorizada, con su RUT. Si el colegio no lo permite, no se puede. Llega a inspectoría y a la UTP,
    /// y los otros apoderados/as del alumno/a reciben copia. Sin aviso, inspectoría no entrega al alumno/a.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AvisarRetiro(int estudianteId, DateOnly fecha, string? nombre, string? rut, string? parentesco, string? motivo)
    {
        var uid = UsuarioActualId();
        var est = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso).FirstOrDefaultAsync(e => e.Id == estudianteId);
        var esTitular = est != null && await _context.EstudiantesApoderados.AnyAsync(v => v.EstudianteId == estudianteId && v.EsSostenedorPrincipal && v.Apoderado != null && v.Apoderado.UsuarioId == uid);
        if (est?.Usuario == null || !esTitular) { TempData["Error"] = "Solo el apoderado/a titular puede avisar un retiro."; return RedirectToAction(nameof(Index), new { hijo = estudianteId }); }
        var permite = await _context.Colegios.AsNoTracking().Where(c => c.Id == est.ColegioId).Select(c => c.PermiteAvisoRetiroTercero).FirstOrDefaultAsync();
        if (!permite) { TempData["Error"] = "El colegio no permite que retire otra persona con aviso. Solo retiran el titular, el suplente y los autorizados."; return RedirectToAction(nameof(Index), new { hijo = estudianteId }); }
        var hoy = AsistenciaController.Hoy;
        if (fecha < hoy || fecha > hoy.AddDays(14)) { TempData["Error"] = "Elige una fecha desde hoy y hasta 2 semanas más."; return RedirectToAction(nameof(Index), new { hijo = estudianteId }); }
        nombre = (nombre ?? "").Trim();
        if (nombre.Length < 3) { TempData["Error"] = "Escribe el nombre completo de quien retira."; return RedirectToAction(nameof(Index), new { hijo = estudianteId }); }
        if (!Rut.TryValidar(rut, out _, out var rutFmt)) { TempData["Error"] = "El RUT de quien retira no es válido."; return RedirectToAction(nameof(Index), new { hijo = estudianteId }); }
        var aviso = new AvisoRetiro
        {
            ColegioId = est.ColegioId, EstudianteId = est.Id, Fecha = fecha, Nombre = nombre.Length > 120 ? nombre[..120] : nombre, Rut = rutFmt,
            Parentesco = string.IsNullOrWhiteSpace(parentesco) ? null : parentesco.Trim()[..Math.Min(parentesco.Trim().Length, 60)],
            Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim()[..Math.Min(motivo.Trim().Length, 300)],
            CreadoPorId = uid, CreadoUtc = DateTime.UtcNow
        };
        _context.AvisosRetiro.Add(aviso);
        var alumno = $"{est.Usuario.Nombre} {est.Usuario.Apellido}";
        var curso = est.Curso == null ? "" : $" ({est.Curso.Nombre} {est.Curso.Letra})".Replace("  ", " ");
        var texto = $"El {fecha:dd-MM} retira a {alumno}{curso}: {aviso.Nombre}, RUT {aviso.Rut}" + (aviso.Parentesco != null ? $" ({aviso.Parentesco})" : "") + (aviso.Motivo != null ? $". Motivo: {aviso.Motivo}" : "") + ".";
        var personal = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == est.ColegioId && u.Activo && (u.Rol == RolUsuario.Inspector || u.Rol == RolUsuario.UTP)).Select(u => u.Id).ToListAsync();
        var otros = await _context.EstudiantesApoderados.AsNoTracking().Where(v => v.EstudianteId == est.Id && v.Apoderado != null && v.Apoderado.UsuarioId != uid)
            .Select(v => v.Apoderado!.UsuarioId).Distinct().ToListAsync();
        foreach (var id in personal)
            _context.Notificaciones.Add(new Notificacion { ColegioId = est.ColegioId, UsuarioId = id, Titulo = "🚸 Aviso de retiro del apoderado/a titular", Mensaje = texto, Enlace = "/Inspectoria/Retiros", CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        foreach (var id in otros)
            _context.Notificaciones.Add(new Notificacion { ColegioId = est.ColegioId, UsuarioId = id, Titulo = "🚸 Copia: aviso de retiro", Mensaje = "El apoderado/a titular avisó al colegio: " + texto, Enlace = "/Familia?hijo=" + est.Id, CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"🚸 Aviso enviado a inspectoría. El {fecha:dd-MM} podrá retirar a {est.Usuario.Nombre}: {aviso.Nombre} (debe mostrar su carnet).";
        return RedirectToAction(nameof(Index), new { hijo = estudianteId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnularAvisoRetiro(int id)
    {
        var uid = UsuarioActualId();
        var a = await _context.AvisosRetiro.FirstOrDefaultAsync(x => x.Id == id && x.CreadoPorId == uid);
        if (a != null && !a.Anulado)
        {
            a.Anulado = true;
            var personal = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == a.ColegioId && u.Activo && (u.Rol == RolUsuario.Inspector || u.Rol == RolUsuario.UTP)).Select(u => u.Id).ToListAsync();
            foreach (var p in personal)
                _context.Notificaciones.Add(new Notificacion { ColegioId = a.ColegioId, UsuarioId = p, Titulo = "🚸 Aviso de retiro anulado", Mensaje = $"Se anuló el aviso: el {a.Fecha:dd-MM} ya no retira {a.Nombre} ({a.Rut}).", Enlace = "/Inspectoria/Retiros", CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Aviso anulado. Inspectoría ya lo sabe.";
        }
        return RedirectToAction(nameof(Index), new { hijo = a?.EstudianteId });
    }
}
