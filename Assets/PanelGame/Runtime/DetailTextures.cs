// v1.6 detail textures, drawn in code at a higher resolution than before: vinyl lap siding with its embossed grain,
// laminated architectural shingles with granules, oak strip flooring with growth rings and knots, porcelain tile with
// soft veining and recessed grout, loop carpet, and a lawn with individual blades (in color). The others are grayscale
// and take their color from the material, so one texture serves every house color.
using UnityEngine;

namespace PanelGame
{
    public static class DetailTextures
    {
        static float P(float x, float y) => Mathf.PerlinNoise(x, y);
        static byte B(float v) => (byte)(255 * Mathf.Clamp01(v));

        /// <summary>Perlin noise that tiles over w x h pixels (four shifted copies blended).</summary>
        static float TP(float x, float y, int w, int h, float sx, float sy, float o = 0f)
        {
            float fx = x / w, fy = y / h;
            float a = P(o + x * sx, o + y * sy), b = P(o + (x - w) * sx, o + y * sy);
            float c = P(o + x * sx, o + (y - h) * sy), d = P(o + (x - w) * sx, o + (y - h) * sy);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static Texture2D Make(string name, int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = name, anisoLevel = 8 };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Vinyl lap siding, 8 laps of 4 in over the texture's height (0.8 m), 0.4 m wide.</summary>
        public static Texture2D Siding()
        {
            const int w = 256, h = 512, laps = 8, lap = h / laps;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int inLap = y % lap;   // 0 = the lap's bottom (butt) edge
                float f = inLap / (float)lap;
                // shadow under the butt edge of the lap above, the face brightening toward the top of each lap
                float v = inLap < 3 ? 0.45f + inLap * 0.08f : 0.78f + 0.2f * Mathf.Pow(f, 0.7f);
                if (inLap >= lap - 2) v *= 0.9f;   // the lock where the lap above hooks on
                for (int x = 0; x < w; x++)
                {
                    // embossed "cedar" grain: long streaks along the board, broken up
                    float grain = TP(x, y, w, h, 0.018f, 0.6f, 3f) * 0.07f + TP(x, y, w, h, 0.09f, 1.6f, 9f) * 0.035f;
                    float speck = TP(x, y, w, h, 0.4f, 0.4f, 21f) * 0.02f;
                    px[y * w + x] = new Color32(B(v - grain - speck + 0.05f), B(v - grain - speck + 0.05f), B(v - grain - speck + 0.05f), 255);
                }
            }
            return Make("Siding", w, h, px);
        }

        /// <summary>Laminated architectural shingles: 6 courses over the tile (0.84 m), ragged tabs of random widths,
        /// two-layer shadow bands and colored granules (grayscale; tinted by the roof color).</summary>
        public static Texture2D Shingles()
        {
            const int n = 512, rows = 6, rowPx = n / rows + 1;
            var rnd = new System.Random(23);
            var px = new Color32[n * n];
            var gran = new float[n * n];
            for (int i = 0; i < gran.Length; i++) gran[i] = (float)rnd.NextDouble();
            // each course: tab edges at random places, each tab its own shade
            var edges = new int[rows][]; var shades = new float[rows][];
            for (int r = 0; r < rows; r++)
            {
                var e = new System.Collections.Generic.List<int>(); int x = rnd.Next(40);
                while (x < n) { e.Add(x); x += 38 + rnd.Next(70); }
                edges[r] = e.ToArray();
                shades[r] = new float[e.Count + 1];
                for (int k = 0; k < shades[r].Length; k++) shades[r][k] = 0.72f + (float)rnd.NextDouble() * 0.3f;
            }
            for (int y = 0; y < n; y++)
            {
                int row = Mathf.Min(rows - 1, y / rowPx), inRow = y - row * rowPx;
                float f = inRow / (float)rowPx;
                for (int x = 0; x < n; x++)
                {
                    int k = 0; while (k < edges[row].Length && edges[row][k] <= x) k++;
                    float v = shades[row][k];
                    // the laminated layer: the lower ~40% of every tab is a darker strip
                    if (f < 0.42f) v *= 0.82f;
                    if (inRow < 4) v *= 0.35f + inRow * 0.12f;                                   // shadow under the course above
                    int dEdge = int.MaxValue; foreach (int ex in edges[row]) dEdge = Mathf.Min(dEdge, Mathf.Abs(x - ex));
                    if (dEdge < 3 && f < 0.42f) v *= 0.5f + dEdge * 0.12f;                        // the gap between tabs
                    // granules: fine speckle with the odd dark and light grain, and mottling
                    float g = gran[y * n + x];
                    v *= 0.88f + g * 0.2f;
                    if (g > 0.985f) v *= 1.35f; else if (g < 0.02f) v *= 0.55f;
                    v *= 0.92f + TP(x, y, n, n, 0.03f, 0.03f, 5f) * 0.14f;
                    px[y * n + x] = new Color32(B(v), B(v), B(v), 255);
                }
            }
            return Make("Shingles", n, n, px);
        }

