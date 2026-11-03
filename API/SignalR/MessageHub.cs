using API.DTOs;
using API.Entities;
using API.Extensions;
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace API.SignalR
{
    [Authorize]
    public class MessageHub(
        IUnitOfWork uow,
        IHubContext<PresenceHub> presenceHub) : Hub
    {
        // ============================================================
        // CHAT CONNECTION
        // ============================================================

        public override async Task OnConnectedAsync()
        {
            var httpContext = Context.GetHttpContext();

            var otherUser =
                httpContext?.Request?.Query["userId"].ToString()
                ?? throw new HubException("Other user is not found");

            var groupName =
                GetGroupName(GetUserId(), otherUser);

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                groupName);

            await AddToGroup(groupName);

            var messages =
                await uow.MessageRepository
                    .GetMessageThread(
                        GetUserId(),
                        otherUser);

            await Clients.Group(groupName)
                .SendAsync(
                    "ReceiveMessageThread",
                    messages);
        }

        // ============================================================
        // CHAT
        // ============================================================

        public async Task SendMessage(
            CreateMessageDto createMessageDto)
        {
            if (string.IsNullOrWhiteSpace(createMessageDto.Content))
            {
                throw new HubException("Message content cannot be empty.");
            }

            var sender =
                await uow.MemberRepository
                    .GetMemberByIdAsync(GetUserId());

            var recipient =
                await uow.MemberRepository
                    .GetMemberByIdAsync(
                        createMessageDto.RecipientId);

            if (
                recipient == null ||
                sender == null ||
                sender.Id == createMessageDto.RecipientId)
            {
                throw new HubException(
                    "Cannot send this message to yourself");
            }

            var message = new Message
            {
                SenderId = sender.Id,
                RecipientId = recipient.Id,
                Content = createMessageDto.Content
            };

            var groupName =
                GetGroupName(
                    sender.Id,
                    recipient.Id);

            var group =
                await uow.MessageRepository
                    .GetMessageGroup(groupName);

            var userInGroup =
                group != null &&
                group.Connections.Any(
                    c => c.UserId == recipient.Id);

            if (userInGroup)
            {
                message.DateRead = DateTime.UtcNow;
            }

            uow.MessageRepository.AddMessage(message);

            if (await uow.Complete())
            {
                await Clients.Group(groupName)
                    .SendAsync(
                        "NewMessage",
                        message.ToDto());

                var connections =
                    await PresenceTracker
                        .GetConnectionsForUser(
                            recipient.Id);

                if (
                    connections != null &&
                    connections.Count > 0 &&
                    !userInGroup)
                {
                    await presenceHub.Clients
                        .Clients(connections)
                        .SendAsync(
                            "NewMessageReceived",
                            message.ToDto());
                }
            }
        }

        // ============================================================
        // CONNECTION MANAGEMENT
        // ============================================================

        public override async Task OnDisconnectedAsync(
            Exception? exception)
        {
            await uow.MessageRepository
                .RemoveConnection(
                    Context.ConnectionId);

            await base.OnDisconnectedAsync(exception);
        }

        public async Task<bool> AddToGroup(
            string groupName)
        {
            var group =
                await uow.MessageRepository
                    .GetMessageGroup(groupName);

            var connection =
                new Connection(
                    Context.ConnectionId,
                    GetUserId());

            if (group == null)
            {
                group = new Group(groupName);

                uow.MessageRepository
                    .AddGroup(group);
            }

            group.Connections.Add(connection);

            return await uow.Complete();
        }

        // ============================================================
        // HELPERS
        // ============================================================

        private static string GetGroupName(
            string? caller,
            string? otherUser)
        {
            var stringCompare =
                string.CompareOrdinal(
                    caller,
                    otherUser) < 0;

            return stringCompare
                ? $"{caller}-{otherUser}"
                : $"{otherUser}-{caller}";
        }

        private string GetUserId() =>
            Context.User?.GetMemberId()
            ?? throw new InvalidOperationException(
                "User ID not found in claims.");
    }
}