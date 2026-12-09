using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AvisosParvulos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AvisosParvulo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Titulo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    FechaLimite = table.Column<DateOnly>(type: "date", nullable: true),
                    ArchivoRuta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ArchivoNombre = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CreadoPorId = table.Column<int>(type: "integer", nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisosParvulo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RespuestasAvisoParvulo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    AvisoId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    ApoderadoUsuarioId = table.Column<int>(type: "integer", nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Comentario = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RespondidoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RespuestasAvisoParvulo", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvisosParvulo_CursoId_Activo",
                table: "AvisosParvulo",
                columns: new[] { "CursoId", "Activo" });

            migrationBuilder.CreateIndex(
                name: "IX_RespuestasAvisoParvulo_AvisoId_EstudianteId",
                table: "RespuestasAvisoParvulo",
                columns: new[] { "AvisoId", "EstudianteId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AvisosParvulo");

            migrationBuilder.DropTable(
                name: "RespuestasAvisoParvulo");
        }
    }
}
