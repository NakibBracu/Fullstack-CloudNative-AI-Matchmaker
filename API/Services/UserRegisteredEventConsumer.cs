using API.DTOs.BloomFilter;
using API.Interfaces;
using MassTransit;

namespace API.Services
{
    public class UserRegisteredEventConsumer : IConsumer<UserRegisteredEvent>
    {
        private readonly IUserBloomService _bloomService;
        private readonly ILogger<UserRegisteredEventConsumer> _logger;

        public UserRegisteredEventConsumer(IUserBloomService bloomService, ILogger<UserRegisteredEventConsumer> logger)
        {
            _bloomService = bloomService;
            _logger = logger;
        }

        public async Task Consume(ConsumeContext<UserRegisteredEvent> context)
        {
            await _bloomService.AddAsync(context.Message.Email);
            _logger.LogInformation("Added {Email} to Bloom Filter via MassTransit", context.Message.Email);
        }
    }
}
