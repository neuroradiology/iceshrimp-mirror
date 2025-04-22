using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace Iceshrimp.Backend.Core.Database.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(DatabaseContext))]
    [Migration("20250422064534_UserRegistrationApproval")]
    public partial class UserRegistrationApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "registrationApproved",
                table: "user",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "registrationReason",
                table: "user",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_registrationApproved_registrationReason",
                table: "user",
                columns: new[] { "registrationApproved", "registrationReason" });

            // Existing local users should be approved while remote users shouldn't have this value set at all
            migrationBuilder.Sql("UPDATE \"user\" SET \"registrationApproved\" = true WHERE \"host\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_user_registrationApproved_registrationReason",
                table: "user");

            migrationBuilder.DropColumn(
                name: "registrationApproved",
                table: "user");

            migrationBuilder.DropColumn(
                name: "registrationReason",
                table: "user");
        }
    }
}
