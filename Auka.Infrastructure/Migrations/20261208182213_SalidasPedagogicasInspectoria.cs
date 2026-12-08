using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SalidasPedagogicasInspectoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AutorizacionesSalida",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    SalidaId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Respuesta = table.Column<int>(type: "integer", nullable: false),
                    RespondidoPorId = table.Column<int>(type: "integer", nullable: true),
                    RespondidoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Comentario = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PapelRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    PapelNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    PapelSubidoPorId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutorizacionesSalida", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalidasPedagogicas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CreadaPorId = table.Column<int>(type: "integer", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Asignatura = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Objetivo = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Actividad = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Lugar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Direccion = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    HoraSalida = table.Column<TimeSpan>(type: "interval", nullable: false),
                    HoraRegreso = table.Column<TimeSpan>(type: "interval", nullable: false),
                    Transporte = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TransporteDetalle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Acompanantes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Costo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    QueLlevar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ActividadQuienesQuedan = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PlazoRespuesta = table.Column<DateOnly>(type: "date", nullable: false),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    EnviadaUtpUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevisadaPorId = table.Column<int>(type: "integer", nullable: true),
                    RevisadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Observaciones = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RecordatorioUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalidasPedagogicas", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalidasPedagogicasCursos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    SalidaId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalidasPedagogicasCursos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SolicitudesCitacion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    SolicitadaPorId = table.Column<int>(type: "integer", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtendidaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AtendidaPorId = table.Column<int>(type: "integer", nullable: true),
                    Resultado = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitudesCitacion", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutorizacionesSalida_EstudianteId",
                table: "AutorizacionesSalida",
                column: "EstudianteId");

            migrationBuilder.CreateIndex(
                name: "IX_AutorizacionesSalida_SalidaId_EstudianteId",
                table: "AutorizacionesSalida",
                columns: new[] { "SalidaId", "EstudianteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalidasPedagogicas_ColegioId_Fecha",
                table: "SalidasPedagogicas",
                columns: new[] { "ColegioId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_SalidasPedagogicas_Estado",
                table: "SalidasPedagogicas",
                column: "Estado");

            migrationBuilder.CreateIndex(
                name: "IX_SalidasPedagogicasCursos_SalidaId_CursoId",
                table: "SalidasPedagogicasCursos",
                columns: new[] { "SalidaId", "CursoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesCitacion_ColegioId_AtendidaUtc",
                table: "SolicitudesCitacion",
                columns: new[] { "ColegioId", "AtendidaUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutorizacionesSalida");

            migrationBuilder.DropTable(
                name: "SalidasPedagogicas");

            migrationBuilder.DropTable(
                name: "SalidasPedagogicasCursos");

            migrationBuilder.DropTable(
                name: "SolicitudesCitacion");
        }
    }
}
