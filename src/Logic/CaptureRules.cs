using System;

namespace GoodForBusiness.Logic
{
    public enum CaptureVerdict
    {
        Ok,
        NotHost,
        NotSlime,
        Dead,
        AlreadyCaptured,
        TooBig,
        BadCaptorId,
        Busy,
        NotCaptured,
        WrongCaptor
    }

    /// <summary>Pure rules for the capture API. No game types. An empty current captor means not captured.</summary>
    public static class CaptureRules
    {
        public const int MaxCaptorIdLength = 100;

        /// <summary>The id is stored in a 128 byte network string, so cap the UTF-8 size too.</summary>
        public const int MaxCaptorIdBytes = 120;

        public static bool ValidCaptorId(string? id) =>
            !string.IsNullOrWhiteSpace(id) && id!.Length <= MaxCaptorIdLength
            && System.Text.Encoding.UTF8.GetByteCount(id) <= MaxCaptorIdBytes;

        public static CaptureVerdict CheckCapture(bool isHost, bool isSlime, bool dead, bool busy, bool tooBig, string? currentCaptor, string? captorId)
        {
            if (!isHost) return CaptureVerdict.NotHost;
            if (!isSlime) return CaptureVerdict.NotSlime;
            if (!ValidCaptorId(captorId)) return CaptureVerdict.BadCaptorId;
            if (dead) return CaptureVerdict.Dead;
            if (!string.IsNullOrEmpty(currentCaptor)) return CaptureVerdict.AlreadyCaptured;
            if (tooBig) return CaptureVerdict.TooBig;
            if (busy) return CaptureVerdict.Busy;
            return CaptureVerdict.Ok;
        }

        /// <summary>Only the exact captor id releases. The compare is ordinal.</summary>
        public static CaptureVerdict CheckRelease(bool isHost, string? currentCaptor, string? captorId)
        {
            if (!isHost) return CaptureVerdict.NotHost;
            if (string.IsNullOrEmpty(currentCaptor)) return CaptureVerdict.NotCaptured;
            if (!ValidCaptorId(captorId) || !string.Equals(currentCaptor, captorId, StringComparison.Ordinal))
                return CaptureVerdict.WrongCaptor;
            return CaptureVerdict.Ok;
        }
    }
}
