using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Real-time delta for cinematics that also works while recording frames: with Time.captureFramerate set,
    /// every rendered frame advances exactly one capture step, so camera moves and waits stay in sync with the video.
    /// </summary>
    public static class CinemaTime
    {
        public static float Delta => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
    }
}
