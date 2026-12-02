using System.Collections.Generic;
using IronKnuckle.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronKnuckle.Editor
{
    /// <summary>
    /// Procedural building blocks for the fight venues: materials, low-poly primitives, detailed crowds
    /// (bodies, clothes, hands, faces with eyes / brows / mouths, hair and hats) and the three arenas.
    /// Everything is generated, so the project needs no imported art for these scenes.
    /// </summary>
    internal static class ArenaKit
    {
        private const string MatDir = "Assets/Art/Materials/Arena";
        private const string EnvTex = "Assets/Art/Textures/Env/";
        private const string CrowdDir = "Assets/Art/Models/Arena/Crowd";

        // ------------------------------------------------------------------ meshes

        private static Mesh cube, sphere, sphereLo, capsule, cylinder, cylinderOct;

        internal static Mesh Cube
        {
            get
            {
                if (cube == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube = tmp.GetComponent<MeshFilter>().sharedMesh;
                    Object.DestroyImmediate(tmp);
                }
                return cube;
            }
        }

        internal static Mesh Sphere => sphere != null ? sphere : (sphere = Prim("Sphere", () => LowSphere(10, 7)));
        internal static Mesh SphereLo => sphereLo != null ? sphereLo : (sphereLo = Prim("SphereLo", () => LowSphere(6, 4)));
        internal static Mesh Capsule => capsule != null ? capsule : (capsule = Prim("Capsule", () => LowCapsule(8, 2)));
        internal static Mesh Cylinder => cylinder != null ? cylinder : (cylinder = Prim("Cylinder", () => LowCylinder(10)));
        internal static Mesh CylinderOct => cylinderOct != null ? cylinderOct : (cylinderOct = Prim("CylinderOct", () => LowCylinder(8)));
        internal static Mesh Cone => cone != null ? cone : (cone = Prim("Cone", () => LowCone(16)));

        private static Mesh cone;

        /// <summary>Generated meshes must live in asset files, otherwise saved scenes lose them.</summary>
        private static Mesh Prim(string name, System.Func<Mesh> make)
        {
            string path = "Assets/Art/Models/Arena/Prim_" + name + ".asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            EnsureFolders();
            m = make();
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Forgets cached meshes so a rebuild regenerates them from scratch.</summary>
        internal static void ResetMeshes()
        {
            foreach (var n in new[] { "Sphere", "SphereLo", "Capsule", "Cylinder", "CylinderOct", "Cone", "Tyre" })
                AssetDatabase.DeleteAsset("Assets/Art/Models/Arena/Prim_" + n + ".asset");
            sphere = sphereLo = capsule = cylinder = cylinderOct = cone = tyreMesh = null;
        }

        /// <summary>Sphere of diameter 1.</summary>
        internal static Mesh LowSphere(int u, int v)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            for (int i = 0; i <= v; i++)
            {
                float phi = Mathf.PI * i / v - Mathf.PI * 0.5f;
                for (int j = 0; j <= u; j++)
                {
                    float th = Mathf.PI * 2f * j / u;
                    var n = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th));
                    verts.Add(n * 0.5f);
                    norms.Add(n);
                    uvs.Add(new Vector2((float)j / u, (float)i / v));
                }
            }
            var tris = new List<int>();
            for (int i = 0; i < v; i++)
            {
                for (int j = 0; j < u; j++)
                {
                    int a = i * (u + 1) + j, b = a + u + 1;
                    tris.AddRange(new[] { a, b + 1, b, a, a + 1, b + 1 });
                }
            }
            return Finish(verts, norms, uvs, tris);
        }

        /// <summary>Capsule of diameter 1 and height 2 (like Unity's primitive).</summary>
        internal static Mesh LowCapsule(int segs, int capRings)
        {
            var rings = new List<Vector3>(); // (y, radius, normalY)
            for (int i = capRings; i >= 1; i--)
            {
                float t = Mathf.PI * 0.5f * i / (capRings + 1);
                rings.Add(new Vector3(-0.5f - 0.5f * Mathf.Sin(t), Mathf.Cos(t), -Mathf.Sin(t)));
            }
            rings.Add(new Vector3(-0.5f, 1f, 0f));
            rings.Add(new Vector3(0.5f, 1f, 0f));
            for (int i = 1; i <= capRings; i++)
            {
                float t = Mathf.PI * 0.5f * i / (capRings + 1);
                rings.Add(new Vector3(0.5f + 0.5f * Mathf.Sin(t), Mathf.Cos(t), Mathf.Sin(t)));
            }
            var verts = new List<Vector3> { new Vector3(0f, -1f, 0f) };
            var norms = new List<Vector3> { Vector3.down };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0f) };
            foreach (var ring in rings)
            {
                for (int s = 0; s < segs; s++)
                {
                    float ang = Mathf.PI * 2f * s / segs;
                    var radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    verts.Add(radial * ring.y * 0.5f + Vector3.up * ring.x);
                    norms.Add((radial * ring.y + Vector3.up * ring.z).normalized);
                    uvs.Add(new Vector2((float)s / segs, ring.x * 0.5f + 0.5f));
                }
            }
            verts.Add(new Vector3(0f, 1f, 0f));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 1f));
            int top = verts.Count - 1;
            var tris = new List<int>();
            for (int s = 0; s < segs; s++) tris.AddRange(new[] { 0, 1 + (s + 1) % segs, 1 + s });
            for (int r = 0; r < rings.Count - 1; r++)
            {
                int a0 = 1 + r * segs, b0 = 1 + (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int s1 = (s + 1) % segs;
                    tris.AddRange(new[] { a0 + s, b0 + s1, b0 + s, a0 + s, a0 + s1, b0 + s1 });
                }
            }
            int last = 1 + (rings.Count - 1) * segs;
            for (int s = 0; s < segs; s++) tris.AddRange(new[] { top, last + s, last + (s + 1) % segs });
            return Finish(verts, norms, uvs, tris);
        }

        /// <summary>Capped cylinder, diameter 1 and height 2 (like Unity's primitive). UV v runs along the height.</summary>
        internal static Mesh LowCylinder(int segs)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int k = 0; k <= 1; k++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float ang = Mathf.PI * 2f * s / segs;
                    var radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    verts.Add(radial * 0.5f + Vector3.up * (k == 0 ? -1f : 1f));
                    norms.Add(radial);
                    uvs.Add(new Vector2((float)s / segs, k));
                }
            }
            for (int s = 0; s < segs; s++)
            {
                int a = s, b = s + segs + 1;
                tris.AddRange(new[] { a, b + 1, b, a, a + 1, b + 1 });
            }
            for (int cap = 0; cap <= 1; cap++)
            {
                float y = cap == 0 ? -1f : 1f;
                var n = cap == 0 ? Vector3.down : Vector3.up;
                int c = verts.Count;
                verts.Add(new Vector3(0f, y, 0f)); norms.Add(n); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s < segs; s++)
                {
                    float ang = Mathf.PI * 2f * s / segs;
                    verts.Add(new Vector3(Mathf.Cos(ang) * 0.5f, y, Mathf.Sin(ang) * 0.5f));
                    norms.Add(n);
                    uvs.Add(new Vector2(Mathf.Cos(ang) * 0.5f + 0.5f, Mathf.Sin(ang) * 0.5f + 0.5f));
                }
                for (int s = 0; s < segs; s++)
                {
                    int i0 = c + 1 + s, i1 = c + 1 + (s + 1) % segs;
                    if (cap == 0) tris.AddRange(new[] { c, i0, i1 });
                    else tris.AddRange(new[] { c, i1, i0 });
                }
            }
            return Finish(verts, norms, uvs, tris);
        }

        private static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            // Unity front faces: Cross(b - a, c - a) points outward. Flip the whole mesh if most faces point in.
            float score = 0f;
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                score += Vector3.Dot(c, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]);
            }
            if (score < 0f)
            {
                for (int i = 0; i < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------------ materials

        private static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        internal static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art/Materials")) AssetDatabase.CreateFolder("Assets/Art", "Materials");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Art/Materials", "Arena");
            if (!AssetDatabase.IsValidFolder("Assets/Art/Models/Arena")) AssetDatabase.CreateFolder("Assets/Art/Models", "Arena");
            if (!AssetDatabase.IsValidFolder(CrowdDir)) AssetDatabase.CreateFolder("Assets/Art/Models/Arena", "Crowd");
        }

        /// <summary>Marks *_n.png as normal maps and gives the chain-link alpha, aniso and full resolution.</summary>
        internal static void ConfigureEnvTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Textures/Env" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool normal = path.EndsWith("_n.png");
                bool alpha = path.EndsWith("chainlink.png");
                var wantType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType == wantType && imp.anisoLevel == 16 && imp.alphaIsTransparency == alpha && imp.maxTextureSize == 2048) continue;
                imp.textureType = wantType;
                imp.anisoLevel = 16;
                imp.filterMode = FilterMode.Trilinear;
                imp.maxTextureSize = 2048;
                imp.mipmapEnabled = true;
                imp.alphaIsTransparency = alpha;
                imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }

        private static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(EnvTex + name + ".png");

        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        internal static void ResetCache() => cache.Clear();

        private static Material Mat(string name, System.Action<Material> setup)
        {
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Lit);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Lit;
            setup(m);
            EditorUtility.SetDirty(m);
            cache[name] = m;
            return m;
        }

        /// <summary>Plain lit surface.</summary>
        internal static Material Solid(string name, Color c, float smooth = 0.35f, float metal = 0f)
        {
            return Mat(name, m =>
            {
                m.SetTexture("_BaseMap", null);
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            });
        }

        /// <summary>Textured lit surface with optional normal map and tiling.</summary>
        internal static Material Textured(string name, string tex, Color tint, float tiling, float smooth = 0.3f, float metal = 0f, float bump = 1f)
        {
            return Mat(name, m =>
            {
                m.SetTexture("_BaseMap", Tex(tex));
                m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                m.SetColor("_BaseColor", tint);
                var n = Tex(tex + "_n");
                if (n != null)
                {
                    m.SetTexture("_BumpMap", n);
                    m.SetFloat("_BumpScale", bump);
                    m.EnableKeyword("_NORMALMAP");
                }
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                m.DisableKeyword("_EMISSION");
            });
        }

        /// <summary>Glowing surface (neon, bulbs, LED). Values above 1 bloom.</summary>
        internal static Material Glow(string name, Color hdr, string tex = null)
        {
            return Mat(name, m =>
            {
                m.SetColor("_BaseColor", tex != null ? Color.white : hdr * 0.2f);
                m.SetTexture("_BaseMap", tex != null ? Tex(tex) : null);
                m.SetFloat("_Smoothness", 0.6f);
                m.SetFloat("_Metallic", 0f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", hdr);
                m.SetTexture("_EmissionMap", tex != null ? Tex(tex) : null);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
        }

        /// <summary>Two-sided alpha-tested material (chain-link fence).</summary>
        internal static Material Cutout(string name, string tex, float tiling)
        {
            return Mat(name, m =>
            {
                m.SetTexture("_BaseMap", Tex(tex));
                m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.4f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f);
                m.doubleSidedGI = true;
                m.SetFloat("_Smoothness", 0.55f);
                m.SetFloat("_Metallic", 0.8f);
                m.renderQueue = (int)RenderQueue.AlphaTest;
            });
        }

        // ------------------------------------------------------------------ scene objects

        internal static GameObject Piece(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3? euler = null, bool castShadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        internal static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, Vector3? euler = null, bool shadows = false)
            => Piece(name, parent, Cube, mat, pos, size, euler, shadows);

        /// <summary>Cylinder from <paramref name="a"/> to <paramref name="b"/> with the given radius.</summary>
        internal static GameObject Beam(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat, bool shadows = false, Mesh mesh = null)
        {
            Vector3 d = b - a;
            var go = Piece(name, parent, mesh ?? Cylinder, mat, (a + b) * 0.5f, new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f), null, shadows);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            return go;
        }

        internal static Light AddLight(string name, Transform parent, LightType type, Vector3 pos, Color color, float intensity, float range, Vector3? lookAt = null, float angle = 60f, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            if (lookAt.HasValue) go.transform.LookAt(lookAt.Value);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            if (type == LightType.Spot)
            {
                l.spotAngle = angle;
                l.innerSpotAngle = angle * 0.55f;
            }
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        internal static void AddReflectionProbe(Transform parent, Vector3 center, Vector3 size)
        {
            var go = new GameObject("ReflectionProbe");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            p.resolution = 256;
            p.size = size;
            p.boxProjection = true;
            p.hdr = true;
            p.intensity = 1f;
        }

        internal static GameObject Sign(string name, Transform parent, string tex, Vector3 pos, float width, Vector3 euler, Color glowColor)
        {
            var mat = Glow("Mat_" + tex, Color.white * 2.2f, tex);
            var go = Box(name, parent, pos, new Vector3(width, width * 0.375f, 0.06f), mat, euler);
            // a real light so the sign tints the area around it
            AddLight(name + "_Light", go.transform.parent, LightType.Point, pos + Quaternion.Euler(euler) * Vector3.back * 0.6f, glowColor, 3.5f, 6f);
            return go;
        }

        // ------------------------------------------------------------------ crowd (specs only; meshes are built at load time)

        /// <summary>Materials for crowds, created as assets so the runtime generator can reference them.</summary>
        internal static CrowdPalette MakePalette()
        {
            return new CrowdPalette
            {
                shirts = new[]
                {
                    Solid("Crowd_Shirt_Black", new Color(0.08f, 0.08f, 0.09f), 0.15f),
                    Solid("Crowd_Shirt_Red", new Color(0.55f, 0.09f, 0.08f), 0.2f),
                    Solid("Crowd_Shirt_Blue", new Color(0.1f, 0.25f, 0.6f), 0.2f),
                    Solid("Crowd_Shirt_White", new Color(0.82f, 0.82f, 0.84f), 0.2f),
                    Solid("Crowd_Shirt_Mustard", new Color(0.72f, 0.5f, 0.1f), 0.2f),
                    Solid("Crowd_Shirt_Green", new Color(0.18f, 0.38f, 0.2f), 0.2f),
                    Solid("Crowd_Shirt_Plaid", new Color(0.5f, 0.22f, 0.14f), 0.2f),
                    Solid("Crowd_Shirt_Denim", new Color(0.24f, 0.34f, 0.5f), 0.25f),
                },
                skins = new[]
                {
                    Solid("Crowd_Skin_A", new Color(0.92f, 0.72f, 0.58f), 0.38f),
                    Solid("Crowd_Skin_B", new Color(0.76f, 0.54f, 0.4f), 0.38f),
                    Solid("Crowd_Skin_C", new Color(0.52f, 0.35f, 0.24f), 0.38f),
                    Solid("Crowd_Skin_D", new Color(0.32f, 0.21f, 0.15f), 0.38f),
                },
                hairs = new[]
                {
                    Solid("Crowd_Hair_Black", new Color(0.04f, 0.035f, 0.03f), 0.45f),
                    Solid("Crowd_Hair_Brown", new Color(0.22f, 0.13f, 0.07f), 0.4f),
                    Solid("Crowd_Hair_Blond", new Color(0.72f, 0.56f, 0.3f), 0.4f),
                    Solid("Crowd_Hair_Grey", new Color(0.55f, 0.55f, 0.55f), 0.35f),
                    Solid("Crowd_Hair_Red", new Color(0.45f, 0.14f, 0.05f), 0.4f),
                },
                pants = new[]
                {
                    Solid("Crowd_Jeans", new Color(0.15f, 0.2f, 0.32f), 0.25f),
                    Solid("Crowd_Pants_Khaki", new Color(0.45f, 0.4f, 0.3f), 0.2f),
                    Solid("Crowd_Pants_Black", new Color(0.07f, 0.07f, 0.08f), 0.2f),
                },
                hats = new[]
                {
                    Solid("Crowd_Hat_Leather", new Color(0.36f, 0.22f, 0.12f), 0.3f),
                    Solid("Crowd_Hat_Straw", new Color(0.78f, 0.66f, 0.42f), 0.15f),
                    Solid("Crowd_Hat_Black", new Color(0.06f, 0.06f, 0.07f), 0.3f),
                    Solid("Crowd_Hat_Red", new Color(0.6f, 0.1f, 0.1f), 0.3f),
                },
                eyeWhite = Solid("Crowd_EyeWhite", new Color(0.95f, 0.95f, 0.93f), 0.8f),
                pupil = Solid("Crowd_Pupil", new Color(0.03f, 0.02f, 0.02f), 0.9f),
                mouth = Solid("Crowd_Mouth", new Color(0.25f, 0.06f, 0.06f), 0.5f),
                cup = Solid("Crowd_Cup", new Color(0.75f, 0.1f, 0.1f), 0.4f),
                cupLiquid = Solid("Crowd_Beer", new Color(0.85f, 0.6f, 0.15f), 0.8f),
                glow = new[]
                {
                    Glow("Crowd_Glow_Cyan", new Color(0.2f, 1.8f, 2.6f)),
                    Glow("Crowd_Glow_Amber", new Color(2.6f, 1.2f, 0.25f)),
                    Glow("Crowd_Glow_Magenta", new Color(2.4f, 0.3f, 1.8f)),
                },
                flash = Glow("Crowd_CameraFlash", new Color(9f, 9f, 8.5f)),
            };
        }

        /// <summary>Removes crowd meshes that older builder versions saved as assets.</summary>
        internal static void ClearCrowdAssets(string prefix)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { CrowdDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith(prefix)) AssetDatabase.DeleteAsset(path);
            }
        }

        private static void Fan(CrowdSectionSpec sec, Vector3 worldFeet, float yaw, System.Random rng, int detail)
        {
            sec.fans.Add(new FanSpec { feet = worldFeet - sec.origin, yaw = yaw, seed = rng.Next(), detail = detail });
        }

        private static float YawTowardCentre(Vector3 p) => Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg;

        /// <summary>Rings of standing fans around a round arena. Each ring and 45-degree slice is one animated section.</summary>
        internal static List<CrowdSectionSpec> CrowdRings(string prefix, float[] radii, float[] heights, CrowdStyle style, int seed)
        {
            var sections = new List<CrowdSectionSpec>();
            var rng = new System.Random(seed);
            for (int r = 0; r < radii.Length; r++)
            {
                float radius = radii[r];
                for (int sl = 0; sl < 8; sl++)
                {
                    float a0 = sl * 45f;
                    var sec = new CrowdSectionSpec
                    {
                        name = $"{prefix}_{r}_{sl}",
                        style = style,
                        origin = Quaternion.Euler(0f, a0 + 22.5f, 0f) * new Vector3(0f, heights[r], radius)
                    };
                    int count = Mathf.FloorToInt(radius * Mathf.Deg2Rad * 45f / 0.56f);
                    for (int i = 0; i < count; i++)
                    {
                        if (rng.NextDouble() < 0.06) continue;
                        float ang = a0 + (i + 0.5f) * 45f / count + ((float)rng.NextDouble() - 0.5f) * 2f;
                        float rr = radius + ((float)rng.NextDouble() - 0.5f) * 0.18f;
                        Vector3 world = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, heights[r], rr);
                        Fan(sec, world, YawTowardCentre(world), rng, r < 2 ? 2 : 1);
                    }
                    sections.Add(sec);
                }
            }
            return sections;
        }

        // ------------------------------------------------------------------ STEEL DOME (stadium) crowd

        /// <summary>Seated crowd on the four tiered stands of the stadium (stand geometry is built by the caller).</summary>
        internal static List<CrowdSectionSpec> StadiumCrowd(int rows)
        {
            var style = new CrowdStyle { cap = 0.2f, beanie = 0.08f, bald = 0.08f, glowStick = 0.35f, cup = 0.15f, cheer = 0.3f, standing = false };
            var rng = new System.Random(1337);
            var sections = new List<CrowdSectionSpec>();
            for (int side = 0; side < 4; side++)
            {
                var dir = Quaternion.Euler(0f, side * 90f, 0f);
                float yaw = side * 90f + 180f;
                for (int r = 0; r < rows; r++)
                {
                    float dist = 8.2f + r * 1.05f;
                    float y = -0.5f + r * 0.62f;
                    float width = 2f * dist + 2f;
                    var sec = new CrowdSectionSpec { name = $"Dome_{side}_{r}", style = style, origin = dir * new Vector3(0f, y, dist) };
                    int seats = Mathf.FloorToInt(width / 0.62f);
                    for (int i = 0; i < seats; i++)
                    {
                        if (rng.NextDouble() < 0.08) continue;
                        float x = -width / 2f + 0.31f + i * 0.62f + ((float)rng.NextDouble() - 0.5f) * 0.12f;
                        Fan(sec, dir * new Vector3(x, y + 0.31f, dist + 0.12f), yaw, rng, r < 3 ? 2 : 1);
                    }
                    sections.Add(sec);
                }
            }
            return sections;
        }

        /// <summary>Extra broadcast dressing for the stadium: press row, corner stools, ring steps, volumetric beams.</summary>
        internal static void DressStadium(Transform root)
        {
            var table = Solid("Dome_PressTable", new Color(0.06f, 0.07f, 0.09f), 0.5f, 0.3f);
            var screen = Glow("Dome_Monitor", new Color(0.4f, 0.9f, 1.6f));
            var chrome = Solid("Dome_Chrome", new Color(0.8f, 0.82f, 0.86f), 0.85f, 1f);
            var stool = Solid("Dome_Stool", new Color(0.12f, 0.12f, 0.14f), 0.4f, 0.4f);
            var bucket = Solid("Dome_Bucket", new Color(0.75f, 0.12f, 0.12f), 0.5f);
            var step = Solid("Dome_Steps", new Color(0.15f, 0.16f, 0.2f), 0.4f, 0.6f);

            // ringside press table with monitors and mics
            Box("PressTable", root, new Vector3(0f, -0.08f, -6.6f), new Vector3(6f, 0.75f, 0.8f), table, null, true);
            for (int i = -2; i <= 2; i++)
            {
                Box($"Monitor_{i}", root, new Vector3(i * 1.2f, 0.42f, -6.45f), new Vector3(0.55f, 0.34f, 0.04f), screen, new Vector3(-12f, 180f, 0f));
                Beam($"Mic_{i}", root, new Vector3(i * 1.2f + 0.3f, 0.3f, -6.4f), new Vector3(i * 1.2f + 0.36f, 0.62f, -6.3f), 0.012f, chrome);
            }
            // corner stools and buckets in two corners
            foreach (var c in new[] { new Vector3(-4.95f, -0.15f, -4.95f), new Vector3(4.95f, -0.15f, 4.95f) })
            {
                Piece("CornerStool", root, CylinderOct, stool, c + new Vector3(0f, 0.1f, 0f), new Vector3(0.5f, 0.25f, 0.5f));
                Piece("CornerBucket", root, CylinderOct, bucket, c + new Vector3(0.6f * Mathf.Sign(c.x), 0f, 0f), new Vector3(0.32f, 0.18f, 0.32f));
            }
            // ring steps
            for (int s = 0; s < 3; s++)
                Box("RingStep_" + s, root, new Vector3(-3.2f, -0.45f + s * 0.18f, -5.3f + s * 0.25f), new Vector3(1.2f, 0.18f, 0.5f), step);

            // volumetric light beams from the lighting rig (additive cones)
            var beamMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Dome_LightBeam.mat");
            if (beamMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                beamMat = new Material(sh);
                AssetDatabase.CreateAsset(beamMat, MatDir + "/Dome_LightBeam.mat");
            }
            beamMat.SetFloat("_Surface", 1f);
            beamMat.SetFloat("_Blend", 2f); // additive
            // additive: the colour itself is the added light, keep it faint so the ring is not washed out
            beamMat.SetColor("_BaseColor", new Color(0.05f, 0.055f, 0.065f, 1f));
            beamMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            beamMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            beamMat.SetFloat("_DstBlend", (float)BlendMode.One);
            beamMat.SetFloat("_ZWrite", 0f);
            beamMat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(beamMat);
            var coneMesh = Cone;
            for (int side = 0; side < 4; side++)
            {
                var dir = Quaternion.Euler(0f, side * 90f, 0f);
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 lamp = dir * new Vector3(k * 2.4f, 5.9f, 3.6f);
                    Vector3 target = new Vector3(-lamp.x * 0.25f, 0f, -lamp.z * 0.25f);
                    var cone = Piece($"LightBeam_{side}_{k}", root, coneMesh, beamMat, lamp, new Vector3(2.6f, (lamp - target).magnitude, 2.6f));
                    cone.transform.localRotation = Quaternion.FromToRotation(Vector3.down, (target - lamp).normalized);
                }
            }
        }

        /// <summary>Open cone: apex at the origin, base (radius 0.5) at y = -1.</summary>
        private static Mesh LowCone(int segs)
        {
            var v = new List<Vector3> { Vector3.zero };
            var n = new List<Vector3> { Vector3.up };
            var uv = new List<Vector2> { new Vector2(0.5f, 1f) };
            var t = new List<int>();
            for (int s = 0; s <= segs; s++)
            {
                float a = Mathf.PI * 2f * s / segs;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(radial * 0.5f + Vector3.down);
                n.Add((radial + Vector3.up * 0.5f).normalized);
                uv.Add(new Vector2((float)s / segs, 0f));
            }
            for (int s = 0; s < segs; s++) t.AddRange(new[] { 0, s + 2, s + 1 });
            var m = new Mesh { name = "LightCone" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ RUST BARN

        /// <summary>
        /// Country barn venue: octagonal log fence ring on packed dirt and straw, hay bales, plank walls,
        /// roof trusses with swinging pendant lamps and string lights, a bar with bottles and neon, and a
        /// rowdy standing crowd at the rails (cowboy hats, cups raised).
        /// </summary>
        internal static void BuildRustBarn(Transform root, CrowdController crowd, ArenaAmbience ambience)
        {
            var dirt = Textured("Barn_Dirt", "dirt_hay", Color.white, 7f, 0.12f, 0f, 1.2f);
            var ringDirt = Textured("Barn_RingDirt", "dirt_hay", new Color(1f, 0.95f, 0.88f), 3f, 0.1f, 0f, 1.4f);
            var log = Textured("Barn_Log", "wood_log", Color.white, 1f, 0.2f, 0f, 1.2f);
            var planks = Textured("Barn_Planks", "wood_planks", new Color(0.82f, 0.76f, 0.7f), 4f, 0.22f, 0f, 1f);
            var darkWood = Textured("Barn_DarkWood", "wood_planks", new Color(0.45f, 0.36f, 0.3f), 2f, 0.3f, 0f, 1f);
            var hay = Textured("Barn_Hay", "dirt_hay", new Color(1.35f, 1.15f, 0.7f), 1f, 0.05f, 0f, 1.5f);
            var iron = Solid("Barn_Iron", new Color(0.12f, 0.12f, 0.13f), 0.45f, 0.9f);
            var bulb = Glow("Barn_Bulb", new Color(4f, 2.6f, 1.1f));
            var shade = Solid("Barn_LampShade", new Color(0.18f, 0.24f, 0.2f), 0.55f, 0.8f);
            var rope = Solid("Barn_Rope", new Color(0.55f, 0.45f, 0.3f), 0.1f);

            // floor: whole barn dirt, slightly raised packed ring dirt
            Box("BarnFloor", root, new Vector3(0f, -0.06f, 0f), new Vector3(28f, 0.1f, 28f), dirt);
            Piece("RingDirt", root, CylinderOct, ringDirt, new Vector3(0f, -0.04f, 0f), new Vector3(9.4f, 0.03f, 9.4f), new Vector3(0f, 22.5f, 0f));

            // octagonal log fence, radius 4.6
            const float fenceR = 4.6f;
            var posts = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                posts[i] = new Vector3(Mathf.Sin(a) * fenceR, 0f, Mathf.Cos(a) * fenceR);
                Beam("FencePost_" + i, root, posts[i] + Vector3.down * 0.2f, posts[i] + Vector3.up * 1.55f, 0.15f, log, true);
                Piece("PostCap_" + i, root, Sphere, log, posts[i] + Vector3.up * 1.55f, new Vector3(0.3f, 0.12f, 0.3f));
            }
            float[] railH = { 0.42f, 0.86f, 1.32f };
            for (int i = 0; i < 8; i++)
            {
                Vector3 a = posts[i], b = posts[(i + 1) % 8];
                for (int r = 0; r < railH.Length; r++)
                {
                    float sag = r == 2 ? 0f : 0.02f;
                    Beam($"Rail_{i}_{r}", root, a + Vector3.up * railH[r], b + Vector3.up * (railH[r] - sag), r == 2 ? 0.1f : 0.08f, log, r == 2);
                }
                // rope lashings at the posts
                Piece($"Lash_{i}", root, CylinderOct, rope, a + Vector3.up * railH[2], new Vector3(0.36f, 0.05f, 0.36f));
            }

            // hay bales outside the fence, some stacked
            var rng = new System.Random(5);
            for (int i = 0; i < 14; i++)
            {
                float a = i * (360f / 14f) + (float)rng.NextDouble() * 8f;
                float r = 8.3f + (float)rng.NextDouble() * 0.6f;
                Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.28f, r);
                Box("HayBale_" + i, root, p, new Vector3(1.1f, 0.55f, 0.55f), hay, new Vector3(0f, a + 90f, 0f), true);
                if (i % 3 == 0) Box("HayBaleTop_" + i, root, p + Vector3.up * 0.55f, new Vector3(1.05f, 0.55f, 0.55f), hay, new Vector3(0f, a + 80f, 0f), true);
            }
            // loose straw scattered on the ring
            for (int i = 0; i < 60; i++)
            {
                float a = (float)rng.NextDouble() * 360f;
                float r = (float)rng.NextDouble() * 4.3f;
                Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, -0.015f, r);
                Box("Straw_" + i, root, p, new Vector3(0.22f, 0.01f, 0.012f), hay, new Vector3(0f, (float)rng.NextDouble() * 180f, 0f));
            }

            // barn shell: walls, gable roof, trusses
            const float half = 13f, wallH = 6.5f;
            for (int side = 0; side < 4; side++)
            {
                var dir = Quaternion.Euler(0f, side * 90f, 0f);
                Box("Wall_" + side, root, dir * new Vector3(0f, wallH * 0.5f, half), new Vector3(half * 2f, wallH, 0.3f), planks, new Vector3(0f, side * 90f, 0f));
                for (int k = -3; k <= 3; k++)
                    Box($"WallStud_{side}_{k}", root, dir * new Vector3(k * 3.8f, wallH * 0.5f, half - 0.22f), new Vector3(0.3f, wallH, 0.2f), darkWood, new Vector3(0f, side * 90f, 0f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var roof = Box("Roof_" + s, root, new Vector3(s * half * 0.5f, wallH + 2.1f, 0f), new Vector3(half * 1.12f, 0.25f, half * 2f), darkWood, new Vector3(0f, 0f, s * -18f));
            }
            for (int k = -2; k <= 2; k++)
            {
                float z = k * 4.6f;
                Box("TieBeam_" + k, root, new Vector3(0f, wallH, z), new Vector3(half * 2f, 0.35f, 0.3f), darkWood, null, true);
                Box("KingPost_" + k, root, new Vector3(0f, wallH + 2f, z), new Vector3(0.28f, 4f, 0.28f), darkWood);
                for (int s = -1; s <= 1; s += 2)
                    Box($"Rafter_{k}_{s}", root, new Vector3(s * half * 0.5f, wallH + 1.9f, z), new Vector3(half * 1.08f, 0.26f, 0.24f), darkWood, new Vector3(0f, 0f, s * -18f));
            }

            // pendant lamps over the ring (swinging) + string lights along the tie beams
            var swingers = new List<Transform>();
            var flicker = new List<Light>();
            Vector3[] lampSpots = { new Vector3(-1.6f, 0f, -1.6f), new Vector3(1.6f, 0f, -1.6f), new Vector3(-1.6f, 0f, 1.6f), new Vector3(1.6f, 0f, 1.6f) };
            for (int i = 0; i < lampSpots.Length; i++)
            {
                var pivot = new GameObject("LampPivot_" + i).transform;
                pivot.SetParent(root, false);
                pivot.localPosition = lampSpots[i] + Vector3.up * wallH;
                Beam("LampCable", pivot, Vector3.zero, Vector3.down * 1.9f, 0.012f, iron);
                Piece("LampShade", pivot, Cone, shade, Vector3.down * 1.75f, new Vector3(0.75f, 0.35f, 0.75f));
                Piece("LampBulb", pivot, Sphere, bulb, Vector3.down * 2.05f, Vector3.one * 0.16f);
                var l = AddLight("LampLight", pivot, LightType.Spot, Vector3.down * 2.05f, new Color(1f, 0.78f, 0.5f), 26f, 12f, null, 95f, i == 0);
                l.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                swingers.Add(pivot);
                if (i == 3) flicker.Add(l);
            }
            for (int k = -2; k <= 2; k++)
            {
                for (int b = 0; b < 22; b++)
                {
                    float x = -half + 1f + b * ((half * 2f - 2f) / 21f);
                    float sag = Mathf.Sin(b / 21f * Mathf.PI) * 0.55f;
                    Piece($"StringBulb_{k}_{b}", root, SphereLo, bulb, new Vector3(x, wallH - 0.25f - sag, k * 4.6f + 0.2f), Vector3.one * 0.09f);
                }
                AddLight("StringGlow_" + k, root, LightType.Point, new Vector3(0f, wallH - 0.8f, k * 4.6f), new Color(1f, 0.7f, 0.35f), 2.2f, 9f);
            }

            // the bar along the back wall: counter, stools, shelves with bottles, taps, neon
            var counter = Textured("Barn_Counter", "wood_planks", new Color(0.55f, 0.38f, 0.26f), 1.5f, 0.55f);
            Box("BarCounter", root, new Vector3(0f, 0.55f, 11.2f), new Vector3(9f, 1.1f, 0.9f), counter, null, true);
            Box("BarTop", root, new Vector3(0f, 1.12f, 11.1f), new Vector3(9.3f, 0.06f, 1.1f), Solid("Barn_BarTop", new Color(0.2f, 0.11f, 0.06f), 0.75f));
            for (int i = 0; i < 9; i++)
            {
                Piece("BarStool_" + i, root, CylinderOct, Solid("Barn_StoolSeat", new Color(0.35f, 0.08f, 0.06f), 0.5f), new Vector3(-4f + i, 0.78f, 10.35f), new Vector3(0.42f, 0.05f, 0.42f));
                Beam("StoolLeg_" + i, root, new Vector3(-4f + i, 0f, 10.35f), new Vector3(-4f + i, 0.75f, 10.35f), 0.03f, iron);
            }
            var glassMats = new[]
            {
                Solid("Barn_Bottle_Green", new Color(0.1f, 0.35f, 0.15f), 0.92f),
                Solid("Barn_Bottle_Amber", new Color(0.5f, 0.25f, 0.05f), 0.92f),
                Solid("Barn_Bottle_Clear", new Color(0.7f, 0.75f, 0.75f), 0.95f),
                Solid("Barn_Bottle_Blue", new Color(0.1f, 0.2f, 0.5f), 0.92f),
            };
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float y = 1.8f + shelf * 0.62f;
                Box("Shelf_" + shelf, root, new Vector3(0f, y, 12.62f), new Vector3(8f, 0.06f, 0.4f), darkWood);
                for (int b = 0; b < 26; b++)
                {
                    var g = glassMats[rng.Next(glassMats.Length)];
                    float x = -3.8f + b * 0.3f + (float)rng.NextDouble() * 0.06f;
                    float h = 0.22f + (float)rng.NextDouble() * 0.12f;
                    Piece("Bottle", root, CylinderOct, g, new Vector3(x, y + h * 0.5f + 0.03f, 12.6f), new Vector3(0.08f, h * 0.5f, 0.08f));
                    Piece("BottleNeck", root, CylinderOct, g, new Vector3(x, y + h + 0.08f, 12.6f), new Vector3(0.03f, 0.06f, 0.03f));
                }
            }
            for (int t = -1; t <= 1; t++)
            {
                Beam("BeerTap_" + t, root, new Vector3(t * 0.4f, 1.15f, 11.25f), new Vector3(t * 0.4f, 1.5f, 11.25f), 0.03f, Solid("Barn_Brass", new Color(0.8f, 0.6f, 0.25f), 0.85f, 1f));
            }

            Sign("Sign_BoltBarn", root, "sign_barn", new Vector3(0f, 4.6f, 12.7f), 4.2f, new Vector3(0f, 180f, 0f), new Color(1f, 0.25f, 0.2f));
            Sign("Sign_Bar", root, "sign_bar", new Vector3(-9.5f, 3.4f, 12.7f), 2.6f, new Vector3(0f, 180f, 0f), new Color(0.2f, 0.8f, 1f));
            var neonLight = AddLight("NeonFlicker", root, LightType.Point, new Vector3(-9.5f, 3.4f, 12f), new Color(0.2f, 0.8f, 1f), 3f, 6f);
            flicker.Add(neonLight);

            // wall decor: wagon wheels, horseshoes, barrels, team flags
            for (int s = -1; s <= 1; s += 2)
            {
                var wheel = new GameObject("WagonWheel_" + s).transform;
                wheel.SetParent(root, false);
                wheel.localPosition = new Vector3(s * 12.75f, 2.6f, -3f);
                wheel.localRotation = Quaternion.Euler(0f, 90f, 0f);
                for (int sp = 0; sp < 12; sp++)
                {
                    float a = sp * 30f * Mathf.Deg2Rad;
                    Vector3 rim0 = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 1.1f;
                    Vector3 rim1 = new Vector3(Mathf.Cos(a + 0.5236f), Mathf.Sin(a + 0.5236f), 0f) * 1.1f;
                    Beam("Spoke", wheel, Vector3.zero, rim0, 0.035f, darkWood);
                    Beam("Rim", wheel, rim0, rim1, 0.06f, darkWood);
                }
                Piece("Hub", wheel, CylinderOct, iron, Vector3.zero, new Vector3(0.25f, 0.08f, 0.25f), new Vector3(90f, 0f, 0f));
            }
            for (int i = 0; i < 8; i++)
            {
                float x = -11.5f + i * 0.9f;
                Piece("Barrel_" + i, root, Cylinder, Textured("Barn_Barrel", "wood_planks", new Color(0.6f, 0.42f, 0.3f), 1f, 0.3f), new Vector3(x, 0.5f, -11.6f), new Vector3(0.75f, 0.5f, 0.75f), null, true);
                Piece("BarrelHoop_" + i, root, CylinderOct, iron, new Vector3(x, 0.75f, -11.6f), new Vector3(0.78f, 0.02f, 0.78f));
            }
            var flagRed = Solid("Barn_FlagRed", new Color(0.6f, 0.1f, 0.08f), 0.1f);
            var flagBlue = Solid("Barn_FlagBlue", new Color(0.1f, 0.2f, 0.55f), 0.1f);
            for (int i = 0; i < 10; i++)
            {
                float x = -9f + i * 2f;
                Box("Pennant_" + i, root, new Vector3(x, wallH - 0.7f, -12.8f), new Vector3(0.9f, 1.4f, 0.02f), i % 2 == 0 ? flagRed : flagBlue);
            }

            // crowd at the rails: four standing rings, back rows on raised boards
            var style = new CrowdStyle { cowboyHat = 0.45f, cap = 0.15f, bald = 0.08f, cup = 0.45f, glowStick = 0f, cheer = 0.32f, standing = true };
            var sections = CrowdRings("Barn", new[] { 5.35f, 5.95f, 6.6f, 7.25f }, new[] { 0f, 0.08f, 0.32f, 0.56f }, style, 77);
            for (int r = 2; r < 4; r++)
            {
                // risers so back rows can see over the front
                Piece("Riser_" + r, root, CylinderOct, darkWood, new Vector3(0f, (r == 2 ? 0.32f : 0.56f) - 0.12f, 0f), new Vector3(2f * (r == 2 ? 6.9f : 7.55f), 0.12f, 2f * (r == 2 ? 6.9f : 7.55f)), new Vector3(0f, 22.5f, 0f));
            }
            crowd.specs = sections;
            crowd.palette = MakePalette();
            crowd.maxFlashes = 24;
            crowd.idleExcitement = 0.3f;

            ambience.swingers = swingers.ToArray();
            ambience.flickerLights = flicker.ToArray();

            AddReflectionProbe(root, new Vector3(0f, 2f, 0f), new Vector3(26f, 9f, 26f));

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.12f, 0.08f, 0.05f);
            RenderSettings.fogStartDistance = 10f;
            RenderSettings.fogEndDistance = 32f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.19f, 0.13f);
        }

        // ------------------------------------------------------------------ SCRAP PIT

        /// <summary>
        /// Underground warehouse cage: steel deck in a chain-link octagon, concrete floor, stacked shipping
        /// containers with fans on top, a catwalk ring packed with spectators, rotating red beacons, steam
        /// vents, scrap heaps and green neon.
        /// </summary>
        internal static void BuildScrapPit(Transform root, CrowdController crowd, ArenaAmbience ambience)
        {
            var concrete = Textured("Pit_Concrete", "concrete", Color.white, 8f, 0.28f, 0f, 0.8f);
            var deck = Textured("Pit_Deck", "rust_metal", new Color(0.85f, 0.85f, 0.85f), 3f, 0.45f, 0.7f, 1.2f);
            var rust = Textured("Pit_Rust", "rust_metal", Color.white, 1.5f, 0.35f, 0.6f, 1.2f);
            var corr = Textured("Pit_Corrugated", "corrugated", new Color(0.7f, 0.72f, 0.75f), 3f, 0.4f, 0.6f, 1.5f);
            var mesh = Cutout("Pit_ChainLink", "chainlink", 6f);
            var steel = Solid("Pit_Steel", new Color(0.22f, 0.23f, 0.25f), 0.6f, 0.95f);
            var hazard = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Mat_Hazard.mat") ?? steel;
            var red = Glow("Pit_BeaconRed", new Color(5f, 0.2f, 0.1f));
            var lampGlow = Glow("Pit_LampGlow", new Color(3f, 3.2f, 3.4f));
            Material[] containerCols =
            {
                Textured("Pit_Container_Red", "corrugated", new Color(0.65f, 0.16f, 0.12f), 2f, 0.35f, 0.5f, 1.6f),
                Textured("Pit_Container_Blue", "corrugated", new Color(0.12f, 0.28f, 0.55f), 2f, 0.35f, 0.5f, 1.6f),
                Textured("Pit_Container_Green", "corrugated", new Color(0.16f, 0.42f, 0.22f), 2f, 0.35f, 0.5f, 1.6f),
                Textured("Pit_Container_Orange", "corrugated", new Color(0.75f, 0.38f, 0.1f), 2f, 0.35f, 0.5f, 1.6f),
            };

            Box("PitFloor", root, new Vector3(0f, -0.35f, 0f), new Vector3(40f, 0.1f, 40f), concrete);
            Piece("RingDeck", root, CylinderOct, deck, new Vector3(0f, -0.15f, 0f), new Vector3(9.6f, 0.15f, 9.6f), new Vector3(0f, 22.5f, 0f), false);
            Piece("RingDeckEdge", root, CylinderOct, hazard, new Vector3(0f, -0.16f, 0f), new Vector3(10.1f, 0.13f, 10.1f), new Vector3(0f, 22.5f, 0f));

            // chain-link octagon cage, radius 4.6, 3.4 m tall
            const float cageR = 4.6f, cageH = 3.4f;
            var posts = new Vector3[8];
            var spinners = new List<Transform>();
            var flicker = new List<Light>();
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                posts[i] = new Vector3(Mathf.Sin(a) * cageR, 0f, Mathf.Cos(a) * cageR);
                Beam("CagePost_" + i, root, posts[i], posts[i] + Vector3.up * cageH, 0.08f, steel, true);
                if (i % 2 == 0)
                {
                    // rotating red beacon on every other post
                    var beacon = new GameObject("Beacon_" + i).transform;
                    beacon.SetParent(root, false);
                    beacon.localPosition = posts[i] + Vector3.up * (cageH + 0.15f);
                    Piece("BeaconDome", beacon, Sphere, red, Vector3.zero, new Vector3(0.22f, 0.18f, 0.22f));
                    var bl = AddLight("BeaconLight", beacon, LightType.Spot, Vector3.zero, new Color(1f, 0.1f, 0.05f), 18f, 14f, null, 40f);
                    bl.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
                    spinners.Add(beacon);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                Vector3 a = posts[i], b = posts[(i + 1) % 8];
                Vector3 mid = (a + b) * 0.5f + Vector3.up * cageH * 0.5f;
                float width = (b - a).magnitude;
                float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg + 90f;
                Piece("CagePanel_" + i, root, Cube, mesh, mid, new Vector3(width, cageH, 0.01f), new Vector3(0f, yaw, 0f));
                Beam($"CageTopRail_{i}", root, a + Vector3.up * cageH, b + Vector3.up * cageH, 0.05f, steel);
                Beam($"CageMidRail_{i}", root, a + Vector3.up * 1.3f, b + Vector3.up * 1.3f, 0.035f, steel);
                Beam($"CageFootRail_{i}", root, a + Vector3.up * 0.05f, b + Vector3.up * 0.05f, 0.05f, steel);
            }

            // caged work lamps above the ring, hanging from a truss square
            for (int s = 0; s < 4; s++)
            {
                var dir = Quaternion.Euler(0f, s * 90f, 0f);
                Box("Truss_" + s, root, dir * new Vector3(0f, 6.6f, 2.6f), new Vector3(5.6f, 0.25f, 0.25f), steel);
                Vector3 lp = dir * new Vector3(0f, 6.3f, 2.6f);
                Piece("WorkLamp_" + s, root, CylinderOct, steel, lp, new Vector3(0.6f, 0.15f, 0.6f));
                Piece("WorkLampGlow_" + s, root, CylinderOct, lampGlow, lp + Vector3.down * 0.16f, new Vector3(0.5f, 0.02f, 0.5f));
                var l = AddLight("WorkLampLight_" + s, root, LightType.Spot, lp + Vector3.down * 0.2f, new Color(0.85f, 0.95f, 1f), 30f, 14f, new Vector3(-lp.x * 0.3f, 0f, -lp.z * 0.3f), 70f, s == 0);
                if (s == 2) flicker.Add(l);
            }

            // warehouse shell
            const float half = 17f, wallH = 11f;
            for (int side = 0; side < 4; side++)
            {
                var dir = Quaternion.Euler(0f, side * 90f, 0f);
                Box("PitWall_" + side, root, dir * new Vector3(0f, wallH * 0.5f - 0.4f, half), new Vector3(half * 2f, wallH, 0.3f), corr, new Vector3(0f, side * 90f, 0f));
                for (int k = -3; k <= 3; k++)
                    Box($"Column_{side}_{k}", root, dir * new Vector3(k * 5f, wallH * 0.5f - 0.4f, half - 0.4f), new Vector3(0.45f, wallH, 0.45f), rust, new Vector3(0f, side * 90f, 0f), true);
            }
            for (int k = -3; k <= 3; k++)
                Box("RoofGirder_" + k, root, new Vector3(0f, wallH - 0.4f, k * 5f), new Vector3(half * 2f, 0.6f, 0.3f), rust);
            Box("Ceiling", root, new Vector3(0f, wallH, 0f), new Vector3(half * 2f, 0.2f, half * 2f), corr);

            // catwalk ring at 3.4 m, radius 9.6 - 10.8, with railing
            const float cwIn = 9.6f, cwOut = 11f, cwY = 3.4f;
            for (int i = 0; i < 16; i++)
            {
                float a0 = i * 22.5f, a1 = a0 + 22.5f;
                Vector3 pi0 = Quaternion.Euler(0f, a0, 0f) * new Vector3(0f, cwY, cwIn);
                Vector3 pi1 = Quaternion.Euler(0f, a1, 0f) * new Vector3(0f, cwY, cwIn);
                Vector3 mid = Quaternion.Euler(0f, (a0 + a1) * 0.5f, 0f) * new Vector3(0f, cwY - 0.05f, (cwIn + cwOut) * 0.5f);
                Box("CatwalkPlate_" + i, root, mid, new Vector3((pi1 - pi0).magnitude + 0.5f, 0.1f, cwOut - cwIn), deck, new Vector3(0f, (a0 + a1) * 0.5f, 0f), true);
                Beam("CatwalkRail_" + i, root, pi0 + Vector3.up * 1.05f, pi1 + Vector3.up * 1.05f, 0.03f, steel);
                Beam("CatwalkRailMid_" + i, root, pi0 + Vector3.up * 0.55f, pi1 + Vector3.up * 0.55f, 0.02f, steel);
                Beam("CatwalkStanchion_" + i, root, pi0, pi0 + Vector3.up * 1.05f, 0.025f, steel);
                if (i % 2 == 0) Beam("CatwalkLeg_" + i, root, mid + Vector3.down * 3.7f, mid, 0.1f, rust, true);
            }

            // shipping containers in the corners (fans stand on the two front ones)
            var rng = new System.Random(9);
            Vector3[] cpos = { new Vector3(-13f, 0.95f, -13f), new Vector3(13f, 0.95f, -13f), new Vector3(-13f, 0.95f, 13f), new Vector3(13f, 0.95f, 13f), new Vector3(-13f, 3.55f, 13f), new Vector3(13f, 3.55f, -13f) };
            for (int i = 0; i < cpos.Length; i++)
            {
                float yaw = (i % 2 == 0 ? 45f : -45f) + (float)rng.NextDouble() * 10f;
                Box("Container_" + i, root, cpos[i], new Vector3(6f, 2.6f, 2.45f), containerCols[i % containerCols.Length], new Vector3(0f, yaw, 0f), true);
                // door bars
                for (int b = -1; b <= 1; b += 2)
                    Box("ContainerBar", root, cpos[i] + Quaternion.Euler(0f, yaw, 0f) * new Vector3(3.02f, 0f, b * 0.5f), new Vector3(0.04f, 2.4f, 0.05f), steel, new Vector3(0f, yaw, 0f));
            }

            // scrap heaps: tilted rusty plates, tyres, drums, old robot limbs
            var tyre = Solid("Pit_Tyre", new Color(0.05f, 0.05f, 0.05f), 0.25f);
            var drum = Solid("Pit_Drum", new Color(0.18f, 0.32f, 0.5f), 0.45f, 0.6f);
            var robotScrap = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Mat_GunmetalBase.mat") ?? steel;
            Vector3[] heaps = { new Vector3(-14f, 0f, 2f), new Vector3(14f, 0f, -3f), new Vector3(3f, 0f, -14.5f), new Vector3(-4f, 0f, 14.5f) };
            foreach (var h in heaps)
            {
                for (int k = 0; k < 14; k++)
                {
                    Vector3 p = h + new Vector3(((float)rng.NextDouble() - 0.5f) * 3f, (float)rng.NextDouble() * 1.4f - 0.2f, ((float)rng.NextDouble() - 0.5f) * 2f);
                    Vector3 e = new Vector3((float)rng.NextDouble() * 60f - 30f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 60f - 30f);
                    int kind = rng.Next(4);
                    if (kind == 0) Box("ScrapPlate", root, p, new Vector3(1.2f, 0.06f, 0.8f), rust, e, true);
                    else if (kind == 1) Piece("Tyre", root, LowTorus(14, 8, 0.36f, 0.14f), tyre, p, Vector3.one, e, true);
                    else if (kind == 2) Piece("Drum", root, CylinderOct, drum, p, new Vector3(0.6f, 0.45f, 0.6f), e, true);
                    else Beam("ScrapLimb", root, p, p + Quaternion.Euler(e) * new Vector3(0f, 0.9f, 0f), 0.12f, robotScrap, true);
                }
            }

            // steam vents
            foreach (var v in new[] { new Vector3(-7.5f, -0.3f, -6f), new Vector3(8f, -0.3f, 5.5f) })
            {
                Piece("Vent", root, CylinderOct, steel, v, new Vector3(0.5f, 0.06f, 0.5f));
                AddSteam(root, v + Vector3.up * 0.1f);
            }

            Sign("Sign_ScrapPit", root, "sign_pit", new Vector3(0f, 7.5f, 16.7f), 6f, new Vector3(0f, 180f, 0f), new Color(0.4f, 1f, 0.3f));

            // crowd: three standing rings outside the cage, two on the catwalk, small groups on containers
            var style = new CrowdStyle { cap = 0.3f, beanie = 0.2f, bald = 0.12f, cup = 0.2f, glowStick = 0.2f, cheer = 0.38f, standing = true };
            var sections = CrowdRings("PitFloor", new[] { 5.3f, 5.9f, 6.6f }, new[] { -0.3f, -0.3f, -0.1f }, style, 91);
            sections.AddRange(CrowdRings("PitCatwalk", new[] { 9.85f, 10.45f }, new[] { cwY, cwY }, style, 92));
            Piece("FloorRiser", root, CylinderOct, steel, new Vector3(0f, -0.2f, 0f), new Vector3(2f * 6.95f, 0.1f, 2f * 6.95f), new Vector3(0f, 22.5f, 0f));
            var crowdRng = new System.Random(93);
            for (int c = 0; c < 2; c++)
            {
                Vector3 top = cpos[c] + Vector3.up * 1.3f;
                var sec = new CrowdSectionSpec { name = "PitContainer_" + c, style = style, origin = top };
                for (int f = 0; f < 7; f++)
                {
                    Vector3 p = top + new Vector3(((float)crowdRng.NextDouble() - 0.5f) * 3.5f, 0f, ((float)crowdRng.NextDouble() - 0.5f) * 1.2f);
                    Fan(sec, p, YawTowardCentre(p), crowdRng, 1);
                }
                sections.Add(sec);
            }
            crowd.specs = sections;
            crowd.palette = MakePalette();
            crowd.maxFlashes = 30;
            crowd.idleExcitement = 0.35f;

            ambience.spinners = spinners.ToArray();
            ambience.spinSpeed = 240f;
            ambience.flickerLights = flicker.ToArray();

            AddReflectionProbe(root, new Vector3(0f, 2f, 0f), new Vector3(34f, 12f, 34f));

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.06f);
            RenderSettings.fogStartDistance = 8f;
            RenderSettings.fogEndDistance = 30f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.14f, 0.17f, 0.16f);
        }

        private static Mesh tyreMesh;

        private static Mesh LowTorus(int u, int v, float R, float r)
        {
            if (tyreMesh != null) return tyreMesh;
            tyreMesh = Prim("Tyre", () => BuildTorus(u, v, R, r));
            return tyreMesh;
        }

        private static Mesh BuildTorus(int u, int v, float R, float r)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= u; i++)
            {
                float a = Mathf.PI * 2f * i / u;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= v; j++)
                {
                    float b = Mathf.PI * 2f * j / v;
                    var n = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    verts.Add(dir * R + n * r);
                    norms.Add(n);
                    uvs.Add(new Vector2((float)i / u, (float)j / v));
                }
            }
            for (int i = 0; i < u; i++)
            {
                for (int j = 0; j < v; j++)
                {
                    int a = i * (v + 1) + j, b = a + v + 1;
                    tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
            }
            return Finish(verts, norms, uvs, tris);
        }

        private static void AddSteam(Transform root, Vector3 pos)
        {
            var go = new GameObject("Steam");
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startColor = new Color(0.75f, 0.8f, 0.8f, 0.16f);
            main.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = 9f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.15f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            var matPath = MatDir + "/Pit_Steam.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            var spark = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/UI/ui_spark_burst.png");
            mat.SetTexture("_BaseMap", spark);
            mat.SetColor("_BaseColor", new Color(0.8f, 0.85f, 0.85f, 0.35f));
            EditorUtility.SetDirty(mat);
            rend.sharedMaterial = mat;
        }
    }
}
