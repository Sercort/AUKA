using System.ComponentModel.DataAnnotations;

namespace Auka.Application.Entities;

public class EstudianteApoderado
{
    [Key]
    public int Id { get; set; }

    public int EstudianteId { get; set; }
    public Estudiante? Estudiante { get; set; }

    public int ApoderadoId { get; set; }
    public Apoderado? Apoderado { get; set; }

    // Tipo de parentesco o relación (Ej: "Padre", "Madre", "Tutor Legal")
    public string Parentesco { get; set; } = string.Empty;
    // Titular: representa al alumno/a ante el colegio (uno por alumno/a)
    public bool EsSostenedorPrincipal { get; set; } = true;

    // Suplente: actúa cuando el titular no está (uno por alumno/a). Ambos tienen cuenta en Auka y pueden retirar.
    public bool EsSuplente { get; set; }
}