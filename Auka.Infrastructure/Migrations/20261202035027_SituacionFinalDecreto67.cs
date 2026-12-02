using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SituacionFinalDecreto67 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReglasPromocion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    NotaMinima = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    PromedioUnaReprobada = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    PromedioDosReprobadas = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    AsistenciaMinima = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    RedondearAsistencia = table.Column<bool>(type: "boolean", nullable: false),
                    NoInciden = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ModificadoPorId = table.Column<int>(type: "integer", nullable: true),
                    ModificadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReglasPromocion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SituacionesFinales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    Anio = table.Column<int>(type: "integer", nullable: false),
                    Asistencia = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    PromedioGeneral = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: true),
                    Reprobadas = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Informe = table.Column<string>(type: "text", nullable: true),
                    VisionFamilia = table.Column<string>(type: "text", nullable: true),
                    InformePorId = table.Column<int>(type: "integer", nullable: true),
                    InformeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Resultado = table.Column<int>(type: "integer", nullable: true),
                    Motivo = table.Column<string>(type: "text", nullable: true),
                    ConsultaConsejo = table.Column<DateOnly>(type: "date", nullable: true),
                    OficioProvincial = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    DecididoPorId = table.Column<int>(type: "integer", nullable: true),
                    DecididoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PlanAcompanamiento = table.Column<string>(type: "text", nullable: true),
                    PlanUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SituacionesFinales", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SituacionesFinales_Estudiantes_EstudianteId",
                        column: x => x.EstudianteId,
                        principalTable: "Estudiantes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReglasPromocion_ColegioId",
                table: "ReglasPromocion",
                column: "ColegioId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SituacionesFinales_CursoId_Anio",
                table: "SituacionesFinales",
                columns: new[] { "CursoId", "Anio" });

            migrationBuilder.CreateIndex(
                name: "IX_SituacionesFinales_EstudianteId_Anio",
                table: "SituacionesFinales",
                columns: new[] { "EstudianteId", "Anio" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReglasPromocion");

            migrationBuilder.DropTable(
                name: "SituacionesFinales");
        }
    }
}
