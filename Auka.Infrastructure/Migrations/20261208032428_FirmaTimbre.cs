using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FirmaTimbre : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FirmaActualizadaUtc",
                table: "Usuarios",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirmaRuta",
                table: "Usuarios",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FirmanteId",
                table: "DocumentosEmitidos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TimbreRuta",
                table: "Colegios",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FirmaActualizadaUtc",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "FirmaRuta",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "FirmanteId",
                table: "DocumentosEmitidos");

            migrationBuilder.DropColumn(
                name: "TimbreRuta",
                table: "Colegios");
        }
    }
}
