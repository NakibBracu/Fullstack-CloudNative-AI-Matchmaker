namespace API.DTOs
{
    public class AdminStatsDto
    {
        public int TotalUsers { get; set; }
        public int OnlineUsers { get; set; }
        public int OfflineUsers { get; set; }
        public decimal MonthlyRevenue { get; set; }
    }
}
