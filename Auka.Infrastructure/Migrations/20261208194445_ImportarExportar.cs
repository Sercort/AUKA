using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ImportarExportar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MovimientosDatos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    Accion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Que = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Alcance = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    Registros = table.Column<int>(type: "integer", nullable: false),
                    ConError = table.Column<int>(type: "integer", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Archivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Detalle = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientosDatos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosDatos_ColegioId_FechaUtc",
                table: "MovimientosDatos",
                columns: new[] { "ColegioId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosDatos_UsuarioId",
                table: "MovimientosDatos",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovimientosDatos");
        }
    }
}
