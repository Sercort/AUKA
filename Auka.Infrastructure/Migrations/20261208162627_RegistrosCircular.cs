using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegistrosCircular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeSpan>(
                name: "HoraRegreso",
                table: "RetirosEstudiante",
                type: "interval",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BajaRegistradaPorId",
                table: "Estudiantes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BajaRespaldoNombre",
                table: "Estudiantes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BajaRespaldoRuta",
                table: "Estudiantes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentoExtranjero",
                table: "Estudiantes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBaja",
                table: "Estudiantes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoBaja",
                table: "Estudiantes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NumeroMatricula",
                table: "Estudiantes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ObservacionesMatricula",
                table: "Estudiantes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sexo",
                table: "Estudiantes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoBaja",
                table: "Estudiantes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Direccion",
                table: "Apoderados",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GestionesAusencia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    SeguimientoId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    MedioUsado = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Contacto = table.Column<bool>(type: "boolean", nullable: false),
                    Resultado = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RespaldoRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RespaldoNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GestionesAusencia", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosCambio",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    Utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: true),
                    Entidad = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    EntidadId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Accion = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Cambios = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosCambio", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalidasCurso",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    HoraSalida = table.Column<TimeSpan>(type: "interval", nullable: false),
                    HoraRegreso = table.Column<TimeSpan>(type: "interval", nullable: true),
                    TotalAlumnos = table.Column<int>(type: "integer", nullable: false),
                    ACargo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Destino = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Observaciones = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalidasCurso", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SeguimientosAusencia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    DesdeFecha = table.Column<DateOnly>(type: "date", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Estado = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Informe = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    InformeAutorId = table.Column<int>(type: "integer", nullable: true),
                    InformeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RatificadoPorId = table.Column<int>(type: "integer", nullable: true),
                    RatificadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DenunciaTribunalFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    CerradoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeguimientosAusencia", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GestionesAusencia_SeguimientoId",
                table: "GestionesAusencia",
                column: "SeguimientoId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosCambio_Entidad_EntidadId",
                table: "RegistrosCambio",
                columns: new[] { "Entidad", "EntidadId" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosCambio_Utc",
                table: "RegistrosCambio",
                column: "Utc");

            migrationBuilder.CreateIndex(
                name: "IX_SalidasCurso_Fecha",
                table: "SalidasCurso",
                column: "Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_SeguimientosAusencia_EstudianteId",
                table: "SeguimientosAusencia",
                column: "EstudianteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GestionesAusencia");

            migrationBuilder.DropTable(
                name: "RegistrosCambio");

            migrationBuilder.DropTable(
                name: "SalidasCurso");

            migrationBuilder.DropTable(
                name: "SeguimientosAusencia");

            migrationBuilder.DropColumn(
                name: "HoraRegreso",
                table: "RetirosEstudiante");

            migrationBuilder.DropColumn(
                name: "BajaRegistradaPorId",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "BajaRespaldoNombre",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "BajaRespaldoRuta",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "DocumentoExtranjero",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "FechaBaja",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "MotivoBaja",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "NumeroMatricula",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "ObservacionesMatricula",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "Sexo",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "TipoBaja",
                table: "Estudiantes");

            migrationBuilder.DropColumn(
                name: "Direccion",
                table: "Apoderados");
        }
    }
}
