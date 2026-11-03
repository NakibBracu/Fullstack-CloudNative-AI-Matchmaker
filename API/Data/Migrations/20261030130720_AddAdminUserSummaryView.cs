using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace API.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminUserSummaryView : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                CREATE VIEW vw_AdminUserSummary AS
                SELECT 
                    u.Id AS UserId,
                    u.DisplayName,
                    u.Email,
                    m.Created AS MemberSince,
                    (SELECT COUNT(*) FROM Photos p WHERE p.MemberId = u.Id) AS TotalPhotos,
                    (SELECT COUNT(*) FROM Messages m_sent WHERE m_sent.SenderId = u.Id) AS MessagesSent,
                    (SELECT COUNT(*) FROM Messages m_recv WHERE m_recv.RecipientId = u.Id) AS MessagesReceived,
                    (SELECT COUNT(*) FROM Likes l_src WHERE l_src.SourceMemberId = u.Id) AS LikesGiven,
                    (SELECT COUNT(*) FROM Likes l_tgt WHERE l_tgt.TargetMemberId = u.Id) AS LikesReceived,
                    (SELECT COUNT(*) FROM UserLoginHistories ulh WHERE ulh.UserId = u.Id) AS LoginRecords,
                    (SELECT COUNT(*) FROM AspNetUserRoles r WHERE r.UserId = u.Id) AS AssignedRoles
                FROM AspNetUsers u
                LEFT JOIN Members m ON u.Id = m.Id
            ");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // This allows you to rollback the migration safely
            migrationBuilder.Sql("DROP VIEW IF EXISTS vw_AdminUserSummary;");
        }
    }
}
