// Auka.Web/Controllers/AlumnoController.cs
// Inicio del alumno/a: lo urgente arriba (clase de ahora, citación, lo que viene), sus números y su semana.
// Mismo inicio en todos los planes: con Plan Psicosocial muestra solo lo contratado (citaciones y anotaciones).
// Solo LEE datos que ya existen. No crea ni borra nada.
using System.Globalization;
using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

public record AlumnoClaseVm(string Asignatura, string Profesor, string Sala, string Hora);
public record AlumnoCitaVm(string Motivo, string Cuando, bool PorResponder);
public record AlumnoEventoVm(DateTime Fecha, string Titulo, string Detalle);
public record AlumnoMesVm(string Mes, decimal Porcentaje);
public record AlumnoAnioVm(int Anio, string Curso, decimal? Porcentaje);
public record AlumnoNotaVm(string Asignatura, string Notas, decimal Promedio);
public record AlumnoAnotacionVm(bool Positiva, string Fecha, string Detalle, string Autor);
public record AlumnoClubVm(string Nombre, string Horario, string Lugar);
public record AlumnoCeldaVm(string Asignatura, string Sala);

public class AlumnoVm
{
    public string Nombre { get; set; } = "";
    public string Curso { get; set; } = "";
    public bool EsPremium { get; set; } = true;
    public bool PuedeIrAlPortafolio { get; set; }
    public bool TieneFicha { get; set; } = true;

    // Arriba: lo urgente
    public AlumnoClaseVm? Ahora { get; set; }
    public AlumnoClaseVm? Despues { get; set; }
    public List<AlumnoCitaVm> Citas { get; set; } = new();
    public List<AlumnoEventoVm> Proximos { get; set; } = new();

    // Números
    public decimal? Asistencia { get; set; }
    public decimal? Promedio { get; set; }
    public int AsignaturasRojas { get; set; }
    public int PositivasMes { get; set; }
    public int NegativasMes { get; set; }
    public int PositivasAnio { get; set; }
    public int NegativasAnio { get; set; }
    public int PositivasAnterior { get; set; }
    public int NegativasAnterior { get; set; }

    // Detalles que se abren al tocar cada tarjeta
    public List<AlumnoMesVm> Meses { get; set; } = new();
    public List<AlumnoAnioVm> Anios { get; set; } = new();
    public List<AlumnoNotaVm> Notas { get; set; } = new();
    public List<AlumnoAnotacionVm> Anotaciones { get; set; } = new();
    public List<AlumnoClubVm> Clubes { get; set; } = new();

    // Semana: filas = bloques del colegio, columnas = lunes a viernes
    public List<(string Hora, bool EsClase, string Etiqueta)> Bloques { get; set; } = new();
    public Dictionary<(int Dia, int Fila), AlumnoCeldaVm> Semana { get; set; } = new();
    public int DiaHoy { get; set; }
}

[Authorize(Roles = "Estudiante")]
public class AlumnoController : Controller
{
    private readonly ApplicationDbContext _context;
    public AlumnoController(ApplicationDbContext context) => _context = context;

    private int UsuarioActualId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    private static readonly CultureInfo Cl = new("es-CL");

    // GET: /Alumno
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var uid = UsuarioActualId();
        var hoy = AsistenciaController.Hoy;
        var anio = hoy.Year;
        var iniAnio = AsistenciaController.DiaUtc(new DateOnly(anio, 1, 1));
        var iniAnterior = AsistenciaController.DiaUtc(new DateOnly(anio - 1, 1, 1));
        var iniMes = AsistenciaController.DiaUtc(new DateOnly(anio, hoy.Month, 1));
        var hoyUtc = AsistenciaController.DiaUtc(hoy);

        var vm = new AlumnoVm
        {
            EsPremium = User.FindFirst("PlanPremium")?.Value != "false",
            PuedeIrAlPortafolio = User.FindFirst("PlanPsicosocial")?.Value == "true",
            DiaHoy = (int)hoy.DayOfWeek
        };

