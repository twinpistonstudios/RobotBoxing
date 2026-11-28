using UnityEngine;

namespace IronKnuckle.Combat
{
    public class CombatCameraController : MonoBehaviour
    {
        public Transform playerTarget;
        public Transform opponentTarget;
        public FighterController playerFighter;

        private Vector3 basePosition = new Vector3(-1.45f, 2.55f, -4.15f);
        private Quaternion baseRotation;
        private float baseFov = 48f;
        private float trauma;
        private float fovPunch;
        private bool koOrbitActive;
        private float koOrbitAngle;
        private Camera cam;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam != null) baseFov = cam.fieldOfView;
            basePosition = transform.position;
            baseRotation = transform.rotation;
        }

        public void AddTrauma(float amount, float fovKick = 0f)
        {
            trauma = Mathf.Clamp01(trauma + amount);
            fovPunch = Mathf.Max(fovPunch, fovKick);
        }

        public void AddDirectionalKick(Vector3 worldDir, float traumaAmount, float fovKick = 0f)
        {
            trauma = Mathf.Clamp01(trauma + traumaAmount);
            fovPunch = Mathf.Max(fovPunch, fovKick);
            if (worldDir.sqrMagnitude > 0.001f)
            {
                basePosition += worldDir.normalized * Mathf.Clamp(traumaAmount * 0.28f, 0.04f, 0.24f);
            }
        }

        public void SetKOOrbit(bool active)
        {
            koOrbitActive = active;
            koOrbitAngle = 0f;
        }

        private void LateUpdate()
        {
            if (koOrbitActive && opponentTarget != null)
            {
                koOrbitAngle += Time.unscaledDeltaTime * 32f;
                Vector3 center = (playerTarget != null ? (playerTarget.position + opponentTarget.position) * 0.5f : opponentTarget.position) + Vector3.up * 1.1f;
                Vector3 offset = Quaternion.Euler(14f, koOrbitAngle - 20f, 0f) * new Vector3(0f, 0.85f, -4.6f);
                transform.position = Vector3.Lerp(transform.position, center + offset, Time.unscaledDeltaTime * 5f);
                transform.LookAt(center);
                return;
            }

            Vector3 desiredPos = basePosition;
            Quaternion desiredRot = baseRotation;

            if (playerTarget != null && opponentTarget != null)
            {
                bool locked = playerFighter != null && playerFighter.IsLockedOn;
                Vector3 flatDelta = opponentTarget.position - playerTarget.position;
                flatDelta.y = 0f;
                Vector3 fightForward = flatDelta.sqrMagnitude > 0.01f ? flatDelta.normalized : playerTarget.forward;
                Vector3 fightRight = Vector3.Cross(Vector3.up, fightForward).normalized;

                float dist = flatDelta.magnitude;
                float extraBack = Mathf.Clamp((dist - 2.0f) * 0.42f, 0f, 2.4f);

                // Wider Free-Roam shoulder angle vs tighter Lock-On boxing angle
                float shoulderSide = locked ? -1.25f : -1.55f;
                float height = locked ? (2.25f + extraBack * 0.25f) : (2.72f + extraBack * 0.30f);
                float pullBack = (locked ? 2.85f : 3.45f) + extraBack;

                desiredPos = playerTarget.position
                    + fightRight * shoulderSide
                    + Vector3.up * height
                    - fightForward * pullBack;

                Vector3 lookTarget = Vector3.Lerp(playerTarget.position, opponentTarget.position, locked ? 0.62f : 0.50f) + Vector3.up * 1.28f;
                desiredRot = Quaternion.LookRotation(lookTarget - desiredPos);
            }

            basePosition = Vector3.Lerp(basePosition, desiredPos, Time.unscaledDeltaTime * 7.5f);
            baseRotation = Quaternion.Slerp(baseRotation, desiredRot, Time.unscaledDeltaTime * 9.5f);

            if (trauma > 0f)
            {
                float shake = trauma * trauma;
                Vector3 jitter = new Vector3(
                    (Mathf.PerlinNoise(Time.unscaledTime * 35f, 0f) - 0.5f) * 0.48f * shake,
                    (Mathf.PerlinNoise(0f, Time.unscaledTime * 35f) - 0.5f) * 0.48f * shake,
                    0f);
                transform.position = basePosition + jitter;
                transform.rotation = baseRotation * Quaternion.Euler(jitter.y * 12f, jitter.x * 12f, 0f);
                trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 2.4f);
            }
            else
            {
                transform.position = basePosition;
                transform.rotation = baseRotation;
            }

            if (cam != null)
            {
                fovPunch = Mathf.Max(0f, fovPunch - Time.unscaledDeltaTime * 28f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov + fovPunch, Time.unscaledDeltaTime * 14f);
            }
        }
    }
}
