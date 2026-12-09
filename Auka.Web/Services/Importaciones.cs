using System.Text;
using System.Text.RegularExpressions;

namespace Auka.Web.Services;

/// <summary>
/// Definición de cada planilla que AUKA importa: columnas (con los nombres que usan otras plataformas y el SIGE),
/// cuáles son obligatorias, qué tipo de dato llevan y un ejemplo. Con esto el Centro de importación:
/// 1) reconoce las columnas aunque vengan con otro nombre u orden, 2) revisa fila por fila antes de guardar y
/// 3) entrega al importador de siempre solo las filas correctas, con los encabezados de la plantilla de AUKA.
/// </summary>
public static class Importaciones
{
    public enum Dato { Texto, Rut, Fecha, Nota, Hora, Correo, Numero }

    public sealed record Columna(string Nombre, bool Obligatoria, Dato Tipo, string Ejemplo, string Ayuda, params string[] Alias);

    public sealed record Tipo(string Clave, string Titulo, string Emoji, string Grupo, string Descripcion, string Roles, int MaxFilas,
        Columna[] Columnas, string[] ClaveUnica, string[] Notas);

    private static Columna C(string n, bool o, Dato t, string ej, string ay, params string[] alias) => new(n, o, t, ej, ay, alias);

    public static readonly Tipo[] Todos =
    {
        new("personal", "Personal del colegio", "👥", "1 · Personas", "Profesores/as, UTP, inspectoría y equipo. Crea sus cuentas con clave provisoria; si el RUT ya existe, actualiza sus datos.",
            "SuperAdmin,Director,UTP", 500,
            new[]
            {
                C("Nombre", true, Dato.Texto, "Ana María", "Nombres", "nombres", "nombre funcionario", "nombres funcionario"),
                C("Apellido", false, Dato.Texto, "Rojas Pérez", "Apellidos", "apellidos", "apellido paterno"),
                C("RUT", true, Dato.Rut, "12.345.678-5", "Con dígito verificador", "run", "rut funcionario", "rut docente"),
                C("Correo institucional", true, Dato.Correo, "ana.rojas@colegio.cl", "Con este correo entra a AUKA", "correo", "email", "e mail", "mail", "correo electronico"),
                C("Correo personal", false, Dato.Correo, "ana@gmail.com", "Opcional: recibe copia de los avisos", "email personal"),
                C("Teléfono", false, Dato.Texto, "+56912345678", "", "telefono", "celular", "fono"),
                C("Cargo", true, Dato.Texto, "Docente", "Docente, UTP, Inspector, Inspector general, Director, Orientadora, Psicólogo, Educadora de párvulos, Técnico en párvulos…", "rol", "funcion", "cargo funcion"),
                C("Asignaturas", false, Dato.Texto, "Matemática, Física", "Separadas por coma", "asignatura", "especialidad"),
                C("Curso", false, Dato.Texto, "", "Solo párvulos: su curso, ej. Prekínder A (la educadora queda a cargo; el técnico, en su equipo)", "curso a cargo", "curso asignado")
            }, new[] { "RUT" }, new[] { "Una fila por persona. La clave provisoria se muestra al terminar (guárdala: no se vuelve a mostrar).", "Educadoras y técnicos en párvulos: si escribes su curso (ej. Prekínder A), quedan asignados a él. El curso debe existir antes." }),

        new("alumnos", "Alumnos/as y apoderados/as", "🎒", "1 · Personas", "La nómina del año: crea cursos, alumnos/as, apoderados/as y los vincula. Sirve la nómina del SIGE agregando el apoderado/a.",
            "SuperAdmin,Director,UTP", 1500,
            new[]
            {
                C("Nivel", true, Dato.Texto, "3° Medio", "Ej.: 1° Básico, 3° Medio", "curso", "grado", "desc grado", "descripcion grado", "nivel curso", "glosa grado"),
                C("Letra", false, Dato.Texto, "C", "Letra del curso", "letra curso", "seccion", "paralelo"),
                C("Especialidad", false, Dato.Texto, "", "Solo en técnico-profesional", "mencion"),
                C("RUT alumno", true, Dato.Rut, "21.234.567-1", "RUT del alumno/a", "rut", "run", "rut estudiante", "run alumno", "run estudiante"),
                C("Nombres alumno", true, Dato.Texto, "Florencia Valentina", "", "nombres", "nombre", "nombres estudiante", "nombre alumno"),
                C("Apellidos alumno", false, Dato.Texto, "Miranda Castro", "", "apellidos", "apellidos estudiante", "apellido alumno"),
                C("Correo alumno", false, Dato.Correo, "", "Si no tiene, AUKA le crea uno interno", "email alumno", "correo estudiante", "email"),
                C("Fecha nacimiento", false, Dato.Fecha, "14-05-2009", "dd-mm-aaaa", "fecha de nacimiento", "nacimiento", "fecha nac"),
                C("RUT apoderado", false, Dato.Rut, "12.345.678-5", "Apoderado/a titular o suplente. Si falta, el alumno/a se importa y queda en «Datos por completar»", "run apoderado", "rut apoderado titular"),
                C("Nombres apoderado", false, Dato.Texto, "Álvaro", "", "nombre apoderado", "nombres apoderado titular"),
                C("Apellidos apoderado", false, Dato.Texto, "Miranda Hernández", "", "apellido apoderado"),
                C("Correo apoderado", false, Dato.Correo, "alvaro@gmail.com", "Con este correo entra a AUKA", "email apoderado"),
                C("Teléfono apoderado", false, Dato.Texto, "+56911111111", "", "telefono", "celular apoderado", "fono apoderado"),
                C("Parentesco", false, Dato.Texto, "Padre", "Madre, Padre, Abuela…", "relacion"),
                C("Tipo matrícula", false, Dato.Texto, "Renovación", "Nueva o Renovación", "tipo matricula", "tipo"),
                C("Colegio de origen", false, Dato.Texto, "", "Si viene de otro colegio", "colegio origen", "establecimiento origen"),
                C("RBD", false, Dato.Texto, "", "RBD del colegio de origen", "rbd origen"),
                C("Comuna", false, Dato.Texto, "Antofagasta", "", "comuna residencia"),
                C("PIE", false, Dato.Texto, "No", "Sí o No", "nee")
            }, new[] { "RUT alumno", "RUT apoderado" }, new[] { "Una fila por alumno/a y apoderado/a. Si tiene titular y suplente, van dos filas con el mismo alumno/a.", "Del SIGE sirven RUN + dígito, nombres y apellidos paterno y materno: AUKA los junta solo." }),

        new("jefes", "Profesores/as jefe", "🧑‍🏫", "1 · Personas", "Asigna el profesor/a jefe de cada curso (el profesor/a ya debe estar en Personal).",
            "SuperAdmin,Director,UTP", 300,
            new[]
            {
                C("Nivel", true, Dato.Texto, "3° Medio", "", "curso", "grado", "desc grado"),
                C("Letra", true, Dato.Texto, "C", "", "letra curso", "seccion"),
                C("RUT profesor jefe", true, Dato.Rut, "12.345.678-5", "", "rut", "run", "rut profesor", "rut docente", "rut jefe")
            }, new[] { "Nivel", "Letra" }, Array.Empty<string>()),

        new("evaluaciones", "Calendario de evaluaciones", "🗓️", "2 · Año académico", "Pruebas y trabajos de cada curso y asignatura, con su fecha.",
            "UTP", 3000,
            new[]
            {
                C("Nivel", true, Dato.Texto, "3° Medio", "", "curso", "grado"),
                C("Letra", true, Dato.Texto, "C", "", "letra curso"),
                C("Asignatura", true, Dato.Texto, "Lenguaje", "", "ramo", "subsector"),
                C("Evaluación", true, Dato.Texto, "Prueba 1", "Nombre de la evaluación", "evaluacion", "titulo", "nombre evaluacion"),
                C("Fecha", true, Dato.Fecha, "15-04-2026", "dd-mm-aaaa", "fecha evaluacion"),
                C("Tipo", false, Dato.Texto, "Prueba", "Prueba, Trabajo, Disertación…", "tipo evaluacion"),
                C("Contenido", false, Dato.Texto, "Unidad 1", "", "contenidos", "temario")
            }, new[] { "Nivel", "Letra", "Asignatura", "Evaluación" }, Array.Empty<string>()),

        new("notas", "Notas", "📊", "2 · Año académico", "Notas de los alumnos/as del año. Si la nota ya existe y es distinta, se actualiza y queda en el historial.",
            "UTP", 30000,
            new[]
            {
                C("RUT", true, Dato.Rut, "21.234.567-1", "RUT del alumno/a", "rut alumno", "run", "run alumno", "rut estudiante"),
                C("Asignatura", true, Dato.Texto, "Lenguaje", "", "ramo", "subsector"),
                C("Evaluación", true, Dato.Texto, "N1", "Nombre de la nota o prueba", "evaluacion", "titulo", "nombre evaluacion"),
                C("Nota", true, Dato.Nota, "5,5", "De 1,0 a 7,0", "calificacion", "nota final"),
                C("Fecha", false, Dato.Fecha, "15-04-2026", "dd-mm-aaaa"),
                C("Ponderación", false, Dato.Numero, "1", "Peso de la nota (1 = normal)", "ponderacion", "peso")
            }, new[] { "RUT", "Asignatura", "Evaluación" }, new[] { "Solo alumnos/as matriculados este año en AUKA (impórtalos primero)." }),

        new("asistencia", "Asistencia diaria", "✅", "2 · Año académico", "Asistencia por día de cada alumno/a (por ejemplo, la que llevaban en otra plataforma).",
            "SuperAdmin,UTP", 60000,
            new[]
            {
                C("Fecha", true, Dato.Fecha, "10-03-2026", "dd-mm-aaaa", "dia"),
                C("Nivel", true, Dato.Texto, "3° Medio", "", "curso", "grado"),
                C("Letra", false, Dato.Texto, "C", "", "letra curso"),
                C("RUT", true, Dato.Rut, "21.234.567-1", "RUT del alumno/a", "rut alumno", "run", "run alumno"),
                C("Estado", true, Dato.Texto, "Presente", "Presente, Ausente, Atrasado o Justificado", "asistencia", "estado asistencia"),
                C("Hora llegada", false, Dato.Hora, "08:20", "Solo si llegó atrasado/a", "hora", "hora de llegada"),
                C("Motivo", false, Dato.Texto, "", "Justificativo o motivo", "observacion", "justificativo")
            }, new[] { "Fecha", "RUT" }, new[] { "Justificado cuenta como ausencia (Mineduc)." }),

        new("anotaciones", "Anotaciones", "📒", "3 · Convivencia y clubes", "Anotaciones positivas y negativas de la hoja de vida.",
            "SuperAdmin,Director,UTP", 10000,
            new[]
            {
                C("RUT alumno", true, Dato.Rut, "21.234.567-1", "", "rut", "run", "rut estudiante"),
                C("Tipo", true, Dato.Texto, "Positiva", "Positiva o Negativa", "tipo anotacion"),
                C("Detalle", true, Dato.Texto, "Ayuda a sus compañeros", "", "descripcion", "anotacion", "observacion"),
                C("Fecha", false, Dato.Fecha, "20-05-2026", "dd-mm-aaaa"),
                C("RUT profesor", false, Dato.Rut, "", "Quien la escribió", "rut docente", "rut funcionario")
            }, Array.Empty<string>(), Array.Empty<string>()),

        new("clubes", "Clubes y talleres", "🌟", "3 · Convivencia y clubes", "Clubes extraprogramáticos con su horario, cupo y responsable.",
            "SuperAdmin,Director,UTP", 300,
            new[]
            {
                C("Club", true, Dato.Texto, "Robótica", "", "taller", "nombre club", "nombre"),
                C("Categoría", false, Dato.Texto, "Ciencia", "", "categoria"),
                C("RUT responsable", false, Dato.Rut, "12.345.678-5", "Profesor/a a cargo", "rut", "rut profesor"),
                C("Día", false, Dato.Texto, "Martes", "", "dia"),
                C("Hora inicio", false, Dato.Hora, "15:30", "", "inicio", "desde"),
                C("Hora fin", false, Dato.Hora, "17:00", "", "termino", "hasta", "hora termino"),
                C("Lugar", false, Dato.Texto, "Laboratorio", ""),
                C("Cupo", false, Dato.Numero, "20", ""),
                C("Cupo mínimo", false, Dato.Numero, "8", "", "minimo"),
                C("Niveles", false, Dato.Texto, "7° Básico a 4° Medio", "", "nivel", "para"),
                C("Fecha inicio", false, Dato.Fecha, "", ""),
                C("Fecha fin", false, Dato.Fecha, "", "", "fecha termino"),
                C("Descripción", false, Dato.Texto, "", "", "descripcion")
            }, new[] { "Club" }, Array.Empty<string>()),

        new("inscripciones", "Inscripciones a clubes", "📝", "3 · Convivencia y clubes", "Qué alumnos/as están en cada club.",
            "SuperAdmin,Director,UTP", 5000,
            new[]
            {
                C("RUT alumno", true, Dato.Rut, "21.234.567-1", "", "rut", "run"),
                C("Club", true, Dato.Texto, "Robótica", "", "taller")
            }, new[] { "RUT alumno", "Club" }, Array.Empty<string>())
    };

