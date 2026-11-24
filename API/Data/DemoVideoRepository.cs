using API.Entities;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace API.Data
{
    public class DemoVideoRepository(AppDbContext context) : IDemoVideoRepository
    {
        public async Task<IReadOnlyList<DemoVideo>> GetVideosAsync(bool publishedOnly)
        {
            var query = context.DemoVideos.AsNoTracking();
            if (publishedOnly) query = query.Where(v => v.IsPublished);

            return await query
                .OrderBy(v => v.DisplayOrder)
                .ThenBy(v => v.Id)
                .ToListAsync();
        }

        public async Task<DemoVideo?> GetByIdAsync(int id) => await context.DemoVideos.FindAsync(id);

        public void Add(DemoVideo video) => context.DemoVideos.Add(video);

        public void Remove(DemoVideo video) => context.DemoVideos.Remove(video);
    }
}
