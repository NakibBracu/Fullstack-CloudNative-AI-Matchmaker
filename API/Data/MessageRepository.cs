using System;
using API.DTOs;
using API.Entities;
using API.Extensions;
using API.Helpers;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace API.Data;

public class MessageRepository(AppDbContext context) : IMessageRepository
{
    public void AddGroup(Group group)
    {
        context.Groups.Add(group);
    }

    public void AddMessage(Message message)
    {
        context.Messages.Add(message);
    }

    public void DeleteMessage(Message message)
    {
        context.Messages.Remove(message);
    }

    public async Task<Connection?> GetConnection(string connectionId)
    {
        return await context.Connections.FindAsync(connectionId);
    }

    public async Task<Group?> GetGroupForConnection(string connectionId)
    {
        // return the group that has a connection with the given connectionId
        // as one to many relationship, we can use Include to load the connections and then filter by the connectionId
        return await context.Groups.Include( x => x.Connections).Where( x => x.Connections.Any( c => c.ConnectionId == connectionId)).FirstOrDefaultAsync();
    }

    public async Task<Message?> GetMessage(string messageId)
    {
        return await context.Messages.FindAsync(messageId);
    }

    public async Task<Group?> GetMessageGroup(string groupName)
    {
        // return the group with the given groupName and include its connections
        return await context.Groups.Include( x => x.Connections).FirstOrDefaultAsync( x => x.Name == groupName);
    }

    public async Task<PaginatedResult<MessageDto>> GetMessagesForMember(MessageParams messageParams)
    {
        var query = context.Messages.OrderByDescending(x => x.MessageSent).AsQueryable();//asnotracking can be added if we are not updating the messages

        query = messageParams.Container switch
        {
          "Outbox" => query.Where( x=> x.SenderId == messageParams.MemberId && x.SenderDeleted == false),
            _ => query.Where(x => x.RecipientId == messageParams.MemberId && x.RecipientDeleted == false)
        };

        var messageQuery = query.Select( MessageExtensions.ToDtoProjection());

        return await PaginationHelper.CreateAsync(messageQuery, messageParams.PageNumber, messageParams.PageSize);
    }

    public async Task<IReadOnlyList<MessageDto>> GetMessageThread(string currentMemberId, string recipientId)
    {
        await context.Messages.Where
        (
          x => x.RecipientId == currentMemberId && x.SenderId == recipientId && x.DateRead == null
        ).ExecuteUpdateAsync( setters => setters.SetProperty(m => m.DateRead, DateTime.UtcNow));
        
        return await context.Messages.Where
        
           ( x => (x.RecipientId == currentMemberId && x.RecipientDeleted == false && x.SenderId == recipientId) || (x.SenderId == currentMemberId && x.RecipientId == recipientId && x.SenderDeleted == false)).OrderBy( x=> x.MessageSent).Select(MessageExtensions.ToDtoProjection()).ToListAsync();
        

    }

    // Messages sent to this member that they haven't opened yet (opening a thread sets DateRead).
    public async Task<int> GetUnreadCount(string memberId)
    {
        return await context.Messages.CountAsync(x =>
            x.RecipientId == memberId && x.DateRead == null && x.RecipientDeleted == false);
    }

    public async Task RemoveConnection(string connectionId)
    {
        await context.Connections.Where( x => x.ConnectionId == connectionId).ExecuteDeleteAsync();
    }
}
