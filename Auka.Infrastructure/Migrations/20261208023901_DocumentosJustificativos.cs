using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DocumentosJustificativos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DiasJustificativo",
                table: "Colegios",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "LogoRuta",
                table: "Colegios",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rbd",
                table: "Colegios",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentosEmitidos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NombreAlumno = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    RutAlumno = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Curso = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Anio = table.Column<int>(type: "integer", nullable: false),
                    EmitidoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    VenceUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EmitidoPorId = table.Column<int>(type: "integer", nullable: false),
                    Anulado = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentosEmitidos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Justificativos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Desde = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Hasta = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ArchivoRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ArchivoNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EnviadoPorId = table.Column<int>(type: "integer", nullable: false),
                    EnviadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    RevisadoPorId = table.Column<int>(type: "integer", nullable: true),
                    RevisadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Respuesta = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Justificativos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosEmitidos_Codigo",
                table: "DocumentosEmitidos",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosEmitidos_EstudianteId",
                table: "DocumentosEmitidos",
                column: "EstudianteId");

            migrationBuilder.CreateIndex(
                name: "IX_Justificativos_Estado_EnviadoUtc",
                table: "Justificativos",
                columns: new[] { "Estado", "EnviadoUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Justificativos_EstudianteId",
                table: "Justificativos",
                column: "EstudianteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentosEmitidos");

            migrationBuilder.DropTable(
                name: "Justificativos");

            migrationBuilder.DropColumn(
                name: "DiasJustificativo",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "LogoRuta",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "Rbd",
                table: "Colegios");
        }
    }
}
