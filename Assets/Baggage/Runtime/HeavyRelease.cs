namespace Baggage
{
    public enum HeavyGripState { BothHands, ReleaseWindow, Grace, Released }
    public enum HeavyReleaseResult { None, Intentional, Dropped }

    public sealed class HeavyRelease
    {
        private readonly double togetherWindow;
        private readonly double graceDuration;
        private double firstUp;
        private int releasedHand;

        public HeavyGripState State { get; private set; } = HeavyGripState.BothHands;
        public int ReleasedHand => releasedHand;

        public HeavyRelease(float togetherWindow, float graceDuration)
        {
            this.togetherWindow = togetherWindow;
            this.graceDuration = graceDuration;
        }

        public HeavyReleaseResult Release(int hand, double time)
        {
            if (State == HeavyGripState.Released)
                return HeavyReleaseResult.None;
            if (State == HeavyGripState.BothHands)
            {
                releasedHand = hand;
                firstUp = time;
                State = HeavyGripState.ReleaseWindow;
                return HeavyReleaseResult.None;
            }

            if (hand == releasedHand)
                return Advance(time);
            return End(time <= firstUp + togetherWindow ? HeavyReleaseResult.Intentional : HeavyReleaseResult.Dropped);
        }

        public bool TryRegrip(int hand, bool beamTouches, double time)
        {
            if (!beamTouches || hand != releasedHand ||
                (State != HeavyGripState.ReleaseWindow && State != HeavyGripState.Grace) ||
                time >= firstUp + togetherWindow + graceDuration)
                return false;

            State = HeavyGripState.BothHands;
            return true;
        }

        public HeavyReleaseResult Advance(double time)
        {
            if (State == HeavyGripState.ReleaseWindow && time > firstUp + togetherWindow)
                State = HeavyGripState.Grace;
            if (State == HeavyGripState.Grace && time >= firstUp + togetherWindow + graceDuration)
                return End(HeavyReleaseResult.Dropped);
            return HeavyReleaseResult.None;
        }

        private HeavyReleaseResult End(HeavyReleaseResult result)
        {
            State = HeavyGripState.Released;
            return result;
        }
    }
}
