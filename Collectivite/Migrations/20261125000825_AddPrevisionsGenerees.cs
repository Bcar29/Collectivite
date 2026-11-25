using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Collectivite.Migrations
{
    /// <inheritdoc />
    public partial class AddPrevisionsGenerees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PrevisionGenerations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ExerciceCibleId = table.Column<int>(type: "int", nullable: false),
                    DateReference = table.Column<DateOnly>(type: "date", nullable: false),
                    PoidsN1 = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    PoidsN2 = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    PoidsN3 = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    PoidsN4 = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    ResumeExercices = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Avertissements = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    CreePar = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DateCreation = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ModifiePar = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DateModification = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    AppliqueePar = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DateApplication = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrevisionGenerations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrevisionGenerations_Exercices_ExerciceCibleId",
                        column: x => x.ExerciceCibleId,
                        principalTable: "Exercices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PrevisionGenereeLignes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PrevisionGenerationId = table.Column<int>(type: "int", nullable: false),
                    NommenclatureId = table.Column<int>(type: "int", nullable: false),
                    CodeNomenclature = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IntituleNomenclature = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nature = table.Column<int>(type: "int", nullable: false),
                    Section = table.Column<int>(type: "int", nullable: false),
                    MontantPropose = table.Column<decimal>(type: "decimal(65,30)", nullable: true),
                    MontantRetenu = table.Column<decimal>(type: "decimal(65,30)", nullable: true),
                    MontantExistant = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    EstSelectionnee = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ForcerRemplacement = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    AlertesFlags = table.Column<int>(type: "int", nullable: false),
                    Alertes = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    MontantApplique = table.Column<decimal>(type: "decimal(65,30)", nullable: true),
                    BudgetLineId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrevisionGenereeLignes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrevisionGenereeLignes_Nommenclatures_NommenclatureId",
                        column: x => x.NommenclatureId,
                        principalTable: "Nommenclatures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrevisionGenereeLignes_PrevisionGenerations_PrevisionGenerat~",
                        column: x => x.PrevisionGenerationId,
                        principalTable: "PrevisionGenerations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PrevisionGenereeDetails",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PrevisionGenereeLigneId = table.Column<int>(type: "int", nullable: false),
                    Rang = table.Column<int>(type: "int", nullable: false),
                    Annee = table.Column<int>(type: "int", nullable: false),
                    ExerciceId = table.Column<int>(type: "int", nullable: true),
                    LibelleExercice = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EstDisponible = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    MotifIndisponibilite = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EstExcluParUtilisateur = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    MontantPrevision = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    MontantPrevuInitial = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    MontantRealiseConstate = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    MontantRealiseRetenu = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    Methode = table.Column<int>(type: "int", nullable: false),
                    CoefficientEstimation = table.Column<decimal>(type: "decimal(65,30)", nullable: true),
                    ValeurIntermediaire = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    PoidsNominal = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    PoidsNormalise = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    Contribution = table.Column<decimal>(type: "decimal(65,30)", nullable: false),
                    Commentaire = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrevisionGenereeDetails", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrevisionGenereeDetails_PrevisionGenereeLignes_PrevisionGene~",
                        column: x => x.PrevisionGenereeLigneId,
                        principalTable: "PrevisionGenereeLignes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PrevisionGenerations_ExerciceCibleId_DateCreation",
                table: "PrevisionGenerations",
                columns: new[] { "ExerciceCibleId", "DateCreation" });

            migrationBuilder.CreateIndex(
                name: "IX_PrevisionGenereeDetails_PrevisionGenereeLigneId",
                table: "PrevisionGenereeDetails",
                column: "PrevisionGenereeLigneId");

            migrationBuilder.CreateIndex(
                name: "IX_PrevisionGenereeLignes_NommenclatureId",
                table: "PrevisionGenereeLignes",
                column: "NommenclatureId");

            migrationBuilder.CreateIndex(
                name: "IX_PrevisionGenereeLignes_PrevisionGenerationId_NommenclatureId",
                table: "PrevisionGenereeLignes",
                columns: new[] { "PrevisionGenerationId", "NommenclatureId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PrevisionGenereeDetails");

            migrationBuilder.DropTable(
                name: "PrevisionGenereeLignes");

            migrationBuilder.DropTable(
                name: "PrevisionGenerations");
        }
    }
}
