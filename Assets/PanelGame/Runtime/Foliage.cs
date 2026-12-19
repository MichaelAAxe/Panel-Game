// v1.6 foliage: shrubs, hedges, tree crowns and house plants made the way games make real-looking plants: a dense
// dark core wrapped in hundreds of small "cards", each a cluster of drawn leaves cut out by alpha, facing every which
// way, lit as if the whole plant were one soft ball (so it doesn't sparkle). No texture files: the leaves are drawn in code.
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public enum LeafKind { Broadleaf, Boxwood, Houseplant }

    public static class Foliage
    {
        const int N = 512;
        static readonly Dictionary<LeafKind, Texture2D> cards = new Dictionary<LeafKind, Texture2D>();
        static readonly Dictionary<LeafKind, Material> mats = new Dictionary<LeafKind, Material>();
        static Material core;

        /// <summary>Leaf-card material (alpha cut out, two-sided by geometry). Lives as long as the game.</summary>
        public static Material Leaves(LeafKind kind)
        {
            if (mats.TryGetValue(kind, out var m) && m != null) return m;
            m = PanelArt.Mat(Color.white, 0f, kind == LeafKind.Houseplant ? 0.45f : 0.25f);
            m.mainTexture = Card(kind);
            m.SetFloat("_Mode", 1f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.SetFloat("_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetInt("_ZWrite", 1);
            m.renderQueue = 2450;
            m.name = kind + " leaves";
            mats[kind] = m;
            return m;
        }

        /// <summary>The dark inside of a plant you'd see between the leaf clusters.</summary>
        public static Material Core
        {
            get
            {
                if (core != null) return core;
                core = PanelArt.Mat(new Color(0.07f, 0.12f, 0.05f), 0f, 0.1f);
                core.mainTexture = PanelArt.Noise;
                core.name = "foliage core";
                return core;
            }
        }

        // ---------------- the leaf-cluster texture ----------------

        static Texture2D Card(LeafKind kind)
        {
            if (cards.TryGetValue(kind, out var t) && t != null) return t;
            var rnd = new System.Random(311 + (int)kind * 57);
            var col = new Color[N * N];
            var a = new float[N * N];
            int leaves; float lenMin, lenMax, widK;
            Color baseA, baseB;
            switch (kind)
            {
                case LeafKind.Boxwood: leaves = 140; lenMin = 34; lenMax = 54; widK = 0.42f; baseA = new Color(0.16f, 0.3f, 0.09f); baseB = new Color(0.32f, 0.45f, 0.14f); break;
                case LeafKind.Houseplant: leaves = 16; lenMin = 150; lenMax = 230; widK = 0.36f; baseA = new Color(0.1f, 0.3f, 0.1f); baseB = new Color(0.22f, 0.46f, 0.16f); break;
                default: leaves = 60; lenMin = 70; lenMax = 120; widK = 0.33f; baseA = new Color(0.15f, 0.29f, 0.08f); baseB = new Color(0.35f, 0.5f, 0.15f); break;
            }
            float R() => (float)rnd.NextDouble();
            // twigs first, then leaves on top (later leaves cover earlier ones)
            for (int k = 0; k < 6; k++)
            {
                float x0 = N * 0.5f, y0 = 0, ang = Mathf.Lerp(-0.9f, 0.9f, R()) + Mathf.PI / 2f, len = N * (0.45f + 0.4f * R());
                for (float s = 0; s < len; s += 1f)
                {
                    int x = (int)(x0 + Mathf.Cos(ang) * s), y = (int)(y0 + Mathf.Sin(ang) * s);
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx; if (xx < 0 || xx >= N || y < 0 || y >= N) continue;
                        col[y * N + xx] = new Color(0.26f, 0.2f, 0.13f); a[y * N + xx] = 1f;
                    }
                }
            }
            for (int k = 0; k < leaves; k++)
            {
                // keep leaves inside a round cluster so card edges never show a straight cut
                float r = Mathf.Sqrt(R()) * N * 0.4f, th = R() * Mathf.PI * 2f;
                float cx = N / 2f + Mathf.Cos(th) * r, cy = N / 2f + Mathf.Sin(th) * r;
                float L = Mathf.Lerp(lenMin, lenMax, R()), W = L * widK * Mathf.Lerp(0.8f, 1.15f, R());
                float ang = Mathf.Atan2(cy - N / 2f, cx - N / 2f) + Mathf.Lerp(-0.8f, 0.8f, R());
                Color tone = Color.Lerp(baseA, baseB, R()) * Mathf.Lerp(0.85f, 1.12f, R());
                tone.r += (R() - 0.5f) * 0.05f;
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                float light = Mathf.Lerp(0.75f, 1.15f, R());   // some leaves catch more light
                int x0 = Mathf.Max(0, (int)(cx - L)), x1 = Mathf.Min(N - 1, (int)(cx + L));
                int y0 = Mathf.Max(0, (int)(cy - L)), y1 = Mathf.Min(N - 1, (int)(cy + L));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float u = (dx * ca + dy * sa) / L + 0.5f;      // 0 at the stem, 1 at the tip
                    float v = (-dx * sa + dy * ca) / W;             // across the blade, -0.5..0.5 at the widest
                    if (u < 0f || u > 1f) continue;
                    float half = 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)), 0.75f);
                    if (Mathf.Abs(v) > half) continue;
                    float edge = 1f - Mathf.Abs(v) / Mathf.Max(half, 1e-3f);
                    // midrib, side veins, a lighter edge and a darker base
                    float rib = Mathf.Exp(-v * v * 900f) * 0.18f;
                    float vein = Mathf.Pow(Mathf.Abs(Mathf.Sin((u * 9f - Mathf.Abs(v) * 6f) * Mathf.PI)), 18f) * 0.07f * edge;
                    float shade = Mathf.Lerp(0.78f, 1.05f, u) * Mathf.Lerp(0.9f, 1.04f, edge) * light;
                    // a leaf is folded a little along its rib: one half faces the light more
                    shade *= v > 0 ? 1.05f : 0.93f;
                    var c = tone * shade;
                    c += new Color(rib + vein, rib + vein, (rib + vein) * 0.6f);
                    c.a = 1f;
                    col[y * N + x] = c; a[y * N + x] = 1f;
                }
            }
            // fill the background with the average leaf color so mip maps don't get dark fringes
            Color avg = Color.Lerp(baseA, baseB, 0.5f) * 0.85f;
            var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++)
            {
                var c = a[i] > 0 ? col[i] : avg;
                px[i] = new Color32((byte)(255 * Mathf.Clamp01(c.r)), (byte)(255 * Mathf.Clamp01(c.g)), (byte)(255 * Mathf.Clamp01(c.b)), (byte)(a[i] > 0 ? 255 : 0));
            }
            t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = kind + " leaf card", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true);
            // keep the coverage up in the smaller mip maps, or plants go thin and see-through at a distance
            for (int mip = 1; mip < t.mipmapCount; mip++)
            {
                var m = t.GetPixels32(mip);
                float boost = 1f + 0.35f * mip;
                for (int i = 0; i < m.Length; i++) m[i].a = (byte)Mathf.Min(255, m[i].a * boost);
                t.SetPixels32(m, mip);
            }
            t.Apply(false);
            cards[kind] = t;
            return t;
        }

        // ---------------- meshes ----------------

        /// <summary>A plant: leaf cards spread over an ellipsoid (round = true) or a rounded box (hedges).</summary>
        public static Mesh Clump(Vector3 size, int cardCount, float cardSize, int seed, bool round = true)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var v = new List<Vector3>(cardCount * 8);
            var n = new List<Vector3>(cardCount * 8);
            var uv = new List<Vector2>(cardCount * 8);
            var col = new List<Color>(cardCount * 8);
            var tri = new List<int>(cardCount * 12);
            Vector3 half = size * 0.5f;
            for (int k = 0; k < cardCount; k++)
            {
                // a point on (or a little inside) the surface
                Vector3 dir = new Vector3(R() * 2 - 1, R() * 2 - 1, R() * 2 - 1);
                if (dir.sqrMagnitude < 1e-4f) dir = Vector3.up;
                dir.Normalize();
                if (dir.y < -0.4f) dir.y = -0.4f + (dir.y + 0.4f) * 0.3f;   // fewer cards underneath
                float depth = Mathf.Lerp(0.72f, 1.0f, Mathf.Sqrt(R()));
                Vector3 p;
                if (round) p = Vector3.Scale(dir.normalized, half) * depth;
                else
                {
                    // rounded box: push the direction out to the box, then soften the corners
                    Vector3 d = dir;
                    float m = Mathf.Max(Mathf.Abs(d.x) / half.x, Mathf.Abs(d.y) / half.y, Mathf.Abs(d.z) / half.z);
                    Vector3 box = d / m;
                    Vector3 ell = Vector3.Scale(dir.normalized, half);
                    p = Vector3.Lerp(box, ell, 0.35f) * depth;
                }
                Vector3 outward = new Vector3(p.x / (half.x * half.x), p.y / (half.y * half.y), p.z / (half.z * half.z)).normalized;
                // the card's facing: mostly outward, tipped at random
                Vector3 face = (outward + new Vector3(R() - 0.5f, R() - 0.3f, R() - 0.5f) * 1.4f).normalized;
                Vector3 right = Vector3.Cross(face, Mathf.Abs(face.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
                Vector3 up = Vector3.Cross(right, face);
                float spin = R() * Mathf.PI * 2f;
                Vector3 ax = right * Mathf.Cos(spin) + up * Mathf.Sin(spin), ay = Vector3.Cross(face, ax);
                float s = cardSize * Mathf.Lerp(0.75f, 1.25f, R()) * 0.5f;
                // per-card tint (sun-bleached outside, darker inside), in vertex color
                float tint = Mathf.Lerp(0.72f, 1.08f, depth) * Mathf.Lerp(0.9f, 1.08f, R());
                var c = new Color(tint, tint, tint * 0.96f, 1);
                // light it like a soft ball: normals point out from the plant's center (blended with the card's own)
                Vector3 nrm = Vector3.Lerp(outward, face, 0.25f).normalized;
                int b = v.Count;
                Vector3[] corner = { p - ax * s - ay * s, p + ax * s - ay * s, p + ax * s + ay * s, p - ax * s + ay * s };
                Vector2[] cuv = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i < 4; i++) { v.Add(corner[i]); n.Add(nrm); uv.Add(cuv[i]); col.Add(c); }
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });              // front
                tri.AddRange(new[] { b + 4, b + 5, b + 6, b + 4, b + 6, b + 7 });      // back
            }
            var mesh = new Mesh { name = "Foliage" };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(col); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>Builds a whole plant under parent: a dark core (so you can't see through it) and its leaf cards.
        /// size is the full width, height and depth. Returns the root.</summary>
        public static GameObject Plant(Transform parent, string name, Vector3 center, Vector3 size, LeafKind kind, int seed, bool round = true, int layer = -1, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            if (layer >= 0) go.layer = layer;
            // the core: a squashed sphere a bit smaller than the plant
            var coreGo = GameObject.CreatePrimitive(round ? PrimitiveType.Sphere : PrimitiveType.Cube);
            coreGo.name = "Core";
            Object.Destroy(coreGo.GetComponent<Collider>());
            coreGo.transform.SetParent(go.transform, false);
            coreGo.transform.localScale = size * (round ? 0.78f : 0.84f);
            coreGo.GetComponent<Renderer>().sharedMaterial = Core;
            if (layer >= 0) coreGo.layer = layer;
            // leaf cards: how many depends on the surface area
            float area = 2f * (size.x * size.y + size.y * size.z + size.x * size.z);
            float card = kind == LeafKind.Houseplant ? 0.22f : kind == LeafKind.Boxwood ? 0.2f : 0.34f;
            card = Mathf.Min(card, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.7f);
            int count = Mathf.Clamp((int)(area / (card * card) * 2.2f), 24, 2600);
            var leaves = new GameObject("Leaves");
            leaves.transform.SetParent(go.transform, false);
            if (layer >= 0) leaves.layer = layer;
            var mesh = Clump(size, count, card, seed, round);
            leaves.AddComponent<MeshFilter>().sharedMesh = mesh;
            leaves.AddComponent<OwnedMesh>().Mesh = mesh;   // freed with the plant (a new house is built every job)
            var mr = leaves.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Leaves(kind);
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            coreGo.GetComponent<Renderer>().shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }

}
