using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Collectivite.Migrations
{
    /// <inheritdoc />
    public partial class AddIndexUniqueNumerosMandatFactureEB : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Mandats_NumeroMandat",
                table: "Mandats",
                column: "NumeroMandat",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Factures_NumeroFacture",
                table: "Factures",
                column: "NumeroFacture",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpressionBesoins_Numero",
                table: "ExpressionBesoins",
                column: "Numero",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Mandats_NumeroMandat",
                table: "Mandats");

            migrationBuilder.DropIndex(
                name: "IX_Factures_NumeroFacture",
                table: "Factures");

            migrationBuilder.DropIndex(
                name: "IX_ExpressionBesoins_Numero",
                table: "ExpressionBesoins");
        }
    }
}
