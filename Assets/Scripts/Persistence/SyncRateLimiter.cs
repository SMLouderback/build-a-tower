using System;

namespace BuildATower
{
    /// <summary>
    /// Exponential backoff and retry-budget gate for cloud-save sync calls so a
    /// failing network or backend cannot be hammered in a tight loop.
    /// </summary>
    public sealed class SyncRateLimiter
    {
        public const float BaseBackoffSeconds = 2f;
        public const float MaxBackoffSeconds = 120f;
        public const int DefaultMaxConsecutiveFailures = 6;

        readonly int _maxFailures;
        int _consecutiveFailures;
        double _nextAllowedTime;

        public int ConsecutiveFailures => _consecutiveFailures;
        public bool IsBudgetExhausted => _consecutiveFailures >= _maxFailures;

        public SyncRateLimiter(int maxConsecutiveFailures = DefaultMaxConsecutiveFailures)
        {
            _maxFailures = maxConsecutiveFailures < 1 ? 1 : maxConsecutiveFailures;
        }

        public bool CanAttempt(double nowSeconds)
        {
            if (IsBudgetExhausted) return false;
            return nowSeconds >= _nextAllowedTime;
        }

        public void RecordSuccess()
        {
            _consecutiveFailures = 0;
            _nextAllowedTime = 0d;
        }

        public void RecordFailure(double nowSeconds)
        {
            _consecutiveFailures++;
            var exponent = Math.Min(_consecutiveFailures - 1, 10);
            var delay = BaseBackoffSeconds * Math.Pow(2d, exponent);
            if (delay > MaxBackoffSeconds)
                delay = MaxBackoffSeconds;
            _nextAllowedTime = nowSeconds + delay;
        }

        public void Reset()
        {
            _consecutiveFailures = 0;
            _nextAllowedTime = 0d;
        }

        public int RemainingBackoffSecondsCeil(double nowSeconds)
        {
            if (IsBudgetExhausted)
                return 0;

            if (nowSeconds >= _nextAllowedTime)
                return 0;

            return (int)Math.Ceiling(_nextAllowedTime - nowSeconds);
        }
    }
}
