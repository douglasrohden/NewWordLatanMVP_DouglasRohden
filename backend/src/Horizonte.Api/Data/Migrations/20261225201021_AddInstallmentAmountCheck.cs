using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Horizonte.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInstallmentAmountCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Installments_Amount_Positive",
                table: "Installments",
                sql: "\"Amount\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Installments_Amount_Positive",
                table: "Installments");
        }
    }
}
