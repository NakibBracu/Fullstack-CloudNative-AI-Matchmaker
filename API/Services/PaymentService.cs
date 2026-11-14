using AIT.Packages.SSLCommerz;
using AIT.Packages.SSLCommerz.Payload;
using AIT.Packages.SSLCommerz.Utils;
using API.DTOs.Payments;
using API.Entities;
using API.Enums;
using API.Interfaces;
using API.Jobs;
using Hangfire;
using Microsoft.AspNetCore.WebUtilities;
using System.Text.Json;

namespace API.Services
{
    public class PaymentService(IUnitOfWork uow, IConfiguration config,
        HttpClient _httpClient, IBackgroundJobClient backgroundJobClient) : IPaymentService
    {
        //  Computed property to dynamically read the environment
        private SSLCommerzPaymentEnvironment SslEnvironment =>
            config.GetValue<bool>("SSLCommerz:IsSandbox")
                ? SSLCommerzPaymentEnvironment.SANDBOX
                : SSLCommerzPaymentEnvironment.LIVE;

        public async Task<string> InitiatePaymentAsync(string userId, string subscriptionTier)
        {
            // ANTI-FRAUD: price comes from the server, never from the client
            if (!SubscriptionPlanExtensions.TryParseTier(subscriptionTier, out var plan))
                throw new InvalidOperationException("Invalid subscription tier.");
            var amount = plan.Price();

            var user = await uow.MemberRepository.GetMemberWithUserByIdAsync(userId);
            if (user == null) throw new InvalidOperationException("User not found.");

            // Stacking check
            if (user.SubscriptionExpiresAt.HasValue && user.SubscriptionExpiresAt.Value > DateTime.UtcNow)
            {
                throw new InvalidOperationException("You already have an active subscription. Please wait until it expires to renew.");
            }

            var tranId = Guid.NewGuid().ToString();

            var transaction = new PaymentTransaction
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                SubscriptionTier = subscriptionTier,
                Amount = amount,
                TranId = tranId,
                Status = "PENDING",
                CreatedAt = DateTime.UtcNow
            };

            // Use UoW to add and save
            uow.PaymentRepository.AddTransaction(transaction);

            if (!await uow.Complete())
                throw new Exception("Failed to save pending transaction to database.");

            var payload = new SSLCommerzCreatePaymentPayload
            {
                StoreId = config["SSLCommerz:StoreId"],
                StorePassword = config["SSLCommerz:StorePassword"],
                Amount = (double)amount,
                Currency = "BDT",
                TransactionId = tranId,
                SuccessUrl = config["SSLCommerz:SuccessUrl"],
                FailedUrl = config["SSLCommerz:FailUrl"],
                CancelUrl = config["SSLCommerz:CancelUrl"],
                IpnCallbackUrl = config["SSLCommerz:IpnUrl"],
                CustomerName = !string.IsNullOrWhiteSpace(user.DisplayName) ? user.DisplayName : "Customer",
                CustomerEmail = !string.IsNullOrWhiteSpace(user.User?.Email) ? user.User.Email : "support@yourdomain.com",
                CustomerPhone = !string.IsNullOrWhiteSpace(user.User?.PhoneNumber) ? user.User.PhoneNumber : "01700000000"
            };

            var response = await AITSSLCommerzClient.CreatePaymentRequestAsync(
                payload,
                SslEnvironment // FIX: Using the dynamic property
            );

            if (response.IsSuccess)
                return response.Data.PaymentUrl;

            throw new Exception("Failed to initialize SSLCommerz gateway.");
        }