    public static Tipo? Buscar(string? clave) => Todos.FirstOrDefault(t => t.Clave == clave);

    public static bool PuedeUsar(System.Security.Claims.ClaimsPrincipal u, Tipo t) => t.Roles.Split(',').Any(u.IsInRole);

    /// <summary>Encabezado comparable: sin tildes, minúsculas, sin signos ("Dígito Ver." → "digito ver").</summary>
    public static string Norm(string? s) => Regex.Replace(Csv.Clave((s ?? "").Replace('_', ' ').Replace('-', ' ').Replace('/', ' ')), @"[^a-z0-9 ñ]", "").Trim().Replace("  ", " ");

    public sealed record Mapeo(Columna Columna, string? Origen, string Como);   // Como: "", "unida" (RUN + DV, paterno + materno)

    public sealed record Error(int Fila, string Columna, string Problema, string Valor);

    public sealed class Revision
    {
        public Tipo Tipo { get; init; } = null!;
        public List<Mapeo> Mapeos { get; } = new();
        public List<string> Ignoradas { get; } = new();
        public List<string> FaltanObligatorias { get; } = new();
        public List<string[]> Filas { get; } = new();          // en el orden de Tipo.Columnas (ya limpias)
        public List<int> NumeroFila { get; } = new();          // fila en la planilla original (para los mensajes)
        public List<Error> Errores { get; } = new();
        public HashSet<int> FilasConError { get; } = new();    // índice en Filas
        public int Validas => Filas.Count - FilasConError.Count;
    }

