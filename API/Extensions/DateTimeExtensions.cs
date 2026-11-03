namespace API.Extensions
{
    public static class DateTimeExtensions
    {
        public static int CalculateAge(this DateOnly dob)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var age = today.Year - dob.Year;

            // Go back one year if the birthday hasn't occurred yet this year
            if (dob > today.AddYears(-age)) age--;

            return age;
        }
    }
}
