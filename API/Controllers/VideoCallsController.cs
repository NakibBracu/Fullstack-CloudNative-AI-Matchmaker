using API.DTOs;
using API.Extensions;
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Authorize]
    public class VideoCallsController(
    IUnitOfWork uow,
    ILogger<VideoCallsController> logger) : BaseApiController
    {
        [HttpPost("{recipientId}")]
        public async Task<ActionResult<VideoCallDto>> StartVideoCall(string recipientId)
        {
            var callerId = User.GetMemberId();

            if (string.IsNullOrEmpty(callerId))
                return Unauthorized();

            if (callerId == recipientId)
                return BadRequest("You cannot call yourself.");

            var caller = await uow.MemberRepository.GetMemberByIdAsync(callerId);
            var recipient = await uow.MemberRepository.GetMemberByIdAsync(recipientId);

            if (caller == null)
                return NotFound("Caller profile not found.");

            if (recipient == null)
                return NotFound("Recipient not found.");

            var callId = Guid.NewGuid().ToString("N");

            var roomName = $"matchmaking-call-{callId}";

            var result = new VideoCallDto
            {
                CallId = callId,
                RoomName = roomName,
                CallerId = caller.Id,
                CallerDisplayName = caller.DisplayName,
                RecipientId = recipient.Id
            };

            logger.LogInformation(
                "Video call created. CallerId: {CallerId}, RecipientId: {RecipientId}, CallId: {CallId}",
                caller.Id,
                recipient.Id,
                callId);

            return Ok(result);
        }
    }
}
