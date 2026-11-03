using API.DTOs;
using API.Interfaces;

namespace API.Jobs
{
    public class ProfileIndexingJob(
    IAiMatchService aiMatchService,
    ILogger<ProfileIndexingJob> logger)
    {
        public async Task IndexUserProfileAsync(CreateProfileVectorDto profileDto)
        {
            logger.LogInformation(
                "Starting vector indexing job for UserId: {UserId} ({DisplayName}).",
                profileDto.UserId,
                profileDto.DisplayName);

            try
            {
                await aiMatchService.UpsertProfileVectorAsync(profileDto);

                logger.LogInformation(
                    "Successfully indexed profile vector in Qdrant for UserId: {UserId}.",
                    profileDto.UserId);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Failed to index profile vector in Qdrant for UserId: {UserId}. Retrying via background worker...",
                    profileDto.UserId);

                // Re-throw so Hangfire detects failure and triggers automatic retry policies
                throw;
            }
        }

        // Inside API/Jobs/ProfileIndexingJob.cs
        public async Task UpdateProfilePhotoAsync(string userId, string imageUrl)
        {
            // Calls the method we just fixed!
            await aiMatchService.UpdateProfilePhotoAsync(userId, imageUrl);
        }
    }
}
