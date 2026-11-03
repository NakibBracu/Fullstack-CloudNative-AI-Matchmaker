using API.Entities;
using API.Enums;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace API.Data
{
    public class SupportTicketRepository(AppDbContext context) : ISupportTicketRepository
    {
        private readonly AppDbContext _context = context;

        public void AddTicket(SupportTicket ticket)
        {
            _context.SupportTickets.Add(ticket);
        }

        public async Task<SupportTicket?> GetTicketByIdAsync(Guid id)
        {
            return await _context.SupportTickets.FindAsync(id);
        }

        public async Task<SupportTicket?> GetTicketByNumberAndKeyAsync(string ticketNumber, string key)
        {
            return await _context.SupportTickets
                .FirstOrDefaultAsync(t => t.TicketNumber == ticketNumber && t.AccessToken == key);
        }

        public async Task<IEnumerable<SupportTicket>> GetOpenTicketsAsync()
        {
            return await _context.SupportTickets
                .Where(t => t.Status == TicketStatus.Open)
                .OrderBy(t => t.CreatedAt)
                .ToListAsync();
        }
    }
}
