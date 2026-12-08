using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReunionesForo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CorreoContacto",
                table: "Colegios",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PalabrasFiltro",
                table: "Colegios",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AsistenciasReunion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    ReunionId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Respuesta = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RespondioId = table.Column<int>(type: "integer", nullable: true),
                    RespondioUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Asistio = table.Column<bool>(type: "boolean", nullable: true),
                    Quien = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AsistenciasReunion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ForoMensajes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    TemaId = table.Column<int>(type: "integer", nullable: false),
                    Texto = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                    AutorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Oculto = table.Column<bool>(type: "boolean", nullable: false),
                    OcultoPorId = table.Column<int>(type: "integer", nullable: true),
                    OcultoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForoMensajes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ForoReportes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    TemaId = table.Column<int>(type: "integer", nullable: false),
                    MensajeId = table.Column<int>(type: "integer", nullable: true),
                    ReportadoPorId = table.Column<int>(type: "integer", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Resuelto = table.Column<bool>(type: "boolean", nullable: false),
                    ResueltoPorId = table.Column<int>(type: "integer", nullable: true),
                    ResueltoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForoReportes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ForoTemas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    AsignaturaId = table.Column<int>(type: "integer", nullable: true),
                    Titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    AutorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UltimaActividadUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Oculto = table.Column<bool>(type: "boolean", nullable: false),
                    OcultoPorId = table.Column<int>(type: "integer", nullable: true),
                    Fijado = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForoTemas", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReunionesApoderados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    FechaHoraUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Lugar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    EnlaceEnLinea = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Temas = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    Acta = table.Column<string>(type: "character varying(6000)", maxLength: 6000, nullable: true),
                    ActaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RecordatorioEnviado = table.Column<bool>(type: "boolean", nullable: false),
                    CreadoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReunionesApoderados", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AsistenciasReunion_ReunionId_EstudianteId",
                table: "AsistenciasReunion",
                columns: new[] { "ReunionId", "EstudianteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForoMensajes_AutorId_CreadoUtc",
                table: "ForoMensajes",
                columns: new[] { "AutorId", "CreadoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ForoMensajes_TemaId_CreadoUtc",
                table: "ForoMensajes",
                columns: new[] { "TemaId", "CreadoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ForoReportes_Resuelto_CreadoUtc",
                table: "ForoReportes",
                columns: new[] { "Resuelto", "CreadoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ForoTemas_CursoId_AsignaturaId_UltimaActividadUtc",
                table: "ForoTemas",
                columns: new[] { "CursoId", "AsignaturaId", "UltimaActividadUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReunionesApoderados_CursoId_FechaHoraUtc",
                table: "ReunionesApoderados",
                columns: new[] { "CursoId", "FechaHoraUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AsistenciasReunion");

            migrationBuilder.DropTable(
                name: "ForoMensajes");

            migrationBuilder.DropTable(
                name: "ForoReportes");

            migrationBuilder.DropTable(
                name: "ForoTemas");

            migrationBuilder.DropTable(
                name: "ReunionesApoderados");

            migrationBuilder.DropColumn(
                name: "CorreoContacto",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "PalabrasFiltro",
                table: "Colegios");
        }
    }
}
