using API.DTOs.Payments;
using API.Entities;
using API.Helpers;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace API.Data
{
    public class PaymentRepository(AppDbContext context) : IPaymentRepository
    {
        public void AddTransaction(PaymentTransaction transaction)
        {
            context.PaymentTransactions.Add(transaction);
        }

        public async Task<PaymentTransaction?> GetByTranIdAsync(string tranId)
        {
            // The DbSet property must match what you named it in AppDbContext
            return await context.PaymentTransactions
                .FirstOrDefaultAsync(t => t.TranId == tranId);
        }

        public async Task<PaginatedResult<TransactionHistoryDto>> GetUserTransactionsAsync(string userId, TransactionParams transactionParams)
        {
            var query = context.PaymentTransactions
                .Include(t => t.RefundTicket) // Include the relationship
                .Where(t => t.UserId == userId)
                .AsQueryable();

            // Search by Transaction ID
            if (!string.IsNullOrEmpty(transactionParams.TranId))
            {
                // Using Contains for partial matches, or == for exact matches
                query = query.Where(t => t.TranId.Contains(transactionParams.TranId));
            }

            // Apply Filters
            if (!string.IsNullOrEmpty(transactionParams.Status))
            {
                query = query.Where(t => t.Status == transactionParams.Status);
            }

            if (!string.IsNullOrEmpty(transactionParams.SubscriptionTier))
            {
                query = query.Where(t => t.SubscriptionTier == transactionParams.SubscriptionTier);
            }

            // Apply Sorting
            query = transactionParams.OrderBy switch
            {
                "dateAsc" => query.OrderBy(t => t.CreatedAt),
                "amountDesc" => query.OrderByDescending(t => t.Amount),
                "amountAsc" => query.OrderBy(t => t.Amount),
                _ => query.OrderByDescending(t => t.CreatedAt) // Default
            };

            // Project to DTO
            var dtoQuery = query.Select(t => new TransactionHistoryDto
            {
                Id = t.Id,
                TranId = t.TranId,
                SubscriptionTier = t.SubscriptionTier,
                Amount = t.Amount,
                Currency = t.Currency,
                Status = t.Status,
                CreatedAt = t.CreatedAt,
                PaidAt = t.PaidAt,

                // Has a ticket already been created?
                HasPendingRefund = t.RefundTicket != null && t.RefundTicket.Status == "PENDING",
                RefundStatus = t.RefundTicket != null ? t.RefundTicket.Status : null,

                // Is it eligible for a new refund request?
                // Rules: Must be SUCCESS, must not already have a ticket, and (example) within 14 days
                IsRefundable = t.Status == "SUCCESS"
                            && t.RefundTicket == null
                            && t.PaidAt.HasValue
                            && DateTime.UtcNow <= t.PaidAt.Value.AddDays(14)
            });

            return await PaginationHelper.CreateAsync<TransactionHistoryDto>(
                dtoQuery,
                transactionParams.PageNumber,
                transactionParams.PageSize);
        }

        public async Task<PaymentTransaction?> GetWithRefundTicketByTranIdAsync(string tranId)
        {
            return await context.PaymentTransactions
                .Include(t => t.RefundTicket)
                .FirstOrDefaultAsync(t => t.TranId == tranId);
        }

        public async Task<PaginatedResult<ForceRefundableTxDto>> GetForceRefundableTransactionsAsync(AdminTransactionParams txParams)
        {
            var query = context.PaymentTransactions
                .Include(t => t.RefundTicket)
                .Where(t => t.Status == "SUCCESS" &&
                           (t.RefundTicket == null || t.RefundTicket.Status == "REJECTED"))
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(txParams.SearchTerm))
            {
                var term = txParams.SearchTerm.ToLower();

                // 1. Try parsing for a Date search
                bool isDate = DateTime.TryParse(term, out DateTime searchDate);

                // 2. Extract numeric characters for Amount search (handles "BDT250.00" -> "250.00")
                string amountString = new string(term.Where(c => char.IsDigit(c) || c == '.').ToArray());
                bool isAmount = decimal.TryParse(amountString, out decimal searchAmount);

                if (isDate)
                {
                    var startOfDay = searchDate.Date;
                    var startOfNextDay = startOfDay.AddDays(1);

                    query = query.Where(t =>
                        (t.PaidAt >= startOfDay && t.PaidAt < startOfNextDay) ||
                        t.TranId.ToLower().Contains(term) ||
                        t.UserId.ToLower().Contains(term) ||
                        t.SubscriptionTier.ToLower().Contains(term) ||
                        (isAmount && t.Amount == searchAmount));
                }
                else
                {
                    query = query.Where(t =>
                        t.TranId.ToLower().Contains(term) ||
                        t.UserId.ToLower().Contains(term) ||
                        t.SubscriptionTier.ToLower().Contains(term) ||
                        (isAmount && t.Amount == searchAmount));
                }
            }

            query = query.OrderByDescending(t => t.PaidAt ?? t.CreatedAt);

            var dtoQuery = query.Select(t => new ForceRefundableTxDto
            {
                Id = t.Id,
                TranId = t.TranId,
                UserId = t.UserId,
                SubscriptionTier = t.SubscriptionTier,
                Amount = t.Amount,
                Currency = t.Currency,
                PaidAt = t.PaidAt,
                PreviousRefundStatus = t.RefundTicket != null ? t.RefundTicket.Status : null
            });

            return await PaginationHelper.CreateAsync(dtoQuery, txParams.PageNumber, txParams.PageSize);
        }
    }
}
