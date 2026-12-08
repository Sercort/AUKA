using System.Security.Claims;
using Auka.Application.Entities;
using Auka.Infrastructure.Data;
using Auka.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Escuelas Protegidas · revisión de mochilas, bolsos y otros efectos personales (Ley 21.827, Res. Ex. 808/2026 de la Superintendencia).
/// - Solo si el reglamento interno la incorpora (el director/a la activa con la fecha y el artículo); nunca en educación parvularia.
/// - Solo revisa el personal autorizado y con capacitación acreditada. Sin revisión corporal ni de la ropa.
/// - Excepcional: un registro por alumno/a, 2 adultos (uno del equipo de convivencia), lugar privado, hora de inicio y término, copia a la familia.
/// - Reporte semestral para la Seremi.
/// </summary>
[Authorize]
public class RevisionController : Controller
{
    private readonly ApplicationDbContext _context;
    public RevisionController(ApplicationDbContext context) { _context = context; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }
    private int ColegioId() { _ = int.TryParse(User.FindFirst("ColegioId")?.Value, out var id); return id; }
    private static string? Corta(string? s, int max) { s = (s ?? "").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }
    private bool EsDireccion => User.IsInRole("Director") || User.IsInRole("SuperAdmin");

    public static string CategoriaTexto(CategoriaHallazgo c) => c switch
    {
        CategoriaHallazgo.ArmaFuego => "Arma de fuego o sus partes", CategoriaHallazgo.ArmaBlanca => "Arma blanca o cortopunzante",
        CategoriaHallazgo.Explosivo => "Artefacto explosivo o incendiario", CategoriaHallazgo.Municion => "Munición", _ => "Otro elemento de riesgo"
    };
    public static string ResultadoTexto(ResultadoRevision r) => r switch
    {
        ResultadoRevision.SinHallazgo => "Sin hallazgos", ResultadoRevision.ConHallazgo => "Con hallazgo", ResultadoRevision.Negativa => "El alumno/a se negó",
        ResultadoRevision.DetenidaPorProfesional => "Detenida por el profesional de apoyo", _ => "En curso"
    };
    public static string CaminoTexto(CaminoNegativa c) => c switch
    {
        CaminoNegativa.EsperaApoderado => "a) El apoderado/a (u otro adulto autorizado) viene: el alumno/a espera acompañado hasta 2 horas lectivas",
        CaminoNegativa.CustodiaSinAbrir => "b) No viene o no se ubica: vuelve a clases sin esas pertenencias, en custodia sin abrir hasta el fin de la jornada",
        CaminoNegativa.RetiroPorAdulto => "c) Sigue negándose frente al adulto: el adulto retira las pertenencias y se informa a la Oficina Local de la Niñez",
        _ => "Pendiente"
    };

    private async Task<AutorizadoRevision?> MiAutorizacionAsync()
    {
        var yo = UsuarioId();
        return await _context.AutorizadosRevision.AsNoTracking().FirstOrDefaultAsync(a => a.UsuarioId == yo && a.Activo);
    }
    private static bool Capacitado(AutorizadoRevision? a) => a?.CapacitacionFecha != null;

    private async Task<bool> PuedeVerAsync()
    {
        if (EsDireccion) return true;
        var yo = UsuarioId();
        if (await _context.Colegios.AnyAsync(c => c.Id == ColegioId() && c.CoordinadorConvivenciaId == yo)) return true;
        return await MiAutorizacionAsync() != null;
    }

    private async Task<Colegio?> ColegioAsync() => await _context.Colegios.FirstOrDefaultAsync(c => c.Id == ColegioId());

    public sealed record OpcionAlumno(int Id, string Nombre, string Curso);

