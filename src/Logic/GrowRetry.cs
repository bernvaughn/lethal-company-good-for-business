namespace GoodForBusiness.Logic
{
    /// <summary>Retry rule for a baby whose grown-slime spawn failed: wait 10 s between tries, stop after 3 failures.</summary>
    public sealed class GrowRetry
    {
        public const float RetryDelaySeconds = 10f;
        public const int MaxFailures = 3;

        public int Failures { get; private set; }
        public float NextTryAt { get; private set; }
        public bool GaveUp => Failures >= MaxFailures;

        public bool CanTry(float now) => !GaveUp && now >= NextTryAt;

        public void RecordFailure(float now)
        {
            Failures++;
            NextTryAt = now + RetryDelaySeconds;
        }
    }
}
