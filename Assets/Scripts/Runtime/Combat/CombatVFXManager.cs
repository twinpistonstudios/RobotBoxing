using System.Collections;
using System.Collections.Generic;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.Combat
{
    public class CombatVFXManager : MonoBehaviour
    {
        public Canvas worldPopupCanvas;
        public Sprite sparkSprite;

        private readonly List<ParticleSystem> sparkPool = new List<ParticleSystem>();
        private readonly ParticleSystem[] damageSmokes = new ParticleSystem[2];
        private readonly float[] damageSparkTimers = new float[2];
        private int sparkIdx;
        private Font runtimeFont;
        private Coroutine hitstopRoutine;

        private void Awake()
        {
            runtimeFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < 6; i++)
            {
                sparkPool.Add(CreateSparkBurst("SparkBurst_" + i));
            }
            for (int i = 0; i < damageSmokes.Length; i++)
            {
                damageSmokes[i] = CreateDamageSmoke("DamageSmoke_" + i);
            }
        }

        private ParticleSystem CreateSparkBurst(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.35f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 1.4f;
            main.maxParticles = 24;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            rend.material = new Material(shader);
            return ps;
        }

        private ParticleSystem CreateDamageSmoke(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new Color(0.20f, 0.22f, 0.26f, 0.55f);
            main.gravityModifier = -0.35f;
            main.maxParticles = 12;

            var emission = ps.emission;
            emission.rateOverTime = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.16f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            rend.material = new Material(shader);
            return ps;
        }

        public void TickFighterDamageWear(FighterController fighter, int slotIndex, float dt)
        {
            if (slotIndex < 0 || slotIndex >= damageSmokes.Length) return;
            var smoke = damageSmokes[slotIndex];

            if (fighter == null || fighter.State == FighterState.KO)
            {
                if (smoke != null && smoke.isPlaying) smoke.Stop();
                return;
            }

            int tier = fighter.DamageTier;
            Vector3 anchor = fighter.Builder != null && fighter.Builder.TorsoPivot != null
                ? fighter.Builder.TorsoPivot.position + Vector3.up * 0.18f
                : fighter.transform.position + Vector3.up * 1.25f;

            if (tier >= 1)
            {
                damageSparkTimers[slotIndex] -= dt;
                if (damageSparkTimers[slotIndex] <= 0f)
                {
                    damageSparkTimers[slotIndex] = tier >= 2 ? 0.65f : 1.35f;
                    SpawnImpactSparks(anchor, tier >= 2 ? new Color(1f, 0.38f, 0.15f) : new Color(0.35f, 0.90f, 1f), 5);
                }
            }

            if (smoke != null)
            {
                smoke.transform.position = anchor;
                if (tier >= 2 && !smoke.isPlaying) smoke.Play();
                else if (tier < 2 && smoke.isPlaying) smoke.Stop();
            }
        }

        public void SpawnImpactSparks(Vector3 worldPos, Color color, int count = 16)
        {
            if (sparkPool.Count == 0) return;
            var ps = sparkPool[sparkIdx];
            sparkIdx = (sparkIdx + 1) % sparkPool.Count;
            ps.transform.position = worldPos;
            var main = ps.main;
            main.startColor = color;
            var emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ps.Play();
        }

        public void SpawnDustPuff(Vector3 worldPos, float scale = 1f)
        {
            SpawnImpactSparks(new Vector3(worldPos.x, 0.14f, worldPos.z), new Color(0.84f, 0.66f, 0.44f, 0.85f), Mathf.Clamp(Mathf.RoundToInt(10f * scale), 6, 20));
        }

        public void SpawnFloatingText(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            if (worldPopupCanvas == null || Camera.main == null) return;
            Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos + Vector3.up * 0.25f);
            if (screenPos.z < 0f) return;

            var go = new GameObject("Popup_" + text);
            go.transform.SetParent(worldPopupCanvas.transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.position = screenPos;
            rt.sizeDelta = new Vector2(360f, 90f);
            rt.localScale = Vector3.one * scale;

            var txt = go.AddComponent<Text>();
            txt.font = runtimeFont;
            txt.text = text;
            txt.fontSize = 38;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.05f, 0.08f, 0.95f);
            outline.effectDistance = new Vector2(3f, -3f);

            StartCoroutine(AnimatePopup(rt, txt));
        }

        private IEnumerator AnimatePopup(RectTransform rt, Text txt)
        {
            float elapsed = 0f;
            float dur = 0.72f;
            Vector3 startPos = rt.position;
            Vector3 startScale = rt.localScale;
            while (elapsed < dur && rt != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = elapsed / dur;
                rt.position = startPos + new Vector3(0f, u * 75f, 0f);
                float pop = u < 0.2f ? Mathf.Lerp(1.35f, 1.0f, u / 0.2f) : 1.0f;
                rt.localScale = startScale * pop;
                Color c = txt.color;
                c.a = u > 0.6f ? Mathf.Lerp(1f, 0f, (u - 0.6f) / 0.4f) : 1f;
                txt.color = c;
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }

        public void SpawnShockwaveRing(Vector3 worldPos, Color color, float maxScale = 2.2f)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ImpactShockwave";
            var col = ring.GetComponent<Collider>();
            if (col != null) Destroy(col);
            ring.transform.position = worldPos;
            ring.transform.rotation = Quaternion.LookRotation(Camera.main != null ? (Camera.main.transform.position - worldPos).normalized : Vector3.forward) * Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(0.25f, 0.015f, 0.25f);

            var rend = ring.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3050;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.72f));
            rend.sharedMaterial = mat;

            StartCoroutine(AnimateShockwave(ring.transform, mat, color, maxScale));
        }

        private IEnumerator AnimateShockwave(Transform tr, Material mat, Color baseCol, float maxScale)
        {
            float elapsed = 0f;
            const float dur = 0.24f;
            while (elapsed < dur && tr != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - (1f - u) * (1f - u);
                float sc = Mathf.Lerp(0.25f, maxScale, ease);
                tr.localScale = new Vector3(sc, 0.012f, sc);
                if (mat != null)
                {
                    mat.SetColor("_BaseColor", new Color(baseCol.r, baseCol.g, baseCol.b, (1f - u) * 0.72f));
                }
                yield return null;
            }
            if (mat != null) Destroy(mat);
            if (tr != null) Destroy(tr.gameObject);
        }

        public void TriggerHitstop(float duration, float timeScale = 0.08f)
        {
            if (hitstopRoutine != null) StopCoroutine(hitstopRoutine);
            hitstopRoutine = StartCoroutine(HitstopCoroutine(duration, timeScale));
        }

        private IEnumerator HitstopCoroutine(float duration, float scale)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(duration);
            if (Time.timeScale > 0.001f && Time.timeScale < 0.95f) Time.timeScale = 1f;
            hitstopRoutine = null;
        }
    }
}
