namespace API.Helpers
{
    /// <summary>
    /// The single source of truth for the gender values the app accepts.
    /// The Angular register forms only ever send "male" or "female".
    /// </summary>
    public static class Genders
    {
        public const string Male = "male";
        public const string Female = "female";

        /// <summary>Used for metrics only, for legacy rows that hold anything else.</summary>
        public const string Unknown = "unknown";

        /// <summary>Regex for [RegularExpression] on DTOs. Exact lowercase match, like the client sends.</summary>
        public const string ValidationPattern = "^(male|female)$";

        public const string ValidationMessage = "Gender must be 'male' or 'female'.";

        /// <summary>
        /// Maps any stored or incoming value to a fixed set (male, female, unknown),
        /// so metric labels can never grow beyond three values.
        /// </summary>
        public static string Normalize(string? gender)
        {
            var value = gender?.Trim().ToLowerInvariant();
            return value is Male or Female ? value : Unknown;
        }
    }
}
