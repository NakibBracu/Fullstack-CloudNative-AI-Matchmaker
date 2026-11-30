using System.ComponentModel.DataAnnotations;
using API.DTOs.MFA;
using API.Helpers;

namespace API.Tests;

/// <summary>
/// MFA SMS only reaches Bangladeshi mobiles, so both MFA setup DTOs must reject anything else,
/// and the controller must reduce every accepted form to one value before binding the OTP.
/// </summary>
public sealed class BdMobileNumberTests
{
    private static bool IsValid(object dto) =>
        Validator.TryValidateObject(dto, new ValidationContext(dto), new List<ValidationResult>(), validateAllProperties: true);

    private static SetupMfaVerifyDto VerifyDto(string phone) =>
        new() { PhoneNumber = phone, ChallengeId = "challenge", OtpCode = "123456" };

    [Theory]
    [InlineData("01712345678")]
    [InlineData("01312345678")]
    [InlineData("01912345678")]
    [InlineData("8801712345678")]
    [InlineData("+8801712345678")]
    public void Dtos_AcceptBangladeshiMobiles(string phone)
    {
        Assert.True(IsValid(new SetupMfaRequestDto { PhoneNumber = phone }));
        Assert.True(IsValid(VerifyDto(phone)));
    }

    [Theory]
    [InlineData("+447911123456")]   // UK
    [InlineData("+1234567890")]     // old placeholder
    [InlineData("01212345678")]     // operator digit 2 does not exist
    [InlineData("0171234567")]      // too short
    [InlineData("017123456789")]    // too long
    [InlineData("1712345678")]      // missing leading 0 / 880
    [InlineData("+880 1712345678")] // spaces are stripped by the client, not accepted by the API
    [InlineData("")]
    public void Dtos_RejectOtherNumbers(string phone)
    {
        Assert.False(IsValid(new SetupMfaRequestDto { PhoneNumber = phone }));
        Assert.False(IsValid(VerifyDto(phone)));
    }

    [Theory]
    [InlineData("01712345678")]
    [InlineData("8801712345678")]
    [InlineData("+8801712345678")]
    [InlineData(" 01712345678 ")]
    public void Normalize_GivesTheSameValueForEveryForm(string phone)
    {
        Assert.Equal("+8801712345678", BdMobileNumber.Normalize(phone));
    }
}
