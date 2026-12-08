namespace Auka.Application.Entities;

/// <summary>
/// Prueba escrita que arma el profesor/a en el aula de su asignatura, sin IA. Para la comisión (2026) es solo impresa:
/// se imprime la hoja del alumno/a y la pauta con la escala de notas. Responderla en línea queda para 2027.
/// Escala: 1,0 a 7,0 con 4,0 en la exigencia (60% por defecto, el profesor/a la puede cambiar en cada prueba).
/// </summary>
public class PruebaEscrita
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int AsignaturaId { get; set; }
    public int CursoId { get; set; }
    /// <summary>Evaluación del calendario a la que corresponde (opcional).</summary>
    public int? EvaluacionId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Instrucciones { get; set; }
    public DateOnly? Fecha { get; set; }
    public int Exigencia { get; set; } = 60;
    public decimal NotaMinima { get; set; } = 1.0m;
    public decimal NotaMaxima { get; set; } = 7.0m;
    public decimal NotaAprobacion { get; set; } = 4.0m;
    public int? MinutosDuracion { get; set; }
    public int CreadoPorId { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModificadoUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Ítem de la prueba (Ítem I, II, III…), con sus instrucciones.</summary>
public class ItemPrueba
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int PruebaId { get; set; }
    public int Orden { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Instrucciones { get; set; }
}

/// <summary>
/// Pregunta de un ítem. Tipos: Alternativas, VerdaderoFalso, Corta, Desarrollo, Completar, Ordenar, Emparejar.
/// Los datos propios de cada tipo (alternativas, respuesta correcta, pares, etc.) van en <see cref="Datos"/> como JSON.
/// La dificultad es solo para el profesor/a: no se imprime.
/// </summary>
public class PreguntaPrueba
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int PruebaId { get; set; }
    public int ItemId { get; set; }
    public int Orden { get; set; }
    public string Tipo { get; set; } = "Alternativas";
    public string Enunciado { get; set; } = string.Empty;
    public string Datos { get; set; } = "{}";
    public decimal Puntaje { get; set; } = 1;
    public string? Dificultad { get; set; }
    /// <summary>Imagen de apoyo (subida o recortada de un libro); ruta interna en App_Data, nunca pública.</summary>
    public string? ImagenRuta { get; set; }
    /// <summary>De dónde salió (por ejemplo "Libro Historia 7°, pág. 34"), para que el profesor/a lo recuerde.</summary>
    public string? Fuente { get; set; }
}

/// <summary>
/// PDF de la biblioteca privada del profesor/a, para "sacar del libro" textos e imágenes a sus pruebas.
/// Solo lo ve quien lo subió. Hasta 150 MB por profesor/a. No se publica a los alumnos/as.
/// </summary>
public class LibroDocente
{
    public int Id { get; set; }
    public int ColegioId { get; set; }
    public int DocenteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Ruta { get; set; } = string.Empty;
    public long Bytes { get; set; }
    public DateTime SubidoUtc { get; set; } = DateTime.UtcNow;
}
