using System;
using System.Collections;
using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Fight camera with two play views and a small cinematic toolkit.
    ///
    ///  * Over-the-shoulder: behind the player, both robots in frame, pulls back as they separate.
    ///  * Ringside broadcast: low TV angle from the side of the fight line, like a camera operator on the
    ///    apron, slowly dollying with the action.
    ///
    /// Cinematics (match intro, KO orbit, trailer shots) temporarily take over the transform.
    /// </summary>
    public class CombatCameraController : MonoBehaviour
    {
        public enum ViewMode { OverShoulder = 0, Broadcast = 1 }

        public Transform playerTarget;
        public Transform opponentTarget;

        [Header("Over-the-shoulder framing")]
        public float baseBackDistance = 2.9f;
        public float extraBackPerMetre = 0.55f;
        public float height = 2.05f;
        public float shoulderOffset = -0.75f;
        public float lookHeight = 1.25f;
        public float followSharpness = 6f;

        [Header("Broadcast framing")]
        public float broadcastDistance = 4.1f;
        public float broadcastHeight = 1.15f;

        public ViewMode Mode { get; private set; } = ViewMode.OverShoulder;
        public bool CinematicActive => cinematicDepth > 0;

        private Quaternion baseRotation;
        private Vector3 smoothedPos;
        private float baseFov = 46f;
        private float trauma;
        private float fovPunch;
        private bool koOrbitActive;
        private float koOrbitAngle;
        private float broadcastSide = 1f;
        private int cinematicDepth;
        private bool skipRequested;
        private Camera cam;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam != null) baseFov = cam.fieldOfView;
            smoothedPos = transform.position;
            baseRotation = transform.rotation;
        }

        public void SetMode(ViewMode mode)
        {
            Mode = mode;
        }

        public ViewMode CycleMode()
        {
            Mode = Mode == ViewMode.OverShoulder ? ViewMode.Broadcast : ViewMode.OverShoulder;
            return Mode;
        }

        public void AddTrauma(float amount, float fovKick = 0f)
        {
            trauma = Mathf.Clamp01(trauma + amount);
            fovPunch = Mathf.Max(fovPunch, fovKick);
        }

        public void SetKOOrbit(bool active)
        {
            koOrbitActive = active;
            koOrbitAngle = 0f;
        }

        /// <summary>Ends any running cinematic as soon as possible (tap to skip).</summary>
        public void RequestSkip() => skipRequested = true;

        /// <summary>Jump straight to the framing (round start) instead of easing in.</summary>
        public void SnapToTargets()
        {
            if (!ComputeDesired(out var pos, out var rot)) return;
            smoothedPos = pos;
            baseRotation = rot;
            transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ cinematics

        /// <summary>Hands the camera to a cinematic until the returned scope is disposed.</summary>
        public IDisposable BeginCinematic()
        {
            cinematicDepth++;
            skipRequested = false;
            return new Scope(this);
        }

        private sealed class Scope : IDisposable
        {
            private CombatCameraController owner;
            public Scope(CombatCameraController o) { owner = o; }
            public void Dispose()
            {
                if (owner == null) return;
                owner.cinematicDepth = Mathf.Max(0, owner.cinematicDepth - 1);
                if (owner.cam != null) owner.cam.fieldOfView = owner.baseFov;
                owner.SnapToTargets();
                owner = null;
            }
        }

        /// <summary>Places the camera directly (used by cinematics and the trailer director).</summary>
        public void SetShot(Vector3 position, Vector3 lookAt, float fov = -1f, float roll = 0f)
        {
            transform.position = position;
            transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            if (cam != null) cam.fieldOfView = fov > 0f ? fov : baseFov;
        }

        /// <summary>
        /// A moving shot: position and target are sampled every frame from the callbacks for <paramref name="duration"/>
        /// seconds of unscaled time. Ends early if a skip was requested.
        /// </summary>
        public IEnumerator Shot(float duration, Func<float, Vector3> position, Func<float, Vector3> lookAt, float fovFrom, float fovTo)
        {
            float t = 0f;
            while (t < duration && !skipRequested)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / duration);
                SetShot(position(u), lookAt(u), Mathf.Lerp(fovFrom, fovTo, u));
                t += CinemaTime.Delta;
                yield return null;
            }
        }

        /// <summary>
        /// Pre-fight intro: crane down over the crowd, close-up of each fighter while its name card shows,
        /// then hands back to gameplay framing. <paramref name="showCard"/> receives the fighter whose card
        /// should show, or null when the cards should hide.
        /// </summary>
        public IEnumerator PlayIntro(FighterController player, FighterController opponent, Action<FighterController> showCard)
        {
            if (player == null || opponent == null) yield break;
            using (BeginCinematic())
            {
                Vector3 mid = (player.transform.position + opponent.transform.position) * 0.5f;
                // 1. crane: high over the stands, descending toward the ring
                yield return Shot(2.2f,
                    u => mid + Quaternion.Euler(0f, Mathf.Lerp(-35f, 10f, u), 0f) * new Vector3(0f, Mathf.Lerp(7.5f, 3.2f, u), Mathf.Lerp(-13f, -7.5f, u)),
                    u => mid + Vector3.up * Mathf.Lerp(0.6f, 1.2f, u), 52f, 44f);

                // 2. opponent hero shot: low angle orbit
                showCard?.Invoke(opponent);
                Vector3 o = opponent.transform.position;
                Vector3 oFwd = opponent.transform.forward;
                yield return Shot(1.9f,
                    u => o + Quaternion.Euler(0f, Mathf.Lerp(-28f, 18f, u), 0f) * (oFwd * 2.3f) + Vector3.up * 0.75f,
                    u => o + Vector3.up * Mathf.Lerp(1.35f, 1.6f, u), 38f, 32f);

                // 3. player hero shot
                showCard?.Invoke(player);
                Vector3 p = player.transform.position;
                Vector3 pFwd = player.transform.forward;
                yield return Shot(1.9f,
                    u => p + Quaternion.Euler(0f, Mathf.Lerp(24f, -16f, u), 0f) * (pFwd * 2.3f) + Vector3.up * 0.8f,
                    u => p + Vector3.up * Mathf.Lerp(1.3f, 1.55f, u), 38f, 32f);
                showCard?.Invoke(null);

                // 4. face-off: side-on, both robots, slow push in
                Vector3 axis = o - p; axis.y = 0f; axis.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, axis);
                yield return Shot(1.4f,
                    u => mid + side * Mathf.Lerp(4.6f, 3.6f, u) + Vector3.up * 1.0f,
                    u => mid + Vector3.up * 1.25f, 40f, 36f);
            }
        }

        /// <summary>Slow, low orbit around a fallen robot for the knockout moment.</summary>
        public IEnumerator PlayKnockout(FighterController winner, FighterController loser, float duration)
        {
            if (winner == null || loser == null) yield break;
            using (BeginCinematic())
            {
                Vector3 l = loser.transform.position;
                Vector3 w = winner.transform.position;
                Vector3 mid = Vector3.Lerp(w, l, 0.6f);
                float start = UnityEngine.Random.Range(0f, 360f);
                yield return Shot(duration,
                    u => mid + Quaternion.Euler(0f, start + u * 70f, 0f) * new Vector3(0f, Mathf.Lerp(0.45f, 0.9f, u), -3.1f),
                    u => Vector3.Lerp(l + Vector3.up * 0.4f, w + Vector3.up * 1.3f, u), 34f, 42f);
            }
        }

        // ------------------------------------------------------------------ gameplay framing

        private bool ComputeDesired(out Vector3 pos, out Quaternion rot)
        {
            pos = transform.position;
            rot = transform.rotation;
            if (playerTarget == null || opponentTarget == null) return false;

            Vector3 p = playerTarget.position;
            Vector3 o = opponentTarget.position;
            Vector3 toOpp = o - p;
            toOpp.y = 0f;
            float dist = toOpp.magnitude;
            Vector3 fwd = dist > 0.01f ? toOpp / dist : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            if (Mode == ViewMode.Broadcast)
            {
                // Stay on one side of the fight line; swap sides only when the camera would end up deep in the stands.
                Vector3 mid = Vector3.Lerp(p, o, 0.5f);
                float d = broadcastDistance + dist * 0.35f;
                Vector3 candidate = mid + right * broadcastSide * d;
                if (Mathf.Abs(candidate.x) > 6.5f || Mathf.Abs(candidate.z) > 6.5f) broadcastSide = -broadcastSide;
                pos = mid + right * broadcastSide * d - fwd * 0.6f + Vector3.up * broadcastHeight;
                Vector3 lookB = mid + Vector3.up * 1.2f;
                rot = Quaternion.LookRotation(lookB - pos, Vector3.up);
                return true;
            }

            float back = baseBackDistance + Mathf.Max(0f, dist - 1.6f) * extraBackPerMetre;
            pos = p - fwd * back + right * shoulderOffset + Vector3.up * (height + Mathf.Max(0f, dist - 2f) * 0.12f);

            Vector3 look = Vector3.Lerp(p, o, 0.62f) + Vector3.up * lookHeight;
            rot = Quaternion.LookRotation(look - pos, Vector3.up);
            return true;
        }

        private void LateUpdate()
        {
            if (cinematicDepth > 0) return;
            float dt = CinemaTime.Delta;

            if (koOrbitActive && opponentTarget != null)
            {
                koOrbitAngle += dt * 32f;
                Vector3 center = (playerTarget != null ? (playerTarget.position + opponentTarget.position) * 0.5f : opponentTarget.position) + Vector3.up * 1.1f;
                Vector3 offset = Quaternion.Euler(14f, koOrbitAngle - 20f, 0f) * new Vector3(0f, 0.8f, -4.2f);
                transform.position = Vector3.Lerp(transform.position, center + offset, dt * 5f);
                transform.LookAt(center);
                smoothedPos = transform.position;
                baseRotation = transform.rotation;
                return;
            }

            if (ComputeDesired(out var desiredPos, out var desiredRot))
            {
                float k = 1f - Mathf.Exp(-followSharpness * dt);
                smoothedPos = Vector3.Lerp(smoothedPos, desiredPos, k);
                baseRotation = Quaternion.Slerp(baseRotation, desiredRot, k);
            }

            Vector3 finalPos = smoothedPos;
            Quaternion finalRot = baseRotation;
            if (trauma > 0f)
            {
                float shake = trauma * trauma;
                Vector3 jitter = new Vector3(
                    (Mathf.PerlinNoise(Time.unscaledTime * 35f, 0f) - 0.5f) * 0.45f * shake,
                    (Mathf.PerlinNoise(0f, Time.unscaledTime * 35f) - 0.5f) * 0.45f * shake,
                    0f);
                finalPos += finalRot * jitter;
                finalRot *= Quaternion.Euler(jitter.y * 12f, jitter.x * 12f, 0f);
                trauma = Mathf.Max(0f, trauma - dt * 2.4f);
            }
            transform.SetPositionAndRotation(finalPos, finalRot);

            if (cam != null)
            {
                fovPunch = Mathf.Max(0f, fovPunch - dt * 28f);
                float modeFov = Mode == ViewMode.Broadcast ? baseFov - 4f : baseFov;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, modeFov + fovPunch, dt * 14f);
            }
        }
    }
}
