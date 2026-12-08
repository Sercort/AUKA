using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Auka.Application.Entities;

namespace Auka.Web.Services;

/// <summary>
/// Datos propios de cada tipo de pregunta (se guardan como JSON en PreguntaPrueba.Datos).
///  - Alternativas: Opciones + Correcta (índice).
///  - VerdaderoFalso: Verdadero + Justificar (pedir justificar las falsas).
///  - Corta: Respuesta (pueden ir varias aceptadas separadas por "|").
///  - Desarrollo: Pauta + Lineas.
///  - Completar: el enunciado marca los espacios con [[palabra]]; Banco = mostrar las palabras.
///  - Ordenar: Elementos en el orden correcto (se imprimen desordenados).
///  - Emparejar: ColumnaA[i] va con ColumnaB[i] (la columna B se imprime desordenada).
/// </summary>
public sealed class PruebaDatos
{
    public List<string> Opciones { get; set; } = new();
    public int Correcta { get; set; }
    public bool Verdadero { get; set; } = true;
    public bool Justificar { get; set; } = true;
    public string? Respuesta { get; set; }
    public string? Pauta { get; set; }
    public int Lineas { get; set; } = 6;
    public bool Banco { get; set; }
    public List<string> Elementos { get; set; } = new();
    public List<string> ColumnaA { get; set; } = new();
    public List<string> ColumnaB { get; set; } = new();

    private static readonly JsonSerializerOptions Js = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public static PruebaDatos De(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<PruebaDatos>(json, Js) ?? new(); } catch { return new(); }
    }
    public string AJson() => JsonSerializer.Serialize(this, Js);

    public static readonly (string Clave, string Texto, string Ayuda)[] Tipos =
    {
        ("Alternativas", "Selección múltiple", "Marca la alternativa correcta."),
        ("VerdaderoFalso", "Verdadero o falso", "Escribe V o F; si es falsa, justifica."),
        ("Corta", "Respuesta corta", "Una palabra, un número o una frase."),
        ("Desarrollo", "Desarrollo", "Respuesta abierta: la corrige el profesor/a con la pauta."),
        ("Completar", "Completar", "Escribe entre [[ ]] lo que va en cada espacio."),
        ("Ordenar", "Ordenar", "Escribe los elementos en el orden correcto, uno por línea."),
        ("Emparejar", "Términos pareados", "Una línea por par: término = definición."),
    };
    public static string TextoTipo(string t) => Tipos.FirstOrDefault(x => x.Clave == t).Texto ?? t;

    private static readonly Regex Espacio = new(@"\[\[(.+?)\]\]", RegexOptions.Compiled);
    /// <summary>Respuestas de un enunciado de "Completar" (lo que va entre [[ ]]).</summary>
    public static List<string> EspaciosCompletar(string enunciado) => Espacio.Matches(enunciado ?? "").Select(m => m.Groups[1].Value.Trim()).ToList();
    /// <summary>El enunciado de "Completar" con los espacios en blanco, para la hoja del alumno/a.</summary>
    public static string ConBlancos(string enunciado) => Espacio.Replace(enunciado ?? "", "________________");

    /// <summary>Orden de impresión estable (el mismo en la hoja y en la pauta), distinto del orden correcto.</summary>
    public static List<int> Barajar(int n, int semilla)
    {
        var idx = Enumerable.Range(0, n).ToList();
        if (n < 2) return idx;
        var r = new Random(semilla * 7919 + 13);
        for (var k = 0; k < 6; k++)
        {
            for (var i = n - 1; i > 0; i--) { var j = r.Next(i + 1); (idx[i], idx[j]) = (idx[j], idx[i]); }
            if (!idx.Select((v, i) => v == i).All(x => x)) break;
        }
        return idx;
    }

    public static string Letra(int i) => ((char)('a' + i)).ToString();

    // ================================================================ Escala de notas (Chile)
    /// <summary>
    /// Nota con la escala chilena: bajo la exigencia, de la nota mínima a la de aprobación; sobre ella, de la de aprobación a la máxima.
    /// Se redondea a un decimal (0,05 sube).
    /// </summary>
    public static decimal Nota(decimal puntaje, decimal total, int exigencia, decimal min = 1.0m, decimal max = 7.0m, decimal aprob = 4.0m)
    {
        if (total <= 0) return min;
        puntaje = Math.Clamp(puntaje, 0, total);
        var corte = total * exigencia / 100m;
        decimal n = puntaje < corte
            ? min + (aprob - min) * (corte == 0 ? 0 : puntaje / corte)
            : aprob + (max - aprob) * (total - corte == 0 ? 1 : (puntaje - corte) / (total - corte));
        return Math.Round(n, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>Tabla puntaje → nota para la pauta (paso de 1 punto, o de 0,5 si la prueba es corta).</summary>
    public static List<(decimal Puntaje, decimal Nota)> Escala(decimal total, int exigencia, decimal min = 1.0m, decimal max = 7.0m, decimal aprob = 4.0m)
    {
        var l = new List<(decimal, decimal)>();
        if (total <= 0) return l;
        var paso = total <= 20 ? 0.5m : 1m;
        for (var p = 0m; p <= total; p += paso) l.Add((p, Nota(p, total, exigencia, min, max, aprob)));
        if (l[^1].Item1 != total) l.Add((total, Nota(total, total, exigencia, min, max, aprob)));
        return l;
    }

    public static string Num(decimal d) => d.ToString(d == Math.Truncate(d) ? "0" : "0.0", new CultureInfo("es-CL"));
    public static string NotaTxt(decimal d) => d.ToString("0.0", new CultureInfo("es-CL"));

    /// <summary>Respuesta correcta en texto, para la pauta.</summary>
    public static string Clave(PreguntaPrueba p)
    {
        var d = De(p.Datos);
        return p.Tipo switch
        {
            "Alternativas" => d.Opciones.Count == 0 ? "—" : Letra(d.Correcta) + ") " + d.Opciones.ElementAtOrDefault(d.Correcta),
            "VerdaderoFalso" => d.Verdadero ? "V" : "F" + (!string.IsNullOrWhiteSpace(d.Pauta) ? " · " + d.Pauta : ""),
            "Corta" => (d.Respuesta ?? "—").Replace("|", " / "),
            "Desarrollo" => string.IsNullOrWhiteSpace(d.Pauta) ? "Según la pauta del profesor/a" : d.Pauta!,
            "Completar" => string.Join(" · ", EspaciosCompletar(p.Enunciado).Select((x, i) => $"{i + 1}) {x}")),
            "Ordenar" => string.Join(" → ", d.Elementos),
            "Emparejar" => string.Join(" · ", d.ColumnaA.Select((a, i) => $"{a} = {d.ColumnaB.ElementAtOrDefault(i)}")),
            _ => "—"
        };
    }
}
