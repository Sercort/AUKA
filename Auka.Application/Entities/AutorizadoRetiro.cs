namespace Auka.Application.Entities;

/// <summary>
/// Persona autorizada por el apoderado/a titular para retirar al alumno/a del colegio (abuela, tío, transporte escolar...).
/// No tiene cuenta en Auka: queda registrada con su RUT para que inspectoría la verifique al retirar.
/// Hasta 3 activas por alumno/a. Al quitarla no se borra: queda inactiva para el historial.
/// </summary>
public class AutorizadoRetiro
{
    public int Id { get; set; }
    public int ColegioId { get; set; }

    public int EstudianteId { get; set; }
    public Estudiante? Estudiante { get; set; }

    public string Nombre { get; set; } = string.Empty;
    public string Rut { get; set; } = string.Empty;
    public string Parentesco { get; set; } = string.Empty;   // "Abuela", "Tío", "Transporte escolar"
    public string? Telefono { get; set; }

    public bool Activo { get; set; } = true;
    public int RegistradoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public DateTime? QuitadoUtc { get; set; }
}
