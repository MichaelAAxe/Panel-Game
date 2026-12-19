// v1.5: rounded boxes. Real things have soft edges: a car's body, a condenser's cabinet, a molded breaker, a couch.
// Soften() swaps a box primitive's mesh for a box of the same size with rounded edges and corners (radius r) and
// smooth normals around them, so light rolls over the edges instead of stopping at a hard line.
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public static class Rounded
    {
        const int Seg = 3;   // segments around each rounded edge
        static readonly Dictionary<long, Mesh> cache = new Dictionary<long, Mesh>();

        /// <summary>The coordinates along one axis: a band of Seg+1 points around each rounded edge.</summary>
        static List<float> Coords(float half, float r)
        {
            var c = new List<float>();
            for (int k = 0; k <= Seg; k++) c.Add(-half + r - r * Mathf.Cos(k * Mathf.PI / 2f / Seg));
            for (int k = Seg; k >= 0; k--)
            {
                float v = half - r + r * Mathf.Cos(k * Mathf.PI / 2f / Seg);
                if (v > c[c.Count - 1] + 1e-6f) c.Add(v);
            }
            return c;
        }

        /// <summary>A size.x by size.y by size.z box centered on the origin, edges rounded to radius r. metersPerTile > 0
        /// gives UVs at real size (for textures like plywood or concrete); otherwise each face runs 0 to 1, like Unity's cube.</summary>
        public static Mesh Box(Vector3 size, float r, float metersPerTile = 0f)
        {
            r = Mathf.Clamp(r, 0.0005f, 0.5f * Mathf.Min(size.x, Mathf.Min(size.y, size.z)) - 0.0001f);
            long key = ((long)Mathf.RoundToInt(size.x * 2000f) * 73856093L) ^ ((long)Mathf.RoundToInt(size.y * 2000f) * 19349663L)
                       ^ ((long)Mathf.RoundToInt(size.z * 2000f) * 83492791L) ^ ((long)Mathf.RoundToInt(r * 20000f) * 2654435761L) ^ ((long)Mathf.RoundToInt(metersPerTile * 100f) << 50);
            if (cache.TryGetValue(key, out var hit) && hit != null) return hit;
            if (cache.Count > 4000) cache.Clear();

            var h = size / 2f;
            var cx = Coords(h.x, r); var cy = Coords(h.y, r); var cz = Coords(h.z, r);
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var inner = new Vector3(h.x - r, h.y - r, h.z - r);

            void Face(int axis, float sign)
            {
                int a0 = (axis + 1) % 3, a1 = (axis + 2) % 3;
                var ca = a0 == 0 ? cx : a0 == 1 ? cy : cz;
                var cb = a1 == 0 ? cx : a1 == 1 ? cy : cz;
                int start = verts.Count;
                for (int j = 0; j < cb.Count; j++)
                    for (int i = 0; i < ca.Count; i++)
                    {
                        var v = Vector3.zero;
                        v[axis] = sign * h[axis]; v[a0] = ca[i]; v[a1] = cb[j];
                        var c = new Vector3(Mathf.Clamp(v.x, -inner.x, inner.x), Mathf.Clamp(v.y, -inner.y, inner.y), Mathf.Clamp(v.z, -inner.z, inner.z));
                        var d = v - c;
                        Vector3 n;
                        if (d.sqrMagnitude < 1e-12f) { n = Vector3.zero; n[axis] = sign; }
                        else n = d.normalized;
                        verts.Add(c + n * r);
                        norms.Add(n);
                        uvs.Add(metersPerTile > 0f
                            ? new Vector2((ca[i] + h[a0]) / metersPerTile, (cb[j] + h[a1]) / metersPerTile)
                            : new Vector2((ca[i] + h[a0]) / size[a0], (cb[j] + h[a1]) / size[a1]));
                    }
                int w = ca.Count;
                for (int j = 0; j < cb.Count - 1; j++)
                    for (int i = 0; i < w - 1; i++)
                    {
                        int p = start + j * w + i;
                        // wind so the face points along +sign on its axis
                        bool flip = sign < 0;
                        // Unity's front faces wind clockwise: cross(b - a, c - a) points out of the face
                        if (flip) { tris.Add(p); tris.Add(p + w); tris.Add(p + 1); tris.Add(p + 1); tris.Add(p + w); tris.Add(p + w + 1); }
                        else { tris.Add(p); tris.Add(p + 1); tris.Add(p + w); tris.Add(p + 1); tris.Add(p + w + 1); tris.Add(p + w); }
                    }
            }
            for (int axis = 0; axis < 3; axis++) { Face(axis, 1f); Face(axis, -1f); }

            var m = new Mesh { name = "Rounded box" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            cache[key] = m;
            return m;
        }

        /// <summary>Rounds the edges of a box primitive in place: same size and place, soft edges. r below 0 picks a radius
        /// from its size (about a fifth of its thinnest side, at most 2 cm). Leaves the collider the same size.</summary>
        public static void Soften(GameObject go, float r = -1f)
        {
            if (go == null) return;
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) return;
            var t = go.transform;
            var s = t.localScale;
            if (s.x <= 0f || s.y <= 0f || s.z <= 0f) return;
            float thin = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
            if (r < 0f) r = Mathf.Min(0.02f, thin * 0.2f);
            if (r < 0.0008f) return;   // too thin to matter
            var mat = go.GetComponent<Renderer>() != null ? go.GetComponent<Renderer>().sharedMaterial : null;
            float tile = mat != null && Surfaces.WorldMeters.TryGetValue(mat, out float meters) ? meters : 0f;
            mf.sharedMesh = Box(s, r, tile);
            var owned = go.GetComponent<OwnedMesh>();
            if (owned != null) { Object.Destroy(owned.Mesh); Object.Destroy(owned); }   // the real-size UV copy isn't needed now
            t.localScale = Vector3.one;
            var bc = go.GetComponent<BoxCollider>();
            if (bc != null) bc.size = s;
        }
    }
}
