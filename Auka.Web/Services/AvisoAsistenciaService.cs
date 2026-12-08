using System.Globalization;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Controllers;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Services;

/// <summary>
/// Aviso de asistencia, solo en la plataforma (sin correo diario), al alumno/a y a sus apoderados/as:
/// - Cada día, pasadas las 00:00 (hora de Chile): cómo le fue el día hábil anterior (asistió, llegó atrasado/a o faltó).
/// - El día 1 de cada mes: resumen del mes anterior con las faltas exactas, la asistencia del año y los días de clase
///   que quedan del semestre o del año. Nunca dice "cuántos días puede faltar".
/// La asistencia se cuenta por día, igual que el Decreto 67 (un día cuenta presente si estuvo en alguna clase).
/// </summary>
public class AvisoAsistenciaService : BackgroundService
{
    private const string ClaveDiario = "AvisoAsistenciaDiario";
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<AvisoAsistenciaService> _log;
    private static readonly CultureInfo Cl = new("es-CL");

    public AvisoAsistenciaService(IServiceScopeFactory scopes, ILogger<AvisoAsistenciaService> log) { _scopes = scopes; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken); } catch (TaskCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RevisarAsync(stoppingToken); }
            catch (Exception ex) { _log.LogWarning(ex, "Falló el aviso diario de asistencia."); }
            try { await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken); } catch (TaskCanceledException) { break; }
        }
    }

    private static TimeZoneInfo ZonaChile()
    {
        foreach (var id in new[] { "America/Santiago", "Pacific SA Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { /* prueba el siguiente */ }
        }
        return TimeZoneInfo.Local;
    }

    private async Task RevisarAsync(CancellationToken ct)
    {
        var zona = ZonaChile();
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zona));
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var reg = await db.RegistrosTarea.FirstOrDefaultAsync(r => r.Clave == ClaveDiario, ct);
        if (reg != null && DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(reg.UltimaEjecucionUtc, DateTimeKind.Utc), zona)) >= hoy) return;
        // Primera vez (recién instalado): se marca y se parte mañana, para no mandar avisos de días viejos
        if (reg == null)
        {
            db.RegistrosTarea.Add(new RegistroTarea { Clave = ClaveDiario, UltimaEjecucionUtc = DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
            return;
        }

        var colegios = await db.Colegios.IgnoreQueryFilters().AsNoTracking().Where(c => c.Activo).Select(c => c.Id).ToListAsync(ct);
        var ayer = hoy.AddDays(-1);
        var total = 0;
        foreach (var col in colegios)
        {
            if (ayer.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) total += await DiarioAsync(db, col, ayer, ct);
            if (hoy.Day == 1) total += await MensualAsync(db, col, hoy, ct);
        }
        total += await RecordatoriosCitacionAsync(db, hoy, ct);
        total += await RecordatoriosReunionAsync(db, hoy, ct);
        await Auka.Web.Controllers.KarinController.RecordatoriosAsync(db);
        reg.UltimaEjecucionUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        if (total > 0) _log.LogInformation("Avisos de asistencia enviados: {Total}", total);
    }

    private sealed record Familia(int EstudianteId, int UsuarioId, string Nombre, bool AccesoPropio, List<int> Apoderados);

    private static async Task<Dictionary<int, Familia>> FamiliasAsync(ApplicationDbContext db, int colegioId, List<int> ids, CancellationToken ct) =>
        (await db.Estudiantes.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.ColegioId == colegioId && ids.Contains(e.Id) && e.Usuario != null && e.Usuario.Activo)
            .Select(e => new { e.Id, e.UsuarioId, e.Usuario!.Nombre, e.AccesoPropio, Apo = e.Apoderados.Where(a => a.Apoderado != null).Select(a => a.Apoderado!.UsuarioId).ToList() })
            .ToListAsync(ct))
        .ToDictionary(e => e.Id, e => new Familia(e.Id, e.UsuarioId, e.Nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? e.Nombre, e.AccesoPropio, e.Apo.Distinct().ToList()));

    private static void Avisar(ApplicationDbContext db, int colegioId, Familia f, string titulo, string paraAlumno, string paraFamilia, string enlaceAlumno, string enlaceFamilia)
    {
        if (f.AccesoPropio)
            db.Notificaciones.Add(new Notificacion { ColegioId = colegioId, UsuarioId = f.UsuarioId, Titulo = titulo, Mensaje = paraAlumno, Enlace = enlaceAlumno, CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
        foreach (var a in f.Apoderados)
            db.Notificaciones.Add(new Notificacion { ColegioId = colegioId, UsuarioId = a, Titulo = titulo, Mensaje = paraFamilia, Enlace = enlaceFamilia, CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo });
    }

    /// <summary>
    /// Recordatorio de las citaciones formales del colegio que son mañana: al apoderado/a (en AUKA y por correo)
    /// y a quien citó. El correo queda en la cola de reintentos, que lo envía en los próximos minutos.
    /// </summary>
    private static async Task<int> RecordatoriosCitacionAsync(ApplicationDbContext db, DateOnly hoy, CancellationToken ct)
    {
        var manana = hoy.AddDays(1);
        var citas = await db.Citaciones.IgnoreQueryFilters()
            .Where(c => c.Origen == "Colegio" && c.Fecha == manana && !c.RecordatorioEnviado
                        && (c.Estado == EstadoCitacion.Pendiente || c.Estado == EstadoCitacion.Confirmada))
            .ToListAsync(ct);
        if (citas.Count == 0) return 0;
        var n = 0;
        foreach (var c in citas)
        {
            var nombre = await db.Estudiantes.IgnoreQueryFilters().AsNoTracking().Where(e => e.Id == c.EstudianteId)
                .Select(e => e.Usuario!.Nombre + " " + e.Usuario.Apellido).FirstOrDefaultAsync(ct) ?? "su pupilo/a";
            var apoderados = await db.EstudiantesApoderados.IgnoreQueryFilters().AsNoTracking()
                .Where(v => v.EstudianteId == c.EstudianteId && v.Apoderado != null).Select(v => v.Apoderado!.UsuarioId).Distinct().ToListAsync(ct);
            var usuarios = await db.Usuarios.IgnoreQueryFilters().AsNoTracking().Where(u => apoderados.Contains(u.Id) && u.Activo).ToListAsync(ct);
            var cuando = "mañana " + manana.ToString("dddd d 'de' MMMM", Cl) + (c.Hora.HasValue ? " a las " + c.Hora.Value.ToString("HH:mm") : "")
                + (string.IsNullOrEmpty(c.Lugar) ? "" : ", en " + c.Lugar);
            foreach (var u in usuarios)
            {
                var destinos = NotificacionService.Destinos(u);
                db.Notificaciones.Add(new Notificacion
                {
                    ColegioId = c.ColegioId, UsuarioId = u.Id, Titulo = "⏰ Recordatorio: citación del colegio",
                    Mensaje = $"Tienes una citación obligatoria {cuando} (alumno/a: {nombre}). Motivo: {c.Motivo}."
                        + (c.Estado == EstadoCitacion.Pendiente ? " Aún no confirmas tu asistencia." : ""),
                    Enlace = "/CitacionFormal/Familia?estudianteId=" + c.EstudianteId, CreadaEnUtc = DateTime.UtcNow,
                    CorreoDestino = string.Join(";", destinos),
                    // Sin sesión web el correo no se envía aquí: se deja en la cola de reintentos (cada 5 minutos)
                    EstadoCorreo = destinos.Count == 0 ? EstadoEnvioCorreo.SinCorreo : EstadoEnvioCorreo.Fallido
                });
            }
            db.Notificaciones.Add(new Notificacion
            {
                ColegioId = c.ColegioId, UsuarioId = c.CreadaPorId, Titulo = "⏰ Mañana tienes una citación",
                Mensaje = $"Citación con el apoderado/a de {nombre}, {cuando}. Motivo: {c.Motivo}." + (c.Estado == EstadoCitacion.Pendiente ? " El apoderado/a aún no confirma." : " Ya confirmó."),
                Enlace = $"/Cursos/Ficha/{c.EstudianteId}#citaciones", CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo
            });
            c.RecordatorioEnviado = true;
            n++;
        }
        await db.SaveChangesAsync(ct);
        return n;
    }

    /// <summary>Recordatorio de las reuniones de apoderados/as de mañana: a las familias del curso (en AUKA y por correo, por la cola de reintentos).</summary>
    private static async Task<int> RecordatoriosReunionAsync(ApplicationDbContext db, DateOnly hoy, CancellationToken ct)
    {
        var desde = HoraChile.AUtc(hoy.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var hasta = HoraChile.AUtc(hoy.AddDays(2).ToDateTime(TimeOnly.MinValue));
        var reuniones = await db.ReunionesApoderados.IgnoreQueryFilters()
            .Where(r => r.Estado == EstadoReunion.Programada && !r.RecordatorioEnviado && r.FechaHoraUtc >= desde && r.FechaHoraUtc < hasta).ToListAsync(ct);
        var n = 0;
        foreach (var r in reuniones)
        {
            var usuarios = await db.EstudiantesApoderados.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Estudiante != null && x.Estudiante.CursoId == r.CursoId && x.Apoderado != null && x.Apoderado.Usuario != null && x.Apoderado.Usuario.Activo)
                .Select(x => x.Apoderado!.Usuario!).ToListAsync(ct);
            foreach (var u in usuarios.GroupBy(u => u.Id).Select(g => g.First()))
            {
                var destinos = NotificacionService.Destinos(u);
                db.Notificaciones.Add(new Notificacion
                {
                    ColegioId = r.ColegioId, UsuarioId = u.Id, Titulo = "⏰ Mañana es la reunión de apoderados",
                    Mensaje = $"{r.Titulo}: mañana a las {HoraChile.ALocal(r.FechaHoraUtc):HH:mm}" + (r.Lugar != null ? $", en {r.Lugar}." : ", en línea."),
                    Enlace = "/Reuniones/Familia", CreadaEnUtc = DateTime.UtcNow,
                    CorreoDestino = destinos.Count > 0 ? string.Join(";", destinos) : null,
                    EstadoCorreo = destinos.Count == 0 ? EstadoEnvioCorreo.SinCorreo : EstadoEnvioCorreo.Fallido
                });
                n++;
            }
            r.RecordatorioEnviado = true;
        }
        if (reuniones.Count > 0) await db.SaveChangesAsync(ct);
        return n;
    }

    /// <summary>Aviso del día: solo alumnos/as con lista ese día.</summary>
    private static async Task<int> DiarioAsync(ApplicationDbContext db, int colegioId, DateOnly dia, CancellationToken ct)
    {
        var f = AsistenciaController.DiaUtc(dia);
        var regs = await db.Asistencias.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.Fecha == f && a.Estudiante != null && a.Estudiante.ColegioId == colegioId)
            .Select(a => new { a.EstudianteId, a.Estado }).ToListAsync(ct);
        if (regs.Count == 0) return 0;
        var porAlumno = regs.GroupBy(r => r.EstudianteId).ToDictionary(g => g.Key, g => g.Select(x => x.Estado).ToList());
        var fam = await FamiliasAsync(db, colegioId, porAlumno.Keys.ToList(), ct);
        var fecha = dia.ToString("dddd d 'de' MMMM", Cl);
        var n = 0;
        foreach (var (id, estados) in porAlumno)
        {
            if (!fam.TryGetValue(id, out var fa)) continue;
            var vino = estados.Any(e => e is EstadoAsistencia.Presente or EstadoAsistencia.Atrasado);
            var atraso = estados.Any(e => e == EstadoAsistencia.Atrasado);
            var (tit, al, apo) = !vino
                ? ("❌ Inasistencia · " + dia.ToString("dd-MM"), $"El {fecha} no asististe a clases. Si fue por salud u otro motivo, pide a tu apoderado/a que envíe el justificativo.",
                    $"El {fecha} {fa.Nombre} no asistió a clases. Si fue por salud u otro motivo, envía el justificativo al colegio.")
                : atraso
                    ? ("⏰ Atraso · " + dia.ToString("dd-MM"), $"El {fecha} llegaste atrasado/a a clases.", $"El {fecha} {fa.Nombre} llegó atrasado/a a clases.")
                    : ("✅ Asistencia · " + dia.ToString("dd-MM"), $"El {fecha} asististe a clases. ¡Bien!", $"El {fecha} {fa.Nombre} asistió a clases.");
            Avisar(db, colegioId, fa, tit, al, apo, "/SituacionFinal/Mia", "/Familia?hijo=" + id);
            n++;
        }
        await db.SaveChangesAsync(ct);
        return n;
    }

    /// <summary>Resumen del mes anterior, el día 1.</summary>
    private static async Task<int> MensualAsync(ApplicationDbContext db, int colegioId, DateOnly hoy, CancellationToken ct)
    {
        var iniMes = hoy.AddMonths(-1);
        var anio = iniMes.Year;
        var desdeAnio = AsistenciaController.DiaUtc(new DateOnly(anio, 1, 1)).AddHours(-12);
        var hastaMes = AsistenciaController.DiaUtc(hoy).AddHours(-12);
        var regs = await db.Asistencias.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.Fecha >= desdeAnio && a.Fecha < hastaMes && a.Estudiante != null && a.Estudiante.ColegioId == colegioId)
            .Select(a => new { a.EstudianteId, a.Fecha, a.Estado }).ToListAsync(ct);
        var delMes = regs.Where(r => DateOnly.FromDateTime(r.Fecha) >= iniMes).Select(r => r.EstudianteId).Distinct().ToList();
        if (delMes.Count == 0) return 0;
        var fam = await FamiliasAsync(db, colegioId, delMes, ct);

        // Días de clase que quedan: hasta el fin del primer período si aún no termina; si no, hasta el término del año
        var reglas = await db.ReglasPromocion.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(r => r.ColegioId == colegioId, ct) ?? Promocion.Decreto67();
        var finAnio = await CalendarioEscolar.FinClasesAsync(db, colegioId, anio);
        DateOnly? fin; string queda;
        if (reglas.FinPeriodo1 is DateOnly p1 && p1 >= hoy) { fin = p1; queda = "del " + Promocion.NombrePeriodo(reglas, 1).ToLower(); }
        else if (reglas.Regimen == "Trimestral" && reglas.FinPeriodo2 is DateOnly p2 && p2 >= hoy) { fin = p2; queda = "del " + Promocion.NombrePeriodo(reglas, 2).ToLower(); }
        else { fin = finAnio; queda = "del año escolar"; }
        var restantes = fin is DateOnly fd && fd >= hoy ? await CalendarioEscolar.DiasDeClaseAsync(db, colegioId, hoy, fd) : (int?)null;
        var mes = iniMes.ToString("MMMM", Cl);
        var n = 0;
        foreach (var id in delMes)
        {
            if (!fam.TryGetValue(id, out var fa)) continue;
            var dias = regs.Where(r => r.EstudianteId == id).GroupBy(r => r.Fecha.Date).ToList();
            var diasMes = dias.Where(g => DateOnly.FromDateTime(g.Key) >= iniMes).ToList();
            var faltasMes = diasMes.Count(g => !g.Any(x => x.Estado is EstadoAsistencia.Presente or EstadoAsistencia.Atrasado));
            var presAnio = dias.Count(g => g.Any(x => x.Estado is EstadoAsistencia.Presente or EstadoAsistencia.Atrasado));
            var pct = Promocion.Pct(presAnio, dias.Count);
            var cola = " Asistencia del año: " + pct.ToString("0.#", Cl) + "%." + (restantes is int r ? $" Quedan {r} días de clases {queda}." : "")
                + (Promocion.CumpleAsistencia(pct, reglas) ? "" : $" Está bajo {reglas.AsistenciaMinima:0}%: conversa con el profesor/a jefe para ver cómo apoyar.");
            Avisar(db, colegioId, fa, $"📅 Resumen de asistencia de {mes}",
                (faltasMes == 0 ? $"En {mes} no faltaste ningún día ({diasMes.Count} días con clases)." : $"En {mes} faltaste {faltasMes} de {diasMes.Count} días con clases.") + cola.Replace("conversa con el profesor/a jefe", "conversa con tu profesor/a jefe"),
                (faltasMes == 0 ? $"En {mes}, {fa.Nombre} no faltó ningún día ({diasMes.Count} días con clases)." : $"En {mes}, {fa.Nombre} faltó {faltasMes} de {diasMes.Count} días con clases.") + cola,
                "/SituacionFinal/Mia", "/SituacionFinal/Mia?estudianteId=" + id);
            n++;
        }
        await db.SaveChangesAsync(ct);
        return n;
    }
}
