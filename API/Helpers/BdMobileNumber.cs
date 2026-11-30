namespace API.Helpers
{
    // MFA SMS goes through BulkSMSBD, which only delivers to Bangladeshi mobile numbers.
    public static class BdMobileNumber
    {
        // 01XXXXXXXXX, 8801XXXXXXXXX or +8801XXXXXXXXX, operator digit 3-9.
        // Keep in sync with bdMobileRegex in client/src/features/account/setup-mfa/setup-mfa.ts.
        public const string Pattern = @"^(?:\+?880|0)1[3-9]\d{8}$";

        public const string ErrorMessage =
            "MFA currently supports Bangladeshi mobile numbers only (e.g. 01XXXXXXXXX or +8801XXXXXXXXX).";

        // Reduces any valid form to +8801XXXXXXXXX, so the MFA request and verify steps
        // bind the OTP to the same value. Expects input that already matched Pattern.
        public static string Normalize(string phoneNumber)
        {
            var digits = phoneNumber.Trim().TrimStart('+');
            var local = digits.StartsWith("880") ? digits[3..] : digits[1..]; // "1XXXXXXXXX"
            return $"+880{local}";
        }
    }
}
