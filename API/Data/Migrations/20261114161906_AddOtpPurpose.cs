using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace API.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOtpPurpose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_OtpRateLimits",
                table: "OtpRateLimits");

            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "OtpRecords",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "OtpRateLimits",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OtpRateLimits",
                table: "OtpRateLimits",
                columns: new[] { "Email", "Purpose" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_OtpRateLimits",
                table: "OtpRateLimits");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "OtpRecords");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "OtpRateLimits");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OtpRateLimits",
                table: "OtpRateLimits",
                column: "Email");
        }
    }
}
