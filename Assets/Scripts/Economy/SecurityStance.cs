namespace BuildATower
{
    public enum SecurityStance
    {
        Friendly,
        Standard,
        Aggressive,
    }

    public static class SecurityStanceRules
    {
        public static float CrimeMultiplier(SecurityStance stance) => stance switch
        {
            SecurityStance.Friendly => 0.70f,
            SecurityStance.Aggressive => 1.40f,
            _ => 1.00f,
        };

        public static float StressFallMultiplier(SecurityStance stance) => stance switch
        {
            SecurityStance.Friendly => 1.35f,
            SecurityStance.Aggressive => 0.65f,
            _ => 1.00f,
        };

        public static string Sentence(SecurityStance stance) => stance switch
        {
            SecurityStance.Friendly => "Guards suppress less crime. Stress fades faster.",
            SecurityStance.Aggressive => "Guards suppress more crime. Stress lingers.",
            _ => "Guards work as they do today.",
        };
    }
}