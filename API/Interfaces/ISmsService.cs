namespace API.Interfaces
{
    public interface ISmsService
    {
        Task<bool> SendSmsAsync(string mobileNumber, string message);
    }
}
