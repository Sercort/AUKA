using System.Security.Claims;
using Auka.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Services;

/// <summary>
/// Quién es personal del colegio y quién es solo familia (apoderado/a o alumno/a).
/// Las pantallas del personal (lista del personal, carpetas de cursos, armado de horarios) no las ve una familia.
/// Si alguien es apoderado/a y además trabaja en el colegio (por ejemplo, una profesora con un hijo/a), cuenta como personal.
/// </summary>
public static class Acceso
{
    private static readonly string[] Personal =
        { "AdminPlataforma", "SuperAdmin", "Administrador", "Director", "UTP", "Inspector", "Orientadora", "Psicologo", "TrabajadorSocial", "Psicopedagogo", "Docente" };

    public static bool EsPersonal(ClaimsPrincipal u) => Personal.Any(u.IsInRole);

    /// <summary>Cursos que una familia puede mirar: el del alumno/a, o los de los hijos/as del apoderado/a.</summary>
    public static async Task<List<int>> CursosDeLaFamiliaAsync(ApplicationDbContext db, ClaimsPrincipal u)
    {
        _ = int.TryParse(u.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var yo);
        var propios = await db.Estudiantes.AsNoTracking().Where(e => e.UsuarioId == yo).Select(e => e.CursoId).ToListAsync();
        var hijos = await db.EstudiantesApoderados.AsNoTracking()
            .Where(x => x.Apoderado != null && x.Apoderado.UsuarioId == yo && x.Estudiante != null)
            .Select(x => x.Estudiante!.CursoId).ToListAsync();
        return propios.Concat(hijos).Distinct().ToList();
    }
}
