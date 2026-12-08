using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Constructor de pruebas sin IA (paso 18) y "sacar del libro" (paso 19).
/// El profesor/a de la asignatura arma la prueba por ítems con 7 tipos de pregunta, puntaje por pregunta y escala 1,0–7,0
/// (exigencia 60% por defecto). La prueba se prueba en pantalla ("Probar la prueba") y se imprime con su pauta.
/// UTP, dirección y el profesor/a jefe la ven en lectura. Los alumnos/as no la ven (en 2026 es solo impresa).
/// La biblioteca de libros es privada de cada profesor/a (hasta 150 MB) y el texto escaneado se lee en el navegador.
/// </summary>
[Authorize(Roles = "Docente,UTP,Director,SuperAdmin")]
public class PruebasController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;
    public PruebasController(ApplicationDbContext context, IWebHostEnvironment env) { _context = context; _env = env; }

    public const long CupoLibros = 150L * 1024 * 1024;
    public const long MaxLibro = 60L * 1024 * 1024;
    private const long MaxImagen = 5L * 1024 * 1024;

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private static string? Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }
    private bool EsDireccion => User.IsInRole("UTP") || User.IsInRole("Director") || User.IsInRole("SuperAdmin");

    // ================================================================ Permisos (igual que el aula)
    private async Task<bool> EditaAsync(Asignatura a)
    {
        if (!User.IsInRole("Docente")) return false;
        var yo = UsuarioId();
        if (a.DocenteId == yo) return true;
        var clave = Csv.Clave(a.Nombre);
        var nombres = await _context.ClasesHorario.AsNoTracking().Where(c => c.CursoId == a.CursoId && c.ProfesorId == yo).Select(c => c.Asignatura).ToListAsync();
        return nombres.Any(n => Csv.Clave(n) == clave);
    }
    private async Task<bool> VeAsync(Asignatura a)
    {
        if (EsDireccion || await EditaAsync(a)) return true;
        var yo = UsuarioId();
        return User.IsInRole("Docente") && await _context.Cursos.AnyAsync(c => c.Id == a.CursoId && c.ProfesorJefeId == yo);
    }

    private async Task<(PruebaEscrita? p, Asignatura? a, IActionResult? fuera)> CargarAsync(int id, bool editar)
    {
        var p = await _context.PruebasEscritas.FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return (null, null, NotFound());
        var a = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == p.AsignaturaId);
        if (a == null) return (null, null, NotFound());
        if (editar ? !await EditaAsync(a) : !await VeAsync(a)) return (null, null, RedirectToAction("AccesoDenegado", "Account"));
        return (p, a, null);
    }

    private async Task TocarAsync(int pruebaId)
    {
        var p = await _context.PruebasEscritas.FirstOrDefaultAsync(x => x.Id == pruebaId);
        if (p != null) p.ModificadoUtc = DateTime.UtcNow;
    }

    // ================================================================ Lista (desde el aula)
    public sealed record FilaPrueba(PruebaEscrita P, int Preguntas, decimal Puntaje, string? Evaluacion);

    [HttpGet]
    public async Task<IActionResult> Index(int asignaturaId)
    {
        var a = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == asignaturaId);
        if (a == null) return NotFound();
        if (!await VeAsync(a)) return RedirectToAction("AccesoDenegado", "Account");
        var l = await _context.PruebasEscritas.AsNoTracking().Where(p => p.AsignaturaId == asignaturaId).OrderByDescending(p => p.ModificadoUtc).ToListAsync();
        var ids = l.Select(p => p.Id).ToList();
        var pregs = await _context.PreguntasPrueba.AsNoTracking().Where(q => ids.Contains(q.PruebaId)).GroupBy(q => q.PruebaId)
            .Select(g => new { g.Key, N = g.Count(), P = g.Sum(x => x.Puntaje) }).ToListAsync();
        var evs = await _context.Evaluaciones.AsNoTracking().Where(e => e.AsignaturaId == asignaturaId).OrderBy(e => e.Fecha).ToListAsync();
        ViewBag.Ramo = a;
        ViewBag.Curso = await _context.Cursos.AsNoTracking().Where(c => c.Id == a.CursoId).Select(c => (c.Nombre + " " + c.Letra).Trim()).FirstAsync();
        ViewBag.Edita = await EditaAsync(a);
        ViewBag.Evaluaciones = evs;
        ViewBag.Otros = await OtrasAsignaturasAsync(a.Id);
        return View(l.Select(p => new FilaPrueba(p, pregs.FirstOrDefault(x => x.Key == p.Id)?.N ?? 0, pregs.FirstOrDefault(x => x.Key == p.Id)?.P ?? 0,
            evs.FirstOrDefault(e => e.Id == p.EvaluacionId)?.Titulo)).ToList());
    }

    /// <summary>Otras asignaturas donde este profesor/a hace clases (para duplicar una prueba a otro curso).</summary>
    private async Task<List<OpcionVm>> OtrasAsignaturasAsync(int actual)
    {
        if (!User.IsInRole("Docente")) return new();
        var yo = UsuarioId();
        var anio = AsistenciaController.Hoy.Year;
        var l = await _context.Asignaturas.AsNoTracking().Where(a => a.Curso != null && a.Curso.AnioAcademico == anio)
            .Select(a => new { a.Id, a.Nombre, a.CursoId, a.DocenteId, C = a.Curso!.Nombre + " " + a.Curso.Letra }).ToListAsync();
        var horario = await _context.ClasesHorario.AsNoTracking().Where(c => c.ProfesorId == yo).Select(c => new { c.CursoId, c.Asignatura }).ToListAsync();
        return l.Where(a => a.DocenteId == yo || horario.Any(h => h.CursoId == a.CursoId && Csv.Clave(h.Asignatura) == Csv.Clave(a.Nombre)))
            .OrderBy(a => a.Nombre).ThenBy(a => Niveles.Orden(a.C)).Select(a => new OpcionVm(a.Id, $"{a.Nombre} · {a.C.Trim()}")).ToList();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(int asignaturaId, string? titulo, int? evaluacionId)
    {
        var a = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == asignaturaId);
        if (a == null) return NotFound();
        if (!await EditaAsync(a)) return RedirectToAction("AccesoDenegado", "Account");
        var ev = evaluacionId == null ? null : await _context.Evaluaciones.AsNoTracking().FirstOrDefaultAsync(e => e.Id == evaluacionId && e.AsignaturaId == asignaturaId);
        var t = Corta(titulo, 200) ?? ev?.Titulo ?? "Prueba de " + a.Nombre;
        var col = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => new { c.Id }).FirstOrDefaultAsync();
        var p = new PruebaEscrita
        {
            AsignaturaId = a.Id, CursoId = a.CursoId, EvaluacionId = ev?.Id, Titulo = t, CreadoPorId = UsuarioId(),
            Fecha = ev == null ? null : DateOnly.FromDateTime(HoraChile.ALocal(ev.Fecha)),
            Instrucciones = "Lee con atención cada pregunta antes de responder. Usa lápiz pasta azul o negro. No se permite el uso de corrector."
        };
        _context.PruebasEscritas.Add(p);
        await _context.SaveChangesAsync();
        _context.ItemsPrueba.Add(new ItemPrueba { PruebaId = p.Id, Orden = 1, Titulo = "Selección múltiple", Instrucciones = "Encierra en un círculo la letra de la alternativa correcta." });
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Editar), new { id = p.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicar(int id, int asignaturaId)
    {
        var (p, _, fuera) = await CargarAsync(id, false);
        if (fuera != null) return fuera;
        var destino = await _context.Asignaturas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == asignaturaId);
        if (destino == null || !await EditaAsync(destino)) return RedirectToAction("AccesoDenegado", "Account");
        var copia = new PruebaEscrita
        {
            AsignaturaId = destino.Id, CursoId = destino.CursoId, Titulo = p!.Titulo.Length > 190 ? p.Titulo[..190] : p.Titulo + (destino.Id == p.AsignaturaId ? " (copia)" : ""),
            Instrucciones = p.Instrucciones, Exigencia = p.Exigencia, NotaMinima = p.NotaMinima, NotaMaxima = p.NotaMaxima, NotaAprobacion = p.NotaAprobacion,
            MinutosDuracion = p.MinutosDuracion, CreadoPorId = UsuarioId()
        };
        _context.PruebasEscritas.Add(copia);
        await _context.SaveChangesAsync();
        var items = await _context.ItemsPrueba.AsNoTracking().Where(i => i.PruebaId == id).OrderBy(i => i.Orden).ToListAsync();
        var preguntas = await _context.PreguntasPrueba.AsNoTracking().Where(q => q.PruebaId == id).ToListAsync();
        foreach (var it in items)
        {
            var ni = new ItemPrueba { PruebaId = copia.Id, Orden = it.Orden, Titulo = it.Titulo, Instrucciones = it.Instrucciones };
            _context.ItemsPrueba.Add(ni);
            await _context.SaveChangesAsync();
            foreach (var q in preguntas.Where(q => q.ItemId == it.Id))
            {
                string? img = null;
                if (q.ImagenRuta != null && ArchivosAula.Ruta(_env, q.ImagenRuta) is string abs && System.IO.File.Exists(abs))
                {
                    var bytes = await System.IO.File.ReadAllBytesAsync(abs);
                    img = await GuardarImagenAsync(bytes, Path.GetExtension(abs));
                }
                _context.PreguntasPrueba.Add(new PreguntaPrueba
                {
                    PruebaId = copia.Id, ItemId = ni.Id, Orden = q.Orden, Tipo = q.Tipo, Enunciado = q.Enunciado, Datos = q.Datos, Puntaje = q.Puntaje,
                    Dificultad = q.Dificultad, ImagenRuta = img, Fuente = q.Fuente
                });
            }
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Prueba copiada. Revisa la fecha y la evaluación del calendario.";
        return RedirectToAction(nameof(Editar), new { id = copia.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Quitar(int id)
    {
        var (p, a, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        var preguntas = await _context.PreguntasPrueba.Where(q => q.PruebaId == id).ToListAsync();
        foreach (var q in preguntas.Where(q => q.ImagenRuta != null)) BorrarArchivo(q.ImagenRuta);
        _context.PreguntasPrueba.RemoveRange(preguntas);
        _context.ItemsPrueba.RemoveRange(await _context.ItemsPrueba.Where(i => i.PruebaId == id).ToListAsync());
        _context.PruebasEscritas.Remove(p!);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Prueba eliminada.";
        return RedirectToAction(nameof(Index), new { asignaturaId = a!.Id });
    }

    // ================================================================ Editor
    public sealed class EditorVm
    {
        public PruebaEscrita Prueba { get; set; } = null!;
        public Asignatura Ramo { get; set; } = null!;
        public string Curso { get; set; } = "";
        public string Profesor { get; set; } = "";
        public bool Edita { get; set; }
        public List<ItemPrueba> Items { get; set; } = new();
        public List<PreguntaPrueba> Preguntas { get; set; } = new();
        public List<Evaluacion> Evaluaciones { get; set; } = new();
        public Colegio Colegio { get; set; } = null!;
        public decimal Total => Preguntas.Sum(p => p.Puntaje);
        public List<LibroDocente> Libros { get; set; } = new();
    }

    private async Task<EditorVm> VmAsync(PruebaEscrita p, Asignatura a)
    {
        var vm = new EditorVm { Prueba = p, Ramo = a, Edita = await EditaAsync(a) };
        vm.Curso = await _context.Cursos.AsNoTracking().Where(c => c.Id == p.CursoId).Select(c => (c.Nombre + " " + c.Letra).Trim()).FirstOrDefaultAsync() ?? "";
        vm.Profesor = await _context.Usuarios.AsNoTracking().Where(u => u.Id == p.CreadoPorId).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync() ?? "";
        vm.Items = await _context.ItemsPrueba.AsNoTracking().Where(i => i.PruebaId == p.Id).OrderBy(i => i.Orden).ThenBy(i => i.Id).ToListAsync();
        // En el orden de la hoja: ítem por ítem, y dentro de cada ítem por su orden
        var posItem = vm.Items.Select((it, i) => (it.Id, i)).ToDictionary(x => x.Id, x => x.i);
        vm.Preguntas = (await _context.PreguntasPrueba.AsNoTracking().Where(q => q.PruebaId == p.Id).ToListAsync())
            .OrderBy(q => posItem.GetValueOrDefault(q.ItemId, int.MaxValue)).ThenBy(q => q.Orden).ThenBy(q => q.Id).ToList();
        vm.Evaluaciones = await _context.Evaluaciones.AsNoTracking().Where(e => e.AsignaturaId == a.Id).OrderBy(e => e.Fecha).ToListAsync();
        vm.Colegio = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == p.ColegioId);
        var yo = UsuarioId();
        if (vm.Edita) vm.Libros = await _context.LibrosDocente.AsNoTracking().Where(l => l.DocenteId == yo).OrderBy(l => l.Nombre).ToListAsync();
        return vm;
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var (p, a, fuera) = await CargarAsync(id, false);
        if (fuera != null) return fuera;
        return View(await VmAsync(p!, a!));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Datos(int id, string? titulo, string? instrucciones, DateOnly? fecha, int exigencia, int? minutos, int? evaluacionId)
    {
        var (p, a, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        p!.Titulo = Corta(titulo, 200) ?? p.Titulo;
        p.Instrucciones = Corta(instrucciones, 2000);
        p.Fecha = fecha;
        p.Exigencia = Math.Clamp(exigencia, 50, 80);
        p.MinutosDuracion = minutos is > 0 and <= 300 ? minutos : null;
        p.EvaluacionId = evaluacionId != null && await _context.Evaluaciones.AnyAsync(e => e.Id == evaluacionId && e.AsignaturaId == a!.Id) ? evaluacionId : null;
        p.ModificadoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Datos de la prueba guardados.";
        return RedirectToAction(nameof(Editar), new { id });
    }

    // ---------------- Ítems
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarItem(int id, int? itemId, string? titulo, string? instrucciones)
    {
        var (p, _, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        titulo = Corta(titulo, 200);
        if (titulo == null) { TempData["Error"] = "Escribe el nombre del ítem (por ejemplo «Verdadero o falso»)."; return RedirectToAction(nameof(Editar), new { id }); }
        if (itemId == null)
        {
            var orden = (await _context.ItemsPrueba.Where(i => i.PruebaId == id).MaxAsync(i => (int?)i.Orden) ?? 0) + 1;
            _context.ItemsPrueba.Add(new ItemPrueba { PruebaId = id, Orden = orden, Titulo = titulo, Instrucciones = Corta(instrucciones, 1000) });
        }
        else
        {
            var it = await _context.ItemsPrueba.FirstOrDefaultAsync(i => i.Id == itemId && i.PruebaId == id);
            if (it == null) return NotFound();
            it.Titulo = titulo; it.Instrucciones = Corta(instrucciones, 1000);
        }
        p!.ModificadoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return Redirect(Url.Action(nameof(Editar), new { id }) + "#fin");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoverItem(int id, int itemId, int dir)
    {
        var (_, _, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        var items = await _context.ItemsPrueba.Where(i => i.PruebaId == id).OrderBy(i => i.Orden).ThenBy(i => i.Id).ToListAsync();
        var k = items.FindIndex(i => i.Id == itemId);
        var j = k + (dir < 0 ? -1 : 1);
        if (k >= 0 && j >= 0 && j < items.Count) (items[k], items[j]) = (items[j], items[k]);
        for (var i = 0; i < items.Count; i++) items[i].Orden = i + 1;
        await TocarAsync(id);
        await _context.SaveChangesAsync();
        return Redirect(Url.Action(nameof(Editar), new { id }) + "#it" + itemId);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarItem(int id, int itemId)
    {
        var (_, _, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        var it = await _context.ItemsPrueba.FirstOrDefaultAsync(i => i.Id == itemId && i.PruebaId == id);
        if (it == null) return NotFound();
        var pregs = await _context.PreguntasPrueba.Where(q => q.ItemId == itemId).ToListAsync();
        foreach (var q in pregs.Where(q => q.ImagenRuta != null)) BorrarArchivo(q.ImagenRuta);
        _context.PreguntasPrueba.RemoveRange(pregs);
        _context.ItemsPrueba.Remove(it);
        await TocarAsync(id);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Ítem eliminado con sus preguntas.";
        return RedirectToAction(nameof(Editar), new { id });
    }

    // ---------------- Preguntas
    private static List<string> Lineas(string? s) => (s ?? "").Replace("\r", "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Take(20).Select(x => x.Length > 300 ? x[..300] : x).ToList();

    /// <summary>Arma los datos de la pregunta desde el formulario. Devuelve un error si falta algo.</summary>
    private static (PruebaDatos d, string? error) LeerDatos(string tipo, string enunciado, IFormCollection f)
    {
        var d = new PruebaDatos();
        switch (tipo)
        {
            case "Alternativas":
                d.Opciones = Enumerable.Range(0, 6).Select(i => (f[$"opcion{i}"].ToString() ?? "").Trim()).Where(x => x.Length > 0).Select(x => x.Length > 500 ? x[..500] : x).ToList();
                _ = int.TryParse(f["correcta"], out var c);
                // la correcta se marca sobre las 6 casillas; se recalcula sobre las alternativas no vacías
                var llenas = Enumerable.Range(0, 6).Where(i => !string.IsNullOrWhiteSpace(f[$"opcion{i}"])).ToList();
                d.Correcta = Math.Max(0, llenas.IndexOf(c));
                if (d.Opciones.Count < 2) return (d, "Escribe al menos 2 alternativas.");
                if (!llenas.Contains(c)) return (d, "Marca cuál alternativa es la correcta.");
                break;
            case "VerdaderoFalso":
                d.Verdadero = f["verdadero"] == "true";
                d.Justificar = f["justificar"] == "true";
                d.Pauta = Corta(f["pauta"], 1000);
                break;
            case "Corta":
                d.Respuesta = Corta(f["respuesta"], 300);
                if (d.Respuesta == null) return (d, "Escribe la respuesta correcta (si hay varias aceptadas, sepáralas con |).");
                break;
            case "Desarrollo":
                d.Pauta = Corta(f["pauta"], 2000);
                d.Lineas = int.TryParse(f["lineas"], out var n) ? Math.Clamp(n, 2, 30) : 6;
                break;
            case "Completar":
                d.Banco = f["banco"] == "true";
                if (PruebaDatos.EspaciosCompletar(enunciado).Count == 0) return (d, "Marca entre [[ ]] lo que va en cada espacio. Ejemplo: La capital de Chile es [[Santiago]].");
                break;
            case "Ordenar":
                d.Elementos = Lineas(f["elementos"]);
                if (d.Elementos.Count < 2) return (d, "Escribe al menos 2 elementos, uno por línea, en el orden correcto.");
                break;
            case "Emparejar":
                foreach (var l in Lineas(f["pares"]))
                {
                    var k = l.IndexOf('=');
                    if (k <= 0 || k == l.Length - 1) return (d, $"Cada línea debe tener la forma «término = definición». Revisa: «{l}».");
                    d.ColumnaA.Add(l[..k].Trim()); d.ColumnaB.Add(l[(k + 1)..].Trim());
                }
                if (d.ColumnaA.Count < 2) return (d, "Escribe al menos 2 pares, uno por línea: término = definición.");
                break;
            default: return (d, "Elige el tipo de pregunta.");
        }
        return (d, null);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxImagen + 1024 * 1024)]
    public async Task<IActionResult> GuardarPregunta(int id, int itemId, int? preguntaId, string? tipo, string? enunciado, string? puntaje, string? dificultad,
        string? fuente, IFormFile? imagen, bool quitarImagen = false)
    {
        // El puntaje se lee igual en cualquier PC (punto o coma decimal), sin depender del idioma de Windows
        _ = decimal.TryParse((puntaje ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var pts);
        var (p, _, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        var it = await _context.ItemsPrueba.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId && i.PruebaId == id);
        if (it == null) return NotFound();
        tipo ??= "";
        var en = Corta(enunciado, 4000) ?? "";
        var (d, error) = LeerDatos(tipo, en, Request.Form);
        if (error == null && en.Length == 0 && tipo != "Ordenar" && tipo != "Emparejar") error = "Escribe la pregunta.";
        if (error == null && (pts <= 0 || pts > 100)) error = "El puntaje debe ser mayor que 0 (y hasta 100).";
        if (error == null && imagen != null && (imagen.Length > MaxImagen || !EsImagen(imagen.FileName))) error = "La imagen debe ser PNG, JPG o GIF de hasta 5 MB.";
        if (error != null) { TempData["Error"] = error; TempData["Borrador"] = $"{itemId}|{tipo}"; return Redirect(Url.Action(nameof(Editar), new { id }) + "#it" + itemId); }

        PreguntaPrueba q;
        if (preguntaId == null)
        {
            var orden = (await _context.PreguntasPrueba.Where(x => x.ItemId == itemId).MaxAsync(x => (int?)x.Orden) ?? 0) + 1;
            q = new PreguntaPrueba { PruebaId = id, ItemId = itemId, Orden = orden };
            _context.PreguntasPrueba.Add(q);
        }
        else
        {
            q = await _context.PreguntasPrueba.FirstOrDefaultAsync(x => x.Id == preguntaId && x.PruebaId == id) ?? throw new InvalidOperationException();
        }
        q.Tipo = tipo; q.Enunciado = en; q.Datos = d.AJson(); q.Puntaje = Math.Round(pts, 1);
        q.Dificultad = dificultad is "Fácil" or "Media" or "Difícil" ? dificultad : null;
        q.Fuente = Corta(fuente, 200);
        if (quitarImagen && q.ImagenRuta != null) { BorrarArchivo(q.ImagenRuta); q.ImagenRuta = null; }
        if (imagen != null)
        {
            using var ms = new MemoryStream();
            await imagen.CopyToAsync(ms);
            if (q.ImagenRuta != null) BorrarArchivo(q.ImagenRuta);
            q.ImagenRuta = await GuardarImagenAsync(ms.ToArray(), Path.GetExtension(imagen.FileName));
        }
        p!.ModificadoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return Redirect(Url.Action(nameof(Editar), new { id }) + "#q" + q.Id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoverPregunta(int id, int preguntaId, int dir)
    {
        var (_, _, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        var q = await _context.PreguntasPrueba.FirstOrDefaultAsync(x => x.Id == preguntaId && x.PruebaId == id);
        if (q == null) return NotFound();
        var l = await _context.PreguntasPrueba.Where(x => x.ItemId == q.ItemId).OrderBy(x => x.Orden).ThenBy(x => x.Id).ToListAsync();
        var k = l.FindIndex(x => x.Id == preguntaId);
        var j = k + (dir < 0 ? -1 : 1);
        if (j >= 0 && j < l.Count) (l[k], l[j]) = (l[j], l[k]);
        for (var i = 0; i < l.Count; i++) l[i].Orden = i + 1;
        await TocarAsync(id);
        await _context.SaveChangesAsync();
        return Redirect(Url.Action(nameof(Editar), new { id }) + "#q" + preguntaId);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarPregunta(int id, int preguntaId)
    {
        var (_, _, fuera) = await CargarAsync(id, true);
        if (fuera != null) return fuera;
        var q = await _context.PreguntasPrueba.FirstOrDefaultAsync(x => x.Id == preguntaId && x.PruebaId == id);
        if (q == null) return NotFound();
        if (q.ImagenRuta != null) BorrarArchivo(q.ImagenRuta);
        _context.PreguntasPrueba.Remove(q);
        await TocarAsync(id);
        await _context.SaveChangesAsync();
        return Redirect(Url.Action(nameof(Editar), new { id }) + "#it" + q.ItemId);
    }

    // ---------------- Imágenes
    private static bool EsImagen(string nombre) => Path.GetExtension(nombre).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif";

    private async Task<string> GuardarImagenAsync(byte[] bytes, string ext)
    {
        ext = ext.ToLowerInvariant() is ".jpg" or ".jpeg" or ".gif" ? ext.ToLowerInvariant() : ".png";
        var rel = Path.Combine("pruebas", ColegioId().ToString(), Guid.NewGuid().ToString("N") + ext).Replace('\\', '/');
        var abs = Path.Combine(_env.ContentRootPath, "App_Data", rel);
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        await System.IO.File.WriteAllBytesAsync(abs, bytes);
        return rel;
    }

    private void BorrarArchivo(string? rel)
    {
        if (rel == null || ArchivosAula.Ruta(_env, rel) is not string abs) return;
        try { if (System.IO.File.Exists(abs)) System.IO.File.Delete(abs); } catch { /* si no se puede borrar, queda huérfano y no molesta */ }
    }

    [HttpGet]
    public async Task<IActionResult> Imagen(int id)
    {
        var q = await _context.PreguntasPrueba.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (q?.ImagenRuta == null || ArchivosAula.Ruta(_env, q.ImagenRuta) is not string abs || !System.IO.File.Exists(abs)) return NotFound();
        var (_, _, fuera) = await CargarAsync(q.PruebaId, false);
        if (fuera != null) return fuera;
        Response.Headers.CacheControl = "private, max-age=3600";
        return PhysicalFile(abs, ArchivosAula.Tipo(abs));
    }

    // ================================================================ Probar e imprimir
    [HttpGet]
    public async Task<IActionResult> Probar(int id)
    {
        var (p, a, fuera) = await CargarAsync(id, false);
        if (fuera != null) return fuera;
        return View(await VmAsync(p!, a!));
    }

    [HttpGet]
    public async Task<IActionResult> Imprimir(int id, bool pauta = false)
    {
        var (p, a, fuera) = await CargarAsync(id, false);
        if (fuera != null) return fuera;
        ViewBag.Pauta = pauta;
        return View(await VmAsync(p!, a!));
    }

    // ================================================================ Paso 19 · Biblioteca privada y "sacar del libro"
    private async Task<long> UsadoAsync(int docenteId) => await _context.LibrosDocente.Where(l => l.DocenteId == docenteId).SumAsync(l => (long?)l.Bytes) ?? 0;

    [Authorize(Roles = "Docente")]
    [HttpGet]
    public async Task<IActionResult> Biblioteca(int? pruebaId)
    {
        var yo = UsuarioId();
        ViewBag.Usado = await UsadoAsync(yo);
        ViewBag.PruebaId = pruebaId;
        return View(await _context.LibrosDocente.AsNoTracking().Where(l => l.DocenteId == yo).OrderBy(l => l.Nombre).ToListAsync());
    }

    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxLibro + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxLibro + 2 * 1024 * 1024)]
    public async Task<IActionResult> SubirLibro(IFormFile? archivo, int? pruebaId)
    {
        var yo = UsuarioId();
        if (archivo == null || archivo.Length == 0) { TempData["Error"] = "Elige un PDF."; return RedirectToAction(nameof(Biblioteca), new { pruebaId }); }
        if (Path.GetExtension(archivo.FileName).ToLowerInvariant() != ".pdf") { TempData["Error"] = "Solo se aceptan archivos PDF."; return RedirectToAction(nameof(Biblioteca), new { pruebaId }); }
        if (archivo.Length > MaxLibro) { TempData["Error"] = "El PDF supera los 60 MB. Divídelo por capítulos."; return RedirectToAction(nameof(Biblioteca), new { pruebaId }); }
        if (await UsadoAsync(yo) + archivo.Length > CupoLibros)
        { TempData["Error"] = "No queda espacio en tu biblioteca (150 MB). Quita algún libro que ya no uses."; return RedirectToAction(nameof(Biblioteca), new { pruebaId }); }
        // Debe ser un PDF de verdad (empieza con %PDF)
        var cab = new byte[5];
        using (var s = archivo.OpenReadStream()) { _ = await s.ReadAsync(cab.AsMemory(0, 5)); }
        if (System.Text.Encoding.ASCII.GetString(cab) != "%PDF-") { TempData["Error"] = "El archivo no es un PDF válido."; return RedirectToAction(nameof(Biblioteca), new { pruebaId }); }
        var rel = Path.Combine("libros", ColegioId().ToString(), yo.ToString(), Guid.NewGuid().ToString("N") + ".pdf").Replace('\\', '/');
        var abs = Path.Combine(_env.ContentRootPath, "App_Data", rel);
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        using (var fs = System.IO.File.Create(abs)) await archivo.CopyToAsync(fs);
        var l = new LibroDocente { DocenteId = yo, Nombre = ArchivosAula.NombreLimpio(archivo.FileName), Ruta = rel, Bytes = archivo.Length };
        _context.LibrosDocente.Add(l);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Libro agregado a tu biblioteca.";
        return pruebaId != null ? RedirectToAction(nameof(Libro), new { id = l.Id, pruebaId }) : RedirectToAction(nameof(Biblioteca));
    }

    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarLibro(int id)
    {
        var yo = UsuarioId();
        var l = await _context.LibrosDocente.FirstOrDefaultAsync(x => x.Id == id && x.DocenteId == yo);
        if (l == null) return NotFound();
        BorrarArchivo(l.Ruta);
        _context.LibrosDocente.Remove(l);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Libro quitado de tu biblioteca. Lo que ya pegaste en tus pruebas se mantiene.";
        return RedirectToAction(nameof(Biblioteca));
    }

    /// <summary>El PDF (solo para quien lo subió), para mostrarlo en el visor.</summary>
    [Authorize(Roles = "Docente")]
    [HttpGet]
    public async Task<IActionResult> LibroPdf(int id)
    {
        var yo = UsuarioId();
        var l = await _context.LibrosDocente.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.DocenteId == yo);
        if (l == null || ArchivosAula.Ruta(_env, l.Ruta) is not string abs || !System.IO.File.Exists(abs)) return NotFound();
        Response.Headers.CacheControl = "private, max-age=3600";
        return PhysicalFile(abs, "application/pdf", enableRangeProcessing: true);
    }

    [Authorize(Roles = "Docente")]
    [HttpGet]
    public async Task<IActionResult> Libro(int id, int? pruebaId)
    {
        var yo = UsuarioId();
        var l = await _context.LibrosDocente.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.DocenteId == yo);
        if (l == null) return NotFound();
        ViewBag.Prueba = null;
        if (pruebaId != null)
        {
            var (p, a, fuera) = await CargarAsync(pruebaId.Value, true);
            if (fuera != null) return fuera;
            ViewBag.Prueba = p;
            ViewBag.Items = await _context.ItemsPrueba.AsNoTracking().Where(i => i.PruebaId == p!.Id).OrderBy(i => i.Orden).ToListAsync();
        }
        return View(l);
    }

    /// <summary>
    /// Pega lo recortado del libro en la prueba: como imagen (el recorte) y/o como texto (leído del PDF o con OCR en el navegador).
    /// Crea una pregunta nueva en el ítem elegido; el profesor/a la completa después en el editor.
    /// </summary>
    [Authorize(Roles = "Docente")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Pegar(int pruebaId, int itemId, string? tipo, string? texto, string? imagenData, string? fuente)
    {
        var (p, _, fuera) = await CargarAsync(pruebaId, true);
        if (fuera != null) return fuera;
        var it = await _context.ItemsPrueba.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId && i.PruebaId == pruebaId);
        if (it == null) return NotFound();
        texto = Corta(texto, 4000);
        byte[]? png = null;
        if (!string.IsNullOrEmpty(imagenData) && imagenData.StartsWith("data:image/png;base64,"))
        {
            try { png = Convert.FromBase64String(imagenData["data:image/png;base64,".Length..]); } catch { png = null; }
            if (png != null && png.Length > MaxImagen) { TempData["Error"] = "El recorte es muy grande: elige un área más chica."; return RedirectToAction(nameof(Editar), new { id = pruebaId }); }
        }
        if (texto == null && png == null) { TempData["Error"] = "No llegó ni texto ni imagen del recorte."; return RedirectToAction(nameof(Editar), new { id = pruebaId }); }
        tipo = PruebaDatos.Tipos.Any(t => t.Clave == tipo) ? tipo! : "Desarrollo";
        var orden = (await _context.PreguntasPrueba.Where(x => x.ItemId == itemId).MaxAsync(x => (int?)x.Orden) ?? 0) + 1;
        var d = new PruebaDatos();
        if (tipo == "Alternativas") { d.Opciones = new() { "Alternativa a", "Alternativa b", "Alternativa c", "Alternativa d" }; }
        if (tipo == "Ordenar") d.Elementos = new() { "Primero", "Segundo" };
        if (tipo == "Emparejar") { d.ColumnaA = new() { "Término 1", "Término 2" }; d.ColumnaB = new() { "Definición 1", "Definición 2" }; }
        var q = new PreguntaPrueba
        {
            PruebaId = pruebaId, ItemId = itemId, Orden = orden, Tipo = tipo, Datos = d.AJson(), Puntaje = 1, Fuente = Corta(fuente, 200),
            Enunciado = texto ?? "Observa la imagen y responde:"
        };
        if (png != null) q.ImagenRuta = await GuardarImagenAsync(png, ".png");
        _context.PreguntasPrueba.Add(q);
        p!.ModificadoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Recorte pegado como pregunta nueva. Complétala aquí: tipo, respuesta correcta y puntaje.";
        return Redirect(Url.Action(nameof(Editar), new { id = pruebaId }) + "#q" + q.Id);
    }
}
