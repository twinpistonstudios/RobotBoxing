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

        private struct ShockwaveEntry
        {
            public Transform tr;
            public Renderer rend;
            public Color color;
            public float maxScale;
            public float elapsed;
            public bool active;
        }

        private struct PopupEntry
        {
            public RectTransform rt;
            public Text text;
            public Vector3 startPos;
            public Vector3 startScale;
            public float elapsed;
            public bool active;
        }

        private readonly List<ParticleSystem> sparkPool = new List<ParticleSystem>();
        private readonly ParticleSystem[] damageSmokes = new ParticleSystem[2];
        private readonly float[] damageSparkTimers = new float[2];
        private readonly ParticleSystem.Burst[] burstCache = new ParticleSystem.Burst[1];

        private const int ShockwavePoolSize = 8;
        private readonly ShockwaveEntry[] shockwaves = new ShockwaveEntry[ShockwavePoolSize];
        private int shockwaveIdx;
        private Material sharedShockwaveMat;
        private MaterialPropertyBlock shockwaveMpb;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

        private const int PopupPoolSize = 12;
        private readonly PopupEntry[] popups = new PopupEntry[PopupPoolSize];
        private int popupIdx;

        private Material sharedSparkMat;
        private Material sharedSmokeMat;
        private int sparkIdx;
        private Font runtimeFont;
        private Coroutine hitstopRoutine;

        private void Awake()
        {
            runtimeFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            sharedSparkMat = new Material(particleShader);
            sharedSmokeMat = new Material(particleShader);

            for (int i = 0; i < 6; i++)
                sparkPool.Add(CreateSparkBurst("SparkBurst_" + i));
            for (int i = 0; i < damageSmokes.Length; i++)
                damageSmokes[i] = CreateDamageSmoke("DamageSmoke_" + i);

            InitializeShockwavePool();
            InitializePopupPool();
        }

        private void OnDestroy()
        {
            if (sharedShockwaveMat != null) Destroy(sharedShockwaveMat);
            if (sharedSparkMat != null) Destroy(sharedSparkMat);
            if (sharedSmokeMat != null) Destroy(sharedSmokeMat);
        }

        private void InitializeShockwavePool()
        {
            shockwaveMpb = new MaterialPropertyBlock();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            sharedShockwaveMat = new Material(shader);
            sharedShockwaveMat.SetFloat("_Surface", 1f);
            sharedShockwaveMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            sharedShockwaveMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            sharedShockwaveMat.SetInt("_ZWrite", 0);
            sharedShockwaveMat.renderQueue = 3050;
            sharedShockwaveMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            for (int i = 0; i < ShockwavePoolSize; i++)
            {
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "PooledShockwave_" + i;
                ring.transform.SetParent(transform, false);
                var col = ring.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var rend = ring.GetComponent<Renderer>();
                rend.sharedMaterial = sharedShockwaveMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
                ring.SetActive(false);

                shockwaves[i] = new ShockwaveEntry
                {
                    tr = ring.transform,
                    rend = rend,
                    active = false
                };
            }
        }

        private void InitializePopupPool()
        {
            if (worldPopupCanvas == null) return;
            for (int i = 0; i < PopupPoolSize; i++)
            {
                var go = new GameObject("PooledPopup_" + i);
                go.transform.SetParent(worldPopupCanvas.transform, false);
                var rt = go.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(380f, 92f);

                var txt = go.AddComponent<Text>();
                txt.font = runtimeFont;
                txt.fontSize = 38;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.raycastTarget = false;

                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(0.04f, 0.05f, 0.08f, 0.95f);
                outline.effectDistance = new Vector2(3f, -3f);

                go.SetActive(false);
                popups[i] = new PopupEntry { rt = rt, text = txt, active = false };
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < ShockwavePoolSize; i++)
            {
                if (!shockwaves[i].active) continue;
                shockwaves[i].elapsed += dt;
                float u = Mathf.Clamp01(shockwaves[i].elapsed / 0.24f);
                if (u >= 1f)
                {
                    shockwaves[i].active = false;
                    if (shockwaves[i].tr != null) shockwaves[i].tr.gameObject.SetActive(false);
                    continue;
                }
                float ease = 1f - (1f - u) * (1f - u);
                float sc = Mathf.Lerp(0.25f, shockwaves[i].maxScale, ease);
                shockwaves[i].tr.localScale = new Vector3(sc, 0.012f, sc);
                if (shockwaves[i].rend != null)
                {
                    Color bc = shockwaves[i].color;
                    shockwaves[i].rend.GetPropertyBlock(shockwaveMpb);
                    shockwaveMpb.SetColor(BaseColorPropId, new Color(bc.r, bc.g, bc.b, (1f - u) * 0.72f));
                    shockwaves[i].rend.SetPropertyBlock(shockwaveMpb);
                }
            }

            for (int i = 0; i < PopupPoolSize; i++)
            {
                if (!popups[i].active) continue;
                popups[i].elapsed += dt;
                float u = popups[i].elapsed / 0.72f;
                if (u >= 1f)
                {
                    popups[i].active = false;
                    if (popups[i].rt != null) popups[i].rt.gameObject.SetActive(false);
                    continue;
                }
                var rt = popups[i].rt;
                var txt = popups[i].text;
                if (rt == null || txt == null) continue;
                rt.position = popups[i].startPos + new Vector3(0f, u * 75f, 0f);
                float pop = u < 0.2f ? Mathf.Lerp(1.35f, 1.0f, u / 0.2f) : 1.0f;
                rt.localScale = popups[i].startScale * pop;
                Color c = txt.color;
                c.a = u > 0.6f ? Mathf.Lerp(1f, 0f, (u - 0.6f) / 0.4f) : 1f;
                txt.color = c;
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
            burstCache[0] = new ParticleSystem.Burst(0f, 16);
            emission.SetBursts(burstCache);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.sharedMaterial = sharedSparkMat;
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
            rend.sharedMaterial = sharedSmokeMat;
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
            burstCache[0] = new ParticleSystem.Burst(0f, (short)count);
            emission.SetBursts(burstCache);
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

            ref var slot = ref popups[popupIdx];
            popupIdx = (popupIdx + 1) % PopupPoolSize;
            if (slot.rt == null || slot.text == null) return;

            slot.rt.position = screenPos;
            slot.rt.localScale = Vector3.one * scale;
            slot.text.text = text;
            slot.text.color = color;
            slot.startPos = screenPos;
            slot.startScale = Vector3.one * scale;
            slot.elapsed = 0f;
            slot.active = true;
            slot.rt.gameObject.SetActive(true);
        }

        public void SpawnShockwaveRing(Vector3 worldPos, Color color, float maxScale = 2.2f)
        {
            ref var slot = ref shockwaves[shockwaveIdx];
            shockwaveIdx = (shockwaveIdx + 1) % ShockwavePoolSize;
            if (slot.tr == null) return;

            slot.tr.position = worldPos;
            slot.tr.rotation = Quaternion.LookRotation(Camera.main != null ? (Camera.main.transform.position - worldPos).normalized : Vector3.forward) * Quaternion.Euler(90f, 0f, 0f);
            slot.tr.localScale = new Vector3(0.25f, 0.015f, 0.25f);
            slot.color = color;
            slot.maxScale = maxScale;
            slot.elapsed = 0f;
            slot.active = true;
            if (slot.rend != null)
            {
                slot.rend.GetPropertyBlock(shockwaveMpb);
                shockwaveMpb.SetColor(BaseColorPropId, new Color(color.r, color.g, color.b, 0.72f));
                slot.rend.SetPropertyBlock(shockwaveMpb);
            }
            slot.tr.gameObject.SetActive(true);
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
