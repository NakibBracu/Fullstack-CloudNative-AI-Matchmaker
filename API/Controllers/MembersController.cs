using API.DTOs;
using API.Entities;
using API.Extensions;
using API.Filters;
using API.Helpers;
using API.Interfaces;
using API.Jobs;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using StackExchange.Redis;

namespace API.Controllers
{

    [Authorize]
    public class MembersController(IUnitOfWork uow,
        IPhotoService photoService, IAiMatchService aiMatchService, 
        IBackgroundJobClient backgroundJobClient,
        ILogger<MembersController> logger
        ) : BaseApiController
    {
        [HttpGet] //http://localhost:5200/api/GetMembers
        public async Task<ActionResult<IReadOnlyList<Member>>> GetMembers([FromQuery] MemberParams memberParams)
        {
            memberParams.CurrentMemberId = User.GetMemberId();
            return Ok(await uow.MemberRepository.GetMembersAsync(memberParams));
        }

        // ---------------------------------------------------------
        // 2. NEW ENDPOINT (Specifically for the AI Showcase)
        // ---------------------------------------------------------
        [HttpGet("ai-matches")]
        public async Task<ActionResult<PaginatedResult<Member>>> GetAiMatches(
             [FromQuery] MemberParams memberParams,
             [FromServices] IConnectionMultiplexer redis,
             [FromServices] IMemoryCache memoryCache)
        {
            var userId = User.GetMemberId();
            memberParams.CurrentMemberId = userId;

            if (string.IsNullOrWhiteSpace(memberParams.Prompt)) return BadRequest("An AI search prompt is required.");

            if (memberParams.Prompt.Length > 200)
                return BadRequest("Search prompt cannot exceed 200 characters.");

            int dailyLimit = 3;
            long currentUsage = 0;
            string limitKey = $"ai_limit:{userId}:{DateTime.UtcNow:yyyyMMdd}";
            bool isRedisUp = true;

            try
            {
                var db = redis.GetDatabase();
                currentUsage = await db.StringIncrementAsync(limitKey);
                if (currentUsage == 1) await db.KeyExpireAsync(limitKey, TimeSpan.FromHours(24));
            }
            catch (RedisConnectionException)
            {
                isRedisUp = false; // Redis is down, use MemoryCache fallback
                currentUsage = memoryCache.GetOrCreate(limitKey, entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);
                    return 0L;
                }) + 1;
                memoryCache.Set(limitKey, currentUsage);
            }

            if (currentUsage > dailyLimit) return StatusCode(403, new { message = $"Daily limit of {dailyLimit} free AI searches reached." });

