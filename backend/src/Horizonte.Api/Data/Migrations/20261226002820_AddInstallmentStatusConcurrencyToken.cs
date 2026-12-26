using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Horizonte.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInstallmentStatusConcurrencyToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No schema change: Installment.Status became a concurrency token, which only changes
            // the WHERE clause of the UPDATE. The migration keeps the model snapshot in step.

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
