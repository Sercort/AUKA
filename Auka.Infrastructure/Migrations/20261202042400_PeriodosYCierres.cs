using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PeriodosYCierres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AvisoFamilia",
                table: "ReglasPromocion",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Cierre");

            migrationBuilder.AddColumn<DateOnly>(
                name: "FinPeriodo1",
                table: "ReglasPromocion",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FinPeriodo2",
                table: "ReglasPromocion",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Regimen",
                table: "ReglasPromocion",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Semestral");

            migrationBuilder.CreateTable(
                name: "CierresPeriodo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    CursoId = table.Column<int>(type: "integer", nullable: false),
                    Anio = table.Column<int>(type: "integer", nullable: false),
                    Periodo = table.Column<int>(type: "integer", nullable: false),
                    Alumnos = table.Column<int>(type: "integer", nullable: false),
                    EnRiesgo = table.Column<int>(type: "integer", nullable: false),
                    CerradoPorId = table.Column<int>(type: "integer", nullable: false),
                    CerradoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CierresPeriodo", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CierresPeriodo_CursoId_Anio_Periodo",
                table: "CierresPeriodo",
                columns: new[] { "CursoId", "Anio", "Periodo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CierresPeriodo");

            migrationBuilder.DropColumn(
                name: "AvisoFamilia",
                table: "ReglasPromocion");

            migrationBuilder.DropColumn(
                name: "FinPeriodo1",
                table: "ReglasPromocion");

            migrationBuilder.DropColumn(
                name: "FinPeriodo2",
                table: "ReglasPromocion");

            migrationBuilder.DropColumn(
                name: "Regimen",
                table: "ReglasPromocion");
        }
    }
}
