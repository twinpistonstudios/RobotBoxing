using System.Collections.Generic;
using IronKnuckle.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IronKnuckle.World
{
    /// <summary>
    /// Brings the open world to life at run time: wrecks, tire stacks, scrap piles, signal towers and burning barrels
    /// scattered between the gates, a slow day/dusk cycle, drifting dust, floating name tags above every gate and
    /// NPC, and a minimap. Everything is built from the scene's own materials, so it needs no extra assets.
    /// </summary>
    public class WastelandAtmosphere : MonoBehaviour
    {
        private class Tag { public Transform root; public CanvasGroup group; }
        private class Blink { public Light light; public float speed; public float phase; public float baseIntensity; }

        private readonly List<Tag> tags = new List<Tag>();
        private readonly List<Blink> lights = new List<Blink>();
        private readonly List<KeyValuePair<WastelandInteractable, RectTransform>> dots = new List<KeyValuePair<WastelandInteractable, RectTransform>>();
        private RectTransform playerDot;
        private WastelandPlayerController player;
        private Light sun;
        private Light rim;
        private Camera cam;
        private Material groundMat, hazardMat, emberMat, metalMat;
        private Material rustMat, steelMat, rubberMat, sandMat;
        private Font font;
        private Transform propsRoot;
        private ParticleSystem dust;
        private float cycleClock = 20f;

        private const float MapHalf = 52f;
        private const float MapSize = 210f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => { if (s.name == "WastelandHub") Spawn(); };
            if (SceneManager.GetActiveScene().name == "WastelandHub") Spawn();
        }

        private static void Spawn()
        {
            if (FindFirstObjectByType<WastelandAtmosphere>() != null) return;
            new GameObject("[WastelandAtmosphere]").AddComponent<WastelandAtmosphere>();
        }

        private void Start()
        {
            player = FindFirstObjectByType<WastelandPlayerController>();
            cam = Camera.main;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.name == "DesertSun") sun = l;
                else if (l.name == "HeatRim") rim = l;
            }

            var terrain = GameObject.Find("WastelandTerrain");
            if (terrain != null) groundMat = terrain.GetComponent<Renderer>().sharedMaterial;
            var interactables = FindObjectsByType<WastelandInteractable>(FindObjectsSortMode.None);
            foreach (var wi in interactables)
            {
                foreach (var r in wi.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "MarkerRing" && emberMat == null) emberMat = r.sharedMaterial;
                    else if (r.name == "GatePillar" && hazardMat == null) hazardMat = r.sharedMaterial;
                    else if (r.name == "Platform" && metalMat == null) metalMat = r.sharedMaterial;
                }
            }
            if (groundMat == null) groundMat = metalMat;
            if (hazardMat == null) hazardMat = metalMat != null ? metalMat : groundMat;
            if (metalMat == null) metalMat = hazardMat;

            RenderSettings.fogDensity = 0.0072f; // see the mesa walls and far gates through the haze
            MakeMaterials();
            BuildProps(interactables);
            BuildDust();
            BuildNameTags(interactables);
            BuildMinimap(interactables);
        }

        private static Material Lit(Color c, float smooth, float metal)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) return null;
            var m = new Material(sh);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        private void MakeMaterials()
        {
            rustMat = Lit(new Color(0.55f, 0.27f, 0.13f), 0.25f, 0.55f);
            steelMat = Lit(new Color(0.3f, 0.31f, 0.33f), 0.4f, 0.8f);
            rubberMat = Lit(new Color(0.06f, 0.055f, 0.05f), 0.15f, 0f);
            sandMat = Lit(new Color(0.62f, 0.38f, 0.24f), 0.1f, 0f);
            if (rustMat == null) { rustMat = steelMat = rubberMat = sandMat = metalMat; }
        }

        // ------------------------------------------------------------------ props

        private void BuildProps(WastelandInteractable[] interactables)
        {
            propsRoot = new GameObject("WastelandProps").transform;
            var rng = new System.Random(6);
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            int placed = 0, guard = 0;
            while (placed < 78 && guard++ < 2000)
            {
                float ang = F(0f, Mathf.PI * 2f);
                float radius = F(9f, 47f);
                var p = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                if (TooClose(p, interactables, 8.5f)) continue;
                float rot = F(0f, 360f);
                int kind = rng.Next(0, 100);
                if (kind < 18) Wreck(p, rot, rng);
                else if (kind < 36) TireStack(p, rot, rng);
                else if (kind < 62) ScrapPile(p, rot, rng);
                else if (kind < 74) SignalTower(p, rot, rng);
                else if (kind < 86) BurningBarrels(p, rot, rng);
                else RockSpire(p, rot, rng);
                placed++;
            }
        }

        private static bool TooClose(Vector3 p, WastelandInteractable[] list, float dist)
        {
            if (p.sqrMagnitude < 36f) return true;
            for (int i = 0; i < list.Length; i++)
            {
                Vector3 d = list[i].transform.position - p;
                d.y = 0f;
                if (d.sqrMagnitude < dist * dist) return true;
            }
            return false;
        }

        private GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, Color tint)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            if (mat == hazardMat) mat = rustMat;
            else if (mat == metalMat) mat = tint.r < 0.12f ? rubberMat : steelMat;
            else if (mat == groundMat) mat = sandMat;
            if (mat == null) mat = metalMat;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (mat != emberMat)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", Color.Lerp(mat.GetColor("_BaseColor"), tint, 0.6f));
                r.SetPropertyBlock(mpb);
            }
            else
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", tint);
                mpb.SetColor("_EmissionColor", tint * 2.2f);
                r.SetPropertyBlock(mpb);
            }
            return go;
        }

        private Transform NewProp(string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(propsRoot, false);
            t.position = pos;
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        private static Color Rust(System.Random rng, float dark = 1f)
        {
            float k = 0.55f + (float)rng.NextDouble() * 0.5f;
            return new Color(0.62f * k, 0.34f * k, 0.18f * k) * dark;
        }

        private void Wreck(Vector3 p, float yaw, System.Random rng)
        {
            var t = NewProp("Wreck", p, yaw);
            var body = Rust(rng);
            float tilt = (float)(rng.NextDouble() * 10 - 5);
            Part(PrimitiveType.Cube, t, new Vector3(0, 0.75f, 0), new Vector3(3.6f, 0.9f, 1.7f), Quaternion.Euler(0, 0, tilt), hazardMat, body);
            Part(PrimitiveType.Cube, t, new Vector3(-0.3f, 1.4f, 0), new Vector3(1.8f, 0.7f, 1.5f), Quaternion.Euler(0, 0, tilt), metalMat, body * 0.7f);
            var dark = new Color(0.07f, 0.06f, 0.06f);
            for (int i = 0; i < 4; i++)
            {
                if (rng.Next(0, 5) == 0) continue; // missing wheel
                float x = i < 2 ? -1.2f : 1.2f;
                float z = i % 2 == 0 ? -0.9f : 0.9f;
                Part(PrimitiveType.Cylinder, t, new Vector3(x, 0.38f, z), new Vector3(0.8f, 0.16f, 0.8f), Quaternion.Euler(90, 0, 0), metalMat, dark);
            }
        }

        private void TireStack(Vector3 p, float yaw, System.Random rng)
        {
            var t = NewProp("Tires", p, yaw);
            int n = rng.Next(2, 5);
            var dark = new Color(0.08f, 0.07f, 0.07f);
            for (int i = 0; i < n; i++)
                Part(PrimitiveType.Cylinder, t, new Vector3((float)(rng.NextDouble() * 0.2 - 0.1), 0.16f + i * 0.32f, (float)(rng.NextDouble() * 0.2 - 0.1)),
                    new Vector3(1.25f, 0.16f, 1.25f), Quaternion.identity, metalMat, dark);
        }

        private void ScrapPile(Vector3 p, float yaw, System.Random rng)
        {
            var t = NewProp("Scrap", p, yaw);
            int n = rng.Next(5, 9);
            for (int i = 0; i < n; i++)
            {
                float r = (float)rng.NextDouble() * 1.4f;
                float a = (float)(rng.NextDouble() * Mathf.PI * 2);
                float h = Mathf.Max(0.1f, 0.9f - r * 0.5f);
                var rot = Quaternion.Euler((float)rng.NextDouble() * 60, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 60);
                Part(PrimitiveType.Cube, t, new Vector3(Mathf.Cos(a) * r, h * 0.5f, Mathf.Sin(a) * r),
                    new Vector3(0.5f + (float)rng.NextDouble() * 0.9f, 0.25f + (float)rng.NextDouble() * 0.5f, 0.5f + (float)rng.NextDouble() * 0.9f),
                    rot, rng.Next(0, 3) == 0 ? hazardMat : metalMat, Rust(rng, 0.8f));
            }
        }

        private void SignalTower(Vector3 p, float yaw, System.Random rng)
        {
            var t = NewProp("Tower", p, yaw);
            float h = 7f + (float)rng.NextDouble() * 4f;
            var steel = new Color(0.22f, 0.2f, 0.2f);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * 0.7f, z = (i < 2 ? -1 : 1) * 0.7f;
                Part(PrimitiveType.Cube, t, new Vector3(x, h * 0.5f, z), new Vector3(0.18f, h, 0.18f), Quaternion.identity, metalMat, steel);
            }
            for (int y = 1; y < 4; y++)
                Part(PrimitiveType.Cube, t, new Vector3(0, y * h / 4f, 0), new Vector3(1.6f, 0.12f, 1.6f), Quaternion.identity, metalMat, steel);
            Part(PrimitiveType.Cube, t, new Vector3(0, h + 0.5f, 0), new Vector3(1.8f, 1f, 1.8f), Quaternion.identity, hazardMat, Rust(rng));
            if (emberMat != null)
            {
                var lamp = Part(PrimitiveType.Sphere, t, new Vector3(0, h + 1.3f, 0), Vector3.one * 0.55f, Quaternion.identity, emberMat, new Color(1f, 0.15f, 0.1f));
                AddLight(lamp.transform, new Color(1f, 0.2f, 0.12f), 3.5f, 14f, 1.6f, (float)rng.NextDouble() * 6f);
            }
        }

        private void BurningBarrels(Vector3 p, float yaw, System.Random rng)
        {
            var t = NewProp("Barrels", p, yaw);
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Cylinder, t, new Vector3(i * 0.85f - 0.8f, 0.55f, (float)(rng.NextDouble() * 0.5 - 0.25)), new Vector3(0.75f, 0.55f, 0.75f),
                    Quaternion.identity, hazardMat, Rust(rng, 0.9f));
            if (emberMat != null)
            {
                var flame = Part(PrimitiveType.Sphere, t, new Vector3(0, 1.35f, 0), new Vector3(0.8f, 1.1f, 0.8f), Quaternion.identity, emberMat, new Color(1f, 0.5f, 0.1f));
                AddLight(flame.transform, new Color(1f, 0.55f, 0.18f), 4.5f, 16f, 7f, (float)rng.NextDouble() * 6f);
            }
        }

        private void RockSpire(Vector3 p, float yaw, System.Random rng)
        {
            var t = NewProp("Rock", p, yaw);
            int n = rng.Next(2, 4);
            for (int i = 0; i < n; i++)
            {
                float h = 3f + (float)rng.NextDouble() * 5f;
                Part(PrimitiveType.Cube, t, new Vector3(i * 1.7f - 1.5f, h * 0.5f - 0.3f, (float)(rng.NextDouble() * 1.5 - 0.75)),
                    new Vector3(1.6f + (float)rng.NextDouble(), h, 1.6f + (float)rng.NextDouble()),
                    Quaternion.Euler((float)rng.NextDouble() * 8 - 4, (float)rng.NextDouble() * 90, (float)rng.NextDouble() * 8 - 4), groundMat, new Color(0.8f, 0.55f, 0.4f));
            }
        }

        private void AddLight(Transform at, Color col, float intensity, float range, float speed, float phase)
        {
            var go = new GameObject("PropLight");
            go.transform.SetParent(at, false);
            go.transform.localPosition = Vector3.up * 0.3f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            lights.Add(new Blink { light = l, speed = speed, phase = phase, baseIntensity = intensity });
        }

        // ------------------------------------------------------------------ dust

        private void BuildDust()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) return;
            var go = new GameObject("WastelandDust");
            dust = go.AddComponent<ParticleSystem>();
            var main = dust.main;
            main.loop = true;
            main.startLifetime = 9f;
            main.startSpeed = 0.5f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new Color(1f, 0.78f, 0.55f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 260;
            var emission = dust.emission;
            emission.rateOverTime = 30f;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(46f, 6f, 46f);
            var vel = dust.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = new Material(sh);
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            dust.Play();
        }

        // ------------------------------------------------------------------ name tags

        private void BuildNameTags(WastelandInteractable[] interactables)
        {
            foreach (var wi in interactables)
            {
                if (wi.pointType == WastelandPointType.SalvageCrate) continue;
                bool big = wi.pointType != WastelandPointType.StoryNPC;
                var root = new GameObject("NameTag");
                root.transform.SetParent(wi.transform, false);
                root.transform.localPosition = new Vector3(0f, big ? 5.1f : 3.9f, 0f);

                var canvasGo = new GameObject("Canvas");
                canvasGo.transform.SetParent(root.transform, false);
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var crt = canvasGo.GetComponent<RectTransform>();
                crt.sizeDelta = new Vector2(520f, 110f);
                crt.localScale = Vector3.one * 0.0065f;
                var group = canvasGo.AddComponent<CanvasGroup>();

                var bg = new GameObject("Bg").AddComponent<Image>();
                bg.transform.SetParent(canvasGo.transform, false);
                bg.color = new Color(0.05f, 0.04f, 0.04f, 0.72f);
                bg.raycastTarget = false;
                var brt = bg.rectTransform;
                brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;

                var accent = new GameObject("Accent").AddComponent<Image>();
                accent.transform.SetParent(canvasGo.transform, false);
                accent.color = TypeColor(wi.pointType);
                accent.raycastTarget = false;
                var art = accent.rectTransform;
                art.anchorMin = new Vector2(0f, 0f); art.anchorMax = new Vector2(1f, 0f);
                art.pivot = new Vector2(0.5f, 0f);
                art.sizeDelta = new Vector2(0f, 8f);

                var txt = new GameObject("Title").AddComponent<Text>();
                txt.transform.SetParent(canvasGo.transform, false);
                txt.font = font;
                txt.fontSize = 46;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.color = Color.white;
                txt.raycastTarget = false;
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                txt.text = wi.displayTitle;
                var trt = txt.rectTransform;
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(12f, 8f); trt.offsetMax = new Vector2(-12f, -4f);

                tags.Add(new Tag { root = root.transform, group = group });
            }
        }

        private static Color TypeColor(WastelandPointType t)
        {
            switch (t)
            {
                case WastelandPointType.GarageForge: return new Color(1f, 0.74f, 0.25f);
                case WastelandPointType.TournamentGate: return new Color(1f, 0.5f, 0.15f);
                case WastelandPointType.StoryNPC: return new Color(0.3f, 0.9f, 1f);
                case WastelandPointType.SalvageCrate: return new Color(0.4f, 1f, 0.5f);
                case WastelandPointType.SparringRing: return new Color(0.3f, 0.85f, 1f);
                case WastelandPointType.BlackMarketVault: return new Color(0.96f, 0.24f, 0.46f);
                default: return new Color(1f, 0.25f, 0.3f);
            }
        }

        // ------------------------------------------------------------------ minimap

        private void BuildMinimap(WastelandInteractable[] interactables)
        {
            var canvasGo = new GameObject("WastelandMinimap");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var frame = new GameObject("Frame").AddComponent<Image>();
            frame.transform.SetParent(canvasGo.transform, false);
            frame.color = new Color(1f, 0.62f, 0.15f, 0.9f);
            frame.raycastTarget = false;
            var frt = frame.rectTransform;
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(1f, 0.5f);
            frt.anchoredPosition = new Vector2(-24f, -10f);
            frt.sizeDelta = new Vector2(MapSize + 8f, MapSize + 8f);

            var panel = new GameObject("Map").AddComponent<Image>();
            panel.transform.SetParent(frame.transform, false);
            panel.color = new Color(0.1f, 0.06f, 0.04f, 0.86f);
            panel.raycastTarget = false;
            var prt = panel.rectTransform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(4f, 4f); prt.offsetMax = new Vector2(-4f, -4f);

            foreach (var wi in interactables)
            {
                bool crate = wi.pointType == WastelandPointType.SalvageCrate;
                var dot = NewDot(panel.transform, TypeColor(wi.pointType), crate ? 8f : 14f, crate);
                dots.Add(new KeyValuePair<WastelandInteractable, RectTransform>(wi, dot));
            }
            playerDot = NewDot(panel.transform, Color.white, 18f, false);
            playerDot.GetComponent<Image>().color = Color.white;
        }

        private static RectTransform NewDot(Transform parent, Color c, float size, bool round)
        {
            var img = new GameObject("Dot").AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = c;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            if (round) rt.localRotation = Quaternion.Euler(0, 0, 45f);
            return rt;
        }

        private static Vector2 ToMap(Vector3 world)
        {
            float k = (MapSize * 0.5f - 8f) / MapHalf;
            return new Vector2(world.x * k, world.z * k);
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            // flicker / blink
            for (int i = 0; i < lights.Count; i++)
            {
                var b = lights[i];
                if (b.light == null) continue;
                float n = Mathf.PerlinNoise(Time.time * b.speed, b.phase);
                b.light.intensity = b.baseIntensity * (0.55f + n * 0.9f);
            }

            // slow dusk cycle: 6 minutes from golden hour to red dusk and back
            cycleClock += Time.deltaTime;
            float u = 0.5f - 0.5f * Mathf.Cos(cycleClock / 360f * Mathf.PI * 2f); // 0 = noon-ish, 1 = deep dusk
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(46f, 9f, u), -42f + u * 18f, 0f);
                sun.intensity = Mathf.Lerp(2.1f, 1.0f, u);
                sun.color = Color.Lerp(new Color(1f, 0.86f, 0.62f), new Color(1f, 0.45f, 0.2f), u);
            }
            if (rim != null) rim.intensity = Mathf.Lerp(0.8f, 1.2f, u);
            RenderSettings.fogColor = Color.Lerp(new Color(0.3f, 0.16f, 0.09f), new Color(0.2f, 0.07f, 0.09f), u);
            if (cam != null)
            {
                cam.backgroundColor = RenderSettings.fogColor;
                if (dust != null) dust.transform.position = new Vector3(cam.transform.position.x - 14f, 3f, cam.transform.position.z);
            }

            // name tags face the camera and fade with distance
            if (cam != null)
            {
                Vector3 camPos = cam.transform.position;
                Vector3 pp = player != null ? player.transform.position : camPos;
                for (int i = 0; i < tags.Count; i++)
                {
                    var t = tags[i];
                    if (t.root == null) continue;
                    Vector3 toCam = camPos - t.root.position;
                    t.root.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                    float d = Vector3.Distance(pp, t.root.position);
                    t.group.alpha = Mathf.Clamp01((34f - d) / 14f);
                }
            }

            // minimap
            if (player != null && playerDot != null)
            {
                playerDot.anchoredPosition = ToMap(player.transform.position);
                playerDot.localRotation = Quaternion.Euler(0f, 0f, 45f - player.transform.eulerAngles.y);
            }
            for (int i = 0; i < dots.Count; i++)
            {
                var wi = dots[i].Key;
                if (wi == null) continue;
                var rt = dots[i].Value;
                bool on = wi.gameObject.activeInHierarchy;
                if (rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on);
                rt.anchoredPosition = ToMap(wi.transform.position);
            }
        }
    }
}
