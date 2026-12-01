// Auka.Web/Controllers/CalendarioController.cs
// Calendario de AUKA: feriados nacionales + calendario escolar de la región + fechas propias del colegio u organización.
// - Cada persona ve el mes completo (/Calendario) y un calendario chico en la barra de arriba (/Calendario/Mes, JSON).
// - El administrador elige la región y la fecha de aniversario. Agregan o quitan fechas él y quienes tengan
//   el permiso "Calendario del colegio" (Panel › Permisos; por defecto Director y UTP).
// - El dueño de la plataforma carga una vez al año el calendario de cada región (/Calendario/Regional), con su PDF oficial.
using System.Globalization;
using System.Security.Claims;
using System.Text;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

[Authorize]
public class CalendarioController : Controller
{
    private const long MaxPdf = 15 * 1024 * 1024;
    private static readonly CultureInfo Cl = new("es-CL");

    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public CalendarioController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    private int UsuarioId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    private int ColegioId() => int.TryParse(User.FindFirst("ColegioId")?.Value, out var id) ? id : 0;
    private bool VeSoloPersonal() => !CalendarioEscolar.EsFamiliaOPaciente(User);
    private string CarpetaPdf() => Path.Combine(_env.ContentRootPath, "App_Data", "calendarios");

    private static DateOnly Hoy() => DateOnly.FromDateTime(DateTime.Now);
    /// <summary>Cuánto puede durar la celebración de un aniversario.</summary>
    public static readonly int[] DiasValidos = { 1, 2, 3, 5, 7, 14 };

