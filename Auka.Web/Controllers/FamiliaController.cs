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
}

public record FamiliaFilaVm(int HijoId, string Titulo, string Detalle, bool PuedeResponder);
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
        var asis = await _context.Asistencias.AsNoTracking()
            .Where(a => ids.Contains(a.EstudianteId) && a.Fecha >= iniAnio)
            .GroupBy(a => a.EstudianteId)
            .Select(g => new { g.Key, P = g.Count(x => x.Estado != EstadoAsistencia.Ausente), T = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => (x.P, x.T));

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
                Asistencia = AsistenciaController.Porcentaje(p, t),
                Promedio = porRamo.Count == 0 ? null : Math.Round(porRamo.Average(), 1, MidpointRounding.AwayFromZero),
                AsignaturasRojas = porRamo.Count(x => x < 4.0m),
                Positivas = anot.Count(a => a.EstudianteId == e.Id && a.Fecha >= iniMes && a.Tipo == TipoAnotacion.Positiva),
                Negativas = anot.Count(a => a.EstudianteId == e.Id && a.Fecha >= iniMes && a.Tipo == TipoAnotacion.Negativa),
                CitacionesPendientes = visibles.Count(c => Citaciones.PuedeResponder(c, true, false, e.AccesoPropio)),
                AccesoPropio = e.AccesoPropio
            });

            // Por responder: citaciones que le tocan al apoderado/a
            foreach (var c in visibles.Where(c => Citaciones.PuedeResponder(c, true, false, e.AccesoPropio)))
                vm.Pendientes.Add(new FamiliaFilaVm(e.Id, "Citación: " + c.Motivo,
                    $"{c.Fecha.ToString("dddd d 'de' MMMM", new CultureInfo("es-CL"))}{(c.Hora.HasValue ? " · " + c.Hora.Value.ToString("HH:mm") : "")}", true));
        }

        // 4) Ojo con esto: asistencia bajo 85% y anotaciones negativas de la última semana
        foreach (var h in vm.Hijos.Where(h => vm.EsPremium && h.Asistencia.HasValue && h.Asistencia < MinimoAsistencia))
            vm.Alertas.Add(new FamiliaFilaVm(h.Id, $"Asistencia en {h.Asistencia:0.#}%",
                "Para pasar de curso necesita 85% o más. Con menos de 85%, repite.", false));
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

            vm.Pendientes = vm.Pendientes.Where(p => p.HijoId == sel.Id).ToList();
            vm.Alertas = vm.Alertas.Where(p => p.HijoId == sel.Id).ToList();
            vm.Proximos = vm.Proximos.Where(p => p.HijoId == sel.Id).ToList();
        }

        return View(vm);
    }
}
