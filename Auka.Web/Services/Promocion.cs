using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Services;

/// <summary>
/// Situación de promoción de cada alumno/a según el Decreto 67/2018 (o las reglas propias del colegio).
/// Paso 1: AUKA calcula. Si cumple notas y asistencia, pasa; si no, queda "en riesgo" y sigue el paso 2
/// (informe de la UTP y decisión del director/a). La asistencia se cuenta por día: un día cuenta como
/// presente si el alumno/a estuvo en alguna clase de ese día (atrasado cuenta como presente).
/// Toda ausencia resta, justificada o no: solo la autorización del director/a cambia el resultado.
/// </summary>
public static class Promocion
{
    public sealed record Estado(
        int EstudianteId, string Nombre,
        decimal? Asistencia, int DiasConLista, int Faltas, int DiasRestantes, decimal? SiNoFalta,
        Dictionary<string, decimal> Promedios, decimal? PromedioGeneral, List<string> Reprobadas,
        bool RiesgoAsistencia, bool RiesgoNotas, bool Alcanza, bool Reiterada)
    {
        public bool EnRiesgo => RiesgoAsistencia || RiesgoNotas;
        public bool SinDatos => DiasConLista == 0 && Promedios.Count == 0;
    }

    public static ReglasPromocion Decreto67() => new();

    public static string NombrePeriodo(ReglasPromocion r, int n) =>
        (r.Regimen == "Trimestral" ? new[] { "Primer trimestre", "Segundo trimestre", "Tercer trimestre" } : new[] { "Primer semestre", "Segundo semestre" })[Math.Clamp(n, 1, r.Regimen == "Trimestral" ? 3 : 2) - 1];

    public static bool EsDecreto67(ReglasPromocion r) =>
        r.NotaMinima == 4.0m && r.PromedioUnaReprobada == 4.5m && r.PromedioDosReprobadas == 5.0m && r.AsistenciaMinima == 85m && !r.RedondearAsistencia;

    public static async Task<ReglasPromocion> ReglasAsync(ApplicationDbContext db, int colegioId) =>
        await db.ReglasPromocion.AsNoTracking().FirstOrDefaultAsync(r => r.ColegioId == colegioId) ?? Decreto67();

    /// <summary>Porcentaje con un decimal, cortado hacia abajo: 84,96% queda 84,9% (nunca se sube a 85%).</summary>
    public static decimal Pct(int presentes, int total) => total == 0 ? 0 : Math.Floor(1000m * presentes / total) / 10m;

    /// <summary>¿Cumple la asistencia? Sin redondeo, salvo que el colegio lo haya activado bajo su responsabilidad.</summary>
    public static bool CumpleAsistencia(decimal pct, ReglasPromocion r) =>
        (r.RedondearAsistencia ? Math.Round(pct, 0, MidpointRounding.AwayFromZero) : pct) >= r.AsistenciaMinima;

    private static decimal R1(decimal x) => Math.Round(x, 1, MidpointRounding.AwayFromZero);

    private static bool NoIncide(string asignatura, ReglasPromocion r) =>
        (r.NoInciden ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(n => Csv.Clave(n) == Csv.Clave(asignatura));

    /// <summary>Calcula la situación de todos los alumnos/as activos de un curso en su año.</summary>
    public static async Task<List<Estado>> CursoAsync(ApplicationDbContext db, Curso curso, DateOnly hoy)
    {
        // Prekínder y kínder: el Decreto 67 rige solo para básica y media (sin notas ni repitencia)
        if (PautaParvulos.EsParvulo(curso.Nombre)) return new List<Estado>();
        var reglas = await ReglasAsync(db, curso.ColegioId);
        var alumnos = await db.Estudiantes.AsNoTracking()
            .Where(e => e.CursoId == curso.Id && e.Usuario != null && e.Usuario.Activo)
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre }).ToListAsync();
        var ids = alumnos.Select(a => a.Id).ToList();
        var anio = curso.AnioAcademico;

