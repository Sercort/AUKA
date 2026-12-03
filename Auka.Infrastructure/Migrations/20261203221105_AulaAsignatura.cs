using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AulaAsignatura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Criterios",
                table: "Evaluaciones",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxPruebasDia",
                table: "Colegios",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "MaxTareasSemana",
                table: "Colegios",
                type: "integer",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.CreateTable(
                name: "CambiosEvaluacion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EvaluacionId = table.Column<int>(type: "integer", nullable: false),
                    FechaAnterior = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaNueva = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PonderacionAnterior = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    PonderacionNueva = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    PorId = table.Column<int>(type: "integer", nullable: false),
                    Utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CambiosEvaluacion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConsultasAula",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    AsignaturaId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Pregunta = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CreadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Respuesta = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RespondidaPorId = table.Column<int>(type: "integer", nullable: true),
                    RespondidaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UtilParaCurso = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsultasAula", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DocumentosColegio",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ArchivoRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ArchivoNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ArchivoBytes = table.Column<long>(type: "bigint", nullable: false),
                    SubidoPorId = table.Column<int>(type: "integer", nullable: false),
                    SubidoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentosColegio", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EntregasTarea",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    RecursoId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Texto = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ArchivoRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ArchivoNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EntregadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Atrasada = table.Column<bool>(type: "boolean", nullable: false),
                    PlazoEspecialUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Comentario = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RevisadaPorId = table.Column<int>(type: "integer", nullable: true),
                    RevisadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntregasTarea", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecursosAula",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    UnidadId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    AsignaturaId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ArchivoRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ArchivoNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ArchivoBytes = table.Column<long>(type: "bigint", nullable: false),
                    Visibilidad = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    PublicarDesde = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FechaLimiteUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CierraSola = table.Column<bool>(type: "boolean", nullable: false),
                    AceptaAtrasadas = table.Column<bool>(type: "boolean", nullable: false),
                    CreadoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecursosAula", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UnidadesAula",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    AsignaturaId = table.Column<int>(type: "integer", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Desde = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Hasta = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Visibilidad = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    PublicarDesde = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreadoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnidadesAula", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CambiosEvaluacion_EvaluacionId",
                table: "CambiosEvaluacion",
                column: "EvaluacionId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsultasAula_CursoId_AsignaturaId",
                table: "ConsultasAula",
                columns: new[] { "CursoId", "AsignaturaId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConsultasAula_EstudianteId",
                table: "ConsultasAula",
                column: "EstudianteId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosColegio_ColegioId",
                table: "DocumentosColegio",
                column: "ColegioId");

            migrationBuilder.CreateIndex(
                name: "IX_EntregasTarea_EstudianteId",
                table: "EntregasTarea",
                column: "EstudianteId");

            migrationBuilder.CreateIndex(
                name: "IX_EntregasTarea_RecursoId_EstudianteId",
                table: "EntregasTarea",
                columns: new[] { "RecursoId", "EstudianteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecursosAula_CursoId_Tipo_FechaLimiteUtc",
                table: "RecursosAula",
                columns: new[] { "CursoId", "Tipo", "FechaLimiteUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RecursosAula_UnidadId",
                table: "RecursosAula",
                column: "UnidadId");

            migrationBuilder.CreateIndex(
                name: "IX_UnidadesAula_CursoId_AsignaturaId",
                table: "UnidadesAula",
                columns: new[] { "CursoId", "AsignaturaId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CambiosEvaluacion");

            migrationBuilder.DropTable(
                name: "ConsultasAula");

            migrationBuilder.DropTable(
                name: "DocumentosColegio");

            migrationBuilder.DropTable(
                name: "EntregasTarea");

            migrationBuilder.DropTable(
                name: "RecursosAula");

            migrationBuilder.DropTable(
                name: "UnidadesAula");

            migrationBuilder.DropColumn(
                name: "Criterios",
                table: "Evaluaciones");

            migrationBuilder.DropColumn(
                name: "MaxPruebasDia",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "MaxTareasSemana",
                table: "Colegios");
        }
    }
}
