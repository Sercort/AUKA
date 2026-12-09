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

    /// <summary>Trabaja en el colegio (incluye a las educadoras y técnicos en párvulos, que solo ven su curso): Ley Karin y documentos internos.</summary>
    public static bool EsTrabajador(ClaimsPrincipal u) => EsPersonal(u) || EsParvulos(u);

    /// <summary>Educadora o técnico en párvulos: entra solo a su curso de prekínder o kínder (🧸 Párvulos).</summary>
    public static bool EsParvulos(ClaimsPrincipal u) => u.IsInRole("EducadoraParvulos") || u.IsInRole("TecnicoParvulos");

    /// <summary>Dirección del colegio (ve y gestiona todo lo académico).</summary>
    public static bool EsDireccion(ClaimsPrincipal u) => u.IsInRole("SuperAdmin") || u.IsInRole("Director") || u.IsInRole("UTP") || u.IsInRole("Administrador");

    /// <summary>
    /// Inspector/a general: docente directivo a cargo de disciplina, convivencia, asistencia y puntualidad, y del equipo de inspectores.
    /// En AUKA es un usuario con rol Inspector y la marca ⭐ de inspector/a general (Personal → "Hacer General").
    /// </summary>
    public static async Task<bool> EsInspectorGeneralAsync(ApplicationDbContext db, ClaimsPrincipal u)
    {
        if (!u.IsInRole("Inspector")) return false;
        _ = int.TryParse(u.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var yo);
        return await db.Usuarios.AsNoTracking().AnyAsync(x => x.Id == yo && x.Activo && x.EsInspectorGeneral);
    }

    /// <summary>Inspector/a de patio (asistente de la educación): rol Inspector sin la marca de general.</summary>
    public static async Task<bool> EsInspectorDePatioAsync(ApplicationDbContext db, ClaimsPrincipal u)
        => u.IsInRole("Inspector") && !EsDireccion(u) && !u.IsInRole("Docente") && !u.IsInRole("Orientadora") && !await EsInspectorGeneralAsync(db, u);

    /// <summary>Solo inspectoría (sin otro rol que vea notas): no ve notas, evaluaciones ni situación final.</summary>
    public static bool SoloInspectoria(ClaimsPrincipal u)
        => u.IsInRole("Inspector") && !EsDireccion(u) && !u.IsInRole("Docente") && !u.IsInRole("Orientadora");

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