        // Asistencia del año, por día
        var ini = DateTime.SpecifyKind(new DateTime(anio, 1, 1), DateTimeKind.Utc);
        var fin = ini.AddYears(1);
        var asis = await db.Asistencias.AsNoTracking().Where(a => ids.Contains(a.EstudianteId) && a.Fecha >= ini && a.Fecha < fin)
            .Select(a => new { a.EstudianteId, a.Fecha, a.Estado }).ToListAsync();

        // Días de clase que quedan hasta el término de clases (calendario de la región)
        var finClases = await CalendarioEscolar.FinClasesAsync(db, curso.ColegioId, anio);
        var restantes = finClases is DateOnly f && f > hoy ? await CalendarioEscolar.DiasDeClaseAsync(db, curso.ColegioId, hoy.AddDays(1), f) : 0;

        // Notas: promedio final de cada asignatura (agrupadas por nombre, igual que el libro)
        var asigs = await db.Asignaturas.AsNoTracking().Where(a => a.CursoId == curso.Id).Select(a => new { a.Id, a.Nombre }).ToListAsync();
        var nombreDe = asigs.ToDictionary(a => a.Id, a => a.Nombre);
        var asigIds = asigs.Select(a => a.Id).ToList();
        var notas = await db.Calificaciones.AsNoTracking().Where(c => asigIds.Contains(c.AsignaturaId) && ids.Contains(c.EstudianteId))
            .Select(c => new { c.EstudianteId, c.AsignaturaId, c.Nota, Pond = c.Evaluacion != null ? c.Evaluacion.Ponderacion : 1m }).ToListAsync();

        var lista = new List<Estado>();
        foreach (var a in alumnos)
        {
            var dias = asis.Where(x => x.EstudianteId == a.Id).GroupBy(x => x.Fecha.Date).ToList();
            var pres = dias.Count(g => g.Any(x => x.Estado is EstadoAsistencia.Presente or EstadoAsistencia.Atrasado));
            decimal? pct = dias.Count > 0 ? Pct(pres, dias.Count) : null;
            decimal? siNoFalta = dias.Count > 0 && restantes > 0 ? Pct(pres + restantes, dias.Count + restantes) : null;
            var riesgoAsis = pct is decimal p && !CumpleAsistencia(p, reglas);
            var alcanza = riesgoAsis && siNoFalta is decimal s && CumpleAsistencia(s, reglas);
            var reiterada = pct is decimal q && !riesgoAsis && q < 90m;

            var proms = new Dictionary<string, decimal>();
            foreach (var g in notas.Where(n => n.EstudianteId == a.Id).GroupBy(n => Csv.Clave(nombreDe[n.AsignaturaId])))
            {
                var nombre = nombreDe[g.First().AsignaturaId];
                var peso = g.Sum(x => x.Pond > 0 ? x.Pond : 1m);
                proms[nombre] = R1(g.Sum(x => x.Nota * (x.Pond > 0 ? x.Pond : 1m)) / peso);
            }
            var inciden = proms.Where(kv => !NoIncide(kv.Key, reglas)).ToList();
            decimal? general = inciden.Count > 0 ? R1(inciden.Average(kv => kv.Value)) : null;
            var reprob = inciden.Where(kv => kv.Value < reglas.NotaMinima).Select(kv => kv.Key).OrderBy(x => x).ToList();
            var cumpleNotas = reprob.Count == 0
                || (reprob.Count == 1 && general >= reglas.PromedioUnaReprobada)
                || (reprob.Count == 2 && general >= reglas.PromedioDosReprobadas);

            lista.Add(new Estado(a.Id, a.N, pct, dias.Count, dias.Count - pres, restantes, siNoFalta,
                proms, general, reprob, riesgoAsis, inciden.Count > 0 && !cumpleNotas, alcanza, reiterada));
        }
        return lista.OrderBy(x => x.Nombre).ToList();
    }
}
