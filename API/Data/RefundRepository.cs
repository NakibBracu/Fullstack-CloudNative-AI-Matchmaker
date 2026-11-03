using API.DTOs.Payments;
using API.Entities;
using API.Helpers;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace API.Data
{
    public class RefundRepository(AppDbContext context) : IRefundRepository
    {
        public void Add(RefundTicket ticket)
        {
            context.RefundTickets.Add(ticket);
        }

        public async Task<RefundTicket?> GetByTransactionIdAsync(Guid transactionId)
        {
            return await context.RefundTickets
                .FirstOrDefaultAsync(t => t.PaymentTransactionId == transactionId);
        }

        public async Task<RefundTicket?> GetTicketWithTransactionAsync(Guid ticketId)
        {
            // Eager loading the Transaction using .Include() is critical here 
            // because the PaymentService needs to access ticket.Transaction.Amount 
            // and ticket.Transaction.ValId to send to SSLCommerz.
            return await context.RefundTickets
                .Include(t => t.Transaction)
                .FirstOrDefaultAsync(t => t.Id == ticketId);
        }

        public async Task<PaginatedResult<RefundTicket>> GetPendingTicketsAsync(RefundParams refundParams)
        {
            var query = context.RefundTickets
                .Include(t => t.Transaction)
                .Where(t => t.Status == "PENDING")
                .AsQueryable();

            // 1. Apply Search Term
            if (!string.IsNullOrEmpty(refundParams.SearchTerm))
            {
                var search = refundParams.SearchTerm.ToLower();
                query = query.Where(t =>
                    t.Transaction.TranId.ToLower().Contains(search) ||
                    t.Reason.ToLower().Contains(search) ||
                    t.Transaction.SubscriptionTier.ToLower().Contains(search)
                );
            }

            // 2. Apply Date Filter
            if (!string.IsNullOrEmpty(refundParams.DateRange))
            {
                var now = DateTime.UtcNow;
                query = refundParams.DateRange switch
                {
                    "today" => query.Where(t => t.RequestedAt >= now.Date),
                    "thisWeek" => query.Where(t => t.RequestedAt >= now.AddDays(-7)),
                    "thisMonth" => query.Where(t => t.RequestedAt >= now.AddDays(-30)),
                    _ => query
                };
            }

            query = query.OrderBy(t => t.RequestedAt);

            return await PaginationHelper.CreateAsync<RefundTicket>(
                query,
                refundParams.PageNumber,
                refundParams.PageSize);
        }
    }
}
