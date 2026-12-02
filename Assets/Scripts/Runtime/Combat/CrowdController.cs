using System.Collections.Generic;
using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Brings the stands to life: each crowd section bobs on its own rhythm, the whole arena gets louder
    /// and jumpier after big hits, and camera flashes pop across the stands.
    /// Sections are pre-combined meshes, so animating them costs one transform per section.
    /// </summary>
    public class CrowdController : MonoBehaviour
    {
        public static CrowdController Instance { get; private set; }

        [Tooltip("Combined crowd meshes, one per stand section (filled at load time from the specs below).")]
        public Transform[] sections;
        [Tooltip("Small emissive quads scattered on the stands, blinked as camera flashes.")]
        public Renderer[] flashBulbs;

        [Header("Generated at load time")]
        [Tooltip("Who sits / stands where. Meshes are built from these when the arena loads, so the scene and the build stay small.")]
        public List<CrowdSectionSpec> specs = new List<CrowdSectionSpec>();
        public CrowdPalette palette = new CrowdPalette();
        public int maxFlashes = 40;

        [Range(0f, 1f)] public float idleExcitement = 0.18f;

        public float Excitement { get; private set; }

        private Vector3[] basePositions;
        private float[] phases;
        private float[] speeds;
        private float[] flashTimers;

        private void Awake()
        {
            Instance = this;
            if (specs != null && specs.Count > 0 && palette != null && palette.shirts != null && palette.shirts.Length > 0)
            {
                GenerateCrowd();
            }
            Excitement = idleExcitement;

            int n = sections != null ? sections.Length : 0;
            basePositions = new Vector3[n];
            phases = new float[n];
            speeds = new float[n];
            var rng = new System.Random(77);
            for (int i = 0; i < n; i++)
            {
                if (sections[i] == null) continue;
                basePositions[i] = sections[i].localPosition;
                phases[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                speeds[i] = 4.2f + (float)rng.NextDouble() * 2.4f;
            }

            int f = flashBulbs != null ? flashBulbs.Length : 0;
            flashTimers = new float[f];
            for (int i = 0; i < f; i++)
            {
                if (flashBulbs[i] != null) flashBulbs[i].enabled = false;
            }
        }

        private void GenerateCrowd()
        {
            var built = new List<Transform>();
            var spots = new List<Vector3>();
            foreach (var spec in specs)
            {
                var t = CrowdGenerator.BuildSection(spec, palette, transform, spots);
                if (t != null) built.Add(t);
            }
            sections = built.ToArray();

            var bulbs = new List<Renderer>();
            if (palette.flash != null && spots.Count > 0)
            {
                int step = Mathf.Max(1, spots.Count / Mathf.Max(1, maxFlashes));
                for (int i = 0; i < spots.Count && bulbs.Count < maxFlashes; i += step)
                {
                    var go = new GameObject("Flash_" + bulbs.Count);
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = spots[i];
                    go.transform.localScale = new Vector3(0.07f, 0.11f, 0.02f);
                    go.AddComponent<MeshFilter>().sharedMesh = ProcMesh.Cube;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = palette.flash;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bulbs.Add(r);
                }
            }
            flashBulbs = bulbs.ToArray();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Adds to the crowd's energy (0..1). Hits ~0.1, heavy hits ~0.35, knockdowns ~0.8.</summary>
        public void Excite(float amount)
        {
            Excitement = Mathf.Clamp01(Excitement + amount);
        }

        private void Update()
        {
            float dt = CinemaTime.Delta;
            float t = Time.unscaledTime;
            Excitement = Mathf.MoveTowards(Excitement, idleExcitement, dt * 0.22f);

            float amp = Mathf.Lerp(0.015f, 0.11f, Excitement);
            for (int i = 0; i < basePositions.Length; i++)
            {
                var s = sections[i];
                if (s == null) continue;
                float wave = Mathf.Sin(t * speeds[i] * Mathf.Lerp(0.55f, 1.25f, Excitement) + phases[i]);
                // excited fans jump (always up), calm fans sway
                float y = Excitement > 0.55f ? Mathf.Abs(wave) * amp * 1.4f : wave * amp;
                s.localPosition = basePositions[i] + new Vector3(0f, y, 0f);
            }

            for (int i = 0; i < flashTimers.Length; i++)
            {
                var b = flashBulbs[i];
                if (b == null) continue;
                if (flashTimers[i] > 0f)
                {
                    flashTimers[i] -= dt;
                    if (flashTimers[i] <= 0f) b.enabled = false;
                }
                else if (Random.value < dt * Mathf.Lerp(0.05f, 2.2f, Excitement))
                {
                    b.enabled = true;
                    flashTimers[i] = Random.Range(0.04f, 0.09f);
                }
            }
        }
    }
}