            try
            {
                // Only a successful search uses up a token. Embedding failures (HttpRequestException -> 502)
                // and Qdrant/other failures (-> 503) are refunded below. There is no SQL fallback.
                var members = await aiMatchService.GetAiMatchesAsync(memberParams);
                Response.Headers.Append("X-Remaining-AI-Searches", (dailyLimit - currentUsage).ToString());
                return Ok(members);
            }
            catch (HttpRequestException)
            {
                // Refund token ONLY if Gemini itself fails
                if (isRedisUp) try { await redis.GetDatabase().StringDecrementAsync(limitKey); } catch { }
                else memoryCache.Set(limitKey, Math.Max(0, currentUsage - 1));

                // Attach header representing the refunded amount
                long remaining = dailyLimit - (currentUsage - 1);
                Response.Headers.Append("X-Remaining-AI-Searches", remaining.ToString());

                return StatusCode(502, new { message = "The AI provider is currently unreachable. Please try again shortly." });
            }
            catch (Exception ex)
            {
                // Refund token since the search failed entirely
                if (isRedisUp) try { await redis.GetDatabase().StringDecrementAsync(limitKey); } catch { }
                else memoryCache.Set(limitKey, Math.Max(0, currentUsage - 1));

                // Attach header representing the refunded amount
                long remaining = dailyLimit - (currentUsage - 1);
                Response.Headers.Append("X-Remaining-AI-Searches", remaining.ToString());

                return StatusCode(503, new { message = "AI matching is temporarily unavailable. We are working to restore it." });
            }
        }

        // ---------------------------------------------------------
        // 3. TESTING ENDPOINT (To seed the Vector DB initially)
        // ---------------------------------------------------------
        [HttpPost("sync-to-qdrant")] // http://localhost:5200/api/members/sync-to-qdrant
        [Idempotent]
        public async Task<ActionResult> SyncProfilesToQdrant()
        {
            var members = await uow.MemberRepository.GetMembersAsync(new MemberParams
            {
                PageSize = 1000 // Grab existing SQL users
            });

            foreach (var member in members.Items)
            {
                var dto = new DTOs.CreateProfileVectorDto
                {
                    UserId = member.Id,
                    Gender = member.Gender,
                    Age = DateTime.Today.Year - member.DateOfBirth.Year,
                    DisplayName = member.DisplayName,

                    // Now perfectly matching your actual Member class!
                    Description = member.Description ?? "",
                    City = member.City,
                    Country = member.Country,
                    // Grab the image URL from your SQL entity
                    ImageUrl = member.ImageUrl
                };

                await aiMatchService.UpsertProfileVectorAsync(dto);
            }

            return Ok("Successfully vectorized and synced SQL members to Qdrant!");
        }


        [HttpGet("{id}")] //http://localhost:5200/api/GetMember/bob-id
        public async Task<ActionResult<Member>> GetMember(string Id)
        {
            var member = await uow.MemberRepository.GetMemberByIdAsync(Id);
            if (member is null) return NotFound();
            return member;
        }

        [HttpGet("{id}/photos")]
        public async Task<ActionResult<IReadOnlyList<Photo>>> GetMemberPhotos(string id)
        {
            return Ok(await uow.MemberRepository.GetPhotosForMemberAsync(id));
        }

        [HttpGet("unApprovedphotos")]
        public async Task<ActionResult<IReadOnlyList<Photo>>> GetMemberUnApprovedPhotos()
        {
            return Ok(await uow.MemberRepository.GetUnApprovedPhotos());
        }

        [HttpPut]
        [Idempotent]
        public async Task<ActionResult> UpdateMember(MemberUpdateDto memberUpdateDto)
        {
            var memberId = User.GetMemberId();

            if (memberId == null) return BadRequest("Oops - member id is not found on token");

            // var member = await uow.MemberRepository.GetMemberByIdAsync(memberId);

            var member = await uow.MemberRepository.GetMemberForUpdate(memberId);

            if (member is null) return BadRequest("Could not Get Member");

            member.DisplayName = memberUpdateDto.DisplayName ?? member.DisplayName;
            member.Description = memberUpdateDto.Description ?? member.Description;
            member.City = memberUpdateDto.City ?? member.City;
            member.Country = memberUpdateDto.Country ?? member.Country;

            member.User.DisplayName = memberUpdateDto.DisplayName ?? member.User.DisplayName;

            uow.MemberRepository.Update(member);//optional

            if (await uow.Complete())
            {
                // Re-index the AI match vector so bio/name/location edits are searchable.
                // Runs in the background (Hangfire retries on failure) so the update stays fast.
                backgroundJobClient.Enqueue<ProfileIndexingJob>(
                    job => job.IndexUserProfileAsync(new CreateProfileVectorDto
                    {
                        UserId = member.Id,
                        DisplayName = member.DisplayName,
                        Gender = member.Gender,
                        Age = member.DateOfBirth.CalculateAge(),
                        City = member.City,
                        Country = member.Country,
                        Description = member.Description ?? string.Empty,
                        ImageUrl = member.ImageUrl
                    }));

                return NoContent();
            }

            return BadRequest("Failed to update member");

        }

        [HttpPost("add-photo")]
        [Idempotent]
        public async Task<ActionResult<Photo>> AddPhoto([FromForm] IFormFile file)
        {
            // 1. Initial Validation
            if (file == null || file.Length == 0) return BadRequest("No file uploaded.");
            if (file.Length > 5 * 1024 * 1024) return BadRequest("File size cannot exceed 5MB.");

            // Expanded to allow other formats that ImageSharp can read and convert to WebP
            var allowedTypes = new[] { "image/jpeg", "image/png", "image/webp", "image/gif", "image/bmp", "image/tiff" };
            if (!allowedTypes.Contains(file.ContentType.ToLower()))
                return BadRequest("Invalid file type.");

            var member = await uow.MemberRepository.GetMemberForUpdate(User.GetMemberId());
            if (member is null) return BadRequest("Can not Update Member");

            if (member.Photos.Count >= 3)
            {
                return BadRequest("You have reached the maximum limit of 3 photos. Please delete one before uploading another.");
            }

            // 2.1 Convert and Compress Image
            using var inStream = new MemoryStream();
            await file.CopyToAsync(inStream);
            inStream.Position = 0;

            Image image;
            try
            {
                // ImageSharp auto-detects the format here
                image = await Image.LoadAsync(inStream);
            }
            catch (UnknownImageFormatException)
            {
                // This catches unsupported formats (like .heic, .avif) or corrupted files 
                // and returns a friendly 400 instead of a 500 Server Error.
                return BadRequest("The uploaded file is not a supported image format.");
            }
            catch (Exception)
            {
                return BadRequest("There was an error processing the image.");
            }

            // Ensure the image is disposed properly after processing
            using (image)
            {
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(1200, 0),
                    Mode = ResizeMode.Max
                }));

                using var outStream = new MemoryStream();

                // Encode everything to WebP
                await image.SaveAsWebpAsync(outStream, new WebpEncoder { Quality = 80 });
                outStream.Position = 0;

                // 3. Upload the compressed stream to Cloudinary
                var result = await photoService.UploadPhotoStreamAsync(outStream, $"{Guid.NewGuid()}.webp");

                if (result.Error != null) return BadRequest(result.Error.Message);

                // 4. Save to Database
                var photo = new Photo
                {
                    Url = result.SecureUrl.AbsoluteUri,
                    PublicId = result.PublicId,
                    MemberId = User.GetMemberId()
                };

                if (member.ImageUrl == null)
                {
                    member.ImageUrl = photo.Url;
                    member.User.ImageUrl = photo.Url;
                }

                member.Photos.Add(photo);

                if (await uow.Complete())
                {
                    if (member.ImageUrl == photo.Url)
                    {
                        backgroundJobClient.Enqueue<ProfileIndexingJob>(job =>
                            job.UpdateProfilePhotoAsync(member.Id.ToString(), photo.Url));
                    }

                    return photo;
                }
            }

            return BadRequest("Problem adding photo");
        }

        [HttpPut("set-main-photo/{photoId}")]
        [Idempotent]
        public async Task<ActionResult> SetMainPhoto(int photoId)
        {
            var member = await uow.MemberRepository.GetMemberForUpdate(User.GetMemberId());

            if (member is null) return BadRequest("Can not get member from token");

            var photo = member.Photos.SingleOrDefault(x => x.Id == photoId);

            if (member.ImageUrl == photo?.Url || photo == null)
            {
                return BadRequest("Can not set this as main image");
            }

            member.ImageUrl = photo.Url;
            member.User.ImageUrl = photo.Url;

            if (await uow.Complete())
            {
                // Fire-and-forget: Qdrant payload is updated in the background!
                // Ensure you pass the exact UserId string that was used during Registration
                backgroundJobClient.Enqueue<ProfileIndexingJob>(job =>
                    job.UpdateProfilePhotoAsync(member.Id.ToString(), photo.Url));
                return NoContent();
            }


            return BadRequest("Failed to set main photo");

        }

        [HttpDelete("delete-photo/{photoId}")]
        [Idempotent]
        public async Task<ActionResult> DeletePhoto(int photoId)
        {
            var member = await uow.MemberRepository.GetMemberForUpdate(User.GetMemberId());

            if (member is null) return BadRequest("Can not get member from token");

            var photo = member.Photos.SingleOrDefault(x => x.Id == photoId);

            if (photo == null || photo.Url == member.ImageUrl)
            {
                return BadRequest("Can not delete this photo");
            }

            if (photo.PublicId != null)
            {
                var result = await photoService.DeletePhotoAsync(photo.PublicId);
                if (result.Error != null) return BadRequest(result.Error.Message);
            }

            member.Photos.Remove(photo);

            if (await uow.Complete()) return Ok();

            return BadRequest("Failed to delete photo");

        }

        [Authorize(Roles = "Admin,Moderator")]
        [HttpDelete("admin-delete-photo/{photoId}")]
        [Idempotent]
        public async Task<ActionResult> AdminDeletePhoto(int photoId)
        {
            // Find photo directly by photoId
            var photo = await uow.MemberRepository
                .GetPhotoByIdAsync(photoId);

            if (photo is null)
                return NotFound("Photo not found");

            // Do not allow deleting the main profile photo
            if (photo.Member.ImageUrl == photo.Url)
            {
                return BadRequest("Can not delete the main photo");
            }

            // Delete from Cloudinary
            if (photo.PublicId != null)
            {
                var result = await photoService.DeletePhotoAsync(photo.PublicId);

                if (result.Error != null)
                    return BadRequest(result.Error.Message);
            }

            // Remove from database
            uow.MemberRepository.RemovePhoto(photo);

            if (await uow.Complete())
                return Ok();

            return BadRequest("Failed to delete photo");
        }


        [Authorize(Roles = "Admin,Moderator")]
        [HttpPut("admin-moderator-approve-photo/{photoId}")]
        [Idempotent]
        public async Task<ActionResult> AdminOrModeratorApprovePhoto(int photoId)
        {
            var photo = await uow.MemberRepository
                .GetPhotoByIdAsync(photoId);

            if (photo is null)
                return NotFound(new
                {
                    success = false,
                    message = "Photo not found"
                });

            if (photo.IsApproved)
                return BadRequest(new
                {
                    success = false,
                    message = "Photo is already approved"
                });

            photo.IsApproved = true;

            if (await uow.Complete())
            {
                // NEW: If the approved photo is the user's main image, sync it to Qdrant
                if (photo.Member.ImageUrl == photo.Url)
                {
                    backgroundJobClient.Enqueue<ProfileIndexingJob>(job =>
                        job.UpdateProfilePhotoAsync(photo.MemberId, photo.Url));
                }

                return Ok(new
                {
                    success = true,
                    message = "Photo approved successfully"
                });
            }

            return BadRequest(new
            {
                success = false,
                message = "Failed to approve photo"
            });
        }
    }


}
