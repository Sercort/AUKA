using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Panel de la UTP (es su pantalla de inicio): lo académico del colegio en una mirada.
/// Rendimiento por curso y asignatura, alumnos/as en riesgo, profesores/as atrasados con las notas,
/// evaluaciones de la semana, convivencia (anotaciones) y pendientes de horarios y clubes.
/// El director/a y el administrador también lo pueden ver (solo lectura).
/// </summary>
[Authorize(Roles = "UTP,Director,SuperAdmin")]
public class UtpController : Controller
{
    private readonly ApplicationDbContext _context;
    public UtpController(ApplicationDbContext context) => _context = context;

    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }

    public sealed record FilaCurso(int Id, string Curso, decimal? Promedio, int Rojas, int Alumnos, int EnRiesgo);
    public sealed record FilaRamo(string Ramo, decimal Promedio, int Notas, int Rojas);
    public sealed record AlumnoRiesgo(int EstudianteId, string Nombre, string Curso, int CursoId, decimal Promedio, int RamosRojos, int Negativas);
    public sealed record ProfeAtrasado(int Id, string Nombre, string Ramos, DateTime? UltimaNota, int Dias);
    public sealed record EvalSemana(DateTime Fecha, string Curso, int CursoId, string Ramo, string Titulo, string? Tipo);

    public sealed class PanelUtpVm
    {
        public string Nombre { get; set; } = "";
        public decimal? PromedioColegio { get; set; }
        public int TotalNotas { get; set; }
        public int NotasRojas { get; set; }
        public int Alumnos { get; set; }
        public List<FilaCurso> Cursos { get; set; } = new();
        public List<FilaRamo> Ramos { get; set; } = new();
        public List<AlumnoRiesgo> Riesgo { get; set; } = new();
        public int TotalRiesgo { get; set; }
        public List<ProfeAtrasado> Atrasados { get; set; } = new();
        public List<EvalSemana> Semana { get; set; } = new();
        public List<Alertas.EstadoCurso> Convivencia { get; set; } = new();
        public int HorariosPorAprobar { get; set; }
        public int HorariosConComentario { get; set; }
        public int SolicitudesCambio { get; set; }
        public int InteresadosClubes { get; set; }
        public int CursosSinJefe { get; set; }
        public int AsistenciaNoPasada { get; set; }
        /// <summary>Día que se revisa (hoy, o el viernes si es fin de semana) y sus listas sin pasar.</summary>
        public DateOnly DiaAsistencia { get; set; }
        public List<Auka.Web.Services.AsistenciaNoPasada.Falta> NoPasadas { get; set; } = new();
        public decimal? PorcentajeAsistencia { get; set; }
        /// <summary>Clases de este momento (bloque actual) con su estado: iniciada, sin iniciar, reemplazo.</summary>
        public List<(int CursoId, int BloqueId, string Hora, string Curso, string Ramo, string Profesor, string Estado, bool Iniciada)> ClasesAhora { get; set; } = new();
        public int IniciadasHoy { get; set; }

        // ---- Para los gráficos
        /// <summary>Promedio de las notas de cada mes del año (tendencia).</summary>
        public List<(string Mes, decimal? Promedio)> TendenciaNotas { get; set; } = new();
        /// <summary>Todas las notas del año (para la distribución por tramos).</summary>
        public List<decimal> NotasAnio { get; set; } = new();
        /// <summary>% de asistencia de los últimos días con listas pasadas.</summary>
        public List<(DateOnly Dia, decimal? Pct)> AsistenciaDias { get; set; } = new();
        /// <summary>% de asistencia de cada curso (de menor a mayor).</summary>
        public List<(int Id, string Curso, decimal? Pct)> AsistenciaCursos { get; set; } = new();
        public bool EsUtp { get; set; }
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var colegioId = ColegioId();
        var anio = DateTime.Now.Year;
        var vm = new PanelUtpVm { Nombre = User.Identity?.Name ?? "", EsUtp = User.IsInRole("UTP") };

        var cursos = await _context.Cursos.AsNoTracking().Where(c => c.ColegioId == colegioId && c.AnioAcademico == anio && c.Nombre != "Pacientes")
            .Select(c => new { c.Id, c.Nombre, c.Letra, c.ProfesorJefeId, Alumnos = c.Estudiantes.Count }).ToListAsync();
        var cursoIds = cursos.Select(c => c.Id).ToList();
        vm.CursosSinJefe = cursos.Count(c => c.ProfesorJefeId == null);
        vm.Alumnos = cursos.Sum(c => c.Alumnos);

        // ---- Notas del año (una sola consulta y todo lo demás en memoria)
        var notas = await _context.Calificaciones.AsNoTracking()
            .Where(c => c.Asignatura != null && cursoIds.Contains(c.Asignatura.CursoId))
            .Select(c => new { c.EstudianteId, c.AsignaturaId, Ramo = c.Asignatura!.Nombre, CursoId = c.Asignatura.CursoId, c.Nota, c.Fecha, Docente = c.Asignatura.DocenteId })
            .ToListAsync();
        vm.TotalNotas = notas.Count;
        vm.NotasAnio = notas.Select(n => n.Nota).ToList();
        var mesesCl = System.Globalization.CultureInfo.GetCultureInfo("es-CL").DateTimeFormat;
        vm.TendenciaNotas = notas.Where(n => n.Fecha.Year == anio).GroupBy(n => n.Fecha.Month).OrderBy(g => g.Key)
            .Select(g => (mesesCl.GetAbbreviatedMonthName(g.Key).TrimEnd('.'), (decimal?)Math.Round(g.Average(x => x.Nota), 1, MidpointRounding.AwayFromZero))).ToList();
        vm.NotasRojas = notas.Count(n => n.Nota < 4.0m);
        decimal R(decimal x) => Math.Round(x, 1, MidpointRounding.AwayFromZero);

        // Promedio de cada alumno/a en cada ramo, y su promedio general
        var porAlumnoRamo = notas.GroupBy(n => (n.EstudianteId, n.AsignaturaId)).Select(g => new { g.Key.EstudianteId, g.First().CursoId, Prom = g.Average(x => x.Nota) }).ToList();
        var general = porAlumnoRamo.GroupBy(x => x.EstudianteId).ToDictionary(g => g.Key, g => (Prom: R(g.Average(x => x.Prom)), Rojos: g.Count(x => x.Prom < 4.0m), CursoId: g.First().CursoId));
        vm.PromedioColegio = general.Count > 0 ? R(general.Values.Average(v => v.Prom)) : null;

        // Riesgo: promedio general bajo 4,0 o 3 o más asignaturas en rojo (riesgo de repitencia)
        var riesgoIds = general.Where(g => g.Value.Prom < 4.0m || g.Value.Rojos >= 3).Select(g => g.Key).ToList();
        vm.TotalRiesgo = riesgoIds.Count;
        var desde30 = DateTime.UtcNow.AddDays(-30);
        var negativas = await _context.Anotaciones.AsNoTracking().Where(a => riesgoIds.Contains(a.EstudianteId) && a.Tipo == TipoAnotacion.Negativa && a.Fecha >= desde30)
            .GroupBy(a => a.EstudianteId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var nombres = await _context.Estudiantes.AsNoTracking().Where(e => riesgoIds.Contains(e.Id))
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre }).ToDictionaryAsync(x => x.Id, x => x.N);
        var nomCurso = cursos.ToDictionary(c => c.Id, c => $"{c.Nombre} {c.Letra}".Trim());
        vm.Riesgo = riesgoIds.Select(id => new AlumnoRiesgo(id, nombres.GetValueOrDefault(id, "Alumno/a"), nomCurso.GetValueOrDefault(general[id].CursoId, ""), general[id].CursoId,
                general[id].Prom, general[id].Rojos, negativas.GetValueOrDefault(id)))
            .OrderBy(a => a.Promedio).ThenByDescending(a => a.RamosRojos).Take(15).ToList();

        // Por curso (de menor a mayor promedio: arriba lo que necesita atención)
        vm.Cursos = cursos.Select(c =>
        {
            var gs = general.Where(g => g.Value.CursoId == c.Id).Select(g => g.Value).ToList();
            return new FilaCurso(c.Id, nomCurso[c.Id], gs.Count > 0 ? R(gs.Average(x => x.Prom)) : null,
                notas.Count(n => n.CursoId == c.Id && n.Nota < 4.0m), c.Alumnos, gs.Count(x => x.Prom < 4.0m || x.Rojos >= 3));
        }).OrderBy(c => c.Promedio ?? 99).ThenBy(c => Niveles.Orden(c.Curso)).ToList();

        // Por asignatura (todo el colegio)
        vm.Ramos = notas.GroupBy(n => Csv.Clave(n.Ramo)).Select(g => new FilaRamo(g.First().Ramo, R(g.Average(x => x.Nota)), g.Count(), g.Count(x => x.Nota < 4.0m)))
            .OrderBy(r => r.Promedio).ToList();

        // ---- Profesores/as atrasados: hacen clases y no registran notas hace más de 30 días (o nunca)
        var hace30 = DateTime.UtcNow.AddDays(-30);
        var ultimas = notas.Where(n => n.Docente > 0).GroupBy(n => n.Docente).ToDictionary(g => g.Key, g => g.Max(x => x.Fecha));
        var clases = await _context.ClasesHorario.AsNoTracking().Where(c => c.ProfesorId != null && cursoIds.Contains(c.CursoId))
            .Select(c => new { Prof = c.ProfesorId!.Value, c.Asignatura }).ToListAsync();
        var profes = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == colegioId && u.Activo && u.Rol == RolUsuario.Docente)
            .Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToListAsync();
        vm.Atrasados = profes
            .Where(p => clases.Any(c => c.Prof == p.Id && !HorariosController.EsDeJefatura(c.Asignatura)))
            .Select(p =>
            {
                DateTime? ult = ultimas.TryGetValue(p.Id, out var f) ? f : null;
                var ramos = string.Join(", ", clases.Where(c => c.Prof == p.Id && !HorariosController.EsDeJefatura(c.Asignatura)).Select(c => c.Asignatura).Distinct().Take(3));
                return new ProfeAtrasado(p.Id, p.N, ramos, ult, ult == null ? 999 : (int)(DateTime.UtcNow - ult.Value).TotalDays);
            })
            .Where(p => p.UltimaNota == null || p.UltimaNota < hace30).OrderByDescending(p => p.Dias).Take(10).ToList();

        // ---- Evaluaciones de los próximos 7 días
        var hoy = DateTime.UtcNow.Date;
        vm.Semana = (await _context.Evaluaciones.AsNoTracking().Include(e => e.Asignatura)
                .Where(e => cursoIds.Contains(e.CursoId) && e.Fecha >= hoy && e.Fecha < hoy.AddDays(7)).OrderBy(e => e.Fecha).Take(40).ToListAsync())
            .Select(e => new EvalSemana(e.Fecha, nomCurso.GetValueOrDefault(e.CursoId, ""), e.CursoId, e.Asignatura?.Nombre ?? "", e.Titulo, e.Descripcion)).ToList();

        // ---- Convivencia (las mismas alertas de anotaciones)
        vm.Convivencia = (await Alertas.EstadoCursosAsync(_context, colegioId)).Values
            .Where(e => e.Nivel == Alertas.Nivel.Alerta || e.Nivel == Alertas.Nivel.Atencion || e.Nivel == Alertas.Nivel.Destacado)
            .OrderByDescending(e => e.Nivel == Alertas.Nivel.Alerta).ThenByDescending(e => e.Negativas).Take(8).ToList();

        // ---- Pendientes
        var docentes = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == colegioId && u.Activo && u.Rol == RolUsuario.Docente)
            .Select(u => new { u.Id, u.HorarioConfirmadoUtc, u.HorarioBloqueado, u.HorarioObservacion }).ToListAsync();
        var conClases = clases.Select(c => c.Prof).ToHashSet();
        vm.HorariosPorAprobar = docentes.Count(d => conClases.Contains(d.Id) && !d.HorarioBloqueado && d.HorarioConfirmadoUtc != null);
        vm.HorariosConComentario = docentes.Count(d => d.HorarioObservacion != null);
        vm.SolicitudesCambio = await _context.SolicitudesCambioHorario.CountAsync(s => s.Estado == EstadoSolicitudHorario.Pendiente);
        vm.InteresadosClubes = await _context.InteresesTaller.CountAsync(i => !i.Atendido);

        // ---- Clases en curso (▶️ Iniciar clase del profesor/a)
        try
        {
            var hoyD = AsistenciaController.Hoy;
            var ahoraT = DateTime.Now.TimeOfDay;
            var dowH = (int)hoyD.DayOfWeek;
            var sesiones = await ClasesEnCurso.DelDiaAsync(_context, colegioId, hoyD);
            var reemp = await ClasesEnCurso.ReemplazosAsync(_context, colegioId, hoyD);
            vm.IniciadasHoy = sesiones.Count;
            var ahora = await _context.ClasesHorario.AsNoTracking().Include(c => c.Bloque).Include(c => c.Curso).Include(c => c.Profesor)
                .Where(c => c.Dia == dowH && cursoIds.Contains(c.CursoId) && c.Bloque != null).ToListAsync();
            vm.ClasesAhora = ahora.Where(c => c.Bloque!.HoraInicio <= ahoraT && ahoraT < c.Bloque.HoraFin)
                .OrderBy(c => Niveles.Orden(c.Curso!.Nombre)).ThenBy(c => c.Curso!.Letra)
                .Select(c =>
                {
                    var key = (c.CursoId, c.BloqueJornadaId);
                    var prof = reemp.TryGetValue(key, out var r) ? $"{r.Nombre} (reemplazo)" : c.Profesor != null ? $"{c.Profesor.Nombre} {c.Profesor.Apellido}" : "sin profesor/a";
                    var ini = sesiones.TryGetValue(key, out var s);
                    return (c.CursoId, c.BloqueJornadaId, $"{c.Bloque!.HoraInicio:hh\\:mm}", $"{c.Curso!.Nombre} {c.Curso.Letra}".Trim(), c.Asignatura, prof,
                        ini ? ClasesEnCurso.Texto(s!) : (ahoraT - c.Bloque.HoraInicio).TotalMinutes > 10 ? "⏳ Sin iniciar" : "Empezando", ini);
                }).ToList();
        }
        catch { /* el panel se muestra igual */ }
        // Listas de hoy que se cerraron solas sin pasar (y de paso se deja el aviso al día)
        try
        {
            vm.DiaAsistencia = AsistenciaNoPasada.UltimoDiaHabil();
            vm.NoPasadas = await AsistenciaNoPasada.DelDiaAsync(_context, vm.DiaAsistencia, colegioId);
            vm.AsistenciaNoPasada = vm.NoPasadas.Count;
            if (vm.DiaAsistencia == AsistenciaController.Hoy && vm.AsistenciaNoPasada > 0) await AsistenciaNoPasada.AvisarAsync(_context, colegioId);

            // % de asistencia del año (todas las listas pasadas)
            var ini = AsistenciaController.DiaUtc(new DateOnly(anio, 1, 1));
            var reg = await _context.Asistencias.AsNoTracking().Where(a => a.CursoId != null && cursoIds.Contains(a.CursoId.Value) && a.Fecha >= ini)
                .GroupBy(a => 1).Select(g => new { P = g.Count(x => (x.Estado == EstadoAsistencia.Presente || x.Estado == EstadoAsistencia.Atrasado)), T = g.Count() }).FirstOrDefaultAsync();
            vm.PorcentajeAsistencia = reg == null ? null : AsistenciaController.Porcentaje(reg.P, reg.T);

            // Últimos 15 días con listas y % por curso
            var hace = AsistenciaController.DiaUtc(AsistenciaController.Hoy.AddDays(-45));
            vm.AsistenciaDias = (await _context.Asistencias.AsNoTracking().Where(a => a.CursoId != null && cursoIds.Contains(a.CursoId.Value) && a.Fecha >= hace)
                    .GroupBy(a => a.Fecha).Select(g => new { g.Key, P = g.Count(x => (x.Estado == EstadoAsistencia.Presente || x.Estado == EstadoAsistencia.Atrasado)), T = g.Count() }).ToListAsync())
                .OrderBy(x => x.Key).TakeLast(15).Select(x => (DateOnly.FromDateTime(x.Key), AsistenciaController.Porcentaje(x.P, x.T))).ToList();
            var porCurso = await _context.Asistencias.AsNoTracking().Where(a => a.CursoId != null && cursoIds.Contains(a.CursoId.Value) && a.Fecha >= ini)
                .GroupBy(a => a.CursoId!.Value).Select(g => new { g.Key, P = g.Count(x => (x.Estado == EstadoAsistencia.Presente || x.Estado == EstadoAsistencia.Atrasado)), T = g.Count() }).ToListAsync();
            vm.AsistenciaCursos = porCurso.Select(x => (x.Key, nomCurso.GetValueOrDefault(x.Key, ""), AsistenciaController.Porcentaje(x.P, x.T)))
                .OrderBy(x => x.Item3).ToList();
        }
        catch { /* el panel se muestra igual */ }
        return View(vm);
    }
}
