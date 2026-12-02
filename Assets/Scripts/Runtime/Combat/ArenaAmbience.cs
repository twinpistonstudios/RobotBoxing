using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Small ambient motion for arenas: spinning warning beacons, flickering neon / bulbs and swaying
    /// hanging lamps. Everything is set up by the scene builder; this only animates it.
    /// </summary>
    public class ArenaAmbience : MonoBehaviour
    {
        [Tooltip("Rotated around their local Y axis (beacon heads, fans).")]
        public Transform[] spinners;
        public float spinSpeed = 220f;

        [Tooltip("Lights that flicker like old neon / bulbs.")]
        public Light[] flickerLights;
        [Tooltip("Hanging lamps that sway slightly (pivot at the cable top).")]
        public Transform[] swingers;

        private float[] baseIntensity;
        private float[] flickerSeed;

        private void Awake()
        {
            int n = flickerLights != null ? flickerLights.Length : 0;
            baseIntensity = new float[n];
            flickerSeed = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (flickerLights[i] == null) continue;
                baseIntensity[i] = flickerLights[i].intensity;
                flickerSeed[i] = Random.Range(0f, 100f);
            }
        }

        private void Update()
        {
            float t = Time.time;
            if (spinners != null)
            {
                foreach (var s in spinners)
                {
                    if (s != null) s.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
                }
            }

            for (int i = 0; i < baseIntensity.Length; i++)
            {
                var l = flickerLights[i];
                if (l == null) continue;
                float n = Mathf.PerlinNoise(t * 9f, flickerSeed[i]);
                // mostly steady, with the odd sharp dip
                float dip = n < 0.12f ? 0.25f : 1f;
                l.intensity = baseIntensity[i] * (0.9f + 0.1f * n) * dip;
            }

            if (swingers != null)
            {
                for (int i = 0; i < swingers.Length; i++)
                {
                    var s = swingers[i];
                    if (s == null) continue;
                    float a = Mathf.Sin(t * 0.9f + i * 1.7f) * 2.2f;
                    float b = Mathf.Cos(t * 0.7f + i * 2.3f) * 1.6f;
                    s.localRotation = Quaternion.Euler(a, 0f, b);
                }
            }
        }
    }
}