    // ---------------------------------------------------------------- Mes completo
    [HttpGet]
    public async Task<IActionResult> Index(int? y, int? m)
    {
        if (User.IsInRole("AdminPlataforma")) return RedirectToAction(nameof(Regional));
        var colegioId = ColegioId();
        if (colegioId == 0) return RedirectToAction("Index", "Home");

        var hoy = Hoy();
        var anio = y is >= 2020 and <= 2100 ? y.Value : hoy.Year;
        var mes = m is >= 1 and <= 12 ? m.Value : hoy.Month;
        var desde = new DateOnly(anio, mes, 1);
        var hasta = desde.AddMonths(1).AddDays(-1);

        var col = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == colegioId);
        var vm = new CalendarioVm
        {
            Anio = anio, Mes = mes,
            NombreMes = Cl.TextInfo.ToTitleCase(desde.ToString("MMMM yyyy", Cl)),
            Items = await CalendarioEscolar.ItemsAsync(_context, colegioId, desde, hasta, VeSoloPersonal()),
            EsColegio = Vocabulario.Para(col.TipoOrganizacion).EsColegio,
            Region = col.Region,
            Aniversario = col.FechaAniversario,
            DiasAniversario = col.DiasAniversario,
            EsAdministrador = User.IsInRole("SuperAdmin"),
            PuedeEditar = await Permisos.PuedeAsync(_context, User, Permisos.Calendario),
            Hoy = hoy
        };
        if (col.Region != null)
            vm.Oficial = await _context.CalendariosRegionales.AsNoTracking().FirstOrDefaultAsync(c => c.Region == col.Region && c.Anio == anio);
        ViewData["Org"] = new DatosOrganizacion(Vocabulario.Para(col.TipoOrganizacion), Organizacion.Activas(col.PlanillasActivas),
            col.CalendarioCompartido, col.BitacoraCompartida, Organizacion.PorArea(col.FichasPorArea));
        return View(vm);
    }

    // ---------------------------------------------------------------- Calendario chico (JSON)
    [HttpGet]
    public async Task<IActionResult> Mes(int y, int m)
    {
        var colegioId = ColegioId();
        if (colegioId == 0 || y < 2020 || y > 2100 || m < 1 || m > 12) return Json(new { items = Array.Empty<object>() });
        var desde = new DateOnly(y, m, 1);
        var items = await CalendarioEscolar.ItemsAsync(_context, colegioId, desde, desde.AddMonths(1).AddDays(-1), VeSoloPersonal());
        return Json(new
        {
            titulo = Cl.TextInfo.ToTitleCase(desde.ToString("MMMM yyyy", Cl)),
            items = items.Select(i => new { d = i.Fecha.Day, t = i.Titulo, k = i.Tipo })
        });
    }

    // ---------------------------------------------------------------- Fechas propias
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Agregar(DateOnly? fecha, DateOnly? fechaFin, string? titulo, string? tipo, bool soloPersonal = false)
    {
        if (!await Permisos.PuedeAsync(_context, User, Permisos.Calendario)) return RedirectToAction("AccesoDenegado", "Account");
        titulo = (titulo ?? "").Trim();
        if (fecha == null || titulo.Length < 3)
        {
            TempData["Error"] = "Escribe un nombre (por ejemplo «Día de la Convivencia Escolar») y elige la fecha.";
            return RedirectToAction(nameof(Index));
        }
        if (fechaFin != null && (fechaFin < fecha || fechaFin.Value.DayNumber - fecha.Value.DayNumber > 60)) fechaFin = null;
        _context.FechasColegio.Add(new FechaColegio
        {
            ColegioId = ColegioId(), Fecha = fecha.Value, FechaFin = fechaFin == fecha ? null : fechaFin,
            Titulo = titulo.Length > 120 ? titulo[..120] : titulo,
            Tipo = CalendarioEscolar.TiposFecha.Contains(tipo ?? "") ? tipo! : "Actividad",
            SoloPersonal = soloPersonal, CreadoPorId = UsuarioId()
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Listo: «{titulo}» quedó en el calendario.";
        return RedirectToAction(nameof(Index), new { y = fecha.Value.Year, m = fecha.Value.Month });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Quitar(int id)
    {
        if (!await Permisos.PuedeAsync(_context, User, Permisos.Calendario)) return RedirectToAction("AccesoDenegado", "Account");
        var f = await _context.FechasColegio.FirstOrDefaultAsync(x => x.Id == id && x.ColegioId == ColegioId());
        if (f == null) return NotFound();
        _context.FechasColegio.Remove(f);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Se quitó «{f.Titulo}» del calendario.";
        return RedirectToAction(nameof(Index), new { y = f.Fecha.Year, m = f.Fecha.Month });
    }

    // ---------------------------------------------------------------- Región y aniversario (solo el administrador)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Configurar(string? region, DateOnly? aniversario, int diasAniversario = 7)
    {
        var col = await _context.Colegios.FirstOrDefaultAsync(c => c.Id == ColegioId());
        if (col == null) return NotFound();
        col.Region = CalendarioEscolar.Regiones.Contains(region ?? "") ? region : null;
        col.FechaAniversario = aniversario is DateOnly a && a <= Hoy() && a.Year >= 1800 ? a : null;
        col.DiasAniversario = DiasValidos.Contains(diasAniversario) ? diasAniversario : 7;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Listo: se guardaron la región y el aniversario.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------------- PDF oficial del Mineduc
    [HttpGet]
    public async Task<IActionResult> Pdf(int id)
    {
        var c = await _context.CalendariosRegionales.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (c?.PdfArchivo == null) return NotFound();
        var ruta = Path.Combine(CarpetaPdf(), Path.GetFileName(c.PdfArchivo));
        if (!System.IO.File.Exists(ruta)) return NotFound();
        return PhysicalFile(ruta, "application/pdf", $"Calendario escolar {c.Anio} - {c.Region}.pdf");
    }

    // ---------------------------------------------------------------- Calendarios regionales (dueño de la plataforma)
    [HttpGet]
    [Authorize(Roles = "AdminPlataforma")]
    public async Task<IActionResult> Regional(int? anio, string? region)
    {
        var a = anio is >= 2026 and <= 2100 ? anio.Value : (DateTime.Now.Month >= 11 ? DateTime.Now.Year + 1 : DateTime.Now.Year);
        ViewBag.Anio = a;
        ViewBag.Region = CalendarioEscolar.Regiones.Contains(region ?? "") ? region : null;
        ViewBag.Cargados = await _context.CalendariosRegionales.AsNoTracking().Where(c => c.Anio == a).ToListAsync();
        ViewBag.Config = await _context.ConfigPlataforma.AsNoTracking().FirstOrDefaultAsync() ?? new ConfigPlataforma();
        ViewBag.Colegios = await _context.Colegios.AsNoTracking().Where(c => c.Region != null && c.Activo)
            .GroupBy(c => c.Region!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "AdminPlataforma")]
    [RequestSizeLimit(MaxPdf + 1024 * 1024)]
    public async Task<IActionResult> GuardarRegional(string region, int anio, DateOnly? ingresoProfesores, DateOnly? inicioClases,
        DateOnly? finPrimerSemestre, DateOnly? inicioInvierno, DateOnly? finInvierno, DateOnly? finClases, IFormFile? pdf)
    {
        if (!CalendarioEscolar.Regiones.Contains(region) || anio < 2026 || anio > 2100) return BadRequest();
        if (inicioInvierno != null && finInvierno != null && finInvierno < inicioInvierno)
        {
            TempData["Error"] = "El fin de las vacaciones de invierno no puede ser antes de su inicio.";
            return RedirectToAction(nameof(Regional), new { anio, region });
        }
        var c = await _context.CalendariosRegionales.FirstOrDefaultAsync(x => x.Region == region && x.Anio == anio);
        if (c == null) { c = new CalendarioRegional { Region = region, Anio = anio }; _context.CalendariosRegionales.Add(c); }
        c.IngresoProfesores = ingresoProfesores; c.InicioClases = inicioClases; c.FinPrimerSemestre = finPrimerSemestre;
        c.InicioVacacionesInvierno = inicioInvierno; c.FinVacacionesInvierno = finInvierno; c.FinClases = finClases;
        c.ActualizadoUtc = DateTime.UtcNow;

        if (pdf != null && pdf.Length > 0)
        {
            if (pdf.Length > MaxPdf) { TempData["Error"] = "El PDF pesa más de 15 MB."; return RedirectToAction(nameof(Regional), new { anio, region }); }
            var cabecera = new byte[5];
            await using (var s = pdf.OpenReadStream()) { _ = await s.ReadAsync(cabecera); }
            if (Encoding.ASCII.GetString(cabecera) != "%PDF-") { TempData["Error"] = "El archivo no es un PDF."; return RedirectToAction(nameof(Regional), new { anio, region }); }
            Directory.CreateDirectory(CarpetaPdf());
            var nombre = $"{Slug(region)}-{anio}.pdf";
            await using (var f = System.IO.File.Create(Path.Combine(CarpetaPdf(), nombre))) { await pdf.CopyToAsync(f); }
            c.PdfArchivo = nombre;
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Listo: calendario {anio} de {region} guardado. Ya lo ven los colegios de esa región.";
        return RedirectToAction(nameof(Regional), new { anio });
    }

    // Aniversario de AUKA: cuándo se creó y cuántos días dura la celebración (lo ven todos, también la página principal)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "AdminPlataforma")]
    public async Task<IActionResult> AniversarioAuka(DateOnly? fecha, int dias = 7)
    {
        var cfg = await _context.ConfigPlataforma.FirstOrDefaultAsync();
        if (cfg == null) { cfg = new ConfigPlataforma(); _context.ConfigPlataforma.Add(cfg); }
        cfg.AniversarioAuka = fecha is DateOnly f && f <= Hoy() ? f : null;
        cfg.DiasAniversarioAuka = DiasValidos.Contains(dias) ? dias : 7;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = cfg.AniversarioAuka == null ? "Se quitó el aniversario de AUKA." : $"Listo: el aniversario de AUKA es el {cfg.AniversarioAuka:dd-MM} y se celebra {cfg.DiasAniversarioAuka} día(s).";
        return RedirectToAction(nameof(Regional));
    }

    private static string Slug(string s)
    {
        var n = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in n)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-');
        return sb.ToString().Trim('-');
    }
}

public class CalendarioVm
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string NombreMes { get; set; } = "";
    public List<CalendarioEscolar.Item> Items { get; set; } = new();
    public bool EsColegio { get; set; }
    public string? Region { get; set; }
    public DateOnly? Aniversario { get; set; }
    public int DiasAniversario { get; set; } = 7;
    public bool EsAdministrador { get; set; }
    public bool PuedeEditar { get; set; }
    public CalendarioRegional? Oficial { get; set; }
    public DateOnly Hoy { get; set; }
}
