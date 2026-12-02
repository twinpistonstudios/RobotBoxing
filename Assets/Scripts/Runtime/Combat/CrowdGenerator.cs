using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronKnuckle.Combat
{
    /// <summary>How a crowd dresses and behaves (share of hats, raised arms, drinks...).</summary>
    [Serializable]
    public struct CrowdStyle
    {
        public float cowboyHat, cap, beanie, bald;
        public float cup, glowStick;
        public float cheer;
        public bool standing;
    }

    /// <summary>One spectator: where they stand, which way they face and the seed for their looks.</summary>
    [Serializable]
    public struct FanSpec
    {
        public Vector3 feet;   // section space
        public float yaw;      // degrees, facing direction
        public int seed;
        public int detail;     // 2 = full face, 1 = far row (no facial features)
    }

    /// <summary>A block of spectators that is combined into one mesh and animated as a unit.</summary>
    [Serializable]
    public class CrowdSectionSpec
    {
        public string name;
        public Vector3 origin;
        public CrowdStyle style;
        public List<FanSpec> fans = new List<FanSpec>();
    }

    [Serializable]
    public class CrowdPalette
    {
        public Material[] shirts, skins, hairs, pants, hats, glow;
        public Material eyeWhite, pupil, mouth, cup, cupLiquid, flash;
    }

    /// <summary>Small procedural meshes shared by crowds and props (generated once per session).</summary>
    public static class ProcMesh
    {
        private static Mesh sphere, sphereLo, capsule, cylinderOct, cube;

        public static Mesh Sphere => sphere != null ? sphere : (sphere = LowSphere(10, 7));
        public static Mesh SphereLo => sphereLo != null ? sphereLo : (sphereLo = LowSphere(6, 4));
        public static Mesh Capsule => capsule != null ? capsule : (capsule = LowCapsule(8, 2));
        public static Mesh CylinderOct => cylinderOct != null ? cylinderOct : (cylinderOct = LowCylinder(8));
        public static Mesh Cube => cube != null ? cube : (cube = LowCube());

        /// <summary>Sphere of diameter 1.</summary>
        public static Mesh LowSphere(int u, int v)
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
        public static Mesh LowCapsule(int segs, int capRings)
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

        /// <summary>Capped cylinder of diameter 1 and height 2 (like Unity's primitive).</summary>
        public static Mesh LowCylinder(int segs)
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

        /// <summary>Unit cube with flat faces (24 vertices).</summary>
        public static Mesh LowCube()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var n in dirs)
            {
                Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up);
                Vector3 v = Vector3.Cross(n, u);
                int b = verts.Count;
                verts.Add((n - u - v) * 0.5f); verts.Add((n + u - v) * 0.5f); verts.Add((n + u + v) * 0.5f); verts.Add((n - u + v) * 0.5f);
                for (int i = 0; i < 4; i++) norms.Add(n);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            return Finish(verts, norms, uvs, tris);
        }

        public static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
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
    }

    /// <summary>
    /// Builds crowd meshes from compact specs at load time: bodies, clothes, hands, faces (eyes, pupils, brows,
    /// ears, nose, mouth, beards), hair and hats, drinks and glow sticks. Each fan is fully determined by its
    /// seed, so the same scene always shows the same people.
    /// </summary>
    public static class CrowdGenerator
    {
        private class Groups
        {
            public readonly Dictionary<Material, List<CombineInstance>> map = new Dictionary<Material, List<CombineInstance>>();

            public void Add(Material m, Mesh mesh, Matrix4x4 trs)
            {
                if (m == null) return;
                if (!map.TryGetValue(m, out var list)) map[m] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, transform = trs });
            }
        }

        public static Transform BuildSection(CrowdSectionSpec spec, CrowdPalette pal, Transform parent, List<Vector3> flashSpots)
        {
            var g = new Groups();
            foreach (var f in spec.fans) AddSpectator(g, f, spec.style, pal, spec.origin, flashSpots);
            if (g.map.Count == 0) return null;

            var mats = new List<Material>();
            var merged = new List<CombineInstance>();
            foreach (var kv in g.map)
            {
                var part = new Mesh { indexFormat = IndexFormat.UInt32 };
                part.CombineMeshes(kv.Value.ToArray(), true, true);
                merged.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity });
                mats.Add(kv.Key);
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = spec.name };
            mesh.CombineMeshes(merged.ToArray(), false, true);
            mesh.RecalculateBounds();
            foreach (var ci in merged) UnityEngine.Object.Destroy(ci.mesh);

            var go = new GameObject(spec.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = spec.origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats.ToArray();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.lightProbeUsage = LightProbeUsage.Off;
            return go.transform;
        }

        private static T Pick<T>(T[] arr, System.Random rng) => arr[rng.Next(arr.Length)];

        private static void AddSpectator(Groups sec, FanSpec fan, CrowdStyle style, CrowdPalette pal, Vector3 origin, List<Vector3> flashSpots)
        {
            var rng = new System.Random(fan.seed);
            float R() => (float)rng.NextDouble();
            var Capsule = ProcMesh.Capsule;
            var Sphere = ProcMesh.Sphere;
            var SphereLo = ProcMesh.SphereLo;
            var Cube = ProcMesh.Cube;
            var CylinderOct = ProcMesh.CylinderOct;

            Vector3 feet = fan.feet;
            float s = 0.9f + R() * 0.2f;            // height
            float w = 0.9f + R() * 0.25f;           // build
            var shirt = Pick(pal.shirts, rng);
            var skin = Pick(pal.skins, rng);
            var hair = Pick(pal.hairs, rng);
            var pants = Pick(pal.pants, rng);
            bool cheering = R() < style.cheer;
            Quaternion rot = Quaternion.Euler(0f, fan.yaw + (R() - 0.5f) * 30f, (R() - 0.5f) * 8f);
            Matrix4x4 TRS(Vector3 local, Vector3 euler, Vector3 scale) =>
                Matrix4x4.TRS(feet + rot * local, rot * Quaternion.Euler(euler), scale);

            float baseY;
            if (style.standing)
            {
                float legH = 0.46f * s;
                sec.Add(pants, Capsule, TRS(new Vector3(-0.09f * w, legH, 0f), Vector3.zero, new Vector3(0.14f * w, legH, 0.14f * w)));
                sec.Add(pants, Capsule, TRS(new Vector3(0.09f * w, legH, 0f), Vector3.zero, new Vector3(0.14f * w, legH, 0.14f * w)));
                baseY = legH * 1.75f;
            }
            else
            {
                baseY = 0.04f;
                sec.Add(pants, Capsule, TRS(new Vector3(-0.09f * w, 0.1f, 0.14f), new Vector3(90f, 0f, 0f), new Vector3(0.14f * w, 0.18f, 0.14f * w)));
                sec.Add(pants, Capsule, TRS(new Vector3(0.09f * w, 0.1f, 0.14f), new Vector3(90f, 0f, 0f), new Vector3(0.14f * w, 0.18f, 0.14f * w)));
            }

            float torsoH = 0.34f * s;
            Vector3 torsoC = new Vector3(0f, baseY + torsoH, 0f);
            sec.Add(shirt, Capsule, TRS(torsoC, new Vector3(cheering ? -6f : 4f, 0f, 0f), new Vector3(0.38f * w, torsoH, 0.24f * w)));

            float headY = baseY + torsoH * 2f + 0.14f * s;
            sec.Add(skin, Capsule, TRS(new Vector3(0f, headY - 0.1f * s, 0f), Vector3.zero, new Vector3(0.09f, 0.05f, 0.09f)));
            Vector3 head = new Vector3(0f, headY, 0f);
            float hs = 0.22f * s;
            sec.Add(skin, Sphere, TRS(head, Vector3.zero, new Vector3(hs * 0.92f, hs * 1.08f, hs)));

            if (fan.detail >= 2)
            {
                float fz = hs * 0.44f;
                bool open = cheering && R() < 0.8f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 eye = head + new Vector3(side * hs * 0.21f, hs * 0.08f, fz);
                    sec.Add(pal.eyeWhite, SphereLo, TRS(eye, Vector3.zero, new Vector3(hs * 0.2f, hs * 0.14f, hs * 0.1f)));
                    sec.Add(pal.pupil, SphereLo, TRS(eye + new Vector3(0f, 0f, hs * 0.045f), Vector3.zero, Vector3.one * hs * 0.085f));
                    float browTilt = cheering ? side * -14f : side * 6f;
                    sec.Add(hair, Cube, TRS(eye + new Vector3(0f, hs * (cheering ? 0.17f : 0.13f), hs * 0.02f), new Vector3(0f, 0f, browTilt), new Vector3(hs * 0.26f, hs * 0.05f, hs * 0.05f)));
                    sec.Add(skin, SphereLo, TRS(head + new Vector3(side * hs * 0.46f, 0f, 0f), Vector3.zero, new Vector3(hs * 0.12f, hs * 0.24f, hs * 0.16f)));
                }
                sec.Add(skin, Cube, TRS(head + new Vector3(0f, -hs * 0.02f, fz + hs * 0.05f), new Vector3(-10f, 0f, 0f), new Vector3(hs * 0.12f, hs * 0.2f, hs * 0.14f)));
                sec.Add(pal.mouth, Cube, TRS(head + new Vector3(0f, -hs * 0.24f, fz - hs * 0.02f), Vector3.zero, new Vector3(hs * 0.28f, open ? hs * 0.14f : hs * 0.04f, hs * 0.06f)));
                if (R() < 0.18f) sec.Add(hair, Cube, TRS(head + new Vector3(0f, -hs * 0.33f, fz - hs * 0.06f), Vector3.zero, new Vector3(hs * 0.6f, hs * 0.18f, hs * 0.16f)));
            }

            float hatRoll = R();
            if (hatRoll < style.cowboyHat)
            {
                var hat = pal.hats[rng.Next(Mathf.Min(2, pal.hats.Length))];
                sec.Add(hat, CylinderOct, TRS(head + new Vector3(0f, hs * 0.36f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(hs * 1.9f, hs * 0.03f, hs * 1.7f)));
                sec.Add(hat, Capsule, TRS(head + new Vector3(0f, hs * 0.55f, 0f), Vector3.zero, new Vector3(hs * 0.95f, hs * 0.22f, hs * 0.8f)));
            }
            else if (hatRoll < style.cowboyHat + style.cap)
            {
                var hat = pal.hats[Mathf.Min(pal.hats.Length - 1, 2 + rng.Next(2))];
                sec.Add(hat, Sphere, TRS(head + new Vector3(0f, hs * 0.18f, -hs * 0.02f), Vector3.zero, new Vector3(hs * 1.02f, hs * 0.7f, hs * 1.04f)));
                sec.Add(hat, Cube, TRS(head + new Vector3(0f, hs * 0.26f, hs * 0.52f), new Vector3(-8f, 0f, 0f), new Vector3(hs * 0.7f, hs * 0.04f, hs * 0.45f)));
            }
            else if (hatRoll < style.cowboyHat + style.cap + style.beanie)
            {
                sec.Add(Pick(pal.shirts, rng), Sphere, TRS(head + new Vector3(0f, hs * 0.2f, -hs * 0.03f), Vector3.zero, new Vector3(hs * 1.02f, hs * 0.85f, hs * 1.04f)));
            }
            else if (hatRoll <= 1f - style.bald)
            {
                bool longHair = R() < 0.35f;
                sec.Add(hair, Sphere, TRS(head + new Vector3(0f, hs * 0.14f, -hs * 0.06f), Vector3.zero, new Vector3(hs * 1.04f, hs * 0.82f, hs * 1.0f)));
                if (longHair) sec.Add(hair, Capsule, TRS(head + new Vector3(0f, -hs * 0.2f, -hs * 0.3f), Vector3.zero, new Vector3(hs * 0.9f, hs * 0.55f, hs * 0.35f)));
            }

            // arms: sleeve + forearm + fist, bent at the elbow (down / one fist up / V / clapping)
            int pose = cheering ? (R() < 0.5f ? 2 : 1) : (R() < 0.35f ? 3 : 0);
            float shoulderY = baseY + torsoH * 1.72f;
            for (int side = -1; side <= 1; side += 2)
            {
                bool up = pose == 2 || (pose == 1 && side == 1);
                bool clap = pose == 3;
                Vector3 shoulder = new Vector3(side * 0.2f * w, shoulderY, 0f);
                Vector3 upperEuler = up ? new Vector3(-8f, 0f, side * -(135f + R() * 15f))
                    : clap ? new Vector3(-35f, 0f, side * -14f)
                    : new Vector3(-6f, 0f, side * -(8f + R() * 6f));
                Quaternion upperRot = Quaternion.Euler(upperEuler);
                float upperLen = 0.15f * s, foreLen = 0.15f * s;
                Vector3 elbow = shoulder + upperRot * new Vector3(0f, -upperLen * 2f, 0f);
                sec.Add(shirt, Capsule, TRS(shoulder + upperRot * new Vector3(0f, -upperLen, 0f), upperEuler, new Vector3(0.105f * w, upperLen, 0.105f * w)));

                Vector3 foreEuler = up ? upperEuler + new Vector3(0f, 0f, side * 20f)
                    : clap ? new Vector3(-95f, 0f, side * 40f)
                    : upperEuler + new Vector3(-12f, 0f, 0f);
                Quaternion foreRot = Quaternion.Euler(foreEuler);
                sec.Add(skin, Capsule, TRS(elbow + foreRot * new Vector3(0f, -foreLen, 0f), foreEuler, new Vector3(0.085f * w, foreLen, 0.085f * w)));
                Vector3 hand = elbow + foreRot * new Vector3(0f, -foreLen * 2.05f, 0f);
                sec.Add(skin, SphereLo, TRS(hand, Vector3.zero, new Vector3(0.095f, 0.11f, 0.095f)));

                if (up && R() < style.glowStick && pal.glow != null && pal.glow.Length > 0)
                {
                    sec.Add(Pick(pal.glow, rng), Capsule, TRS(hand + new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0f, side * 12f), new Vector3(0.03f, 0.13f, 0.03f)));
                }
                else if (!up && !clap && side == 1 && R() < style.cup)
                {
                    sec.Add(pal.cup, CylinderOct, TRS(hand + new Vector3(0f, 0.06f, 0.05f), Vector3.zero, new Vector3(0.075f, 0.07f, 0.075f)));
                    sec.Add(pal.cupLiquid, CylinderOct, TRS(hand + new Vector3(0f, 0.128f, 0.05f), Vector3.zero, new Vector3(0.068f, 0.004f, 0.068f)));
                }
                if (up && flashSpots != null && R() < 0.12f) flashSpots.Add(origin + feet + rot * (hand + new Vector3(0f, 0.08f, 0.06f)));
            }
        }
    }
}
