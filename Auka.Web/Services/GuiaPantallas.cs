using System.Security.Claims;

namespace Auka.Web.Services;

/// <summary>
/// Guías por pantalla (sin IA): la primera vez que una persona abre una pantalla, AUKA le muestra sus partes una a una.
/// Clave de la pantalla = "Carpeta/Vista" (por ejemplo "Utp/Index"), la calcula el layout con la vista que se está mostrando.
/// Cómo se apunta a cada parte (Sel):
///   ""                 → paso de presentación, al centro de la pantalla
///   "Texto"            → busca en la página el título/botón con ese texto (sin importar tildes ni emojis) e ilumina su tarjeta
///   "Texto@css"        → igual, pero solo entre los elementos que calzan con ese selector CSS
///   "css:selector"     → un selector CSS directo
/// Si una parte no está en la pantalla (por ejemplo una tarjeta que solo aparece con datos), ese paso se salta solo.
/// Roles: vacío = para todos; si no, lista separada por coma (se muestra si la persona tiene alguno).
/// </summary>
public static class GuiaPantallas
{
    public sealed record Paso(string Sel, string Titulo, string Texto, string? Roles = null);

    private static Paso I(string titulo, string texto, string? roles = null) => new("", titulo, texto, roles);
    private static Paso S(string sel, string titulo, string texto, string? roles = null) => new(sel, titulo, texto, roles);

    private const string Personal = "SuperAdmin,Director,UTP,Inspector,Orientadora,Psicologo,TrabajadorSocial,Psicopedagogo,Administrador";
    private const string Gestion = "SuperAdmin,Director,UTP,Administrador";

    // Pestañas del libro de clases (se repiten en varias pantallas del libro)
    private static readonly Paso[] Libro =
    {
        S("Nómina@a,.nav-link,.btn", "Pestañas del libro de clases", "Nómina, Asistencia, Notas, Hoja de vida, Leccionario, Retiros y Situación final del curso: todo el libro de clases en un solo lugar. Toca una pestaña para cambiar."),
    };

