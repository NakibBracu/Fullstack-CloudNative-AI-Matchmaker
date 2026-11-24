namespace API.Interfaces
{
    public interface IUnitOfWork
    {
        IMemberRepository MemberRepository { get; }
        IMessageRepository MessageRepository { get; }
        ILikesRepository LikesRepository { get; }
        IUserLoginHistoryRepository UserLoginHistoryRepository { get; }
        IPaymentRepository PaymentRepository { get; }
        ISupportTicketRepository SupportTicketRepository { get; }
        // Add this line
        IRefundRepository RefundRepository { get; }
        IDemoVideoRepository DemoVideoRepository { get; }
        Task<bool> Complete();

        bool HasChanges();
    }
}
