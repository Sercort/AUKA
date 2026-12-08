using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PruebasYBiblioteca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ItemsPrueba",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    PruebaId = table.Column<int>(type: "integer", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Instrucciones = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItemsPrueba", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LibrosDocente",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    DocenteId = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Ruta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    SubidoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LibrosDocente", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PreguntasPrueba",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    PruebaId = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<int>(type: "integer", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Enunciado = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Datos = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    Puntaje = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    Dificultad = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    ImagenRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Fuente = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PreguntasPrueba", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PruebasEscritas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    AsignaturaId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    EvaluacionId = table.Column<int>(type: "integer", nullable: true),
                    Titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Instrucciones = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: true),
                    Exigencia = table.Column<int>(type: "integer", nullable: false),
                    NotaMinima = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    NotaMaxima = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    NotaAprobacion = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                    MinutosDuracion = table.Column<int>(type: "integer", nullable: true),
                    CreadoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ModificadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PruebasEscritas", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ItemsPrueba_PruebaId",
                table: "ItemsPrueba",
                column: "PruebaId");

            migrationBuilder.CreateIndex(
                name: "IX_LibrosDocente_DocenteId",
                table: "LibrosDocente",
                column: "DocenteId");

            migrationBuilder.CreateIndex(
                name: "IX_PreguntasPrueba_ItemId",
                table: "PreguntasPrueba",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PreguntasPrueba_PruebaId",
                table: "PreguntasPrueba",
                column: "PruebaId");

            migrationBuilder.CreateIndex(
                name: "IX_PruebasEscritas_AsignaturaId",
                table: "PruebasEscritas",
                column: "AsignaturaId");

            migrationBuilder.CreateIndex(
                name: "IX_PruebasEscritas_CursoId",
                table: "PruebasEscritas",
                column: "CursoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItemsPrueba");

            migrationBuilder.DropTable(
                name: "LibrosDocente");

            migrationBuilder.DropTable(
                name: "PreguntasPrueba");

            migrationBuilder.DropTable(
                name: "PruebasEscritas");
        }
    }
}
