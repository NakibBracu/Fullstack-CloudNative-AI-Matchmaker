namespace API.Interfaces
{
    public interface IUserBloomService
    {
        Task EnsureFilterExistsAsync();
        Task AddAsync(string email);
        Task<bool> MightContainAsync(string email);
    }
}
