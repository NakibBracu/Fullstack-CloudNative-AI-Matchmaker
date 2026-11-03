using API.Entities;

namespace API.Interfaces
{
    public interface IVoucherGeneratorService
    {
        Stream GenerateVoucherStream(AppUser user, PaymentTransaction transaction);
    }
}
