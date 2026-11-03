using API.Entities;
using API.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ReportController(IVoucherGeneratorService voucherGenerator,
            IUnitOfWork uow,
            UserManager<AppUser> userManager) : BaseApiController
    {
        // Route: GET api/reports/payments/12345/voucher
        [HttpGet("payments/{transactionId}/voucher")]
        public async Task<IActionResult> DownloadPaymentVoucher(string transactionId)
        {
            var transaction = await uow.PaymentRepository.GetByTranIdAsync(transactionId);
            if (transaction == null) return NotFound("Transaction not found");

            // Security: Ensure the user owns the transaction (unless they are an Admin)
            var user = await userManager.FindByIdAsync(transaction.UserId);
            if (user == null) return Unauthorized();

            // Generate Stream
            var pdfStream = voucherGenerator.GenerateVoucherStream(user, transaction);

            return File(pdfStream, "application/pdf", $"Voucher_{transaction.TranId}.pdf");
        }

    }
}
