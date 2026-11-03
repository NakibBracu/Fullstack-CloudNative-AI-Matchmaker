namespace API.DTOs.Supports
{
    public record CreateTicketDto(
     string Name,
     string Email,
     string Subject,
     string Message,
     string RecaptchaToken
 );

    public record AdminReplyDto(
        string ReplyMessage
    );
}
