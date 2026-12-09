namespace Auka.Web.Services;

/// <summary>
/// Pauta de logros de prekínder y kínder (Nivel de Transición), ordenada por los ámbitos y núcleos de las
/// Bases Curriculares de la Educación Parvularia (Decreto 481/2018). En párvulos no hay notas ni repitencia:
/// el Decreto 67/2018 rige solo para básica y media. La evaluación es formativa: Logrado, En desarrollo o Por lograr.
/// Los indicadores están escritos por AUKA a partir de los núcleos (no son el texto oficial de los objetivos).
/// </summary>
public static class PautaParvulos
{
    public sealed record Indicador(string Clave, string Texto);
    public sealed record Nucleo(string Nombre, Indicador[] Indicadores);
    public sealed record Ambito(string Nombre, string Emoji, Nucleo[] Nucleos);

    public static readonly Ambito[] Ambitos =
    {
        new("Desarrollo personal y social", "🧒", new[]
        {
            new Nucleo("Identidad y autonomía", new[]
            {
                new Indicador("IA1", "Expresa lo que siente y lo que necesita con palabras o gestos."),
                new Indicador("IA2", "Realiza solo/a rutinas de cuidado personal (lavarse las manos, ir al baño, abrigarse)."),
                new Indicador("IA3", "Elige entre alternativas y cuenta por qué las prefiere."),
            }),
            new Nucleo("Convivencia y ciudadanía", new[]
            {
                new Indicador("CC1", "Comparte materiales y espera su turno en juegos y actividades."),
                new Indicador("CC2", "Respeta los acuerdos del grupo y propone soluciones cuando hay un conflicto."),
                new Indicador("CC3", "Muestra interés y respeto por personas y costumbres distintas a las suyas."),
            }),
            new Nucleo("Corporalidad y movimiento", new[]
            {
                new Indicador("CM1", "Coordina movimientos amplios: corre, salta, lanza y atrapa."),
                new Indicador("CM2", "Usa la pinza fina para recortar, rasgar, ensartar y dibujar."),
                new Indicador("CM3", "Reconoce prácticas de autocuidado y alimentación saludable."),
            }),
        }),
        new("Comunicación integral", "💬", new[]
        {
            new Nucleo("Lenguaje verbal", new[]
            {
                new Indicador("LV1", "Comunica ideas y experiencias con oraciones completas."),
                new Indicador("LV2", "Comprende cuentos y textos breves que escucha y responde preguntas sobre ellos."),
                new Indicador("LV3", "Reconoce algunas letras y sonidos iniciales de palabras conocidas."),
                new Indicador("LV4", "Escribe a su manera (garabatos, letras, su nombre) para comunicar algo."),
            }),
            new Nucleo("Lenguajes artísticos", new[]
            {
                new Indicador("LA1", "Expresa ideas y emociones por medio del dibujo, la pintura y el modelado."),
                new Indicador("LA2", "Participa en canciones, juegos rítmicos y dramatizaciones."),
            }),
        }),
        new("Interacción y comprensión del entorno", "🌱", new[]
        {
            new Nucleo("Exploración del entorno natural", new[]
            {
                new Indicador("EN1", "Observa, pregunta y describe características de seres vivos y objetos."),
                new Indicador("EN2", "Propone explicaciones simples y las comprueba con experimentos sencillos."),
            }),
            new Nucleo("Comprensión del entorno sociocultural", new[]
            {
                new Indicador("ES1", "Reconoce a las personas de su familia y comunidad y lo que hacen."),
                new Indicador("ES2", "Identifica fiestas, costumbres y lugares de su comuna y del país."),
            }),
            new Nucleo("Pensamiento matemático", new[]
            {
                new Indicador("PM1", "Cuenta objetos y asocia la cantidad con el número (según su nivel)."),
                new Indicador("PM2", "Compara y ordena por tamaño, forma o color, y crea patrones."),
                new Indicador("PM3", "Se ubica en el espacio usando cerca, lejos, arriba, abajo, delante y detrás."),
                new Indicador("PM4", "Resuelve problemas simples de agregar y quitar con material concreto."),
            }),
        }),
    };

    public static IEnumerable<Indicador> Todos => Ambitos.SelectMany(a => a.Nucleos).SelectMany(n => n.Indicadores);
    public static bool Existe(string clave) => Todos.Any(i => i.Clave == clave);

    public static readonly string[] TiposObservacion = { "Alimentación", "Salud", "Ánimo", "Accidente", "Higiene", "Logro", "Otro" };
    public static string Emoji(string tipo) => tipo switch
    {
        "Alimentación" => "🍎", "Salud" => "🩺", "Ánimo" => "🙂", "Accidente" => "🩹", "Higiene" => "🧼", "Logro" => "⭐", _ => "📝"
    };

    public static string NivelTexto(Auka.Application.Entities.NivelLogro n) => n switch
    {
        Auka.Application.Entities.NivelLogro.Logrado => "Logrado",
        Auka.Application.Entities.NivelLogro.EnDesarrollo => "En desarrollo",
        _ => "Por lograr"
    };
    public static string NivelSigla(Auka.Application.Entities.NivelLogro n) => n switch
    {
        Auka.Application.Entities.NivelLogro.Logrado => "L",
        Auka.Application.Entities.NivelLogro.EnDesarrollo => "ED",
        _ => "PL"
    };

    /// <summary>¿El curso es de párvulos (prekínder o kínder)? Ahí no hay notas, evaluaciones, situación final ni pruebas.</summary>
    public static bool EsParvulo(string? nombreCurso) => Niveles.Ciclo(nombreCurso) == "Educación parvularia";

    /// <summary>Semestre según la fecha (marzo-julio = 1; agosto en adelante = 2).</summary>
    public static int PeriodoDe(DateOnly d) => d.Month <= 7 ? 1 : 2;
}
