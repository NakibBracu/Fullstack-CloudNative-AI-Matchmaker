namespace API.DTOs
{
    public class AdminDashboardParams
    {
        public string? Cursor { get; set; }
        public int PageSize { get; set; } = 10;
        public string? SearchTerm { get; set; }
        public string? OrderBy { get; set; } = "id"; // default sort
    }
}
