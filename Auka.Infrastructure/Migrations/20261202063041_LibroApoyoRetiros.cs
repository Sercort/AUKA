using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LibroApoyoRetiros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CoordinadorConvivenciaId",
                table: "Colegios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PermiteAvisoRetiroTercero",
                table: "Colegios",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "AccesosFicha",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccesosFicha", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApoyosRegistrados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Senal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Detalle = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PorUsuarioId = table.Column<int>(type: "integer", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApoyosRegistrados", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AvisosRetiro",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Rut = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    Parentesco = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreadoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Anulado = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisosRetiro", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CambiosNota",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    Asignatura = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Detalle = table.Column<string>(type: "text", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PorUsuarioId = table.Column<int>(type: "integer", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CambiosNota", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RetirosEstudiante",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RetiradoPor = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Rut = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    Calidad = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Motivo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Detalle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    AvisoRetiroId = table.Column<int>(type: "integer", nullable: true),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetirosEstudiante", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SenalesPreocupacion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: true),
                    NombreMencionado = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    Lugar = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    Detalle = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    PorUsuarioId = table.Column<int>(type: "integer", nullable: false),
                    CreadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Atendida = table.Column<bool>(type: "boolean", nullable: false),
                    AtendidaPorId = table.Column<int>(type: "integer", nullable: true),
                    AtendidaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SenalesPreocupacion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SolicitudesAyuda",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: true),
                    CursoId = table.Column<int>(type: "integer", nullable: true),
                    DestinatarioId = table.Column<int>(type: "integer", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Mensaje = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    Urgente = table.Column<bool>(type: "boolean", nullable: false),
                    CitaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LugarCita = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    DerivadoPorId = table.Column<int>(type: "integer", nullable: true),
                    MotivoDerivacion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActualizadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitudesAyuda", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccesosFicha_EstudianteId_FechaUtc",
                table: "AccesosFicha",
                columns: new[] { "EstudianteId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ApoyosRegistrados_EstudianteId",
                table: "ApoyosRegistrados",
                column: "EstudianteId");

            migrationBuilder.CreateIndex(
                name: "IX_AvisosRetiro_EstudianteId_Fecha",
                table: "AvisosRetiro",
                columns: new[] { "EstudianteId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_CambiosNota_CursoId_FechaUtc",
                table: "CambiosNota",
                columns: new[] { "CursoId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RetirosEstudiante_ColegioId_FechaUtc",
                table: "RetirosEstudiante",
                columns: new[] { "ColegioId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RetirosEstudiante_EstudianteId",
                table: "RetirosEstudiante",
                column: "EstudianteId");

            migrationBuilder.CreateIndex(
                name: "IX_SenalesPreocupacion_ColegioId_Atendida",
                table: "SenalesPreocupacion",
                columns: new[] { "ColegioId", "Atendida" });

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesAyuda_DestinatarioId_Estado",
                table: "SolicitudesAyuda",
                columns: new[] { "DestinatarioId", "Estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccesosFicha");

            migrationBuilder.DropTable(
                name: "ApoyosRegistrados");

            migrationBuilder.DropTable(
                name: "AvisosRetiro");

            migrationBuilder.DropTable(
                name: "CambiosNota");

            migrationBuilder.DropTable(
                name: "RetirosEstudiante");

            migrationBuilder.DropTable(
                name: "SenalesPreocupacion");

            migrationBuilder.DropTable(
                name: "SolicitudesAyuda");

            migrationBuilder.DropColumn(
                name: "CoordinadorConvivenciaId",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "PermiteAvisoRetiroTercero",
                table: "Colegios");
        }
    }
}
