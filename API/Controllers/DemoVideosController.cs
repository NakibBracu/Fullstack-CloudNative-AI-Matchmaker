using API.DTOs;
using API.Entities;
using API.Helpers;
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    // Plain ControllerBase (not BaseApiController) because the public list is anonymous
    // and LogUserActivity expects an authenticated member.
    [Route("api/demo-videos")]
    [ApiController]
    public class DemoVideosController(IUnitOfWork uow) : ControllerBase
    {
        // GET api/demo-videos — public, published videos only
        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<DemoVideoDto>>> GetPublished()
        {
            var videos = await uow.DemoVideoRepository.GetVideosAsync(publishedOnly: true);
            return Ok(videos.Select(ToDto));
        }

        // GET api/demo-videos/all — admin, includes drafts
        [Authorize(Policy = "RequireAdminRole")]
        [HttpGet("all")]
        public async Task<ActionResult<IEnumerable<DemoVideoDto>>> GetAll()
        {
            var videos = await uow.DemoVideoRepository.GetVideosAsync(publishedOnly: false);
            return Ok(videos.Select(ToDto));
        }

        [Authorize(Policy = "RequireAdminRole")]
        [HttpPost]
        public async Task<ActionResult<DemoVideoDto>> Create(UpsertDemoVideoDto dto)
        {
            var videoId = YouTubeHelper.ExtractVideoId(dto.YouTubeUrl);
            if (videoId == null) return BadRequest("That doesn't look like a valid YouTube link or video id.");

            var video = new DemoVideo
            {
                Title = dto.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
                YouTubeVideoId = videoId,
                DisplayOrder = dto.DisplayOrder,
                IsPublished = dto.IsPublished
            };

            uow.DemoVideoRepository.Add(video);
            if (!await uow.Complete()) return BadRequest("Failed to add video");

            return Ok(ToDto(video));
        }

        [Authorize(Policy = "RequireAdminRole")]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<DemoVideoDto>> Update(int id, UpsertDemoVideoDto dto)
        {
            var video = await uow.DemoVideoRepository.GetByIdAsync(id);
            if (video == null) return NotFound();

            var videoId = YouTubeHelper.ExtractVideoId(dto.YouTubeUrl);
            if (videoId == null) return BadRequest("That doesn't look like a valid YouTube link or video id.");

            video.Title = dto.Title.Trim();
            video.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            video.YouTubeVideoId = videoId;
            video.DisplayOrder = dto.DisplayOrder;
            video.IsPublished = dto.IsPublished;

            // Saving an unchanged form is not an error
            if (uow.HasChanges() && !await uow.Complete()) return BadRequest("Failed to update video");

            return Ok(ToDto(video));
        }

        [Authorize(Policy = "RequireAdminRole")]
        [HttpDelete("{id:int}")]
        public async Task<ActionResult> Delete(int id)
        {
            var video = await uow.DemoVideoRepository.GetByIdAsync(id);
            if (video == null) return NotFound();

            uow.DemoVideoRepository.Remove(video);
            if (!await uow.Complete()) return BadRequest("Failed to delete video");

            return NoContent();
        }

        private static DemoVideoDto ToDto(DemoVideo v) =>
            new(v.Id, v.Title, v.Description, v.YouTubeVideoId, v.DisplayOrder, v.IsPublished, v.CreatedAt);
    }
}