    private async Task<List<(int Id, string Nombre)>> CursosNoParvulariaAsync()
    {
        var anio = DateTime.Now.Year;
        var l = await _context.Cursos.AsNoTracking().Where(c => c.AnioAcademico == anio && c.Nombre != "Pacientes").Select(c => new { c.Id, c.Nombre, c.Letra }).ToListAsync();
        return l.Where(c => Niveles.Ciclo(c.Nombre) != "Educación parvularia").OrderBy(c => Niveles.Orden(c.Nombre)).ThenBy(c => c.Letra)
            .Select(c => (c.Id, (c.Nombre + " " + c.Letra).Trim())).ToList();
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!Acceso.EsPersonal(User) || !await PuedeVerAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var col = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == ColegioId());
        ViewBag.Colegio = col;
        ViewBag.EsDireccion = EsDireccion;
        var mia = await MiAutorizacionAsync();
        ViewBag.PuedeRegistrar = col.RevisionMochilasActiva && Capacitado(mia);
        ViewBag.MiAutorizacion = mia;
        var aut = await _context.AutorizadosRevision.AsNoTracking().Where(a => a.Activo).ToListAsync();
        var ids = aut.Select(a => a.UsuarioId).ToList();
        var nombres = await _context.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        ViewBag.Autorizados = aut.Select(a => (a, nombres.GetValueOrDefault(a.UsuarioId, "—"))).OrderBy(x => x.Item2).ToList();
        ViewBag.Personal = EsDireccion ? await _context.Usuarios.AsNoTracking()
            .Where(u => u.Activo && u.Rol != RolUsuario.Apoderado && u.Rol != RolUsuario.Estudiante && u.Rol != RolUsuario.AdminPlataforma)
            .OrderBy(u => u.Apellido).Select(u => new OpcionVm(u.Id, u.Nombre + " " + u.Apellido)).ToListAsync() : new List<OpcionVm>();
        ViewBag.Generales = await _context.RevisionesGenerales.AsNoTracking().OrderByDescending(r => r.FechaUtc).Take(30).ToListAsync();
        var exc = await _context.RevisionesExcepcionales.AsNoTracking().OrderByDescending(r => r.InicioUtc).Take(50).ToListAsync();
        var est = exc.Select(e => e.EstudianteId).Distinct().ToList();
        var nomEst = await _context.Estudiantes.AsNoTracking().Where(e => est.Contains(e.Id) && e.Usuario != null)
            .Select(e => new { e.Id, N = e.Usuario!.Nombre + " " + e.Usuario.Apellido }).ToDictionaryAsync(e => e.Id, e => e.N);
        ViewBag.Excepcionales = exc.Select(e => (e, nomEst.GetValueOrDefault(e.EstudianteId, "—"))).ToList();
        return View();
    }

    // ------------------------------------------------------------------ Configuración (dirección)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activar(bool activa, string? fechaReglamento, string? detalle, string? informadoMineduc, string? canalReclamo)
    {
        if (!EsDireccion) return RedirectToAction("AccesoDenegado", "Account");
        var col = await ColegioAsync(); if (col == null) return NotFound();
        if (activa && !DateOnly.TryParse(fechaReglamento, out _)) { TempData["Error"] = "Para activarla indica la fecha del reglamento interno que incorpora la revisión."; return RedirectToAction(nameof(Index)); }
        col.RevisionMochilasActiva = activa;
        col.RevisionReglamentoFecha = DateOnly.TryParse(fechaReglamento, out var f) ? f : null;
        col.RevisionReglamentoDetalle = Corta(detalle, 300);
        col.RevisionInformadoMineducFecha = DateOnly.TryParse(informadoMineduc, out var m) ? m : null;
        col.RevisionCanalReclamo = Corta(canalReclamo, 600);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = activa ? "Revisión de mochilas activada según el reglamento interno." : "Revisión de mochilas desactivada.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Autorizar(int usuarioId, string? cargo, bool convivencia, string? capacitacion, string? capacitacionDetalle)
    {
        if (!EsDireccion) return RedirectToAction("AccesoDenegado", "Account");
        var u = await _context.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == usuarioId && x.Activo && x.Rol != RolUsuario.Apoderado && x.Rol != RolUsuario.Estudiante);
        if (u == null) return BadRequest();
        var a = await _context.AutorizadosRevision.FirstOrDefaultAsync(x => x.UsuarioId == usuarioId);
        if (a == null) { a = new AutorizadoRevision { UsuarioId = usuarioId }; _context.AutorizadosRevision.Add(a); }
        a.Cargo = Corta(cargo, 100) ?? u.Rol.ToString(); a.EquipoConvivencia = convivencia; a.Activo = true;
        a.CapacitacionFecha = DateOnly.TryParse(capacitacion, out var f) ? f : null; a.CapacitacionDetalle = Corta(capacitacionDetalle, 300);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = a.CapacitacionFecha == null ? $"{u.Nombre} quedó autorizado/a, pero no puede registrar hasta que anotes su capacitación." : $"{u.Nombre} quedó autorizado/a.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuitarAutorizacion(int id)
    {
        if (!EsDireccion) return RedirectToAction("AccesoDenegado", "Account");
        var a = await _context.AutorizadosRevision.FirstOrDefaultAsync(x => x.Id == id);
        if (a != null) { a.Activo = false; await _context.SaveChangesAsync(); }
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------------ Revisión general
    [HttpGet]
    public async Task<IActionResult> General()
    {
        var col = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == ColegioId());
        if (!col.RevisionMochilasActiva || !Capacitado(await MiAutorizacionAsync())) return RedirectToAction(nameof(Index));
        ViewBag.Cursos = await CursosNoParvulariaAsync();
        ViewBag.Autorizados = await AutorizadosCapacitadosAsync();
        return View();
    }

    private async Task<List<(int Id, string Nombre, bool Convivencia)>> AutorizadosCapacitadosAsync()
    {
        var aut = await _context.AutorizadosRevision.AsNoTracking().Where(a => a.Activo && a.CapacitacionFecha != null).ToListAsync();
        var ids = aut.Select(a => a.UsuarioId).ToList();
        var nom = await _context.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id) && u.Activo).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellido);
        return aut.Where(a => nom.ContainsKey(a.UsuarioId)).Select(a => (a.UsuarioId, nom[a.UsuarioId], a.EquipoConvivencia)).OrderBy(x => x.Item2).ToList();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> General(int[]? cursos, string? criterio, int[]? personal, bool hubo, string? resultado, string[]? que, int[]? cantidad)
    {
        var col = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == ColegioId());
        if (!col.RevisionMochilasActiva || !Capacitado(await MiAutorizacionAsync())) return RedirectToAction("AccesoDenegado", "Account");
        var validos = await CursosNoParvulariaAsync();
        var elegidos = validos.Where(c => (cursos ?? Array.Empty<int>()).Contains(c.Id)).Select(c => c.Nombre).ToList();
        var aut = await AutorizadosCapacitadosAsync();
        var gente = aut.Where(a => (personal ?? Array.Empty<int>()).Contains(a.Id)).Select(a => a.Nombre).ToList();
        criterio = Corta(criterio, 500);
        if (elegidos.Count == 0 || criterio == null || gente.Count == 0) { TempData["Error"] = "Marca los cursos, el criterio (previo y no discriminatorio) y el personal que intervino."; return RedirectToAction(nameof(General)); }
        var halls = Hallazgos(que, cantidad, 500);
        if (hubo && halls.Count == 0) { TempData["Error"] = "Escribe qué se encontró y cuántos."; return RedirectToAction(nameof(General)); }
        var r = new RevisionGeneral
        {
            FechaUtc = DateTime.UtcNow, Cursos = string.Join(", ", elegidos), Criterio = criterio, Personal = string.Join(", ", gente),
            HuboHallazgos = hubo, Resultado = Corta(resultado, 2000), RegistradoPorId = UsuarioId()
        };
        _context.RevisionesGenerales.Add(r);
        await _context.SaveChangesAsync();
        if (hubo)
            foreach (var h in halls)
                _context.HallazgosRevision.Add(new HallazgoRevision { RevisionGeneralId = r.Id, Categoria = CategoriaHallazgo.Otro, Descripcion = h.Que, Cantidad = h.N, Utc = DateTime.UtcNow });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = hubo ? "Revisión general registrada. Si hubo un hallazgo, sigue el protocolo: aviso al apoderado/a y a Carabineros o PDI." : "Revisión general registrada.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------------ Revisión excepcional
    [HttpGet]
    public async Task<IActionResult> Nueva()
    {
        var col = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == ColegioId());
        if (!col.RevisionMochilasActiva || !Capacitado(await MiAutorizacionAsync())) return RedirectToAction(nameof(Index));
        var cursos = await CursosNoParvulariaAsync();
        var ids = cursos.Select(c => c.Id).ToList();
        var nomCurso = cursos.ToDictionary(c => c.Id, c => c.Nombre);
        var alumnos = await _context.Estudiantes.AsNoTracking().Where(e => ids.Contains(e.CursoId) && e.Usuario != null && e.Usuario.Activo)
            .Select(e => new { e.Id, N = e.Usuario!.Apellido + ", " + e.Usuario.Nombre, e.CursoId }).ToListAsync();
        ViewBag.Alumnos = alumnos.OrderBy(a => Niveles.Orden(nomCurso[a.CursoId])).ThenBy(a => a.N).Select(a => new OpcionAlumno(a.Id, a.N, nomCurso[a.CursoId])).ToList();
        ViewBag.Autorizados = await AutorizadosCapacitadosAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Nueva(int estudianteId, int adulto1Id, int adulto2Id, string? lugar, string? motivos, bool nee, string? profesional)
    {
        var col = await _context.Colegios.AsNoTracking().FirstAsync(c => c.Id == ColegioId());
        if (!col.RevisionMochilasActiva || !Capacitado(await MiAutorizacionAsync())) return RedirectToAction("AccesoDenegado", "Account");
        var cursos = (await CursosNoParvulariaAsync()).Select(c => c.Id).ToList();
        var e = await _context.Estudiantes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == estudianteId);
        if (e == null || !cursos.Contains(e.CursoId)) { TempData["Error"] = "Elige un alumno/a (no aplica a educación parvularia)."; return RedirectToAction(nameof(Nueva)); }
        var aut = await AutorizadosCapacitadosAsync();
        var a1 = aut.FirstOrDefault(a => a.Id == adulto1Id); var a2 = aut.FirstOrDefault(a => a.Id == adulto2Id);
        if (a1.Id == 0 || a2.Id == 0 || adulto1Id == adulto2Id) { TempData["Error"] = "Deben estar presentes 2 adultos distintos, autorizados y capacitados."; return RedirectToAction(nameof(Nueva)); }
        if (!a1.Convivencia && !a2.Convivencia) { TempData["Error"] = "Uno de los 2 adultos debe ser del equipo de convivencia."; return RedirectToAction(nameof(Nueva)); }
        motivos = Corta(motivos, 3000); lugar = Corta(lugar, 150);
        if (motivos == null || lugar == null) { TempData["Error"] = "Escribe los motivos fundados y antecedentes objetivos, y el lugar privado donde se hace."; return RedirectToAction(nameof(Nueva)); }
        if (nee && Corta(profesional, 150) == null) { TempData["Error"] = "Con NEE o TEA acreditada, indica el profesional PIE o de convivencia que lo acompaña desde antes y todo el tiempo."; return RedirectToAction(nameof(Nueva)); }
        var r = new RevisionExcepcional
        {
            EstudianteId = estudianteId, InicioUtc = DateTime.UtcNow, Lugar = lugar, Motivos = motivos, Adulto1Id = adulto1Id, Adulto2Id = adulto2Id,
            NeeAcreditada = nee, ProfesionalApoyo = nee ? Corta(profesional, 150) : null, RegistradoPorId = UsuarioId()
        };
        _context.RevisionesExcepcionales.Add(r);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Revisión iniciada. Recuerda: sin contacto físico; los bolsillos solo los muestra o vacía el alumno/a.";
        return RedirectToAction(nameof(Ver), new { id = r.Id });
    }

    private async Task<string> NombreAsync(int usuarioId) => await _context.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync() ?? "—";

    [HttpGet]
    public async Task<IActionResult> Ver(int id)
    {
        if (!Acceso.EsPersonal(User) || !await PuedeVerAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var r = await _context.RevisionesExcepcionales.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        await CargarActaAsync(r);
        ViewBag.PuedeRegistrar = Capacitado(await MiAutorizacionAsync());
        return View(r);
    }

    private async Task CargarActaAsync(RevisionExcepcional r)
    {
        var e = await _context.Estudiantes.AsNoTracking().Where(x => x.Id == r.EstudianteId)
            .Select(x => new { N = x.Usuario!.Nombre + " " + x.Usuario.Apellido, x.Usuario.Rut, C = x.Curso!.Nombre + " " + x.Curso.Letra }).FirstOrDefaultAsync();
        ViewBag.Alumno = e?.N; ViewBag.Rut = e?.Rut; ViewBag.Curso = e?.C;
        ViewBag.Adulto1 = await NombreAsync(r.Adulto1Id); ViewBag.Adulto2 = await NombreAsync(r.Adulto2Id);
        ViewBag.Hallazgos = await _context.HallazgosRevision.AsNoTracking().Where(h => h.RevisionExcepcionalId == r.Id).ToListAsync();
        var col = await _context.Colegios.AsNoTracking().Where(c => c.Id == r.ColegioId).Select(c => new { c.Nombre, c.LogoRuta, c.RevisionCanalReclamo }).FirstOrDefaultAsync();
        ViewBag.ColegioNombre = col?.Nombre; ViewBag.TieneLogo = col?.LogoRuta != null;
        ViewBag.Canal = col?.RevisionCanalReclamo ?? "Puedes presentar un reclamo según el reglamento interno, ante la dirección del colegio, o en la Superintendencia de Educación (www.supereduc.cl).";
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resultado(int id, ResultadoRevision resultado, string? descripcion, string[]? que, int[]? cantidad, bool apoderadoAvisado,
        string? institucion, string? denunciaDetalle, CaminoNegativa camino, string? otroAdulto, bool informadoOln, string? oposicion)
    {
        if (!Capacitado(await MiAutorizacionAsync())) return RedirectToAction("AccesoDenegado", "Account");
        var r = await _context.RevisionesExcepcionales.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        if (r.TerminoUtc != null) { TempData["Error"] = "La revisión ya terminó."; return RedirectToAction(nameof(Ver), new { id }); }
        string? error = null;
        var halls = Hallazgos(que, cantidad, 50);
        switch (resultado)
        {
            case ResultadoRevision.SinHallazgo: break;
            case ResultadoRevision.ConHallazgo:
                if (halls.Count == 0) error = "Escribe qué se encontró y cuántos.";
                else if (!apoderadoAvisado) error = "Avisa de inmediato al apoderado/a y márcalo.";
                else if (institucion is not ("Carabineros" or "PDI")) error = "Indica a quién se denunció: Carabineros o PDI.";
                break;
            case ResultadoRevision.Negativa:
                if (!apoderadoAvisado) error = "Deja constancia de que avisaste de inmediato al apoderado/a.";
                else if (camino == CaminoNegativa.Pendiente || !Enum.IsDefined(camino)) error = "Indica qué pasó después de la negativa (a, b o c).";
                else if (camino == CaminoNegativa.RetiroPorAdulto && !informadoOln) error = "En el caso c) se informa a la Oficina Local de la Niñez (u OPD).";
                break;
            case ResultadoRevision.DetenidaPorProfesional:
                if (!r.NeeAcreditada) error = "Solo aplica con NEE o TEA acreditada.";
                else if (Corta(oposicion, 1000) == null) error = "Escribe el fundamento de la oposición del profesional.";
                break;
            default: error = "Elige el resultado."; break;
        }
        if (error != null) { TempData["Error"] = error; return RedirectToAction(nameof(Ver), new { id }); }

        var ahora = DateTime.UtcNow;
        r.Resultado = resultado; r.Descripcion = Corta(descripcion, 3000); r.TerminoUtc = ahora;
        if (apoderadoAvisado) r.ApoderadoAvisadoUtc = ahora;
        if (resultado == ResultadoRevision.ConHallazgo) { r.DenunciaInstitucion = institucion; r.DenunciaUtc = ahora; r.DenunciaDetalle = Corta(denunciaDetalle, 500); }
        if (resultado == ResultadoRevision.Negativa) { r.Camino = camino; r.OtroAdulto = Corta(otroAdulto, 300); if (informadoOln) r.InformadoOlnUtc = ahora; }
        if (resultado == ResultadoRevision.DetenidaPorProfesional) r.OposicionProfesional = Corta(oposicion, 1000);
        if (resultado == ResultadoRevision.ConHallazgo)
            foreach (var h in halls)
                _context.HallazgosRevision.Add(new HallazgoRevision { RevisionExcepcionalId = r.Id, Categoria = CategoriaHallazgo.Otro, Descripcion = h.Que, Cantidad = h.N, Utc = ahora });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Resultado registrado y revisión terminada. Imprime el acta para las firmas y entrega la copia a la familia.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    /// <summary>Copia al alumno/a y a su apoderado/a (queda visible en AUKA con el canal de reclamo).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EntregarCopia(int id)
    {
        if (!Capacitado(await MiAutorizacionAsync()) && !EsDireccion) return RedirectToAction("AccesoDenegado", "Account");
        var r = await _context.RevisionesExcepcionales.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null || r.TerminoUtc == null) return RedirectToAction(nameof(Ver), new { id });
        var primera = r.CopiaUtc == null;
        r.CopiaUtc ??= DateTime.UtcNow;
        await _context.SaveChangesAsync();
        if (primera)
        {
            var usuarios = await _context.EstudiantesApoderados.AsNoTracking()
                .Where(x => x.EstudianteId == r.EstudianteId && x.Apoderado != null && x.Apoderado.Usuario != null && x.Apoderado.Usuario.Activo)
                .Select(x => x.Apoderado!.Usuario!).ToListAsync();
            var alumno = await _context.Estudiantes.AsNoTracking().Where(e => e.Id == r.EstudianteId && e.AccesoPropio && e.Usuario != null && e.Usuario.Activo).Select(e => e.Usuario!).FirstOrDefaultAsync();
            if (alumno != null) usuarios.Add(alumno);
            foreach (var u in usuarios.GroupBy(u => u.Id).Select(g => g.First()))
            {
                var destinos = NotificacionService.Destinos(u);
                _context.Notificaciones.Add(new Notificacion
                {
                    UsuarioId = u.Id, Titulo = "🎒 Acta de revisión de pertenencias",
                    Mensaje = "El colegio dejó disponible la copia del acta de una revisión de pertenencias. Ahí también está cómo reclamar.",
                    Enlace = $"/Revision/Copia/{r.Id}",
                    CorreoDestino = destinos.Count > 0 ? string.Join(";", destinos) : null,
                    EstadoCorreo = destinos.Count == 0 ? EstadoEnvioCorreo.SinCorreo : EstadoEnvioCorreo.Fallido
                });
            }
            await _context.SaveChangesAsync();
        }
        TempData["SuccessMessage"] = "Copia entregada: la ven el alumno/a y su apoderado/a en AUKA.";
        return RedirectToAction(nameof(Ver), new { id });
    }

    /// <summary>La copia para la familia: solo el alumno/a y sus apoderados/as, y solo después de entregada.</summary>
    [HttpGet]
    public async Task<IActionResult> Copia(int id)
    {
        var r = await _context.RevisionesExcepcionales.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (r == null || r.CopiaUtc == null) return NotFound();
        var yo = UsuarioId();
        var esAlumno = await _context.Estudiantes.AnyAsync(e => e.Id == r.EstudianteId && e.UsuarioId == yo);
        var esApoderado = await _context.EstudiantesApoderados.AnyAsync(x => x.EstudianteId == r.EstudianteId && x.Apoderado != null && x.Apoderado.UsuarioId == yo);
        if (!esAlumno && !esApoderado) return RedirectToAction("AccesoDenegado", "Account");
        await CargarActaAsync(r);
        ViewBag.EsCopia = true;
        return View("Ver", r);
    }

    /// <summary>Lista de actas para la familia (alumno/a y apoderado/a).</summary>
    public static async Task<List<(int Id, DateTime Inicio, string Alumno)>> CopiasFamiliaAsync(ApplicationDbContext db, int usuarioId)
    {
        var mios = await db.Estudiantes.AsNoTracking().Where(e => e.UsuarioId == usuarioId).Select(e => e.Id).ToListAsync();
        var hijos = await db.EstudiantesApoderados.AsNoTracking().Where(x => x.Apoderado != null && x.Apoderado.UsuarioId == usuarioId).Select(x => x.EstudianteId).ToListAsync();
        var ids = mios.Concat(hijos).Distinct().ToList();
        if (ids.Count == 0) return new();
        var l = await db.RevisionesExcepcionales.AsNoTracking().Where(r => ids.Contains(r.EstudianteId) && r.CopiaUtc != null).OrderByDescending(r => r.InicioUtc)
            .Select(r => new { r.Id, r.InicioUtc, N = db.Estudiantes.Where(e => e.Id == r.EstudianteId).Select(e => e.Usuario!.Nombre).FirstOrDefault() }).ToListAsync();
        return l.Select(x => (x.Id, x.InicioUtc, x.N ?? "")).ToList();
    }

    /// <summary>Lo que escribió el personal: pares "qué se encontró" + cantidad, sin categorías inventadas.</summary>
    private static List<(string Que, int N)> Hallazgos(string[]? que, int[]? cantidad, int max)
    {
        var l = new List<(string, int)>();
        if (que == null) return l;
        for (var i = 0; i < que.Length && i < 20; i++)
        {
            var q = Corta(que[i], 300);
            var n = cantidad != null && i < cantidad.Length ? cantidad[i] : 0;
            if (q != null && n > 0) l.Add((q, Math.Min(n, max)));
        }
        return l;
    }

    // ------------------------------------------------------------------ Reporte semestral (Seremi)
    [HttpGet]
    public async Task<IActionResult> Reporte(int? anio, int? semestre, bool descargar = false)
    {
        if (!Acceso.EsPersonal(User) || !await PuedeVerAsync()) return RedirectToAction("AccesoDenegado", "Account");
        var hoy = HoraChile.ALocal(DateTime.UtcNow);
        var a = anio ?? hoy.Year; var s = semestre is 1 or 2 ? semestre.Value : (hoy.Month <= 6 ? 1 : 2);
        var desde = HoraChile.AUtc(new DateTime(a, s == 1 ? 1 : 7, 1)); var hasta = HoraChile.AUtc(new DateTime(s == 1 ? a : a + 1, s == 1 ? 7 : 1, 1));
        var generales = await _context.RevisionesGenerales.AsNoTracking().Where(r => r.FechaUtc >= desde && r.FechaUtc < hasta).CountAsync();
        var excepcionales = await _context.RevisionesExcepcionales.AsNoTracking().Where(r => r.InicioUtc >= desde && r.InicioUtc < hasta).CountAsync();
        // Res. Ex. 808 IV.4: las categorías las fijará el Ministerio; mientras tanto se informa lo que escribió el personal.
        var hall = await _context.HallazgosRevision.AsNoTracking().Where(h => h.Utc >= desde && h.Utc < hasta)
            .OrderBy(h => h.Utc).Select(h => new { h.Utc, h.Descripcion, h.Categoria, h.Cantidad, Gen = h.RevisionGeneralId != null }).ToListAsync();
        var filas = hall.Select(h => (HoraChile.ALocal(h.Utc).ToString("dd-MM-yyyy"), h.Gen ? "General" : "Excepcional", h.Descripcion ?? CategoriaTexto(h.Categoria), h.Cantidad)).ToList();
        var total = hall.Sum(h => h.Cantidad);
        if (descargar)
        {
            var nombre = await _context.Colegios.AsNoTracking().Where(c => c.Id == ColegioId()).Select(c => new { c.Nombre, c.Rbd }).FirstAsync();
            var t = new List<List<string?>>
            {
                new() { "Establecimiento", nombre.Nombre }, new() { "RBD", nombre.Rbd }, new() { "Período", $"{(s == 1 ? "Primer" : "Segundo")} semestre {a}" },
                new() { "Registros de revisión general", generales.ToString() }, new() { "Registros de revisión excepcional", excepcionales.ToString() },
                new() { "Armas o elementos prohibidos o de riesgo detectados (total)", total.ToString() },
                new(), new() { "Fecha", "Revisión", "Qué se encontró (como lo registró el personal)", "Cantidad" }
            };
            t.AddRange(filas.Select(f => new List<string?> { f.Item1, f.Item2, f.Item3, f.Item4.ToString() }));
            return File(Csv.Escribir(t), "text/csv", $"reporte_revisiones_{a}_s{s}.csv");
        }
        ViewBag.Anio = a; ViewBag.Semestre = s; ViewBag.Generales = generales; ViewBag.Excepcionales = excepcionales; ViewBag.Filas = filas; ViewBag.Total = total;
        return View();
    }
}
