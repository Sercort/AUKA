using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Ley 21.643 (Ley Karin) · acoso laboral, acoso sexual y violencia en el trabajo, también la que viene de apoderados/as o alumnos/as.
/// - Cualquier persona del personal puede denunciar desde AUKA; quien la recibe en persona la registra (acta).
/// - La ven solo el encargado/a Ley Karin y el director/a (nunca la persona denunciada). Si no hay ninguno, el administrador/a del colegio.
/// - AUKA ordena los plazos y deja todo por escrito; los trámites con la Dirección del Trabajo se hacen en el portal MiDT.
/// </summary>
[Authorize]
public class KarinController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public KarinController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private static string? Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }

    public static readonly (string Clave, string Texto)[] MedidasResguardo =
    {
        ("espacios", "Separar los espacios físicos de las personas involucradas"),
        ("jornada", "Cambiar o redistribuir la jornada de trabajo"),
        ("psicologica", "Atención psicológica temprana (mutualidad o ISL)"),
        ("contacto", "Evitar el contacto o la comunicación directa entre las partes"),
        ("otra", "Otra medida (se describe abajo)"),
    };

    public static string TipoTexto(TipoKarin t) => t switch
    {
        TipoKarin.AcosoSexual => "Acoso sexual",
        TipoKarin.ViolenciaTrabajo => "Violencia en el trabajo",
        _ => "Acoso laboral"
    };
    public static string OrigenTexto(OrigenKarin o) => o switch
    {
        OrigenKarin.Apoderado => "Un apoderado/a", OrigenKarin.Alumno => "Un alumno/a", OrigenKarin.Otra => "Otra persona externa", _ => "Una persona del colegio"
    };
    public static string EstadoTexto(EstadoKarin e) => e switch
    {
        EstadoKarin.Recibida => "Recibida", EstadoKarin.EnInvestigacion => "En investigación del colegio", EstadoKarin.DerivadaDT => "Derivada a la Dirección del Trabajo",
        EstadoKarin.InformeListo => "Informe listo", EstadoKarin.EnviadaDT => "Informe enviado a la DT", EstadoKarin.MedidasAplicadas => "Medidas aplicadas", _ => "Cerrada"
    };

    // ------------------------------------------------------------------ Plazos
    public static DateOnly SumarHabiles(DateOnly desde, int n)
    {
        var d = desde; var k = 0;
        while (k < n)
        {
            d = d.AddDays(1);
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !CalendarioEscolar.EsFeriado(d)) k++;
        }
        return d;
    }
    private static DateOnly Dia(DateTime utc) => DateOnly.FromDateTime(HoraChile.ALocal(utc));
    public static DateOnly Hoy => DateOnly.FromDateTime(HoraChile.ALocal(DateTime.UtcNow));

    public sealed record Plazo(string Etapa, string Que, DateOnly? Vence, DateOnly? Hecho);

    /// <summary>Las etapas con su fecha límite y si ya se cumplieron.</summary>
    public static List<Plazo> Plazos(DenunciaKarin d)
    {
        var r = Dia(d.RecibidaUtc);
        var l = new List<Plazo>
        {
            new("1", "Medidas de resguardo y decidir quién investiga (aviso o derivación a la DT)", SumarHabiles(r, 3),
                d.MedidasUtc != null && d.DecisionUtc != null && d.AvisoDtFecha != null ? d.AvisoDtFecha : null),
        };
        if (d.InvestigaColegio == false)
        {
            l.Add(new("2", "La Dirección del Trabajo investiga (30 días hábiles)", SumarHabiles(r, 30), d.PronunciamientoDtFecha));
        }
        else
        {
            l.Add(new("2", "Investigación del colegio e informe (30 días hábiles desde la denuncia)", SumarHabiles(r, 30), d.InformeUtc != null ? Dia(d.InformeUtc.Value) : null));
            l.Add(new("3", "Enviar el informe a la Dirección del Trabajo (2 días hábiles)", d.InformeUtc != null ? SumarHabiles(Dia(d.InformeUtc.Value), 2) : null, d.EnvioDtFecha));
            DateOnly? venceDt = d.EnvioDtFecha != null ? SumarHabiles(d.EnvioDtFecha.Value, 30) : null;
            l.Add(new("4", "Pronunciamiento de la DT (30 días hábiles; si no responde, el informe queda válido)", venceDt,
                d.PronunciamientoDtFecha ?? (venceDt != null && Hoy > venceDt ? venceDt : null)));
        }
        DateOnly? base15 = d.PronunciamientoDtFecha;
        if (base15 == null && d.InvestigaColegio != false && d.EnvioDtFecha != null)
        {
            var v = SumarHabiles(d.EnvioDtFecha.Value, 30);
            if (Hoy > v) base15 = v;
        }
        l.Add(new(d.InvestigaColegio == false ? "3" : "5", "Aplicar las medidas o sanciones e informar a ambas partes (15 días corridos)", base15?.AddDays(15),
            d.MedidasFinalesFecha != null && d.InformadoPartesFecha != null ? d.InformadoPartesFecha : null));
        return l;
    }

    public static Plazo? Siguiente(DenunciaKarin d) => d.Estado == EstadoKarin.Cerrada ? null : Plazos(d).FirstOrDefault(p => p.Hecho == null);

    // ------------------------------------------------------------------ Quién recibe
    /// <summary>Encargado/a Ley Karin y director/a(s) del colegio; si no hay ninguno, el administrador/a. Nunca la persona denunciada.</summary>
    public static async Task<List<int>> ReceptoresAsync(ApplicationDbContext db, int colegioId, int? denunciadoId)
    {
        var encargado = await db.Colegios.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == colegioId).Select(c => c.EncargadoKarinId).FirstOrDefaultAsync();
        var ids = await db.Usuarios.IgnoreQueryFilters().AsNoTracking().Where(u => u.ColegioId == colegioId && u.Activo && u.Rol == RolUsuario.Director).Select(u => u.Id).ToListAsync();
        if (encargado != null) ids.Add(encargado.Value);
        ids = ids.Distinct().Where(i => i != denunciadoId).ToList();
        if (ids.Count == 0)
            ids = await db.Usuarios.IgnoreQueryFilters().AsNoTracking().Where(u => u.ColegioId == colegioId && u.Activo && u.Rol == RolUsuario.SuperAdmin && u.Id != denunciadoId).Select(u => u.Id).ToListAsync();
        return ids;
    }

    private async Task<bool> EsReceptorAsync(DenunciaKarin? d = null)
        => (await ReceptoresAsync(_context, ColegioId(), d?.DenunciadoUsuarioId)).Contains(UsuarioId());

    private bool PuedeNombrarEncargado => User.IsInRole("Director") || User.IsInRole("SuperAdmin");

    private async Task AvisarAsync(IEnumerable<int> usuarios, string titulo, string mensaje, string enlace, bool conCorreo)
    {
        var ids = usuarios.Distinct().ToList();
        var us = await _context.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id) && u.Activo).ToListAsync();
        foreach (var u in us)
        {
            var destinos = conCorreo ? NotificacionService.Destinos(u) : new List<string>();
            _context.Notificaciones.Add(new Notificacion
            {
                UsuarioId = u.Id, Titulo = titulo, Mensaje = mensaje, Enlace = enlace,
                CorreoDestino = destinos.Count > 0 ? string.Join(";", destinos) : null,
                EstadoCorreo = destinos.Count == 0 ? EstadoEnvioCorreo.SinCorreo : EstadoEnvioCorreo.Fallido
            });
        }
        await _context.SaveChangesAsync();
    }

    private void Nota(DenunciaKarin d, string texto)
        => _context.DenunciasKarinNotas.Add(new DenunciaKarinNota { DenunciaId = d.Id, AutorId = UsuarioId(), Utc = DateTime.UtcNow, Texto = texto.Length > 3000 ? texto[..3000] : texto });

    // ------------------------------------------------------------------ Pantallas
    public sealed record FilaVm(DenunciaKarin D, Plazo? Siguiente);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!Acceso.EsTrabajador(User)) return RedirectToAction("AccesoDenegado", "Account");
        var yo = UsuarioId(); var colegioId = ColegioId();
        var receptores = await ReceptoresAsync(_context, colegioId, null);
        var esReceptor = receptores.Contains(yo);
        var todas = esReceptor
            ? await _context.DenunciasKarin.AsNoTracking().Where(d => d.DenunciadoUsuarioId != yo).OrderByDescending(d => d.RecibidaUtc).ToListAsync()
            : new List<DenunciaKarin>();
        ViewBag.EsReceptor = esReceptor;
        ViewBag.Recibidas = todas.Select(d => new FilaVm(d, Siguiente(d))).ToList();
        ViewBag.Mias = await _context.DenunciasKarin.AsNoTracking().Where(d => d.DenuncianteId == yo).OrderByDescending(d => d.RecibidaUtc).ToListAsync();
        ViewBag.PuedeNombrar = PuedeNombrarEncargado;
        var col = await _context.Colegios.AsNoTracking().Where(c => c.Id == colegioId).Select(c => new { c.EncargadoKarinId }).FirstOrDefaultAsync();
        ViewBag.EncargadoId = col?.EncargadoKarinId;
        ViewBag.EncargadoNombre = col?.EncargadoKarinId == null ? null
            : await _context.Usuarios.AsNoTracking().Where(u => u.Id == col.EncargadoKarinId).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();
        ViewBag.Personal = PuedeNombrarEncargado ? await PersonalAsync() : new List<(int, string)>();
        ViewBag.Protocolos = await _context.DocumentosColegio.AsNoTracking().Where(d => d.Tipo == DocumentosController.TipoKarin).OrderBy(d => d.Titulo).Select(d => new { d.Id, d.Titulo }).ToListAsync();
        return View();
    }

    private async Task<List<(int Id, string Nombre)>> PersonalAsync()
    {
        var colegioId = ColegioId();
        var l = await _context.Usuarios.AsNoTracking()
            .Where(u => u.ColegioId == colegioId && u.Activo && u.Rol != RolUsuario.Apoderado && u.Rol != RolUsuario.Estudiante && u.Rol != RolUsuario.AdminPlataforma)
            .OrderBy(u => u.Apellido).ThenBy(u => u.Nombre).Select(u => new { u.Id, N = u.Nombre + " " + u.Apellido }).ToListAsync();
        return l.Select(x => (x.Id, x.N)).ToList();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Encargado(int? usuarioId)
    {
        if (!PuedeNombrarEncargado) return RedirectToAction("AccesoDenegado", "Account");
        var col = await _context.Colegios.FirstOrDefaultAsync(c => c.Id == ColegioId());
        if (col == null) return NotFound();
        if (usuarioId != null && !(await PersonalAsync()).Any(p => p.Id == usuarioId)) return BadRequest();
        col.EncargadoKarinId = usuarioId;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = usuarioId == null ? "Se quitó el encargado/a Ley Karin." : "Encargado/a Ley Karin nombrado/a. Recibirá las denuncias junto al director/a.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Nueva(bool enPersona = false)
    {
        if (!Acceso.EsTrabajador(User)) return RedirectToAction("AccesoDenegado", "Account");
        if (enPersona && !await EsReceptorAsync()) enPersona = false;
        ViewBag.EnPersona = enPersona;
        ViewBag.Personal = await PersonalAsync();
        ViewBag.Yo = await _context.Usuarios.AsNoTracking().Where(u => u.Id == UsuarioId()).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Nueva(bool enPersona, int? denuncianteId, string? denuncianteNombre, string? denuncianteCargo, bool esAfectado, string? afectadoNombre,
        OrigenKarin origen, int? denunciadoId, string? denunciadoNombre, string? denunciadoCargo, TipoKarin tipo, string? hechos, string? fechas, string? lugar, string? testigos)
    {
        if (!Acceso.EsTrabajador(User)) return RedirectToAction("AccesoDenegado", "Account");
        var yo = UsuarioId(); var colegioId = ColegioId();
        if (enPersona && !await EsReceptorAsync()) enPersona = false;
        var personal = await PersonalAsync();
        hechos = Corta(hechos, 8000);
        if (origen != OrigenKarin.Personal) denunciadoId = null;
        if (denunciadoId != null && !personal.Any(p => p.Id == denunciadoId)) denunciadoId = null;
        var nombreDenunciado = denunciadoId != null ? personal.First(p => p.Id == denunciadoId).Nombre : Corta(denunciadoNombre, 150);
        if (hechos == null || nombreDenunciado == null || !Enum.IsDefined(tipo) || !Enum.IsDefined(origen))
        {
            TempData["Error"] = "Escribe contra quién es la denuncia y qué pasó.";
            return RedirectToAction(nameof(Nueva), new { enPersona });
        }
        if (denunciadoId == yo) { TempData["Error"] = "No puedes denunciarte a ti mismo/a."; return RedirectToAction(nameof(Nueva), new { enPersona }); }

        string nombreDenunciante;
        int? idDenunciante;
        if (enPersona)
        {
            idDenunciante = denuncianteId != null && personal.Any(p => p.Id == denuncianteId) ? denuncianteId : null;
            nombreDenunciante = idDenunciante != null ? personal.First(p => p.Id == idDenunciante).Nombre : Corta(denuncianteNombre, 150) ?? "";
            if (nombreDenunciante.Length == 0) { TempData["Error"] = "Escribe quién hizo la denuncia."; return RedirectToAction(nameof(Nueva), new { enPersona }); }
        }
        else
        {
            idDenunciante = yo;
            nombreDenunciante = await _context.Usuarios.AsNoTracking().Where(u => u.Id == yo).Select(u => u.Nombre + " " + u.Apellido).FirstAsync();
        }

        var anio = Hoy.Year;
        var n = await _context.DenunciasKarin.CountAsync(d => d.Folio.StartsWith($"LK-{anio}-")) + 1;
        var d = new DenunciaKarin
        {
            Folio = $"LK-{anio}-{n:000}", RecibidaUtc = DateTime.UtcNow, EnPersona = enPersona, RegistradaPorId = yo,
            DenuncianteId = idDenunciante, DenuncianteNombre = nombreDenunciante, DenuncianteCargo = Corta(denuncianteCargo, 100),
            DenuncianteEsAfectado = esAfectado, AfectadoNombre = esAfectado ? null : Corta(afectadoNombre, 150),
            Origen = origen, DenunciadoUsuarioId = denunciadoId, DenunciadoNombre = nombreDenunciado, DenunciadoCargo = Corta(denunciadoCargo, 100),
            Tipo = tipo, Hechos = hechos, FechasHechos = Corta(fechas, 500), Lugar = Corta(lugar, 200), Testigos = Corta(testigos, 1000)
        };
        _context.DenunciasKarin.Add(d);
        await _context.SaveChangesAsync();
        Nota(d, enPersona ? $"Denuncia recibida en persona y registrada en AUKA (acta)." : "Denuncia ingresada en AUKA por la persona denunciante.");
        await _context.SaveChangesAsync();

        var receptores = (await ReceptoresAsync(_context, colegioId, denunciadoId)).Where(i => i != yo).ToList();
        await AvisarAsync(receptores, $"⚖️ Nueva denuncia Ley Karin {d.Folio}",
            $"Hay 3 días hábiles para adoptar medidas de resguardo y decidir si investiga el colegio o se deriva a la Dirección del Trabajo. Vence el {SumarHabiles(Dia(d.RecibidaUtc), 3):dd-MM-yyyy}.",
            $"/Karin/Ver/{d.Id}", conCorreo: true);
        TempData["SuccessMessage"] = enPersona
            ? $"Denuncia {d.Folio} registrada. Imprime el acta para que la firme la persona denunciante."
            : $"Tu denuncia {d.Folio} fue recibida con reserva. Te avisaremos de cada paso. También puedes denunciar directamente en la Inspección del Trabajo.";
        return RedirectToAction(nameof(Ver), new { id = d.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Ver(int id)
    {
        var d = await _context.DenunciasKarin.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return NotFound();
        var esReceptor = await EsReceptorAsync(d);
        if (!esReceptor && d.DenuncianteId != UsuarioId()) return RedirectToAction("AccesoDenegado", "Account");
        ViewBag.EsReceptor = esReceptor;
        ViewBag.Plazos = Plazos(d);
        if (esReceptor)
        {
            var notas = await _context.DenunciasKarinNotas.AsNoTracking().Where(n => n.DenunciaId == id).OrderBy(n => n.Utc).ToListAsync();
            var autores = notas.Select(n => n.AutorId).Distinct().ToList();
            var nom = await _context.Usuarios.AsNoTracking().Where(u => autores.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
            ViewBag.Notas = notas.Select(n => (n.Utc, nom.GetValueOrDefault(n.AutorId, "—"), n.Texto)).ToList();
            ViewBag.Archivos = await _context.DenunciasKarinArchivos.AsNoTracking().Where(a => a.DenunciaId == id).OrderBy(a => a.Utc).ToListAsync();
        }
        var col = await _context.Colegios.AsNoTracking().Where(c => c.Id == d.ColegioId).Select(c => new { c.Nombre, c.LogoRuta }).FirstOrDefaultAsync();
        ViewBag.Colegio = col?.Nombre; ViewBag.TieneLogo = col?.LogoRuta != null;
        return View(d);
    }

    private async Task<(DenunciaKarin? d, IActionResult? fallo)> CargarAsync(int id)
    {
        var d = await _context.DenunciasKarin.FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return (null, NotFound());
        if (!await EsReceptorAsync(d)) return (null, RedirectToAction("AccesoDenegado", "Account"));
        if (d.Estado == EstadoKarin.Cerrada) { TempData["Error"] = "La denuncia está cerrada."; return (null, RedirectToAction(nameof(Ver), new { id })); }
        return (d, null);
    }

    private static DateOnly? Fecha(string? s) => DateOnly.TryParse(s, out var f) && f <= Hoy.AddDays(1) && f.Year > 2023 ? f : null;

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Medidas(int id, string[]? medidas, string? detalle)
    {
        var (d, fallo) = await CargarAsync(id); if (d == null) return fallo!;
        var claves = (medidas ?? Array.Empty<string>()).Where(m => MedidasResguardo.Any(x => x.Clave == m)).Distinct().ToList();
        if (claves.Count == 0) { TempData["Error"] = "Marca al menos una medida de resguardo."; return RedirectToAction(nameof(Ver), new { id }); }
        if (claves.Contains("otra") && Corta(detalle, 2000) == null) { TempData["Error"] = "Describe la otra medida."; return RedirectToAction(nameof(Ver), new { id }); }
        d.Medidas = string.Join(",", claves); d.MedidasDetalle = Corta(detalle, 2000); d.MedidasUtc = DateTime.UtcNow;
        Nota(d, "Medidas de resguardo: " + string.Join("; ", claves.Select(c => MedidasResguardo.First(x => x.Clave == c).Texto)) + (d.MedidasDetalle != null ? ". " + d.MedidasDetalle : ""));
        await _context.SaveChangesAsync();
        if (d.DenuncianteId != null)
            await AvisarAsync(new[] { d.DenuncianteId.Value }, $"⚖️ Tu denuncia {d.Folio}: medidas de resguardo", "Se adoptaron medidas de resguardo. Entra para verlas.", $"/Karin/Ver/{d.Id}", conCorreo: false);
        TempData["SuccessMessage"] = "Medidas de resguardo guardadas.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decision(int id, bool investigaColegio, string? fechaAviso, string? investigador)
    {
        var (d, fallo) = await CargarAsync(id); if (d == null) return fallo!;
        if (d.MedidasUtc == null) { TempData["Error"] = "Primero registra las medidas de resguardo (la DT las pide en el aviso)."; return RedirectToAction(nameof(Ver), new { id }); }
        var f = Fecha(fechaAviso);
        if (f == null) { TempData["Error"] = "Indica la fecha en que hiciste el trámite en el portal MiDT."; return RedirectToAction(nameof(Ver), new { id }); }
        d.InvestigaColegio = investigaColegio; d.DecisionUtc = DateTime.UtcNow; d.AvisoDtFecha = f;
        d.Investigador = investigaColegio ? Corta(investigador, 150) : null;
        d.Estado = investigaColegio ? EstadoKarin.EnInvestigacion : EstadoKarin.DerivadaDT;
        Nota(d, investigaColegio
            ? $"El colegio investiga. Aviso de inicio a la DT el {f:dd-MM-yyyy}." + (d.Investigador != null ? $" Investiga: {d.Investigador}." : "")
            : $"Se derivó la denuncia a la Dirección del Trabajo el {f:dd-MM-yyyy}.");
        await _context.SaveChangesAsync();
        if (d.DenuncianteId != null)
            await AvisarAsync(new[] { d.DenuncianteId.Value }, $"⚖️ Tu denuncia {d.Folio}", investigaColegio ? "El colegio inició la investigación." : "La denuncia fue derivada a la Dirección del Trabajo.", $"/Karin/Ver/{d.Id}", conCorreo: false);
        TempData["SuccessMessage"] = "Decisión guardada.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Informe(int id, string? conclusiones, string? correctivas)
    {
        var (d, fallo) = await CargarAsync(id); if (d == null) return fallo!;
        if (d.InvestigaColegio != true) return RedirectToAction(nameof(Ver), new { id });
        d.Conclusiones = Corta(conclusiones, 8000); d.MedidasCorrectivas = Corta(correctivas, 3000);
        if (d.Conclusiones == null) { TempData["Error"] = "Escribe las conclusiones de la investigación."; return RedirectToAction(nameof(Ver), new { id }); }
        var primera = d.InformeUtc == null;
        d.InformeUtc ??= DateTime.UtcNow;
        if (d.Estado == EstadoKarin.EnInvestigacion) d.Estado = EstadoKarin.InformeListo;
        Nota(d, primera ? "Informe de investigación terminado." : "Informe de investigación corregido.");
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Informe guardado. Envíalo a la Dirección del Trabajo a más tardar el {SumarHabiles(Dia(d.InformeUtc.Value), 2):dd-MM-yyyy}.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnvioDt(int id, string? fecha)
    {
        var (d, fallo) = await CargarAsync(id); if (d == null) return fallo!;
        if (d.InformeUtc == null) return RedirectToAction(nameof(Ver), new { id });
        var f = Fecha(fecha); if (f == null) { TempData["Error"] = "Indica la fecha del envío."; return RedirectToAction(nameof(Ver), new { id }); }
        d.EnvioDtFecha = f; d.Estado = EstadoKarin.EnviadaDT;
        Nota(d, $"Informe enviado a la Dirección del Trabajo el {f:dd-MM-yyyy}.");
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Envío registrado. La DT tiene 30 días hábiles para pronunciarse.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pronunciamiento(int id, string? fecha)
    {
        var (d, fallo) = await CargarAsync(id); if (d == null) return fallo!;
        var f = Fecha(fecha); if (f == null) { TempData["Error"] = "Indica la fecha en que la DT se pronunció o te notificó."; return RedirectToAction(nameof(Ver), new { id }); }
        d.PronunciamientoDtFecha = f;
        Nota(d, $"Pronunciamiento o resultado de la Dirección del Trabajo recibido el {f:dd-MM-yyyy}.");
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Registrado. Hay 15 días corridos (hasta el {f.Value.AddDays(15):dd-MM-yyyy}) para aplicar las medidas e informar a las partes.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MedidasFinales(int id, string? medidas, string? fecha, string? fechaInformado)
    {
        var (d, fallo) = await CargarAsync(id); if (d == null) return fallo!;
        var f = Fecha(fecha); var fi = Fecha(fechaInformado);
        d.MedidasFinales = Corta(medidas, 3000);
        if (d.MedidasFinales == null || f == null || fi == null) { TempData["Error"] = "Escribe las medidas o sanciones, la fecha en que se aplicaron y la fecha en que se informó a ambas partes."; return RedirectToAction(nameof(Ver), new { id }); }
        d.MedidasFinalesFecha = f; d.InformadoPartesFecha = fi; d.Estado = EstadoKarin.MedidasAplicadas;
        Nota(d, $"Medidas o sanciones aplicadas el {f:dd-MM-yyyy}; informadas a ambas partes el {fi:dd-MM-yyyy}.");
        await _context.SaveChangesAsync();
        if (d.DenuncianteId != null)
            await AvisarAsync(new[] { d.DenuncianteId.Value }, $"⚖️ Tu denuncia {d.Folio}: resultado", "El colegio aplicó las medidas que corresponden. Entra para verlas.", $"/Karin/Ver/{d.Id}", conCorreo: false);
        TempData["SuccessMessage"] = "Medidas finales registradas.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cerrar(int id)
    {
        var (d, fallo) = await CargarAsync(id); if (d == null) return fallo!;
        if (d.Estado != EstadoKarin.MedidasAplicadas) { TempData["Error"] = "Se cierra después de aplicar las medidas e informar a las partes."; return RedirectToAction(nameof(Ver), new { id }); }
        d.Estado = EstadoKarin.Cerrada; d.CerradaUtc = DateTime.UtcNow;
        Nota(d, "Denuncia cerrada.");
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Denuncia cerrada. Queda guardada con toda su bitácora.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AgregarNota(int id, string? texto)
    {
        var d = await _context.DenunciasKarin.FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return NotFound();
        if (!await EsReceptorAsync(d)) return RedirectToAction("AccesoDenegado", "Account");
        var t = Corta(texto, 3000);
        if (t != null) { Nota(d, t); await _context.SaveChangesAsync(); TempData["SuccessMessage"] = "Anotado en la bitácora."; }
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> SubirArchivo(int id, IFormFile? archivo)
    {
        var d = await _context.DenunciasKarin.FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return NotFound();
        if (!await EsReceptorAsync(d)) return RedirectToAction("AccesoDenegado", "Account");
        if (archivo == null || archivo.Length == 0) { TempData["Error"] = "Elige un archivo."; return RedirectToAction(nameof(Ver), new { id }); }
        if (ArchivosAula.Problema(archivo) is string p) { TempData["Error"] = p; return RedirectToAction(nameof(Ver), new { id }); }
        var a = new DenunciaKarinArchivo
        {
            DenunciaId = id, Ruta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "karin", archivo),
            Nombre = ArchivosAula.NombreLimpio(archivo.FileName), Bytes = archivo.Length, SubidoPorId = UsuarioId(), Utc = DateTime.UtcNow
        };
        _context.DenunciasKarinArchivos.Add(a);
        Nota(d, $"Se adjuntó el archivo «{a.Nombre}».");
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Archivo adjuntado.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Archivo(int id)
    {
        var a = await _context.DenunciasKarinArchivos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();
        var d = await _context.DenunciasKarin.AsNoTracking().FirstOrDefaultAsync(x => x.Id == a.DenunciaId);
        if (d == null || !await EsReceptorAsync(d)) return RedirectToAction("AccesoDenegado", "Account");
        if (ArchivosAula.Ruta(_env, a.Ruta) is not string abs) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(abs, ArchivosAula.Tipo(a.Nombre), a.Nombre);
    }

    /// <summary>Recordatorio diario a quienes reciben: etapas que vencen hoy o mañana (día hábil) y no están hechas.</summary>
    public static async Task RecordatoriosAsync(ApplicationDbContext db)
    {
        var hoy = Hoy; var manana = SumarHabiles(hoy, 1);
        var abiertas = await db.DenunciasKarin.IgnoreQueryFilters().Where(d => d.Estado != EstadoKarin.Cerrada).ToListAsync();
        foreach (var d in abiertas)
        {
            if (d.UltimoRecordatorioUtc != null && Dia(d.UltimoRecordatorioUtc.Value) == hoy) continue;
            var p = Siguiente(d);
            if (p?.Vence == null || p.Vence > manana) continue;
            var receptores = await ReceptoresAsync(db, d.ColegioId, d.DenunciadoUsuarioId);
            foreach (var u in receptores)
                db.Notificaciones.Add(new Notificacion
                {
                    ColegioId = d.ColegioId, UsuarioId = u, Titulo = $"⏰ Ley Karin {d.Folio}: plazo {(p.Vence < hoy ? "vencido" : p.Vence == hoy ? "vence hoy" : "vence mañana")}",
                    Mensaje = $"{p.Que}. Fecha límite: {p.Vence:dd-MM-yyyy}.", Enlace = $"/Karin/Ver/{d.Id}", CreadaEnUtc = DateTime.UtcNow, EstadoCorreo = EstadoEnvioCorreo.SinCorreo
                });
            d.UltimoRecordatorioUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
    }
}