        /// <summary>Oak strip flooring: 8 boards across 1.2 m, random board lengths, growth rings, a few knots,
        /// eased edges.</summary>
        /// <summary>How many meters one copy of the floor and lawn textures covers (v1.13: real scans are bigger).</summary>
        public static float PlanksMeters => ScanTex.Get("wood_floor") != null ? ScanTex.Get("wood_floor").Meters : 1.2f;
        public static float GrassMeters => ScanTex.Get("leafy_grass") != null ? ScanTex.Get("leafy_grass").Meters : 0.7f;

        public static Texture2D Planks()
        {
            var scan = ScanTex.Get("wood_floor");   // v1.13: real oak boards (Poly Haven, CC0)
            if (scan != null) return scan.Albedo;
            const int n = 512, rows = 8, rowPx = n / rows;
            var rnd = new System.Random(11);
            var px = new Color32[n * n];
            var tint = new float[rows * 3]; var joints = new int[rows * 3]; var off = new float[rows * 3];
            for (int i = 0; i < tint.Length; i++) { tint[i] = 0.76f + (float)rnd.NextDouble() * 0.26f; off[i] = (float)rnd.NextDouble() * 100f; }
            for (int r = 0; r < rows; r++) { joints[r * 3] = rnd.Next(n); joints[r * 3 + 1] = (joints[r * 3] + 170 + rnd.Next(150)) % n; }
            // knots: (x, y, radius)
            var knots = new Vector3[5];
            for (int i = 0; i < knots.Length; i++) knots[i] = new Vector3(rnd.Next(n), rnd.Next(n), 5 + rnd.Next(6));
            for (int y = 0; y < n; y++)
            {
                int row = y / rowPx, inRow = y % rowPx;
                int j0 = joints[row * 3], j1 = joints[row * 3 + 1];
                for (int x = 0; x < n; x++)
                {
                    // which board piece along the row (between end joints)
                    bool second = j0 < j1 ? (x >= j0 && x < j1) : (x >= j0 || x < j1);
                    int piece = row * 3 + (second ? 1 : 0);
                    float o = off[piece];
                    // growth rings: stretched sine of a warped coordinate
                    float warp = TP(x, y, n, n, 0.012f, 0.05f, o) * 18f;
                    float ring = Mathf.Sin((inRow + warp) * 0.9f + TP(x, y, n, n, 0.004f, 0.02f, o + 3f) * 12f);
                    float rings = Mathf.Pow(Mathf.Abs(ring), 6f) * 0.14f;
                    float fine = TP(x, y, n, n, 0.08f, 1.2f, o + 7f) * 0.09f;
                    float v = tint[piece] * (0.95f - rings - fine + 0.08f);
                    // knots darken and pull the rings around them
                    foreach (var k in knots)
                    {
                        float dx = (x - k.x) * 0.5f, dy = y - k.y;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < k.z * 2.5f) v *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((d - k.z * 0.4f) / (k.z * 2.1f)));
                    }
                    // eased edges and end joints
                    if (inRow < 2 || inRow >= rowPx - 1) v *= 0.55f;
                    if (Mathf.Abs(x - j0) < 2 || Mathf.Abs(x - j1) < 2) v *= 0.6f;
                    px[y * n + x] = new Color32(B(v), B(v), B(v), 255);
                }
            }
            return Make("Planks", n, n, px);
        }

        /// <summary>Porcelain tile, 4 x 4 tiles of 30 cm, with soft stone veining and slightly recessed grout.</summary>
        public static Texture2D Tile()
        {
            const int n = 512, tiles = 4, size = n / tiles;
            var rnd = new System.Random(5);
            var shade = new float[tiles * tiles]; var off = new float[tiles * tiles];
            for (int i = 0; i < shade.Length; i++) { shade[i] = 0.92f + (float)rnd.NextDouble() * 0.08f; off[i] = (float)rnd.NextDouble() * 50f; }
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int tx = x % size, ty = y % size, id = (y / size) * tiles + x / size;
                float v;
                if (tx < 3 || ty < 3) v = 0.58f + TP(x, y, n, n, 0.3f, 0.3f, 2f) * 0.08f;          // sanded grout
                else
                {
                    float o = off[id];
                    float vein = Mathf.Abs(Mathf.Sin((x * 0.02f + y * 0.012f + TP(x, y, n, n, 0.01f, 0.01f, o) * 6f) * 3f));
                    v = shade[id] * (0.98f - Mathf.Pow(1f - vein, 12f) * 0.08f - TP(x, y, n, n, 0.05f, 0.05f, o + 1f) * 0.04f);
                    if (tx < 5 || ty < 5) v *= 0.93f;   // the tile's eased edge
                }
                px[y * n + x] = new Color32(B(v), B(v), B(v), 255);
            }
            return Make("Tile", n, n, px);
        }

        /// <summary>Loop pile carpet: tufts in rows, a little color mottling.</summary>
        public static Texture2D Carpet()
        {
            const int n = 256;
            var rnd = new System.Random(3);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // each tuft is a soft bump in a staggered grid, 4 px apart
                float gx = (x + (y / 4 % 2) * 2) % 4 - 1.5f, gy = y % 4 - 1.5f;
                float tuft = 1f - Mathf.Clamp01((gx * gx + gy * gy) / 5f);
                float v = 0.68f + tuft * 0.22f + (float)rnd.NextDouble() * 0.1f + (TP(x, y, n, n, 0.05f, 0.05f, 4f) - 0.5f) * 0.1f;
                px[y * n + x] = new Color32(B(v), B(v), B(v), 255);
            }
            return Make("Carpet", n, n, px);
        }

        static Texture2D grass;
        /// <summary>A lawn seen from standing height (0.7 m per tile), in color: thousands of blade strokes in several
        /// greens over darker soil and thatch, with a few dry blades and clover.</summary>
        public static Texture2D Grass()
        {
            if (grass != null) return grass;
            var scan = ScanTex.Get("leafy_grass");   // v1.13: a real lawn (Poly Haven, CC0)
            if (scan != null) return grass = scan.Albedo;
            const int n = 512;
            var rnd = new System.Random(41);
            var c = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float m = TP(x, y, n, n, 0.01f, 0.01f, 8f);
                c[y * n + x] = Color.Lerp(new Color(0.1f, 0.13f, 0.05f), new Color(0.2f, 0.24f, 0.1f), m);   // thatch and soil underneath
            }
            for (int b = 0; b < 26000; b++)
            {
                float x0 = rnd.Next(n), y0 = rnd.Next(n);
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f, len = 5 + (float)rnd.NextDouble() * 9f;
                float patch = TP(x0, y0, n, n, 0.012f, 0.012f, 13f);
                Color g = Color.Lerp(new Color(0.2f, 0.36f, 0.1f), new Color(0.38f, 0.52f, 0.17f), (float)rnd.NextDouble());
                g = Color.Lerp(g, new Color(0.45f, 0.48f, 0.2f), patch * 0.35f);
                if (rnd.NextDouble() < 0.035) g = new Color(0.55f, 0.5f, 0.3f);            // a dry blade
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                for (float s = 0; s < len; s += 0.7f)
                {
                    int x = ((int)(x0 + ca * s) % n + n) % n, y = ((int)(y0 + sa * s) % n + n) % n;
                    float k = 0.75f + 0.35f * s / len;   // brighter toward the tip
                    c[y * n + x] = g * k;
                }
            }
            // a little clover here and there
            for (int k = 0; k < 40; k++)
            {
                int cx = rnd.Next(n), cy = rnd.Next(n);
                for (int l = 0; l < 3; l++)
                {
                    float a = l * 2.094f + k;
                    int lx = cx + (int)(Mathf.Cos(a) * 3), ly = cy + (int)(Mathf.Sin(a) * 3);
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                        if (dx * dx + dy * dy <= 4) c[((ly + dy) % n + n) % n * n + ((lx + dx) % n + n) % n] = new Color(0.2f, 0.4f, 0.14f);
                }
            }
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(B(c[i].r), B(c[i].g), B(c[i].b), 255);
            return grass = Make("Lawn", n, n, px);
        }
    }
}
