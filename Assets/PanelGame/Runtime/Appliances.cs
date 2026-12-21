// v1.15: real appliances, beds, cabinets, TVs and doors. Same idea as Fixtures.cs (v1.14): each piece is a proper mesh
// built from real US sizes instead of a few flat boxes, so a refrigerator has doors with gaps, gaskets and handles, a
// range has an oven door with a window and a glass cooktop with burner rings, a bed has a mattress, a draped duvet and
// pillow-shaped pillows, and a cabinet run has shaker doors, drawer fronts and pulls.
//
// How it is put together:
//   * ApGeo (bottom half of this file) is plain geometry on top of FxGeo's rings, lofts and revolves. Nothing from Unity
//     but Vector3/Vector2/Mathf, so the shapes can be rendered and checked outside the editor.
//   * Each piece is modeled in its own frame: x along the wall, y up from the floor, z out from the wall into the room
//     (z = 0 is the back). One mesh per material group, cached by its parameters in Fixtures.cs's fxMeshes.
//   * The builders place a piece against a wall side (Room, Side, along, inset) or at a world point with the side it
//     backs onto (the ...At form). They add no colliders; with solid = true they add the walk-collision rectangle the
//     old boxes had.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        /// <summary>The material for one group of an appliance / furniture model. a and b are the caller's two materials
        /// (cabinet + countertop, or the quilt).</summary>
        Material ApMat(string group, Material a, Material b)
        {
            switch (group)
            {
                case "ss": return steel;
                case "chrome": return FxChrome;
                case "side": return HMat("appliance side", new Color(0.33f, 0.34f, 0.36f), 0.35f, 0.5f);
                case "black": return glassDark;
                case "screen": return glassDark;
                case "kick": return black;
                case "tvbody": return HMat("tv body", new Color(0.035f, 0.035f, 0.04f), 0.1f, 0.55f);
                case "white": return HMat("appliance white", new Color(0.95f, 0.95f, 0.94f), 0.1f, 0.7f);
                case "ctrl": return HMat("control panel", new Color(0.8f, 0.8f, 0.8f), 0.4f, 0.6f);
                case "glass": return HMat("washer door", new Color(0.25f, 0.28f, 0.32f), 0.4f, 0.9f);
                case "rubber": return HMat("gasket", new Color(0.16f, 0.16f, 0.17f), 0f, 0.25f);
                case "burner": return HMat("burner ring", new Color(0.2f, 0.2f, 0.21f), 0f, 0.35f);
                case "display": return HMat("appliance display", new Color(0.02f, 0.06f, 0.09f), 0.1f, 0.9f);
                case "cab": return a != null ? a : wWhite;
                case "counter": return b != null ? b : granite;
                case "wood": return wDark;
                case "bedding": return bedding;
                case "quilt": return a != null ? a : fabricBlue;
                case "door": return HMat("door", new Color(0.96f, 0.96f, 0.94f), 0f, 0.45f);
                case "nickel": return HMat("brushed nickel", new Color(0.72f, 0.72f, 0.7f), 0.85f, 0.6f);
                default: return steel;
            }
        }

        /// <summary>Puts a model in the room at a room-local position and rotation (model +z = rot's forward).</summary>
        GameObject ApPlace(Room r, string name, string key, Func<FxModel> build, Vector3 pos, Quaternion rot, Material a = null, Material b = null)
        {
            if (!fxMeshes.TryGetValue(key, out var parts) || parts.Length == 0 || parts[0].Value == null)
            {
                if (fxMeshes.Count > 300) fxMeshes.Clear();
                var model = build();
                var list = new List<KeyValuePair<string, Mesh>>();
                foreach (var g in model.Groups)
                {
                    if (g.Value.T.Count == 0) continue;
                    var mesh = new Mesh { name = key + " " + g.Key };
                    if (g.Value.V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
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
            rootGo.transform.localPosition = pos;
            rootGo.transform.localRotation = rot;
            foreach (var p in parts)
            {
                var go = new GameObject(name + " " + p.Key);
                go.layer = r.Layer;
                go.transform.SetParent(rootGo.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = p.Value;
                go.AddComponent<MeshRenderer>().sharedMaterial = ApMat(p.Key, a, b);
            }
            return rootGo;
        }

        /// <summary>Back-center on the floor at world (x, z), backing onto side back; y = height of the model's y = 0 above the floor.</summary>
        GameObject ApPlace(Room r, string name, string key, Func<FxModel> build, float x, float z, Side back, Material a = null, Material b = null, float y = 0f) =>
            ApPlace(r, name, key, build, new Vector3(x, FloorY + y, z), Quaternion.LookRotation(Inward(back), Vector3.up), a, b);

        // ---------- refrigerator ----------

        /// <summary>A French-door refrigerator (two doors over a freezer drawer) against side s, centered at a, its back
        /// inset from the wall line. w wide, d deep to the door fronts (handles stand 5 cm further out), h high.
        /// Replaces "Fridge", "Fridge seam", "Freezer seam" and "Fridge handle".</summary>
        GameObject RefrigeratorReal(Room r, Side s, float a, float inset, float w = 0.88f, float d = 0.76f, float h = 1.78f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return RefrigeratorRealAt(r, p.x, p.z, s, w, d, h, solid);
        }

        GameObject RefrigeratorRealAt(Room r, float x, float z, Side back, float w = 0.88f, float d = 0.76f, float h = 1.78f, bool solid = true)
        {
            var go = ApPlace(r, "Fridge", FxKey("ap fridge", w, d, h), () => ApGeo.Refrigerator(w, d, h), x, z, back);
            if (solid) FxSolid(x, z, back, w, 0f, d);
            return go;
        }

        // ---------- range ----------

        /// <summary>A slide-in electric range against side s: glass cooktop with four burner rings, front knobs, oven door
        /// with a window and a bar handle, storage drawer. h = cooktop height. Replaces "Range", "Cooktop", "Oven window".</summary>
        GameObject RangeReal(Room r, Side s, float a, float inset, float w = 0.76f, float d = 0.66f, float h = 0.92f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return RangeRealAt(r, p.x, p.z, s, w, d, h, solid);
        }

        GameObject RangeRealAt(Room r, float x, float z, Side back, float w = 0.76f, float d = 0.66f, float h = 0.92f, bool solid = true)
        {
            var go = ApPlace(r, "Range", FxKey("ap range", w, d, h), () => ApGeo.Range(w, d, h), x, z, back);
            if (solid) FxSolid(x, z, back, w, 0f, d);
            return go;
        }

        // ---------- over-the-range microwave ----------

        /// <summary>An over-the-range microwave on the wall of side s: yCenter = its center above the floor (the old OnWall
        /// y), w x h x d. inset = the wall face (WallT). Replaces "Microwave" and "Microwave door".</summary>
        GameObject MicrowaveReal(Room r, Side s, float a, float yCenter = 1.62f, float w = 0.76f, float h = 0.42f, float d = 0.38f, float inset = WallT)
        {
            var p = WP(r, s, a, 0f, inset);
            return MicrowaveRealAt(r, p.x, p.z, s, yCenter, w, h, d);
        }

        GameObject MicrowaveRealAt(Room r, float x, float z, Side back, float yCenter = 1.62f, float w = 0.76f, float h = 0.42f, float d = 0.38f) =>
            ApPlace(r, "Microwave", FxKey("ap otr", w, h, d), () => ApGeo.Microwave(w, h, d), x, z, back, null, null, yCenter - h / 2f);

        // ---------- dishwasher ----------

        /// <summary>A built-in dishwasher module in a base cabinet run against side s: stainless door with a bar handle and
        /// a control strip, toe kick, and (when top is given) its own piece of countertop. inset = the back of the run.
        /// The cabinet run must leave a w-wide opening for it. Replaces the "Dishwasher" plate.</summary>
        GameObject DishwasherReal(Room r, Side s, float a, float inset, Material top, float w = 0.6f, float counterDepth = 0.65f, float cabDepth = 0.6f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return DishwasherRealAt(r, p.x, p.z, s, top, w, counterDepth, cabDepth, solid);
        }

        GameObject DishwasherRealAt(Room r, float x, float z, Side back, Material top, float w = 0.6f, float counterDepth = 0.65f, float cabDepth = 0.6f, bool solid = true)
        {
            bool withTop = top != null;
            var go = ApPlace(r, "Dishwasher", FxKey("ap dw", w, counterDepth, cabDepth, withTop ? 1 : 0), () => ApGeo.Dishwasher(w, counterDepth, cabDepth, withTop), x, z, back, null, top);
            if (solid) FxSolid(x, z, back, w, 0f, cabDepth);
            return go;
        }

        // ---------- washer and dryer ----------

        /// <summary>A front-load washer (or dryer) against side s: round door with a glass bowl, control panel with a knob
        /// and display, detergent drawer (washer), feet. Replaces the "Washer"/"Dryer" box, its " door" and " controls".</summary>
        GameObject WasherReal(Room r, Side s, float a, float inset, bool dryer = false, float w = 0.69f, float d = 0.7f, float h = 0.98f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return WasherRealAt(r, p.x, p.z, s, dryer, w, d, h, solid);
        }

        GameObject WasherRealAt(Room r, float x, float z, Side back, bool dryer = false, float w = 0.69f, float d = 0.7f, float h = 0.98f, bool solid = true)
        {
            var go = ApPlace(r, dryer ? "Dryer" : "Washer", FxKey("ap washer", w, d, h, dryer ? 1 : 0), () => ApGeo.Washer(w, d, h, dryer), x, z, back);
            if (solid) FxSolid(x, z, back, w, 0f, d);
            return go;
        }

        // ---------- bed ----------

        /// <summary>Same meaning as the old Bed(r, x, z, width, length, alongZ, headSign, cover): (x, z) is the middle of
        /// the mattress, the headboard is toward headSign along x (or along z when alongZ). width picks the size (1.0 twin,
        /// 1.37 full, 1.55 queen, 1.93 king); cover is the quilt's material. Wooden frame with a paneled headboard,
        /// rounded mattress, a duvet draped over the foot two thirds, one or two pillows.</summary>
        GameObject BedReal(Room r, float x, float z, float width, float length, bool alongZ, int headSign, Material cover, bool solid = true)
        {
            int hs = headSign >= 0 ? 1 : -1;
            Side back = alongZ ? (hs > 0 ? Side.N : Side.S) : (hs > 0 ? Side.E : Side.W);
            float off = length / 2f + ApGeo.BedHead;
            return BedRealAt(r, alongZ ? x : x + hs * off, alongZ ? z + hs * off : z, back, width, length, cover, solid);
        }

        /// <summary>A bed with its headboard against side s, centered at a; inset = the wall face (WallT).</summary>
        GameObject BedReal(Room r, Side s, float a, float inset, float width, float length, Material cover, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return BedRealAt(r, p.x, p.z, s, width, length, cover, solid);
        }

        /// <summary>(x, z) is the middle of the headboard's back; the bed runs out from side back.</summary>
        GameObject BedRealAt(Room r, float x, float z, Side back, float width, float length, Material cover, bool solid = true)
        {
            var go = ApPlace(r, "Bed", FxKey("ap bed", width, length), () => ApGeo.Bed(width, length), x, z, back, cover);
            if (solid) FxSolid(x, z, back, width, ApGeo.BedHead, ApGeo.BedHead + length);
            return go;
        }

        // ---------- TV ----------

        /// <summary>A flat-panel TV on the wall of side s: same meaning as the old Tv(r, s, along, y, w), y = center above
        /// the floor, w = width (16:9). With onStand it sits on two feet instead of a wall bracket (y is still its center),
        /// standing off the wall by standOff.</summary>
        GameObject TvReal(Room r, Side s, float along, float y, float w, bool onStand = false, float standOff = 0.12f, float inset = WallT)
        {
            var p = WP(r, s, along, 0f, inset + (onStand ? standOff : 0f));
            return TvRealAt(r, p.x, p.z, s, y, w, onStand);
        }

        GameObject TvRealAt(Room r, float x, float z, Side back, float y, float w, bool onStand = false) =>
            ApPlace(r, "TV", FxKey("ap tv", w, onStand ? 1 : 0), () => ApGeo.Tv(w, onStand), x, z, back, null, null, y);

        // ---------- kitchen cabinets ----------

        /// <summary>A run of base cabinets against side s, centered at a, w long: shaker doors with a drawer front over each,
        /// pulls, toe kick, and (when top is given) the countertop with an eased front edge. inset = the back of the run.
        /// Heights match KitchenSinkReal (counter top at 0.91). backsplash adds a 10 cm lip of the countertop material
        /// (leave it off where the wall is tiled). Replaces "Base cabinets", "Toe kick", "Countertop", "Cabinet seam".</summary>
        GameObject BaseCabinetsReal(Room r, Side s, float a, float inset, float w, Material cabinet, Material top, float counterDepth = 0.65f, float cabDepth = 0.6f, bool backsplash = false, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return BaseCabinetsRealAt(r, p.x, p.z, s, w, cabinet, top, counterDepth, cabDepth, backsplash, solid);
        }

        GameObject BaseCabinetsRealAt(Room r, float x, float z, Side back, float w, Material cabinet, Material top, float counterDepth = 0.65f, float cabDepth = 0.6f, bool backsplash = false, bool solid = true)
        {
            bool withTop = top != null;
            var go = ApPlace(r, "Base cabinets", FxKey("ap base", w, counterDepth, cabDepth, withTop ? 1 : 0, backsplash ? 1 : 0),
                () => ApGeo.BaseCabinets(w, counterDepth, cabDepth, withTop, backsplash), x, z, back, cabinet, top);
            if (solid) FxSolid(x, z, back, w, 0f, cabDepth);
            return go;
        }

        /// <summary>Just a piece of countertop (over a range gap, an appliance, a filler): w long, depth deep, top at 0.91.</summary>
        GameObject CountertopReal(Room r, Side s, float a, float inset, float w, Material top, float depth = 0.65f, bool backsplash = false)
        {
            var p = WP(r, s, a, 0f, inset);
            return CountertopRealAt(r, p.x, p.z, s, w, top, depth, backsplash);
        }

        GameObject CountertopRealAt(Room r, float x, float z, Side back, float w, Material top, float depth = 0.65f, bool backsplash = false) =>
            ApPlace(r, "Countertop", FxKey("ap counter", w, depth, backsplash ? 1 : 0), () => ApGeo.Countertop(w, depth, backsplash), x, z, back, null, top);

        /// <summary>A run of wall cabinets on side s: same meaning as the old OnWall(r, s, "Upper cabinets", a, yCenter, w,
        /// h, depth, mat). Shaker doors with pulls at the bottom corners. inset = the wall face (WallT).</summary>
        GameObject UpperCabinetsReal(Room r, Side s, float a, float yCenter, float w, float h, float depth, Material cabinet, float inset = WallT)
        {
            var p = WP(r, s, a, 0f, inset);
            return UpperCabinetsRealAt(r, p.x, p.z, s, yCenter, w, h, depth, cabinet);
        }

        GameObject UpperCabinetsRealAt(Room r, float x, float z, Side back, float yCenter, float w, float h, float depth, Material cabinet) =>
            ApPlace(r, "Upper cabinets", FxKey("ap upper", w, h, depth), () => ApGeo.UpperCabinets(w, h, depth), x, z, back, cabinet, null, yCenter - h / 2f);

        /// <summary>A kitchen island in front of side s's counter run: same meaning as the old G(r, s, "Island", a, inset, w,
        /// 0.9, ...) boxes. The cabinet (w x d) starts inset from the wall line; its doors face the wall (the cook's side),
        /// and the top (topD deep, 5 cm longer at each end) overhangs the far side for the stools.
        /// Replaces "Island", "Island toe kick" and "Island top".</summary>
        GameObject IslandReal(Room r, Side s, float a, float inset, float w, Material cabinet, Material top, float d = 0.9f, float topD = 1.1f, bool solid = true)
        {
            var p = WP(r, s, a, 0f, inset);
            return IslandRealAt(r, p.x, p.z, s, w, cabinet, top, d, topD, solid);
        }

        /// <summary>(x, z) is the middle of the island's door-side edge; doorSide is the wall side those doors face.</summary>
        GameObject IslandRealAt(Room r, float x, float z, Side doorSide, float w, Material cabinet, Material top, float d = 0.9f, float topD = 1.1f, bool solid = true)
        {
            var far = new Vector3(x, 0f, z) + Inward(doorSide) * d;   // the model's back is the stool side
            var go = ApPlace(r, "Island", FxKey("ap island", w, d, topD), () => ApGeo.Island(w, d, topD),
                new Vector3(far.x, FloorY, far.z), Quaternion.LookRotation(-Inward(doorSide), Vector3.up), cabinet, top);
            if (solid) FxSolid(x, z, doorSide, w, 0f, d);
            return go;
        }

        // ---------- interior door leaf ----------

        /// <summary>A six-panel interior door standing open at a right angle to the wall of side s (how DecorateOpening
        /// shows it): along = where the old "Door" box was along the wall, out = WallT + 0.43 (the middle of the leaf out
        /// from the wall line), w x h the leaf. Lever handles both sides near the free edge.
        /// Replaces the "Door" box and its "Knob"; adds no walk rectangle (the caller keeps its own).</summary>
        GameObject DoorLeafReal(Room r, Side s, float along, float out_ = WallT + 0.43f, float w = 0.86f, float h = 2.03f)
        {
            var p = WP(r, s, along, 0f, out_);
            var rot = Quaternion.LookRotation(Vector3.Cross(Inward(s), Vector3.up), Vector3.up);   // model +x = out from the wall
            return ApPlace(r, "Door", FxKey("ap door", w, h), () => ApGeo.DoorLeaf(w, h), new Vector3(p.x, FloorY, p.z), rot);
        }
    }

    // <apgeo>
    /// <summary>Plain geometry for appliances, beds and cabinets, built on FxGeo's primitives (same winding rules).</summary>
    internal static class ApGeo
    {
        const float Pi = 3.14159265f;
        /// <summary>Headboard thickness plus the gap to the mattress: the mattress starts this far from the bed's back.</summary>
        public const float BedHead = 0.06f;
        const float CounterTop = 0.91f, CounterTh = 0.04f;

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        static float Lerp(float a, float b, float t) => a + (b - a) * Mathf.Clamp(t, 0f, 1f);
        static float Smooth01(float t) { t = Mathf.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }

        static Vector3[] Point(Vector3 p, int n)
        {
            var r = new Vector3[n];
            for (int i = 0; i < n; i++) r[i] = p;
            return r;
        }

        static void Cyl(FxMesh m, Vector3 a, Vector3 b, float r, int segs = 12) => FxGeo.Pipe(m, new[] { a, b }, r, r, segs, true, true);

        /// <summary>A rounded rectangle as a ring: center c, half sizes a along e1 and b along e2, corner radius rc.
        /// Points run from +e1 toward +e2, 4 (cs + 1) of them.</summary>
        static Vector3[] RRing(Vector3 c, Vector3 e1, Vector3 e2, float a, float b, float rc, int cs)
        {
            a = Mathf.Max(a, 1e-5f); b = Mathf.Max(b, 1e-5f);
            rc = Mathf.Clamp(rc, 0f, Mathf.Min(a, b));
            var p = new Vector3[4 * (cs + 1)];
            int k = 0;
            for (int q = 0; q < 4; q++)
            {
                float sx = q == 0 || q == 3 ? 1f : -1f, sy = q < 2 ? 1f : -1f;
                for (int i = 0; i <= cs; i++)
                {
                    float t = (q * 90f + 90f * i / cs) * Pi / 180f;
                    p[k++] = c + e1 * (sx * (a - rc) + rc * Mathf.Cos(t)) + e2 * (sy * (b - rc) + rc * Mathf.Sin(t));
                }
            }
            return p;
        }

        /// <summary>A box with rounded edges, lofted along axis (0 = x, 1 = y, 2 = z). rc rounds the four edges that run
        /// along the axis; r rounds the edges around the high end (and the low end with roundLo). capLo = close the low
        /// end (leave it off where it sits on something).</summary>
        public static void RBox(FxMesh m, Vector3 lo, Vector3 hi, float r, int axis = 1, float rc = -1f, bool roundLo = false, bool roundHi = true, bool capLo = true, int cs = 3)
        {
            Vector3 e1, e2, up;
            float a, b, h0, h1;
            var c = (lo + hi) * 0.5f;
            if (axis == 1) { e1 = P(1, 0, 0); e2 = P(0, 0, 1); up = P(0, 1, 0); a = (hi.x - lo.x) / 2f; b = (hi.z - lo.z) / 2f; h0 = lo.y; h1 = hi.y; c.y = 0f; }
            else if (axis == 2) { e1 = P(0, 1, 0); e2 = P(1, 0, 0); up = P(0, 0, 1); a = (hi.y - lo.y) / 2f; b = (hi.x - lo.x) / 2f; h0 = lo.z; h1 = hi.z; c.z = 0f; }
            else { e1 = P(0, 0, 1); e2 = P(0, 1, 0); up = P(1, 0, 0); a = (hi.z - lo.z) / 2f; b = (hi.y - lo.y) / 2f; h0 = lo.x; h1 = hi.x; c.x = 0f; }
            if (rc < 0f) rc = r;
            float lim = Mathf.Min(Mathf.Min(a, b), (h1 - h0) / (roundLo && roundHi ? 2f : 1f)) * 0.98f;
            r = Mathf.Min(r, lim); rc = Mathf.Min(rc, Mathf.Min(a, b) * 0.98f);
            int n = 4 * (cs + 1);
            var rows = new List<Vector3[]>();
            Vector3[] R(float h, float inset) => RRing(c + up * h, e1, e2, a - inset, b - inset, Mathf.Max(rc - inset, 0.0004f), cs);
            if (roundLo && r > 1e-5f)
            {
                if (capLo) rows.Add(Point(c + up * h0, n));
                for (int k = cs; k >= 0; k--)
                {
                    float f = k * Pi / (2f * cs);
                    rows.Add(R(h0 + r - r * Mathf.Sin(f), r * (1f - Mathf.Cos(f))));
                }
            }
            else
            {
                if (capLo) { rows.Add(Point(c + up * h0, n)); rows.Add(R(h0, 0f)); }
                rows.Add(R(h0, 0f));
            }
            if (roundHi && r > 1e-5f)
            {
                for (int k = 0; k <= cs; k++)
                {
                    float f = k * Pi / (2f * cs);
                    rows.Add(R(h1 - r + r * Mathf.Sin(f), r * (1f - Mathf.Cos(f))));
                }
                rows.Add(Point(c + up * h1, n));
            }
            else { rows.Add(R(h1, 0f)); rows.Add(R(h1, 0f)); rows.Add(Point(c + up * h1, n)); }
            FxGeo.Grid(m, rows);
        }

        /// <summary>Texture coordinates in meters, picked by which way each vertex faces.</summary>
        static void BoxMap(FxMesh m, float scale = 1f)
        {
            for (int i = 0; i < m.V.Count; i++)
            {
                Vector3 n = m.N[i], p = m.V[i];
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                m.UV[i] = ay >= ax && ay >= az ? new Vector2(p.x, p.z) * scale : ax >= az ? new Vector2(p.z, p.y) * scale : new Vector2(p.x, p.y) * scale;
            }
        }

        static void Box(FxMesh m, float x0, float y0, float z0, float x1, float y1, float z1) =>
            FxGeo.Box(m, P(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1)), P(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1)));

        /// <summary>A shaker door or drawer front: a recessed flat panel inside a raised frame fw wide. z0 = the cabinet
        /// face it sits on, zf = its front face (zf may be less than z0 for a front that faces -z).</summary>
        static void Shaker(FxMesh m, float x0, float x1, float y0, float y1, float z0, float zf, float fw)
        {
            fw = Mathf.Min(fw, Mathf.Min(x1 - x0, y1 - y0) * 0.3f);
            Box(m, x0 + fw, y0 + fw, z0, x1 - fw, y1 - fw, z0 + (zf - z0) * 0.5f);
            Box(m, x0, y0, z0, x0 + fw, y1, zf);
            Box(m, x1 - fw, y0, z0, x1, y1, zf);
            Box(m, x0 + fw, y0, z0, x1 - fw, y0 + fw, zf);
            Box(m, x0 + fw, y1 - fw, z0, x1 - fw, y1, zf);
        }

        /// <summary>A bar handle from a to b standing off by o (two posts and the bar, which runs 15 mm past each post).</summary>
        static void Bar(FxMesh m, Vector3 a, Vector3 b, Vector3 o, float r = 0.007f)
        {
            var d = (b - a).normalized * 0.015f;
            Cyl(m, a + o - d, b + o + d, r, 10);
            Cyl(m, a, a + o, r * 0.8f, 8);
            Cyl(m, b, b + o, r * 0.8f, 8);
        }

        /// <summary>A countertop slab from x0 to x1, z0 to z1, with eased long edges; ends square (so pieces butt) unless roundEnds.</summary>
        static void Slab(FxMesh m, float x0, float x1, float z0, float z1, float yTop, float th, bool roundEnds = false)
        {
            RBox(m, P(x0, yTop - th, z0), P(x1, yTop, z1), roundEnds ? 0.006f : 0f, 0, 0.006f, roundEnds, roundEnds);
        }

        /// <summary>Doors with a drawer front over each, between x0 and x1 on a cabinet face at z0 (fronts at zf).
        /// yTop = top of the cabinet box. Pulls go on "ss".</summary>
        static void Fronts(FxModel f, float x0, float x1, float yTop, float z0, float zf, bool drawers)
        {
            float w = x1 - x0, dir = zf >= z0 ? 1f : -1f;
            var cab = f["cab"]; var pull = f["ss"];
            if (w < 0.24f)
            {
                Box(cab, x0 + 0.002f, 0.12f, z0, x1 - 0.002f, yTop - 0.015f, zf);   // a filler strip
                return;
            }
            int n = Mathf.Max(1, Mathf.RoundToInt(w / 0.45f));
            float dw = w / n;
            float dTop = drawers ? yTop - 0.18f : yTop - 0.015f;
            for (int i = 0; i < n; i++)
            {
                float a = x0 + i * dw + 0.002f, b = x0 + (i + 1) * dw - 0.002f;
                Shaker(cab, a, b, 0.12f, dTop, z0, zf, 0.055f);
                bool right = n == 1 || i % 2 == 0;
                float px = right ? b - 0.0275f : a + 0.0275f;
                Bar(pull, P(px, dTop - 0.17f, zf), P(px, dTop - 0.07f, zf), P(0, 0, 0.026f * dir), 0.005f);
                if (!drawers) continue;
                Shaker(cab, a, b, yTop - 0.165f, yTop - 0.015f, z0, zf, 0.04f);
                float mx = (a + b) / 2f;
                Bar(pull, P(mx - 0.05f, yTop - 0.09f, zf), P(mx + 0.05f, yTop - 0.09f, zf), P(0, 0, 0.026f * dir), 0.005f);
            }
        }

        // ----- kitchen cabinets -----

        public static FxModel Countertop(float w, float cD, bool backsplash)
        {
            var f = new FxModel();
            Slab(f["counter"], -w / 2f, w / 2f, 0f, cD, CounterTop, CounterTh);
            if (backsplash) RBox(f["counter"], P(-w / 2f, CounterTop, 0f), P(w / 2f, CounterTop + 0.1f, 0.02f), 0f, 0, 0.004f, false, false);
            BoxMap(f["counter"]);
            return f;
        }

        public static FxModel BaseCabinets(float w, float cD, float cabD, bool withTop, bool backsplash)
        {
            var f = new FxModel();
            float yTop = CounterTop - CounterTh, zf = cabD - 0.018f;
            Box(f["cab"], -w / 2f, 0.1f, 0f, w / 2f, yTop, zf);
            Box(f["kick"], -w / 2f, 0f, 0f, w / 2f, 0.1f, cabD - 0.065f);
            Fronts(f, -w / 2f, w / 2f, yTop, zf, cabD, true);
            BoxMap(f["cab"]);
            if (withTop)
            {
                Slab(f["counter"], -w / 2f, w / 2f, 0f, cD, CounterTop, CounterTh);
                if (backsplash) RBox(f["counter"], P(-w / 2f, CounterTop, 0f), P(w / 2f, CounterTop + 0.1f, 0.02f), 0f, 0, 0.004f, false, false);
                BoxMap(f["counter"]);
            }
            return f;
        }

        /// <summary>Wall cabinets: y = 0 is their underside.</summary>
        public static FxModel UpperCabinets(float w, float h, float d)
        {
            var f = new FxModel();
            float zf = d - 0.018f;
            Box(f["cab"], -w / 2f, 0f, 0f, w / 2f, h, zf);
            int n = Mathf.Max(1, Mathf.RoundToInt(w / 0.42f));
            float dw = w / n, pl = Mathf.Min(0.1f, h * 0.3f);
            for (int i = 0; i < n; i++)
            {
                float a = -w / 2f + i * dw + 0.002f, b = -w / 2f + (i + 1) * dw - 0.002f;
                if (b - a < 0.2f) { Box(f["cab"], a, 0.003f, zf, b, h - 0.003f, d); continue; }
                Shaker(f["cab"], a, b, 0.003f, h - 0.003f, zf, d, 0.055f);
                bool right = n == 1 || i % 2 == 0;
                float px = right ? b - 0.0275f : a + 0.0275f;
                Bar(f["ss"], P(px, 0.05f, d), P(px, 0.05f + pl, d), P(0, 0, 0.026f), 0.005f);
            }
            BoxMap(f["cab"]);
            return f;
        }

        /// <summary>Island: z = 0 is the stool side of the cabinet box, doors on the +z side (z = d), the top overhangs toward -z.</summary>
        public static FxModel Island(float w, float d, float topD)
        {
            var f = new FxModel();
            const float yTop = 0.88f;
            float zf = d - 0.018f;
            Box(f["cab"], -w / 2f, 0.1f, 0f, w / 2f, yTop, zf);
            Box(f["kick"], -w / 2f + 0.03f, 0f, 0.03f, w / 2f - 0.03f, 0.1f, d - 0.065f);
            Fronts(f, -w / 2f, w / 2f, yTop, zf, d, true);
            // paneled back and ends
            int n = Mathf.Max(1, Mathf.RoundToInt(w / 0.6f));
            for (int i = 0; i < n; i++)
                Shaker(f["cab"], -w / 2f + i * w / n + 0.004f, -w / 2f + (i + 1) * w / n - 0.004f, 0.12f, yTop - 0.015f, 0f, -0.012f, 0.07f);
            BoxMap(f["cab"]);
            RBox(f["counter"], P(-w / 2f - 0.05f, yTop, -(topD - d)), P(w / 2f + 0.05f, yTop + CounterTh, d + 0.02f), 0.006f, 0, 0.006f, true, true);
            BoxMap(f["counter"]);
            return f;
        }

        // ----- appliances -----

        public static FxModel Refrigerator(float w, float d, float h)
        {
            var f = new FxModel();
            float zb = d - 0.072f;                       // back of the doors
            float yF = Mathf.Min(0.74f, h * 0.42f);      // top of the freezer drawer
            Box(f["side"], -w / 2f + 0.004f, 0.02f, 0f, w / 2f - 0.004f, h - 0.012f, zb - 0.004f);
            Box(f["rubber"], -w / 2f + 0.012f, 0.09f, zb - 0.004f, w / 2f - 0.012f, h - 0.02f, zb + 0.004f);
            // toe grille
            Box(f["kick"], -w / 2f + 0.01f, 0f, 0.04f, w / 2f - 0.01f, 0.082f, zb - 0.02f);
            for (int i = 0; i < 3; i++) Box(f["side"], -w / 2f + 0.03f, 0.018f + i * 0.02f, zb - 0.02f, w / 2f - 0.03f, 0.027f + i * 0.02f, zb - 0.014f);
            var ss = f["ss"];
            RBox(ss, P(-w / 2f, 0.088f, zb), P(w / 2f, yF - 0.004f, d), 0.012f, 2, 0.01f, false, true, false);
            RBox(ss, P(-w / 2f, yF + 0.004f, zb), P(-0.004f, h, d), 0.012f, 2, 0.01f, false, true, false);
            RBox(ss, P(0.004f, yF + 0.004f, zb), P(w / 2f, h, d), 0.012f, 2, 0.01f, false, true, false);
            // handles: a vertical bar on each door by the center gap, a horizontal one on the drawer
            var ch = f["chrome"];
            float y0 = yF + 0.16f, y1 = Mathf.Min(yF + 0.86f, h - 0.12f);
            foreach (int sx in new[] { -1, 1 })
                Bar(ch, P(sx * 0.05f, y0, d - 0.002f), P(sx * 0.05f, y1, d - 0.002f), P(0, 0, 0.05f), 0.011f);
            Bar(ch, P(-w * 0.3f, yF - 0.09f, d - 0.002f), P(w * 0.3f, yF - 0.09f, d - 0.002f), P(0, 0, 0.05f), 0.011f);
            // hinge caps
            foreach (int sx in new[] { -1, 1 })
                RBox(f["side"], P(sx * (w / 2f - 0.05f) - 0.04f, h - 0.012f, zb - 0.05f), P(sx * (w / 2f - 0.05f) + 0.04f, h + 0.012f, zb + 0.045f), 0.006f, 1, 0.012f, false, true, false);
            return f;
        }

        public static FxModel Range(float w, float d, float h)
        {
            var f = new FxModel();
            float zb = d - 0.045f;   // front of the body, back of the door
            Box(f["side"], -w / 2f, 0.07f, 0f, w / 2f, h - 0.012f, zb);
            Box(f["kick"], -w / 2f + 0.01f, 0f, 0.04f, w / 2f - 0.01f, 0.07f, zb - 0.03f);
            // glass cooktop with a stainless front lip, four burner rings
            RBox(f["black"], P(-w / 2f, h - 0.012f, 0f), P(w / 2f, h, d - 0.03f), 0.003f, 1, 0.006f, false, true, false);
            float bz0 = (d - 0.03f) * 0.27f, bz1 = (d - 0.03f) * 0.72f;
            var burners = new[] { (-w * 0.25f, bz1, 0.115f), (w * 0.25f, bz1, 0.085f), (-w * 0.25f, bz0, 0.085f), (w * 0.25f, bz0, 0.105f) };
            foreach (var (bx, bz, br) in burners)
            {
                var c = P(bx, h + 0.0008f, bz);
                FxGeo.Revolve(f["burner"], c, P(0, 1, 0), new[] { br, 0f, br - 0.006f, 0f }, 32);
                FxGeo.Revolve(f["burner"], c, P(0, 1, 0), new[] { br * 0.6f, 0f, br * 0.6f - 0.004f, 0f }, 28);
            }
            // control fascia with five knobs and a clock
            var ss = f["ss"];
            float fy0 = h - 0.105f, fy1 = h - 0.004f, fz = d - 0.012f;
            RBox(ss, P(-w / 2f, fy0, zb), P(w / 2f, fy1, fz), 0.006f, 2, 0.004f, false, true, false);
            float ky = (fy0 + fy1) / 2f - 0.004f;
            foreach (float kx in new[] { -0.4f, -0.28f, 0.28f, 0.4f })
            {
                var c = P(kx * w, ky, fz);
                FxGeo.Revolve(f["chrome"], c, P(0, 0, 1), new[] { 0.027f, 0f, 0.027f, 0.004f, 0.021f, 0.006f, 0.019f, 0.03f, 0.016f, 0.034f, 0f, 0.035f }, 20);
                Box(f["kick"], c.x - 0.002f, c.y + 0.004f, fz + 0.034f, c.x + 0.002f, c.y + 0.017f, fz + 0.0375f);
            }
            Box(f["display"], -0.075f, ky - 0.019f, fz, 0.075f, ky + 0.019f, fz + 0.003f);
            // oven door: stainless frame, dark window, bar handle
            float dy0 = 0.2f, dy1 = fy0 - 0.008f;
            RBox(ss, P(-w / 2f + 0.003f, dy0, zb), P(w / 2f - 0.003f, dy1, d - 0.006f), 0.008f, 2, 0.006f, false, true, false);
            float wy0 = dy0 + (dy1 - dy0) * 0.2f, wy1 = dy0 + (dy1 - dy0) * 0.72f;
            Box(f["black"], -w * 0.33f, wy0, d - 0.007f, w * 0.33f, wy1, d - 0.003f);
            Bar(f["chrome"], P(-w / 2f + 0.07f, dy1 - 0.045f, d - 0.008f), P(w / 2f - 0.07f, dy1 - 0.045f, d - 0.008f), P(0, 0, 0.05f), 0.011f);
            // storage drawer
            RBox(ss, P(-w / 2f + 0.003f, 0.075f, zb), P(w / 2f - 0.003f, dy0 - 0.008f, d - 0.008f), 0.006f, 2, 0.005f, false, true, false);
            return f;
        }

        /// <summary>Over-the-range microwave: y = 0 is its underside.</summary>
        public static FxModel Microwave(float w, float h, float d)
        {
            var f = new FxModel();
            float zb = d - 0.03f, vent = 0.052f, cw = Mathf.Min(0.19f, w * 0.27f);
            Box(f["side"], -w / 2f, 0f, 0f, w / 2f, h, zb);
            // vent grille along the top
            Box(f["kick"], -w / 2f + 0.006f, h - vent, zb, w / 2f - 0.006f, h - 0.004f, zb + 0.006f);
            for (int i = 0; i < 4; i++)
                Box(f["ss"], -w / 2f + 0.012f, h - vent + 0.005f + i * 0.011f, zb + 0.004f, w / 2f - 0.012f, h - vent + 0.011f + i * 0.011f, zb + 0.014f);
            // door with its window
            float dx1 = w / 2f - cw - 0.003f;
            RBox(f["ss"], P(-w / 2f, 0f, zb), P(dx1, h - vent - 0.004f, d), 0.006f, 2, 0.005f, false, true, false);
            Box(f["black"], -w / 2f + 0.04f, 0.05f, d - 0.001f, dx1 - 0.065f, h - vent - 0.05f, d + 0.003f);
            Bar(f["chrome"], P(dx1 - 0.032f, 0.06f, d - 0.002f), P(dx1 - 0.032f, h - vent - 0.06f, d - 0.002f), P(0, 0, 0.042f), 0.009f);
            // control strip: display and a keypad
            float cx0 = w / 2f - cw, cx1 = w / 2f, cy1 = h - vent - 0.004f;
            RBox(f["black"], P(cx0, 0f, zb), P(cx1, cy1, d - 0.002f), 0.004f, 2, 0.004f, false, true, false);
            Box(f["display"], cx0 + 0.02f, cy1 - 0.065f, d - 0.003f, cx1 - 0.02f, cy1 - 0.025f, d + 0.001f);
            float bw = (cw - 0.04f - 0.012f) / 3f, by = cy1 - 0.09f;
            for (int row = 0; row < 5 && by - row * 0.036f - 0.026f > 0.02f; row++)
                for (int col = 0; col < 3; col++)
                {
                    float bx = cx0 + 0.02f + col * (bw + 0.006f), y1 = by - row * 0.036f;
                    Box(f["ctrl"], bx, y1 - 0.026f, d - 0.003f, bx + bw, y1, d + 0.0015f);
                }
            return f;
        }

        public static FxModel Dishwasher(float w, float cD, float cabD, bool withTop)
        {
            var f = new FxModel();
            float yTop = CounterTop - CounterTh, zf = cabD + 0.004f;
            Box(f["kick"], -w / 2f, 0f, 0f, w / 2f, 0.1f, cabD - 0.065f);
            Box(f["kick"], -w / 2f + 0.002f, 0.1f, 0.02f, w / 2f - 0.002f, yTop, cabD - 0.045f);
            RBox(f["ss"], P(-w / 2f + 0.003f, 0.108f, cabD - 0.045f), P(w / 2f - 0.003f, yTop - 0.072f, zf), 0.008f, 2, 0.006f, false, true, false);
            // control strip across the top of the door
            RBox(f["black"], P(-w / 2f + 0.003f, yTop - 0.068f, cabD - 0.045f), P(w / 2f - 0.003f, yTop - 0.006f, zf), 0.006f, 2, 0.005f, false, true, false);
            Box(f["display"], -0.05f, yTop - 0.05f, zf - 0.001f, 0.05f, yTop - 0.024f, zf + 0.003f);
            for (int i = 0; i < 4; i++)
                Box(f["ctrl"], w / 2f - 0.07f - i * 0.03f, yTop - 0.044f, zf - 0.001f, w / 2f - 0.052f - i * 0.03f, yTop - 0.03f, zf + 0.003f);
            Bar(f["chrome"], P(-w / 2f + 0.07f, yTop - 0.12f, zf - 0.002f), P(w / 2f - 0.07f, yTop - 0.12f, zf - 0.002f), P(0, 0, 0.045f), 0.01f);
            if (withTop) { Slab(f["counter"], -w / 2f, w / 2f, 0f, cD, CounterTop, CounterTh); BoxMap(f["counter"]); }
            return f;
        }

        public static FxModel Washer(float w, float d, float h, bool dryer)
        {
            var f = new FxModel();
            var wh = f["white"];
            RBox(wh, P(-w / 2f, 0.03f, 0f), P(w / 2f, h, d - 0.012f), 0.012f, 1, 0.022f, false, true, true);
            foreach (int sx in new[] { -1, 1 })
                foreach (float z in new[] { 0.06f, d - 0.08f })
                    Cyl(f["kick"], P(sx * (w / 2f - 0.06f), 0f, z), P(sx * (w / 2f - 0.06f), 0.035f, z), 0.022f, 12);
            float zf = d - 0.012f;
            // control panel band
            float cy0 = h - 0.155f, cy1 = h - 0.028f;
            RBox(f["ctrl"], P(-w / 2f + 0.014f, cy0, zf - 0.004f), P(w / 2f - 0.014f, cy1, zf + 0.007f), 0.005f, 2, 0.008f, false, true, false);
            float zc = zf + 0.007f, cym = (cy0 + cy1) / 2f;
            var knob = P(dryer ? -0.02f : 0.04f, cym, zc);
            FxGeo.Revolve(f["chrome"], knob, P(0, 0, 1), new[] { 0.043f, 0f, 0.043f, 0.004f, 0.036f, 0.007f, 0.033f, 0.026f, 0.029f, 0.031f, 0f, 0.032f }, 28);
            Box(f["kick"], knob.x - 0.002f, knob.y + 0.01f, zc + 0.031f, knob.x + 0.002f, knob.y + 0.03f, zc + 0.0345f);
            Box(f["display"], w / 2f - 0.2f, cym - 0.024f, zc - 0.001f, w / 2f - 0.07f, cym + 0.024f, zc + 0.003f);
            for (int i = 0; i < 3; i++)
                FxGeo.Revolve(f["white"], P(w / 2f - 0.185f + i * 0.045f, cym - 0.042f, zc), P(0, 0, 1), new[] { 0.008f, 0f, 0.008f, 0.002f, 0f, 0.0025f }, 12);
            if (!dryer)
            {
                // detergent drawer with a finger pull
                RBox(wh, P(-w / 2f + 0.035f, cym - 0.04f, zc - 0.002f), P(-0.1f, cym + 0.04f, zc + 0.006f), 0.004f, 2, 0.008f, false, true, false);
                Box(f["rubber"], -w / 2f + 0.07f, cym - 0.03f, zc + 0.005f, -0.135f, cym - 0.018f, zc + 0.009f);
            }
            // the round door: rim, glass bowl, latch
            var dc = P(0f, 0.03f + (cy0 - 0.03f) * 0.52f, zf);
            float ro = Mathf.Min(0.25f, Mathf.Min(w / 2f - 0.07f, (cy0 - 0.03f) / 2f - 0.05f)), ri = ro * 0.72f;
            FxGeo.Revolve(f[dryer ? "white" : "chrome"], dc, P(0, 0, 1), new[] { ro + 0.004f, 0f, ro, 0.012f, ro - 0.012f, 0.026f, ro * 0.86f, 0.036f, ri + 0.012f, 0.034f, ri, 0.024f }, 40);
            FxGeo.Revolve(f["rubber"], dc, P(0, 0, 1), new[] { ri, 0.024f, ri - 0.006f, 0.018f }, 40);
            FxGeo.Revolve(f["glass"], dc, P(0, 0, 1), new[] { ri - 0.006f, 0.018f, ri * 0.86f, 0.011f, ri * 0.6f, 0.006f, ri * 0.3f, 0.004f, 0f, 0.0035f }, 40);
            RBox(f["ctrl"], P(ro * 0.8f, dc.y - 0.045f, zf + 0.02f), P(ro + 0.012f, dc.y + 0.045f, zf + 0.036f), 0.005f, 2, 0.01f, false, true, false);
            // service panel line under the door
            Box(f["ctrl"], -w / 2f + 0.03f, 0.105f, zf - 0.001f, w / 2f - 0.03f, 0.108f, zf + 0.002f);
            return f;
        }

        /// <summary>Flat-panel TV: y = 0 is the center of the screen, z = 0 the wall (or the back of the stand's feet).</summary>
        public static FxModel Tv(float w, bool onStand)
        {
            var f = new FxModel();
            float h = w * 0.5625f, z0 = onStand ? 0.0f : 0.028f, t = 0.028f;
            var body = f["tvbody"];
            if (!onStand)
            {
                Box(body, -Mathf.Min(0.2f, w * 0.2f), -0.1f, 0f, Mathf.Min(0.2f, w * 0.2f), 0.1f, z0);   // wall bracket
            }
            else
            {
                z0 = 0.1f;
                foreach (int sx in new[] { -1, 1 })
                {
                    float fx = sx * w * 0.32f;
                    Box(body, fx - 0.012f, -h / 2f - 0.05f, z0 + 0.004f, fx + 0.012f, -h / 2f + 0.02f, z0 + 0.02f);
                    RBox(body, P(fx - 0.014f, -h / 2f - 0.06f, 0f), P(fx + 0.014f, -h / 2f - 0.048f, 0.22f), 0.004f, 1, 0.01f, false, true, true);
                }
            }
            // back electronics bulge, the thin panel, the screen inside a narrow bezel
            RBox(body, P(-w * 0.3f, -h * 0.38f, z0 - 0.0f), P(w * 0.3f, h * 0.2f, z0 + 0.012f), 0f, 2, 0.01f, false, false, true);
            RBox(body, P(-w / 2f, -h / 2f, z0 + 0.008f), P(w / 2f, h / 2f, z0 + 0.008f + t), 0.003f, 2, 0.006f, true, true, true);
            float zs = z0 + 0.008f + t;
            Box(f["screen"], -w / 2f + 0.007f, -h / 2f + 0.014f, zs - 0.001f, w / 2f - 0.007f, h / 2f - 0.007f, zs + 0.002f);
            Box(f["ctrl"], -0.012f, -h / 2f + 0.004f, zs - 0.001f, 0.012f, -h / 2f + 0.009f, zs + 0.002f);   // the maker's badge
            return f;
        }

        // ----- bed -----

        /// <summary>A bed: z = 0 is the back of the headboard, the mattress (width x length) runs from BedHead out.</summary>
        public static FxModel Bed(float width, float length)
        {
            var f = new FxModel();
            float W = width, L = length, z0 = BedHead, z1 = BedHead + L;
            var wood = f["wood"];
            // headboard: two posts, a framed panel with a rounded cap
            float hbH = 1.15f;
            foreach (int sx in new[] { -1, 1 })
                RBox(wood, P(sx * (W / 2f + 0.005f) - 0.035f, 0f, 0f), P(sx * (W / 2f + 0.005f) + 0.035f, hbH - 0.03f, 0.055f), 0.008f, 1, 0.008f, false, true, false);
            Box(wood, -W / 2f, 0.3f, 0.012f, W / 2f, hbH - 0.06f, 0.034f);
            Shaker(wood, -W / 2f + 0.03f, W / 2f - 0.03f, 0.32f, hbH - 0.06f, 0.034f, 0.05f, 0.09f);
            RBox(wood, P(-W / 2f - 0.045f, hbH - 0.06f, -0.004f), P(W / 2f + 0.045f, hbH, 0.062f), 0.012f, 1, 0.012f, true, true, true);
            // rails, footboard, feet
            foreach (int sx in new[] { -1, 1 })
                RBox(wood, P(sx * (W / 2f + 0.004f) - 0.016f, 0.13f, 0.05f), P(sx * (W / 2f + 0.004f) + 0.016f, 0.33f, z1 + 0.01f), 0.006f, 1, 0.006f, true, true, true);
            RBox(wood, P(-W / 2f - 0.02f, 0.13f, z1 + 0.004f), P(W / 2f + 0.02f, 0.36f, z1 + 0.036f), 0.008f, 1, 0.008f, true, true, true);
            foreach (int sx in new[] { -1, 1 })
                RBox(wood, P(sx * (W / 2f - 0.01f) - 0.03f, 0f, z1 - 0.02f), P(sx * (W / 2f - 0.01f) + 0.03f, 0.14f, z1 + 0.036f), 0.004f, 1, 0.006f, false, false, false);
            Box(f["kick"], -W / 2f + 0.02f, 0.2f, z0 + 0.02f, W / 2f - 0.02f, 0.3f, z1 - 0.01f);   // slats / box spring in shadow
            BoxMap(wood);
            // mattress
            float mTop = 0.55f;
            RBox(f["bedding"], P(-W / 2f + 0.012f, 0.3f, z0 + 0.004f), P(W / 2f - 0.012f, mTop, z1 - 0.004f), 0.045f, 1, 0.07f, false, true, false, 4);
            // fitted sheet seam line is left to the texture; pillows lean on the headboard
            int pillows = W > 1.2f ? 2 : 1;
            float pw = pillows == 2 ? Mathf.Min(0.7f, W * 0.44f) : Mathf.Min(0.7f, W * 0.66f);
            for (int i = 0; i < pillows; i++)
            {
                float px = pillows == 1 ? 0f : (i - 0.5f) * W * 0.5f;
                Pillow(f["bedding"], P(px, mTop + 0.075f, z0 + 0.27f), pw / 2f, 0.21f, 0.085f, 14f, i * 1.7f);
            }
            BoxMap(f["bedding"], 0.5f);
            Duvet(f["quilt"], W, z0 + L * 0.3f, z1, mTop, 0.2f);
            BoxMap(f["quilt"], 0.5f);
            return f;
        }

        /// <summary>A pillow centered at c: half sizes a (x) and b (z), half thickness t, tipped up toward -z by tilt degrees.
        /// The sides bow in so the corners stick out, the middle is puffed and the edge is a pinched seam.</summary>
        static void Pillow(FxMesh m, Vector3 c, float a, float b, float t, float tilt, float seed)
        {
            const int NU = 16, NV = 12;
            float ct = Mathf.Cos(tilt * Pi / 180f), st = Mathf.Sin(tilt * Pi / 180f);
            for (int side = 0; side < 2; side++)
            {
                var rows = new List<Vector3[]>();
                for (int j = 0; j <= NV; j++)
                {
                    var row = new Vector3[NU + 1];
                    float v = -1f + 2f * j / NV;
                    for (int i = 0; i <= NU; i++)
                    {
                        float u = -1f + 2f * i / NU;
                        float x = a * u * (1f - 0.09f * (1f - v * v));
                        float z = b * v * (1f - 0.12f * (1f - u * u));
                        float puff = Mathf.Pow(Mathf.Max(0f, (1f - u * u) * (1f - v * v)), 0.32f);
                        float dent = 1f - 0.22f * Mathf.Pow(Mathf.Max(0f, 1f - (u * u + v * v) * 1.6f), 2f);   // where a head has been
                        float y = t * puff * dent * (side == 0 ? 1f : -0.45f);
                        if (side == 0) y += 0.004f * Mathf.Sin(7f * u + seed) * Mathf.Sin(5f * v + seed * 2f) * puff;
                        // tip about the x axis so the head end is higher
                        row[i] = c + P(x, y * ct - z * st, z * ct + y * st);
                    }
                    rows.Add(row);
                }
                FxGeo.Grid(m, rows, false, side == 1);
            }
        }

        /// <summary>A duvet over the foot of the bed: from the fold at z = zFold to past the foot (zFoot), draped over both
        /// sides and the foot down to y = hem, a few cm thick with soft wrinkles. top = the mattress top.</summary>
        static void Duvet(FxMesh m, float W, float zFold, float zFoot, float top, float hem)
        {
            const int S = 56;
            float A = W / 2f + 0.05f, zEnd = zFoot + 0.06f, B = (zEnd - zFold) / 2f, cz = (zFold + zEnd) / 2f;
            float topY = top + 0.04f;
            const float e = 0.055f, n = 7f;
            float HemY(float z) => Lerp(hem, top + 0.006f, 1f - Smooth01((z - zFold) / 0.32f));
            float Wr(float x, float z) => 0.006f * Mathf.Sin(9f * x + 3f * z) + 0.004f * Mathf.Sin(17f * z - 5f * x + 1f) + 0.003f * Mathf.Sin(23f * x + 2f);
            Vector3[] Row(float inset, float lift, float fold, float topMix)
            {
                var ring = FxGeo.Ring(0f, 0f, cz, A - inset, B - inset, n, S);
                var basis = FxGeo.Ring(0f, 0f, cz, A, B, n, S);
                for (int i = 0; i < S; i++)
                {
                    float th = i * 2f * Pi / S;
                    float hz = HemY(basis[i].z);
                    float drop = Mathf.Clamp((topY - hz) / (topY - hem), 0f, 1f);   // 1 where it hangs all the way, 0 at the fold
                    var p = ring[i];
                    // hanging folds: the hem waves in and out, fading toward the top
                    float wave = fold * drop * (0.012f * Mathf.Sin(th * 11f) + 0.007f * Mathf.Sin(th * 23f + 1f));
                    var outw = P(p.x, 0f, p.z - cz); float mag = outw.magnitude;
                    if (mag > 1e-4f) p = p + outw * (wave / mag);
                    float y = Lerp(hz, topY, lift);
                    y = Mathf.Max(y, hz);
                    p.y = y + topMix * Wr(p.x, p.z);
                    ring[i] = p;
                }
                return ring;
            }
            var rows = new List<Vector3[]>
            {
                Row(0.014f, 0f, 1f, 0f),
                Row(0f, 0f, 1f, 0f),
                Row(-0.004f, 0.35f, 0.7f, 0f),
                Row(0f, 0.7f, 0.35f, 0f),
            };
            for (int k = 0; k <= 4; k++)
            {
                float fa = k * Pi / 8f;
                float y = topY - e + e * Mathf.Sin(fa);
                rows.Add(Row(e * (1f - Mathf.Cos(fa)), (y - hem) / (topY - hem), 0.15f * (1f - k / 4f), k / 4f));
            }
            foreach (float sc in new[] { 0.78f, 0.55f, 0.3f })
            {
                var ring = FxGeo.Ring(0f, 0f, cz, (A - e) * sc, (B - e) * sc, n, S);
                for (int i = 0; i < S; i++) ring[i].y = topY + Wr(ring[i].x, ring[i].z) + 0.008f * (1f - sc);
                rows.Add(ring);
            }
            rows.Add(Point(P(0f, topY + 0.008f + Wr(0f, cz), cz), S));
            FxGeo.Grid(m, rows);
        }

        // ----- door -----

        /// <summary>A six-panel door leaf: x across (the free edge at +x), y up from the floor, centered on z (its thickness).
        /// Lever handles on both faces.</summary>
        public static FxModel DoorLeaf(float w, float h)
        {
            var f = new FxModel();
            const float t = 0.035f, rec = 0.005f;
            var d = f["door"];
            Box(d, -w / 2f, 0.008f, -t / 2f + rec, w / 2f, h, t / 2f - rec);
            float st = 0.11f, mul = 0.1f;
            float[] ry = { 0.008f, 0.23f, 0.80f, 0.95f, 1.58f, 1.68f, h - 0.115f, h };   // rail edges: bottom, lock, upper, top
            foreach (int s in new[] { -1, 1 })
            {
                float zi = s * (t / 2f - rec), zo = s * t / 2f;
                Box(d, -w / 2f, 0.008f, zi, -w / 2f + st, h, zo);
                Box(d, w / 2f - st, 0.008f, zi, w / 2f, h, zo);
                Box(d, -mul / 2f, 0.008f, zi, mul / 2f, h, zo);
                for (int k = 0; k < 8; k += 2)
                {
                    Box(d, -w / 2f + st, ry[k], zi, -mul / 2f, ry[k + 1], zo);
                    Box(d, mul / 2f, ry[k], zi, w / 2f - st, ry[k + 1], zo);
                }
                // raised fields inside the six panels
                for (int k = 1; k < 7; k += 2)
                    foreach (int sx in new[] { -1, 1 })
                    {
                        float x0 = sx < 0 ? -w / 2f + st : mul / 2f, x1 = sx < 0 ? -mul / 2f : w / 2f - st;
                        Box(d, x0 + 0.03f, ry[k] + 0.03f, zi, x1 - 0.03f, ry[k + 1] - 0.03f, zi + s * 0.0035f);
                    }
                // lever: rose, neck, handle pointing back toward the hinge
                var ni = f["nickel"];
                var c = P(w / 2f - 0.07f, 0.95f, zo);
                var n = P(0, 0, s);
                FxGeo.Revolve(ni, c, n, new[] { 0.032f, 0f, 0.032f, 0.006f, 0.027f, 0.009f, 0.011f, 0.011f, 0.011f, 0.04f }, 20);
                FxGeo.Pipe(ni, new[] { c + n * 0.045f + P(0.012f, 0, 0), c + n * 0.045f + P(-0.04f, 0, 0), c + n * 0.043f + P(-0.11f, -0.004f, 0) }, 0.0095f, 0.008f, 10, true, true);
            }
            return f;
        }
    }
    // </apgeo>
}
