using System.Security.Claims;
using Auka.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auka.Web.Controllers;

/// <summary>
/// Guía de bienvenida y botón "?" (sin IA).
/// - La primera vez que alguien entra, un recorrido corto según su rol muestra cada zona de la pantalla. Se puede omitir
///   y volver a ver desde el menú de su nombre. Se guarda en Usuario.GuiaVistaUtc.
/// - El botón "?" busca en preguntas frecuentes escritas para cada rol y lleva a la pantalla ("Llévame ahí").
/// </summary>
[Authorize]
public class GuiaController : Controller
{
    private readonly ApplicationDbContext _context;
    public GuiaController(ApplicationDbContext context) { _context = context; }

    private int UsuarioId() { _ = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id); return id; }

    public sealed record Paso(string Sel, string Titulo, string Texto);
    public sealed record Pregunta(string P, string R, string? Url, string Claves);

    private string Rol()
    {
        foreach (var r in new[] { "AdminPlataforma", "SuperAdmin", "Director", "UTP", "Inspector", "Orientadora", "Psicologo", "TrabajadorSocial", "Psicopedagogo", "Docente", "EducadoraParvulos", "TecnicoParvulos", "Apoderado", "Estudiante" })
            if (User.IsInRole(r)) return r;
        return "Otro";
    }

    private List<Paso> Pasos(string rol)
    {
        var nombre = User.FindFirst(ClaimTypes.GivenName)?.Value ?? User.Identity?.Name?.Split(' ')[0] ?? "";
        var l = new List<Paso>
        {
            new("", "¡Bienvenido/a a AUKA! 👋", "Te mostramos en 1 minuto dónde está cada cosa. Puedes omitir la guía cuando quieras y volver a verla desde el menú de tu nombre."),
            new(".au-links", "Tu menú", rol switch
            {
                "Estudiante" => "Aquí están tu Aula (materias, tareas y consultas), tu horario y tus clubes.",
                "Apoderado" => "Aquí está todo lo de tus hijos/as: notas, asistencia, tareas y pruebas, citaciones y reuniones.",
                "Docente" => "Aquí pasas asistencia, pones notas, armas tu aula y ves tus cursos. Solo ves los cursos donde haces clases.",
                "EducadoraParvulos" => "En 🧸 Párvulos está tu curso: la lista del día, las observaciones para las familias, la pauta de logros y el informe al hogar.",
                "TecnicoParvulos" => "En 🧸 Párvulos está tu curso: pasas la lista del día y registras observaciones para las familias.",
                _ => "Desde aquí entras a cada módulo del colegio: cursos, asistencia, convivencia, citaciones, aula y más."
            }),
            new(".au-search", "Buscador", rol is "Estudiante" or "Apoderado" ? "Escribe lo que buscas y AUKA te lleva." : "Busca un alumno/a por nombre o RUT, un curso o un profesor/a."),
            new("#campana", "Avisos", "La campana te avisa lo importante: tareas, citaciones, respuestas y cambios. También te llegan por correo cuando corresponde."),
            new(".au-user", "Tu perfil", "Aquí cambias tu contraseña, ves los documentos del colegio, tus certificados y la privacidad. También puedes ver esta guía otra vez."),
            new("#auAyudaBtn", "¿Dudas? Toca el ?", "Escribe tu pregunta (por ejemplo, \"cómo justifico\") y AUKA te dice dónde está y te lleva."),
            new("", "Cada pantalla tiene su guía 🧭", "La primera vez que entres a cada pantalla, AUKA te mostrará sus partes una por una. Puedes omitirla, y volver a verla cuando quieras desde el botón ?."),
        };
        return l;
    }

    private static readonly (string Roles, Pregunta Q)[] Banco =
    {
        ("*", new("¿Cómo cambio mi contraseña?", "Toca tu nombre arriba a la derecha y elige 🔑 Cambiar contraseña.", "/Account/CambiarPassword", "clave contraseña password cambiar")),
        ("*", new("¿Dónde están los reglamentos del colegio?", "En el menú de tu nombre, 📄 Documentos del colegio: reglamento de evaluación, reglamento interno y protocolos.", "/Documentos", "reglamento documento protocolo evaluacion interno")),
        ("*", new("¿Qué leyes cumple AUKA?", "En el menú de tu nombre, ⚖️ Normativa en AUKA: qué pide cada ley y dónde está en AUKA.", "/Documentos/Normativa", "ley decreto normativa 67 legal")),
        ("EducadoraParvulos,TecnicoParvulos,SuperAdmin,Director,UTP", new("¿Cómo paso la lista en párvulos?", "En 🧸 Párvulos → tu curso → Lista del día: todos parten presentes; marca a quien faltó o llegó tarde y guarda.", "/Parvulos", "lista asistencia parvulos kinder prekinder")),
        ("EducadoraParvulos,TecnicoParvulos", new("¿Cómo aviso algo a la familia?", "En tu curso → 📝 Observaciones: elige al niño/a, el tipo (alimentación, salud, ánimo…) y escribe qué pasó. Con \"Avisar\" le llega al apoderado/a.", "/Parvulos", "observacion aviso familia apoderado comio cayo")),
        ("EducadoraParvulos,SuperAdmin,Director,UTP", new("¿Cómo pido materiales o mando un aviso al curso?", "En tu curso → 📣 Avisos y material: elige Aviso, Material de apoyo o Pedido de materiales (con la fecha en que deben traerlo), escribe y publica. Les llega a todos los apoderados/as; en los pedidos ves quién respondió.", "/Parvulos", "pedir materiales aviso curso familias traer caja comunicado material apoyo")),
        ("Apoderado", new("¿Dónde veo lo que pide la educadora de kínder?", "En tu inicio, en 📣 Avisos y material del curso. Si es un pedido, toca Lo enviaré, Ya lo envié o No puedo.", "/Familia", "materiales pedido educadora kinder prekinder aviso traer")),
        ("EducadoraParvulos,SuperAdmin,Director,UTP", new("¿Cómo hago el informe al hogar?", "En tu curso → 🌱 Pauta de logros: marca cada aprendizaje (Logrado, En desarrollo, Por lograr). Luego toca Informe, escribe el comentario y 📤 Publicar.", "/Parvulos", "informe hogar pauta logros evaluacion kinder semestre")),
        ("Apoderado", new("¿Cómo justifico una ausencia o un atraso?", "En tu inicio (Familia), toca 📝 Justificar una ausencia o atraso. Tienes el plazo que fija el colegio (por defecto 5 días hábiles).", "/Justificativos/Familia", "justificar justificativo ausencia falta atraso certificado medico licencia")),
        ("Apoderado", new("¿Dónde veo las notas de mi hijo/a?", "En el menú, Notas, o en tu inicio al elegir a tu hijo/a.", "/Notas", "notas calificaciones promedio")),
        ("Apoderado", new("¿Dónde veo las tareas y pruebas?", "En el menú, 📚 Tareas y pruebas: tareas con su estado, pruebas con sus criterios y lo que se vio en clases.", "/Aula/Familia", "tareas pruebas evaluaciones criterios calendario leccionario")),
        ("Apoderado", new("¿Cómo descargo el certificado de alumno regular?", "En el menú de tu nombre, 📜 Certificados. Sale al tiro, con código verificador.", "/Certificados", "certificado alumno regular matricula documento")),
        ("Apoderado", new("¿Cómo confirmo que voy a la reunión de apoderados?", "En tu inicio, 👪 Reuniones de apoderados: toca Asistiré o No podré.", "/Reuniones/Familia", "reunion apoderados asistir acta")),
        ("Apoderado", new("¿Cómo respondo una citación?", "En tu inicio, 📅 Citaciones del colegio: confirma o propone otra fecha.", "/CitacionFormal/Familia", "citacion citar entrevista")),
        ("Apoderado", new("¿Quién puede retirar a mi hijo/a?", "En tu inicio, sección 🚸 Retiros: el titular avisa quién retira (con RUT).", "/Familia", "retiro retirar buscar salida")),
        ("Apoderado", new("¿Cómo veo el horario de todos mis hijos/as?", "En tu inicio, 🗓️ Horario de mis hijos/as: una semana con un color por hijo/a.", "/Horarios/Hermanos", "horario hermanos hijos semana")),
        ("Estudiante", new("¿Dónde subo una tarea?", "En 📚 Aula, entra a la asignatura, toca la tarea y luego Entregar.", "/Aula", "tarea entregar subir archivo")),
        ("Estudiante", new("¿Cómo le pregunto algo al profesor/a?", "En 📚 Aula, entra a la asignatura y baja a ❓ Consultas al profesor/a.", "/Aula", "pregunta consulta duda profesor")),
        ("Estudiante", new("Falté a clases, ¿qué se pasó?", "En 📚 Aula: cada unidad tiene los materiales, y en tu inicio está lo que se vio en clases (leccionario).", "/Leccionario/Alumno", "falte ausente que se paso leccionario materia")),
        ("Estudiante", new("¿Dónde está el foro del curso?", "En 📚 Aula, toca 💬 Foro del curso. Pregunta con respeto: lo ve tu curso y tus profesores/as.", "/Foro", "foro compañeros curso preguntar")),
        ("Estudiante", new("Necesito hablar con alguien", "Toca Pedir ayuda: eliges con quién hablar y puedes hacerlo sin tu nombre. Si es urgente: *4141 o Línea Libre 1515.", "/Ayuda/Pedir", "ayuda hablar psicologa triste problema acoso bullying")),
        ("Estudiante", new("¿Dónde veo mis notas y asistencia?", "En tu inicio están tus notas, tu asistencia y Mi año.", "/Alumno", "notas asistencia promedio mi año")),
        ("Docente", new("¿Cómo paso asistencia?", "En ✅ Asistencia aparecen tus clases de hoy: toca la clase y marca la lista.", "/Asistencia", "asistencia lista pasar ausente atrasado")),
        ("Docente", new("¿Cómo subo un material o una tarea?", "En 📚 Aula, entra a tu asignatura, crea una unidad y toca Agregar material, enlace o tarea.", "/Aula", "material tarea subir ppt guia archivo aula unidad")),
        ("Docente", new("¿Cómo armo una prueba escrita paso a paso?", "1) 📚 Aula → tu asignatura → 📝 Armar pruebas. 2) Crea la prueba (título, fecha, exigencia 60%). 3) Agrega un ítem (I, II, III) y sus preguntas: alternativas, V/F, completar, pareados, desarrollo… con su puntaje. 4) 🧪 Probar para revisarla. 5) 🖨️ Imprimir la prueba y la pauta con la escala de notas.", "/Aula", "prueba escrita armar crear constructor items preguntas imprimir pauta escala")),
        ("Docente", new("¿Cómo saco preguntas de un libro (PDF)?", "1) En tu prueba toca 📚 Sacar del libro. 2) Sube el PDF (por ejemplo, un texto escolar del Mineduc). 3) Arrastra sobre la página para recortar. 4) 🔤 Leer el texto (si está escaneado, lo lee igual). 5) 📌 Pegar: queda como una pregunta nueva con la imagen y/o el texto.", "/Aula", "libro pdf sacar recortar texto escolar ocr imagen pegar")),
        ("Docente", new("¿Cómo programo una prueba?", "En el menú de Notas o Evaluaciones, elige el curso y programa la prueba con sus criterios.", "/Evaluaciones", "prueba evaluacion programar calendario criterios")),
        ("Docente", new("¿Cómo cambio una nota?", "En Notas, entra al libro del curso, toca Editar y escribe el motivo del cambio (queda en el historial).", "/Notas", "nota cambiar corregir editar")),
        ("Docente", new("¿Cómo escribo el leccionario?", "En 📝 Leccionario (desde Asistencia) escribes lo que pasaste en cada clase.", "/Leccionario", "leccionario contenido clase")),
        ("Docente", new("¿Cómo agendo una reunión de apoderados?", "Si eres profesor/a jefe: 👪 Reuniones, Agendar una reunión.", "/Reuniones", "reunion apoderados agendar acta")),
        ("Docente", new("¿Cómo cito a un apoderado/a?", "Entra a la ficha del alumno/a (desde Cursos) y baja a Citaciones.", "/Cursos", "citar citacion apoderado entrevista")),
        ("UTP", new("¿Dónde reviso los justificativos?", "En ✅ Asistencia, botón 📝 Justificativos.", "/Justificativos", "justificativos revisar aprobar")),
        ("UTP", new("¿Dónde fijo el máximo de pruebas por día?", "En 📚 Aula, ⚙️ Límites de pruebas y tareas.", "/Aula/Reglas", "limite pruebas tareas semana dia")),
        ("UTP", new("¿Dónde reviso las notas mejoradas?", "En ✅ Asistencia o Notas, ⭐ Notas mejoradas.", "/Notas/Mejoras", "nota mejorada trabajo revisar")),
        ("SuperAdmin,Director", new("¿Dónde subo el logo, el timbre y la firma?", "En tu panel, 🏫 Logo, timbre y firma para documentos. La firma la sube el propio director/a.", "/Documentos/Colegio", "logo timbre firma certificado")),
        ("SuperAdmin,Director,UTP", new("¿Cómo emito un certificado de alumno regular?", "En el menú de tu nombre, 📜 Certificados: elige el curso y toca Descargar certificado.", "/Certificados", "certificado alumno regular emitir")),
        ("SuperAdmin", new("¿Quién puede hacer qué?", "En tu panel, sección 🔐 ¿Quién puede hacer qué?: marca los permisos de cada cargo.", "/#permisos", "permisos roles quien puede")),
        ("SuperAdmin,Director,UTP,Inspector,Orientadora,Psicologo,TrabajadorSocial,Psicopedagogo,Docente", new("¿Cómo hago una denuncia Ley Karin?", "En el menú de tu nombre, 🛡️ Ley Karin: Hacer una denuncia. La ven solo el encargado/a y el director/a.", "/Karin", "ley karin acoso laboral sexual violencia trabajo denuncia maltrato")),
        ("SuperAdmin,Director,Inspector,Orientadora,Psicologo,TrabajadorSocial", new("¿Cómo registro una revisión de mochilas?", "En 🫶 Convivencia, 🎒 Revisión de mochilas. Solo si el reglamento interno la incorpora y estás autorizado/a y capacitado/a.", "/Revision", "mochila revision escuelas protegidas arma bolso")),
        ("SuperAdmin,Director,UTP", new("¿Dónde está el registro general de matrícula?", "En 🏫 Cursos, 📒 Registro general de matrícula. Se descarga para la fiscalización.", "/Registros/Matricula", "registro matricula superintendencia fiscalizacion circular")),
        ("SuperAdmin,Director,UTP", new("¿Cómo doy de baja a un alumno/a?", "En su ficha, 📤 Baja: fecha, motivo y declaración jurada del apoderado/a. Luego descarga el certificado de baja.", "/Registros/Matricula", "baja retiro alumno matricula certificado")),
        ("SuperAdmin,Director,UTP,Inspector", new("Un alumno/a lleva muchos días sin venir", "En 🕒 Ausencias continuas inicia el seguimiento: llamada, correo o carta y visita domiciliaria (Res. Ex. 432).", "/Registros/Ausencias", "ausencia continua no viene desercion visita domiciliaria")),
        ("SuperAdmin,Director,UTP,Orientadora,Psicologo,TrabajadorSocial,Inspector", new("¿Dónde veo los reportes del foro?", "En 🫶 Convivencia, 🚩 Reportes del foro.", "/Foro/Reportes", "foro reporte acoso convivencia")),
    };

    /// <summary>Se pide una vez por sesión: si falta la bienvenida, qué pantallas ya vio y si apagó las guías.</summary>
    [HttpGet]
    public async Task<IActionResult> Estado()
    {
        var yo = UsuarioId();
        var u = await _context.Usuarios.AsNoTracking().Where(u => u.Id == yo)
            .Select(u => new { u.GuiaVistaUtc, u.GuiasVistas, u.GuiasApagadas }).FirstOrDefaultAsync();
        Response.Headers.CacheControl = "no-store";
        return Json(new
        {
            mostrar = u != null && u.GuiaVistaUtc == null,
            pasos = Pasos(Rol()),
            apagadas = u?.GuiasApagadas ?? false,
            vistas = (u?.GuiasVistas ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
        });
    }

    [HttpGet]
    public IActionResult ListaPasos() => Json(Pasos(Rol()));

    [HttpGet]
    public IActionResult Preguntas()
    {
        var rol = Rol();
        var lista = Banco.Where(x => x.Roles == "*" || x.Roles.Split(',').Contains(rol) || x.Roles.Split(',').Any(User.IsInRole)).Select(x => x.Q).ToList();
        return Json(lista);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Vista(string? pantalla)
    {
        var yo = UsuarioId();
        var u = await _context.Usuarios.FirstOrDefaultAsync(x => x.Id == yo);
        if (u == null) return Ok();
        if (string.IsNullOrWhiteSpace(pantalla)) u.GuiaVistaUtc = DateTime.UtcNow;
        else if (Auka.Web.Services.GuiaPantallas.Catalogo.ContainsKey(pantalla))
        {
            var vistas = (u.GuiasVistas ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (!vistas.Contains(pantalla, StringComparer.OrdinalIgnoreCase)) vistas.Add(pantalla);
            u.GuiasVistas = string.Join(",", vistas);
        }
        await _context.SaveChangesAsync();
        return Ok();
    }

    /// <summary>"No mostrar más guías" (apagar = true) o volver a activarlas (apagar = false, y se vuelven a mostrar todas).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apagar(bool apagar = true)
    {
        var yo = UsuarioId();
        var u = await _context.Usuarios.FirstOrDefaultAsync(x => x.Id == yo);
        if (u == null) return Ok();
        u.GuiasApagadas = apagar;
        if (!apagar) u.GuiasVistas = null;
        await _context.SaveChangesAsync();
        return Ok();
    }
}