    public static readonly Dictionary<string, Paso[]> Catalogo = new(StringComparer.OrdinalIgnoreCase)
    {
        // ======================================================== Paneles de inicio
        ["Utp/Index"] = new[]
        {
            I("📈 Panel UTP", "El resumen académico del colegio. Cada tarjeta se abre al tocarla y muestra el detalle; al abrir otra, la anterior se cierra."),
            S("Libro de notas@a.btn,a", "Atajos", "Entra directo al Libro de notas, al Calendario de evaluaciones y a los Horarios de todos los cursos."),
            S("Listas no pasadas@.acd-t b", "⛔ Listas no pasadas", "Cursos donde hoy todavía no se pasa asistencia. Tócala para ver cuáles y avisarle al profesor/a."),
            S("Clases en curso@.acd-t b", "🟢 Clases en curso", "Las clases que están ocurriendo ahora y si el profesor/a ya la inició (pasó lista)."),
            S("Asistencia del año@.acd-t b", "✅ Asistencia del año", "El % de asistencia del colegio. Para pasar de curso se necesita 85% (Decreto 67). Tócala para ver los cursos más bajos."),
            S("Rendimiento@.acd-t b", "📊 Rendimiento", "El promedio del colegio y cuántas notas están en rojo (bajo 4,0)."),
            S("En riesgo de repetir@.acd-t b", "⚠️ En riesgo de repetir", "Alumnos/as con promedio bajo 4,0 o con 3 o más ramos en rojo. Tócala para ver quiénes son y actuar a tiempo (citación, plan de apoyo)."),
            S("Evaluaciones@.acd-t b", "📝 Evaluaciones", "Las pruebas de los próximos 7 días. Te avisa si un curso tiene demasiadas el mismo día."),
            S("Profes sin notas@.acd-t b", "⏰ Profes sin notas", "Profesores/as que llevan más de 30 días sin poner notas. Sirve para recordarles a tiempo."),
            S("Convivencia@.acd-t b", "📋 Convivencia", "Anotaciones de los últimos 30 días y cursos que entran en alerta."),
            S("Matrícula@.acd-t b", "👥 Matrícula", "Cuántos alumnos/as y cursos tiene el colegio este año."),
            S("Promedio mes a mes", "📈 Gráficos", "Abajo ves el promedio mes a mes, la asistencia por día y cómo se reparten las notas. La línea roja marca el mínimo."),
        },
        ["Direccion/Index"] = new[]
        {
            I("🏫 Panel de Dirección", "La foto del colegio para tomar decisiones. Cada tarjeta se abre al tocarla."),
            S("Mi firma y logo", "✍️ Mi firma y logo", "Aquí subes tu firma, el logo y el timbre que salen en los certificados."),
            S("Metas del año@.acd-t b", "🎯 Metas del año", "Fija metas (asistencia, promedio, matrícula, convivencia) y AUKA te muestra cuántas se están cumpliendo."),
            S("Matrícula@.acd-t b", "👥 Matrícula", "Ocupación del colegio y traslados."),
            S("Asistencia@.acd-t b", "✅ Asistencia", "Asistencia del colegio y alumnos/as bajo 85%. Puedes descargar la asistencia de cada mes."),
            S("Rendimiento@.acd-t b", "📊 Rendimiento", "Cuántos aprueban y cuántos están en riesgo de repetir."),
            S("Convivencia@.acd-t b", "🤝 Convivencia", "Anotaciones del mes y cursos en alerta."),
            S("Participación@.acd-t b", "🌟 Participación", "Clubes, talleres y logros del año."),
            S("Equipo docente@.acd-t b", "👩‍🏫 Equipo docente", "Cómo va tu equipo: listas pasadas, notas al día y horarios."),
            S("El colegio hoy@.acd-t b", "📍 El colegio hoy", "Lo que está pasando hoy en el colegio."),
        },
        ["Docente/Index"] = new[]
        {
            I("👩‍🏫 Tu inicio", "Lo de tu día como profesor/a: clases, notas, evaluaciones y tu horario. Cada tarjeta se abre al tocarla."),
            S("Leccionario@a", "Atajos", "Entra directo a tu horario, al leccionario, a tus aulas y a las reuniones de apoderados."),
            S("Mis clases de hoy@.acd-t b", "📅 Mis clases de hoy", "Tus clases de hoy. Toca una para pasar lista y escribir lo que se vio."),
            S("Mis notas@.acd-t b", "📊 Mis notas", "Las notas que has puesto y cuántas están en rojo."),
            S("Mis cursos@.acd-t b", "🏫 Mis cursos", "La asistencia y el promedio de cada curso donde haces clases."),
            S("Mis evaluaciones@.acd-t b", "📝 Mis evaluaciones", "Tus pruebas de los próximos 15 días."),
            S("Mi club@.acd-t b", "🌟 Mi club", "Si tienes un club o taller a cargo, aquí lo ves."),
            S("Mi horario@.acd-t b", "🗓️ Mi horario", "Tus horas de clase. Si dice \"falta confirmarlo\", revísalo y confírmalo."),
        },
        ["Home/PanelAdmin"] = new[]
        {
            I("🏫 Panel del colegio", "Desde aquí administras el colegio: cursos, personal, clubes, permisos y documentos."),
            S("Estoy en el colegio", "🟢 ¿Estás en el colegio?", "Marca si estás en el colegio hoy: lo ve tu equipo."),
            S("Convivencia: alertas", "🚦 Convivencia", "Cursos que necesitan atención y cursos destacados. Puedes ajustar cuándo un curso entra en alerta."),
            S("Cursos 2026", "🏫 Cursos", "Cada carpeta es un nivel. Ábrela para ver sus cursos y alumnos/as."),
            S("Clubes y talleres", "🏆 Clubes y talleres", "Los clubes del colegio y sus integrantes."),
            S("Personal del colegio", "👥 Personal", "Tu equipo: agrega funcionarios/as y entrega sus claves."),
            S("Atajos", "⚡ Atajos", "Accesos rápidos: logo, timbre y firma, documentos, matrícula y más."),
            S("¿Quién puede hacer qué?", "🔐 ¿Quién puede hacer qué?", "Marca qué puede hacer cada cargo (por ejemplo, quién revisa justificativos). Luego toca Guardar permisos."),
        },
        ["Home/Index"] = new[]
        {
            I("🏠 Tu inicio", "Cada tarjeta te lleva a un módulo del colegio. Tócala para entrar."),
            S("Clubes y Talleres", "🏆 Clubes y talleres", "Los clubes y talleres del colegio."),
            S("Calendario de Evaluaciones", "📝 Evaluaciones", "Las pruebas programadas de cada curso."),
            S("Libro de Notas", "📊 Libro de notas", "Las notas de los cursos."),
            S("Libro de Anotaciones", "📋 Anotaciones", "La hoja de vida: anotaciones positivas y negativas."),
            S("Horario de Clases", "⏰ Horarios", "Los horarios de los cursos y del personal."),
        },
        ["Familia/Index"] = new[]
        {
            I("👪 Tu inicio", "Aquí está todo lo importante de tus hijos/as: lo que tienes que responder, sus notas, asistencia y lo que viene."),
            S("Todos@.btn,button,a", "Elige a tu hijo/a", "Toca \"Todos\" o el nombre de un hijo/a para ver solo lo suyo."),
            S("Por responder", "📬 Por responder", "Citaciones o avisos que esperan tu respuesta. Si dice \"Todo al día\", no tienes nada pendiente."),
            S("Ojo con esto", "👀 Ojo con esto", "Avisos importantes, por ejemplo asistencia bajo 85% (lo mínimo para pasar de curso)."),
            S("Ver todo de", "📇 La tarjeta de cada hijo/a", "Su asistencia, promedio, anotaciones y citaciones. Toca \"Ver todo\" para el detalle."),
            S("Lo que viene esta semana", "🗓️ Lo que viene", "Pruebas, tareas y actividades de los próximos días."),
            S("Justificar una ausencia", "📝 Justificar", "Si tu hijo/a faltó o llegó tarde, justifícalo aquí."),
            S("Reuniones de apoderados", "👪 Reuniones", "Confirma si vas a la reunión y lee el acta."),
        },
        ["Alumno/Index"] = new[]
        {
            I("🎒 Tu inicio", "Aquí ves tu día: tu próxima clase, tus notas, tu asistencia y lo que viene."),
            S("Pedir ayuda", "💙 Pedir ayuda", "Si te pasa algo, aquí eliges con quién hablar. Puedes hacerlo con o sin tu nombre."),
            S("Mi curso", "👥 Mi curso", "Tu profesor/a jefe, tus compañeros/as y la asistencia del curso."),
            S("Mi año", "🎓 ¿Cómo voy para pasar de curso?", "Tu asistencia y promedios comparados con lo que pide el colegio para pasar."),
            S("Mi asistencia", "✅ Mi asistencia", "Tu % de asistencia del año. Se necesita 85% para pasar de curso."),
            S("Mi promedio", "📊 Mi promedio", "Tu promedio del año y cuántos ramos tienes bajo 4,0."),
            S("Mis anotaciones", "📋 Mis anotaciones", "Tus anotaciones positivas y negativas."),
            S("Lo que se vio hoy", "📝 Lo que se vio hoy", "Lo que pasaron en cada clase. Útil si faltaste."),
            S("Mi horario de la semana", "🗓️ Tu horario", "Tus clases de la semana."),
            S("Mis notas", "📊 Tus notas", "Todas tus notas del año por asignatura."),
        },

        // ======================================================== Cursos y matrícula
        ["Cursos/Index"] = new[]
        {
            I("🏫 Cursos", "Todos los cursos del colegio ordenados por nivel. Desde aquí matriculas y ves los alumnos/as de cada curso."),
            S("Matricular alumno/a", "📝 Matricular", "Para matricular a un alumno/a nuevo, renovar o recibir un traslado.", Gestion),
            S("Períodos de matrícula", "🗓️ Períodos de matrícula", "Abre y cierra las fechas de matrícula del año.", Gestion),
            S("Documentos pendientes", "📄 Documentos pendientes", "Los documentos que faltan entregar (certificados de nacimiento, informes, etc.).", Gestion),
            S("Importar planilla", "📥 Importar", "Si ya tienes los cursos en Excel, súbelos de una vez.", Gestion),
            S("alumnos/as matriculados", "📊 Resumen", "Cuántos alumnos/as y cursos hay, y si falta algún profesor/a jefe."),
            S("Educación media", "📁 Carpetas por nivel", "Cada carpeta es un nivel. Ábrela y toca un curso para ver su lista."),
        },
        ["Cursos/Alumnos"] = new[]
        {
            I("👥 Lista del curso", "Todos los alumnos/as del curso con su estado de matrícula."),
            S("Horario@a", "Horario y libro", "Desde aquí entras al horario y al libro de clases del curso."),
            S("Alumnos/as@.au-card,div,small", "📊 Resumen del curso", "Alumnos/as, nuevos, traslados, documentos pendientes y asistencia. Toca \"Ver\" en cada uno."),
            S("No sigue el próximo año", "✂️ No sigue", "Si un alumno/a no continúa el próximo año, márcalo aquí.", Gestion),
            S("Ficha@a.btn,a", "📇 Ficha", "Toca Ficha para ver todo de ese alumno/a: datos, apoderados, asistencia, citaciones."),
        },
        ["Cursos/Ficha"] = new[]
        {
            I("📇 Ficha del alumno/a", "Todo lo de este alumno/a en una sola página."),
            S("Asistencia 2026", "✅ Resumen", "Su asistencia, anotaciones y clubes del año."),
            S("Inasistencias y atrasos recientes", "🕒 Faltas y atrasos", "Sus últimas ausencias y atrasos, y si están justificados."),
            S("Datos del alumno/a", "👤 Datos", "RUT, curso y profesor/a jefe."),
            S("Apoderados/as", "👨‍👩‍👧 Apoderados", "El titular y el suplente, con su teléfono y correo."),
            S("Pueden retirar a", "🚸 Quién puede retirar", "Las personas autorizadas para retirarlo/a del colegio."),
            S("Citaciones al apoderado/a", "📅 Citaciones", "Las citaciones a su apoderado/a y si asistió."),
            S("Citar al apoderado/a", "➕ Citar", "Para citar al apoderado/a: eliges fecha y motivo, y le llega el aviso."),
            S("Últimas anotaciones", "📒 Anotaciones", "Sus últimas anotaciones. Toca \"Ver todas\" para la hoja de vida."),
        },
        ["Cursos/Matricular"] = new[]
        {
            I("📝 Matrícula", "En 4 pasos matriculas a un alumno/a. AUKA crea sus cuentas y las de su apoderado/a."),
            S("Tipo de matrícula", "1. Tipo", "Nuevo (primera vez), Renovación (ya estudiaba aquí) o Traslado (viene de otro colegio)."),
            S("RUT del alumno/a", "2. Alumno/a", "Su RUT, nombres y correo. Si ya existe en el colegio, se usa su cuenta."),
            S("Año escolar", "3. Curso", "El año y el nivel. Si hay varios cursos (A, B, C), AUKA lo deja en el que tenga cupo."),
            S("RUT del apoderado/a", "4. Apoderado/a", "Los datos del apoderado/a. Si ya es apoderado/a de otro hijo/a, se reutiliza su cuenta."),
            S("Finalizar matrícula", "✅ Finalizar", "Revisa y toca aquí para terminar."),
        },
        ["Cursos/Pendientes"] = new[] { I("📄 Documentos pendientes", "Los documentos que faltan por entregar. Cuando llegue uno, toca ✓ Recibido.") },
        ["Cursos/PeriodosMatricula"] = new[]
        {
            I("🗓️ Períodos de matrícula", "Aquí abres y cierras la matrícula de cada año y decides qué profesores/as jefe siguen con su curso."),
            S("Profesores/as jefe al pasar de año", "👩‍🏫 Al pasar de año", "Decide si el profesor/a jefe se mantiene con su curso o rota."),
        },
        ["Cursos/Claves"] = new[] { I("🔑 Claves", "Estas claves se muestran solo ahora. Descárgalas o imprímelas y entrégalas a cada persona.") },
        ["Cursos/AgregarAlumno"] = new[] { I("➕ Agregar alumno/a", "Completa los datos y guarda. El alumno/a queda en este curso.") },
        ["Cursos/Apoderado"] = new[] { I("👨‍👩‍👧 Apoderado/a", "Los datos del apoderado/a. Revisa que el correo y el teléfono estén bien: por ahí le llegan los avisos.") },
        ["Cursos/Contacto"] = new[] { I("📞 Contacto", "Los datos de contacto de la familia.") },

        // ======================================================== Asistencia
        ["Asistencia/Index"] = new[]
        {
            I("✅ Asistencia", "Aquí se pasa la lista de cada clase y se ve la asistencia por curso."),
            S("Pasar lista", "✅ Pasar lista", "Tus clases del día: toca una para pasar la lista."),
            S("Día anterior", "‹ Otro día", "Cambia de día si necesitas revisar o completar una lista anterior."),
            S("Asignar reemplazo", "🔁 Reemplazos", "Si un profesor/a falta, asigna quién pasa la lista en su lugar.", Gestion),
            S("Justificativos", "📝 Justificativos", "Revisa los justificativos que mandan los apoderados/as."),
            S("Notas mejoradas", "⭐ Notas mejoradas", "Solicitudes para mejorar una nota con un trabajo."),
            S("Importar asistencia", "📥 Importar", "Sube la asistencia desde Excel si la tenías en otro sistema.", Gestion),
            S("Asistencia por curso", "📂 Por curso", "Ábrela para ver la asistencia de cada curso."),
        },
        ["Asistencia/Lista"] = new[]
        {
            I("📋 Pasar lista", "Marca a cada alumno/a: presente, ausente o atrasado. Al final escribe qué se vio."),
            S("Todos presentes", "⚡ Todos presentes", "Marca a todos como presentes de una vez; luego cambias solo a los que faltan."),
            S("Guardar@button", "💾 Guardar", "Guarda la lista. Puedes corregirla durante la clase."),
            S("¿Qué se vio hoy?", "📝 ¿Qué se vio hoy?", "Escribe lo que pasaste en la clase: lo ven los alumnos/as que faltaron y sus familias."),
            S("Finalizar clase", "🔒 Finalizar clase", "Cierra la clase al terminar. Después ya no se puede cambiar sin dejar registro."),
        },
        ["Asistencia/Curso"] = Libro.Concat(new[]
        {
            I("✅ Asistencia del curso", "La asistencia de cada alumno/a del curso en el año."),
            S("asistencia del curso en el año", "📊 Del curso", "El % del curso y cuántos alumnos/as están bajo 85%."),
            S("Últimos 30 días", "📅 Últimos 30 días", "Cada barra es un día: así ves si hubo días con mucha ausencia."),
            S("Alumno/a@th", "👥 Por alumno/a", "El % de cada alumno/a, sus ausencias y atrasos."),
            S("Ocultar a colegas", "🔒 Privacidad", "Si eres el profesor/a jefe, puedes ocultar el % del curso a tus colegas."),
        }).ToArray(),

        // ======================================================== Notas y evaluaciones
        ["Notas/Cursos"] = new[]
        {
            I("📊 Libro de notas", "Las notas de todos los cursos. Elige un curso para ver o poner notas."),
            S("notas registradas", "📈 Resumen", "Cuántas notas hay, el promedio del colegio y cuántas están en rojo."),
            S("Importar notas", "📥 Importar", "Sube notas desde Excel con la plantilla."),
            S("Educación media", "📁 Cursos", "Abre el nivel y toca un curso."),
        },
        ["Notas/Index"] = new[]
        {
            I("📊 Libro de notas", "Las notas de los cursos. Elige un curso para ver o poner notas."),
            S("notas registradas", "📈 Resumen", "Cuántas notas hay, el promedio y cuántas están en rojo."),
            S("Educación media", "📁 Cursos", "Abre el nivel y toca un curso."),
        },
        ["Notas/Libro"] = Libro.Concat(new[]
        {
            I("📊 Notas del curso", "Todas las notas del curso por asignatura."),
            S("Resumen del curso", "📋 Resumen", "Promedio de cada asignatura. Toca una asignatura para ver y poner sus notas."),
            S("Alumno/a@th", "👥 Notas por alumno/a", "Cada fila es un alumno/a. Las notas en rojo están bajo 4,0."),
            S("Descargar Excel", "📤 Descargar", "Descarga las notas en Excel."),
            S("Historial de cambios de notas", "🕓 Historial", "Cada cambio de nota queda registrado con su motivo (lo pide la ley)."),
        }).ToArray(),
        ["Notas/Curso"] = new[] { I("📖 Libro de notas del curso", "Las notas del curso. Toca una nota para cambiarla (se pide el motivo).") },
        ["Notas/Crear"] = new[] { I("📝 Registrar nota", "Elige al alumno/a, la evaluación y la nota (1,0 a 7,0). Luego Guardar.") },
        ["Notas/Editar"] = new[] { I("✏️ Cambiar una nota", "Escribe la nota nueva y el motivo del cambio: queda en el historial.") },
        ["Notas/Mejoras"] = new[]
        {
            I("⭐ Notas mejoradas", "Cuando un alumno/a mejora una nota con un trabajo, la UTP lo revisa aquí."),
            S("Por revisar", "⏳ Por revisar", "Las solicitudes que esperan tu decisión."),
            S("Revisadas", "🕓 Revisadas", "Las que ya revisaste."),
        },
        ["Evaluaciones/Cursos"] = new[]
        {
            I("📝 Calendario de evaluaciones", "Las pruebas de todos los cursos. Elige un curso para verlas o programar una."),
            S("evaluaciones en los próximos 7 días", "🗓️ Próximos 7 días", "Te avisa si algún curso tiene demasiadas pruebas."),
            S("Planilla de todos los cursos", "📤 Planilla", "Descarga el calendario de todos los cursos."),
            S("Importar calendario", "📥 Importar", "Sube el calendario desde Excel."),
            S("Educación media", "📁 Cursos", "Abre el nivel y toca un curso."),
        },
        ["Evaluaciones/Index"] = new[]
        {
            I("📝 Evaluaciones del curso", "Las pruebas programadas, con su fecha y cómo se evalúan."),
            S("Descargar", "📤 Descargar", "Descarga el calendario del curso."),
        },
        ["Evaluaciones/SeleccionarCurso"] = new[] { I("📅 Evaluaciones por curso", "Elige un curso para ver sus evaluaciones.") },
        ["Evaluaciones/Crear"] = new[] { I("📝 Programar una evaluación", "Elige curso, asignatura, fecha y escribe los criterios con que se evaluará. AUKA revisa que no haya demasiadas pruebas el mismo día y avisa a las familias.") },
        ["SituacionFinal/Cursos"] = new[] { I("🎓 Situación final del año", "Por cada curso: cuántos alumnos/as están en riesgo de repetir y cuántos faltan por decidir. Toca un curso.") },
        ["SituacionFinal/Curso"] = Libro.Concat(new[]
        {
            I("🎓 Situación final", "Quién pasa de curso según el Decreto 67: asistencia y promedios de cada alumno/a."),
            S("Informe, decisión y plan de acompañamiento", "📂 Si está en riesgo", "Escribe el informe, registra la decisión y el plan de acompañamiento."),
        }).ToArray(),
        ["SituacionFinal/Reglas"] = new[] { I("⚖️ Reglas de promoción", "Los mínimos para pasar de curso. Vienen del Decreto 67; cámbialos solo si el reglamento del colegio lo dice.") },
        ["SituacionFinal/Mia"] = new[]
        {
            I("🎓 ¿Cómo va el año?", "Tu asistencia y tu promedio comparados con lo que se necesita para pasar de curso."),
            S("asistencia a la fecha@small", "✅ Asistencia", "La raya marca el 85% que se necesita para pasar."),
            S("Promedio general", "📊 Promedio", "El promedio de todas las asignaturas."),
        },

        // ======================================================== Libro de clases
        ["Libro/Nomina"] = Libro.Concat(new[] { I("👥 Nómina", "La lista oficial del curso con los datos de cada alumno/a.") }).ToArray(),
        ["Libro/HojaVida"] = Libro.Concat(new[] { I("📒 Hoja de vida", "Las anotaciones de cada alumno/a."), S("Anotar", "➕ Anotar", "Registra una anotación positiva o negativa.") }).ToArray(),
        ["Libro/Leccionario"] = Libro.Concat(new[] { I("📝 Leccionario", "Lo que se vio en cada clase del curso.") }).ToArray(),
        ["Libro/Retiros"] = Libro.Concat(new[] { I("🚪 Retiros", "Los retiros de alumnos/as durante la jornada: quién retiró y por qué.") }).ToArray(),
        ["Leccionario/Index"] = new[]
        {
            I("📝 Leccionario", "Lo que pasaste en cada clase de la semana. Lo ven los alumnos/as y sus familias."),
            S("Hoy@button,a", "📅 Moverte por semanas", "Cambia de semana o vuelve a hoy."),
            S("Guardar@button", "💾 Guardar", "Escribe lo que se vio en la clase y guarda."),
        },
        ["Leccionario/Alumno"] = new[] { I("📖 Lo que se vio en clases", "Lo que pasaron en cada clase, por día. Útil si faltaste.") },
        ["Anotaciones/SeleccionarCurso"] = new[]
        {
            I("📋 Libro de anotaciones", "Las anotaciones positivas y negativas. Elige un curso."),
            S("Importar anotaciones", "📥 Importar", "Sube anotaciones desde Excel."),
        },
        ["Anotaciones/SeleccionarEstudiante"] = new[] { I("📋 Anotaciones del curso", "Elige un alumno/a para ver o escribir su anotación. Arriba puedes filtrar por negativas o positivas.") },
        ["Anotaciones/GestionAnotaciones"] = new[] { I("📝 Hoja de vida", "Registra una anotación: escribe los hechos, sin opiniones. La familia la puede ver.") },
        ["Anotaciones/MisAnotaciones"] = new[] { I("📝 Mis anotaciones", "Tus anotaciones positivas y negativas del año.") },

        // ======================================================== Aula
        ["Aula/Index"] = new[]
        {
            I("📚 Aula", "Tus asignaturas con sus materiales, tareas y consultas.", "Estudiante"),
            I("📚 Mis aulas", "Un aula por cada asignatura que haces: subes materiales y tareas, y respondes consultas.", "Docente"),
            I("📚 Aulas de los cursos", "Elige un curso para ver las aulas de sus asignaturas.", Personal),
            S("Ver el aula de un curso", "🏫 Elige un curso", "Selecciona un curso para ver sus aulas."),
            S("Foro del curso", "💬 Foro", "El foro del curso para preguntar y ayudarse."),
            S("Límites de pruebas y tareas", "⚙️ Límites", "Cuántas pruebas por día y tareas por semana puede tener un curso."),
        },
        ["Aula/Ramo"] = new[]
        {
            I("📚 Aula de la asignatura", "Todo lo de esta asignatura: unidades, materiales, tareas, evaluaciones y consultas."),
            S("Nueva unidad", "➕ Nueva unidad", "Crea una unidad (por ejemplo \"Unidad 1: Números\") con sus fechas.", Personal + ",Docente"),
            S("Agregar material, enlace o tarea", "📎 Agregar", "Sube un archivo (PPT, guía, PDF), un enlace o una tarea dentro de la unidad.", Personal + ",Docente"),
            S("Cambiar quién lo ve", "👁️ Visible u oculto", "Decide si el material lo ven los alumnos/as ahora o lo dejas oculto como borrador.", Personal + ",Docente"),
            S("Unidad 1@b,h5,h6,summary", "📂 Unidades", "Cada unidad tiene sus materiales y tareas."),
            S("Evaluaciones y cómo se evalúa", "📝 Evaluaciones", "Las pruebas con su fecha y los criterios con que se evalúan."),
            S("Consultas al profesor/a", "❓ Consultas", "Preguntas sobre la materia. El profesor/a las responde aquí."),
            S("Foro@a", "💬 Foro", "El foro de la asignatura."),
        },
        ["Aula/Tarea"] = new[]
        {
            I("📌 Tarea", "Las instrucciones de la tarea y su fecha límite."),
            S("Tu entrega", "📤 Tu entrega", "Aquí ves si ya entregaste."),
            S("Tu respuesta", "✍️ Tu respuesta", "Escribe tu respuesta."),
            S("Archivo (opcional", "📎 Archivo", "Si la tarea es un archivo, súbelo aquí (hasta 20 MB)."),
            S("Entregar@button", "✅ Entregar", "Toca Entregar. Después de la fecha se puede, pero queda marcada como atrasada."),
        },
        ["Aula/Familia"] = new[]
        {
            I("📚 Tareas y pruebas", "Las tareas, las pruebas y lo que se vio en clases de tu hijo/a."),
            S("Tareas@h5,h4,h3,b", "📌 Tareas", "Cada tarea con su fecha límite y si está entregada."),
            S("Evaluaciones y cómo se evalúa", "📝 Evaluaciones", "Las próximas pruebas y los criterios con que se evaluarán."),
            S("Lo que se vio en clases", "📖 Lo que se vio", "Lo que pasaron en cada clase de las últimas 2 semanas."),
        },
        ["Aula/Reglas"] = new[]
        {
            I("⚙️ Límites de pruebas y tareas", "Para que los alumnos/as no tengan demasiadas pruebas o tareas juntas."),
            S("Pruebas por día", "📝 Pruebas por día", "Cuántas pruebas puede tener un curso el mismo día."),
            S("Tareas por semana", "📌 Tareas por semana", "Cuántas tareas por semana, sumando todas las asignaturas."),
            S("Guardar@button", "💾 Guardar", "Guarda los límites. AUKA avisa al profesor/a si los pasa."),
        },

        // ======================================================== Foro, reuniones, citaciones
        ["Foro/Index"] = new[]
        {
            I("💬 Foro", "Para preguntar y ayudarse con el curso. Todo lo ve el curso y el profesor/a: no hay mensajes privados."),
            S("Foro del curso@a,.btn", "📂 Foros", "El foro del curso y uno por cada asignatura."),
            S("Nuevo tema", "➕ Nuevo tema", "Escribe tu pregunta o idea. Con respeto: hay filtro de groserías y se puede reportar."),
        },
        ["Foro/Tema"] = new[]
        {
            I("💬 Tema del foro", "La pregunta y sus respuestas."),
            S("Reportar", "🚩 Reportar", "Si un mensaje te molesta o te preocupa, repórtalo. Le llega a convivencia."),
            S("Ocultar tema", "🙈 Moderar", "Como profesor/a puedes ocultar un mensaje o fijar el tema arriba.", Personal + ",Docente"),
            S("Responder@button", "✍️ Responder", "Escribe tu respuesta y toca Responder."),
        },
        ["Foro/Reportes"] = new[] { I("🚩 Reportes del foro", "Los mensajes que alguien reportó. Revísalos, oculta lo que corresponda y márcalos como resueltos.") },
        ["Reuniones/Index"] = new[]
        {
            I("👪 Reuniones de apoderados", "Agenda la reunión, las familias confirman, pasas lista y dejas el acta."),
            S("Agendar una reunión", "➕ Agendar", "Fecha, hora, lugar (o enlace) y temas. Les llega el aviso a las familias."),
            S("Reuniones@h5,h4,h3", "📋 Tus reuniones", "Cada reunión con cuántas familias confirmaron. Tócala para pasar lista y escribir el acta."),
        },
        ["Reuniones/Ver"] = new[]
        {
            I("👪 Reunión", "Las respuestas de las familias, la lista y el acta."),
            S("Familias@h5,h4,h3", "👨‍👩‍👧 Familias", "Quién confirmó, quién no puede y por qué."),
            S("¿Quién asistió?@th", "📋 Pasar lista", "El día de la reunión marca quién vino: titular, suplente u otro adulto."),
            S("Acta de la reunión", "📄 Acta", "Escribe los acuerdos. Las familias la leen al publicarla."),
            S("Cancelar la reunión", "❌ Cancelar", "Si se cancela, escribe el motivo: se avisa a las familias."),
        },
        ["Reuniones/Familia"] = new[]
        {
            I("👪 Reuniones de apoderados", "Las reuniones del curso de tus hijos/as."),
            S("Asistiré@button", "✅ Confirma", "Toca Asistiré o No podré (si no puedes, cuéntanos por qué)."),
            S("Acta de la reunión", "📄 Acta", "Después de la reunión aquí lees los acuerdos."),
        },
        ["CitacionFormal/Index"] = new[]
        {
            I("📅 Citaciones al apoderado/a", "Todas las citaciones del colegio. Se cita aquí mismo o desde la ficha del alumno/a."),
            S("Nueva citación", "➕ Nueva citación", "Escribe el apellido del alumno/a, la fecha, la hora y el motivo. Al apoderado/a le llega el aviso."),
            S("Avisos de inspectoría para citar", "📨 Avisos de inspectoría", "Lo que te pide inspectoría, con el motivo. Cita o ciérralo explicando por qué no."),
            S("Pedir una citación al inspector/a general", "📨 Pedir una citación", "Tú no citas: le avisas al inspector/a general con el motivo y él o ella decide."),
            S("Mis avisos", "📋 Mis avisos", "Aquí ves si tu aviso ya se atendió."),
            S("Por marcar si asistió", "⏰ Por marcar", "Citaciones que ya pasaron: marca si el apoderado/a asistió."),
            S("Próximas", "📅 Próximas", "Las citaciones que vienen."),
            S("Anteriores", "🕓 Anteriores", "El historial."),
            S("Reuniones de apoderados", "👪 Reuniones", "Las reuniones de apoderados del curso."),
        },
        ["CitacionFormal/Familia"] = new[] { I("📅 Citaciones del colegio", "Cuando el colegio te cita, aparece aquí. Confírmala o propone otra fecha si no puedes.") },

        // ======================================================== Justificativos, certificados, documentos
        ["Justificativos/Index"] = new[]
        {
            I("📝 Justificativos", "Los apoderados/as justifican ausencias y atrasos desde AUKA. Tú los revisas aquí."),
            S("Por revisar", "⏳ Por revisar", "Apruébalo (la ausencia queda justificada) o recházalo con el motivo."),
            S("Revisados", "🕓 Revisados", "Los que ya revisaste."),
            S("Cambiar plazo", "⚙️ Plazo", "Cuántos días hábiles tienen las familias para justificar."),
        },
        ["Justificativos/Familia"] = new[]
        {
            I("📝 Justificar", "Avisa por qué tu hijo/a faltó o llegó tarde."),
            S("Qué justificas", "1. Qué", "Ausencia o atraso."),
            S("Desde", "2. Fechas", "El día (o los días) que faltó."),
            S("Motivo", "3. Motivo", "Cuéntanos por qué."),
            S("Respaldo (opcional", "📎 Respaldo", "Si tienes certificado médico u otro, súbelo (opcional)."),
            S("Enviar justificativo", "✅ Enviar", "Lo revisa el colegio y te avisa."),
            S("Justificativos enviados", "🕓 Enviados", "Los que ya mandaste y si fueron aprobados."),
        },
        ["Certificados/Index"] = new[]
        {
            I("📜 Certificados", "El certificado de alumno regular, con firma, timbre y un código para verificarlo."),
            S("Curso@label", "🏫 Elige un curso", "Elige el curso y descarga el certificado de cada alumno/a.", Personal),
            S("Historial de documentos descargados", "🗂️ Historial", "Quién descargó cada certificado. Puedes anularlo si hubo un error.", Personal),
            S("Verificar un certificado", "🔎 Verificar", "Cualquier persona puede revisar que un certificado es real con su código."),
        },
        ["Certificados/Verificar"] = new[] { I("🔎 Verificar un certificado", "Escribe el código que viene en el certificado para ver si es válido.") },
        ["Documentos/Index"] = new[]
        {
            I("📄 Documentos del colegio", "Los reglamentos y protocolos del colegio. Los puede leer toda la comunidad."),
            S("Publicar un documento", "⬆️ Publicar", "Sube el reglamento de evaluación, el reglamento interno o un protocolo.", Gestion),
            S("Normativa en AUKA", "⚖️ Normativa", "Qué pide cada ley y dónde se cumple en AUKA."),
        },
        ["Documentos/Normativa"] = new[] { I("⚖️ Normativa en AUKA", "Cada ley o decreto que se aplica al colegio: qué pide y en qué parte de AUKA está.") },
        ["Documentos/Colegio"] = new[]
        {
            I("🏫 Datos para documentos", "Lo que sale en los certificados: logo, timbre, firma y datos del colegio."),
            S("Logo (PNG", "🖼️ Logo", "El logo del colegio (fondo transparente se ve mejor)."),
            S("Timbre del colegio", "🔵 Timbre", "El timbre, en PNG con fondo transparente."),
            S("Dirección@label", "📍 Contacto", "Dirección, teléfono y correo del colegio."),
            S("RBD del colegio", "🔢 RBD", "El número RBD del colegio (lo entrega el Mineduc)."),
            S("Plazo para justificar", "📝 Plazo", "Cuántos días hábiles tienen las familias para justificar."),
            S("Firma del director/a", "✍️ Firma", "La firma la sube el propio director/a."),
        },

        // ======================================================== Convivencia y ayuda
        ["Ayuda/Index"] = new[]
        {
            I("🫶 Convivencia y ayuda", "Lo que llega a convivencia: pedidos de ayuda de alumnos/as y señales de preocupación."),
            S("Pedidos de ayuda que me llegaron", "🆘 Pedidos de ayuda", "Alumnos/as que pidieron hablar contigo. Respóndelos pronto."),
            S("Señal de preocupación", "🚩 Señal de preocupación", "Si viste o escuchaste algo que te preocupa, avísalo aquí aunque no sepas el nombre."),
            S("Reportes del foro", "🚩 Reportes del foro", "Mensajes del foro que alguien reportó."),
        },
        ["Ayuda/Pedir"] = new[]
        {
            I("💙 Pedir ayuda", "Si te pasa algo, aquí puedes pedir hablar con alguien del colegio."),
            S("¿Con quién quieres hablar?", "👤 Con quién", "Elige a la persona con quien te sientes más cómodo/a."),
            S("¿Qué te pasa?", "💬 Qué te pasa", "Elige lo que más se parece. Si quieres, cuéntalo con tus palabras."),
            S("Con mi nombre", "🙈 Con o sin nombre", "Con tu nombre te pueden citar para conversar. Sin tu nombre llega solo con tu curso."),
            S("Si es urgente", "📞 Urgente", "Si estás en peligro, llama ahora: son gratuitos."),
        },
        ["Inspectoria/Atrasos"] = new[]
        {
            I("🚪 Atrasos de llegada", "Registra a los alumnos/as que llegan tarde. A la familia le llega el aviso."),
            S("Alumno/a@label", "1. Alumno/a", "Busca al alumno/a."),
            S("Hora de llegada", "2. Hora", "A qué hora llegó."),
            S("Trae justificativo", "3. Justificativo", "Marca si trae comunicación o certificado."),
            S("Registrar@button", "✅ Registrar", "Guarda el atraso."),
            S("Retiros@a", "🚸 Retiros", "Para registrar cuando retiran a un alumno/a."),
        },
        ["Inspectoria/Panel"] = new[]
        {
            I("🛡️ Tu inicio de inspectoría", "Lo del día de un vistazo: atrasos, retiros, avisos del titular y cursos que salieron."),
            S(".ip-kpis", "📊 Hoy", "Toca un número para ir al detalle."),
            S(".ip-acc", "🧭 Tu trabajo", "Atrasos, retiros, cursos, hoja de vida, convivencia, citaciones y salidas pedagógicas."),
        },
        ["Pruebas/Index"] = new[]
        {
            I("📝 Pruebas de la asignatura", "Aquí armas tus pruebas escritas, sin IA. Se imprimen con su pauta y la escala de notas."),
            S("#prNueva", "➕ Nueva prueba", "Ponle nombre y, si quieres, enlázala a una evaluación del calendario.", "Docente"),
            S("Probar@a", "🧪 Probar", "Respóndela como un alumno/a para revisar que esté bien."),
            S("Copiar@button", "📄 Copiar", "Copia la prueba a otro curso donde haces la misma asignatura.", "Docente"),
        },
        ["Pruebas/Editar"] = new[]
        {
            I("📝 Constructor de pruebas", "La prueba se arma por ítems (I, II, III…). Cada pregunta tiene su tipo y su puntaje; el total se suma solo."),
            S("#peDatos", "⚙️ Datos", "Título, fecha, duración, exigencia (60% por defecto) e instrucciones generales.", "Docente"),
            S(".pe-nueva>summary", "➕ Agregar pregunta", "Elige el tipo: alternativas, verdadero o falso, respuesta corta, desarrollo, completar, ordenar o términos pareados.", "Docente"),
            S(".pe-clave", "🔑 Respuesta correcta", "Así queda en la pauta. La dificultad que marques no se imprime."),
            S("Sacar del libro@a", "📚 Sacar del libro", "Recorta un texto o una imagen de tus PDF y pégalo como pregunta.", "Docente"),
            S("Imprimir@a", "🖨️ Imprimir", "La hoja del alumno/a con el logo del colegio, y aparte la pauta con la escala en 1 hoja."),
        },
        ["Pruebas/Probar"] = new[] { I("🧪 Probar la prueba", "Respóndela como un alumno/a y toca Corregir: ves el puntaje, la nota y dónde hay errores. No se guarda nada.") },
        ["Pruebas/Biblioteca"] = new[]
        {
            I("📚 Tu biblioteca", "Tus libros y guías en PDF, solo para ti (hasta 150 MB). Sirven para sacar textos e imágenes a tus pruebas."),
            S("#bbSubir", "⬆️ Subir un PDF", "También sirven los escaneados: el texto se lee en tu navegador, sin enviarlo a nadie."),
        },
        ["Pruebas/Libro"] = new[]
        {
            I("✂️ Sacar del libro", "Arrastra sobre la página para marcar un texto, una imagen o un ejercicio."),
            S("#lbLeer", "🔤 Leer el texto", "Toma el texto del PDF o, si es escaneado, lo lee de la imagen. Revísalo antes de pegarlo."),
            S("#lbForm", "📌 Pegar en la prueba", "Elige el ítem y el tipo de pregunta. Después la completas en el editor."),
        },
        ["Importar/Index"] = new[]
        {
            I("📦 Importar y exportar", "Trae datos desde Excel, el SIGE u otra plataforma. AUKA revisa cada fila antes de guardar."),
            S(".ix-card", "📄 Plantilla y ⬆️ Subir", "Descarga la plantilla o sube tu propio Excel: AUKA reconoce las columnas aunque tengan otro nombre."),
            S("Exportar@a", "📤 Exportar", "Descarga con tu clave y un motivo. Queda en el historial."),
        },
        ["Importar/Revisar"] = new[]
        {
            I("🔎 Vista previa", "Todavía no se guarda nada. Revisa cuántas filas están bien y cuáles tienen error."),
            S("Tus columnas → columnas de AUKA", "🔗 Columnas", "Cómo se leyó cada columna de tu archivo."),
            S("#ixImportar", "⬆️ Importar", "Se guardan solo las filas correctas. Nunca queda una fila a medias."),
        },
        ["Importar/Exportar"] = new[]
        {
            I("📤 Exportar", "Elige qué descargar, escribe para qué es y confirma con tu clave de ingreso."),
            S("#exForm", "🔐 Resguardo", "Son datos personales de menores: la descarga queda en el historial y se avisa a la dirección."),
        },
        ["Importar/Historial"] = new[] { I("🕓 Historial", "Quién importó o descargó qué, cuándo, cuántos registros y para qué.") },
        ["Importar/Faltan"] = new[] { I("⚠️ Datos por completar", "Personas a las que les falta un dato importante. Escríbelo aquí y la fila desaparece sola.") },
        ["Parvulos/Index"] = new[]
        {
            I("🧸 Educación parvularia", "Prekínder y kínder: aquí no hay notas ni repitencia. Cada curso tiene su educadora y sus técnicos."),
            S("Abrir curso@a", "📂 Cada curso", "Lista del día, observaciones para las familias, pauta de logros, informe al hogar y retiros."),
            S("Asignar equipo@summary", "👩‍🏫 Equipo", "La UTP o el administrador asigna a la educadora (queda a cargo del curso) y a sus técnicos.", "SuperAdmin,Director,UTP"),
        },
        ["Parvulos/Curso"] = new[]
        {
            I("🧸 Tu curso", "Todo lo del día en una sola pantalla. La educadora y sus técnicos ven solo su curso."),
            S("#lista", "✅ Lista del día", "Todos parten presentes: marca a quien faltó o llegó tarde y guarda. Las listas de la semana se pueden corregir."),
            S("#avisos", "📣 Avisos y material", "Avisos, material de apoyo o pedidos de materiales para todo el curso. En los pedidos ves qué familias lo enviarán y cuáles faltan."),
            S("#obs", "📝 Observaciones", "No son anotaciones: son avisos para la familia (comió poco, se cayó, logró algo). Con \"Avisar\" le llega al apoderado/a."),
            S("#pauta", "🌱 Pauta de logros", "La educadora marca cada aprendizaje: Logrado, En desarrollo o Por lograr. Con eso arma el informe al hogar."),
            S("#retiros", "🚪 Retiros", "Antes de entregar a un niño/a, revisa que quien lo retira esté en la lista (apoderado/a o autorizado/a con RUT)."),
        },
        ["Parvulos/Pauta"] = new[]
        {
            I("🌱 Pauta de logros", "Ordenada por los ámbitos de las Bases Curriculares de la Educación Parvularia. No hay notas: se describe el avance."),
            S("Guardar y seguir@button", "➡️ Siguiente niño/a", "Guarda y pasa al siguiente de la lista, para avanzar rápido con todo el curso.", "EducadoraParvulos,SuperAdmin,Director,UTP"),
        },
        ["Parvulos/Informe"] = new[]
        {
            I("📒 Informe al hogar", "Se imprime con solo el logo del colegio y, al publicarlo, el apoderado/a lo ve en AUKA."),
            S("Publicar al apoderado@button", "📤 Publicar", "Escribe el comentario y publícalo: le llega el aviso al apoderado/a.", "EducadoraParvulos,SuperAdmin,Director,UTP"),
        },
        ["Salidas/Index"] = new[]
        {
            I("🚌 Salidas pedagógicas", "Actividades fuera del colegio con la autorización de los apoderados/as en AUKA, sin papel."),
            S("Nueva salida@a", "➕ Nueva salida", "El profesor/a la arma: cursos, lugar, horario, transporte y quiénes acompañan."),
            S("Por revisar", "🔎 Por revisar", "UTP revisa y aprueba. Recién ahí les llega a los apoderados/as.", "UTP,SuperAdmin"),
            S("Próximas aprobadas", "✅ Aprobadas", "Cuántos autorizan, cuántos no y cuántos faltan por responder."),
        },
        ["Salidas/Nueva"] = new[]
        {
            I("✏️ Datos de la salida", "Completa lo que pide el protocolo. Puedes guardar un borrador y terminar después."),
            S("Qué harán los alumnos/as que no vayan", "🏫 Quienes se quedan", "Quien no tiene autorización no sale, pero tiene una actividad en el colegio."),
            S("Plazo para responder", "📆 Plazo", "Hasta ese día los apoderados/as pueden autorizar o no."),
            S("Enviar a UTP@button", "📨 Enviar a UTP", "UTP la revisa. Si pide cambios, te llega un aviso."),
        },
        ["Salidas/Ver"] = new[]
        {
            I("🚌 La salida", "Los datos, la revisión de UTP y la respuesta de cada apoderado/a."),
            S("Autorizaciones", "✅ Autorizaciones", "Quién autorizó, quién no y quién falta. Si una familia respondió en papel, sube la foto del papel firmado."),
            S("Recordar a quienes no responden@button", "🔔 Recordar", "Envía un aviso a quienes aún no responden (una vez al día)."),
            S("Imprimir@a", "🖨️ Imprimir", "El formulario con la lista de autorizaciones, como respaldo."),
        },
        ["Salidas/Familia"] = new[]
        {
            I("🚌 Salidas pedagógicas", "Cuando el curso sale del colegio, aquí ves los datos y respondes si autorizas."),
            S("Autorizo@button", "✅ Responde", "Toca Autorizo o No autorizo. Puedes cambiar tu respuesta hasta el plazo."),
        },
        ["Inspectoria/Retiros"] = new[]
        {
            I("🚸 Retiros", "Cuando un adulto retira a un alumno/a durante la jornada."),
            S("Ver quién puede retirar", "🔎 Quién puede retirar", "Revisa que la persona esté autorizada antes de entregar al alumno/a."),
            S("Retiros de hoy@div", "📋 Hoy", "Los retiros del día."),
            S("Avisos del titular", "📣 Avisos", "Si el apoderado/a titular avisó que otra persona retira hoy."),
            S("Retiros frecuentes", "🔁 Frecuentes", "Alumnos/as con 3 o más retiros en 30 días: conviene conversar con la familia."),
        },
        ["MiCurso/Index"] = new[]
        {
            I("👥 Mi curso", "Tu profesor/a jefe, tus compañeros/as y cómo va el curso."),
            S("Pedir una cita con mi profesor/a jefe", "📅 Pedir una cita", "Si necesitas conversar con tu profesor/a jefe, pide una cita."),
            S("Compañeros/as del curso", "🧑‍🤝‍🧑 Compañeros/as", "La lista de tu curso."),
        },
        ["Portafolio/Index"] = new[]
        {
            I("📁 Portafolio", "Las citas con el equipo de apoyo (psicólogo/a, orientador/a, trabajador/a social) y los acuerdos."),
            S("Pedir una cita", "📅 Pedir una cita", "Elige con quién, el día, la hora y el motivo."),
            S("Compromisos y acuerdos", "🤝 Acuerdos", "Los compromisos que se compartieron contigo."),
        },
        ["Psychosocial/Index"] = new[]
        {
            I("🧠 Panel Psicosocial", "El trabajo del equipo de apoyo: alertas, agenda, planilla y fichas."),
            S("Alertas", "🔔 Alertas", "Solicitudes, respuestas y citas sin confirmar."),
            S("Nueva nota@button,a", "📅 Agenda", "Tu calendario del mes. Agrega notas, citaciones y talleres."),
            S("Planilla Psicosocial", "📋 Planilla", "El registro del año: entrevistas, derivaciones y seguimientos."),
            S("Buscar alumno/a", "🔎 Buscar", "Busca a un alumno/a y abre su ficha."),
            S("Solicitar citación", "📅 Citación", "Pide una citación al apoderado/a."),
        },

        // ======================================================== Horarios, personal, clubes, calendario
        ["Horarios/Index"] = new[]
        {
            I("🗓️ Horarios", "Los horarios de todos los cursos. Puedes armarlos a mano o automáticamente."),
            S("Asignar profes jefe", "👩‍🏫 Profes jefe", "Elige el profesor/a jefe de cada curso.", Gestion),
            S("Completar profesores", "🧩 Completar", "Asigna qué profesor/a hace cada asignatura.", Gestion),
            S("Armar horarios automáticamente", "🪄 Automático", "AUKA arma los horarios respetando las horas de cada profesor/a.", Gestion),
            S("Educación media", "📁 Cursos", "Abre el nivel y toca un curso para ver o editar su horario."),
        },
        ["Horarios/Curso"] = new[]
        {
            I("🗓️ Horario del curso", "Las clases de la semana, bloque por bloque."),
            S("Hora@th", "📅 La semana", "Cada fila es un bloque y cada columna un día."),
            S("Imprimir", "🖨️ Imprimir", "Imprime o guarda el horario en PDF."),
        },
        ["Horarios/Profesor"] = new[]
        {
            I("🗓️ Horario de la persona", "Sus clases y su jornada en el colegio."),
            S("Jornada en el colegio", "🕘 Jornada", "A qué hora entra y sale cada día."),
            S("Estoy en el colegio", "🟢 Hoy", "Marca si está en el colegio hoy."),
            S("Imprimir", "🖨️ Imprimir", "Imprime el horario."),
        },
        ["Horarios/Profesores"] = new[]
        {
            I("👥 Horarios del personal", "Las horas de cada profesor/a y si ya confirmaron su horario."),
            S("Docentes por departamento", "📊 Por departamento", "Cuántos docentes hay en cada departamento y ciclo."),
            S("Avisos@b,h5,h6,strong", "🔔 Avisos", "Horarios por aprobar o por confirmar."),
        },
        ["Horarios/MiHorarioDocente"] = new[] { I("📅 Mi horario", "Tus clases de la semana. Si no estás de acuerdo, escribe lo que te complica y confírmalo cuando esté bien.") },
        ["Horarios/Hermanos"] = new[] { I("🗓️ Horario de tus hijos/as", "Una semana con un color por hijo/a. Puedes imprimirlo.") },
        ["Horarios/Jornada"] = new[] { I("⏰ Jornada del colegio", "Los bloques de clase, recreos y almuerzo de cada día. Se usan para todos los horarios.") },
        ["Horarios/HorarioPersonal"] = new[] { I("👨‍🏫 Horario del personal", "Asigna la jornada de cada funcionario/a.") },
        ["Personal/Index"] = new[]
        {
            I("👥 Personal del colegio", "Todo el equipo del colegio con su cargo y acceso a AUKA."),
            S("Agregar funcionario", "➕ Agregar", "Crea la cuenta de un funcionario/a nuevo/a."),
            S("Importar planilla", "📥 Importar", "Sube al personal desde Excel."),
            S("Personal Activo", "🟢 Activos e inactivos", "Cambia entre el personal activo y los ex-funcionarios/as."),
            S("Nueva clave", "🔑 Nueva clave", "Si alguien olvidó su clave, entrégale una nueva."),
            S("Dar de Baja", "🚫 Dar de baja", "Cuando alguien deja el colegio. No se borra su historial."),
        },
        ["Personal/Crear"] = new[] { I("➕ Nuevo funcionario/a", "Completa sus datos y su cargo. AUKA le crea la cuenta con una clave provisoria.") },
        ["Personal/Editar"] = new[] { I("✏️ Editar funcionario/a", "Cambia sus datos o su cargo y guarda.") },
        ["Talleres/Index"] = new[]
        {
            I("🌟 Clubes y talleres", "Los clubes del colegio fuera del horario de clases."),
            S("Crear club o taller", "➕ Crear", "Crea un club: tipo, profesor/a, horario y para quiénes es."),
            S("Interesados", "🙋 Interesados", "Alumnos/as que quieren entrar a un club."),
        },
        ["Talleres/Crear"] = new[]
        {
            I("➕ Nuevo club o taller", "En 3 pasos creas el club."),
            S("1. ¿Qué tipo de actividad es?", "1. Tipo", "Deportivo, artístico, científico… sirve para ordenar los clubes."),
            S("2. Nombre y profesor/a", "2. Nombre y profesor/a", "El profesor/a a cargo lo verá en su inicio."),
            S("3. Días, horario, lugar", "3. Horario y cupos", "Los días (fuera de clases), el lugar, los cupos y para qué cursos."),
        },
        ["Talleres/Detalle"] = new[]
        {
            I("🌟 Club", "Sus integrantes, horario y logros."),
            S("Integrantes", "🙋 Integrantes", "Quiénes están en el club."),
            S("Logros del club", "🏆 Logros", "Registra campeonatos, presentaciones y resultados."),
        },
        ["Talleres/Interesados"] = new[] { I("🙋 Interesados", "Alumnos/as que quieren entrar a un club. Márcalos como atendidos cuando los contactes.") },
        ["Calendario/Index"] = new[]
        {
            I("📅 Calendario del colegio", "Feriados, actividades, actos y fechas importantes del año."),
            S("Este mes", "📌 Este mes", "Las fechas de este mes en una lista."),
            S("Agregar una fecha", "➕ Agregar", "Agrega una actividad. Puedes dejarla solo para el personal.", Gestion),
            S("Región y aniversario", "⚙️ Región y aniversario", "Tu región (para sus feriados) y la fecha de fundación del colegio.", Gestion),
        },
        // ======================================================== Ley Karin, Escuelas Protegidas y registros oficiales
        ["Karin/Index"] = new[]
        {
            I("🛡️ Ley Karin", "Para denunciar acoso laboral, acoso sexual o violencia en el trabajo, también si viene de un apoderado/a o de un alumno/a. Todo con reserva."),
            S("Hacer una denuncia", "➕ Denunciar", "Cuenta lo que pasó. La ven solo el encargado/a Ley Karin y el director/a, nunca la persona denunciada."),
            S("Protocolo del colegio", "📄 Protocolo", "El protocolo de prevención del colegio. Lo sube la dirección en Documentos."),
            S("Encargado/a Ley Karin@label", "👤 Encargado/a", "La dirección nombra a quien recibe e investiga las denuncias.", "SuperAdmin,Director"),
            S("Denuncias recibidas", "📥 Recibidas", "Cada denuncia con su próximo plazo. En rojo, lo vencido.", "SuperAdmin,Director,UTP,Inspector,Orientadora,Psicologo,TrabajadorSocial,Psicopedagogo,Docente"),
            S("Mis denuncias", "📋 Mis denuncias", "Aquí sigues tus denuncias: en qué etapa van y las medidas adoptadas."),
        },
        ["Karin/Nueva"] = new[] { I("➕ Denuncia Ley Karin", "Completa los 3 pasos: quién denuncia, contra quién y qué pasó. Mientras más detalle, mejor. Desde ese momento corren los plazos.") },
        ["Karin/Ver"] = new[]
        {
            I("⚖️ Denuncia", "Todo el proceso en una página: plazos, medidas, investigación y resultado."),
            S("Plazos@h5", "⏳ Plazos", "Cada etapa con su fecha límite. AUKA avisa cuando vence hoy o mañana."),
            S("1. Medidas de resguardo", "🛡️ Medidas", "Protegen a quien denuncia desde el primer momento (separar espacios, cambiar jornada, atención psicológica)."),
            S("2. ¿Quién investiga?", "🔎 Quién investiga", "El colegio investiga (avisando a la DT) o deriva la denuncia a la Dirección del Trabajo. Haz el trámite en el portal de la DT y anota la fecha."),
            S("Bitácora reservada", "🗒️ Bitácora", "Cada paso queda por escrito con fecha y autor/a."),
            S("Imprimir acta", "🖨️ Acta", "Imprime el acta con el logo del colegio para las firmas."),
        },
        ["Revision/Index"] = new[]
        {
            I("🎒 Revisión de mochilas", "Ley Escuelas Protegidas: solo si el reglamento interno lo incorpora, con personal autorizado y capacitado, y nunca en parvularia."),
            S("Estado@h5", "⚙️ Estado", "Muestra si el colegio puede revisar. La dirección la activa con la fecha del reglamento interno."),
            S("Personal autorizado y capacitado", "👥 Autorizados", "Quién puede revisar. Sin la fecha de capacitación no puede registrar."),
            S("Registrar revisión general", "📋 General", "Revisión preventiva de cursos completos con un criterio fijado antes."),
            S("Revisión excepcional", "🔎 Excepcional", "Un alumno/a, con motivos fundados, 2 adultos (uno de convivencia) y lugar privado."),
            S("Reporte semestral", "📊 Reporte", "Lo que el colegio informa cada semestre a la Seremi."),
        },
        ["Revision/General"] = new[] { I("📋 Revisión general", "Marca los cursos, escribe el criterio (por ejemplo: todos al ingreso) y quiénes revisaron. Si hubo hallazgos, indica cuántos de cada tipo.") },
        ["Revision/Nueva"] = new[] { I("🔎 Revisión excepcional", "Elige al alumno/a, los 2 adultos y el lugar privado, y escribe los motivos. Al iniciar queda la hora de inicio. Nunca se revisa el cuerpo ni la ropa.") },
        ["Revision/Ver"] = new[]
        {
            I("🎒 Acta de revisión", "El registro de la revisión: quiénes estuvieron, a qué hora, por qué y qué pasó."),
            S("Resultado y término", "✅ Resultado", "Elige qué pasó: sin hallazgos, con hallazgo (aviso al apoderado/a y denuncia), o negativa (caminos a, b o c)."),
            S("Entregar copia al alumno/a y a su apoderado/a", "📨 Copia", "La familia la ve en AUKA con el canal para reclamar."),
            S("Imprimir", "🖨️ Imprimir", "Imprime el acta para las firmas."),
        },
        ["Revision/Reporte"] = new[] { I("📊 Reporte semestral", "Cantidad de revisiones generales y excepcionales, y lo que se encontró tal como lo escribió el personal. Descárgalo para enviarlo a la Seremi.") },
        ["Registros/Matricula"] = new[]
        {
            I("📒 Registro general de matrícula", "El registro oficial que pide la Superintendencia: uno solo para el colegio, separado por nivel, correlativo y cronológico."),
            S("Descargar@a", "📤 Descargar", "Para entregarlo en una fiscalización."),
            S("Ausencias continuas@a", "🕒 Ausencias", "Alumnos/as que llevan muchos días seguidos sin venir (Res. Ex. 432)."),
            S("Trazabilidad@a", "🕓 Trazabilidad", "Quién cambió qué y cuándo en los registros."),
            S("#rmBusca", "🔎 Buscar", "Escribe un nombre, RUN o curso (por ejemplo «3° Medio C»): se abren solo los cursos donde está."),
            S(".rm-curso>summary", "📂 Cada curso", "Toca un curso para abrirlo. Dentro, ✏️ completa los datos que faltan y 📤 registra una baja."),
        },
        ["Registros/Antecedentes"] = Libro.Concat(new[] { I("📋 Antecedentes generales", "Los datos de cada alumno/a del curso, iguales al registro de matrícula, como pide la circular para el libro de clases.") }).ToArray(),
        ["Registros/Mensual"] = Libro.Concat(new[] { I("📅 Control mensual de asistencia", "La asistencia de cada día del mes: · presente, x ausente. Cuenta la segunda hora de clases, como pide la circular. Abajo, los totales por día.") }).ToArray(),
        ["Registros/Editar"] = new[] { I("✏️ Datos del registro de matrícula", "Completa o corrige los datos. Escribe el motivo: cada cambio queda registrado con tu nombre.") },
        ["Registros/Baja"] = new[] { I("📤 Baja de matrícula", "Registra la fecha, el tipo y el motivo, y adjunta la declaración jurada simple del apoderado/a. Después entrega el certificado de baja y los documentos originales, sin cobrar nada.") },
        ["Registros/Ausencias"] = new[] { I("🕒 Ausencias continuas", "Con más de 20 días hábiles de ausencia sin justificar empieza el seguimiento: llamada, correo o carta certificada y visita domiciliaria. Inicia el seguimiento de cada alumno/a.") },
        ["Registros/Seguimiento"] = new[]
        {
            I("🕒 Seguimiento", "Los pasos que pide la Res. Ex. 432, con sus fechas."),
            S("Gestiones@h5", "📞 Gestiones", "Registra cada llamada, correo, carta o visita, con el dato de contacto usado."),
            S("Resultado@h5", "✅ Resultado", "Si vuelve, se cierra. Si la familia no justifica, protocolo y denuncia a Tribunales de Familia (sin baja). Si es inubicable, informe ratificado por la dirección."),
        },
        ["Registros/Cambios"] = new[] { I("🕓 Trazabilidad", "Cada creación, cambio o eliminación en los registros oficiales, con quién lo hizo y cuándo. Filtra por tipo de registro.") },
        ["Busqueda/Index"] = new[] { I("🔍 Resultados de búsqueda", "Lo que AUKA encontró con lo que escribiste. Toca un resultado para abrirlo.") },
        ["Account/CambiarPassword"] = new[] { I("🔑 Cambiar contraseña", "Escribe tu contraseña actual y la nueva dos veces. Usa una que no uses en otra parte.") },
        ["Administracion/Index"] = new[] { I("🏫 Primeros pasos", "Sigue los pasos para dejar listo el colegio: agrega a tu equipo y revisa la privacidad.") },
        ["Administracion/Cursos"] = new[] { I("🏫 Cursos", "Los cursos del colegio.") },
        ["Administracion/Alumnos"] = new[] { I("🎒 Alumnos/as", "Los alumnos/as del colegio.") },
    };

    /// <summary>Clave de la pantalla a partir de la ruta de la vista: "/Views/Utp/Index.cshtml" → "Utp/Index".</summary>
    public static string? Clave(string? rutaVista)
    {
        if (string.IsNullOrEmpty(rutaVista)) return null;
        var p = rutaVista.Replace('\\', '/');
        var i = p.IndexOf("/Views/", StringComparison.OrdinalIgnoreCase);
        if (i >= 0) p = p[(i + 7)..];
        if (p.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)) p = p[..^7];
        return p.Trim('/');
    }

    /// <summary>Los pasos de esa pantalla que le tocan a esta persona según su rol (vacío si no hay guía).</summary>
    public static List<Paso> Para(string? clave, ClaimsPrincipal user)
    {
        if (clave == null || !Catalogo.TryGetValue(clave, out var pasos)) return new();
        var lista = pasos.Where(p => p.Roles == null || p.Roles.Split(',').Any(user.IsInRole)).ToList();
        // Presentación primero
        return lista.Where(p => p.Sel == "").Take(1).Concat(lista.Where(p => p.Sel != "")).ToList();
    }
}
