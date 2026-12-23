namespace BuildATower
{
    public static class BuildMenuReveal
    {
        public enum State
        {
            Available = 0,
            Teaser = 1,
            Hidden = 2
        }

        public static State Classify(int currentStars, int requiredStars)
        {
            if (requiredStars <= currentStars) return State.Available;
            if (requiredStars == currentStars + 1) return State.Teaser;
            return State.Hidden;
        }

        public static bool IsVisible(int currentStars, int requiredStars) =>
            Classify(currentStars, requiredStars) != State.Hidden;

        public static bool IsTeaser(int currentStars, int requiredStars) =>
            Classify(currentStars, requiredStars) == State.Teaser;
    }
}