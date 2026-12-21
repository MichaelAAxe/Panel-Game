// Realistic surfaces, made in code (no texture files): SPF lumber grain, OSB flakes, drywall, concrete, felt, cardboard,
// brushed metal and painted steel, each with a matching bump (normal) map so light catches the grain, the flakes and the
// pores. Boxes made with a "world-mapped" material get UVs in meters, so the texture keeps its real size on a 2x4 and on
// a whole wall instead of stretching, and wood grain runs along the board.
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public enum Surface { Wood, Osb, Drywall, Concrete, Felt, Cardboard, Brushed, Paint, Plywood }

    public static class Surfaces
    {
        const int N = 512;
        static readonly Dictionary<Surface, Texture2D> albedo = new Dictionary<Surface, Texture2D>();
        static readonly Dictionary<Surface, Texture2D> normal = new Dictionary<Surface, Texture2D>();
        static readonly Dictionary<Texture2D, Texture2D> normalOf = new Dictionary<Texture2D, Texture2D>();
        /// <summary>Materials whose boxes get UVs in meters: how many meters one copy of the texture covers.</summary>
        public static readonly Dictionary<Material, float> WorldMeters = new Dictionary<Material, float>();

        /// <summary>Puts a surface on a material (its color stays as the tint). metersPerTile > 0: boxes made with it get
        /// real-size UVs (see Box in GameController).</summary>
        public static Material Dress(Material m, Surface s, float metersPerTile = 0f, float bump = 1f)
        {
            if (m == null) return m;
            var scan = Scan(s);
            if (scan != null)
            {
                // v1.13: a real scanned surface, at its real size; the material's color is raised to make up for the
                // evened-out scan's average brightness
                if (m.mainTexture != scan.Albedo) m.color = m.color * Mathf.Min(1.35f, 1f / scan.Mean);   // once per material
                m.mainTexture = scan.Albedo;
                m.mainTextureScale = Vector2.one;
                if (scan.Normal != null) SetBump(m, scan.Normal, bump);
                if (metersPerTile > 0f) metersPerTile = scan.Meters;
            }
            else
            {
                m.mainTexture = Albedo(s);
                m.mainTextureScale = Vector2.one;
                SetBump(m, Normal(s), bump);
            }
            if (metersPerTile > 0f)
            {
                if (WorldMeters.Count > 300)   // forget materials from old jobs
                    foreach (var dead in new List<Material>(WorldMeters.Keys)) if (dead == null) WorldMeters.Remove(dead);
                WorldMeters[m] = metersPerTile;
            }
            return m;
        }

        /// <summary>Adds a bump map made from a grayscale texture already on the material (planks, tile, carpet, siding).</summary>
        public static void BumpFromAlbedo(Material m, float strength = 1f)
        {
            var scanned = ScanTex.NormalFor(m?.mainTexture as Texture2D);
            if (scanned != null) { SetBump(m, scanned, strength * 1.25f); return; }   // v1.13: a scan brings its own
            if (!(m?.mainTexture is Texture2D t) || !t.isReadable) return;
            if (!normalOf.TryGetValue(t, out var nm))
            {
                int w = t.width, h = t.height;
                var px = t.GetPixels32();
                var hgt = new float[w * h];
                for (int i = 0; i < hgt.Length; i++) hgt[i] = (px[i].r + px[i].g + px[i].b) / 765f;
                normalOf[t] = nm = NormalMap(hgt, w, h, 2.5f, t.name + " bump");
            }
            SetBump(m, nm, strength);
        }

        static void SetBump(Material m, Texture2D nm, float strength)
        {
            m.SetTexture("_BumpMap", nm);
            m.SetFloat("_BumpScale", strength);
            m.EnableKeyword("_NORMALMAP");
        }

        /// <summary>v1.13: the real scanned version of a surface, if the project has one (ScanTex.cs).</summary>
        public static ScanTex.Set Scan(Surface s) => s switch
        {
            Surface.Drywall => ScanTex.Get("plastered_wall"),
            Surface.Concrete => ScanTex.Get("concrete_floor_worn_001"),
            Surface.Plywood => ScanTex.Get("plywood"),
            _ => null,
        };

        public static Texture2D Albedo(Surface s) { Make(s); return albedo[s]; }
        public static Texture2D Normal(Surface s) { Make(s); return normal[s]; }

        // ---------------- generators ----------------

        static void Make(Surface s)
        {
            if (albedo.ContainsKey(s)) return;
            var col = new float[N * N];   // brightness, 1 = the material's own color
            var hgt = new float[N * N];   // height for the bump map
            var rnd = new System.Random(17 + (int)s * 101);
            float strength = 3f;
            switch (s)
            {
                case Surface.Wood: Wood(col, hgt, rnd); strength = 2.2f; break;
                case Surface.Plywood: Wood(col, hgt, rnd, plywood: true); strength = 2f; break;
                case Surface.Osb: Osb(col, hgt, rnd); strength = 5f; break;
                case Surface.Drywall: Fine(col, hgt, rnd, 0.035f, 0.06f); strength = 1.2f; break;
                case Surface.Paint: Fine(col, hgt, rnd, 0.025f, 0.12f); strength = 1.5f; break;
                case Surface.Concrete: Concrete(col, hgt, rnd); strength = 3.5f; break;
                case Surface.Felt: Felt(col, hgt, rnd); strength = 3f; break;
                case Surface.Cardboard: Cardboard(col, hgt, rnd); strength = 2f; break;
                case Surface.Brushed: Brushed(col, hgt, rnd); strength = 1.2f; break;
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = s + " albedo", anisoLevel = 8 };
            var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++) { byte b = (byte)(255 * Mathf.Clamp01(col[i])); px[i] = new Color32(b, b, b, 255); }
            tex.SetPixels32(px);
            tex.Apply(true);
            albedo[s] = tex;
            normal[s] = NormalMap(hgt, N, N, strength, s + " bump");
        }

        /// <summary>A tangent-space normal map from a height field (wraps at the edges so it tiles).</summary>
        static Texture2D NormalMap(float[] h, int w, int hh, float strength, string name)
        {
            var tex = new Texture2D(w, hh, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, name = name, anisoLevel = 8 };
            var px = new Color32[w * hh];
            for (int y = 0; y < hh; y++)
            for (int x = 0; x < w; x++)
            {
                float l = h[y * w + (x + w - 1) % w], r = h[y * w + (x + 1) % w];
                float d = h[((y + hh - 1) % hh) * w + x], u = h[((y + 1) % hh) * w + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                // x in R and A, y in G: reads right both as a plain RGB normal map and as Unity's DXT5nm layout
                byte bx = (byte)(255 * (n.x * 0.5f + 0.5f)), by = (byte)(255 * (n.y * 0.5f + 0.5f)), bz = (byte)(255 * (n.z * 0.5f + 0.5f));
                px[y * w + x] = new Color32(bx, by, bz, bx);
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        static float P(float x, float y) => Mathf.PerlinNoise(x, y);

        /// <summary>Perlin noise that tiles over the texture: blends four shifted copies.</summary>
        static float TP(int x, int y, float scale, float ox = 0f, float oy = 0f)
        {
            float fx = x / (float)N, fy = y / (float)N;
            float a = P(ox + x * scale, oy + y * scale), b = P(ox + (x - N) * scale, oy + y * scale);
            float c = P(ox + x * scale, oy + (y - N) * scale), d = P(ox + (x - N) * scale, oy + (y - N) * scale);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>SPF lumber: grain lines running along u (the board's length), growth rings drifting across, a few
        /// knots, and slightly darker latewood.</summary>
        static void Wood(float[] col, float[] hgt, System.Random rnd, bool plywood = false)
        {
            var knots = new List<(float x, float y, float r)>();
            int nk = plywood ? 2 : 3;
            for (int i = 0; i < nk; i++) knots.Add(((float)rnd.NextDouble() * N, (float)rnd.NextDouble() * N, 6f + (float)rnd.NextDouble() * 10f));
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                // rings: across the board (y), wavy along it
                float warp = TP(x, y, 0.006f) * 30f + TP(x, y, 0.02f, 50, 50) * 6f;
                float yy = y + warp;
                foreach (var k in knots)
                {
                    float dx = Mathf.DeltaAngle(0, (x - k.x) / N * 360f) / 360f * N, dy = y - k.y;
                    float d2 = dx * dx * 0.15f + dy * dy;
                    yy += k.r * 25f / (d2 * 0.05f + 25f) * Mathf.Sign(dy);   // rings swirl round a knot
                }
                float ring = Mathf.Repeat(yy / (plywood ? 22f : 14f), 1f);
                float late = Mathf.SmoothStep(0.65f, 0.9f, ring) * (1f - Mathf.SmoothStep(0.9f, 1f, ring));
                float fiber = TP(x, y, 0.35f, 7, 3) * 0.06f + P(x * 0.03f, y * 1.3f) * 0.05f;
                float v = 0.97f - late * 0.2f + fiber - 0.03f + TP(x, y, 0.004f, 90, 9) * 0.06f;
                float h = 0.5f - late * 0.3f + fiber;
                foreach (var k in knots)
                {
                    float dx = Mathf.DeltaAngle(0, (x - k.x) / N * 360f) / 360f * N, dy = y - k.y;
                    float d = Mathf.Sqrt(dx * dx * 0.35f + dy * dy);
                    if (d < k.r) { float t = 1f - d / k.r; v -= 0.45f * t; h -= 0.3f * t; }
                }
                col[y * N + x] = v; hgt[y * N + x] = h;
            }
        }

        /// <summary>Oriented strand board: big flat flakes laid every which way, some lighter, some darker, with gaps.</summary>
        static void Osb(float[] col, float[] hgt, System.Random rnd)
        {
            for (int i = 0; i < col.Length; i++) { col[i] = 0.62f; hgt[i] = 0.2f; }
            for (int f = 0; f < 2200; f++)
            {
                float cx = (float)rnd.NextDouble() * N, cy = (float)rnd.NextDouble() * N;
                float len = 18f + (float)rnd.NextDouble() * 40f, wid = 5f + (float)rnd.NextDouble() * 10f;
                float ang = (float)(rnd.NextDouble() * System.Math.PI);
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                float tone = 0.8f + (float)rnd.NextDouble() * 0.35f, lift = f / 2200f * 0.6f + 0.3f;
                int r = (int)(len / 2 + 2);
                for (int oy = -r; oy <= r; oy++)
                for (int ox = -r; ox <= r; ox++)
                {
                    float u = ox * ca + oy * sa, v = -ox * sa + oy * ca;
                    if (Mathf.Abs(u) > len / 2 || Mathf.Abs(v) > wid / 2) continue;
                    int x = ((int)cx + ox + N) % N, y = ((int)cy + oy + N) % N;
                    float grain = P(u * 0.6f + f, v * 0.08f) * 0.12f;
                    col[y * N + x] = tone + grain - 0.06f;
                    hgt[y * N + x] = lift + grain * 0.5f;
                }
            }
        }

        /// <summary>Smooth surfaces with a fine texture: drywall's paper, paint's orange peel.</summary>
        static void Fine(float[] col, float[] hgt, System.Random rnd, float shade, float peel)
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float big = TP(x, y, 0.01f) - 0.5f, small = TP(x, y, 0.12f, 30, 30) - 0.5f;
                float speck = (float)rnd.NextDouble();
                col[y * N + x] = 0.97f + big * shade + (speck - 0.5f) * 0.015f;
                hgt[y * N + x] = small * peel + big * 0.02f;
            }
        }

        /// <summary>A troweled slab: blotchy tone, pinholes, a few hairline cracks.</summary>
        static void Concrete(float[] col, float[] hgt, System.Random rnd)
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float blot = TP(x, y, 0.008f) * 0.6f + TP(x, y, 0.03f, 11, 4) * 0.3f + TP(x, y, 0.15f, 3, 8) * 0.1f;
                float speck = (float)rnd.NextDouble();
                float v = 0.78f + blot * 0.32f + (speck - 0.5f) * 0.06f;
                float h = blot * 0.25f + (speck - 0.5f) * 0.05f;
                if (speck > 0.996f) { v -= 0.25f; h -= 0.4f; }   // pinholes
                col[y * N + x] = v; hgt[y * N + x] = h;
            }
            for (int c = 0; c < 3; c++)   // hairline cracks
            {
                float x = (float)rnd.NextDouble() * N, y = (float)rnd.NextDouble() * N, a = (float)(rnd.NextDouble() * 6.28);
                for (int i = 0; i < 220; i++)
                {
                    a += ((float)rnd.NextDouble() - 0.5f) * 0.5f;
                    x += Mathf.Cos(a); y += Mathf.Sin(a);
                    int ix = ((int)x % N + N) % N, iy = ((int)y % N + N) % N;
                    col[iy * N + ix] -= 0.18f; hgt[iy * N + ix] -= 0.3f;
                }
            }
        }

        static void Felt(float[] col, float[] hgt, System.Random rnd)
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float fib = TP(x, y, 0.25f) * 0.5f + (float)rnd.NextDouble() * 0.5f;
                col[y * N + x] = 0.85f + fib * 0.3f;
                hgt[y * N + x] = fib * 0.3f;
            }
        }

        /// <summary>Kraft cardboard (and the paper back of drywall): fibers, a faint corrugation ripple, blotches.</summary>
        static void Cardboard(float[] col, float[] hgt, System.Random rnd)
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float rib = Mathf.Sin(x / (float)N * Mathf.PI * 2f * 48f) * 0.5f + 0.5f;
                float blot = TP(x, y, 0.015f) - 0.5f;
                float fiber = (float)rnd.NextDouble() * 0.06f + P(x * 0.9f, y * 0.05f) * 0.05f;
                col[y * N + x] = 0.95f + blot * 0.12f + fiber - 0.05f;
                hgt[y * N + x] = rib * 0.08f + fiber;
            }
        }

        /// <summary>Brushed or galvanized metal: fine streaks along u with a light mottle.</summary>
        static void Brushed(float[] col, float[] hgt, System.Random rnd)
        {
            var line = new float[N];
            for (int y = 0; y < N; y++) line[y] = (float)rnd.NextDouble();
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float streak = line[y] * 0.6f + P(x * 0.01f, y * 0.9f) * 0.4f;
                float mottle = TP(x, y, 0.01f) - 0.5f;
                col[y * N + x] = 0.94f + streak * 0.08f + mottle * 0.06f;
                hgt[y * N + x] = streak * 0.06f;
            }
        }

        // ---------------- real-size UVs on boxes ----------------

        static Mesh cube;

        /// <summary>Gives a unit-cube box of this size its own mesh with UVs in meters (one texture copy per
        /// metersPerTile), the texture's u running along each face's longer side, and a random offset so neighbors
        /// don't match.</summary>
        public static void WorldUV(GameObject go, Vector3 size, float metersPerTile)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) return;
            if (cube == null) cube = mf.sharedMesh;
            var v = cube.vertices; var n = cube.normals;
            var uv = new Vector2[v.Length];
            var p = go.transform.position;
            float ou = Mathf.Repeat(p.x * 7.13f + p.y * 3.71f + p.z * 5.29f, 1f), ov = Mathf.Repeat(p.x * 2.31f + p.z * 9.17f + p.y * 1.7f, 1f);
            for (int i = 0; i < v.Length; i++)
            {
                var a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
                // the two axes lying in this face
                int f0, f1;
                if (a.x > a.y && a.x > a.z) { f0 = 1; f1 = 2; }
                else if (a.y > a.z) { f0 = 0; f1 = 2; }
                else { f0 = 0; f1 = 1; }
                if (size[f1] > size[f0]) { int t = f0; f0 = f1; f1 = t; }   // u along the longer side
                uv[i] = new Vector2(v[i][f0] * size[f0] / metersPerTile + ou, v[i][f1] * size[f1] / metersPerTile + ov);
            }
            var m = Object.Instantiate(cube);
            m.name = "Box (real-size UVs)";
            m.uv = uv;
            m.RecalculateTangents();
            mf.sharedMesh = m;
            go.AddComponent<OwnedMesh>().Mesh = m;   // freed with the box, so rebuilding a job doesn't pile up meshes
        }
    }

    /// <summary>Destroys a mesh made for one object when that object goes.</summary>
    public sealed class OwnedMesh : MonoBehaviour
    {
        public Mesh Mesh;
        void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
    }
}
