namespace API.Enums
{
    // Underlying value = price in BDT. The server's source of truth for plan pricing.
    public enum SubscriptionPlan
    {
        OneMonth = 250,
        ThreeMonths = 650,
        SixMonths = 1200,
        TwelveMonths = 2000
    }

    public static class SubscriptionPlanExtensions
    {
        // Maps the tier string sent by the client to a known plan. Returns false for unknown tiers.
        public static bool TryParseTier(string tier, out SubscriptionPlan plan)
        {
            SubscriptionPlan? result = tier switch
            {
                "1_Month" => SubscriptionPlan.OneMonth,
                "3_Months" => SubscriptionPlan.ThreeMonths,
                "6_Months" => SubscriptionPlan.SixMonths,
                "12_Months" => SubscriptionPlan.TwelveMonths,
                _ => null
            };

            plan = result.GetValueOrDefault();
            return result.HasValue;
        }

        public static decimal Price(this SubscriptionPlan plan) => (decimal)(int)plan;
    }
}
