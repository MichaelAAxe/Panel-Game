// v1.14: real plumbing fixtures. Until now a sink was a flat plate on the counter and a toilet was three boxes. Here each
// fixture is a proper mesh built from real US dimensions: lofted and revolved surfaces with smooth normals, so a basin is a
// basin you can see into, a faucet has a spout, handles and an aerator, and a tub is hollow.
//
// How it is put together:
//   * FxGeo (bottom half of this file) is plain geometry: rings, lofts, revolves, pipes, boxes. It uses nothing from Unity
//     but Vector3/Vector2/Mathf, so the shapes can be rendered and checked outside the editor.
//   * Each fixture is modeled in its own frame: x along the wall, y up from the floor, z out from the wall into the room
//     (z = 0 is the wall face the fixture backs onto). One mesh per material, cached by its parameters.
//   * The builders below place a fixture against a wall side (Room, Side, along, inset), or at a world point with the
//     side it backs onto. They add no colliders; with solid = true they add the same walk-collision rectangle the old
//     boxes had.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        static readonly Dictionary<string, KeyValuePair<string, Mesh>[]> fxMeshes = new Dictionary<string, KeyValuePair<string, Mesh>[]>();

        Material FxChrome => HMat("chrome", new Color(0.9f, 0.91f, 0.92f), 1f, 0.93f);

        /// <summary>The material for one group of a fixture model. cab and counter are the caller's (cabinet wood, countertop).</summary>
        Material FxMat(string group, Material cab, Material counter)
        {
            switch (group)
            {
                case "porcelain": return porcelain;
                case "chrome": return FxChrome;
                case "steel": return steel;
                case "counter": return counter != null ? counter : granite;
                case "cab": return cab != null ? cab : wWhite;
                case "kick": return black;
                case "dark": return HMat("fixture dark", new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.35f);
                case "seat": return HMat("toilet seat", new Color(0.985f, 0.985f, 0.98f), 0f, 0.72f);
                case "tub": return HMat("utility tub", new Color(0.93f, 0.93f, 0.9f), 0f, 0.38f);
                case "pvc": return HMat("pvc white", new Color(0.92f, 0.92f, 0.9f), 0f, 0.5f);
                case "braid": return HMat("braided line", new Color(0.62f, 0.63f, 0.65f), 0.75f, 0.45f);
                default: return porcelain;
            }
        }

        /// <summary>Which way the fixture's own +x runs along the wall it backs onto: +1 = toward higher along, -1 = lower.</summary>
        static int FxSx(Side back) => back == Side.S || back == Side.E ? 1 : -1;

        /// <summary>Puts a fixture model in the room: back-center on the floor at world (x, z), backing onto side back.</summary>
        GameObject FxPlace(Room r, string name, string key, Func<FxModel> build, float x, float z, Side back, Material cab = null, Material counter = null)
        {
            if (!fxMeshes.TryGetValue(key, out var parts) || parts.Length == 0 || parts[0].Value == null)
            {
                if (fxMeshes.Count > 300) fxMeshes.Clear();
                var model = build();
                var list = new List<KeyValuePair<string, Mesh>>();
                foreach (var g in model.Groups)
                {
                    if (g.Value.T.Count == 0) continue;
                    var mesh = new Mesh { name = name + " " + g.Key };
                    mesh.SetVertices(g.Value.V); mesh.SetNormals(g.Value.N); mesh.SetUVs(0, g.Value.UV); mesh.SetTriangles(g.Value.T, 0);
                    mesh.RecalculateBounds();
                    list.Add(new KeyValuePair<string, Mesh>(g.Key, mesh));
                }
                parts = list.ToArray();
                fxMeshes[key] = parts;
            }
            var rootGo = new GameObject(name);
            rootGo.layer = r.Layer;
            rootGo.transform.SetParent(r.T, false);
            rootGo.transform.localPosition = new Vector3(x, FloorY, z);
            rootGo.transform.localRotation = Quaternion.LookRotation(Inward(back), Vector3.up);
            foreach (var p in parts)
            {
                var go = new GameObject(name + " " + p.Key);
                go.layer = r.Layer;
                go.transform.SetParent(rootGo.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = p.Value;
                go.AddComponent<MeshRenderer>().sharedMaterial = FxMat(p.Key, cab, counter);
            }
            return rootGo;
        }

        /// <summary>The walk-collision rectangle of a fixture: w along the wall, from z0 to z1 out from its back.</summary>
        void FxSolid(float x, float z, Side back, float w, float z0, float z1)
        {
            var o = new Vector3(x, 0f, z); var outDir = Inward(back);
            var along = ZW(back) ? Vector3.right : Vector3.forward;
            var p = o + along * (-w / 2f) + outDir * z0; var q = o + along * (w / 2f) + outDir * z1;
            solids[Level.Main].Add(Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.z, q.z), Mathf.Max(p.x, q.x), Mathf.Max(p.z, q.z)));
        }

        static string FxKey(string kind, params float[] p)
        {
            var sb = new System.Text.StringBuilder(kind);
            foreach (float v in p) sb.Append('|').Append(Mathf.RoundToInt(v * 1000f));
            return sb.ToString();
        }

        // ---------- bathroom vanity: cabinet, top with real basins, faucets ----------

        /// <summary>A vanity against side s: centered at a along the wall, its back inset from the wall line (use WallT).
        /// w = cabinet width, cabDepth = cabinet depth, topDepth = countertop depth (the top is 4 cm wider than the cabinet),
        /// bowls = 1 or 2 basins. cabinet / top are the wood and the countertop materials. Replaces the old "Vanity",
        /// "Vanity top", "Sink bowl" and "Faucet" parts.</summary>
        GameObject VanityReal(Room r, Side s, float a, float inset, float w, float cabDepth, float topDepth, int bowls, Material cabinet, Material top, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return VanityRealAt(r, p.x, p.z, s, w, cabDepth, topDepth, bowls, cabinet, top, solid);
        }

        /// <summary>The same vanity by world position: (x, z) is the middle of its back edge, back the wall side it stands against.</summary>
        GameObject VanityRealAt(Room r, float x, float z, Side back, float w, float cabDepth, float topDepth, int bowls, Material cabinet, Material top, bool solid = true)
        {
            bowls = Mathf.Clamp(bowls, 1, 2);
            var go = FxPlace(r, "Vanity", FxKey("vanity", w, cabDepth, topDepth, bowls), () => FxGeo.Vanity(w, cabDepth, topDepth, bowls), x, z, back, cabinet, top);
            if (solid) FxSolid(x, z, back, w, 0f, cabDepth);
            return go;
        }

        // ---------- kitchen sink: a sink base cabinet, its piece of countertop with the cutout, the bowl and the faucet ----------

        /// <summary>A kitchen sink module against side s: a w-wide (default 33 in) sink base cabinet with its own piece of
        /// countertop, a drop-in stainless bowl (9 in deep) and a gooseneck pull-down faucet. inset = where the back of the
        /// base cabinets is (the same inset the cabinet run uses). counterDepth / cabDepth match the run. The run's
        /// "Base cabinets", "Toe kick" and "Countertop" boxes must stop at a - w/2 and start again at a + w/2.</summary>
        GameObject KitchenSinkReal(Room r, Side s, float a, float inset, Material cabinet, Material top, float w = 0.84f, float counterDepth = 0.65f, float cabDepth = 0.6f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return KitchenSinkRealAt(r, p.x, p.z, s, cabinet, top, w, counterDepth, cabDepth, solid);
        }

        GameObject KitchenSinkRealAt(Room r, float x, float z, Side back, Material cabinet, Material top, float w = 0.84f, float counterDepth = 0.65f, float cabDepth = 0.6f, bool solid = true)
        {
            w = Mathf.Max(w, 0.82f); counterDepth = Mathf.Max(counterDepth, 0.62f);
            var go = FxPlace(r, "Kitchen sink", FxKey("ksink", w, counterDepth, cabDepth), () => FxGeo.KitchenSink(w, counterDepth, cabDepth), x, z, back, cabinet, top);
            if (solid) FxSolid(x, z, back, w, 0f, cabDepth);
            return go;
        }

        // ---------- laundry / utility sink ----------

        /// <summary>A molded laundry tub on four legs with a two-handle faucet and a trap, against side s. w along the wall, d out from it.</summary>
        GameObject UtilitySinkReal(Room r, Side s, float a, float inset, float w = 0.55f, float d = 0.6f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return UtilitySinkRealAt(r, p.x, p.z, s, w, d, solid);
        }

        GameObject UtilitySinkRealAt(Room r, float x, float z, Side back, float w = 0.55f, float d = 0.6f, bool solid = true)
        {
            var go = FxPlace(r, "Utility sink", FxKey("usink", w, d), () => FxGeo.UtilitySink(w, d), x, z, back);
            if (solid) FxSolid(x, z, back, w, 0f, d);
            return go;
        }

        // ---------- toilet ----------

        /// <summary>Same meaning as the old Toilet(r, x, z, facing): (x, z) is where the old one stood, and the bowl points
        /// toward facing (+1 = +x, -1 = -x) with the tank against the wall behind it.</summary>
        GameObject ToiletReal(Room r, float x, float z, int facing)
        {
            int f = facing >= 0 ? 1 : -1;
            return ToiletRealAt(r, x - f * 0.22f, z, f > 0 ? Side.W : Side.E);
        }

        /// <summary>A toilet against side s, centered at a along the wall, its tank's back inset from the wall line (use WallT).</summary>
        GameObject ToiletReal(Room r, Side s, float a, float inset, float length = 0.7f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return ToiletRealAt(r, p.x, p.z, s, length, solid);
        }

        /// <summary>(x, z) is the middle of the tank's back, back the wall side behind it. length = wall to the front of the bowl (0.7 = elongated).</summary>
        GameObject ToiletRealAt(Room r, float x, float z, Side back, float length = 0.7f, bool solid = true)
        {
            length = Mathf.Clamp(length, 0.64f, 0.78f);
            var go = FxPlace(r, "Toilet", FxKey("toilet", length, FxSx(back)), () => FxGeo.Toilet(length, -FxSx(back)), x, z, back);
            if (solid)
            {
                FxSolid(x, z, back, 0.46f, 0f, 0.22f);
                FxSolid(x, z, back, 0.38f, 0.2f, length);
            }
            return go;
        }

        // ---------- bathtub ----------

        /// <summary>An alcove tub against side s: w long (along the wall), d deep (out from it), h high. end says where the
        /// drain, spout, valve and shower head go: -1 = the end wall at the low-along end, +1 = the high-along end,
        /// 0 = on the long back wall (for a tub with no wall at either end). Leave it at the default to pick the end that
        /// touches a room wall. Replaces "Tub" and the old "Shower arm" / "Shower head" tube.</summary>
        GameObject BathtubReal(Room r, Side s, float a, float inset, float w, int end = int.MinValue, float d = 0.76f, float h = 0.5f, bool solid = true)
        {
            if (end == int.MinValue)
                end = a - w / 2f - SA0(r, s) < WallT + 0.08f ? -1 : SA1(r, s) - (a + w / 2f) < WallT + 0.08f ? 1 : 0;
            var p = WP(r, s, a, 0f, inset);
            return BathtubRealAt(r, p.x, p.z, s, w, end, d, h, solid);
        }

        /// <summary>(x, z) is the middle of the tub's long back edge. end as above, counted along world x (N/S walls) or z (E/W walls).</summary>
        GameObject BathtubRealAt(Room r, float x, float z, Side back, float w, int end, float d = 0.76f, float h = 0.5f, bool solid = true)
        {
            int drain = end == 0 ? -FxSx(back) : (end > 0 ? 1 : -1) * FxSx(back);   // in the tub's own x
            bool onBack = end == 0;
            var go = FxPlace(r, "Bathtub", FxKey("tub", w, d, h, drain, onBack ? 1 : 0), () => FxGeo.Bathtub(w, d, h, drain, onBack), x, z, back);
            if (solid) FxSolid(x, z, back, w, 0f, d);
            return go;
        }

        // ---------- shower ----------

        /// <summary>A shower pan with a center drain, plus the valve trim and the shower head on the wall behind it (side s).
        /// Replaces "Shower base" and the "Shower arm" tube. The glass and tile stay as they are.</summary>
        GameObject ShowerPanReal(Room r, Side s, float a, float inset, float w = 0.9f, float d = 0.9f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return ShowerPanRealAt(r, p.x, p.z, s, w, d, solid);
        }

        GameObject ShowerPanRealAt(Room r, float x, float z, Side back, float w = 0.9f, float d = 0.9f, bool solid = true)
        {
            var go = FxPlace(r, "Shower", FxKey("pan", w, d), () => FxGeo.ShowerPan(w, d), x, z, back);
            if (solid) FxSolid(x, z, back, w, 0f, d);
            return go;
        }
    }

    // <fxgeo>
    /// <summary>One material's worth of triangles.</summary>
    internal sealed class FxMesh
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();
    }

    /// <summary>A fixture: meshes by material group ("porcelain", "chrome", "counter", ...).</summary>
    internal sealed class FxModel
    {
        public readonly Dictionary<string, FxMesh> Groups = new Dictionary<string, FxMesh>();
        public FxMesh this[string group]
        {
            get
            {
                if (!Groups.TryGetValue(group, out var m)) { m = new FxMesh(); Groups[group] = m; }
                return m;
            }
        }
    }

    /// <summary>Plain geometry for the fixtures. Front faces wind clockwise (Unity): cross(b - a, c - a) points out of the face.</summary>
    internal static class FxGeo
    {
        const float Pi = 3.14159265f;
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        // ----- primitives -----

        /// <summary>A superellipse ring in a horizontal plane: half sizes a (x) and b (z), exponent n (2 = oval, 4..8 = rounded
        /// rectangle, 20 = nearly square corners). Points run from +x toward +z.</summary>
        public static Vector3[] Ring(float cx, float y, float cz, float a, float b, float n, int segs)
        {
            var p = new Vector3[segs];
            float e = 2f / n;
            for (int i = 0; i < segs; i++)
            {
                float t = i * 2f * Pi / segs, c = Mathf.Cos(t), s = Mathf.Sin(t);
                p[i] = new Vector3(cx + a * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), y, cz + b * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e));
            }
            return p;
        }

        /// <summary>A true rectangle as a ring (segs divisible by 8 so the corners are hit), matching Ring point for point.</summary>
        public static Vector3[] RectRing(float cx, float y, float cz, float a, float b, int segs)
        {
            var p = new Vector3[segs];
            for (int i = 0; i < segs; i++)
            {
                float t = i * 2f * Pi / segs, c = Mathf.Cos(t), s = Mathf.Sin(t), m = Mathf.Max(Mathf.Abs(c), Mathf.Abs(s));
                p[i] = new Vector3(cx + a * c / m, y, cz + b * s / m);
            }
            return p;
        }

        static Vector3[] Point(Vector3 p, int segs)
        {
            var r = new Vector3[segs];
            for (int i = 0; i < segs; i++) r[i] = p;
            return r;
        }

        /// <summary>A sheet through rows of points, with smooth normals. closed = each row is a loop. Rule for the facing:
        /// with rings that run from +x toward +z, rows going up face outward, rows going down face inward, rows shrinking
        /// at one height face up. Repeat a row to get a hard crease there; a row of identical points is a pole.</summary>
        public static void Grid(FxMesh m, IList<Vector3[]> rows, bool closed = true, bool flip = false)
        {
            int R = rows.Count, n = rows[0].Length, cells = closed ? n : n - 1;
            var acc = new Vector3[R, n];
            for (int j = 0; j < R - 1; j++)
                for (int i = 0; i < cells; i++)
                {
                    int i1 = (i + 1) % n;
                    Vector3 p00 = rows[j][i], p10 = rows[j][i1], p01 = rows[j + 1][i], p11 = rows[j + 1][i1];
                    var n1 = Vector3.Cross(p01 - p00, p10 - p00); var n2 = Vector3.Cross(p01 - p10, p11 - p10);
                    if (flip) { n1 = -n1; n2 = -n2; }
                    acc[j, i] += n1; acc[j + 1, i] += n1; acc[j, i1] += n1;
                    acc[j, i1] += n2; acc[j + 1, i] += n2; acc[j + 1, i1] += n2;
                }
            for (int j = 0; j < R; j++)
            {
                bool pole = true;
                for (int i = 1; i < n && pole; i++) pole = (rows[j][i] - rows[j][0]).sqrMagnitude < 1e-12f;
                if (!pole) continue;
                var sum = Vector3.zero;
                for (int i = 0; i < n; i++) sum += acc[j, i];
                for (int i = 0; i < n; i++) acc[j, i] = sum;
            }
            int start = m.V.Count, w = closed ? n + 1 : n;
            for (int j = 0; j < R; j++)
                for (int i = 0; i < w; i++)
                {
                    int ii = i % n;
                    m.V.Add(rows[j][ii]);
                    var nn = acc[j, ii];
                    m.N.Add(nn.sqrMagnitude > 1e-20f ? nn.normalized : Vector3.up);
                    m.UV.Add(new Vector2(i / (float)(w - 1), R > 1 ? j / (float)(R - 1) : 0f));
                }
            for (int j = 0; j < R - 1; j++)
                for (int i = 0; i < cells; i++)
                {
                    int a = start + j * w + i, b = a + 1, c = a + w, d = c + 1;
                    if (!flip) { m.T.Add(a); m.T.Add(c); m.T.Add(b); m.T.Add(b); m.T.Add(c); m.T.Add(d); }
                    else { m.T.Add(a); m.T.Add(b); m.T.Add(c); m.T.Add(b); m.T.Add(d); m.T.Add(c); }
                }
        }

        static void Loft(FxMesh m, params Vector3[][] rows) => Grid(m, rows);

        /// <summary>A flat four-sided face with normal n (the winding is worked out from n).</summary>
        public static void Quad(FxMesh m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n)
        {
            int s = m.V.Count;
            m.V.Add(p0); m.V.Add(p1); m.V.Add(p2); m.V.Add(p3);
            for (int i = 0; i < 4; i++) m.N.Add(n);
            m.UV.Add(new Vector2(0, 0)); m.UV.Add(new Vector2(1, 0)); m.UV.Add(new Vector2(1, 1)); m.UV.Add(new Vector2(0, 1));
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) > 0f) { m.T.Add(s); m.T.Add(s + 1); m.T.Add(s + 2); m.T.Add(s); m.T.Add(s + 2); m.T.Add(s + 3); }
            else { m.T.Add(s); m.T.Add(s + 2); m.T.Add(s + 1); m.T.Add(s); m.T.Add(s + 3); m.T.Add(s + 2); }
        }

        /// <summary>A box from min corner lo to max corner hi, flat faces.</summary>
        public static void Box(FxMesh m, Vector3 lo, Vector3 hi)
        {
            Quad(m, P(lo.x, lo.y, hi.z), P(hi.x, lo.y, hi.z), P(hi.x, hi.y, hi.z), P(lo.x, hi.y, hi.z), P(0, 0, 1));
            Quad(m, P(lo.x, lo.y, lo.z), P(hi.x, lo.y, lo.z), P(hi.x, hi.y, lo.z), P(lo.x, hi.y, lo.z), P(0, 0, -1));
            Quad(m, P(hi.x, lo.y, lo.z), P(hi.x, lo.y, hi.z), P(hi.x, hi.y, hi.z), P(hi.x, hi.y, lo.z), P(1, 0, 0));
            Quad(m, P(lo.x, lo.y, lo.z), P(lo.x, lo.y, hi.z), P(lo.x, hi.y, hi.z), P(lo.x, hi.y, lo.z), P(-1, 0, 0));
            Quad(m, P(lo.x, hi.y, lo.z), P(hi.x, hi.y, lo.z), P(hi.x, hi.y, hi.z), P(lo.x, hi.y, hi.z), P(0, 1, 0));
            Quad(m, P(lo.x, lo.y, lo.z), P(hi.x, lo.y, lo.z), P(hi.x, lo.y, hi.z), P(lo.x, lo.y, hi.z), P(0, -1, 0));
        }

        /// <summary>A surface of revolution about axis through c. rh = pairs (radius, height along the axis). Heights going
        /// up face outward, going down face inward, radius shrinking at one height faces along the axis. sharp = flat bands.</summary>
        public static void Revolve(FxMesh m, Vector3 c, Vector3 axis, float[] rh, int segs = 20, bool sharp = false)
        {
            axis = axis.normalized;
            var u = Mathf.Abs(axis.y) > 0.9f ? P(1, 0, 0) : Vector3.Cross(axis, P(0, 1, 0)).normalized;
            if (Mathf.Abs(axis.y) > 0.9f && axis.y < 0f) u = P(-1, 0, 0);
            var v = Vector3.Cross(u, axis);
            var rows = new List<Vector3[]>();
            int k = rh.Length / 2;
            for (int j = 0; j < k; j++)
            {
                var row = new Vector3[segs];
                for (int i = 0; i < segs; i++)
                {
                    float t = i * 2f * Pi / segs;
                    row[i] = c + axis * rh[2 * j + 1] + (u * Mathf.Cos(t) + v * Mathf.Sin(t)) * rh[2 * j];
                }
                rows.Add(row);
                if (sharp && j > 0 && j < k - 1) rows.Add(row);
            }
            Grid(m, rows);
        }

        /// <summary>A round pipe along a path, radius r0 at the start to r1 at the end (or per-point radii), ends capped on request.</summary>
        public static void Pipe(FxMesh m, IList<Vector3> path, float r0, float r1, int segs = 10, bool capStart = false, bool capEnd = false, float[] radii = null)
        {
            var pts = new List<Vector3>();
            foreach (var q in path)
                if (radii != null || pts.Count == 0 || (q - pts[pts.Count - 1]).sqrMagnitude > 1e-10f) pts.Add(q);   // a repeated point would twist the ring
            int k = pts.Count;
            if (k < 2) return;
            var rows = new List<Vector3[]>();
            float total = 0f; var len = new float[k];
            for (int j = 1; j < k; j++) { total += (pts[j] - pts[j - 1]).magnitude; len[j] = total; }
            var u = Vector3.zero;
            for (int j = 0; j < k; j++)
            {
                var t = (pts[Mathf.Min(j + 1, k - 1)] - pts[Mathf.Max(j - 1, 0)]).normalized;
                if (j == 0)
                {
                    u = Vector3.Cross(t, Mathf.Abs(t.y) > 0.9f ? P(1, 0, 0) : P(0, 1, 0)).normalized;
                }
                else u = (u - t * Vector3.Dot(u, t)).normalized;
                var v = Vector3.Cross(u, t);
                float rad = radii != null ? radii[j] : r0 + (r1 - r0) * (total > 0f ? len[j] / total : 0f);
                var row = new Vector3[segs];
                for (int i = 0; i < segs; i++)
                {
                    float a = i * 2f * Pi / segs;
                    row[i] = pts[j] + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * rad;
                }
                if (j == 0 && capStart) { rows.Add(Point(pts[0], segs)); rows.Add(row); }
                rows.Add(row);
                if (j == k - 1 && capEnd) { rows.Add(row); rows.Add(Point(pts[k - 1], segs)); }
            }
            Grid(m, rows);
        }

        static void Cyl(FxMesh m, Vector3 a, Vector3 b, float r, int segs = 12) => Pipe(m, new[] { a, b }, r, r, segs, true, true);

        /// <summary>Points on an arc: c + r (cos t e1 + sin t e2), t from deg0 to deg1.</summary>
        static void Arc(List<Vector3> into, Vector3 c, Vector3 e1, Vector3 e2, float r, float deg0, float deg1, int steps)
        {
            for (int i = 0; i <= steps; i++)
            {
                float t = (deg0 + (deg1 - deg0) * i / steps) * Pi / 180f;
                into.Add(c + (e1 * Mathf.Cos(t) + e2 * Mathf.Sin(t)) * r);
            }
        }

        /// <summary>Rounds the corners of a path.</summary>
        static List<Vector3> Smooth(IList<Vector3> pts, float rad, int steps = 5)
        {
            var o = new List<Vector3> { pts[0] };
            for (int j = 1; j < pts.Count - 1; j++)
            {
                Vector3 a = pts[j - 1], p = pts[j], b = pts[j + 1];
                var p1 = p + (a - p).normalized * Mathf.Min(rad, (a - p).magnitude * 0.45f);
                var p2 = p + (b - p).normalized * Mathf.Min(rad, (b - p).magnitude * 0.45f);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    o.Add(p1 * ((1 - t) * (1 - t)) + p * (2 * t * (1 - t)) + p2 * (t * t));
                }
            }
            o.Add(pts[pts.Count - 1]);
            return o;
        }

        /// <summary>A pebble: a superellipse prism from y0 to y1 with a rounded top edge (radius edge), closed on top
        /// (domed by dome) and, on request, underneath.</summary>
        static void Slab(FxMesh m, float cx, float cz, float a, float b, float n, float y0, float y1, float edge, int segs = 32, bool bottom = false, float dome = 0f)
        {
            var rows = new List<Vector3[]>();
            if (bottom) { rows.Add(Point(P(cx, y0, cz), segs)); rows.Add(Ring(cx, y0, cz, a, b, n, segs)); }
            rows.Add(Ring(cx, y0, cz, a, b, n, segs));
            for (int k = 0; k <= 3; k++)
            {
                float f = k * Pi / 6f;
                rows.Add(Ring(cx, y1 - edge + edge * Mathf.Sin(f), cz, a - edge * (1f - Mathf.Cos(f)), b - edge * (1f - Mathf.Cos(f)), n, segs));
            }
            if (dome > 0f) rows.Add(Ring(cx, y1 + dome * 0.75f, cz, a * 0.5f, b * 0.5f, n, segs));
            rows.Add(Point(P(cx, y1 + dome, cz), segs));
            Grid(m, rows);
        }

        /// <summary>Texture coordinates in meters, picked by which way each vertex faces (for countertop and cabinet materials).</summary>
        static void BoxMap(FxMesh m, float scale = 1f)
        {
            for (int i = 0; i < m.V.Count; i++)
            {
                Vector3 n = m.N[i], p = m.V[i];
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                m.UV[i] = ay >= ax && ay >= az ? new Vector2(p.x, p.z) * scale : ax >= az ? new Vector2(p.z, p.y) * scale : new Vector2(p.x, p.y) * scale;
            }
        }

        // ----- shared parts -----

        /// <summary>A shaker door or drawer front: a flat panel with a raised frame, x0..x1 by y0..y1, from z0 out to zf.</summary>
        static void ShakerFront(FxMesh m, float x0, float x1, float y0, float y1, float z0, float zf, float fw)
        {
            Box(m, P(x0 + fw, y0 + fw, z0), P(x1 - fw, y1 - fw, z0 + (zf - z0) * 0.55f));
            Box(m, P(x0, y0, z0), P(x0 + fw, y1, zf));
            Box(m, P(x1 - fw, y0, z0), P(x1, y1, zf));
            Box(m, P(x0 + fw, y0, z0), P(x1 - fw, y0 + fw, zf));
            Box(m, P(x0 + fw, y1 - fw, z0), P(x1 - fw, y1, zf));
        }

        /// <summary>A bar pull standing off a cabinet front at z, from a to b.</summary>
        static void BarPull(FxMesh m, Vector3 a, Vector3 b, float z)
        {
            var o = P(0, 0, 0.024f);
            var d = (b - a).normalized * 0.012f;
            a.z = z; b.z = z;
            Cyl(m, a + o - d, b + o + d, 0.005f, 10);
            Cyl(m, a, a + o, 0.004f, 8);
            Cyl(m, b, b + o, 0.004f, 8);
        }

        /// <summary>A cabinet carcass: sides, bottom, a recessed front panel and a toe kick. Returns the z of the front panel face.</summary>
        static float Carcass(FxModel f, float w, float cabD, float yTop)
        {
            const float t = 0.018f;
            var cab = f["cab"];
            Box(cab, P(-w / 2f, 0.1f, 0f), P(-w / 2f + t, yTop, cabD));
            Box(cab, P(w / 2f - t, 0.1f, 0f), P(w / 2f, yTop, cabD));
            Box(cab, P(-w / 2f + t, 0.1f, 0f), P(w / 2f - t, 0.1f + t, cabD));
            Box(cab, P(-w / 2f + t, 0.1f + t, cabD - 0.034f), P(w / 2f - t, yTop, cabD - 0.016f));
            Box(f["kick"], P(-w / 2f, 0f, 0f), P(w / 2f, 0.1f, cabD - 0.065f));
            return cabD - 0.016f;
        }

        /// <summary>A row of doors between x0 and x1, each with a pull at its opening edge.</summary>
        static void Doors(FxModel f, float x0, float x1, float y0, float y1, float z0, float zf)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.45f));
            float dw = (x1 - x0) / n;
            for (int i = 0; i < n; i++)
            {
                float a = x0 + i * dw + 0.002f, b = x0 + (i + 1) * dw - 0.002f;
                ShakerFront(f["cab"], a, b, y0, y1, z0, zf, 0.055f);
                bool right = n == 1 || i % 2 == 0;
                float px = right ? b - 0.0275f : a + 0.0275f;
                BarPull(f["steel"], P(px, y1 - 0.17f, 0), P(px, y1 - 0.07f, 0), zf);
            }
        }

        /// <summary>A chrome drain: flange on the surface at c, and a stopper in it.</summary>
        static void Drain(FxModel f, Vector3 c, float r, bool stopper)
        {
            Revolve(f["chrome"], c, P(0, 1, 0), new[] { r, -0.001f, r, 0.002f, r - 0.003f, 0.0035f, r * 0.66f, 0.0035f, r * 0.66f, 0.0035f, r * 0.66f, -0.02f }, 20);
            if (stopper) Revolve(f["chrome"], c, P(0, 1, 0), new[] { r * 0.58f, -0.004f, r * 0.58f, 0.005f, r * 0.48f, 0.008f, 0f, 0.009f }, 20);
            else Revolve(f["dark"], c, P(0, 1, 0), new[] { r * 0.66f, -0.012f, 0f, -0.012f }, 20);
        }

        /// <summary>A two-handle bathroom / utility faucet standing at base (the deck surface): plate, high-arc spout with
        /// an aerator, two lever handles. reach = how far the spout comes forward.</summary>
        static void TwoHandleFaucet(FxModel f, Vector3 b, float reach, float rise, bool liftRod)
        {
            var ch = f["chrome"];
            Slab(ch, b.x, b.z, 0.08f, 0.026f, 4f, b.y, b.y + 0.012f, 0.004f, 32);
            float rr = reach / 2f;
            var path = new List<Vector3> { b + P(0, 0.008f, 0), b + P(0, rise * 0.5f, 0) };
            Arc(path, b + P(0, rise, rr), P(0, 0, -1), P(0, 1, 0), rr, 0f, 150f, 12);
            var tip = path[path.Count - 1]; var dir = (tip - path[path.Count - 2]).normalized;
            Pipe(ch, path, 0.013f, 0.0095f, 12);
            Revolve(ch, P(b.x, b.y + 0.008f, b.z), P(0, 1, 0), new[] { 0.019f, 0f, 0.017f, 0.012f, 0.013f, 0.02f }, 16);
            Pipe(ch, new[] { tip - dir * 0.002f, tip + dir * 0.012f }, 0.0108f, 0.0108f, 12, true, true);
            foreach (int sx in new[] { -1, 1 })
            {
                var h = b + P(sx * 0.05f, 0.012f, 0);
                Revolve(ch, h, P(0, 1, 0), new[] { 0.014f, -0.002f, 0.0125f, 0.022f, 0.008f, 0.029f, 0f, 0.03f }, 16);
                Pipe(ch, new[] { h + P(sx * 0.004f, 0.022f, 0), h + P(sx * 0.03f, 0.028f, 0.004f), h + P(sx * 0.055f, 0.03f, 0.012f) }, 0.006f, 0.0042f, 8, true, true);
            }
            if (liftRod)
            {
                Cyl(ch, b + P(0, 0.01f, -0.02f), b + P(0, 0.055f, -0.02f), 0.0025f, 8);
                Revolve(ch, b + P(0, 0.055f, -0.02f), P(0, 1, 0), new[] { 0f, -0.004f, 0.005f, 0f, 0.005f, 0.004f, 0f, 0.008f }, 10);
            }
        }

        /// <summary>A round shower / tub valve trim on a wall: plate, hub and a lever. at = point on the wall, n = out of the wall.</summary>
        static void ValveTrim(FxModel f, Vector3 at, Vector3 n)
        {
            var ch = f["chrome"];
            Revolve(ch, at, n, new[] { 0.085f, 0f, 0.085f, 0.004f, 0.079f, 0.008f, 0.03f, 0.011f, 0.03f, 0.011f, 0.026f, 0.05f, 0.019f, 0.058f, 0f, 0.059f }, 28);
            Pipe(ch, new[] { at + n * 0.045f + P(0, -0.012f, 0), at + n * 0.052f + P(0, -0.05f, 0), at + n * 0.056f + P(0, -0.095f, 0) }, 0.009f, 0.006f, 10, true, true);
        }

        /// <summary>A shower head on a bent arm. at = where the arm leaves the wall, n = out of the wall.</summary>
        static void ShowerHead(FxModel f, Vector3 at, Vector3 n)
        {
            var ch = f["chrome"];
            Revolve(ch, at, n, new[] { 0.03f, 0f, 0.028f, 0.005f, 0.012f, 0.009f }, 20);
            var dn = P(0, -1, 0);
            var arm = Smooth(new[] { at, at + n * 0.075f, at + n * 0.17f + dn * 0.095f }, 0.04f, 6);
            Pipe(ch, arm, 0.0085f, 0.0085f, 10);
            var d = (n + dn).normalized; var e = arm[arm.Count - 1];
            Revolve(ch, e, d, new[] { 0.012f, -0.004f, 0.013f, 0.012f, 0.016f, 0.022f, 0.048f, 0.05f, 0.05f, 0.058f, 0.048f, 0.062f }, 24);
            Revolve(f["dark"], e, d, new[] { 0.048f, 0.062f, 0f, 0.062f }, 24);
        }

        /// <summary>A tub spout with a diverter knob. at = on the wall, n = out of the wall.</summary>
        static void TubSpout(FxModel f, Vector3 at, Vector3 n)
        {
            var ch = f["chrome"];
            Revolve(ch, at, n, new[] { 0.034f, 0f, 0.032f, 0.006f, 0.023f, 0.009f }, 20);
            var path = Smooth(new[] { at, at + n * 0.105f, at + n * 0.125f + P(0, -0.035f, 0) }, 0.03f, 6);
            Pipe(ch, path, 0.023f, 0.0205f, 14, false, true);
            Cyl(ch, at + n * 0.095f + P(0, 0.018f, 0), at + n * 0.095f + P(0, 0.04f, 0), 0.005f, 8);
        }

        // ----- the fixtures -----

        /// <summary>Bathroom vanity: cabinet w wide and cabD deep, a top topD deep with 1 or 2 undermount oval basins.</summary>
        public static FxModel Vanity(float w, float cabD, float topD, int bowls)
        {
            var f = new FxModel();
            const float top = 0.89f, th = 0.03f;
            const int S = 40;
            float W = w + 0.04f, hw = W / 2f;
            float a = w < 0.7f ? 0.185f : 0.215f, b = w < 0.7f ? 0.155f : 0.18f;   // 17 x 14 in oval
            b = Mathf.Min(b, (topD - 0.2f) / 2f);
            float cz = Mathf.Min(topD - 0.05f, cabD - 0.045f) - b;   // the basin stays behind the cabinet's front panel
            float fz = (cz - b) / 2f + 0.022f;
            var xs = bowls == 2 ? new[] { -w / 4f, w / 4f } : new[] { 0f };

            var ct = f["counter"];
            for (int i = 0; i < xs.Length; i++)
            {
                float e0 = i == 0 ? -hw : 0f, e1 = i == xs.Length - 1 ? hw : 0f;
                Loft(ct, RectRing((e0 + e1) / 2f, top, topD / 2f, (e1 - e0) / 2f, topD / 2f, S), Ring(xs[i], top, cz, a, b, 2f, S));
                Loft(ct, Ring(xs[i], top, cz, a, b, 2f, S), Ring(xs[i], top - th, cz, a, b, 2f, S));
            }
            Quad(ct, P(-hw, top - th, topD), P(hw, top - th, topD), P(hw, top, topD), P(-hw, top, topD), P(0, 0, 1));
            Quad(ct, P(hw, top - th, 0), P(hw, top - th, topD), P(hw, top, topD), P(hw, top, 0), P(1, 0, 0));
            Quad(ct, P(-hw, top - th, 0), P(-hw, top - th, topD), P(-hw, top, topD), P(-hw, top, 0), P(-1, 0, 0));
            float zu = Mathf.Max(cabD - 0.016f, cz + b + 0.002f);   // underside of the overhang (not across the basin openings)
            Quad(ct, P(-hw, top - th, zu), P(hw, top - th, zu), P(hw, top - th, topD), P(-hw, top - th, topD), P(0, -1, 0));
            Quad(ct, P(-hw, top - th, 0), P(-w / 2f, top - th, 0), P(-w / 2f, top - th, zu), P(-hw, top - th, zu), P(0, -1, 0));
            Quad(ct, P(w / 2f, top - th, 0), P(hw, top - th, 0), P(hw, top - th, zu), P(w / 2f, top - th, zu), P(0, -1, 0));
            Box(ct, P(-hw, top, 0f), P(hw, top + 0.1f, 0.02f));   // 4 in backsplash
            BoxMap(ct);

            foreach (float bx in xs)
            {
                // the basin: 6 in deep, a soft bowl profile down to the drain
                var rows = new List<Vector3[]>();
                const float dep = 0.15f, pw = 2.5f;
                for (int k = 0; k <= 10; k++)
                {
                    float t = k * 82f / 10f * Pi / 180f;
                    float sc = Mathf.Pow(Mathf.Cos(t), 2f / pw), dy = dep * Mathf.Pow(Mathf.Sin(t), 2f / pw);
                    rows.Add(Ring(bx, top - th - dy, cz, a * sc, b * sc, 2f, S));
                }
                rows.Add(Ring(bx, top - th - dep, cz, 0.03f, 0.03f, 2f, S));
                Grid(f["porcelain"], rows);
                Drain(f, P(bx, top - th - dep, cz), 0.033f, true);
                Box(f["dark"], P(bx - 0.014f, top - th - 0.04f, cz - 0.991f * b - 0.002f), P(bx + 0.014f, top - th - 0.032f, cz - 0.991f * b + 0.0035f));   // overflow slot
                TwoHandleFaucet(f, P(bx, top, fz), 0.105f, 0.07f, true);
            }

            float zf = Carcass(f, w, cabD, top - th);
            Doors(f, -w / 2f + 0.02f, w / 2f - 0.02f, 0.12f, top - th - 0.015f, zf, cabD);
            BoxMap(f["cab"]);
            return f;
        }

        /// <summary>Kitchen sink module: sink base cabinet, its countertop piece with the cutout, a drop-in stainless bowl
        /// (27.5 x 16 in inside, 9 in deep) with a faucet deck, a basket strainer and a pull-down gooseneck faucet.</summary>
        public static FxModel KitchenSink(float w, float cD, float cabD)
        {
            var f = new FxModel();
            const float top = 0.91f, th = 0.04f;
            const int S = 48;
            float zr = cD - 0.325f;          // rim center (rim 0.78 x 0.53)
            float zb = cD - 0.295f;          // bowl center (bowl 0.70 x 0.41)
            float fz = cD - 0.545f;          // faucet on the deck behind the bowl
            var ct = f["counter"];
            Loft(ct, RectRing(0f, top, cD / 2f, w / 2f, cD / 2f, S), Ring(0f, top, zr, 0.38f, 0.255f, 10f, S));
            Quad(ct, P(-w / 2f, top - th, cD), P(w / 2f, top - th, cD), P(w / 2f, top, cD), P(-w / 2f, top, cD), P(0, 0, 1));
            Quad(ct, P(w / 2f, top - th, 0), P(w / 2f, top - th, cD), P(w / 2f, top, cD), P(w / 2f, top, 0), P(1, 0, 0));
            Quad(ct, P(-w / 2f, top - th, 0), P(-w / 2f, top - th, cD), P(-w / 2f, top, cD), P(-w / 2f, top, 0), P(-1, 0, 0));
            Quad(ct, P(-w / 2f, top - th, cabD), P(w / 2f, top - th, cabD), P(w / 2f, top - th, cD), P(-w / 2f, top - th, cD), P(0, -1, 0));
            BoxMap(ct);

            float y = top + 0.005f;
            var deck = Ring(0f, y, zr, 0.384f, 0.259f, 10f, S);
            var mouth = Ring(0f, y, zb, 0.354f, 0.209f, 8f, S);
            Grid(f["steel"], new List<Vector3[]>
            {
                Ring(0f, top - 0.001f, zr, 0.39f, 0.265f, 10f, S),
                Ring(0f, top + 0.0035f, zr, 0.389f, 0.264f, 10f, S),
                deck, deck, mouth, mouth,
                Ring(0f, y - 0.003f, zb, 0.351f, 0.206f, 8f, S),
                Ring(0f, y - 0.012f, zb, 0.35f, 0.205f, 8f, S),
                Ring(0f, top - 0.2f, zb, 0.345f, 0.2f, 8f, S),
                Ring(0f, top - 0.218f, zb, 0.337f, 0.192f, 7f, S),
                Ring(0f, top - 0.228f, zb, 0.32f, 0.175f, 6f, S),
                Ring(0f, top - 0.231f, zb, 0.3f, 0.155f, 5f, S),
                Ring(0f, top - 0.236f, zb, 0.058f, 0.058f, 2f, S),
            });
            // basket strainer
            var dc = P(0f, top - 0.236f, zb);
            Revolve(f["chrome"], dc, P(0, 1, 0), new[] { 0.058f, -0.001f, 0.057f, 0.002f, 0.05f, 0.003f, 0.044f, 0.002f, 0.04f, -0.012f }, 24);
            Revolve(f["dark"], dc, P(0, 1, 0), new[] { 0.04f, -0.012f, 0f, -0.012f }, 24);
            Revolve(f["chrome"], dc, P(0, 1, 0), new[] { 0.007f, -0.012f, 0.007f, 0f, 0.0095f, 0.004f, 0f, 0.006f }, 12);

            // faucet: body, gooseneck, pull-down spray head, single lever on the right
            var ch = f["chrome"];
            var fb = P(0f, y, fz);
            Revolve(ch, fb, P(0, 1, 0), new[] { 0.028f, 0f, 0.028f, 0.004f, 0.0215f, 0.009f, 0.0195f, 0.1f, 0.015f, 0.108f, 0f, 0.109f }, 20);
            var neck = new List<Vector3> { fb + P(0, 0.1f, 0), fb + P(0, 0.2f, 0) };
            Arc(neck, fb + P(0, 0.29f, 0.085f), P(0, 0, -1), P(0, 1, 0), 0.085f, 0f, 180f, 16);
            neck.Add(fb + P(0, 0.265f, 0.17f));
            Pipe(ch, neck, 0.0105f, 0.0105f, 12);
            Pipe(ch, new[] { fb + P(0, 0.27f, 0.17f), fb + P(0, 0.25f, 0.17f), fb + P(0, 0.2f, 0.17f), fb + P(0, 0.182f, 0.17f) }, 0f, 0f, 14, false, true, new[] { 0.0125f, 0.0165f, 0.0175f, 0.0145f });
            Pipe(ch, new[] { fb + P(0.012f, 0.07f, 0), fb + P(0.044f, 0.07f, 0) }, 0.0125f, 0.0125f, 12, false, true);
            Pipe(ch, Smooth(new[] { fb + P(0.036f, 0.07f, 0), fb + P(0.058f, 0.1f, 0), fb + P(0.07f, 0.165f, 0) }, 0.02f), 0.0065f, 0.0048f, 8, true, true);

            float zf = Carcass(f, w, cabD, top - th);
            ShakerFront(f["cab"], -w / 2f + 0.022f, w / 2f - 0.022f, top - th - 0.165f, top - th - 0.015f, zf, cabD, 0.04f);   // false drawer front
            Doors(f, -w / 2f + 0.02f, w / 2f - 0.02f, 0.12f, top - th - 0.18f, zf, cabD);
            BoxMap(f["cab"]);
            return f;
        }

        /// <summary>Laundry tub: a deep molded tub (13 in) on four legs, a faucet ledge at the back, a trap underneath.</summary>
        public static FxModel UtilitySink(float w, float d)
        {
            var f = new FxModel();
            const int S = 40;
            float A = w / 2f, B = d / 2f, zc = B;
            Grid(f["tub"], new List<Vector3[]>
            {
                Point(P(0f, 0.5f, zc), S),
                Ring(0f, 0.5f, zc, A * 0.76f, B * 0.76f, 5f, S),
                Ring(0f, 0.515f, zc, A * 0.82f, B * 0.82f, 5f, S),
                Ring(0f, 0.54f, zc, A * 0.85f, B * 0.85f, 5f, S),
                Ring(0f, 0.838f, zc, A - 0.022f, B - 0.022f, 6f, S),
                Ring(0f, 0.845f, zc, A - 0.004f, B - 0.004f, 7f, S),
                Ring(0f, 0.85f, zc, A, B, 7f, S),
                Ring(0f, 0.864f, zc, A, B, 7f, S),
                Ring(0f, 0.87f, zc, A - 0.005f, B - 0.005f, 7f, S),
                Ring(0f, 0.87f, zc + 0.03f, A - 0.03f, B - 0.06f, 6f, S),
                Ring(0f, 0.864f, zc + 0.03f, A - 0.036f, B - 0.066f, 6f, S),
                Ring(0f, 0.6f, zc + 0.022f, A * 0.8f - 0.012f, B * 0.78f - 0.02f, 5f, S),
                Ring(0f, 0.56f, zc + 0.02f, A * 0.75f, B * 0.71f, 4.5f, S),
                Ring(0f, 0.545f, zc + 0.02f, A * 0.62f, B * 0.58f, 4f, S),
                Ring(0f, 0.538f, zc + 0.02f, 0.034f, 0.034f, 2f, S),
            });
            Drain(f, P(0f, 0.538f, zc + 0.02f), 0.034f, false);
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    var foot = P(sx * (A - 0.03f), 0f, zc + sz * (B - 0.03f));
                    Pipe(f["tub"], new[] { P(sx * A * 0.66f, 0.53f, zc + sz * B * 0.66f), foot + P(0, 0.012f, 0) }, 0.019f, 0.014f, 10);
                    Revolve(f["dark"], foot, P(0, 1, 0), new[] { 0f, 0f, 0.02f, 0f, 0.02f, 0.01f, 0.014f, 0.014f, 0f, 0.014f }, 12);
                }
            TwoHandleFaucet(f, P(0f, 0.87f, 0.045f), 0.15f, 0.11f, false);
            var trap = new List<Vector3> { P(0f, 0.505f, zc + 0.02f), P(0f, 0.36f, zc + 0.02f) };
            Arc(trap, P(0f, 0.36f, zc - 0.03f), P(0, 0, 1), P(0, -1, 0), 0.05f, 0f, 180f, 10);
            var tail = Smooth(new[] { P(0f, 0.36f, zc - 0.08f), P(0f, 0.43f, zc - 0.08f), P(0f, 0.43f, 0f) }, 0.04f);
            trap.AddRange(tail);
            Pipe(f["pvc"], trap, 0.019f, 0.019f, 12);
            Pipe(f["pvc"], new[] { P(0f, 0.375f, zc + 0.02f), P(0f, 0.395f, zc + 0.02f) }, 0.025f, 0.025f, 12, true, true);   // slip nut
            Revolve(f["chrome"], P(0f, 0.43f, 0f), P(0, 0, 1), new[] { 0.04f, 0f, 0.038f, 0.004f, 0.02f, 0.008f }, 16);
            return f;
        }

        /// <summary>Two-piece toilet, elongated bowl: length = wall to the front of the bowl. valveSide = which side (in x) the
        /// supply stop is on.</summary>
        public static FxModel Toilet(float length, int valveSide)
        {
            var f = new FxModel();
            const int S = 40;
            float bz = (length - 0.2f) / 2f, zr = 0.2f + bz;
            var pc = f["porcelain"];
            var foot = Ring(0f, 0.036f, zr - 0.07f, 0.112f, bz * 0.86f, 3.2f, S);
            Grid(pc, new List<Vector3[]>
            {
                Ring(0f, 0f, zr - 0.07f, 0.112f, bz * 0.86f, 3.2f, S),
                Ring(0f, 0.03f, zr - 0.07f, 0.112f, bz * 0.86f, 3.2f, S),
                foot,
                Ring(0f, 0.044f, zr - 0.07f, 0.094f, bz * 0.82f, 3f, S),
                Ring(0f, 0.13f, zr - 0.06f, 0.09f, bz * 0.82f, 2.8f, S),
                Ring(0f, 0.21f, zr - 0.045f, 0.105f, bz * 0.86f, 2.6f, S),
                Ring(0f, 0.29f, zr - 0.02f, 0.145f, bz * 0.93f, 2.4f, S),
                Ring(0f, 0.35f, zr - 0.005f, 0.176f, bz * 0.985f, 2.4f, S),
                Ring(0f, 0.378f, zr, 0.186f, bz, 2.4f, S),
                Ring(0f, 0.388f, zr, 0.187f, bz, 2.4f, S),
                Ring(0f, 0.393f, zr, 0.183f, bz - 0.004f, 2.4f, S),
                Ring(0f, 0.393f, zr + 0.005f, 0.135f, bz - 0.055f, 2.3f, S),
                Ring(0f, 0.37f, zr + 0.005f, 0.128f, bz - 0.062f, 2.3f, S),
                Ring(0f, 0.29f, zr, 0.105f, bz - 0.09f, 2.2f, S),
                Ring(0f, 0.2f, zr - 0.01f, 0.06f, bz - 0.15f, 2f, S),
                Point(P(0f, 0.17f, zr - 0.01f), S),
            });
            Slab(pc, 0f, 0.125f, 0.19f, 0.115f, 5f, 0.3f, 0.4f, 0.01f, S, true);   // the deck the tank sits on
            // tank and lid
            Grid(pc, new List<Vector3[]>
            {
                Point(P(0f, 0.4f, 0.11f), S),
                Ring(0f, 0.4f, 0.11f, 0.195f, 0.075f, 6f, S),
                Ring(0f, 0.41f, 0.11f, 0.21f, 0.086f, 6f, S),
                Ring(0f, 0.435f, 0.11f, 0.216f, 0.091f, 6f, S),
                Ring(0f, 0.745f, 0.11f, 0.225f, 0.095f, 6f, S),
            });
            Slab(pc, 0f, 0.11f, 0.233f, 0.103f, 6f, 0.742f, 0.778f, 0.008f, S, true);
            // trip lever on the front of the tank
            var ch = f["chrome"];
            int lv = -valveSide;
            Pipe(ch, new[] { P(lv * 0.15f, 0.69f, 0.198f), P(lv * 0.15f, 0.69f, 0.217f) }, 0.0115f, 0.0115f, 12, false, true);
            Pipe(ch, new[] { P(lv * 0.15f, 0.69f, 0.2145f), P(lv * 0.125f, 0.686f, 0.2165f), P(lv * 0.095f, 0.676f, 0.2165f) }, 0.0055f, 0.0045f, 8, true, true);
            // seat, closed lid, hinges
            var st = f["seat"];
            Slab(st, 0f, zr - 0.004f, 0.189f, bz + 0.004f, 2.4f, 0.394f, 0.41f, 0.006f, S, true);
            Slab(st, 0f, zr - 0.003f, 0.185f, bz + 0.002f, 2.4f, 0.4115f, 0.424f, 0.007f, S, true, 0.006f);
            foreach (int sx in new[] { -1, 1 })
            {
                Pipe(st, new[] { P(sx * 0.05f, 0.413f, 0.223f), P(sx * 0.1f, 0.413f, 0.223f) }, 0.011f, 0.011f, 10, true, true);
                Revolve(st, P(sx * 0.103f, 0.036f, zr - 0.07f), P(0, 1, 0), new[] { 0.013f, 0f, 0.013f, 0.006f, 0.009f, 0.012f, 0f, 0.014f }, 12);   // bolt cap
            }
            // supply stop on the wall and the braided line up to the tank
            float vx = valveSide * 0.235f;
            var at = P(vx, 0.16f, 0f); var n = P(0, 0, 1);
            Revolve(ch, at, n, new[] { 0.028f, 0f, 0.026f, 0.004f, 0.012f, 0.008f, 0.008f, 0.008f, 0.008f, 0.04f, 0.013f, 0.04f, 0.013f, 0.062f, 0.008f, 0.062f, 0.008f, 0.066f }, 14);
            Revolve(ch, at + n * 0.066f, n, new[] { 0f, 0f, 0.019f, 0f, 0.019f, 0.009f, 0f, 0.011f }, 6);   // six-sided handle
            Cyl(ch, at + P(0, 0.008f, 0.05f), at + P(0, 0.035f, 0.05f), 0.007f, 10);
            var line = Smooth(new[] { at + P(0, 0.035f, 0.05f), at + P(0, 0.14f, 0.055f), P(valveSide * 0.17f, 0.36f, 0.095f), P(valveSide * 0.165f, 0.405f, 0.1f) }, 0.06f, 6);
            Pipe(f["braid"], line, 0.0055f, 0.0055f, 8);
            Cyl(ch, P(valveSide * 0.165f, 0.385f, 0.099f), P(valveSide * 0.165f, 0.402f, 0.1f), 0.009f, 6);   // coupling nut
            return f;
        }

        /// <summary>Alcove bathtub, hollow: w long (x), d front to back (z), h high. drain = which end (in x) has the drain and
        /// overflow; the spout, valve and shower head go on that end wall, or on the back wall when onBack.</summary>
        public static FxModel Bathtub(float w, float d, float h, int drain, bool onBack)
        {
            var f = new FxModel();
            const int S = 48;
            const float rim = 0.075f, depth = 0.37f;
            float A = w / 2f, B = d / 2f, zc = B, s = drain >= 0 ? 1f : -1f;
            float a0 = A - rim - 0.008f, b0 = B - rim - 0.008f;
            Vector3[] In(float t, float n, float shrink = 0f) =>
                Ring(s * 0.085f * t, h - 0.012f - (depth - 0.012f) * t, zc, a0 - 0.1f * t - shrink, b0 - 0.035f * t - shrink, n, S);
            float floorY = h - depth;
            var top = Ring(0f, h, zc, A - 0.006f, B - 0.006f, 20f, S);
            Grid(f["porcelain"], new List<Vector3[]>
            {
                Ring(0f, 0f, zc, A, B, 20f, S),
                Ring(0f, h - 0.008f, zc, A, B, 20f, S),
                top, top,
                Ring(0f, h, zc, A - rim, B - rim, 6f, S),
                In(0f, 6f), In(0.3f, 6f), In(0.6f, 5.5f), In(0.85f, 5.5f),
                Ring(s * 0.085f, floorY + 0.022f, zc, a0 - 0.106f, b0 - 0.04f, 5f, S),
                Ring(s * 0.085f, floorY + 0.006f, zc, a0 - 0.125f, b0 - 0.06f, 4.5f, S),
                Ring(s * 0.085f, floorY, zc, a0 - 0.16f, b0 - 0.095f, 4f, S),
                Point(P(s * 0.085f, floorY - 0.003f, zc), S),
            });
            float dx = s * (0.085f + a0 - 0.16f - 0.1f);
            Drain(f, P(dx, floorY - 0.0015f, zc), 0.036f, true);
            // overflow plate on the drain-end wall of the basin
            float tO = 0.1f / depth, xw = s * (0.085f * tO + a0 - 0.1f * tO);
            var inN = P(-s, 0, 0);
            Revolve(f["chrome"], P(xw + s * 0.006f, h - 0.11f, zc), inN, new[] { 0.038f, 0f, 0.038f, 0.008f, 0.031f, 0.012f, 0f, 0.013f }, 20);
            Pipe(f["chrome"], new[] { P(xw - s * 0.005f, h - 0.11f, zc), P(xw - s * 0.012f, h - 0.125f, zc) }, 0.005f, 0.004f, 8, true, true);
            // wall trim: spout, valve, shower head
            Vector3 n, at;
            if (onBack) { n = P(0, 0, 1); at = P(s * (A - 0.28f), 0f, 0.012f); }
            else { n = inN; at = P(s * A, 0f, zc); }
            TubSpout(f, at + P(0, h + 0.1f, 0), n);
            ValveTrim(f, at + P(0, h + 0.5f, 0), n);
            ShowerHead(f, at + P(0, 1.98f, 0), n);
            return f;
        }

        /// <summary>Shower pan with a curb all round and a center drain, plus valve trim and shower head on the back wall.</summary>
        public static FxModel ShowerPan(float w, float d)
        {
            var f = new FxModel();
            const int S = 48;
            float A = w / 2f, B = d / 2f;
            var top = Ring(0f, 0.08f, B, A - 0.006f, B - 0.006f, 20f, S);
            Grid(f["porcelain"], new List<Vector3[]>
            {
                Ring(0f, 0f, B, A, B, 20f, S),
                Ring(0f, 0.073f, B, A, B, 20f, S),
                top, top,
                Ring(0f, 0.08f, B, A - 0.05f, B - 0.05f, 12f, S),
                Ring(0f, 0.074f, B, A - 0.058f, B - 0.058f, 12f, S),
                Ring(0f, 0.045f, B, A - 0.07f, B - 0.07f, 10f, S),
                Ring(0f, 0.036f, B, A - 0.095f, B - 0.095f, 8f, S),
                Ring(0f, 0.026f, B, 0.052f, 0.052f, 2f, S),
            });
            var c = P(0f, 0.026f, B);
            Revolve(f["chrome"], c, P(0, 1, 0), new[] { 0.052f, -0.001f, 0.052f, 0.002f, 0.046f, 0.0035f, 0f, 0.0035f }, 24);
            for (int i = -2; i <= 2; i++)
            {
                float half = Mathf.Sqrt(0.04f * 0.04f - i * 0.013f * i * 0.013f);
                Box(f["dark"], P(-half, 0.029f, B + i * 0.013f - 0.0025f), P(half, 0.0298f, B + i * 0.013f + 0.0025f));
            }
            var n = P(0, 0, 1);
            ValveTrim(f, P(0f, 1.1f, 0.006f), n);
            ShowerHead(f, P(0f, 1.98f, 0.006f), n);
            return f;
        }
    }
    // </fxgeo>
}
