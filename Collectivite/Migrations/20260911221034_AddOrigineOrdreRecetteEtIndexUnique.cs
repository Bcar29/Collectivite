using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Collectivite.Migrations
{
    /// <inheritdoc />
    public partial class AddOrigineOrdreRecetteEtIndexUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Origine",
                table: "OrdreRecettes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_OrdreRecettes_NumeroOrdre",
                table: "OrdreRecettes",
                column: "NumeroOrdre",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrdreRecettes_NumeroOrdre",
                table: "OrdreRecettes");

            migrationBuilder.DropColumn(
                name: "Origine",
                table: "OrdreRecettes");
        }
    }
}
