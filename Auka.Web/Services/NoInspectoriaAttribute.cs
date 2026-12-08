using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Auka.Web.Services;

/// <summary>
/// Pantallas que inspectoría no ve (notas, evaluaciones, situación final, lista del personal).
/// Las notas son responsabilidad de UTP y del profesorado; inspectoría se ocupa de disciplina, convivencia, asistencia y puntualidad.
/// Si la persona además tiene otro rol que sí las ve (dirección, UTP, docente, orientador/a), pasa.
/// </summary>
public sealed class NoInspectoriaAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (Acceso.SoloInspectoria(context.HttpContext.User))
            context.Result = new RedirectToActionResult("AccesoDenegado", "Account", null);
    }
}