        var est = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso)
            .FirstOrDefaultAsync(e => e.UsuarioId == uid);
        if (est == null || est.Usuario == null)
        {
            vm.TieneFicha = false;
            return View(vm);
        }
        vm.Nombre = est.Usuario.Nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? est.Usuario.Nombre;
        vm.Curso = est.Curso == null || est.Curso.Nombre == "Pacientes" ? "" : $"{est.Curso.Nombre} {est.Curso.Letra}".Trim();

        // ---- Citaciones que le tocan (las mismas reglas del portafolio)
        var citas = await _context.Citaciones.AsNoTracking()
            .Where(c => c.EstudianteId == est.Id && c.Fecha >= hoy
                        && (c.Estado == EstadoCitacion.Pendiente || c.Estado == EstadoCitacion.OtraFecha || c.Estado == EstadoCitacion.Confirmada))
            .OrderBy(c => c.Fecha).ThenBy(c => c.Hora).ToListAsync();
        vm.Citas = citas.Where(c => Citaciones.LaVe(c, false, false, est.AccesoPropio))
            .Select(c => new AlumnoCitaVm(c.Motivo,
                $"{c.Fecha.ToString("dddd d 'de' MMMM", Cl)}{(c.Hora.HasValue ? " · " + c.Hora.Value.ToString("HH:mm") : "")}",
                c.Estado != EstadoCitacion.Confirmada && Citaciones.PuedeResponder(c, false, false, est.AccesoPropio)))
            .ToList();

        // ---- Anotaciones: este mes, este año y el año pasado (en todos los planes)
        var anot = await _context.Anotaciones.AsNoTracking().Include(a => a.Docente)
            .Where(a => a.EstudianteId == est.Id && a.Fecha >= iniAnterior)
            .OrderByDescending(a => a.Fecha).ToListAsync();
        vm.PositivasMes = anot.Count(a => a.Fecha >= iniMes && a.Tipo == TipoAnotacion.Positiva);
        vm.NegativasMes = anot.Count(a => a.Fecha >= iniMes && a.Tipo == TipoAnotacion.Negativa);
        vm.PositivasAnio = anot.Count(a => a.Fecha >= iniAnio && a.Tipo == TipoAnotacion.Positiva);
        vm.NegativasAnio = anot.Count(a => a.Fecha >= iniAnio && a.Tipo == TipoAnotacion.Negativa);
        vm.PositivasAnterior = anot.Count(a => a.Fecha < iniAnio && a.Tipo == TipoAnotacion.Positiva);
        vm.NegativasAnterior = anot.Count(a => a.Fecha < iniAnio && a.Tipo == TipoAnotacion.Negativa);
        vm.Anotaciones = anot.Take(5).Select(a => new AlumnoAnotacionVm(a.Tipo == TipoAnotacion.Positiva,
            a.Fecha.ToString("d MMM", Cl), a.Detalle,
            a.Docente == null ? "" : $"{a.Docente.Nombre} {a.Docente.Apellido}".Trim())).ToList();

        if (!vm.EsPremium) return View(vm);   // Plan Psicosocial: hasta aquí

        // ---- Asistencia: año, por mes y años anteriores en el colegio
        var asis = await _context.Asistencias.AsNoTracking().Where(a => a.EstudianteId == est.Id)
            .Select(a => new { a.Fecha, Ok = a.Estado == EstadoAsistencia.Presente || a.Estado == EstadoAsistencia.Atrasado }).ToListAsync();
        var delAnio = asis.Where(a => a.Fecha >= iniAnio).ToList();
        vm.Asistencia = AsistenciaController.Porcentaje(delAnio.Count(a => a.Ok), delAnio.Count);
        vm.Meses = delAnio.GroupBy(a => a.Fecha.Month).OrderBy(g => g.Key)
            .Select(g => new AlumnoMesVm(new DateTime(anio, g.Key, 1).ToString("MMM", Cl),
                AsistenciaController.Porcentaje(g.Count(x => x.Ok), g.Count()) ?? 0)).ToList();
        var cursosPorAnio = await _context.MatriculasAnuales.AsNoTracking().Include(m => m.Curso)
            .Where(m => m.EstudianteId == est.Id)
            .ToDictionaryAsync(m => m.Anio, m => m.Curso == null ? "" : $"{m.Curso.Nombre} {m.Curso.Letra}".Trim());
        vm.Anios = asis.GroupBy(a => a.Fecha.Year).OrderByDescending(g => g.Key)
            .Select(g => new AlumnoAnioVm(g.Key, cursosPorAnio.GetValueOrDefault(g.Key) ?? (g.Key == anio ? vm.Curso : ""),
                AsistenciaController.Porcentaje(g.Count(x => x.Ok), g.Count()))).ToList();

        // ---- Notas del año por asignatura
        var notas = await _context.Calificaciones.AsNoTracking().Include(c => c.Asignatura)
            .Where(c => c.EstudianteId == est.Id && c.Fecha >= iniAnio)
            .Select(c => new { Ramo = c.Asignatura != null ? c.Asignatura.Nombre : "Asignatura", c.Nota, c.Fecha }).ToListAsync();
        vm.Notas = notas.GroupBy(n => n.Ramo).OrderBy(g => g.Key)
            .Select(g => new AlumnoNotaVm(g.Key,
                string.Join(" · ", g.OrderBy(x => x.Fecha).Select(x => x.Nota.ToString("0.0", Cl))),
                Math.Round(g.Average(x => x.Nota), 1, MidpointRounding.AwayFromZero))).ToList();
        if (vm.Notas.Count > 0)
            vm.Promedio = Math.Round(vm.Notas.Average(n => n.Promedio), 1, MidpointRounding.AwayFromZero);
        vm.AsignaturasRojas = vm.Notas.Count(n => n.Promedio < 4.0m);

        // ---- Clubes
        var ins = await _context.InscripcionesTaller.AsNoTracking()
            .Include(i => i.Taller).ThenInclude(t => t!.Sesiones)
            .Where(i => i.EstudianteId == est.Id && i.Taller != null && i.Taller.Activo).ToListAsync();
        vm.Clubes = ins.Select(i => new AlumnoClubVm(i.Taller!.Nombre,
            i.Taller.Sesiones.Count > 0 ? Clubes.Texto(i.Taller.Sesiones) : (i.Taller.Horario ?? ""),
            i.Taller.Lugar ?? "")).OrderBy(c => c.Nombre).ToList();

        // ---- Semana y clase de ahora
        var bloques = await _context.BloquesJornada.AsNoTracking().OrderBy(b => b.Orden).ToListAsync();
        var clases = await _context.ClasesHorario.AsNoTracking().Include(c => c.Profesor)
            .Where(c => c.CursoId == est.CursoId).ToListAsync();
        for (var f = 0; f < bloques.Count; f++)
        {
            var b = bloques[f];
            vm.Bloques.Add(($"{b.HoraInicio:hh\\:mm}", b.Tipo == TipoBloque.Clase, b.Tipo == TipoBloque.Recreo ? "Recreo" : b.Tipo == TipoBloque.Almuerzo ? "Almuerzo" : ""));
            foreach (var c in clases.Where(c => c.BloqueJornadaId == b.Id))
                vm.Semana[(c.Dia, f)] = new AlumnoCeldaVm(c.Asignatura, c.Sala ?? "");
        }

        if (vm.DiaHoy >= 1 && vm.DiaHoy <= 5)
        {
            var ahora = DateTime.Now.TimeOfDay;
            var deHoy = clases.Where(c => c.Dia == vm.DiaHoy)
                .Select(c => new { C = c, B = bloques.FirstOrDefault(b => b.Id == c.BloqueJornadaId) })
                .Where(x => x.B != null).OrderBy(x => x.B!.HoraInicio).ToList();
            AlumnoClaseVm Vm(ClaseHorario c, BloqueJornada b) => new(c.Asignatura,
                c.Profesor == null ? "" : $"{c.Profesor.Nombre} {c.Profesor.Apellido}".Trim(), c.Sala ?? "",
                $"{b.HoraInicio:hh\\:mm} – {b.HoraFin:hh\\:mm}");
            var actual = deHoy.FirstOrDefault(x => ahora >= x.B!.HoraInicio && ahora < x.B.HoraFin);
            var proxima = deHoy.FirstOrDefault(x => x.B!.HoraInicio > ahora);
            if (actual != null) vm.Ahora = Vm(actual.C, actual.B!);
            if (proxima != null) vm.Despues = Vm(proxima.C, proxima.B!);
        }

        // ---- Lo que viene (7 días): evaluaciones del curso
        var evals = await _context.Evaluaciones.AsNoTracking().Include(v => v.Asignatura)
            .Where(v => v.CursoId == est.CursoId && v.Fecha >= hoyUtc.AddHours(-12) && v.Fecha < hoyUtc.AddDays(8))
            .OrderBy(v => v.Fecha).ToListAsync();
        vm.Proximos = evals.Select(v => new AlumnoEventoVm(v.Fecha, v.Asignatura?.Nombre ?? "Evaluación", v.Titulo)).ToList();

        // ---- Lo que se vio hoy en cada asignatura (leccionario)
        ViewBag.VistoHoy = est.CursoId is int cid ? await LeccionarioController.DelCursoAsync(_context, cid, 0) : new List<LeccionarioController.VistaAlumnoVm>();

        return View(vm);
    }
}
