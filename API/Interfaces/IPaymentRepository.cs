using API.DTOs.Payments;
using API.Entities;
using API.Helpers;

namespace API.Interfaces
{
    public interface IPaymentRepository
    {
        void AddTransaction(PaymentTransaction transaction);
        Task<PaymentTransaction?> GetByTranIdAsync(string tranId);

        // Add this line
        Task<PaginatedResult<TransactionHistoryDto>> GetUserTransactionsAsync(string userId, TransactionParams transactionParams);
        Task<PaymentTransaction?> GetWithRefundTicketByTranIdAsync(string tranId);

        Task<PaginatedResult<ForceRefundableTxDto>> GetForceRefundableTransactionsAsync(AdminTransactionParams txParams);
    }
}

