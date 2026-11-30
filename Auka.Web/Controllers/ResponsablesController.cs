// Auka.Web/Controllers/ResponsablesController.cs
// Quién responde por el alumno/a: apoderado/a titular, suplente y personas autorizadas a retirar.
// Se administra desde la ficha del alumno/a (Cursos › Ficha). Nada se borra: un autorizado quitado queda inactivo.
using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

// Quién edita: el administrador del colegio siempre; los demás, según lo que él marque en
// Panel › Permisos › "Apoderados y quién puede retirar" (por defecto, solo la UTP).
[Authorize]
public class ResponsablesController : Controller
{
    public const int MaxAutorizados = 3;

    private readonly ApplicationDbContext _context;
    public ResponsablesController(ApplicationDbContext context) => _context = context;

    private int UsuarioId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    private int ColegioId() => int.TryParse(User.FindFirst("ColegioId")?.Value, out var id) ? id : 0;
    private IActionResult VolverAFicha(int estudianteId) => RedirectToAction("Ficha", "Cursos", new { id = estudianteId });

    // Antes de cada acción: ¿tiene el permiso que entrega el administrador?
    public override async Task OnActionExecutionAsync(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext ctx, Microsoft.AspNetCore.Mvc.Filters.ActionExecutionDelegate next)
    {
        if (!await Permisos.PuedeAsync(_context, User, Permisos.Retiro))
        {
            ctx.Result = RedirectToAction("AccesoDenegado", "Account");
            return;
        }
        await next();
    }

    // Deja a un apoderado/a como TITULAR (el anterior titular pasa a ser apoderado/a sin marca)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HacerTitular(int estudianteId, int vinculoId)
    {
        var vinculos = await _context.EstudiantesApoderados.Where(x => x.EstudianteId == estudianteId).ToListAsync();
        var elegido = vinculos.FirstOrDefault(x => x.Id == vinculoId);
        if (elegido == null || !await EsDeMiColegioAsync(estudianteId)) return NotFound();
        foreach (var v in vinculos) v.EsSostenedorPrincipal = v.Id == vinculoId;
        elegido.EsSuplente = false;   // una misma persona no es titular y suplente a la vez
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "✅ Apoderado/a titular actualizado/a.";
        return VolverAFicha(estudianteId);
    }

    // Marca (o quita) a un apoderado/a como SUPLENTE: solo uno por alumno/a
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarcarSuplente(int estudianteId, int vinculoId, bool quitar = false)
    {
        var vinculos = await _context.EstudiantesApoderados.Where(x => x.EstudianteId == estudianteId).ToListAsync();
        var elegido = vinculos.FirstOrDefault(x => x.Id == vinculoId);
        if (elegido == null || !await EsDeMiColegioAsync(estudianteId)) return NotFound();
        if (elegido.EsSostenedorPrincipal)
        {
            TempData["Error"] = "El titular no puede ser también suplente. Primero deja a otra persona como titular.";
            return VolverAFicha(estudianteId);
        }
        foreach (var v in vinculos) v.EsSuplente = !quitar && v.Id == vinculoId;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = quitar ? "Se quitó la marca de suplente." : "✅ Apoderado/a suplente actualizado/a.";
        return VolverAFicha(estudianteId);
    }

    // Agrega una persona autorizada a retirar (sin cuenta en Auka). Máximo 3 activas.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AgregarAutorizado(int estudianteId, string? nombre, string? rut, string? parentesco, string? telefono)
    {
        if (!await EsDeMiColegioAsync(estudianteId)) return NotFound();
        if (string.IsNullOrWhiteSpace(nombre) || string.IsNullOrWhiteSpace(parentesco))
        {
            TempData["Error"] = "Falta el nombre o el parentesco de la persona autorizada.";
            return VolverAFicha(estudianteId);
        }
        if (!Rut.TryValidar(rut, out var norm, out var rutFmt))
        {
            TempData["Error"] = "El RUT de la persona autorizada no es válido. Inspectoría lo usa para verificar su identidad al retirar.";
            return VolverAFicha(estudianteId);
        }
        var activos = await _context.AutorizadosRetiro.Where(a => a.EstudianteId == estudianteId && a.Activo).ToListAsync();
        if (activos.Count >= MaxAutorizados)
        {
            TempData["Error"] = $"Ya hay {MaxAutorizados} personas autorizadas. Quita una antes de agregar otra.";
            return VolverAFicha(estudianteId);
        }
        if (activos.Any(a => Rut.Normalizar(a.Rut) == norm))
        {
            TempData["Error"] = "Esa persona ya está autorizada.";
            return VolverAFicha(estudianteId);
        }
        _context.AutorizadosRetiro.Add(new AutorizadoRetiro
        {
            ColegioId = ColegioId(), EstudianteId = estudianteId,
            Nombre = nombre.Trim()[..Math.Min(nombre.Trim().Length, 80)], Rut = rutFmt,
            Parentesco = parentesco.Trim()[..Math.Min(parentesco.Trim().Length, 40)],
            Telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim()[..Math.Min(telefono.Trim().Length, 20)],
            RegistradoPorId = UsuarioId()
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"✅ {nombre.Trim()} quedó autorizado/a para retirar.";
        return VolverAFicha(estudianteId);
    }

    // Quita la autorización (no se borra: queda inactiva con la fecha, para el historial)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarAutorizado(int id)
    {
        var a = await _context.AutorizadosRetiro.FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();
        a.Activo = false;
        a.QuitadoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Se quitó la autorización de {a.Nombre}.";
        return VolverAFicha(a.EstudianteId);
    }

    // El filtro por colegio del DbContext ya protege; esto deja explícito que el alumno/a es de este colegio
    private Task<bool> EsDeMiColegioAsync(int estudianteId) =>
        _context.Estudiantes.AnyAsync(e => e.Id == estudianteId);
}
