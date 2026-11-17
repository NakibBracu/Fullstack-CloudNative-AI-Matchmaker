using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace API.Data.Migrations
{
    /// <summary>
    /// Data-only migration (no schema change).
    ///
    /// 1. Google signups never set Member.Created / LastActive, so they were stored as
    ///    DateTime.MinValue ("0001-01-01 00:00:00"). The real signup time isn't stored
    ///    anywhere, so the best estimate is the member's earliest login, then LastActive.
    ///    Rows with neither are left alone (the metrics skip them).
    /// 2. Gender was free text. Lowercase and trim existing values so they match the
    ///    new validation ("male" / "female").
    ///
    /// SQLite stores DateTime as ISO text, so plain string comparison orders correctly.
    /// </summary>
    public partial class BackfillMemberCreatedAndGender : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE Members
                SET Created = COALESCE(
                    (SELECT MIN(h.LoggedInAtUtc) FROM UserLoginHistories h WHERE h.UserId = Members.Id),
                    CASE WHEN LastActive >= '0002-01-01' THEN LastActive END,
                    Created)
                WHERE Created < '0002-01-01';
                """);

            migrationBuilder.Sql("""
                UPDATE Members
                SET LastActive = Created
                WHERE LastActive < '0002-01-01' AND Created >= '0002-01-01';
                """);

            migrationBuilder.Sql("""
                UPDATE Members
                SET Gender = lower(trim(Gender))
                WHERE Gender <> lower(trim(Gender));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Data backfill only: the original placeholder values (0001-01-01, mixed-case
            // gender) were wrong, so there is nothing meaningful to restore.
        }
    }
}
