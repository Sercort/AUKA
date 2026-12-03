using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MejoraLeccionarioCitacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Lugar",
                table: "Citaciones",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Obligatoria",
                table: "Citaciones",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Origen",
                table: "Citaciones",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Psicosocial");

            migrationBuilder.AddColumn<bool>(
                name: "RecordatorioEnviado",
                table: "Citaciones",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Reprogramaciones",
                table: "Citaciones",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ResultadoPorId",
                table: "Citaciones",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResultadoUtc",
                table: "Citaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RegistrosLeccionario",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    BloqueJornadaId = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Asignatura = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ProfesorId = table.Column<int>(type: "integer", nullable: false),
                    Contenido = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Actividad = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ModificadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosLeccionario", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SolicitudesMejoraNota",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    CalificacionId = table.Column<int>(type: "integer", nullable: false),
                    Asignatura = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Evaluacion = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    NotaAnterior = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    NotaNueva = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    Trabajo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    SolicitadaPorId = table.Column<int>(type: "integer", nullable: false),
                    SolicitadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevisadaPorId = table.Column<int>(type: "integer", nullable: true),
                    RevisadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MotivoRechazo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitudesMejoraNota", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosLeccionario_CursoId_BloqueJornadaId_Fecha",
                table: "RegistrosLeccionario",
                columns: new[] { "CursoId", "BloqueJornadaId", "Fecha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosLeccionario_CursoId_Fecha",
                table: "RegistrosLeccionario",
                columns: new[] { "CursoId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesMejoraNota_CalificacionId",
                table: "SolicitudesMejoraNota",
                column: "CalificacionId");

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesMejoraNota_ColegioId_Estado",
                table: "SolicitudesMejoraNota",
                columns: new[] { "ColegioId", "Estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistrosLeccionario");

            migrationBuilder.DropTable(
                name: "SolicitudesMejoraNota");

            migrationBuilder.DropColumn(
                name: "Lugar",
                table: "Citaciones");

            migrationBuilder.DropColumn(
                name: "Obligatoria",
                table: "Citaciones");

            migrationBuilder.DropColumn(
                name: "Origen",
                table: "Citaciones");

            migrationBuilder.DropColumn(
                name: "RecordatorioEnviado",
                table: "Citaciones");

            migrationBuilder.DropColumn(
                name: "Reprogramaciones",
                table: "Citaciones");

            migrationBuilder.DropColumn(
                name: "ResultadoPorId",
                table: "Citaciones");

            migrationBuilder.DropColumn(
                name: "ResultadoUtc",
                table: "Citaciones");
        }
    }
}
