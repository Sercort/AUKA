using Microsoft.AspNetCore.StaticFiles;

namespace Auka.Web.Services;

/// <summary>Hora de Chile para fechas límite (el profesor/a escribe la hora local; se guarda en UTC).</summary>
public static class HoraChile
{
    private static readonly Lazy<TimeZoneInfo> _zona = new(() =>
    {
        foreach (var id in new[] { "America/Santiago", "Pacific SA Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { /* prueba el siguiente */ }
        }
        return TimeZoneInfo.Local;
    });
    public static TimeZoneInfo Zona => _zona.Value;
    public static DateTime AUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zona);
    public static DateTime ALocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zona);
    public static string Texto(DateTime utc) => ALocal(utc).ToString("dd-MM-yyyy HH:mm");
}

/// <summary>
/// Archivos del aula y de los documentos del colegio. Se guardan en App_Data (fuera de wwwroot: nunca quedan públicos)
/// con un nombre interno al azar, y se descargan solo a través de AUKA, revisando quién lo pide.
/// </summary>
public static class ArchivosAula
{
    public const long MaxBytes = 20L * 1024 * 1024;   // 20 MB por archivo
    public static readonly string[] Extensiones =
        { ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".odt", ".odp", ".ods", ".txt", ".jpg", ".jpeg", ".png", ".gif", ".webp", ".mp3", ".zip" };
    public static string Permitidas => "PDF, Word, PowerPoint, Excel, imágenes, audio o ZIP";

    public static string? Problema(IFormFile? f)
    {
        if (f == null || f.Length == 0) return null;
        if (f.Length > MaxBytes) return "El archivo pesa más de 20 MB.";
        var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
        if (!Extensiones.Contains(ext)) return $"Ese tipo de archivo no se puede subir. Sirven: {Permitidas}.";
        return null;
    }

    /// <summary>Guarda el archivo y devuelve la ruta interna (relativa a App_Data).</summary>
    public static async Task<string> GuardarAsync(IWebHostEnvironment env, int colegioId, string carpeta, IFormFile f)
    {
        var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
        var rel = Path.Combine(carpeta, colegioId.ToString(), Guid.NewGuid().ToString("N") + ext);
        var abs = Path.Combine(env.ContentRootPath, "App_Data", rel);
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        await using (var s = File.Create(abs)) { await f.CopyToAsync(s); }
        return rel.Replace('\\', '/');
    }

    public static string? Ruta(IWebHostEnvironment env, string? rel)
    {
        if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..")) return null;
        var abs = Path.Combine(env.ContentRootPath, "App_Data", rel);
        return File.Exists(abs) ? abs : null;
    }

    public static string Tipo(string nombre) =>
        new FileExtensionContentTypeProvider().TryGetContentType(nombre, out var t) ? t : "application/octet-stream";

    public static string NombreLimpio(string nombre)
    {
        var n = Path.GetFileName(nombre).Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        return n.Length > 150 ? n[^150..] : (n.Length == 0 ? "archivo" : n);
    }

    public static string Peso(long b) => b >= 1024 * 1024 ? $"{b / 1024d / 1024d:0.0} MB".Replace('.', ',') : $"{Math.Max(1, b / 1024)} KB";
}
