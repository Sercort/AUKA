using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Services;

/// <summary>
/// Calendario de AUKA para cada persona: feriados nacionales + calendario escolar de su región (lo carga el dueño
/// de la plataforma) + fechas propias del colegio u organización. Cada uno ve solo lo que le corresponde.
/// </summary>
public static class CalendarioEscolar
{
    /// <summary>Las 16 regiones de Chile, de norte a sur.</summary>
    public static readonly string[] Regiones =
    {
        "Arica y Parinacota", "Tarapacá", "Antofagasta", "Atacama", "Coquimbo", "Valparaíso", "Metropolitana",
        "O'Higgins", "Maule", "Ñuble", "Biobío", "La Araucanía", "Los Ríos", "Los Lagos", "Aysén", "Magallanes"
    };

    public static readonly string[] TiposFecha = { "Actividad", "Acto", "Jornada", "Reunión", "Sin clases" };

    /// <summary>
    /// Feriados nacionales (Ley 2.977 y sus modificaciones). Cada año nuevo se agrega aquí cuando se publica el listado oficial.
    /// 2027: 17 feriados nacionales. No incluye feriados regionales (Arica 7-jun, Chillán 20-ago).
    /// </summary>
    private static readonly Dictionary<DateOnly, string> Feriados = new()
    {
        [new(2026, 12, 8)] = "Inmaculada Concepción",
        [new(2026, 12, 25)] = "Navidad",
        [new(2027, 1, 1)] = "Año Nuevo",
        [new(2027, 3, 26)] = "Viernes Santo",
        [new(2027, 3, 27)] = "Sábado Santo",
        [new(2027, 5, 1)] = "Día Nacional del Trabajo",
        [new(2027, 5, 21)] = "Día de las Glorias Navales",
        [new(2027, 6, 21)] = "Día Nacional de los Pueblos Indígenas",
        [new(2027, 6, 28)] = "San Pedro y San Pablo",
        [new(2027, 7, 16)] = "Virgen del Carmen",
        [new(2027, 8, 15)] = "Asunción de la Virgen",
        [new(2027, 9, 17)] = "Feriado adicional de Fiestas Patrias",
        [new(2027, 9, 18)] = "Independencia Nacional",
        [new(2027, 9, 19)] = "Glorias del Ejército",
        [new(2027, 10, 11)] = "Encuentro de Dos Mundos",
        [new(2027, 10, 31)] = "Día de las Iglesias Evangélicas y Protestantes",
        [new(2027, 11, 1)] = "Día de Todos los Santos",
        [new(2027, 12, 8)] = "Inmaculada Concepción",
        [new(2027, 12, 25)] = "Navidad",
    };

    public static bool EsFeriado(DateOnly d) => Feriados.ContainsKey(d);

