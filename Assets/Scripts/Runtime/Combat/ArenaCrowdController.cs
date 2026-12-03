using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Lightweight zero-GC single-Update manager for animated Wasteland arena spectators & flickering oil braziers.
    /// </summary>
    public class ArenaCrowdController : MonoBehaviour
    {
        public Transform[] spectatorBodies;
        public Transform[] leftArms;
        public Transform[] rightArms;
        public Vector3[] baseBodyPositions;
        public float[] phaseOffsets;
        public float[] speedMults;

        public Transform[] flameCores;
        public Vector3[] flameBaseScales;
        public Light[] brazierLights;
        public float[] brazierBaseIntensities;

        private float hype01;
        private float excitementBoost;

        public void SetCrowdHype(float normalizedHype)
        {
            hype01 = Mathf.Clamp01(normalizedHype);
        }

        public void TriggerExcitement(float amount)
        {
            excitementBoost = Mathf.Clamp01(excitementBoost + amount);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;
            excitementBoost = Mathf.Max(0f, excitementBoost - dt * 0.85f);

            float energy = Mathf.Clamp01(0.18f + hype01 * 0.55f + excitementBoost * 0.95f);

            if (spectatorBodies != null)
            {
                int count = spectatorBodies.Length;
                for (int i = 0; i < count; i++)
                {
                    var body = spectatorBodies[i];
                    if (body == null) continue;

                    float ph = (phaseOffsets != null && i < phaseOffsets.Length) ? phaseOffsets[i] : (i * 0.73f);
                    float sp = (speedMults != null && i < speedMults.Length) ? speedMults[i] : 1f;
                    float animT = t * (3.2f + energy * 7.8f) * sp + ph;

                    float bounce = Mathf.Max(0f, Mathf.Sin(animT)) * (0.04f + energy * 0.34f);
                    float sway = Mathf.Sin(animT * 0.5f) * (2.5f + energy * 7.5f);

                    Vector3 bp = (baseBodyPositions != null && i < baseBodyPositions.Length) ? baseBodyPositions[i] : body.localPosition;
                    bp.y += bounce;
                    body.localPosition = bp;
                    body.localRotation = Quaternion.Euler(0f, body.localEulerAngles.y, sway);

                    float armLift = -22f - energy * 118f + Mathf.Sin(animT * 1.3f) * (10f + energy * 24f);
                    if (leftArms != null && i < leftArms.Length && leftArms[i] != null)
                    {
                        leftArms[i].localRotation = Quaternion.Euler(armLift, 0f, 18f + energy * 22f);
                    }
                    if (rightArms != null && i < rightArms.Length && rightArms[i] != null)
                    {
                        rightArms[i].localRotation = Quaternion.Euler(armLift * 0.95f, 0f, -18f - energy * 22f);
                    }
                }
            }

            if (flameCores != null)
            {
                for (int i = 0; i < flameCores.Length; i++)
                {
                    var f = flameCores[i];
                    if (f == null) continue;
                    float flk = 0.84f + Mathf.PerlinNoise(t * 7.5f + i * 3.1f, i * 1.7f) * (0.36f + energy * 0.45f);
                    Vector3 bs = (flameBaseScales != null && i < flameBaseScales.Length) ? flameBaseScales[i] : Vector3.one;
                    f.localScale = new Vector3(bs.x * Mathf.Lerp(0.9f, 1.15f, flk * 0.6f), bs.y * flk, bs.z * Mathf.Lerp(0.9f, 1.15f, flk * 0.6f));
                }
            }

            if (brazierLights != null)
            {
                for (int i = 0; i < brazierLights.Length; i++)
                {
                    var l = brazierLights[i];
                    if (l == null) continue;
                    float baseInt = (brazierBaseIntensities != null && i < brazierBaseIntensities.Length) ? brazierBaseIntensities[i] : 3.2f;
                    float flk = 0.85f + Mathf.PerlinNoise(t * 9.0f + i * 2.3f, 4.2f) * (0.32f + energy * 0.35f);
                    l.intensity = baseInt * flk;
                }
            }
        }
    }
}
