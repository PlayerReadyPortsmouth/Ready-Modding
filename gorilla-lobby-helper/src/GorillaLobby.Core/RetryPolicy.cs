namespace PlayerReady.GorillaLobby.Core
{
    /// <summary>Join retry ladder per SPEC §3.2: 3 attempts, 5s/10s/20s backoff.</summary>
    public static class RetryPolicy
    {
        public static readonly float[] JoinRetryDelaysSeconds = { 5f, 10f, 20f };
    }
}
