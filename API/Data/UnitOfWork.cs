using API.Interfaces;

namespace API.Data
{
    public class UnitOfWork(AppDbContext context) : IUnitOfWork
    {
        private IMemberRepository? _memberRepository;
        private IMessageRepository? _messageRepository;
        private ILikesRepository? _likesRepository;
        private IUserLoginHistoryRepository? _userLoginHistoryRepository;
        private IPaymentRepository? _paymentRepository;
        private ISupportTicketRepository? _supportTicketRepository;

        // Add backing field
        private IRefundRepository? _refundRepository;
        public IMemberRepository MemberRepository => _memberRepository ??= new MemberRepository(context);

        public IMessageRepository MessageRepository => _messageRepository ??= new MessageRepository(context);

        public ILikesRepository LikesRepository => _likesRepository ??= new LikesRepository(context);

        public IUserLoginHistoryRepository UserLoginHistoryRepository => _userLoginHistoryRepository ??= new UserLoginHistoryRepository(context);

        public IPaymentRepository PaymentRepository => _paymentRepository ??= new PaymentRepository(context);
        public ISupportTicketRepository SupportTicketRepository =>
        _supportTicketRepository ??= new SupportTicketRepository(context);

        // Add property
        public IRefundRepository RefundRepository => _refundRepository ??= new RefundRepository(context);

        private IDemoVideoRepository? _demoVideoRepository;
        public IDemoVideoRepository DemoVideoRepository => _demoVideoRepository ??= new DemoVideoRepository(context);
        public async Task<bool> Complete()
        {
            try
            {
                return await context.SaveChangesAsync() > 0;
            }
            catch (Exception ex)
            {
                // Log the exception or handle it as needed
                throw new Exception("An error occurred while saving changes.", ex);
            }
        }

        public bool HasChanges()
        {
            return context.ChangeTracker.HasChanges(); // Check if there are any changes in the context
        }
    }
}
