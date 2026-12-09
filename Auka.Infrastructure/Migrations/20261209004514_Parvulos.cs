using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Parvulos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CursosPersonal",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    Funcion = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    QuitadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CursosPersonal", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CursosPersonal_Cursos_CursoId",
                        column: x => x.CursoId,
                        principalTable: "Cursos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CursosPersonal_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InformesParvulo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Periodo = table.Column<int>(type: "integer", nullable: false),
                    Anio = table.Column<int>(type: "integer", nullable: false),
                    Comentario = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PublicadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublicadoPorId = table.Column<int>(type: "integer", nullable: true),
                    ActualizadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InformesParvulo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LogrosParvulo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Periodo = table.Column<int>(type: "integer", nullable: false),
                    Anio = table.Column<int>(type: "integer", nullable: false),
                    Indicador = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Nivel = table.Column<int>(type: "integer", nullable: false),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false),
                    ActualizadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogrosParvulo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ObservacionesParvulo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Texto = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                    AvisarApoderado = table.Column<bool>(type: "boolean", nullable: false),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ObservacionesParvulo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ObservacionesParvulo_Estudiantes_EstudianteId",
                        column: x => x.EstudianteId,
                        principalTable: "Estudiantes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CursosPersonal_CursoId_Activo",
                table: "CursosPersonal",
                columns: new[] { "CursoId", "Activo" });

            migrationBuilder.CreateIndex(
                name: "IX_CursosPersonal_UsuarioId",
                table: "CursosPersonal",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_InformesParvulo_EstudianteId_Anio_Periodo",
                table: "InformesParvulo",
                columns: new[] { "EstudianteId", "Anio", "Periodo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogrosParvulo_EstudianteId_Anio_Periodo_Indicador",
                table: "LogrosParvulo",
                columns: new[] { "EstudianteId", "Anio", "Periodo", "Indicador" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ObservacionesParvulo_CursoId_Fecha",
                table: "ObservacionesParvulo",
                columns: new[] { "CursoId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_ObservacionesParvulo_EstudianteId",
                table: "ObservacionesParvulo",
                column: "EstudianteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CursosPersonal");

            migrationBuilder.DropTable(
                name: "InformesParvulo");

            migrationBuilder.DropTable(
                name: "LogrosParvulo");

            migrationBuilder.DropTable(
                name: "ObservacionesParvulo");
        }
    }
}
