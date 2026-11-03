namespace API.Helpers
{
    public class CursorParams
    {
        private const int MaxPageSize = 50;
        private int _pageSize = 10;

        public int PageSize
        {
            get => _pageSize;
            set => _pageSize = value > MaxPageSize ? MaxPageSize : value;
        }

        // The cursor acts as the bookmark. It will be null on the first request.
        public string? Cursor { get; set; }
    }

}
