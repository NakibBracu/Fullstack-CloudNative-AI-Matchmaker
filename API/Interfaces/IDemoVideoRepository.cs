using API.Entities;

namespace API.Interfaces
{
    public interface IDemoVideoRepository
    {
        Task<IReadOnlyList<DemoVideo>> GetVideosAsync(bool publishedOnly);
        Task<DemoVideo?> GetByIdAsync(int id);
        void Add(DemoVideo video);
        void Remove(DemoVideo video);
    }
}
