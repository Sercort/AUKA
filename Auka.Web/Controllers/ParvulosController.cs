using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Educación parvularia (prekínder y kínder). Cada curso tiene una educadora de párvulos (queda como "profesora jefe")
/// y sus técnicos en párvulos. Aquí no hay notas, evaluaciones, situación final ni pruebas: el Decreto 67/2018 rige
/// solo para básica y media. Lo que sí hay:
///  - lista diaria (educadora o técnico),
///  - registro de observaciones que avisa al apoderado/a (no son anotaciones),
///  - pauta de logros por ámbito (Bases Curriculares de la Educación Parvularia, Decreto 481/2018), que edita solo la educadora,
///  - informe al hogar por semestre, que la educadora publica al apoderado/a,
///  - retiros y personas autorizadas a retirar.
/// La educadora y sus técnicos ven solo su curso; UTP, dirección y el administrador ven todos.
/// El apoderado/a entra solo al informe publicado, al archivo de un aviso y a responder pedidos (cada acción lo revisa);
/// todo lo demás pasa por AccesoAsync, que a un apoderado/a le responde "Ninguno".
/// </summary>
[Authorize(Roles = "EducadoraParvulos,TecnicoParvulos,SuperAdmin,Director,UTP,Apoderado")]
public class ParvulosController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly INotificacionService _notif;
    private readonly IWebHostEnvironment _env;
    public ParvulosController(ApplicationDbContext context, INotificacionService notif, IWebHostEnvironment env) { _context = context; _notif = notif; _env = env; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private bool EsGestion => User.IsInRole("SuperAdmin") || User.IsInRole("Director") || User.IsInRole("UTP");
    private static string? Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }

    public enum Acceso { Ninguno, Tecnico, Educadora, Gestion }
    public sealed record Nino(int Id, string Nombre, string Rut, DateOnly? Nacimiento);
    public sealed record CursoFila(Curso C, string? Educadora, List<string> Tecnicos, int Ninos, int PresentesHoy, bool ListaHoy);
    public sealed record ObsFila(ObservacionParvulo O, string Nino, string Autor);
    public sealed record ApoFila(string Nino, string Nombre, string Parentesco, string Telefono, bool Titular);
    public sealed record AutFila(string Nino, AutorizadoRetiro A);
    public sealed record RetiroFila(string Nino, RetiroEstudiante R);
    public sealed record RespuestaFila(string Nino, string Estado, string? Comentario);
    public sealed record AvisoFila(AvisoParvulo A, string Autor, List<RespuestaFila> Respuestas, int Ninos)
    {
        public int Cuenta(string estado) => Respuestas.Count(r => r.Estado == estado);
        public int SinResponder => Math.Max(0, Ninos - Respuestas.Count);
    }
    public static readonly string[] TiposAviso = { "Aviso", "Material", "Pedido" };
    public static readonly string[] EstadosPedido = { "Lo enviaré", "Ya lo envié", "No puedo" };
    public static string TipoAvisoTexto(string t) => t switch { "Material" => "📎 Material de apoyo", "Pedido" => "🧺 Pedido de materiales", _ => "📣 Aviso" };

    public sealed class CursoVm
    {
        public Curso Curso { get; set; } = null!;
        public Acceso Acceso { get; set; }
        public DateOnly Fecha { get; set; }
        public int Periodo { get; set; }
        public string? Educadora { get; set; }
        public List<string> Tecnicos { get; set; } = new();
        public List<Nino> Ninos { get; set; } = new();
        public Dictionary<int, (EstadoAsistencia Estado, string? Obs)> Lista { get; set; } = new();
        public bool ListaPasada { get; set; }
        public Dictionary<int, decimal?> AsistenciaAnio { get; set; } = new();
        public List<ObsFila> Observaciones { get; set; } = new();
        public Dictionary<int, (int L, int ED, int PL)> Logros { get; set; } = new();
        public Dictionary<int, InformeParvulo> Informes { get; set; } = new();
        public List<ApoFila> Apoderados { get; set; } = new();
        public List<AutFila> Autorizados { get; set; } = new();
        public List<RetiroFila> RetirosHoy { get; set; } = new();
        public List<AvisoFila> Avisos { get; set; } = new();
    }

    // Cursos de párvulos del año a los que entra la persona
    private async Task<List<Curso>> MisCursosAsync()
    {
        var anio = AsistenciaController.Hoy.Year;
        var todos = (await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio).ToListAsync())
            .Where(c => PautaParvulos.EsParvulo(c.Nombre)).ToList();
        if (EsGestion) return todos;
        var yo = UsuarioId();
        var comoTecnico = await _context.CursosPersonal.AsNoTracking().Where(x => x.UsuarioId == yo && x.Activo).Select(x => x.CursoId).ToListAsync();
        return todos.Where(c => c.ProfesorJefeId == yo || comoTecnico.Contains(c.Id)).ToList();
    }

    private async Task<Acceso> AccesoAsync(Curso c)
    {
        if (!PautaParvulos.EsParvulo(c.Nombre)) return Acceso.Ninguno;
        if (EsGestion) return Acceso.Gestion;
        var yo = UsuarioId();
        if (User.IsInRole("EducadoraParvulos") && c.ProfesorJefeId == yo) return Acceso.Educadora;
        if (await _context.CursosPersonal.AnyAsync(x => x.CursoId == c.Id && x.UsuarioId == yo && x.Activo)) return Acceso.Tecnico;
        return Acceso.Ninguno;
    }
    private static bool EditaPauta(Acceso a) => a is Acceso.Educadora or Acceso.Gestion;

    private async Task<List<Nino>> NinosAsync(int cursoId) =>
        (await _context.Estudiantes.AsNoTracking().Where(e => e.CursoId == cursoId && e.Usuario != null && e.Usuario.Activo)
            .Select(e => new { e.Id, e.Usuario!.Nombre, e.Usuario.Apellido, e.Usuario.Rut, e.FechaNacimiento }).ToListAsync())
        .OrderBy(e => e.Apellido).ThenBy(e => e.Nombre).Select(e => new Nino(e.Id, e.Nombre + " " + e.Apellido, e.Rut, e.FechaNacimiento)).ToList();

    // ================================================================ Inicio
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("Apoderado") && !EsGestion && !Auka.Web.Services.Acceso.EsParvulos(User)) return RedirectToAction("Index", "Familia");
        var cursos = await MisCursosAsync();
        if (!EsGestion && cursos.Count == 1) return RedirectToAction(nameof(Curso), new { id = cursos[0].Id });
        var ids = cursos.Select(c => c.Id).ToList();
        var jefes = cursos.Where(c => c.ProfesorJefeId != null).Select(c => c.ProfesorJefeId!.Value).ToList();
        var nombres = await _context.Usuarios.AsNoTracking().Where(u => jefes.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        var tecnicos = await _context.CursosPersonal.AsNoTracking().Where(x => ids.Contains(x.CursoId) && x.Activo)
            .Select(x => new { x.CursoId, N = x.Usuario!.Nombre + " " + x.Usuario.Apellido }).ToListAsync();
        var ninos = await _context.Estudiantes.AsNoTracking().Where(e => ids.Contains(e.CursoId) && e.Usuario != null && e.Usuario.Activo)
            .GroupBy(e => e.CursoId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var hoyUtc = AsistenciaController.DiaUtc(AsistenciaController.Hoy);
        var hoy = await _context.Asistencias.AsNoTracking().Where(a => a.CursoId != null && ids.Contains(a.CursoId.Value) && a.Fecha == hoyUtc)
            .GroupBy(a => a.CursoId!.Value).Select(g => new { g.Key, P = g.Count(a => (a.Estado == EstadoAsistencia.Presente || a.Estado == EstadoAsistencia.Atrasado)) }).ToListAsync();
        var filas = cursos.OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra).Select(c => new CursoFila(c,
            c.ProfesorJefeId != null ? nombres.GetValueOrDefault(c.ProfesorJefeId.Value) : null,
            tecnicos.Where(t => t.CursoId == c.Id).Select(t => t.N).ToList(),
            ninos.FirstOrDefault(n => n.Key == c.Id)?.N ?? 0,
            hoy.FirstOrDefault(h => h.Key == c.Id)?.P ?? 0,
            hoy.Any(h => h.Key == c.Id))).ToList();
        ViewBag.EsGestion = EsGestion;
        if (EsGestion)
        {
            var colegioId = ColegioId();
            ViewBag.Educadoras = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == colegioId && u.Activo && u.Rol == RolUsuario.EducadoraParvulos)
                .OrderBy(u => u.Apellido).Select(u => new OpcionVm(u.Id, u.Nombre + " " + u.Apellido)).ToListAsync();
            ViewBag.Tecnicos = await _context.Usuarios.AsNoTracking().Where(u => u.ColegioId == colegioId && u.Activo && u.Rol == RolUsuario.TecnicoParvulos)
                .OrderBy(u => u.Apellido).Select(u => new OpcionVm(u.Id, u.Nombre + " " + u.Apellido)).ToListAsync();
            ViewBag.TecnicosPorCurso = await _context.CursosPersonal.AsNoTracking().Where(x => ids.Contains(x.CursoId) && x.Activo)
                .GroupBy(x => x.CursoId).ToDictionaryAsync(g => g.Key, g => g.Select(x => x.UsuarioId).ToList());
        }
        return View(filas);
    }

    // Equipo del curso: educadora (queda como profesora jefe) y técnicos. Solo administrador, dirección o UTP.
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SuperAdmin,Director,UTP")]
    public async Task<IActionResult> Equipo(int cursoId, int? educadoraId, int[]? tecnicos)
    {
        var colegioId = ColegioId();
        var c = await _context.Cursos.FirstOrDefaultAsync(x => x.Id == cursoId);
        if (c == null || !PautaParvulos.EsParvulo(c.Nombre)) return NotFound();
        var validos = await _context.Usuarios.Where(u => u.ColegioId == colegioId && u.Activo && (u.Rol == RolUsuario.EducadoraParvulos || u.Rol == RolUsuario.TecnicoParvulos))
            .Select(u => new { u.Id, u.Rol }).ToListAsync();
        if (educadoraId != null && !validos.Any(v => v.Id == educadoraId && v.Rol == RolUsuario.EducadoraParvulos)) educadoraId = null;
        c.ProfesorJefeId = educadoraId;
        var quiero = (tecnicos ?? Array.Empty<int>()).Where(t => validos.Any(v => v.Id == t && v.Rol == RolUsuario.TecnicoParvulos)).Distinct().Take(4).ToList();
        var actuales = await _context.CursosPersonal.Where(x => x.CursoId == cursoId && x.Activo).ToListAsync();
        foreach (var a in actuales.Where(a => !quiero.Contains(a.UsuarioId))) { a.Activo = false; a.QuitadoUtc = DateTime.UtcNow; }
        foreach (var t in quiero.Where(t => !actuales.Any(a => a.UsuarioId == t)))
            _context.CursosPersonal.Add(new CursoPersonal { ColegioId = colegioId, CursoId = cursoId, UsuarioId = t });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"✅ Equipo de {c.Nombre} {c.Letra} guardado.";
        return RedirectToAction(nameof(Index));
    }

    // ================================================================ Curso
    public async Task<IActionResult> Curso(int id, DateOnly? fecha)
    {
        var c = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        var acc = await AccesoAsync(c);
        if (acc == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var hoy = AsistenciaController.Hoy;
        var dia = fecha ?? hoy;
        if (dia > hoy) dia = hoy;
        if (acc == Acceso.Tecnico && dia < hoy.AddDays(-7)) dia = hoy;
        var vm = new CursoVm { Curso = c, Acceso = acc, Fecha = dia, Periodo = PautaParvulos.PeriodoDe(hoy) };
        vm.Ninos = await NinosAsync(id);
        var ids = vm.Ninos.Select(n => n.Id).ToList();
        if (c.ProfesorJefeId != null)
            vm.Educadora = await _context.Usuarios.AsNoTracking().Where(u => u.Id == c.ProfesorJefeId).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();
        vm.Tecnicos = await _context.CursosPersonal.AsNoTracking().Where(x => x.CursoId == id && x.Activo).Select(x => x.Usuario!.Nombre + " " + x.Usuario.Apellido).ToListAsync();

        var diaUtc = AsistenciaController.DiaUtc(dia);
        var lista = await _context.Asistencias.AsNoTracking().Where(a => a.CursoId == id && a.Fecha == diaUtc).ToListAsync();
        vm.ListaPasada = lista.Count > 0;
        foreach (var a in lista) vm.Lista[a.EstudianteId] = (a.Estado, a.Observacion);
        var ini = AsistenciaController.DiaUtc(new DateOnly(hoy.Year, 1, 1));
        var anual = await _context.Asistencias.AsNoTracking().Where(a => a.CursoId == id && a.Fecha >= ini)
            .GroupBy(a => a.EstudianteId).Select(g => new { g.Key, T = g.Count(), P = g.Count(a => (a.Estado == EstadoAsistencia.Presente || a.Estado == EstadoAsistencia.Atrasado)) }).ToListAsync();
        foreach (var a in anual) vm.AsistenciaAnio[a.Key] = AsistenciaController.Porcentaje(a.P, a.T);

        var desde = AsistenciaController.DiaUtc(hoy.AddDays(-30));
        var obs = await _context.ObservacionesParvulo.AsNoTracking().Where(o => o.CursoId == id && o.Fecha >= desde).OrderByDescending(o => o.Fecha).ThenByDescending(o => o.Id).Take(60).ToListAsync();
        var autores = obs.Select(o => o.RegistradoPorId).Distinct().ToList();
        var nomAut = await _context.Usuarios.AsNoTracking().Where(u => autores.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        vm.Observaciones = obs.Select(o => new ObsFila(o, vm.Ninos.FirstOrDefault(n => n.Id == o.EstudianteId)?.Nombre ?? "—", nomAut.GetValueOrDefault(o.RegistradoPorId) ?? "—")).ToList();

        var logros = await _context.LogrosParvulo.AsNoTracking().Where(l => ids.Contains(l.EstudianteId) && l.Anio == hoy.Year && l.Periodo == vm.Periodo).ToListAsync();
        foreach (var g in logros.GroupBy(l => l.EstudianteId))
            vm.Logros[g.Key] = (g.Count(l => l.Nivel == NivelLogro.Logrado), g.Count(l => l.Nivel == NivelLogro.EnDesarrollo), g.Count(l => l.Nivel == NivelLogro.PorLograr));
        vm.Informes = (await _context.InformesParvulo.AsNoTracking().Where(i => ids.Contains(i.EstudianteId) && i.Anio == hoy.Year && i.Periodo == vm.Periodo).ToListAsync())
            .ToDictionary(i => i.EstudianteId);

        var apos = await _context.EstudiantesApoderados.AsNoTracking().Where(x => ids.Contains(x.EstudianteId) && x.Apoderado != null && x.Apoderado.Usuario != null)
            .Select(x => new { x.EstudianteId, N = x.Apoderado!.Usuario!.Nombre + " " + x.Apoderado.Usuario.Apellido, x.Parentesco, T = x.Apoderado.Usuario.Telefono ?? x.Apoderado.TelefonoContacto, x.EsSostenedorPrincipal }).ToListAsync();
        vm.Apoderados = apos.Select(a => new ApoFila(vm.Ninos.First(n => n.Id == a.EstudianteId).Nombre, a.N, a.Parentesco, a.T ?? "", a.EsSostenedorPrincipal))
            .OrderBy(a => a.Nino).ThenByDescending(a => a.Titular).ToList();
        vm.Autorizados = (await _context.AutorizadosRetiro.AsNoTracking().Where(a => ids.Contains(a.EstudianteId) && a.Activo).ToListAsync())
            .Select(a => new AutFila(vm.Ninos.First(n => n.Id == a.EstudianteId).Nombre, a)).OrderBy(a => a.Nino).ToList();
        var hIni = AsistenciaController.DiaUtc(hoy).AddHours(-14); var hFin = hIni.AddDays(1);
        vm.RetirosHoy = (await _context.RetirosEstudiante.AsNoTracking().Where(r => ids.Contains(r.EstudianteId) && r.FechaUtc >= hIni && r.FechaUtc < hFin).ToListAsync())
            .Select(r => new RetiroFila(vm.Ninos.First(n => n.Id == r.EstudianteId).Nombre, r)).ToList();
        var avisos = await _context.AvisosParvulo.AsNoTracking().Where(a => a.CursoId == id && a.Activo).OrderByDescending(a => a.CreadoUtc).Take(30).ToListAsync();
        var aIds = avisos.Select(a => a.Id).ToList();
        var resp = await _context.RespuestasAvisoParvulo.AsNoTracking().Where(r => aIds.Contains(r.AvisoId)).ToListAsync();
        var autoresA = avisos.Select(a => a.CreadoPorId).Distinct().ToList();
        var nomA = await _context.Usuarios.AsNoTracking().Where(u => autoresA.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        vm.Avisos = avisos.Select(a => new AvisoFila(a, nomA.GetValueOrDefault(a.CreadoPorId) ?? "—",
            resp.Where(r => r.AvisoId == a.Id).Select(r => new RespuestaFila(vm.Ninos.FirstOrDefault(n => n.Id == r.EstudianteId)?.Nombre ?? "—", r.Estado, r.Comentario)).OrderBy(r => r.Nino).ToList(),
            vm.Ninos.Count)).ToList();
        ViewBag.Tipos = PautaParvulos.TiposObservacion;
        return View(vm);
    }

    // Lista del día: todos los niños/as del curso (los que no se marcan quedan presentes)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarLista(int cursoId, DateOnly fecha, [Bind(Prefix = "estado")] Dictionary<int, string>? estado, [Bind(Prefix = "motivo")] Dictionary<int, string>? motivo)
    {
        var c = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cursoId);
        if (c == null) return NotFound();
        var acc = await AccesoAsync(c);
        if (acc == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var hoy = AsistenciaController.Hoy;
        if (fecha > hoy || fecha.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        { TempData["Error"] = "Solo se pasa lista en días hábiles hasta hoy."; return RedirectToAction(nameof(Curso), new { id = cursoId }); }
        if (acc != Acceso.Gestion && fecha < hoy.AddDays(-7))
        { TempData["Error"] = "Las listas de hace más de una semana las corrige la UTP."; return RedirectToAction(nameof(Curso), new { id = cursoId }); }
        var yo = UsuarioId();
        var asig = await _context.Asignaturas.FirstOrDefaultAsync(a => a.CursoId == cursoId && a.Nombre == "Jornada diaria");
        if (asig == null)
        {
            asig = new Asignatura { Nombre = "Jornada diaria", Codigo = "PARV", CursoId = cursoId, DocenteId = c.ProfesorJefeId ?? yo };
            _context.Asignaturas.Add(asig);
            await _context.SaveChangesAsync();
        }
        var diaUtc = AsistenciaController.DiaUtc(fecha);
        var ninos = await NinosAsync(cursoId);
        var ya = await _context.Asistencias.Where(a => a.CursoId == cursoId && a.Fecha == diaUtc).ToListAsync();
        int aus = 0;
        foreach (var n in ninos)
        {
            var e = (estado?.GetValueOrDefault(n.Id) ?? "P") switch { "A" => EstadoAsistencia.Ausente, "J" => EstadoAsistencia.Justificado, "T" => EstadoAsistencia.Atrasado, _ => EstadoAsistencia.Presente };
            if (e is EstadoAsistencia.Ausente or EstadoAsistencia.Justificado) aus++;
            var obs = Corta(motivo?.GetValueOrDefault(n.Id), 300);
            var r = ya.FirstOrDefault(a => a.EstudianteId == n.Id);
            if (r == null)
                _context.Asistencias.Add(new Asistencia
                {
                    EstudianteId = n.Id, AsignaturaId = asig.Id, CursoId = cursoId, Fecha = diaUtc, Estado = e,
                    Presente = e != EstadoAsistencia.Ausente && e != EstadoAsistencia.Justificado, Observacion = obs, RegistradoPorId = yo,
                    HoraLlegada = e == EstadoAsistencia.Atrasado ? HoraChile.ALocal(DateTime.UtcNow).TimeOfDay : null
                });
            else if (r.Estado != e || r.Observacion != obs)
            {
                r.Estado = e; r.Presente = e != EstadoAsistencia.Ausente && e != EstadoAsistencia.Justificado; r.Observacion = obs;
            }
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"✅ Lista del {fecha:dd-MM-yyyy} guardada: {ninos.Count - aus} de {ninos.Count} presentes.";
        return RedirectToAction(nameof(Curso), new { id = cursoId, fecha = fecha.ToString("yyyy-MM-dd") });
    }

    // Observación: la ve el equipo del curso y, si se marca, le llega al apoderado/a
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Observacion(int cursoId, int estudianteId, string tipo, string texto, bool avisar = true)
    {
        var c = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cursoId);
        if (c == null) return NotFound();
        if (await AccesoAsync(c) == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var nino = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).FirstOrDefaultAsync(e => e.Id == estudianteId && e.CursoId == cursoId);
        var t = Corta(texto, 600);
        if (nino == null || t == null) { TempData["Error"] = "Elige al niño/a y escribe la observación."; return RedirectToAction(nameof(Curso), new { id = cursoId }); }
        if (!PautaParvulos.TiposObservacion.Contains(tipo)) tipo = "Otro";
        _context.ObservacionesParvulo.Add(new ObservacionParvulo
        {
            ColegioId = ColegioId(), EstudianteId = estudianteId, CursoId = cursoId, Fecha = AsistenciaController.DiaUtc(AsistenciaController.Hoy),
            Tipo = tipo, Texto = t, AvisarApoderado = avisar, RegistradoPorId = UsuarioId()
        });
        await _context.SaveChangesAsync();
        if (avisar)
        {
            var apos = await _context.EstudiantesApoderados.AsNoTracking().Where(x => x.EstudianteId == estudianteId && x.Apoderado != null)
                .Select(x => x.Apoderado!.UsuarioId).ToListAsync();
            if (apos.Count > 0)
                await _notif.NotificarAsync(apos, $"{PautaParvulos.Emoji(tipo)} {tipo}: {nino.Usuario?.Nombre}", t, "/Familia");
        }
        TempData["SuccessMessage"] = avisar ? "✅ Observación registrada y enviada al apoderado/a." : "✅ Observación registrada (solo la ve el equipo).";
        return Redirect(Url.Action(nameof(Curso), new { id = cursoId }) + "#obs");
    }

    // ================================================================ Avisos y material para las familias
    // Publica la educadora (o UTP/dirección). Les llega a todos los apoderados/as del curso.
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchivosAula.MaxBytes + 2 * 1024 * 1024)]
    public async Task<IActionResult> PublicarAviso(int cursoId, string tipo, string titulo, string? texto, DateOnly? fechaLimite, IFormFile? archivo)
    {
        var c = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cursoId);
        if (c == null) return NotFound();
        if (!EditaPauta(await AccesoAsync(c))) return RedirectToAction("AccesoDenegado", "Account");
        var volver = Url.Action(nameof(Curso), new { id = cursoId }) + "#avisos";
        if (!TiposAviso.Contains(tipo)) tipo = "Aviso";
        var t = Corta(titulo, 150);
        if (t == null) { TempData["Error"] = "Escribe el título del aviso."; return Redirect(volver); }
        if (tipo == "Pedido" && fechaLimite == null) { TempData["Error"] = "El pedido de materiales necesita la fecha en que deben traerlo."; return Redirect(volver); }
        if (fechaLimite != null && fechaLimite < AsistenciaController.Hoy) { TempData["Error"] = "La fecha límite no puede ser anterior a hoy."; return Redirect(volver); }
        if (ArchivosAula.Problema(archivo) is string prob) { TempData["Error"] = prob; return Redirect(volver); }
        var a = new AvisoParvulo
        {
            ColegioId = ColegioId(), CursoId = cursoId, Tipo = tipo, Titulo = t, Texto = Corta(texto, 2000) ?? "",
            FechaLimite = tipo == "Aviso" ? null : fechaLimite, CreadoPorId = UsuarioId()
        };
        if (archivo != null && archivo.Length > 0)
        {
            a.ArchivoRuta = await ArchivosAula.GuardarAsync(_env, a.ColegioId, "parvulos", archivo);
            a.ArchivoNombre = ArchivosAula.NombreLimpio(archivo.FileName);
        }
        _context.AvisosParvulo.Add(a);
        await _context.SaveChangesAsync();
        var apos = await _context.EstudiantesApoderados.AsNoTracking()
            .Where(x => x.Estudiante != null && x.Estudiante.CursoId == cursoId && x.Apoderado != null).Select(x => x.Apoderado!.UsuarioId).Distinct().ToListAsync();
        if (apos.Count > 0)
            await _notif.NotificarAsync(apos, $"{TipoAvisoTexto(tipo)} · {c.Nombre} {c.Letra}",
                t + (a.FechaLimite != null ? $" (hasta el {a.FechaLimite:dd-MM})" : ""), "/Familia");
        TempData["SuccessMessage"] = $"✅ Publicado: les llegó a {apos.Count} apoderado(s)/a(s) del curso.";
        return Redirect(volver);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarAviso(int id)
    {
        var a = await _context.AvisosParvulo.FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();
        var c = await _context.Cursos.AsNoTracking().FirstAsync(x => x.Id == a.CursoId);
        if (!EditaPauta(await AccesoAsync(c))) return RedirectToAction("AccesoDenegado", "Account");
        a.Activo = false;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Aviso quitado: las familias ya no lo ven.";
        return Redirect(Url.Action(nameof(Curso), new { id = a.CursoId }) + "#avisos");
    }

    // Archivo del aviso: el equipo del curso o un apoderado/a con un hijo/a en ese curso
    [Authorize(Roles = "EducadoraParvulos,TecnicoParvulos,SuperAdmin,Director,UTP,Apoderado")]
    public async Task<IActionResult> AvisoArchivo(int id)
    {
        var a = await _context.AvisosParvulo.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Activo);
        if (a?.ArchivoRuta == null || ArchivosAula.Ruta(_env, a.ArchivoRuta) is not string abs) return NotFound();
        if (User.IsInRole("Apoderado"))
        {
            var yo = UsuarioId();
            if (!await _context.EstudiantesApoderados.AnyAsync(x => x.Apoderado != null && x.Apoderado.UsuarioId == yo && x.Estudiante != null && x.Estudiante.CursoId == a.CursoId))
                return RedirectToAction("AccesoDenegado", "Account");
        }
        else
        {
            var c = await _context.Cursos.AsNoTracking().FirstAsync(x => x.Id == a.CursoId);
            if (await AccesoAsync(c) == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        }
        return PhysicalFile(abs, ArchivosAula.Tipo(a.ArchivoNombre ?? abs), a.ArchivoNombre ?? "archivo");
    }

    // El apoderado/a responde un pedido de materiales por su hijo/a
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "Apoderado")]
    public async Task<IActionResult> ResponderAviso(int id, int estudianteId, string estado, string? comentario)
    {
        var yo = UsuarioId();
        var a = await _context.AvisosParvulo.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Activo && x.Tipo == "Pedido");
        var mio = a != null && await _context.EstudiantesApoderados.AnyAsync(x => x.EstudianteId == estudianteId && x.Apoderado != null && x.Apoderado.UsuarioId == yo
            && x.Estudiante != null && x.Estudiante.CursoId == a.CursoId);
        if (a == null || !mio) return RedirectToAction("AccesoDenegado", "Account");
        if (!EstadosPedido.Contains(estado)) estado = EstadosPedido[0];
        var r = await _context.RespuestasAvisoParvulo.FirstOrDefaultAsync(x => x.AvisoId == id && x.EstudianteId == estudianteId);
        if (r == null) { r = new RespuestaAvisoParvulo { ColegioId = a.ColegioId, AvisoId = id, EstudianteId = estudianteId }; _context.RespuestasAvisoParvulo.Add(r); }
        r.Estado = estado; r.Comentario = Corta(comentario, 300); r.ApoderadoUsuarioId = yo; r.RespondidoUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"✅ Respuesta enviada a la educadora: {estado}.";
        return Redirect("/Familia?hijo=" + estudianteId);
    }

    // ================================================================ Pauta de logros (solo la educadora edita)
    public async Task<IActionResult> Pauta(int id, int? periodo)
    {
        var nino = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso).FirstOrDefaultAsync(e => e.Id == id);
        if (nino?.Curso == null) return NotFound();
        var acc = await AccesoAsync(nino.Curso);
        if (acc == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        var anio = AsistenciaController.Hoy.Year;
        var per = periodo is 1 or 2 ? periodo.Value : PautaParvulos.PeriodoDe(AsistenciaController.Hoy);
        ViewBag.Periodo = per;
        ViewBag.Edita = EditaPauta(acc);
        ViewBag.Logros = await _context.LogrosParvulo.AsNoTracking().Where(l => l.EstudianteId == id && l.Anio == anio && l.Periodo == per).ToDictionaryAsync(l => l.Indicador, l => l.Nivel);
        ViewBag.Anterior = per == 2
            ? await _context.LogrosParvulo.AsNoTracking().Where(l => l.EstudianteId == id && l.Anio == anio && l.Periodo == 1).ToDictionaryAsync(l => l.Indicador, l => l.Nivel)
            : new Dictionary<string, NivelLogro>();
        ViewBag.Companeros = await NinosAsync(nino.CursoId);
        return View(nino);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarPauta(int id, int periodo, [Bind(Prefix = "nivel")] Dictionary<string, int>? nivel, int? siguiente)
    {
        var nino = await _context.Estudiantes.AsNoTracking().Include(e => e.Curso).FirstOrDefaultAsync(e => e.Id == id);
        if (nino?.Curso == null || periodo is not (1 or 2)) return NotFound();
        if (!EditaPauta(await AccesoAsync(nino.Curso))) return RedirectToAction("AccesoDenegado", "Account");
        var anio = AsistenciaController.Hoy.Year;
        var yo = UsuarioId();
        var ya = await _context.LogrosParvulo.Where(l => l.EstudianteId == id && l.Anio == anio && l.Periodo == periodo).ToListAsync();
        int n = 0;
        foreach (var (clave, v) in nivel ?? new())
        {
            if (!PautaParvulos.Existe(clave) || v is < 1 or > 3) continue;
            var niv = (NivelLogro)v;
            var r = ya.FirstOrDefault(l => l.Indicador == clave);
            if (r == null) _context.LogrosParvulo.Add(new LogroParvulo { ColegioId = ColegioId(), EstudianteId = id, Anio = anio, Periodo = periodo, Indicador = clave, Nivel = niv, RegistradoPorId = yo });
            else if (r.Nivel != niv) { r.Nivel = niv; r.RegistradoPorId = yo; r.ActualizadoUtc = DateTime.UtcNow; }
            n++;
        }
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"✅ Pauta guardada ({n} de {PautaParvulos.Todos.Count()} aprendizajes marcados).";
        return RedirectToAction(nameof(Pauta), new { id = siguiente ?? id, periodo });
    }

    // ================================================================ Informe al hogar
    [Authorize(Roles = "EducadoraParvulos,TecnicoParvulos,SuperAdmin,Director,UTP,Apoderado")]
    public async Task<IActionResult> Informe(int id, int? periodo)
    {
        var nino = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso).FirstOrDefaultAsync(e => e.Id == id);
        if (nino?.Curso == null || !PautaParvulos.EsParvulo(nino.Curso.Nombre)) return NotFound();
        var anio = AsistenciaController.Hoy.Year;
        var per = periodo is 1 or 2 ? periodo.Value : PautaParvulos.PeriodoDe(AsistenciaController.Hoy);
        var inf = await _context.InformesParvulo.AsNoTracking().FirstOrDefaultAsync(i => i.EstudianteId == id && i.Anio == anio && i.Periodo == per);
        Acceso acc;
        if (User.IsInRole("Apoderado"))
        {
            var yo = UsuarioId();
            var mio = await _context.EstudiantesApoderados.AnyAsync(x => x.EstudianteId == id && x.Apoderado != null && x.Apoderado.UsuarioId == yo);
            if (!mio || inf?.PublicadoUtc == null) return RedirectToAction("AccesoDenegado", "Account");
            acc = Acceso.Ninguno;
        }
        else
        {
            acc = await AccesoAsync(nino.Curso);
            if (acc == Acceso.Ninguno) return RedirectToAction("AccesoDenegado", "Account");
        }
        ViewBag.Periodo = per;
        ViewBag.Edita = EditaPauta(acc);
        ViewBag.Apoderado = User.IsInRole("Apoderado");
        ViewBag.Informe = inf;
        ViewBag.Logros = await _context.LogrosParvulo.AsNoTracking().Where(l => l.EstudianteId == id && l.Anio == anio && l.Periodo == per).ToDictionaryAsync(l => l.Indicador, l => l.Nivel);
        ViewBag.Colegio = await _context.Colegios.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(c => c.Id == nino.ColegioId);
        ViewBag.Educadora = nino.Curso.ProfesorJefeId == null ? null
            : await _context.Usuarios.AsNoTracking().Where(u => u.Id == nino.Curso.ProfesorJefeId).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();
        var ini = AsistenciaController.DiaUtc(new DateOnly(anio, per == 1 ? 3 : 8, 1));
        var fin = AsistenciaController.DiaUtc(per == 1 ? new DateOnly(anio, 7, 31) : new DateOnly(anio, 12, 31));
        var asis = await _context.Asistencias.AsNoTracking().Where(a => a.EstudianteId == id && a.Fecha >= ini && a.Fecha <= fin)
            .GroupBy(a => 1).Select(g => new { T = g.Count(), P = g.Count(a => (a.Estado == EstadoAsistencia.Presente || a.Estado == EstadoAsistencia.Atrasado)) }).FirstOrDefaultAsync();
        ViewBag.Asistencia = asis == null ? null : AsistenciaController.Porcentaje(asis.P, asis.T);
        return View(nino);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarInforme(int id, int periodo, string? comentario, bool publicar = false)
    {
        var nino = await _context.Estudiantes.AsNoTracking().Include(e => e.Usuario).Include(e => e.Curso).FirstOrDefaultAsync(e => e.Id == id);
        if (nino?.Curso == null || periodo is not (1 or 2)) return NotFound();
        if (!EditaPauta(await AccesoAsync(nino.Curso))) return RedirectToAction("AccesoDenegado", "Account");
        var anio = AsistenciaController.Hoy.Year;
        var inf = await _context.InformesParvulo.FirstOrDefaultAsync(i => i.EstudianteId == id && i.Anio == anio && i.Periodo == periodo);
        if (inf == null) { inf = new InformeParvulo { ColegioId = ColegioId(), EstudianteId = id, Anio = anio, Periodo = periodo }; _context.InformesParvulo.Add(inf); }
        inf.Comentario = Corta(comentario, 2000);
        inf.ActualizadoUtc = DateTime.UtcNow;
        var recien = false;
        if (publicar && inf.PublicadoUtc == null) { inf.PublicadoUtc = DateTime.UtcNow; inf.PublicadoPorId = UsuarioId(); recien = true; }
        await _context.SaveChangesAsync();
        if (recien)
        {
            var apos = await _context.EstudiantesApoderados.AsNoTracking().Where(x => x.EstudianteId == id && x.Apoderado != null).Select(x => x.Apoderado!.UsuarioId).ToListAsync();
            if (apos.Count > 0)
                await _notif.NotificarAsync(apos, $"📒 Informe al hogar de {nino.Usuario?.Nombre}", $"Ya está el informe del {(periodo == 1 ? "primer" : "segundo")} semestre.", $"/Parvulos/Informe/{id}?periodo={periodo}");
        }
        TempData["SuccessMessage"] = recien ? "✅ Informe publicado: ya le llegó al apoderado/a." : "✅ Informe guardado.";
        return RedirectToAction(nameof(Informe), new { id, periodo });
    }

    // ================================================================ Para el inicio del apoderado/a
    public sealed record FamiliaParvulo(int EstudianteId, string Nombre, List<ObservacionParvulo> Observaciones, List<(int Periodo, DateTime Publicado)> Informes,
        List<AvisoParvulo> Avisos, Dictionary<int, string> MisRespuestas);

    public static async Task<List<FamiliaParvulo>> ParaFamiliaAsync(ApplicationDbContext db, int apoderadoUsuarioId)
    {
        var anio = AsistenciaController.Hoy.Year;
        var ninos = (await db.EstudiantesApoderados.AsNoTracking().Where(x => x.Apoderado != null && x.Apoderado.UsuarioId == apoderadoUsuarioId && x.Estudiante != null && x.Estudiante.Curso != null)
            .Select(x => new { x.EstudianteId, N = x.Estudiante!.Usuario!.Nombre, Curso = x.Estudiante.Curso!.Nombre, x.Estudiante.CursoId }).ToListAsync())
            .Where(x => PautaParvulos.EsParvulo(x.Curso)).ToList();
        if (ninos.Count == 0) return new();
        var ids = ninos.Select(n => n.EstudianteId).ToList();
        var desde = AsistenciaController.DiaUtc(AsistenciaController.Hoy.AddDays(-14));
        var obs = await db.ObservacionesParvulo.AsNoTracking().Where(o => ids.Contains(o.EstudianteId) && o.AvisarApoderado && o.Fecha >= desde).OrderByDescending(o => o.Fecha).ThenByDescending(o => o.Id).ToListAsync();
        var infs = await db.InformesParvulo.AsNoTracking().Where(i => ids.Contains(i.EstudianteId) && i.Anio == anio && i.PublicadoUtc != null).ToListAsync();
        // Avisos vigentes: los de los últimos 21 días y los pedidos cuya fecha aún no pasa
        var cursos = ninos.Select(n => n.CursoId).Distinct().ToList();
        var hoy = AsistenciaController.Hoy;
        var desdeAv = DateTime.UtcNow.AddDays(-21);
        var avisos = await db.AvisosParvulo.AsNoTracking().Where(a => cursos.Contains(a.CursoId) && a.Activo && (a.CreadoUtc >= desdeAv || (a.FechaLimite != null && a.FechaLimite >= hoy)))
            .OrderByDescending(a => a.CreadoUtc).ToListAsync();
        var avIds = avisos.Select(a => a.Id).ToList();
        var resp = await db.RespuestasAvisoParvulo.AsNoTracking().Where(r => avIds.Contains(r.AvisoId) && ids.Contains(r.EstudianteId)).ToListAsync();
        return ninos.Select(n => new FamiliaParvulo(n.EstudianteId, n.N,
            obs.Where(o => o.EstudianteId == n.EstudianteId).Take(6).ToList(),
            infs.Where(i => i.EstudianteId == n.EstudianteId).OrderBy(i => i.Periodo).Select(i => (i.Periodo, i.PublicadoUtc!.Value)).ToList(),
            avisos.Where(a => a.CursoId == n.CursoId).Take(8).ToList(),
            resp.Where(r => r.EstudianteId == n.EstudianteId).ToDictionary(r => r.AvisoId, r => r.Estado))).ToList();
    }
}
