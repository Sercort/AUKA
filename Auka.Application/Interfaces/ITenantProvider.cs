namespace Auka.Application.Interfaces;

public interface ITenantProvider
{
    /// <summary>Colegio de la sesión actual; 0 si no hay sesión.</summary>
    int TenantId { get; }
    /// <summary>Usuario de la sesión actual (para la trazabilidad de los registros); null si no hay sesión.</summary>
    int? UsuarioId => null;
}
