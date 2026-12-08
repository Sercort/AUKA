using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Documentos del colegio para toda la comunidad: reglamento de evaluación (Decreto 67: se comunica al matricular),
/// reglamento interno y protocolos. Suben: administración, dirección y UTP. Ven: todos los que entran al colegio.
/// También aquí está la página "Normativa en AUKA": qué ley, qué dice y dónde se cumple en AUKA.
/// </summary>
[Authorize]
public class DocumentosController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public DocumentosController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private bool PuedeSubir => User.IsInRole("SuperAdmin") || User.IsInRole("Director") || User.IsInRole("UTP");

    public static readonly string[] Tipos = { "Reglamento de evaluación", "Reglamento interno", "Protocolo", "Otro" };

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (ColegioId() == 0) return RedirectToAction("Index", "Home");
        var docs = await _context.DocumentosColegio.AsNoTracking().OrderBy(d => d.Tipo).ThenBy(d => d.Titulo).ToListAsync();
        ViewBag.PuedeSubir = PuedeSubir;
        return View(docs);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Director,UTP")]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> Subir(string? titulo, string? tipo, IFormFile? archivo)
    {
        titulo = (titulo ?? "").Trim();
        if (titulo.Length == 0 || archivo == null || archivo.Length == 0) { TempData["Error"] = "Escribe el nombre y elige el archivo."; return RedirectToAction(nameof(Index)); }
        if (ArchivosAula.Problema(archivo) is string p) { TempData["Error"] = p; return RedirectToAction(nameof(Index)); }
        var d = new DocumentoColegio
        {
            Titulo = titulo.Length > 120 ? titulo[..120] : titulo, Tipo = Tipos.Contains(tipo) ? tipo! : "Otro",
            ArchivoRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "documentos", archivo), ArchivoNombre = ArchivosAula.NombreLimpio(archivo.FileName),
            ArchivoBytes = archivo.Length, SubidoPorId = UsuarioId(), SubidoUtc = DateTime.UtcNow
        };
        _context.DocumentosColegio.Add(d);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"📄 «{d.Titulo}» publicado. Ya lo ven el personal, los alumnos/as y los apoderados/as.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Descargar(int id)
    {
        var d = await _context.DocumentosColegio.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (d == null || ArchivosAula.Ruta(_env, d.ArchivoRuta) is not string abs) return NotFound();
        return PhysicalFile(abs, ArchivosAula.Tipo(d.ArchivoNombre), d.ArchivoNombre);
    }

    /// <summary>Quita un documento publicado (por ejemplo, al subir la versión nueva del reglamento).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Director,UTP")]
    public async Task<IActionResult> Quitar(int id)
    {
        var d = await _context.DocumentosColegio.FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return NotFound();
        _context.DocumentosColegio.Remove(d);
        await _context.SaveChangesAsync();
        if (ArchivosAula.Ruta(_env, d.ArchivoRuta) is string abs) { try { System.IO.File.Delete(abs); } catch { } }
        TempData["SuccessMessage"] = $"Se quitó «{d.Titulo}».";
        return RedirectToAction(nameof(Index));
    }

    // ================================================================ Logo y datos del colegio para lo impreso
    public static readonly string[] ExtLogo = { ".png", ".jpg", ".jpeg", ".webp" };

    [HttpGet]
    [Authorize(Roles = "SuperAdmin,Director,UTP")]
    public async Task<IActionResult> Colegio()
    {
        var c = await _context.Colegios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == ColegioId());
        if (c == null) return NotFound();
        ViewBag.PuedeLogo = User.IsInRole("SuperAdmin") || User.IsInRole("Director");
        return View(c);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Director,UTP")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Colegio(string? rbd, int diasJustificativo, IFormFile? logo, bool quitarLogo = false)
    {
        var c = await _context.Colegios.FirstOrDefaultAsync(x => x.Id == ColegioId());
        if (c == null) return NotFound();
        c.DiasJustificativo = Math.Clamp(diasJustificativo, 1, 30);
        var puedeLogo = User.IsInRole("SuperAdmin") || User.IsInRole("Director");
        if (puedeLogo)
        {
            rbd = (rbd ?? "").Trim();
            c.Rbd = rbd.Length == 0 ? null : (rbd.Length > 20 ? rbd[..20] : rbd);
            var anterior = c.LogoRuta;
            if (logo != null && logo.Length > 0)
            {
                var ext = Path.GetExtension(logo.FileName).ToLowerInvariant();
                if (!ExtLogo.Contains(ext) || logo.Length > 1024 * 1024) { TempData["Error"] = "El logo debe ser PNG, JPG o WEBP de hasta 1 MB."; return RedirectToAction(nameof(Colegio)); }
                c.LogoRuta = await ArchivosAula.GuardarAsync(_env, c.Id, "logos", logo);
            }
            else if (quitarLogo) c.LogoRuta = null;
            if (c.LogoRuta != anterior && ArchivosAula.Ruta(_env, anterior) is string abs) { try { System.IO.File.Delete(abs); } catch { } }
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Datos guardados.";
        return RedirectToAction(nameof(Colegio));
    }

    /// <summary>Logo del colegio (público: aparece en certificados que se verifican sin iniciar sesión).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ResponseCache(Duration = 600)]
    public async Task<IActionResult> Logo(int id)
    {
        var ruta = await _context.Colegios.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == id).Select(c => c.LogoRuta).FirstOrDefaultAsync();
        if (ArchivosAula.Ruta(_env, ruta) is not string abs) return NotFound();
        return PhysicalFile(abs, ArchivosAula.Tipo(abs));
    }

    /// <summary>Normativa en AUKA: qué ley, qué dice y dónde se cumple. Pública dentro de AUKA (sirve para la comisión y para los colegios).</summary>
    [HttpGet]
    public IActionResult Normativa() => View();
}
