using API.Entities;
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ReportController(IVoucherGeneratorService voucherGenerator,
            IUnitOfWork uow,
            UserManager<AppUser> userManager) : BaseApiController
    {
        // Route: GET api/report/payments/12345/voucher
        [HttpGet("payments/{transactionId}/voucher")]
        public async Task<IActionResult> DownloadPaymentVoucher(string transactionId)
        {
            var transaction = await uow.PaymentRepository.GetByTranIdAsync(transactionId);
            if (transaction == null) return NotFound("Transaction not found");

            // SECURITY: a tran_id is printed on the voucher and in the email subject, so knowing one proves
            // nothing. Only the owner, or an Admin/Moderator, may download the voucher (it holds name,
            // email and amount).
            var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isStaff = User.IsInRole("Admin") || User.IsInRole("Moderator");
            if (transaction.UserId != callerId && !isStaff) return Forbid();

            // A voucher is an "official receipt" that says the subscription is active, so it only exists for
            // money actually kept: not for FAILED/CANCELLED/PENDING (nothing paid), REFUNDED (money returned)
            // or FRAUD_ATTEMPT. Checked after ownership so a stranger can't learn another payment's status.
            if (!string.Equals(transaction.Status, "SUCCESS", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "A voucher is only available for successful payments." });

            var user = await userManager.FindByIdAsync(transaction.UserId);
            if (user == null) return NotFound("Transaction owner not found");

            // Generate Stream
            var pdfStream = voucherGenerator.GenerateVoucherStream(user, transaction);

            return File(pdfStream, "application/pdf", $"Voucher_{transaction.TranId}.pdf");
        }

    }
}
