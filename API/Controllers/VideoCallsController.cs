using API.DTOs;
using API.Extensions;
using API.Interfaces;
using API.SignalR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Authorize]
    public class VideoCallsController(
    IUnitOfWork uow,
    VideoCallTracker videoCalls,
    IJitsiTokenService jitsiTokens,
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

            // Checked here too (not only in the hub), so no call record or Jitsi token
            // is ever created for someone without VIP.
            if (!caller.IsVideoCallEnabled)
                return BadRequest("You need an active VIP subscription to make video calls.");

            if ((await PresenceTracker.GetConnectionsForUser(recipientId)).Count == 0)
                return BadRequest("This user is currently offline.");

            switch (videoCalls.TryStart(caller.Id, caller.DisplayName, recipient.Id, out var call))
            {
                case StartCallResult.CallerBusy:
                    return BadRequest("You already have a video call in progress.");
                case StartCallResult.RecipientBusy:
                    return BadRequest($"{recipient.DisplayName} is busy on another call.");
            }

            var result = new VideoCallDto
            {
                CallId = call!.CallId,
                RoomName = call.RoomName,
                CallerId = caller.Id,
                CallerDisplayName = caller.DisplayName,
                RecipientId = recipient.Id,
                JitsiToken = jitsiTokens.CreateRoomToken(call.RoomName, caller.Id, caller.DisplayName,
                    caller.ImageUrl)
            };

            logger.LogInformation(
                "Video call created. CallerId: {CallerId}, RecipientId: {RecipientId}, CallId: {CallId}",
                caller.Id,
                recipient.Id,
                call.CallId);

            return Ok(result);
        }
    }
}
