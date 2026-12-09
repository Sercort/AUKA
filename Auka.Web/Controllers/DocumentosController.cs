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

    public const string TipoKarin = "Ley Karin (solo personal)";
    public static readonly string[] Tipos = { "Reglamento de evaluación", "Reglamento interno", "Proyecto Educativo (PEI)", "Plan de Seguridad Escolar (PISE)", "Protocolo", TipoKarin, "Otro" };

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (ColegioId() == 0) return RedirectToAction("Index", "Home");
        // El protocolo Ley Karin es del personal: las familias y los alumnos/as no lo ven
        var personal = Acceso.EsTrabajador(User);
        var docs = await _context.DocumentosColegio.AsNoTracking().Where(d => personal || d.Tipo != TipoKarin).OrderBy(d => d.Tipo).ThenBy(d => d.Titulo).ToListAsync();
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
        TempData["SuccessMessage"] = d.Tipo == TipoKarin ? $"📄 «{d.Titulo}» publicado. Lo ve solo el personal del colegio." : $"📄 «{d.Titulo}» publicado. Ya lo ven el personal, los alumnos/as y los apoderados/as.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Descargar(int id)
    {
        var d = await _context.DocumentosColegio.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (d == null || (d.Tipo == TipoKarin && !Acceso.EsTrabajador(User)) || ArchivosAula.Ruta(_env, d.ArchivoRuta) is not string abs) return NotFound();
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
        ViewBag.EsDirector = User.IsInRole("Director");
        var yo = UsuarioId();
        ViewBag.MiFirma = await _context.Usuarios.AsNoTracking().Where(u => u.Id == yo).Select(u => new { u.FirmaRuta, u.FirmaActualizadaUtc }).FirstOrDefaultAsync() is { FirmaRuta: not null } f ? f.FirmaActualizadaUtc ?? DateTime.UtcNow : (DateTime?)null;
        return View(c);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Director,UTP")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Colegio(string? rbd, int diasJustificativo, IFormFile? logo, bool quitarLogo = false, IFormFile? timbre = null, bool quitarTimbre = false,
        string? direccion = null, string? telefono = null, string? correo = null)
    {
        var c = await _context.Colegios.FirstOrDefaultAsync(x => x.Id == ColegioId());
        if (c == null) return NotFound();
        c.DiasJustificativo = Math.Clamp(diasJustificativo, 1, 30);
        var puedeLogo = User.IsInRole("SuperAdmin") || User.IsInRole("Director");
        if (puedeLogo)
        {
            string Corta(string? s, int n) { s = (s ?? "").Trim(); return s.Length > n ? s[..n] : s; }
            if (direccion != null) c.Direccion = Corta(direccion, 200);
            if (telefono != null) c.Telefono = Corta(telefono, 40);
            if (correo != null) c.CorreoContacto = Corta(correo, 120) is { Length: > 0 } co ? co : null;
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
            var timbreAnterior = c.TimbreRuta;
            if (timbre != null && timbre.Length > 0)
            {
                var ext = Path.GetExtension(timbre.FileName).ToLowerInvariant();
                if (!ExtLogo.Contains(ext) || timbre.Length > 1024 * 1024) { TempData["Error"] = "El timbre debe ser PNG, JPG o WEBP de hasta 1 MB."; return RedirectToAction(nameof(Colegio)); }
                c.TimbreRuta = await ArchivosAula.GuardarAsync(_env, c.Id, "firmas", timbre);
            }
            else if (quitarTimbre) c.TimbreRuta = null;
            if (c.TimbreRuta != timbreAnterior && ArchivosAula.Ruta(_env, timbreAnterior) is string abt) { try { System.IO.File.Delete(abt); } catch { } }
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Datos guardados.";
        return RedirectToAction(nameof(Colegio));
    }

    /// <summary>
    /// Firma escaneada del director/a para los certificados. La sube SOLO la propia persona (la firma es personal):
    /// nadie más puede cargar o cambiar la firma de otro. Nunca queda pública: se ve dentro de los certificados,
    /// solo para quien puede abrirlos. Es firma electrónica simple (Ley 19.799), no avanzada.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Director")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> MiFirma(IFormFile? firma, bool quitar = false)
    {
        var yo = UsuarioId();
        var u = await _context.Usuarios.FirstOrDefaultAsync(x => x.Id == yo);
        if (u == null) return NotFound();
        var anterior = u.FirmaRuta;
        if (firma != null && firma.Length > 0)
        {
            var ext = Path.GetExtension(firma.FileName).ToLowerInvariant();
            if (!ExtLogo.Contains(ext) || firma.Length > 1024 * 1024) { TempData["Error"] = "La firma debe ser PNG, JPG o WEBP de hasta 1 MB."; return Redirect(Url.Action(nameof(Colegio)) + "#firma"); }
            u.FirmaRuta = await ArchivosAula.GuardarAsync(_env, ColegioId(), "firmas", firma);
            u.FirmaActualizadaUtc = DateTime.UtcNow;
            TempData["SuccessMessage"] = "✍️ Tu firma quedó guardada. Aparecerá en los certificados que se emitan desde ahora.";
        }
        else if (quitar)
        {
            u.FirmaRuta = null; u.FirmaActualizadaUtc = DateTime.UtcNow;
            TempData["SuccessMessage"] = "Quitaste tu firma. Los certificados nuevos saldrán con la línea para firmar a mano.";
        }
        else { TempData["Error"] = "Elige la imagen de tu firma."; return Redirect(Url.Action(nameof(Colegio)) + "#firma"); }
        await _context.SaveChangesAsync();
        // La imagen anterior se conserva: los certificados ya emitidos siguen mostrando la firma con que salieron
        return Redirect(Url.Action(nameof(Colegio)) + "#firma");
    }

    /// <summary>Vista previa de la propia firma (solo la ve su dueño/a).</summary>
    [HttpGet]
    [Authorize(Roles = "Director")]
    public async Task<IActionResult> MiFirmaImagen()
    {
        var yo = UsuarioId();
        var ruta = await _context.Usuarios.AsNoTracking().Where(u => u.Id == yo).Select(u => u.FirmaRuta).FirstOrDefaultAsync();
        if (ArchivosAula.Ruta(_env, ruta) is not string abs) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(abs, ArchivosAula.Tipo(abs));
    }

    /// <summary>Vista previa del timbre (personal del colegio con acceso a esta pantalla).</summary>
    [HttpGet]
    [Authorize(Roles = "SuperAdmin,Director,UTP")]
    public async Task<IActionResult> TimbreImagen()
    {
        var ruta = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => c.TimbreRuta).FirstOrDefaultAsync();
        if (ArchivosAula.Ruta(_env, ruta) is not string abs) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(abs, ArchivosAula.Tipo(abs));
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
