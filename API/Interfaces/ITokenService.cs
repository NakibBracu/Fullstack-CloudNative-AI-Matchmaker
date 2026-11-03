using API.Entities;
using System.Security.Claims;

namespace API.Interfaces;

public interface ITokenService
{
  Task<string> CreateToken(AppUser user);
  string GenerateRefreshToken();

  string GenerateExternalRegistrationToken(string email, string provider, string providerKey);
  ClaimsPrincipal? ValidateExternalRegistrationToken(string token);
}
