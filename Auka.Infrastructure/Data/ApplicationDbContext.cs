using Auka.Application.Entities;
using Auka.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Auka.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    private readonly ITenantProvider _tenantProvider;

    // El colegio de la sesión llega por inyección de dependencias (ver HttpTenantProvider)
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantProvider tenantProvider)
        : base(options)
    {
        _tenantProvider = tenantProvider;
    }

    /// <summary>
    /// Colegio (tenant) de la sesión actual. EF Core lo lee en cada consulta, por eso el
    /// filtro global cambia de colegio sin recrear el modelo. 0 = sin sesión.
    /// </summary>
    public int CurrentTenantId => _tenantProvider.TenantId;

    // -----------------------------------------------------------------
    // Colecciones DbSet del Dominio Auka
    // -----------------------------------------------------------------
    public DbSet<Colegio> Colegios { get; set; } = null!;
    public DbSet<Usuario> Usuarios { get; set; } = null!;
    public DbSet<Apoderado> Apoderados { get; set; } = null!;
    public DbSet<Estudiante> Estudiantes { get; set; } = null!;
    public DbSet<EstudianteApoderado> EstudiantesApoderados { get; set; } = null!;
    public DbSet<Curso> Cursos { get; set; } = null!;
    public DbSet<Asignatura> Asignaturas { get; set; } = null!;
    public DbSet<Evaluacion> Evaluaciones { get; set; } = null!;
    public DbSet<Calificacion> Calificaciones { get; set; } = null!;
    public DbSet<Taller> Talleres { get; set; } = null!;
    public DbSet<InscripcionTaller> InscripcionesTaller { get; set; } = null!;
    public DbSet<SesionTaller> SesionesTaller { get; set; } = null!;
    public DbSet<InteresTaller> InteresesTaller { get; set; } = null!;
    public DbSet<SalidaTaller> SalidasTaller { get; set; } = null!;
    public DbSet<LogroTaller> LogrosTaller { get; set; } = null!;
    public DbSet<SolicitudClub> SolicitudesClub { get; set; } = null!;
    public DbSet<MatriculaAnual> MatriculasAnuales { get; set; } = null!;
    public DbSet<BloqueJornada> BloquesJornada { get; set; } = null!;
    public DbSet<ClaseHorario> ClasesHorario { get; set; } = null!;
    public DbSet<SolicitudCambioHorario> SolicitudesCambioHorario { get; set; } = null!;
    public DbSet<BloqueHorario> BloquesHorarios { get; set; } = null!;
    public DbSet<Anotacion> Anotaciones { get; set; } = null!;
    public DbSet<AnotacionEliminada> AnotacionesEliminadas { get; set; } = null!;
    public DbSet<BitacoraPsicosocial> BitacorasPsicosociales { get; set; } = null!;
    public DbSet<Asistencia> Asistencias { get; set; } = null!;
    public DbSet<AtrasoLlegada> AtrasosLlegada { get; set; } = null!;
    public DbSet<AutorizadoRetiro> AutorizadosRetiro { get; set; } = null!;
    public DbSet<SesionClase> SesionesClase { get; set; } = null!;
    public DbSet<ReemplazoClase> ReemplazosClase { get; set; } = null!;
    public DbSet<EventoCalendario> EventosCalendario { get; set; } = null!;
    public DbSet<AccesoExpediente> AccesosExpediente { get; set; } = null!;
    public DbSet<SetBeneficio> SetsBeneficio { get; set; } = null!;
    public DbSet<ArticuloInventario> ArticulosInventario { get; set; } = null!;
    public DbSet<MovimientoInventario> MovimientosInventario { get; set; } = null!;
    public DbSet<Citacion> Citaciones { get; set; } = null!;
    public DbSet<RegistroPsicosocial> RegistrosPsicosociales { get; set; } = null!;
    public DbSet<HistorialColegio> HistorialColegios { get; set; } = null!;
    public DbSet<MensajePlataforma> MensajesPlataforma { get; set; } = null!;
    public DbSet<Notificacion> Notificaciones { get; set; } = null!;
    public DbSet<TokenRecuperacion> TokensRecuperacion { get; set; } = null!;
    public DbSet<RegistroTarea> RegistrosTarea { get; set; } = null!;
    public DbSet<CalendarioRegional> CalendariosRegionales { get; set; } = null!;
    public DbSet<FechaColegio> FechasColegio { get; set; } = null!;
    public DbSet<RegistroHorario> RegistrosHorario { get; set; } = null!;
    public DbSet<ConfigPlataforma> ConfigPlataforma { get; set; } = null!;
    public DbSet<ReglasPromocion> ReglasPromocion { get; set; } = null!;
    public DbSet<SituacionFinal> SituacionesFinales { get; set; } = null!;
    public DbSet<CierrePeriodo> CierresPeriodo { get; set; } = null!;
    public DbSet<CambioNota> CambiosNota { get; set; } = null!;
    public DbSet<AccesoFicha> AccesosFicha { get; set; } = null!;
    public DbSet<SolicitudMejoraNota> SolicitudesMejoraNota { get; set; } = null!;
    public DbSet<RegistroLeccionario> RegistrosLeccionario { get; set; } = null!;
    public DbSet<UnidadAula> UnidadesAula { get; set; } = null!;
    public DbSet<RecursoAula> RecursosAula { get; set; } = null!;
    public DbSet<EntregaTarea> EntregasTarea { get; set; } = null!;
    public DbSet<ConsultaAula> ConsultasAula { get; set; } = null!;
    public DbSet<DocumentoColegio> DocumentosColegio { get; set; } = null!;
    public DbSet<CambioEvaluacion> CambiosEvaluacion { get; set; } = null!;
    public DbSet<DocumentoEmitido> DocumentosEmitidos { get; set; } = null!;
    public DbSet<Justificativo> Justificativos { get; set; } = null!;
    public DbSet<ReunionApoderados> ReunionesApoderados { get; set; } = null!;
    public DbSet<AsistenciaReunion> AsistenciasReunion { get; set; } = null!;
    public DbSet<ForoTema> ForoTemas { get; set; } = null!;
    public DbSet<ForoMensaje> ForoMensajes { get; set; } = null!;
    public DbSet<ForoReporte> ForoReportes { get; set; } = null!;
    public DbSet<DenunciaKarin> DenunciasKarin { get; set; } = null!;
    public DbSet<DenunciaKarinNota> DenunciasKarinNotas { get; set; } = null!;
    public DbSet<DenunciaKarinArchivo> DenunciasKarinArchivos { get; set; } = null!;
    public DbSet<AutorizadoRevision> AutorizadosRevision { get; set; } = null!;
    public DbSet<RevisionGeneral> RevisionesGenerales { get; set; } = null!;
    public DbSet<RevisionExcepcional> RevisionesExcepcionales { get; set; } = null!;
    public DbSet<HallazgoRevision> HallazgosRevision { get; set; } = null!;
    public DbSet<RegistroCambio> RegistrosCambio { get; set; } = null!;
    public DbSet<SalidaCurso> SalidasCurso { get; set; } = null!;
    public DbSet<SalidaPedagogica> SalidasPedagogicas { get; set; } = null!;
    public DbSet<SalidaPedagogicaCurso> SalidasPedagogicasCursos { get; set; } = null!;
    public DbSet<AutorizacionSalida> AutorizacionesSalida { get; set; } = null!;
    public DbSet<SolicitudCitacion> SolicitudesCitacion { get; set; } = null!;
    public DbSet<PruebaEscrita> PruebasEscritas { get; set; } = null!;
    public DbSet<ItemPrueba> ItemsPrueba { get; set; } = null!;
    public DbSet<PreguntaPrueba> PreguntasPrueba { get; set; } = null!;
    public DbSet<LibroDocente> LibrosDocente { get; set; } = null!;
    public DbSet<MovimientoDatos> MovimientosDatos { get; set; } = null!;
    public DbSet<CursoPersonal> CursosPersonal { get; set; } = null!;
    public DbSet<ObservacionParvulo> ObservacionesParvulo { get; set; } = null!;
    public DbSet<LogroParvulo> LogrosParvulo { get; set; } = null!;
    public DbSet<InformeParvulo> InformesParvulo { get; set; } = null!;
    public DbSet<AvisoParvulo> AvisosParvulo { get; set; } = null!;
    public DbSet<RespuestaAvisoParvulo> RespuestasAvisoParvulo { get; set; } = null!;
    public DbSet<SeguimientoAusencia> SeguimientosAusencia { get; set; } = null!;
    public DbSet<GestionAusencia> GestionesAusencia { get; set; } = null!;
    public DbSet<ApoyoRegistrado> ApoyosRegistrados { get; set; } = null!;
    public DbSet<SolicitudAyuda> SolicitudesAyuda { get; set; } = null!;
    public DbSet<SenalPreocupacion> SenalesPreocupacion { get; set; } = null!;
    public DbSet<AvisoRetiro> AvisosRetiro { get; set; } = null!;
    public DbSet<RetiroEstudiante> RetirosEstudiante { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Mapeo explícito de tablas en PostgreSQL
        modelBuilder.Entity<Colegio>().ToTable("Colegios");
        modelBuilder.Entity<HistorialColegio>().ToTable("HistorialColegios");
        modelBuilder.Entity<MensajePlataforma>().ToTable("MensajesPlataforma");
        modelBuilder.Entity<TokenRecuperacion>().ToTable("TokensRecuperacion");
        modelBuilder.Entity<TokenRecuperacion>().HasIndex(t => t.TokenHash);
        modelBuilder.Entity<RegistroTarea>().ToTable("RegistrosTarea");
        modelBuilder.Entity<RegistroTarea>().HasIndex(r => r.Clave).IsUnique();
        modelBuilder.Entity<Usuario>().ToTable("Usuarios");
        modelBuilder.Entity<Usuario>().Property(x => x.FirmaRuta).HasMaxLength(300);
        modelBuilder.Entity<Apoderado>().ToTable("Apoderados");
        modelBuilder.Entity<Estudiante>().ToTable("Estudiantes");
        modelBuilder.Entity<Curso>().ToTable("Cursos");
        modelBuilder.Entity<Asignatura>().ToTable("Asignaturas");
        modelBuilder.Entity<Evaluacion>().ToTable("Evaluaciones");
        modelBuilder.Entity<Calificacion>().ToTable("Calificaciones");
        modelBuilder.Entity<Taller>().ToTable("Talleres");
        modelBuilder.Entity<BloqueJornada>(e =>
        {
            e.ToTable("BloquesJornada");
            e.HasIndex(b => new { b.ColegioId, b.Orden }).IsUnique();
        });
        modelBuilder.Entity<SolicitudCambioHorario>(e =>
        {
            e.ToTable("SolicitudesCambioHorario");
            e.HasIndex(s => new { s.ColegioId, s.Estado });
            e.HasIndex(s => s.ProfesorConsultadoId);
        });
        modelBuilder.Entity<ClaseHorario>(e =>
        {
            e.ToTable("ClasesHorario");
            e.HasIndex(c => new { c.CursoId, c.Dia, c.BloqueJornadaId }).IsUnique();
            e.HasIndex(c => new { c.ProfesorId, c.Dia, c.BloqueJornadaId });
            e.HasOne(c => c.Curso).WithMany().HasForeignKey(c => c.CursoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Bloque).WithMany().HasForeignKey(c => c.BloqueJornadaId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Profesor).WithMany().HasForeignKey(c => c.ProfesorId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<MatriculaAnual>(e =>
        {
            e.ToTable("MatriculasAnuales");
            e.HasIndex(m => new { m.EstudianteId, m.Anio }).IsUnique();
            e.HasIndex(m => m.CursoId);
            e.HasOne(m => m.Estudiante).WithMany().HasForeignKey(m => m.EstudianteId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.Curso).WithMany().HasForeignKey(m => m.CursoId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<InteresTaller>(e =>
        {
            e.ToTable("InteresesTaller");
            e.HasIndex(x => new { x.ColegioId, x.Atendido });
            e.HasOne(x => x.Estudiante).WithMany().HasForeignKey(x => x.EstudianteId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<SalidaTaller>(e => { e.ToTable("SalidasTaller"); e.HasIndex(x => new { x.EstudianteId, x.AvisadoMejora }); });
        modelBuilder.Entity<LogroTaller>(e => { e.ToTable("LogrosTaller"); e.HasIndex(x => x.TallerId); });
        modelBuilder.Entity<SolicitudClub>(e => { e.ToTable("SolicitudesClub"); e.HasIndex(x => x.TallerId); e.HasIndex(x => new { x.ColegioId, x.Estado }); });
        modelBuilder.Entity<SesionTaller>(e =>
        {
            e.ToTable("SesionesTaller");
            e.HasIndex(s => new { s.ColegioId, s.Dia });
            e.HasOne(s => s.Taller).WithMany(t => t.Sesiones).HasForeignKey(s => s.TallerId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<InscripcionTaller>(e =>
        {
            e.ToTable("InscripcionesTaller");
            e.HasIndex(i => new { i.TallerId, i.EstudianteId }).IsUnique();
            e.HasOne(i => i.Taller).WithMany(t => t.Inscripciones).HasForeignKey(i => i.TallerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Estudiante).WithMany().HasForeignKey(i => i.EstudianteId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<BloqueHorario>().ToTable("BloquesHorarios");
        modelBuilder.Entity<Anotacion>().ToTable("Anotaciones");
        modelBuilder.Entity<AnotacionEliminada>().ToTable("AnotacionesEliminadas");
        modelBuilder.Entity<BitacoraPsicosocial>().ToTable("BitacorasPsicosociales");
        modelBuilder.Entity<SesionClase>(e => { e.ToTable("SesionesClase"); e.HasIndex(x => new { x.ColegioId, x.Fecha }); e.HasIndex(x => new { x.CursoId, x.BloqueJornadaId, x.Fecha }); });
        modelBuilder.Entity<ReemplazoClase>(e => { e.ToTable("ReemplazosClase"); e.HasIndex(x => new { x.CursoId, x.BloqueJornadaId, x.Fecha }); e.HasIndex(x => new { x.ProfesorId, x.Fecha }); });
        modelBuilder.Entity<AtrasoLlegada>(e =>
        {
            e.ToTable("AtrasosLlegada");
            e.HasIndex(a => new { a.ColegioId, a.Fecha });
            e.HasOne(a => a.Estudiante).WithMany().HasForeignKey(a => a.EstudianteId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<CalendarioRegional>(e =>
        {
            e.ToTable("CalendariosRegionales");
            e.HasIndex(x => new { x.Region, x.Anio }).IsUnique();
            e.Property(x => x.Region).HasMaxLength(60);
            e.Property(x => x.PdfArchivo).HasMaxLength(200);
        });
        modelBuilder.Entity<ConfigPlataforma>().ToTable("ConfigPlataforma");
        modelBuilder.Entity<ReglasPromocion>(e =>
        {
            e.ToTable("ReglasPromocion");
            e.HasIndex(x => x.ColegioId).IsUnique();
            e.Property(x => x.NotaMinima).HasPrecision(3, 1);
            e.Property(x => x.PromedioUnaReprobada).HasPrecision(3, 1);
            e.Property(x => x.PromedioDosReprobadas).HasPrecision(3, 1);
            e.Property(x => x.AsistenciaMinima).HasPrecision(5, 1);
            e.Property(x => x.NoInciden).HasMaxLength(300);
            e.Property(x => x.Regimen).HasMaxLength(20).HasDefaultValue("Semestral");
            e.Property(x => x.AvisoFamilia).HasMaxLength(20).HasDefaultValue("Cierre");
        });
        modelBuilder.Entity<AccesoFicha>(e => { e.ToTable("AccesosFicha"); e.HasIndex(x => new { x.EstudianteId, x.FechaUtc }); });
        modelBuilder.Entity<CambioNota>(e => { e.ToTable("CambiosNota"); e.HasIndex(x => new { x.CursoId, x.FechaUtc }); e.Property(x => x.Asignatura).HasMaxLength(120); e.Property(x => x.Motivo).HasMaxLength(500); });
        modelBuilder.Entity<ApoyoRegistrado>(e => { e.ToTable("ApoyosRegistrados"); e.HasIndex(x => x.EstudianteId); e.Property(x => x.Senal).HasMaxLength(20); e.Property(x => x.Detalle).HasMaxLength(500); });
        modelBuilder.Entity<SolicitudAyuda>(e => { e.ToTable("SolicitudesAyuda"); e.HasIndex(x => new { x.DestinatarioId, x.Estado }); e.Property(x => x.Motivo).HasMaxLength(40); e.Property(x => x.Mensaje).HasMaxLength(2000); e.Property(x => x.LugarCita).HasMaxLength(120); e.Property(x => x.MotivoDerivacion).HasMaxLength(500); });
        modelBuilder.Entity<SenalPreocupacion>(e => { e.ToTable("SenalesPreocupacion"); e.HasIndex(x => new { x.ColegioId, x.Atendida }); e.Property(x => x.NombreMencionado).HasMaxLength(160); e.Property(x => x.Lugar).HasMaxLength(160); e.Property(x => x.Detalle).HasMaxLength(2000); });
        modelBuilder.Entity<AvisoRetiro>(e => { e.ToTable("AvisosRetiro"); e.HasIndex(x => new { x.EstudianteId, x.Fecha }); e.Property(x => x.Nombre).HasMaxLength(120); e.Property(x => x.Rut).HasMaxLength(15); e.Property(x => x.Parentesco).HasMaxLength(60); e.Property(x => x.Motivo).HasMaxLength(300); });
        modelBuilder.Entity<RetiroEstudiante>(e => { e.ToTable("RetirosEstudiante"); e.HasIndex(x => new { x.ColegioId, x.FechaUtc }); e.HasIndex(x => x.EstudianteId); e.Property(x => x.RetiradoPor).HasMaxLength(120); e.Property(x => x.Rut).HasMaxLength(15); e.Property(x => x.Calidad).HasMaxLength(30); e.Property(x => x.Motivo).HasMaxLength(30); e.Property(x => x.Detalle).HasMaxLength(300); });
        modelBuilder.Entity<Colegio>().Property(c => c.PermiteAvisoRetiroTercero).HasDefaultValue(true);
        modelBuilder.Entity<CierrePeriodo>(e =>
        {
            e.ToTable("CierresPeriodo");
            e.HasIndex(x => new { x.CursoId, x.Anio, x.Periodo }).IsUnique();
        });
        modelBuilder.Entity<SituacionFinal>(e =>
        {
            e.ToTable("SituacionesFinales");
            e.HasIndex(x => new { x.EstudianteId, x.Anio }).IsUnique();
            e.HasIndex(x => new { x.CursoId, x.Anio });
            e.HasOne(x => x.Estudiante).WithMany().HasForeignKey(x => x.EstudianteId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Asistencia).HasPrecision(5, 1);
            e.Property(x => x.PromedioGeneral).HasPrecision(3, 1);
            e.Property(x => x.Reprobadas).HasMaxLength(300);
            e.Property(x => x.OficioProvincial).HasMaxLength(80);
        });
        modelBuilder.Entity<Colegio>().Property(c => c.DiasAniversario).HasDefaultValue(7);
        modelBuilder.Entity<FechaColegio>(e =>
        {
            e.ToTable("FechasColegio");
            e.HasIndex(x => new { x.ColegioId, x.Fecha });
            e.Property(x => x.Titulo).HasMaxLength(120);
            e.Property(x => x.Tipo).HasMaxLength(30);
        });
        modelBuilder.Entity<RegistroHorario>(e =>
        {
            e.ToTable("RegistrosHorario");
            e.HasIndex(x => new { x.UsuarioId, x.FechaUtc });
            e.Property(x => x.Accion).HasMaxLength(60);
            e.Property(x => x.Comentario).HasMaxLength(500);
        });
        modelBuilder.Entity<AutorizadoRetiro>(e =>
        {
            e.ToTable("AutorizadosRetiro");
            e.HasIndex(x => new { x.EstudianteId, x.Activo });
            e.HasOne(x => x.Estudiante).WithMany().HasForeignKey(x => x.EstudianteId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Asistencia>(e =>
        {
            e.ToTable("Asistencias");
            e.HasIndex(a => new { a.CursoId, a.Fecha });
        });
        modelBuilder.Entity<EventoCalendario>().ToTable("EventosCalendario");
        modelBuilder.Entity<AccesoExpediente>().ToTable("AccesosExpediente");
        modelBuilder.Entity<SetBeneficio>().ToTable("SetsBeneficio");
        modelBuilder.Entity<ArticuloInventario>().ToTable("ArticulosInventario");
        modelBuilder.Entity<MovimientoInventario>().ToTable("MovimientosInventario");
        modelBuilder.Entity<Citacion>().ToTable("Citaciones");
        modelBuilder.Entity<Citacion>(e => { e.Property(c => c.Origen).HasMaxLength(20).HasDefaultValue("Psicosocial"); e.Property(c => c.Lugar).HasMaxLength(120); });
        modelBuilder.Entity<SolicitudMejoraNota>(e =>
        {
            e.ToTable("SolicitudesMejoraNota");
            e.HasIndex(x => new { x.ColegioId, x.Estado });
            e.HasIndex(x => x.CalificacionId);
            e.Property(x => x.NotaAnterior).HasPrecision(3, 1);
            e.Property(x => x.NotaNueva).HasPrecision(3, 1);
            e.Property(x => x.Asignatura).HasMaxLength(120);
            e.Property(x => x.Evaluacion).HasMaxLength(120);
            e.Property(x => x.Trabajo).HasMaxLength(500);
            e.Property(x => x.MotivoRechazo).HasMaxLength(500);
        });
        modelBuilder.Entity<RegistroLeccionario>(e =>
        {
            e.ToTable("RegistrosLeccionario");
            e.HasIndex(x => new { x.CursoId, x.BloqueJornadaId, x.Fecha }).IsUnique();
            e.HasIndex(x => new { x.CursoId, x.Fecha });
            e.Property(x => x.Asignatura).HasMaxLength(120);
            e.Property(x => x.Contenido).HasMaxLength(1000);
            e.Property(x => x.Actividad).HasMaxLength(1000);
        });
        modelBuilder.Entity<UnidadAula>(e =>
        {
            e.ToTable("UnidadesAula");
            e.HasIndex(x => new { x.CursoId, x.AsignaturaId });
            e.Property(x => x.Titulo).HasMaxLength(120);
            e.Property(x => x.Descripcion).HasMaxLength(1000);
            e.Property(x => x.Visibilidad).HasMaxLength(12);
        });
        modelBuilder.Entity<RecursoAula>(e =>
        {
            e.ToTable("RecursosAula");
            e.HasIndex(x => x.UnidadId);
            e.HasIndex(x => new { x.CursoId, x.Tipo, x.FechaLimiteUtc });
            e.Property(x => x.Tipo).HasMaxLength(10);
            e.Property(x => x.Titulo).HasMaxLength(120);
            e.Property(x => x.Descripcion).HasMaxLength(2000);
            e.Property(x => x.Url).HasMaxLength(500);
            e.Property(x => x.ArchivoRuta).HasMaxLength(300);
            e.Property(x => x.ArchivoNombre).HasMaxLength(200);
            e.Property(x => x.Visibilidad).HasMaxLength(12);
        });
        modelBuilder.Entity<EntregaTarea>(e =>
        {
            e.ToTable("EntregasTarea");
            e.HasIndex(x => new { x.RecursoId, x.EstudianteId }).IsUnique();
            e.HasIndex(x => x.EstudianteId);
            e.Property(x => x.Texto).HasMaxLength(4000);
            e.Property(x => x.ArchivoRuta).HasMaxLength(300);
            e.Property(x => x.ArchivoNombre).HasMaxLength(200);
            e.Property(x => x.Comentario).HasMaxLength(1000);
        });
        modelBuilder.Entity<ConsultaAula>(e =>
        {
            e.ToTable("ConsultasAula");
            e.HasIndex(x => new { x.CursoId, x.AsignaturaId });
            e.HasIndex(x => x.EstudianteId);
            e.Property(x => x.Pregunta).HasMaxLength(1000);
            e.Property(x => x.Respuesta).HasMaxLength(2000);
        });
        modelBuilder.Entity<DocumentoColegio>(e =>
        {
            e.ToTable("DocumentosColegio");
            e.HasIndex(x => x.ColegioId);
            e.Property(x => x.Titulo).HasMaxLength(120);
            e.Property(x => x.Tipo).HasMaxLength(40);
            e.Property(x => x.ArchivoRuta).HasMaxLength(300);
            e.Property(x => x.ArchivoNombre).HasMaxLength(200);
        });
        modelBuilder.Entity<CambioEvaluacion>(e =>
        {
            e.ToTable("CambiosEvaluacion");
            e.HasIndex(x => x.EvaluacionId);
            e.Property(x => x.Motivo).HasMaxLength(300);
            e.Property(x => x.PonderacionAnterior).HasPrecision(6, 2);
            e.Property(x => x.PonderacionNueva).HasPrecision(6, 2);
        });
        modelBuilder.Entity<Evaluacion>(e => e.Property(x => x.Criterios).HasMaxLength(2000));
        modelBuilder.Entity<Colegio>(e =>
        {
            e.Property(x => x.MaxPruebasDia).HasDefaultValue(2); e.Property(x => x.MaxTareasSemana).HasDefaultValue(3);
            e.Property(x => x.LogoRuta).HasMaxLength(300); e.Property(x => x.Rbd).HasMaxLength(20); e.Property(x => x.TimbreRuta).HasMaxLength(300);
            e.Property(x => x.DiasJustificativo).HasDefaultValue(5);
            e.Property(x => x.CorreoContacto).HasMaxLength(120); e.Property(x => x.PalabrasFiltro).HasMaxLength(2000);
        });
        modelBuilder.Entity<DocumentoEmitido>(e =>
        {
            e.ToTable("DocumentosEmitidos");
            e.HasIndex(x => x.Codigo).IsUnique();
            e.HasIndex(x => x.EstudianteId);
            e.Property(x => x.Tipo).HasMaxLength(60);
            e.Property(x => x.Codigo).HasMaxLength(20);
            e.Property(x => x.NombreAlumno).HasMaxLength(160);
            e.Property(x => x.RutAlumno).HasMaxLength(20);
            e.Property(x => x.Curso).HasMaxLength(80);
        });
        modelBuilder.Entity<ReunionApoderados>(e =>
        {
            e.ToTable("ReunionesApoderados");
            e.HasIndex(x => new { x.CursoId, x.FechaHoraUtc });
            e.Property(x => x.Titulo).HasMaxLength(120); e.Property(x => x.Lugar).HasMaxLength(120);
            e.Property(x => x.EnlaceEnLinea).HasMaxLength(300); e.Property(x => x.Temas).HasMaxLength(2000); e.Property(x => x.Acta).HasMaxLength(6000);
        });
        modelBuilder.Entity<AsistenciaReunion>(e =>
        {
            e.ToTable("AsistenciasReunion");
            e.HasIndex(x => new { x.ReunionId, x.EstudianteId }).IsUnique();
            e.Property(x => x.Respuesta).HasMaxLength(12); e.Property(x => x.Motivo).HasMaxLength(300); e.Property(x => x.Quien).HasMaxLength(20);
        });
        modelBuilder.Entity<ForoTema>(e =>
        {
            e.ToTable("ForoTemas");
            e.HasIndex(x => new { x.CursoId, x.AsignaturaId, x.UltimaActividadUtc });
            e.Property(x => x.Titulo).HasMaxLength(120); e.Property(x => x.Texto).HasMaxLength(2000);
        });
        modelBuilder.Entity<ForoMensaje>(e =>
        {
            e.ToTable("ForoMensajes");
            e.HasIndex(x => new { x.TemaId, x.CreadoUtc });
            e.HasIndex(x => new { x.AutorId, x.CreadoUtc });
            e.Property(x => x.Texto).HasMaxLength(1500);
        });
        modelBuilder.Entity<ForoReporte>(e =>
        {
            e.ToTable("ForoReportes");
            e.HasIndex(x => new { x.Resuelto, x.CreadoUtc });
            e.Property(x => x.Motivo).HasMaxLength(300);
        });
        modelBuilder.Entity<DenunciaKarin>(e =>
        {
            e.ToTable("DenunciasKarin");
            e.HasIndex(x => new { x.ColegioId, x.Folio }).IsUnique();
            e.HasIndex(x => new { x.Estado, x.RecibidaUtc });
            e.Property(x => x.Folio).HasMaxLength(20);
            e.Property(x => x.DenuncianteNombre).HasMaxLength(150); e.Property(x => x.DenuncianteCargo).HasMaxLength(100); e.Property(x => x.AfectadoNombre).HasMaxLength(150);
            e.Property(x => x.DenunciadoNombre).HasMaxLength(150); e.Property(x => x.DenunciadoCargo).HasMaxLength(100);
            e.Property(x => x.Hechos).HasMaxLength(8000); e.Property(x => x.FechasHechos).HasMaxLength(500); e.Property(x => x.Lugar).HasMaxLength(200); e.Property(x => x.Testigos).HasMaxLength(1000);
            e.Property(x => x.Medidas).HasMaxLength(300); e.Property(x => x.MedidasDetalle).HasMaxLength(2000); e.Property(x => x.Investigador).HasMaxLength(150);
            e.Property(x => x.Conclusiones).HasMaxLength(8000); e.Property(x => x.MedidasCorrectivas).HasMaxLength(3000); e.Property(x => x.MedidasFinales).HasMaxLength(3000);
        });
        modelBuilder.Entity<DenunciaKarinNota>(e => { e.ToTable("DenunciasKarinNotas"); e.HasIndex(x => x.DenunciaId); e.Property(x => x.Texto).HasMaxLength(3000); });
        modelBuilder.Entity<DenunciaKarinArchivo>(e => { e.ToTable("DenunciasKarinArchivos"); e.HasIndex(x => x.DenunciaId); e.Property(x => x.Ruta).HasMaxLength(300); e.Property(x => x.Nombre).HasMaxLength(200); });
        modelBuilder.Entity<AutorizadoRevision>(e => { e.ToTable("AutorizadosRevision"); e.HasIndex(x => new { x.ColegioId, x.UsuarioId }).IsUnique(); e.Property(x => x.Cargo).HasMaxLength(100); e.Property(x => x.CapacitacionDetalle).HasMaxLength(300); });
        modelBuilder.Entity<RevisionGeneral>(e => { e.ToTable("RevisionesGenerales"); e.HasIndex(x => x.FechaUtc); e.Property(x => x.Cursos).HasMaxLength(1000); e.Property(x => x.Criterio).HasMaxLength(500); e.Property(x => x.Personal).HasMaxLength(500); e.Property(x => x.Resultado).HasMaxLength(2000); });
        modelBuilder.Entity<RevisionExcepcional>(e =>
        {
            e.ToTable("RevisionesExcepcionales");
            e.HasIndex(x => x.InicioUtc); e.HasIndex(x => x.EstudianteId);
            e.Property(x => x.Lugar).HasMaxLength(150); e.Property(x => x.Motivos).HasMaxLength(3000); e.Property(x => x.ProfesionalApoyo).HasMaxLength(150);
            e.Property(x => x.OposicionProfesional).HasMaxLength(1000); e.Property(x => x.Descripcion).HasMaxLength(3000);
            e.Property(x => x.DenunciaInstitucion).HasMaxLength(20); e.Property(x => x.DenunciaDetalle).HasMaxLength(500); e.Property(x => x.OtroAdulto).HasMaxLength(300);
        });
        modelBuilder.Entity<RegistroCambio>(e =>
        {
            e.ToTable("RegistrosCambio");
            e.HasIndex(x => new { x.Entidad, x.EntidadId }); e.HasIndex(x => x.Utc);
            e.Property(x => x.Entidad).HasMaxLength(60); e.Property(x => x.EntidadId).HasMaxLength(40); e.Property(x => x.Accion).HasMaxLength(12);
            e.Property(x => x.Cambios).HasMaxLength(4000); e.Property(x => x.Motivo).HasMaxLength(300);
        });
        modelBuilder.Entity<SalidaCurso>(e => { e.ToTable("SalidasCurso"); e.HasIndex(x => x.Fecha); e.Property(x => x.ACargo).HasMaxLength(150); e.Property(x => x.Destino).HasMaxLength(200); e.Property(x => x.Observaciones).HasMaxLength(500); });
        modelBuilder.Entity<SalidaPedagogica>(e =>
        {
            e.ToTable("SalidasPedagogicas"); e.HasIndex(x => new { x.ColegioId, x.Fecha }); e.HasIndex(x => x.Estado);
            e.Property(x => x.Titulo).HasMaxLength(150); e.Property(x => x.Asignatura).HasMaxLength(100); e.Property(x => x.Objetivo).HasMaxLength(1000);
            e.Property(x => x.Actividad).HasMaxLength(2000); e.Property(x => x.Lugar).HasMaxLength(200); e.Property(x => x.Direccion).HasMaxLength(250);
            e.Property(x => x.Transporte).HasMaxLength(100); e.Property(x => x.TransporteDetalle).HasMaxLength(300); e.Property(x => x.Acompanantes).HasMaxLength(1000);
            e.Property(x => x.Costo).HasMaxLength(150); e.Property(x => x.QueLlevar).HasMaxLength(500); e.Property(x => x.ActividadQuienesQuedan).HasMaxLength(1000);
            e.Property(x => x.Observaciones).HasMaxLength(1000);
        });
        modelBuilder.Entity<SalidaPedagogicaCurso>(e => { e.ToTable("SalidasPedagogicasCursos"); e.HasIndex(x => new { x.SalidaId, x.CursoId }).IsUnique(); });
        modelBuilder.Entity<AutorizacionSalida>(e =>
        {
            e.ToTable("AutorizacionesSalida"); e.HasIndex(x => new { x.SalidaId, x.EstudianteId }).IsUnique(); e.HasIndex(x => x.EstudianteId);
            e.Property(x => x.Comentario).HasMaxLength(500); e.Property(x => x.PapelRuta).HasMaxLength(300); e.Property(x => x.PapelNombre).HasMaxLength(200);
        });
        modelBuilder.Entity<PruebaEscrita>(e =>
        {
            e.ToTable("PruebasEscritas"); e.HasIndex(x => x.AsignaturaId); e.HasIndex(x => x.CursoId);
            e.Property(x => x.Titulo).HasMaxLength(200); e.Property(x => x.Instrucciones).HasMaxLength(2000);
            e.Property(x => x.NotaMinima).HasPrecision(3, 1); e.Property(x => x.NotaMaxima).HasPrecision(3, 1); e.Property(x => x.NotaAprobacion).HasPrecision(3, 1);
        });
        modelBuilder.Entity<ItemPrueba>(e => { e.ToTable("ItemsPrueba"); e.HasIndex(x => x.PruebaId); e.Property(x => x.Titulo).HasMaxLength(200); e.Property(x => x.Instrucciones).HasMaxLength(1000); });
        modelBuilder.Entity<PreguntaPrueba>(e =>
        {
            e.ToTable("PreguntasPrueba"); e.HasIndex(x => x.PruebaId); e.HasIndex(x => x.ItemId);
            e.Property(x => x.Tipo).HasMaxLength(20); e.Property(x => x.Enunciado).HasMaxLength(4000); e.Property(x => x.Datos).HasMaxLength(8000);
            e.Property(x => x.Puntaje).HasPrecision(5, 1); e.Property(x => x.Dificultad).HasMaxLength(10); e.Property(x => x.ImagenRuta).HasMaxLength(300); e.Property(x => x.Fuente).HasMaxLength(200);
        });
        modelBuilder.Entity<MovimientoDatos>(e =>
        {
            e.ToTable("MovimientosDatos"); e.HasIndex(x => new { x.ColegioId, x.FechaUtc }); e.HasIndex(x => x.UsuarioId);
            e.Property(x => x.Accion).HasMaxLength(20); e.Property(x => x.Que).HasMaxLength(120); e.Property(x => x.Alcance).HasMaxLength(160);
            e.Property(x => x.Motivo).HasMaxLength(300); e.Property(x => x.Archivo).HasMaxLength(200); e.Property(x => x.Detalle).HasMaxLength(4000);
        });
        modelBuilder.Entity<CursoPersonal>(e => { e.ToTable("CursosPersonal"); e.HasIndex(x => new { x.CursoId, x.Activo }); e.HasIndex(x => x.UsuarioId); e.Property(x => x.Funcion).HasMaxLength(60); });
        modelBuilder.Entity<ObservacionParvulo>(e => { e.ToTable("ObservacionesParvulo"); e.HasIndex(x => new { x.CursoId, x.Fecha }); e.HasIndex(x => x.EstudianteId); e.Property(x => x.Tipo).HasMaxLength(30); e.Property(x => x.Texto).HasMaxLength(600); });
        modelBuilder.Entity<LogroParvulo>(e => { e.ToTable("LogrosParvulo"); e.HasIndex(x => new { x.EstudianteId, x.Anio, x.Periodo, x.Indicador }).IsUnique(); e.Property(x => x.Indicador).HasMaxLength(10); });
        modelBuilder.Entity<InformeParvulo>(e => { e.ToTable("InformesParvulo"); e.HasIndex(x => new { x.EstudianteId, x.Anio, x.Periodo }).IsUnique(); e.Property(x => x.Comentario).HasMaxLength(2000); });
        modelBuilder.Entity<AvisoParvulo>(e => { e.ToTable("AvisosParvulo"); e.HasIndex(x => new { x.CursoId, x.Activo }); e.Property(x => x.Tipo).HasMaxLength(20); e.Property(x => x.Titulo).HasMaxLength(150); e.Property(x => x.Texto).HasMaxLength(2000); e.Property(x => x.ArchivoRuta).HasMaxLength(300); e.Property(x => x.ArchivoNombre).HasMaxLength(160); });
        modelBuilder.Entity<RespuestaAvisoParvulo>(e => { e.ToTable("RespuestasAvisoParvulo"); e.HasIndex(x => new { x.AvisoId, x.EstudianteId }).IsUnique(); e.Property(x => x.Estado).HasMaxLength(20); e.Property(x => x.Comentario).HasMaxLength(300); });
        modelBuilder.Entity<LibroDocente>(e => { e.ToTable("LibrosDocente"); e.HasIndex(x => x.DocenteId); e.Property(x => x.Nombre).HasMaxLength(200); e.Property(x => x.Ruta).HasMaxLength(300); });
        modelBuilder.Entity<SolicitudCitacion>(e => { e.ToTable("SolicitudesCitacion"); e.HasIndex(x => new { x.ColegioId, x.AtendidaUtc }); e.Property(x => x.Motivo).HasMaxLength(1000); e.Property(x => x.Resultado).HasMaxLength(300); });
        modelBuilder.Entity<SeguimientoAusencia>(e => { e.ToTable("SeguimientosAusencia"); e.HasIndex(x => x.EstudianteId); e.Property(x => x.Estado).HasMaxLength(40); e.Property(x => x.Informe).HasMaxLength(4000); });
        modelBuilder.Entity<GestionAusencia>(e => { e.ToTable("GestionesAusencia"); e.HasIndex(x => x.SeguimientoId); e.Property(x => x.Tipo).HasMaxLength(30); e.Property(x => x.MedioUsado).HasMaxLength(200); e.Property(x => x.Resultado).HasMaxLength(1000); e.Property(x => x.RespaldoRuta).HasMaxLength(300); e.Property(x => x.RespaldoNombre).HasMaxLength(200); });
        modelBuilder.Entity<HallazgoRevision>(e => { e.ToTable("HallazgosRevision"); e.HasIndex(x => x.Utc); e.Property(x => x.Descripcion).HasMaxLength(500); });
        modelBuilder.Entity<Justificativo>(e =>
        {
            e.ToTable("Justificativos");
            e.HasIndex(x => new { x.Estado, x.EnviadoUtc });
            e.HasIndex(x => x.EstudianteId);
            e.Property(x => x.Tipo).HasMaxLength(10);
            e.Property(x => x.Motivo).HasMaxLength(1000);
            e.Property(x => x.ArchivoRuta).HasMaxLength(300);
            e.Property(x => x.ArchivoNombre).HasMaxLength(200);
            e.Property(x => x.Respuesta).HasMaxLength(500);
        });
        modelBuilder.Entity<RegistroPsicosocial>(e =>
        {
            e.ToTable("RegistrosPsicosociales");
            e.Property(r => r.Tipo).HasMaxLength(10);
            e.Property(r => r.DatosJson).HasColumnType("jsonb");
            e.HasIndex(r => new { r.ColegioId, r.Tipo });
            e.HasIndex(r => r.EstudianteId);
        });
        modelBuilder.Entity<Notificacion>().ToTable("Notificaciones");

        modelBuilder.Entity<EstudianteApoderado>()
            .ToTable("EstudiantesApoderados")
            .HasKey(ea => ea.Id);

        // Global Query Filters: Soft Delete + Multitenant (por ColegioId)
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Taller se excluye del filtro dinámico (no tiene las columnas esperadas)
            if (entityType.ClrType == typeof(Taller)) continue;

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            Expression? filter = null;

            // 1. Borrado lógico (solo si la entidad tiene 'IsDeleted')
            var isDeletedProp = entityType.FindProperty("IsDeleted");
            if (isDeletedProp != null && isDeletedProp.ClrType == typeof(bool))
            {
                var isDeletedProperty = Expression.Property(parameter, "IsDeleted");
                filter = Expression.Equal(isDeletedProperty, Expression.Constant(false));
            }

            // 2. Multitenant (solo si la entidad tiene 'ColegioId').
            //    IMPORTANTE: se compara contra una PROPIEDAD de este contexto, no contra una constante.
            //    Así el valor se evalúa en cada consulta y cada sesión ve solo su colegio.
            var tenantProp = entityType.FindProperty("ColegioId");
            if (tenantProp != null && tenantProp.ClrType == typeof(int))
            {
                var tenantProperty = Expression.Property(parameter, "ColegioId");
                var currentTenant = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
                var tenantMatches = Expression.Equal(tenantProperty, currentTenant);
                filter = filter == null ? tenantMatches : Expression.AndAlso(filter, tenantMatches);
            }

            if (filter != null)
            {
                var lambda = Expression.Lambda(filter, parameter);
                modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
            }
        }
    }

    /// <summary>Motivo opcional que el controlador fija antes de guardar una corrección (queda en la trazabilidad).</summary>
    public string? MotivoCambio { get; set; }

    // Registros oficiales con trazabilidad (circular de registros, Res. Ex. 30/2021). La asistencia nueva ya queda con quién la registró;
    // de ella se guardan las modificaciones y eliminaciones.
    private static readonly HashSet<string> Auditadas = new()
    {
        nameof(Estudiante), nameof(MatriculaAnual), nameof(EstudianteApoderado), nameof(Apoderado), nameof(Curso),
        nameof(Asistencia), nameof(AtrasoLlegada), nameof(ObservacionParvulo), nameof(LogroParvulo), nameof(RetiroEstudiante), nameof(AutorizadoRetiro), nameof(SalidaCurso), nameof(SalidaPedagogica), nameof(AutorizacionSalida),
        nameof(Anotacion), nameof(RegistroLeccionario), nameof(Calificacion), nameof(Evaluacion)
    };

    private static string Valor(object? v)
    {
        var s = v switch { null => "∅", DateTime d => d.ToString("yyyy-MM-dd HH:mm"), _ => v.ToString() ?? "∅" };
        return s.Length > 120 ? s[..120] + "…" : s;
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = CurrentTenantId;

        // Trazabilidad: se mira antes de guardar (valores anteriores) y se escribe después (ids nuevos)
        var porAuditar = new List<(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry Entry, string Accion, string? Cambios)>();
        foreach (var entry in ChangeTracker.Entries())
        {
            var nombre = entry.Metadata.ClrType.Name;
            if (!Auditadas.Contains(nombre)) continue;
            if (entry.State == EntityState.Added && nombre != nameof(Asistencia)) porAuditar.Add((entry, "Creado", null));
            else if (entry.State == EntityState.Modified)
            {
                var cambios = entry.Properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                    .Select(p => $"{p.Metadata.Name}: {Valor(p.OriginalValue)} → {Valor(p.CurrentValue)}").ToList();
                if (cambios.Count > 0) porAuditar.Add((entry, "Modificado", string.Join("; ", cambios)));
            }
            else if (entry.State == EntityState.Deleted) porAuditar.Add((entry, "Eliminado", null));
        }

        foreach (var entry in ChangeTracker.Entries())
        {
            // Todo registro nuevo queda asociado al colegio de la sesión (si no lo trae asignado)
            if (entry.State == EntityState.Added && tenantId > 0)
            {
                var colegioIdProp = entry.Metadata.FindProperty("ColegioId");
                if (colegioIdProp != null && colegioIdProp.ClrType == typeof(int)
                    && Equals(entry.Property("ColegioId").CurrentValue, 0))
                {
                    entry.Property("ColegioId").CurrentValue = tenantId;
                }
            }

            // Borrado físico -> Soft Delete
            if (entry.State == EntityState.Deleted)
            {
                var isDeletedProp = entry.Metadata.FindProperty("IsDeleted");
                if (isDeletedProp != null)
                {
                    entry.State = EntityState.Modified;
                    entry.Property("IsDeleted").CurrentValue = true;
                }
            }

            // Auditoría de fechas
            if (entry.State == EntityState.Added || entry.State == EntityState.Modified)
            {
                var fechaModificacion = entry.Metadata.FindProperty("FechaUltimaModificacion");
                if (fechaModificacion != null)
                {
                    entry.Property("FechaUltimaModificacion").CurrentValue = DateTime.UtcNow;
                }
            }
        }

        var n = await base.SaveChangesAsync(cancellationToken);
        if (porAuditar.Count > 0)
        {
            var usuario = _tenantProvider.UsuarioId;
            foreach (var (entry, accion, cambios) in porAuditar)
            {
                var key = entry.Metadata.FindPrimaryKey();
                var id = key == null ? "" : string.Join(",", key.Properties.Select(p => entry.Property(p.Name).CurrentValue?.ToString()));
                var colegio = entry.Metadata.FindProperty("ColegioId") != null && entry.Property("ColegioId").CurrentValue is int c && c > 0 ? c : tenantId;
                var t = cambios != null && cambios.Length > 4000 ? cambios[..4000] : cambios;
                RegistrosCambio.Add(new RegistroCambio
                {
                    ColegioId = colegio, Utc = DateTime.UtcNow, UsuarioId = usuario, Entidad = entry.Metadata.ClrType.Name, EntidadId = id,
                    Accion = accion, Cambios = t, Motivo = MotivoCambio is { Length: > 300 } m ? m[..300] : MotivoCambio
                });
            }
            await base.SaveChangesAsync(cancellationToken);
        }
        MotivoCambio = null;
        return n;
    }
}
