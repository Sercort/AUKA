using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Auka.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LeyKarinMochilas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EncargadoKarinId",
                table: "Colegios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RevisionCanalReclamo",
                table: "Colegios",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RevisionInformadoMineducFecha",
                table: "Colegios",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RevisionMochilasActiva",
                table: "Colegios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RevisionReglamentoDetalle",
                table: "Colegios",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RevisionReglamentoFecha",
                table: "Colegios",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AutorizadosRevision",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    Cargo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EquipoConvivencia = table.Column<bool>(type: "boolean", nullable: false),
                    CapacitacionFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    CapacitacionDetalle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutorizadosRevision", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DenunciasKarin",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    Folio = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RecibidaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EnPersona = table.Column<bool>(type: "boolean", nullable: false),
                    RegistradaPorId = table.Column<int>(type: "integer", nullable: false),
                    DenuncianteId = table.Column<int>(type: "integer", nullable: true),
                    DenuncianteNombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DenuncianteCargo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DenuncianteEsAfectado = table.Column<bool>(type: "boolean", nullable: false),
                    AfectadoNombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Origen = table.Column<int>(type: "integer", nullable: false),
                    DenunciadoUsuarioId = table.Column<int>(type: "integer", nullable: true),
                    DenunciadoNombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DenunciadoCargo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Tipo = table.Column<int>(type: "integer", nullable: false),
                    Hechos = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    FechasHechos = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Lugar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Testigos = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Estado = table.Column<int>(type: "integer", nullable: false),
                    Medidas = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    MedidasDetalle = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    MedidasUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InvestigaColegio = table.Column<bool>(type: "boolean", nullable: true),
                    DecisionUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AvisoDtFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    Investigador = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Conclusiones = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    MedidasCorrectivas = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    InformeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EnvioDtFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    PronunciamientoDtFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    MedidasFinales = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    MedidasFinalesFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    InformadoPartesFecha = table.Column<DateOnly>(type: "date", nullable: true),
                    CerradaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimoRecordatorioUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DenunciasKarin", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DenunciasKarinArchivos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    DenunciaId = table.Column<int>(type: "integer", nullable: false),
                    Ruta = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    SubidoPorId = table.Column<int>(type: "integer", nullable: false),
                    Utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DenunciasKarinArchivos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DenunciasKarinNotas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    DenunciaId = table.Column<int>(type: "integer", nullable: false),
                    AutorId = table.Column<int>(type: "integer", nullable: false),
                    Utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Texto = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DenunciasKarinNotas", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "HallazgosRevision",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    RevisionGeneralId = table.Column<int>(type: "integer", nullable: true),
                    RevisionExcepcionalId = table.Column<int>(type: "integer", nullable: true),
                    Categoria = table.Column<int>(type: "integer", nullable: false),
                    Cantidad = table.Column<int>(type: "integer", nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HallazgosRevision", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RevisionesExcepcionales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    EstudianteId = table.Column<int>(type: "integer", nullable: false),
                    InicioUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TerminoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Lugar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Motivos = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    Adulto1Id = table.Column<int>(type: "integer", nullable: false),
                    Adulto2Id = table.Column<int>(type: "integer", nullable: false),
                    NeeAcreditada = table.Column<bool>(type: "boolean", nullable: false),
                    ProfesionalApoyo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    OposicionProfesional = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Resultado = table.Column<int>(type: "integer", nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    ApoderadoAvisadoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DenunciaInstitucion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    DenunciaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DenunciaDetalle = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Camino = table.Column<int>(type: "integer", nullable: false),
                    OtroAdulto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    InformadoOlnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CopiaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevisionesExcepcionales", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RevisionesGenerales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ColegioId = table.Column<int>(type: "integer", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Cursos = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Criterio = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Personal = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    HuboHallazgos = table.Column<bool>(type: "boolean", nullable: false),
                    Resultado = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevisionesGenerales", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutorizadosRevision_ColegioId_UsuarioId",
                table: "AutorizadosRevision",
                columns: new[] { "ColegioId", "UsuarioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DenunciasKarin_ColegioId_Folio",
                table: "DenunciasKarin",
                columns: new[] { "ColegioId", "Folio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DenunciasKarin_Estado_RecibidaUtc",
                table: "DenunciasKarin",
                columns: new[] { "Estado", "RecibidaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DenunciasKarinArchivos_DenunciaId",
                table: "DenunciasKarinArchivos",
                column: "DenunciaId");

            migrationBuilder.CreateIndex(
                name: "IX_DenunciasKarinNotas_DenunciaId",
                table: "DenunciasKarinNotas",
                column: "DenunciaId");

            migrationBuilder.CreateIndex(
                name: "IX_HallazgosRevision_Utc",
                table: "HallazgosRevision",
                column: "Utc");

            migrationBuilder.CreateIndex(
                name: "IX_RevisionesExcepcionales_EstudianteId",
                table: "RevisionesExcepcionales",
                column: "EstudianteId");

            migrationBuilder.CreateIndex(
                name: "IX_RevisionesExcepcionales_InicioUtc",
                table: "RevisionesExcepcionales",
                column: "InicioUtc");

            migrationBuilder.CreateIndex(
                name: "IX_RevisionesGenerales_FechaUtc",
                table: "RevisionesGenerales",
                column: "FechaUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutorizadosRevision");

            migrationBuilder.DropTable(
                name: "DenunciasKarin");

            migrationBuilder.DropTable(
                name: "DenunciasKarinArchivos");

            migrationBuilder.DropTable(
                name: "DenunciasKarinNotas");

            migrationBuilder.DropTable(
                name: "HallazgosRevision");

            migrationBuilder.DropTable(
                name: "RevisionesExcepcionales");

            migrationBuilder.DropTable(
                name: "RevisionesGenerales");

            migrationBuilder.DropColumn(
                name: "EncargadoKarinId",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "RevisionCanalReclamo",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "RevisionInformadoMineducFecha",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "RevisionMochilasActiva",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "RevisionReglamentoDetalle",
                table: "Colegios");

            migrationBuilder.DropColumn(
                name: "RevisionReglamentoFecha",
                table: "Colegios");
        }
    }
}
