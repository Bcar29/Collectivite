using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Collectivite.Migrations
{
    /// <inheritdoc />
    public partial class AddEquilibragePrevisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CoefficientEquilibrage",
                table: "PrevisionGenereeLignes",
                type: "decimal(65,30)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EstVerrouillee",
                table: "PrevisionGenereeLignes",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "MontantAjuste",
                table: "PrevisionGenereeLignes",
                type: "decimal(65,30)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateEquilibrage",
                table: "PrevisionGenerations",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EquilibreePar",
                table: "PrevisionGenerations",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ResumeEquilibrage",
                table: "PrevisionGenerations",
                type: "text",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CoefficientEquilibrage",
                table: "PrevisionGenereeLignes");

            migrationBuilder.DropColumn(
                name: "EstVerrouillee",
                table: "PrevisionGenereeLignes");

            migrationBuilder.DropColumn(
                name: "MontantAjuste",
                table: "PrevisionGenereeLignes");

            migrationBuilder.DropColumn(
                name: "DateEquilibrage",
                table: "PrevisionGenerations");

            migrationBuilder.DropColumn(
                name: "EquilibreePar",
                table: "PrevisionGenerations");

            migrationBuilder.DropColumn(
                name: "ResumeEquilibrage",
                table: "PrevisionGenerations");
        }
    }
}
