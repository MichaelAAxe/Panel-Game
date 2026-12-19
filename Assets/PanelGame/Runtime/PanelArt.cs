// Art helpers for the procedural panel: materials with metal and gloss settings, a noise texture for
// painted and drywall surfaces, and round "tube" meshes for wires with rounded 90 degree bends.
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public static class PanelArt
    {
        static Shader lit;
        static Texture2D noise;

        public static Shader Lit
        {
            get
            {
                if (lit != null) return lit;
                bool srp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
                lit = Shader.Find(srp ? "Universal Render Pipeline/Lit" : "Standard")
                      ?? Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Standard")
                      ?? Shader.Find("Sprites/Default");
                return lit;
            }
        }

        /// <summary>A lit material. metallic 0..1, smoothness 0..1 (works with Standard and URP Lit).</summary>
        public static Material Mat(Color c, float metallic = 0f, float smoothness = 0.3f, bool textured = false, float tiling = 1f)
        {
            var m = new Material(Lit) { color = c };
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", smoothness);  // Standard
            m.SetFloat("_Smoothness", smoothness);  // URP
            if (textured)
            {
                m.mainTexture = Noise;
                m.mainTextureScale = new Vector2(tiling, tiling);
                m.SetTexture("_BumpMap", Surfaces.Normal(metallic > 0.5f ? Surface.Brushed : Surface.Paint));   // orange peel, or brushed metal
                m.SetFloat("_BumpScale", 0.6f);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        /// <summary>v1.6: see-through glass that still reflects (Standard shader, "Transparent" mode: the reflection stays
        /// strong while the pane itself is nearly clear). alpha = how much of the glass's own tint you see.</summary>
        public static Material Glass(Color tint, float alpha = 0.18f, float smoothness = 0.97f)
        {
            var m = Mat(new Color(tint.r, tint.g, tint.b, alpha), 0f, smoothness);
            m.SetFloat("_Mode", 3f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            return m;
        }

        public static void SetEmission(Material m, Color c)
        {
            if (c.maxColorComponent > 0f) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
        }

        /// <summary>Soft grayscale noise near white, so tinted surfaces look like paint, drywall or galvanizing.</summary>
        public static Texture2D Noise
        {
            get
            {
                if (noise != null) return noise;
                const int n = 128;
                noise = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "PanelNoise" };
                var px = new Color32[n * n];
                var rnd = new System.Random(7);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float p = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.6f + Mathf.PerlinNoise(x * 0.31f + 40, y * 0.31f) * 0.4f;
                    float grain = (float)rnd.NextDouble() * 0.06f;
                    byte v = (byte)(255 * Mathf.Clamp01(0.86f + p * 0.1f + grain));
                    px[y * n + x] = new Color32(v, v, v, 255);
                }
                noise.SetPixels32(px);
                noise.Apply(true);
                return noise;
            }
        }

        /// <summary>Replaces each inner corner of a polyline with a short arc so wires bend instead of kinking.</summary>
        public static List<Vector3> RoundCorners(IList<Vector3> pts, float radius, int arcSteps = 5)
        {
            var o = new List<Vector3>();
            if (pts.Count == 0) return o;
            o.Add(pts[0]);
            for (int i = 1; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i - 1], p = pts[i], b = pts[i + 1];
                float la = Vector3.Distance(a, p), lb = Vector3.Distance(p, b);
                if (la < 1e-5f || lb < 1e-5f) continue;
                float r = Mathf.Min(radius, la * 0.45f, lb * 0.45f);
                Vector3 s = p + (a - p) / la * r, e = p + (b - p) / lb * r;
                for (int k = 0; k <= arcSteps; k++)
                {
                    float t = k / (float)arcSteps, u = 1 - t;
                    o.Add(u * u * s + 2 * u * t * p + t * t * e);
                }
            }
            o.Add(pts[pts.Count - 1]);
            return o;
        }

        /// <summary>Fills mesh with a round tube along path (world or local points, as the caller uses them).</summary>
        public static void Tube(Mesh mesh, IList<Vector3> path, float radius, int sides = 10)
        {
            mesh.Clear();
            int n = path.Count;
            if (n < 2) return;
            var verts = new Vector3[n * (sides + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[(n - 1) * sides * 6];

            Vector3 prevT = (path[1] - path[0]).normalized;
            Vector3 normal = Vector3.Cross(prevT, Mathf.Abs(prevT.z) < 0.9f ? Vector3.forward : Vector3.up).normalized;
            float along = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 t;
                if (i == 0) t = path[1] - path[0];
                else if (i == n - 1) t = path[n - 1] - path[n - 2];
                else t = (path[i + 1] - path[i]).normalized + (path[i] - path[i - 1]).normalized;
                if (t.sqrMagnitude < 1e-10f) t = prevT;
                t.Normalize();
                // parallel transport the frame so the tube does not twist
                normal = Vector3.ProjectOnPlane(normal, t).normalized;
                if (normal.sqrMagnitude < 0.5f) normal = Vector3.Cross(t, Vector3.up).normalized;
                Vector3 bin = Vector3.Cross(t, normal);
                if (i > 0) along += Vector3.Distance(path[i], path[i - 1]);
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = normal * Mathf.Cos(ang) + bin * Mathf.Sin(ang);
                    int vi = i * (sides + 1) + s;
                    verts[vi] = path[i] + dir * radius;
                    norms[vi] = dir;
                    uvs[vi] = new Vector2(s / (float)sides, along * 20f);
                }
                prevT = t;
            }
            int ti = 0;
            for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * (sides + 1) + s, b = a + sides + 1;
                // wound so Cross(v1 - v0, v2 - v0) points outward (Unity's front face)
                tris[ti++] = a; tris[ti++] = a + 1; tris[ti++] = b;
                tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = b;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }
    }
}
