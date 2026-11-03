using API.Entities;

namespace API.Interfaces
{
    public interface ISupportTicketRepository
    {
        void AddTicket(SupportTicket ticket);
        Task<SupportTicket?> GetTicketByIdAsync(Guid id);
        Task<SupportTicket?> GetTicketByNumberAndKeyAsync(string ticketNumber, string key);
        Task<IEnumerable<SupportTicket>> GetOpenTicketsAsync();
    }
}
