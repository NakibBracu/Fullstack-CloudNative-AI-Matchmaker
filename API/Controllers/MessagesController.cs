using API.DTOs;
using API.Entities;
using API.Extensions;
using API.Helpers;
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    // Every action needs the logged-in user. Without this, a missing/expired token reached the action,
    // GetMemberId() threw and the client got a 500 instead of a 401 (so it couldn't refresh and retry).
    [Authorize]
    public class MessagesController(IUnitOfWork uow) : BaseApiController
    {
        [HttpPost]
        public async Task<ActionResult<MessageDto>> CreateMessage(CreateMessageDto createMessageDto)
        {
            var sender = await uow.MemberRepository.GetMemberByIdAsync(User.GetMemberId());
            var recipient = await uow.MemberRepository.GetMemberByIdAsync(createMessageDto.RecipientId);

            if (recipient == null || sender == null || sender.Id == createMessageDto.RecipientId)
            return BadRequest("Cannot send this message to yourself");

            var message = new Message
            {
                SenderId = sender.Id,
                RecipientId = recipient.Id,
                Content = createMessageDto.Content
            };

            uow.MessageRepository.AddMessage(message);

            if (await uow.Complete())
            {
                return Ok(message.ToDto());
            }

            return BadRequest("Failed to send message");
        }

        [HttpGet]
        public async Task<ActionResult<PaginatedResult<MessageDto>>> GetMessagesByContainer([FromQuery] MessageParams messageParams)
        {
            messageParams.MemberId = User.GetMemberId();

            return await uow.MessageRepository.GetMessagesForMember(messageParams);      
        }

        // Read-only: used for the unread badge in the navbar and the "(3)" in the browser tab title.
        [HttpGet("unread-count")]
        public async Task<ActionResult<int>> GetUnreadCount()
        {
            return Ok(await uow.MessageRepository.GetUnreadCount(User.GetMemberId()));
        }

         [HttpGet("thread/{recipientId}")]
         public async Task<ActionResult<IReadOnlyList<MessageDto>>> GetMessageThread(string recipientId)
         {
            return Ok(await uow.MessageRepository.GetMessageThread(User.GetMemberId(), recipientId));
         }

            [HttpDelete("{id}")]
            public async Task<ActionResult> DeleteMessage(string id)
        {
            var memberId = User.GetMemberId();

            var message = await uow.MessageRepository.GetMessage(id);

            if (message == null) return BadRequest("Cannot delete this message");

            if (message.SenderId != memberId && message.RecipientId != memberId) return BadRequest("Cannot delete this message");//only the sender or recipient can delete the message

            if (message.SenderId == memberId) message.SenderDeleted = true;

            if (message.RecipientId == memberId) message.RecipientDeleted = true;

            if (message is { SenderDeleted: true, RecipientDeleted: true })
            {
                uow.MessageRepository.DeleteMessage(message);
            }

            if (await uow.Complete()) return Ok();

            return BadRequest("Problem deleting the message");
        }
    }
}
