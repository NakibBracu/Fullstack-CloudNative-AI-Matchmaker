using API.DTOs.Payments;
using API.Entities;
using API.Helpers;

namespace API.Interfaces
{
    public interface IRefundRepository
    {
        void Add(RefundTicket ticket);
        Task<RefundTicket?> GetByTransactionIdAsync(Guid transactionId);
        Task<RefundTicket?> GetTicketWithTransactionAsync(Guid ticketId);
        Task<PaginatedResult<RefundTicket>> GetPendingTicketsAsync(RefundParams refundParams);
        
        }
}
