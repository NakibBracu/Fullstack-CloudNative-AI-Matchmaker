namespace API.Helpers
{
    // The generic wrapper for the response
    public class CursorPaginatedResult<T>
    {
        public string? NextCursor { get; set; }
        public List<T> Items { get; set; } = [];
    }
}