        public async Task ProcessQueuedIpnAsync(IPaymentCallbackEvent message)
        {
            var transaction = await uow.PaymentRepository.GetByTranIdAsync(message.TranId);

            if (transaction == null)
                throw new Exception($"Transaction {message.TranId} not found in DB.");

            // IDEMPOTENCY CHECK: Prevent double processing
            if (transaction.Status == "SUCCESS")
                return;

            bool isNewlySuccessful = false;

            if (message.Status == "VALID")
            {
                var validationResponse = await AITSSLCommerzClient.GetPaymentValidationStatusAsync(
                    validationId: message.ValId,
                    storeId: config["SSLCommerz:StoreId"],
                    storePassword: config["SSLCommerz:StorePassword"],
                    environment: SslEnvironment // FIX: Using the dynamic property
                );

                if (validationResponse.IsSuccess &&
                   (validationResponse.Data.Status == SSLCommerzPaymentValidationStatus.VALIDATED ||
                    validationResponse.Data.Status == SSLCommerzPaymentValidationStatus.VALID))
                {
                    // =================================================================
                    // ANTI-FRAUD: val_id must belong to this transaction (blocks replaying
                    // another payment's val_id against a different tran_id)
                    // =================================================================
                    if (!string.Equals(validationResponse.Data.TransactionId, transaction.TranId, StringComparison.OrdinalIgnoreCase))
                    {
                        transaction.Status = "FRAUD_ATTEMPT";
                        await uow.Complete();

                        throw new InvalidOperationException(
                            $"Validation ID Replay Detected! TranId: {transaction.TranId}, ValId belongs to: {validationResponse.Data.TransactionId}");
                    }

                    // =================================================================
                    // ANTI-FRAUD: Amount Tampering Check
                    // =================================================================
                    var amountPaid = (decimal)validationResponse.Data.Amount;
                    if (amountPaid < transaction.Amount)
                    {
                        transaction.Status = "FRAUD_ATTEMPT";
                        await uow.Complete();

                        throw new InvalidOperationException(
                            $"Amount Tampering Detected! TranId: {transaction.TranId}. Expected: {transaction.Amount}, Paid: {amountPaid}");
                    }
                    // =================================================================

                    transaction.Status = "SUCCESS";
                    transaction.ValId = message.ValId;
                    transaction.PaidAt = DateTime.UtcNow;

                    isNewlySuccessful = true;

                    var user = await uow.MemberRepository.GetMemberByIdAsync(transaction.UserId);
                    if (user != null)
                    {
                        user.SubscriptionTier = transaction.SubscriptionTier;

                        int monthsToAdd = transaction.SubscriptionTier.StartsWith("12") ? 12 :
                                          transaction.SubscriptionTier.StartsWith("6") ? 6 :
                                          transaction.SubscriptionTier.StartsWith("3") ? 3 : 1;

                        var startDate = (user.SubscriptionExpiresAt.HasValue && user.SubscriptionExpiresAt.Value > DateTime.UtcNow)
                            ? user.SubscriptionExpiresAt.Value
                            : DateTime.UtcNow;

                        user.SubscriptionExpiresAt = startDate.AddMonths(monthsToAdd);
                    }
                }
                else
                {
                    throw new InvalidOperationException("SSLCommerz API Validation Failed.");
                }
            }
            else
            {
                transaction.Status = message.Status;
            }

            await uow.Complete();

            if (isNewlySuccessful)
            {
                backgroundJobClient.Enqueue<PaymentEmailJob>(
                    job => job.SendPaymentSuccessWithVoucherAsync(transaction.UserId, transaction.TranId));
            }
        }

        public async Task HandleFailedOrCancelledPaymentAsync(IFormCollection form, string status)
        {
            string tranId = form["tran_id"];
            var transaction = await uow.PaymentRepository.GetByTranIdAsync(tranId);

            if (transaction != null)
            {
                transaction.Status = status;
                transaction.ErrorMessage = form["error"];
                await uow.Complete();
            }
        }

        public async Task<bool> RequestRefundTicketAsync(string userId, string tranId, string reason)
        {
            var transaction = await uow.PaymentRepository.GetByTranIdAsync(tranId);

            if (transaction == null)
                throw new Exception("Transaction not found.");

            if (transaction.UserId != userId)
                throw new Exception("Unauthorized refund request.");

            if (transaction.Status != "SUCCESS")
                throw new Exception("Only successful transactions can be refunded.");

            var existingTicket = await uow.RefundRepository.GetByTransactionIdAsync(transaction.Id);
            if (existingTicket != null)
                throw new Exception("A refund request for this transaction is already pending or processed.");

            var ticket = new RefundTicket
            {
                PaymentTransactionId = transaction.Id,
                UserId = userId,
                Reason = reason,
                Status = "PENDING",
                RequestedAt = DateTime.UtcNow
            };

            uow.RefundRepository.Add(ticket);
            return await uow.Complete();
        }

        public async Task<bool> ProcessRefundTicketAsync(Guid ticketId, string adminId, bool approve, string? adminNotes)
        {
            var ticket = await uow.RefundRepository.GetTicketWithTransactionAsync(ticketId);

            if (ticket == null || ticket.Status != "PENDING")
                throw new Exception("Ticket not found or already processed.");

            if (!approve)
            {
                ticket.Status = "REJECTED";
                ticket.AdminNotes = adminNotes;
                ticket.ResolvedByAdminId = adminId;
                ticket.ResolvedAt = DateTime.UtcNow;

                return await uow.Complete();
            }

            var gatewaySuccess = await ExecuteSslCommerzRefundApiAsync(
                ticket.Transaction.ValId ?? string.Empty,
                ticket.Transaction.Amount,
                ticket.Reason,
                ticket.Transaction.TranId
            );

            if (gatewaySuccess)
            {
                ticket.Status = "APPROVED";
                ticket.AdminNotes = adminNotes;
                ticket.ResolvedByAdminId = adminId;
                ticket.ResolvedAt = DateTime.UtcNow;

                ticket.Transaction.Status = "REFUNDED";

                var user = await uow.MemberRepository.GetMemberByIdAsync(ticket.Transaction.UserId);
                if (user != null)
                {
                    user.SubscriptionExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                    user.SubscriptionTier = "Free";
                }

                return await uow.Complete();
            }

            return false;
        }