    /// <summary>
    /// Días de clase entre dos fechas (ambas incluidas) según el calendario: solo lunes a viernes,
    /// sin feriados, sin vacaciones de invierno de la región y sin los días que el colegio marcó "Sin clases".
    /// Un día de actividad con alumnos/as (ej: aniversario) sí cuenta como día de clase.
    /// </summary>
    public static async Task<int> DiasDeClaseAsync(ApplicationDbContext db, int colegioId, DateOnly desde, DateOnly hasta)
    {
        if (hasta < desde) return 0;
        var region = await db.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.Region).FirstOrDefaultAsync();
        var cal = region == null ? null : await db.CalendariosRegionales.AsNoTracking().FirstOrDefaultAsync(c => c.Region == region && c.Anio == desde.Year);
        // Sin sesión (aviso de las 00:00) no hay colegio en el filtro: se filtra a mano por colegioId
        var sinClases = await db.FechasColegio.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.ColegioId == colegioId && f.Tipo == "Sin clases" && f.Fecha <= hasta && (f.FechaFin ?? f.Fecha) >= desde)
            .Select(f => new { f.Fecha, f.FechaFin }).ToListAsync();
        var n = 0;
        for (var d = desde; d <= hasta; d = d.AddDays(1))
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || Feriados.ContainsKey(d)) continue;
            if (cal?.InicioVacacionesInvierno != null && cal.FinVacacionesInvierno != null && d >= cal.InicioVacacionesInvierno && d <= cal.FinVacacionesInvierno) continue;
            if (sinClases.Any(f => d >= f.Fecha && d <= (f.FechaFin ?? f.Fecha))) continue;
            n++;
        }
        return n;
    }

    /// <summary>Último día de clases del año según el calendario de la región del colegio (null si no está cargado).</summary>
    public static async Task<DateOnly?> FinClasesAsync(ApplicationDbContext db, int colegioId, int anio)
    {
        var region = await db.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.Region).FirstOrDefaultAsync();
        if (region == null) return null;
        return await db.CalendariosRegionales.AsNoTracking().Where(c => c.Region == region && c.Anio == anio).Select(c => c.FinClases).FirstOrDefaultAsync();
    }

    /// <summary>Un día con algo. Tipo: feriado | regional | colegio | aniversario</summary>
    public sealed record Item(DateOnly Fecha, string Titulo, string Tipo, int? Id = null, bool SoloPersonal = false);

    /// <summary>Días de celebración de un aniversario dentro del rango (el primero dice cuántos años cumple).</summary>
    public static IEnumerable<Item> Aniversario(DateOnly fundacion, int dias, string nombre, DateOnly desde, DateOnly hasta)
    {
        dias = Math.Clamp(dias, 1, 14);
        for (var y = desde.Year - 1; y <= hasta.Year; y++)
        {
            if (y <= fundacion.Year) continue;
            var dia = fundacion.Month == 2 && fundacion.Day == 29 && !DateTime.IsLeapYear(y) ? 28 : fundacion.Day;
            var ini = new DateOnly(y, fundacion.Month, dia);
            for (var k = 0; k < dias; k++)
            {
                var d = ini.AddDays(k);
                if (d < desde || d > hasta) continue;
                // El primer día dice cuántos años cumple; los demás, solo que es la celebración
                yield return new Item(d, k == 0 ? $"🎉 Aniversario de {nombre} ({y - fundacion.Year} años)"
                    : dias >= 7 ? $"🎈 Semana de aniversario de {nombre}" : $"🎈 Celebración de aniversario de {nombre}", "aniversario");
            }
        }
    }

    /// <summary>Quién NO ve las fechas marcadas "solo personal".</summary>
    public static bool EsFamiliaOPaciente(System.Security.Claims.ClaimsPrincipal u) =>
        u.IsInRole("Apoderado") || u.IsInRole("Estudiante");

    /// <summary>Todo lo de un rango de fechas para el colegio u organización de la persona.</summary>
    public static async Task<List<Item>> ItemsAsync(ApplicationDbContext db, int colegioId, DateOnly desde, DateOnly hasta, bool verSoloPersonal)
    {
        var items = Feriados.Where(f => f.Key >= desde && f.Key <= hasta).Select(f => new Item(f.Key, f.Value, "feriado")).ToList();

        var col = await db.Colegios.AsNoTracking().Where(c => c.Id == colegioId)
            .Select(c => new { c.Region, c.FechaAniversario, c.DiasAniversario, c.Nombre, c.TipoOrganizacion }).FirstOrDefaultAsync();

        // Aniversario de AUKA (lo fija el dueño de la plataforma): lo ven todos
        var auka = await db.ConfigPlataforma.AsNoTracking().FirstOrDefaultAsync();
        if (auka?.AniversarioAuka is DateOnly aa) items.AddRange(Aniversario(aa, auka.DiasAniversarioAuka, "AUKA", desde, hasta));
        if (col == null) return items;

        // Calendario escolar de la región (solo colegios)
        if (col.Region != null && Vocabulario.Para(col.TipoOrganizacion).EsColegio)
        {
            var cals = await db.CalendariosRegionales.AsNoTracking()
                .Where(c => c.Region == col.Region && c.Anio >= desde.Year && c.Anio <= hasta.Year).ToListAsync();
            foreach (var c in cals)
            {
                void Add(DateOnly? f, string t) { if (f != null && f >= desde && f <= hasta) items.Add(new Item(f.Value, t, "regional")); }
                Add(c.IngresoProfesores, "Ingreso de profesores");
                Add(c.InicioClases, "Inicio de clases");
                Add(c.FinPrimerSemestre, "Último día del primer semestre");
                if (c.InicioVacacionesInvierno != null && c.FinVacacionesInvierno != null)
                    for (var d = c.InicioVacacionesInvierno.Value; d <= c.FinVacacionesInvierno.Value; d = d.AddDays(1))
                        if (d >= desde && d <= hasta && d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                            items.Add(new Item(d, "Vacaciones de invierno", "regional"));
                Add(c.FinClases, "Término de clases");
            }
        }

        // Aniversario del colegio u organización: dura los días que eligió el administrador
        if (col.FechaAniversario is DateOnly an) items.AddRange(Aniversario(an, col.DiasAniversario, col.Nombre, desde, hasta));

        // Fechas propias
        var propias = await db.FechasColegio.AsNoTracking()
            .Where(f => f.ColegioId == colegioId && f.Fecha <= hasta && (f.FechaFin ?? f.Fecha) >= desde && (verSoloPersonal || !f.SoloPersonal))
            .ToListAsync();
        foreach (var f in propias)
            for (var d = f.Fecha; d <= (f.FechaFin ?? f.Fecha); d = d.AddDays(1))
                if (d >= desde && d <= hasta) items.Add(new Item(d, f.Tipo == "Actividad" ? f.Titulo : $"{f.Tipo}: {f.Titulo}", "colegio", f.Id, f.SoloPersonal));

        return items.OrderBy(i => i.Fecha).ThenBy(i => i.Tipo).ToList();
    }
}
