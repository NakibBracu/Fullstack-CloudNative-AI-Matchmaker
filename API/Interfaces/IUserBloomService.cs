namespace API.Interfaces
{
    public interface IUserBloomService
    {
        Task EnsureFilterExistsAsync();
        /// <summary>Adds one email. Throws on failure so the calling Hangfire job retries.</summary>
        Task AddAsync(string email);
        /// <summary>
        /// Loads every email into the filter, then marks it ready. Throws on any failure,
        /// in which case the filter stays "not ready" and MightContainAsync keeps failing open.
        /// </summary>
        Task SeedAsync(IReadOnlyCollection<string> emails);
        Task<bool> MightContainAsync(string email);
    }
}
