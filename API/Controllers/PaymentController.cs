using AIT.Packages.SSLCommerz.Response;
using API.Data;
using API.DTOs.Payments;
using API.Entities;
using API.Filters;
using API.Helpers;
using API.Interfaces;
using Hangfire;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PaymentController(IPaymentService paymentService,
        IPublishEndpoint publishEndpoint,
        IConfiguration config,
        IUnitOfWork uow, ITokenService tokenService,
        UserManager<AppUser> userManager,
        IBackgroundJobClient backgroundJobClient
        ) : BaseApiController
    {

        [HttpPost("initiate")]
        [Authorize]
        [Idempotent]
        public async Task<IActionResult> InitiatePayment([FromBody] PaymentRequestDto request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var redirectUrl = await paymentService.InitiatePaymentAsync(userId, request.Tier);
            return Ok(new { url = redirectUrl });
        }

        // --- HTTP IPN Listener (Background Webhook) ---
        [HttpPost("ipn")]
        [AllowAnonymous]
        public async Task<IActionResult> PaymentIpn([FromForm] SSLCommerzPaymentCallbackResponse response)
        {
            // Drop directly into RabbitMQ to handle high concurrency
            await publishEndpoint.Publish<IPaymentCallbackEvent>(new PaymentCallbackEvent
            {
                // Updated to match C# PascalCase conventions from the NuGet package
                TranId = response.TransactionId,
                ValId = response.ValidationId,
                Status = response.Status.ToString() // Assuming Status is an Enum, convert it to string for your Event
            });

            // Commit the outbox message (UseBusOutbox only stores it on save). Without this the IPN is lost
            // and a payment stays PENDING when the user's browser never returns to /success.
            await uow.Complete();

            return Ok(); // Acknowledge receipt to SSLCommerz
        }

        [HttpPost("success")]
        [AllowAnonymous]
        public async Task<IActionResult> PaymentSuccess(
    [FromForm] SSLCommerzPaymentCallbackResponse response,
    [FromServices] IPublishEndpoint publishEndpoint, // Keep using normal IPublishEndpoint!
    [FromServices] AppDbContext dbContext)           // Inject DbContext for SaveChanges
        {
            // 1. MassTransit automatically intercepts this and writes it to the SQLite Outbox
            await publishEndpoint.Publish<IPaymentCallbackEvent>(new PaymentCallbackEvent
            {
                TranId = response.TransactionId,
                ValId = response.ValidationId,
                Status = response.Status.ToString()
            });

            // 2. Commit the outbox message to SQLite (Required)
            await dbContext.SaveChangesAsync();

            var transaction = await uow.PaymentRepository.GetByTranIdAsync(response.TransactionId);
            if (transaction == null) return BadRequest("Transaction not found");

            var user = await userManager.FindByIdAsync(transaction.UserId);
            if (user == null) return Unauthorized();

            //removed to consumer after successfull payment totally handled by MassTransit consumer , then we sent e-mail
            //backgroundJobClient.Enqueue<PaymentEmailJob>(
            //    job => job.SendPaymentSuccessWithVoucherAsync(user.Id, transaction.TranId));

            var token = await tokenService.CreateToken(user);
            var frontendUrl = config["FrontendUrl"];
            var html = $"<meta http-equiv='refresh' content='0;url={frontendUrl}/payment-result?status=success&token={token}'>";

            return Content(html, "text/html");
        }

        [HttpPost("fail")]
        [AllowAnonymous]
        public async Task<IActionResult> PaymentFailed([FromForm] IFormCollection form)
        {
            await paymentService.HandleFailedOrCancelledPaymentAsync(form, "FAILED");

            string tranId = form["tran_id"]!;
            string error = !string.IsNullOrEmpty(form["error"]) ? form["error"].ToString() : "declined";
            var frontendUrl = config["FrontendUrl"];

            string tokenParam = string.Empty;
            if (!string.IsNullOrEmpty(tranId))
            {
                var transaction = await uow.PaymentRepository.GetByTranIdAsync(tranId);
                if (transaction != null)
                {
                    var user = await userManager.FindByIdAsync(transaction.UserId);
                    if (user != null)
                    {
                        var token = await tokenService.CreateToken(user);
                        tokenParam = $"&token={token}";
                    }
                }
            }

            var html = $"<meta http-equiv='refresh' content='0;url={frontendUrl}/payment-result?status=failed&reason={Uri.EscapeDataString(error)}{tokenParam}'>";
            return Content(html, "text/html");
        }

        [HttpPost("cancel")]
        [AllowAnonymous]
        public async Task<IActionResult> PaymentCancelled([FromForm] IFormCollection form)
        {
            await paymentService.HandleFailedOrCancelledPaymentAsync(form, "CANCELLED");

            string tranId = form["tran_id"]!;
            var frontendUrl = config["FrontendUrl"];

            string tokenParam = string.Empty;
            if (!string.IsNullOrEmpty(tranId))
            {
                var transaction = await uow.PaymentRepository.GetByTranIdAsync(tranId);
                if (transaction != null)
                {
                    var user = await userManager.FindByIdAsync(transaction.UserId);
                    if (user != null)
                    {
                        var token = await tokenService.CreateToken(user);
                        tokenParam = $"?token={token}";
                    }
                }
            }

            var separator = string.IsNullOrEmpty(tokenParam) ? string.Empty : tokenParam.Replace("?", "&");
            var html = $"<meta http-equiv='refresh' content='0;url={frontendUrl}/payment-result?status=cancelled{separator}'>";
            return Content(html, "text/html");
        }

        // User Endpoint: Request a Refund
        [HttpPost("request-refund")]
        [Authorize]
        [Idempotent]
        public async Task<IActionResult> RequestRefund([FromBody] RefundRequestDto request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId)) return Unauthorized();

                var success = await paymentService.RequestRefundTicketAsync(userId, request.TranId, request.Reason);

                if (success)
                    return Ok(new { message = "Refund request submitted successfully. Our team will review it." });

                return BadRequest("Failed to submit refund request.");
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // Admin Endpoint: Process the Refund Ticket
        [HttpPost("process-refund/{ticketId}")]
        [Authorize(Roles = "Admin,Moderator")] // Restrict this strictly to admins
        [Idempotent]
        public async Task<IActionResult> ProcessRefundTicket(Guid ticketId, [FromBody] AdminProcessRefundDto request)
        {
            try
            {
                var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(adminId)) return Unauthorized();

                var success = await paymentService.ProcessRefundTicketAsync(
                    ticketId,
                    adminId,
                    request.Approve,
                    request.AdminNotes);

                if (success)
                {
                    var action = request.Approve ? "approved and processed" : "rejected";
                    return Ok(new { message = $"Refund ticket {action} successfully." });
                }

                return BadRequest("Failed to process refund ticket.");
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // Admin Endpoint: Get Pending Tickets (For Dashboard)
        // Admin Endpoint: Get Pending Tickets (For Dashboard)
        [HttpGet("pending-refunds")]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<ActionResult<PaginatedResult<RefundTicket>>> GetPendingRefunds([FromQuery] RefundParams refundParams)
        {
            // Pass the bound parameters to the repository
            var tickets = await uow.RefundRepository.GetPendingTicketsAsync(refundParams);

            // Returns the PaginatedResult exactly like your GetUserTransactions method
            return Ok(tickets);
        }

        // User Endpoint: Get Transaction History
        [HttpGet("history")]
        [Authorize]
        public async Task<ActionResult<PaginatedResult<TransactionHistoryDto>>> GetUserTransactions([FromQuery] TransactionParams transactionParams)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var result = await uow.PaymentRepository.GetUserTransactionsAsync(userId, transactionParams);

            // Return the paginated result exactly like you do in MembersController
            return Ok(result);
        }

        // Admin Endpoint: Force Refund a Transaction
        [HttpPost("force-refund/{tranId}")]
        [Authorize(Roles = "Admin,Moderator")]
        [Idempotent]
        public async Task<IActionResult> ForceRefund(string tranId, [FromBody] AdminForceRefundDto request)
        {
            try
            {
                var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(adminId)) return Unauthorized();

                var success = await paymentService.ForceRefundAsync(tranId, adminId, request.AdminNotes);

                if (success)
                {
                    return Ok(new { message = "Transaction forcefully refunded successfully." });
                }

                return BadRequest("Failed to process force refund.");
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("refundable-transactions")]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<ActionResult<PaginatedResult<ForceRefundableTxDto>>> GetRefundableTransactions([FromQuery] AdminTransactionParams txParams)
        {
            var result = await uow.PaymentRepository.GetForceRefundableTransactionsAsync(txParams);
            return Ok(result);
        }
    }
}
