using API.DTOs;
using API.Entities;
using API.Helpers;

namespace API.Interfaces
{
    public interface IAiMatchService
    {
        Task UpsertProfileVectorAsync(CreateProfileVectorDto profile);
        Task<PaginatedResult<Member>> GetAiMatchesAsync(MemberParams memberParams);

        Task UpdateProfilePhotoAsync(string userId, string imageUrl);
    }
}
