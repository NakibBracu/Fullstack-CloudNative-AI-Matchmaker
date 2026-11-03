using API.DTOs.Supports;
using API.Entities;
using API.Enums;
using API.Interfaces;
using API.Jobs;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Encodings.Web;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SupportController(
    IUnitOfWork uow,
    IBackgroundJobClient backgroundJobs,
    IRecaptchaService recaptchaService,
    IConfiguration config
    ) : ControllerBase
    {
        private readonly IUnitOfWork _uow = uow;
        private readonly IBackgroundJobClient _backgroundJobs = backgroundJobs;
        private readonly IRecaptchaService _recaptchaService = recaptchaService;
        private readonly IConfiguration _config = config;

        [HttpPost("submit")]
        public async Task<IActionResult> SubmitTicket([FromBody] CreateTicketDto request)
        {
            var isHuman = await _recaptchaService.VerifyAsync(request.RecaptchaToken);
            if (!isHuman) return BadRequest("Bot activity detected or invalid token.");

            // 2. SANITIZE USER INPUT: Prevent HTML/XSS injection
            var sanitizedName = HtmlEncoder.Default.Encode(request.Name);
            var sanitizedSubject = HtmlEncoder.Default.Encode(request.Subject);
            var sanitizedMessage = HtmlEncoder.Default.Encode(request.Message);

            var accessToken = Guid.NewGuid().ToString("N");
            var shortGuid = Guid.NewGuid().ToString("N").Substring(0, 5).ToUpper();
            var ticketNumber = $"TK-{DateTime.UtcNow:yyyyMMdd}-{shortGuid}";

            var ticket = new SupportTicket
            {
                TicketNumber = ticketNumber,
                AccessToken = accessToken,
                Name = sanitizedName,
                Email = request.Email,
                Subject = sanitizedSubject,
                Message = sanitizedMessage,
                Status = TicketStatus.Open,
                CreatedAt = DateTime.UtcNow
            };

            // Use Unit of Work
            _uow.SupportTicketRepository.AddTicket(ticket);

            if (await _uow.Complete())
            {
                // Pull the base URL from appsettings.json
                var frontendUrl = _config["FrontendUrl"]?.TrimEnd('/');
                var magicLink = $"{frontendUrl}/support/status/{ticketNumber}?key={accessToken}";

                _backgroundJobs.Enqueue<SupportEmailJob>(job =>
                       job.SendTicketAckAsync(ticket.Email, ticket.Name, ticket.TicketNumber, magicLink));

                return Ok(new { message = "Ticket submitted.", ticketNumber });
            }

            return BadRequest("Failed to submit the ticket.");
        }

        [AllowAnonymous]
        [HttpGet("status/{ticketNumber}")]
        public async Task<IActionResult> GetTicketStatus(string ticketNumber, [FromQuery] string key)
        {
            var ticket = await _uow.SupportTicketRepository.GetTicketByNumberAndKeyAsync(ticketNumber, key);

            if (ticket == null) return NotFound(new { message = "Ticket not found or invalid access link." });

            return Ok(new
            {
                ticket.TicketNumber,
                ticket.Status,
                ticket.Subject,
                ticket.Message,
                ticket.AdminReply,
                ticket.CreatedAt,
                ticket.RepliedAt
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("open-tickets")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)] // ADD THIS LINE
        public async Task<IActionResult> GetOpenTickets()
        {
            var tickets = await _uow.SupportTicketRepository.GetOpenTicketsAsync();

            // Map to anonymous object or DTO so we don't send the AccessToken to the admin frontend
            var ticketsToReturn = tickets.Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Name,
                t.Email,
                t.Subject,
                t.Message,
                t.CreatedAt
            });

            return Ok(ticketsToReturn);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("{id}/reply")]
        public async Task<IActionResult> ReplyToTicket(Guid id, [FromBody] AdminReplyDto request)
        {
            var ticket = await _uow.SupportTicketRepository.GetTicketByIdAsync(id);
            if (ticket == null) return NotFound("Ticket not found.");

            // SANITIZE ADMIN INPUT: Protect user emails from compromised admin accounts
            var sanitizedReply = HtmlEncoder.Default.Encode(request.ReplyMessage);

            ticket.Status = TicketStatus.Replied;
            ticket.AdminReply = sanitizedReply;
            ticket.RepliedAt = DateTime.UtcNow;

            if (await _uow.Complete())
            {
             _backgroundJobs.Enqueue<SupportEmailJob>(job =>
                 job.SendSupportReplyAsync(ticket.Email, ticket.TicketNumber, sanitizedReply));

                return Ok(new { message = "Reply sent successfully." });
            }

            return BadRequest("Failed to save the reply.");
        }
    }
}
