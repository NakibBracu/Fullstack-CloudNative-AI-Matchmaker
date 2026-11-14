namespace API.Enums
{
    // Each OTP challenge is bound to the flow that created it, so a code issued
    // for one flow cannot be redeemed at another flow's verify endpoint, and each
    // flow has its own per-email generation limit.
    public enum OtpPurpose
    {
        PasswordReset,
        MfaLogin,
        MfaSetup
    }
}