    /// <summary>Reconoce las columnas y revisa cada fila. No guarda nada.</summary>
    public static Revision Revisar(Tipo tipo, List<string> encabezados, List<string[]> filas)
    {
        var rev = new Revision { Tipo = tipo };
        var norm = encabezados.Select(Norm).ToList();
        var usadas = new HashSet<int>();
        int Buscar(params string[] nombres)
        {
            foreach (var n in nombres.Select(Norm))
                for (var i = 0; i < norm.Count; i++)
                    if (!usadas.Contains(i) && norm[i] == n) return i;
            return -1;
        }
        var idx = new Dictionary<Columna, (int A, int B)>();
        // 1° los nombres exactos de la plantilla de AUKA, después los alias (otras plataformas, SIGE)
        foreach (var c in tipo.Columnas) { var i = Buscar(c.Nombre); if (i >= 0) { usadas.Add(i); idx[c] = (i, -1); } }
        foreach (var c in tipo.Columnas.Where(c => !idx.ContainsKey(c)))
        {
            // RUN y dígito verificador en columnas separadas (como el SIGE): se revisa antes que los alias,
            // para no tomar el RUN solo y perder el dígito
            if (c.Tipo == Dato.Rut)
            {
                var sufijo = c.Nombre.Contains("apoderado", StringComparison.OrdinalIgnoreCase) ? " apoderado" : "";
                var a = sufijo.Length == 0
                    ? Buscar("run", "rut", "rut sin dv", "run sin dv", "run alumno", "run estudiante", "rut alumno", "rut estudiante")
                    : Buscar("run" + sufijo, "rut" + sufijo, "rut sin dv" + sufijo, "run sin dv" + sufijo);
                if (a >= 0) { usadas.Add(a); var b = Buscar("dv" + sufijo, "digito verificador" + sufijo, "digito ver" + sufijo, "digito" + sufijo, "dv run" + sufijo); if (b >= 0) { usadas.Add(b); idx[c] = (a, b); continue; } usadas.Remove(a); }
            }
            var i = Buscar(c.Alias);
            if (i >= 0) { usadas.Add(i); idx[c] = (i, -1); continue; }
            // Apellido paterno y materno separados
            if (c.Nombre.StartsWith("Apellido", StringComparison.OrdinalIgnoreCase))
            {
                var sufijo = c.Nombre.Contains("apoderado", StringComparison.OrdinalIgnoreCase) ? " apoderado" : "";
                var a = Buscar("apellido paterno" + sufijo, "paterno" + sufijo, "primer apellido" + sufijo);
                if (a >= 0) { usadas.Add(a); var b = Buscar("apellido materno" + sufijo, "materno" + sufijo, "segundo apellido" + sufijo); if (b >= 0) usadas.Add(b); idx[c] = (a, b); }
            }
        }
        foreach (var c in tipo.Columnas)
        {
            if (idx.TryGetValue(c, out var p))
                rev.Mapeos.Add(new Mapeo(c, encabezados[p.A] + (p.B >= 0 ? " + " + encabezados[p.B] : ""), p.B >= 0 ? "unida" : ""));
            else
            {
                rev.Mapeos.Add(new Mapeo(c, null, ""));
                if (c.Obligatoria) rev.FaltanObligatorias.Add(c.Nombre);
            }
        }
        for (var i = 0; i < encabezados.Count; i++) if (!usadas.Contains(i) && encabezados[i].Trim().Length > 0) rev.Ignoradas.Add(encabezados[i].Trim());
        if (rev.FaltanObligatorias.Count > 0) return rev;

        var vistos = new Dictionary<string, int>();
        for (var f = 0; f < filas.Count; f++)
        {
            var orig = filas[f];
            var numero = f + 2;   // fila 1 = encabezados
            var limpia = new string[tipo.Columnas.Length];
            var conError = false;
            for (var k = 0; k < tipo.Columnas.Length; k++)
            {
                var c = tipo.Columnas[k];
                if (!idx.TryGetValue(c, out var p)) { limpia[k] = ""; continue; }
                string V(int i) => i >= 0 && i < orig.Length ? (orig[i] ?? "").Trim().Trim('"').Trim() : "";
                var valor = p.B < 0 ? V(p.A) : c.Tipo == Dato.Rut ? (V(p.A).Replace(".", "") + (V(p.B).Length > 0 ? "-" + V(p.B) : "")) : (V(p.A) + " " + V(p.B)).Trim();
                valor = valor.Replace("\n", " ").Replace(";", ",");
                if (valor.Length == 0)
                {
                    if (c.Obligatoria) { rev.Errores.Add(new Error(numero, c.Nombre, "Está vacía y es obligatoria", "")); conError = true; }
                    limpia[k] = "";
                    continue;
                }
                switch (c.Tipo)
                {
                    case Dato.Rut:
                        if (Rut.TryValidar(valor, out _, out var fmt)) valor = fmt;
                        else { rev.Errores.Add(new Error(numero, c.Nombre, "RUT inválido (revisa el dígito verificador)", valor)); conError = true; }
                        break;
                    case Dato.Fecha:
                        if (Csv.Fecha(valor.Split(' ')[0]) is DateTime d) valor = d.ToString("dd-MM-yyyy");
                        else { rev.Errores.Add(new Error(numero, c.Nombre, "Fecha no válida (usa dd-mm-aaaa)", valor)); conError = true; }
                        break;
                    case Dato.Nota:
                        if (Csv.Nota(valor) is decimal n) valor = Csv.Nota1(n);
                        else { rev.Errores.Add(new Error(numero, c.Nombre, "Nota fuera de rango (1,0 a 7,0)", valor)); conError = true; }
                        break;
                    case Dato.Hora:
                        if (TimeSpan.TryParse(valor, out var h) && h < TimeSpan.FromHours(24)) valor = h.ToString(@"hh\:mm");
                        else { rev.Errores.Add(new Error(numero, c.Nombre, "Hora no válida (usa hh:mm)", valor)); conError = true; }
                        break;
                    case Dato.Correo:
                        if (!Regex.IsMatch(valor, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) { rev.Errores.Add(new Error(numero, c.Nombre, "Correo no válido", valor)); conError = true; }
                        else valor = valor.ToLowerInvariant();
                        break;
                    case Dato.Numero:
                        if (!decimal.TryParse(valor.Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _))
                        { rev.Errores.Add(new Error(numero, c.Nombre, "Debe ser un número", valor)); conError = true; }
                        break;
                }
                if (valor.Length > 500) valor = valor[..500];
                limpia[k] = valor;
            }
            // Reglas propias de cada planilla
            string Val(string col) { var k = Array.FindIndex(tipo.Columnas, x => x.Nombre == col); return k >= 0 ? limpia[k] : ""; }
            if (tipo.Clave == "asistencia" && Val("Estado").Length > 0 && !Regex.IsMatch(Csv.Clave(Val("Estado")), @"^(p|a|t|j|presente|ausente|atrasad[oa]|justificad[oa])$"))
            { rev.Errores.Add(new Error(numero, "Estado", "Usa Presente, Ausente, Atrasado o Justificado", Val("Estado"))); conError = true; }
            if (tipo.Clave == "anotaciones" && Val("Tipo").Length > 0 && !Regex.IsMatch(Csv.Clave(Val("Tipo")), @"^(positiva|negativa|\+|-|p|n)"))
            { rev.Errores.Add(new Error(numero, "Tipo", "Usa Positiva o Negativa", Val("Tipo"))); conError = true; }
            // Filas repetidas (misma clave en la misma planilla)
            if (tipo.ClaveUnica.Length > 0)
            {
                var clave = string.Join("|", tipo.ClaveUnica.Select(x => Csv.Clave(Val(x))));
                if (clave.Replace("|", "").Length > 0)
                {
                    if (vistos.TryGetValue(clave, out var primera)) { rev.Errores.Add(new Error(numero, string.Join(" + ", tipo.ClaveUnica), $"Repetida (igual a la fila {primera})", "")); conError = true; }
                    else vistos[clave] = numero;
                }
            }
            rev.Filas.Add(limpia);
            rev.NumeroFila.Add(numero);
            if (conError) rev.FilasConError.Add(rev.Filas.Count - 1);
        }
        return rev;
    }

    /// <summary>CSV con los encabezados de AUKA y solo las filas correctas: es lo que recibe el importador de siempre.</summary>
    public static byte[] CsvValidas(Tipo tipo, List<string[]> filas) =>
        Csv.Escribir(new[] { tipo.Columnas.Select(c => (string?)c.Nombre) }.Concat(filas.Select(f => f.Select(v => (string?)v))));

    /// <summary>Plantilla .xlsx: encabezados + una fila de ejemplo + hoja de instrucciones.</summary>
    public static byte[] Plantilla(Tipo t)
    {
        var ayuda = t.Columnas.Select(c => (IList<object?>)new List<object?> { c.Nombre, c.Obligatoria ? "Sí" : "No", c.Ayuda, c.Alias.Length > 0 ? string.Join(", ", c.Alias.Take(6)) : "" }).ToList();
        return Planillas.Escribir(
            new Planillas.Hoja(t.Titulo, t.Columnas.Select(c => c.Nombre).ToList(), new[] { (IList<object?>)t.Columnas.Select(c => (object?)c.Ejemplo).ToList() }),
            new Planillas.Hoja("Instrucciones", new List<string> { "Columna", "Obligatoria", "Qué va", "También se reconoce como" }, ayuda,
                new[] { "En la primera hoja, borra la fila de ejemplo y escribe tus datos. No cambies los encabezados (si vienen de otra plataforma, AUKA los reconoce igual)." }.Concat(t.Notas).ToList()));
    }
}