        private async Task<bool> ExecuteSslCommerzRefundApiAsync(string valId, decimal amount, string remarks, string tranId)
        {
            string storeId = config["SSLCommerz:StoreId"]!;
            string storePass = config["SSLCommerz:StorePassword"]!;
            string refundApiUrl = config["SSLCommerz:RefundUrl"]!;

            if (refundApiUrl.Contains("sandbox", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"[MOCK - SANDBOX DETECTED] Bypassing refund API for TranId: {tranId}. Automatically approving...");
                await Task.Delay(500);
                return true;
            }

            string refundTransId = $"RFD-{Guid.NewGuid():N}"[..Math.Min(30, $"RFD-{Guid.NewGuid():N}".Length)];

            var queryParams = new Dictionary<string, string?>
            {
                { "store_id", storeId },
                { "store_passwd", storePass },
                { "bank_tran_id", valId },
                { "refund_trans_id", refundTransId },
                { "refund_amount", amount.ToString("0.00") },
                { "refund_remarks", remarks },
                { "refe_id", $"REFUND-{tranId}" },
                { "format", "json" }
            };

            string requestUrl = QueryHelpers.AddQueryString(refundApiUrl, queryParams);

            var response = await _httpClient.GetAsync(requestUrl);
            var responseString = await response.Content.ReadAsStringAsync();

            if (responseString.TrimStart().StartsWith("<"))
            {
                throw new Exception($"SSLCommerz returned an HTML error. HTTP Status: {response.StatusCode}. URL Called: {requestUrl}");
            }

            using var jsonDoc = JsonDocument.Parse(responseString);
            var root = jsonDoc.RootElement;

            string apiConnect = root.TryGetProperty("APIConnect", out var apiConnProp) ? apiConnProp.GetString()! : string.Empty;
            string status = root.TryGetProperty("status", out var statusProp) ? statusProp.GetString()! : string.Empty;

            if (apiConnect.Equals("DONE", StringComparison.OrdinalIgnoreCase) &&
               (status.Equals("success", StringComparison.OrdinalIgnoreCase) || status.Equals("processing", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            string errorReason = root.TryGetProperty("errorReason", out var errProp)
                ? errProp.GetString()!
                : "Unknown error from gateway.";

            throw new Exception($"Gateway Rejected Refund. APIConnect: {apiConnect} | Status: {status} | Reason: {errorReason}");
        }

        public async Task<bool> ForceRefundAsync(string tranId, string adminId, string adminNotes)
        {
            var transaction = await uow.PaymentRepository.GetWithRefundTicketByTranIdAsync(tranId);

            if (transaction == null)
                throw new Exception("Transaction not found.");

            if (transaction.Status == "REFUNDED")
                throw new Exception("Transaction has already been refunded.");

            if (transaction.Status != "SUCCESS")
                throw new Exception("Only successful transactions can be refunded.");

            var gatewaySuccess = await ExecuteSslCommerzRefundApiAsync(
                transaction.ValId ?? string.Empty,
                transaction.Amount,
                $"Force Refund: {adminNotes}",
                transaction.TranId
            );

            if (gatewaySuccess)
            {
                transaction.Status = "REFUNDED";

                if (transaction.RefundTicket == null)
                {
                    var newTicket = new RefundTicket
                    {
                        PaymentTransactionId = transaction.Id,
                        UserId = transaction.UserId,
                        Reason = "System Generated: Admin Force Refund",
                        Status = "APPROVED",
                        AdminNotes = adminNotes,
                        ResolvedByAdminId = adminId,
                        RequestedAt = DateTime.UtcNow,
                        ResolvedAt = DateTime.UtcNow
                    };

                    uow.RefundRepository.Add(newTicket);
                }
                else
                {
                    transaction.RefundTicket.Status = "APPROVED";
                    transaction.RefundTicket.AdminNotes = $"[FORCE REFUND OVERRIDE] {adminNotes}";
                    transaction.RefundTicket.ResolvedByAdminId = adminId;
                    transaction.RefundTicket.ResolvedAt = DateTime.UtcNow;
                }

                var user = await uow.MemberRepository.GetMemberByIdAsync(transaction.UserId);
                if (user != null)
                {
                    user.SubscriptionExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                    user.SubscriptionTier = "Free";
                }

                return await uow.Complete();
            }

            return false;
        }
    }
}