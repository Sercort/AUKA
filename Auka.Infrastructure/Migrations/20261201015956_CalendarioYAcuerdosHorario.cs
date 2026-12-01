using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CalendarioYAcuerdosHorario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "GuiaVistaUtc",
                table: "Usuarios",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaAniversario",
                table: "Colegios",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "Colegios",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CalendariosRegionales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Region = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Anio = table.Column<int>(type: "integer", nullable: false),
                    IngresoProfesores = table.Column<DateOnly>(type: "date", nullable: true),
                    InicioClases = table.Column<DateOnly>(type: "date", nullable: true),
                    FinPrimerSemestre = table.Column<DateOnly>(type: "date", nullable: true),
                    InicioVacacionesInvierno = table.Column<DateOnly>(type: "date", nullable: true),
                    FinVacacionesInvierno = table.Column<DateOnly>(type: "date", nullable: true),
                    FinClases = table.Column<DateOnly>(type: "date", nullable: true),
                    PdfArchivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ActualizadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendariosRegionales", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FechasColegio",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    FechaFin = table.Column<DateOnly>(type: "date", nullable: true),
                    Titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SoloPersonal = table.Column<bool>(type: "boolean", nullable: false),
                    CreadoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FechasColegio", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosHorario",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    AutorId = table.Column<int>(type: "integer", nullable: false),
                    Accion = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Comentario = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    HorasClase = table.Column<int>(type: "integer", nullable: true),
                    HorasContrato = table.Column<int>(type: "integer", nullable: true),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosHorario", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CalendariosRegionales_Region_Anio",
                table: "CalendariosRegionales",
                columns: new[] { "Region", "Anio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FechasColegio_ColegioId_Fecha",
                table: "FechasColegio",
                columns: new[] { "ColegioId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosHorario_UsuarioId_FechaUtc",
                table: "RegistrosHorario",
                columns: new[] { "UsuarioId", "FechaUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CalendariosRegionales");

            migrationBuilder.DropTable(
                name: "FechasColegio");

            migrationBuilder.DropTable(
                name: "RegistrosHorario");

            migrationBuilder.DropColumn(
                name: "GuiaVistaUtc",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "FechaAniversario",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "Region",
                table: "Colegios");
        }
    }
}
