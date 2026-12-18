// Rough-in jobs (v0.5): a bonus room addition framed behind the garage, through a new doorway in the panel wall. Bore the
// studs, nail up boxes at the builder's marks, pull Romex box to box and home to the panel, staple it, make up the boxes,
// and call the inspector for the rough inspection. The rules, the framing and the cable routing live in Core/RoughIn.cs.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;
using FrameOpening = PanelGame.Core.Opening;   // not the house's doorways (House.cs)

namespace PanelGame
{
    /// <summary>A click target on a cable you pulled: the cable and the piece of its path.</summary>
    public sealed class CableSpan { public Pull Pull; public Seg Seg; }

    /// <summary>A carton of staples, nail plates or wire nuts on the bonus room floor.</summary>
    public sealed class RoughBag { public string Id; }

    public sealed partial class GameController
    {
        const int AdditionLayer = 21;
        const int AdditionMask = 1 << AdditionLayer;
        const float AddZ0 = 0.066f;            // the back of the garage wall's studs (the garage drywall is just behind)

        /// <summary>You can carry in more than one coil, stack or carton of the same thing. Each trip brings one unit; the van's
        /// stock is the limit.</summary>
        static int PerUnit(string id) => id == "staples" ? 100 : id == "nailplate" ? 10 : id == "wirenut" ? 25
            : Catalog.IsCable(id) ? 250 : RoughBoxes.IsBox(id) ? 10 : 1000000;
        int Units(string id) => tableCables.Count(x => x == id) + tableBoxes.Count(x => x == id) + tableBags.Count(x => x == id);
        /// <summary>How much of this you have in the room right now: what you carried in, up to what's on the van.</summary>
        int Carried(string id) => System.Math.Min(profile.Truck.Count(id), Units(id) * PerUnit(id));

        RoughSite Site => job != null && job.IsRoughJob ? job.Rough : null;
        Transform addition, roughLive;
        readonly List<string> tableBoxes = new List<string>();      // stacks of new-work boxes carried in from the van
        readonly List<(Vector3 at, string text)> roughLabels = new List<(Vector3, string)>();
        readonly List<(Vector3 at, string text)> roughBagLabels = new List<(Vector3, string)>();
        int bitIndex, setOutIndex;
        Member rowFrom;            // the last stud you bored: Shift-click another to bore the row between
        double rowFromY;
        object pullFrom;           // the box (or panel) the cable in your hand starts from
        readonly List<Hole> pullVia = new List<Hole>();
        Pull armedOut;             // right-click once more to pull this cable back out
        float armedAt;
        GameObject garageBackSiding, garageBackGable;
        List<GameObject> garageRoofNormal, garageRoofShort;
        readonly List<Rect> additionSolids = new List<Rect>();
        static readonly Rect BackWallSolid = Rect.MinMaxRect(-3f, -0.05f, 3f, 0.3f);

        /// <summary>The bits in the drill case: spade bits come with the starter kit, the auger bit and the hole saw with
        /// the Kestrel kit.</summary>
        static readonly (string name, double dia, string tool)[] Bits =
        {
            ("3/4 in spade bit", 0.75, "ironside-spade-hammer"),
            ("7/8 in auger bit", 0.875, "kestrel-holesaw"),
            ("1 in spade bit", 1.0, "ironside-spade-hammer"),
            ("1-1/4 in spade bit", 1.25, "ironside-spade-hammer"),
            ("2 in hole saw", 2.0, "kestrel-holesaw"),
        };
        /// <summary>How far a new box's front edge sits out from the framing: the depth gauge on the side of the box.</summary>
        static readonly double[] SetOuts = { 0.5, 0.625, 0 };

        (string name, double dia, string tool) Bit
        {
            get
            {
                var owned = Enumerable.Range(0, Bits.Length).Where(i => profile.Has(Bits[i].tool)).ToList();
                if (owned.Count == 0) return Bits[0];
                if (!owned.Contains(bitIndex)) bitIndex = owned[0];
                return Bits[bitIndex];
            }
        }

        double SetOut => SetOuts[setOutIndex % SetOuts.Length];

        static string SetOutName(double s, bool ceiling) =>
            s == 0 ? $"flush with the {(ceiling ? "joists" : "studs")}" : $"{Framing.Frac(s)} in out from the {(ceiling ? "joists" : "studs")}";

        static Vector3 U(P3 p) => new Vector3((float)p.X, FloorY + (float)p.Y, (float)p.Z);

        static double AlongWall(FrameWall w, Vector3 p) => (p.x - w.X0) * w.Dx + (p.z - w.Z0) * w.Dz;



        static class RM
        {
            public static Material Lumber, Osb, Felt, BoxBlue, Steel, Glass, Frame, Concrete, Paper, Mark, Hole, Plate, Gray, Lens, Cardboard;
            static readonly Dictionary<string, Material> jackets = new Dictionary<string, Material>();

            /// <summary>One material per jacket color, kept for the job (the cables get rebuilt after every change).</summary>
            public static Material Jacket(CableDef d)
            {
                string key = d.JacketColor ?? "white";
                if (!jackets.TryGetValue(key, out var m)) jackets[key] = m = PanelArt.Mat(JacketColor(d), 0f, 0.35f);
                return m;
            }

            public static void Make()
            {
                jackets.Clear();
                Lumber = Surfaces.Dress(PanelArt.Mat(new Color(0.93f, 0.8f, 0.6f), 0f, 0.12f), Surface.Wood, 0.9f);   // kiln-dried SPF studs
                Osb = Surfaces.Dress(PanelArt.Mat(new Color(0.86f, 0.7f, 0.48f), 0f, 0.1f), Surface.Osb, 0.6f);
                Felt = Surfaces.Dress(PanelArt.Mat(new Color(0.17f, 0.17f, 0.18f), 0f, 0.2f), Surface.Felt, 0.5f);
                BoxBlue = PanelArt.Mat(new Color(0.16f, 0.33f, 0.72f), 0f, 0.45f);        // PVC nail-on boxes
                Steel = PanelArt.Mat(new Color(0.7f, 0.71f, 0.7f), 0.8f, 0.45f, true, 1f);
                Glass = PanelArt.Mat(new Color(0.55f, 0.68f, 0.78f), 0.2f, 0.95f);
                PanelArt.SetEmission(Glass, new Color(0.3f, 0.38f, 0.46f));                  // daylight outside
                Frame = PanelArt.Mat(new Color(0.95f, 0.95f, 0.93f), 0f, 0.5f);
                Concrete = Surfaces.Dress(PanelArt.Mat(new Color(0.68f, 0.67f, 0.64f), 0f, 0.2f), Surface.Concrete, 1.6f);
                Paper = Surfaces.Dress(PanelArt.Mat(new Color(0.68f, 0.6f, 0.48f), 0f, 0.1f), Surface.Cardboard, 0.5f);    // the back of the garage drywall
                Mark = PanelArt.Mat(new Color(1f, 0.45f, 0.1f), 0f, 0.3f);                  // the builder's lumber crayon
                PanelArt.SetEmission(Mark, new Color(0.35f, 0.12f, 0.02f));
                Hole = PanelArt.Mat(new Color(0.18f, 0.13f, 0.08f), 0f, 0.1f);
                Plate = PanelArt.Mat(new Color(0.8f, 0.81f, 0.82f), 0.85f, 0.5f);
                Gray = PanelArt.Mat(new Color(0.28f, 0.29f, 0.3f), 0.3f, 0.4f);
                Lens = PanelArt.Mat(new Color(1f, 0.98f, 0.92f), 0f, 0.9f);
                PanelArt.SetEmission(Lens, new Color(1f, 0.95f, 0.85f) * 1.4f);
                Cardboard = Surfaces.Dress(PanelArt.Mat(new Color(0.7f, 0.56f, 0.38f), 0f, 0.15f), Surface.Cardboard, 0.4f);
            }
        }

        // ================= building the addition =================

        /// <summary>Called with each new job. A rough-in job gets the framed addition behind the garage; any other job
        /// puts the garage's back wall and roof back the way they were.</summary>
        void BuildAddition()
        {
            pullFrom = null; pullVia.Clear(); rowFrom = null; armedOut = null;
            roughLabels.Clear(); roughBagLabels.Clear();
            addition = null; roughLive = null;
            var s = Site;
            SetAdditionSolids(s != null);
            SetGarageForAddition(s != null);
            if (s == null) return;
            RM.Make();
            addition = new GameObject("Bonus room addition").transform;
            addition.SetParent(root, false);

            float zMid = (AddZ0 + 4.56f) / 2f, zLen = 4.56f - AddZ0;
            AddPart("Subfloor", new Vector3(0f, FloorY - 0.0095f, zMid), new Vector3(6.24f, 0.019f, zLen), RM.Osb, addition);
            AddPart("Foundation", new Vector3(0f, FloorY - 0.15f, zMid), new Vector3(6.27f, 0.26f, zLen + 0.02f), RM.Concrete, addition);
            foreach (var w in s.Walls) BuildFrameWall(w);
            BuildCeilingAndRoof(s);
            BuildPanelBay(s);
            BuildWorkLight(new Vector3(-2.1f, FloorY, 3.6f), new Vector3(1.2f, FloorY + 1.5f, 0.9f), true);
            BuildWorkLight(new Vector3(2.2f, FloorY, 3.7f), new Vector3(-1.4f, FloorY + 1.3f, 1.4f), false);
            var fill = new GameObject("Bonus room fill light").AddComponent<Light>();
            fill.transform.SetParent(addition, false);
            fill.transform.localPosition = new Vector3(0f, FloorY + 2.3f, 2.3f);
            fill.type = LightType.Point; fill.range = 7f; fill.intensity = 0.55f; fill.color = new Color(1f, 0.96f, 0.9f);
            fill.shadows = LightShadows.None; fill.cullingMask = AdditionMask;
            RebuildRough();
        }

        GameObject AddPart(string name, Vector3 center, Vector3 size, Material mat, Transform parent, bool collider = false)
        {
            var go = Box(name, center, size, mat, parent);
            if (!collider) NoCollider(go);
            go.layer = AdditionLayer;
            return go;
        }

        /// <summary>A box on a wall: along it from a0 to a1, from y0 to y1 above the floor, and from inset i0 to i1 (0 is the
        /// room face of the framing, negative goes into the wall).</summary>
        GameObject WallPart(string name, FrameWall w, double a0, double a1, double y0, double y1, double i0, double i1, Material mat, Transform parent, bool collider = false)
        {
            var c = U(w.At((a0 + a1) / 2, (y0 + y1) / 2, (i0 + i1) / 2));
            float along = Mathf.Abs((float)(a1 - a0)), deep = Mathf.Abs((float)(i1 - i0)), h = Mathf.Abs((float)(y1 - y0));
            var size = Mathf.Abs((float)w.Dx) > 0.5f ? new Vector3(along, h, deep) : new Vector3(deep, h, along);
            return AddPart(name, c, size, mat, parent, collider);
        }

        /// <summary>A cylinder from a to b. With a collider, it gets a fat box collider so a thin cable is easy to click.</summary>
        GameObject Rod(string name, Vector3 a, Vector3 b, float dia, Material mat, Transform parent, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            var d = b - a;
            go.transform.localPosition = (a + b) / 2f;
            go.transform.localRotation = d.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.up, d.normalized) : Quaternion.identity;
            go.transform.localScale = new Vector3(dia, Mathf.Max(d.magnitude, 0.0005f) / 2f, dia);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(go.GetComponent<Collider>());
            if (collider) go.AddComponent<BoxCollider>().size = new Vector3(3f, 2f, 3f);
            go.layer = AdditionLayer;
            return go;
        }

        void BuildFrameWall(FrameWall w)
        {
            const double t = Framing.Thick;
            double d = w.Depth;
            var wall = new GameObject("Wall " + w.Id).transform;
            wall.SetParent(addition, false);

            // the bottom plate, cut out across a doorway
            double from = 0;
            foreach (var o in w.Openings.Where(o => o.Door).OrderBy(o => o.A0))
            {
                if (o.A0 > from) WallPart("Bottom plate", w, from, o.A0, 0, Framing.SoleH, 0, -d, RM.Lumber, wall);
                from = o.A1;
            }
            WallPart("Bottom plate", w, from, w.Length, 0, Framing.SoleH, 0, -d, RM.Lumber, wall);

            // the double top plate: bore it to go up into the attic
            double pb = w.PlateBottom, mid = pb + Framing.PlateH / 2;
            MakeClickable(WallPart("Top plate", w, 0, w.Length, pb, mid - 0.001, 0, -d, RM.Lumber, wall, true), w.TopPlate, "");
            MakeClickable(WallPart("Top plate", w, 0, w.Length, mid, w.Height, 0, -d, RM.Lumber, wall, true), w.TopPlate, "");

            foreach (var m in w.Studs)
                MakeClickable(WallPart(m.Name, w, m.A - t / 2, m.A + t / 2, m.Y0, m.Y1, 0, -d, RM.Lumber, wall, true), m, "");
            foreach (var o in w.Openings.Where(o => !o.Panel))
            {
                WallPart("Header", w, o.A0 - t, o.A1 + t, o.Head, o.HeaderTop, 0, -d, RM.Lumber, wall);
                if (o.Door) continue;
                WallPart("Sill", w, o.A0, o.A1, o.Sill - Framing.SillH, o.Sill, 0, -d, RM.Lumber, wall);
                BuildWindow(w, o, wall);
            }
            // the corner post where this wall meets the next one, so the corner is closed from outside
            if (w.Next != null) WallPart("Corner", w, w.Length, w.Length + w.Next.Depth, 0, w.Height, 0, -d, RM.Lumber, wall);

            // OSB sheathing outside (the garage wall has the garage's drywall on its other side)
            if (w.Id == "S") return;
            const double sh = 0.011;
            double e0 = -(w.Prev.Depth + (w.Prev.Id == "S" ? 0 : sh)), e1 = w.Length + w.Next.Depth + (w.Next.Id == "S" ? 0 : sh);
            double at = e0;
            foreach (var o in w.Openings.Where(o => !o.Door && !o.Panel).OrderBy(o => o.A0))
            {
                WallPart("Sheathing", w, at, o.A0, 0, w.Height, -d, -d - sh, RM.Osb, wall, true);
                WallPart("Sheathing", w, o.A0, o.A1, 0, o.Sill, -d, -d - sh, RM.Osb, wall, true);
                WallPart("Sheathing", w, o.A0, o.A1, o.Head, w.Height, -d, -d - sh, RM.Osb, wall, true);
                at = o.A1;
            }
            WallPart("Sheathing", w, at, e1, 0, w.Height, -d, -d - sh, RM.Osb, wall, true);   // its collider keeps clicks from outside off the framing
        }

        void BuildWindow(FrameWall w, FrameOpening o, Transform parent)
        {
            double d = w.Depth, i0 = -d + 0.012, i1 = -d + 0.085;   // a vinyl double-hung, set toward the outside
            const double f = 0.045;
            WallPart("Window frame", w, o.A0, o.A1, o.Sill, o.Sill + f, i0, i1, RM.Frame, parent);
            WallPart("Window frame", w, o.A0, o.A1, o.Head - f, o.Head, i0, i1, RM.Frame, parent);
            WallPart("Window frame", w, o.A0, o.A0 + f, o.Sill, o.Head, i0, i1, RM.Frame, parent);
            WallPart("Window frame", w, o.A1 - f, o.A1, o.Sill, o.Head, i0, i1, RM.Frame, parent);
            double mid = (o.Sill + o.Head) / 2;
            WallPart("Meeting rail", w, o.A0, o.A1, mid - 0.02, mid + 0.02, i0, i1, RM.Frame, parent);
            WallPart("Glass", w, o.A0 + f, o.A1 - f, o.Sill + f, o.Head - f, i0 + 0.03, i0 + 0.034, RM.Glass, parent);
        }

        /// <summary>2x8 ceiling joists, a low-slope shed roof over them (OSB and felt, dried in), the gable ends filled in, and
        /// the garage's old gable end, sheathed now that it's inside the addition's attic.</summary>
        void BuildCeilingAndRoof(RoughSite s)
        {
            float t = (float)Framing.Thick;
            float jt = (float)(s.CeilingY + Framing.JoistDepth);
            float z0 = AddZ0, z1 = (float)s.JoistZ1, zEave = z1 + 0.3f;
            foreach (var j in s.Joists)
                MakeClickable(AddPart("Ceiling joist", new Vector3((float)j.A, FloorY + (float)(j.Y0 + j.Y1) / 2f, (float)(s.JoistZ0 + s.JoistZ1) / 2f),
                    new Vector3(t, (float)(j.Y1 - j.Y0), (float)(s.JoistZ1 - s.JoistZ0)), RM.Lumber, addition, true), j, "");

            // rafters: from 3.42 m up at the garage wall down to sit on the joists at the north wall
            const float y0 = 3.42f, rafterD = 0.14f;
            float slope = (y0 - jt) / (z1 - z0);
            float Under(float z) => FloorY + y0 - slope * (z - z0);
            float ang = Mathf.Atan(slope) * Mathf.Rad2Deg, cos = Mathf.Cos(Mathf.Atan(slope));
            float len = (zEave - z0) / cos, zm = (z0 + zEave) / 2f;
            foreach (var j in s.Joists)
            {
                var r = AddPart("Rafter", Vector3.zero, new Vector3(t, rafterD, len), RM.Lumber, addition);
                r.transform.localPosition = new Vector3((float)j.A, Under(zm) + rafterD / 2f / cos, zm);
                r.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
            }
            var deck = AddPart("Roof deck", Vector3.zero, new Vector3(6.5f, 0.016f, len), RM.Osb, addition);
            deck.transform.localPosition = new Vector3(0f, Under(zm) + (rafterD + 0.008f) / cos, zm);
            deck.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
            var felt = AddPart("Roofing felt", Vector3.zero, new Vector3(6.52f, 0.004f, len + 0.01f), RM.Felt, addition);
            felt.transform.localPosition = new Vector3(0f, Under(zm) + (rafterD + 0.018f) / cos, zm);
            felt.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);

            // the side walls' gable ends, from the top plate up to the roof deck
            float top = FloorY + 2.75f;
            foreach (float x in new[] { 3.096f, -3.096f })
            {
                var a = new Vector3(x, top, z0); var b = new Vector3(x, top, z1);
                var c = new Vector3(x, Under(z1) + rafterD + 0.01f, z1); var e = new Vector3(x, Under(z0) + rafterD + 0.01f, z0);
                Tri("Gable sheathing", a, b, c, RM.Osb, addition).layer = AdditionLayer;
                Tri("Gable sheathing", a, c, e, RM.Osb, addition).layer = AdditionLayer;
            }
            // the garage's old gable end: sheathed, above the garage wall
            float gy = CeilingY + 0.14f, peak = CeilingY + 1.30f;
            AddPart("Garage gable band", new Vector3(0f, (CeilingY + gy) / 2f, 0.073f), new Vector3(6.6f, gy - CeilingY, 0.012f), RM.Osb, addition);
            Tri("Garage gable", new Vector3(-3.3f, gy, 0.073f), new Vector3(3.3f, gy, 0.073f), new Vector3(0f, peak, 0.073f), RM.Osb, addition).layer = AdditionLayer;
        }

        /// <summary>The garage wall from the bonus room side: the back of the drywall, the panel's can in its bay with the
        /// house's branch circuits coming down into its top, and the back of the garage receptacle's box.</summary>
        void BuildPanelBay(RoughSite s)
        {
            var sw = s.Panel.Wall;
            var can = s.Panel.Can;
            // kraft paper on the back of the garage's drywall, either side of and above the new doorway
            var door = sw.Openings.First(o => o.Door);
            WallPart("Drywall back", sw, 0, door.A0, 0, sw.Height, -sw.Depth + 0.0015, -sw.Depth + 0.0025, RM.Paper, addition);
            WallPart("Drywall back", sw, door.A1, sw.Length, 0, sw.Height, -sw.Depth + 0.0015, -sw.Depth + 0.0025, RM.Paper, addition);
            WallPart("Drywall back", sw, door.A0, door.A1, door.Head, sw.Height, -sw.Depth + 0.0015, -sw.Depth + 0.0025, RM.Paper, addition);

            // the can, recessed between its studs: click it to start or end a home run
            var canGo = WallPart("Panel can", sw, can.A0, can.A1, can.Sill, can.Head, -0.006, -sw.Depth + 0.003, M.Enclosure, addition, true);
            MakeClickable(canGo, s.Panel, "");
            foreach (double ky in new[] { can.Head - 0.001, can.Sill + 0.001 })
                WallPart("Knockouts", sw, can.A0 + 0.03, can.A1 - 0.03, ky - 0.002, ky + 0.002, -0.02, -sw.Depth + 0.02, M.Interior, addition);
            roughLabels.Clear();

            // the house's branch circuits, coming down from the attic into the top of the can
            var colors = new[] { "white", "yellow", "white", "orange", "white" };
            for (int i = 0; i < colors.Length; i++)
            {
                double a = can.A0 + 0.04 + i * 0.045;
                var mat = PanelArt.Mat(JacketColor(new CableDef { JacketColor = colors[i] }), 0f, 0.35f);
                Rod("Existing circuit", U(sw.At(a, can.Head - 0.01, -sw.Depth * (0.35 + 0.08 * (i % 3)))), U(sw.At(a, sw.Height + 0.05, -sw.Depth * (0.35 + 0.08 * (i % 3)))), 0.011f, mat, addition);
            }
            // the garage receptacle's box and its cable, and the water heater's 10/2 up the wall
            double dx = -1.0 - sw.X0;
            WallPart("Garage receptacle box", sw, dx - 0.03, dx + 0.03, 0.4, 0.5, -sw.Depth + 0.003, -sw.Depth + 0.07, RM.BoxBlue, addition);
            Rod("Garage receptacle cable", U(sw.At(dx, 0.5, -sw.Depth + 0.04)), U(sw.At(dx, sw.Height + 0.05, -sw.Depth + 0.04)), 0.011f, PanelArt.Mat(JacketColor(new CableDef { JacketColor = "yellow" }), 0f, 0.35f), addition);
            double hx = -2.06 - sw.X0;
            Rod("Water heater cable", U(sw.At(hx, 1.4, -sw.Depth + 0.03)), U(sw.At(hx, sw.Height + 0.05, -sw.Depth + 0.03)), 0.013f, PanelArt.Mat(JacketColor(new CableDef { JacketColor = "orange" }), 0f, 0.35f), addition);
        }

        void BuildWorkLight(Vector3 foot, Vector3 aim, bool shadows)
        {
            var g = new GameObject("Work light").transform;
            g.SetParent(addition, false);
            float h = 1.75f;
            var head = foot + new Vector3(0, h, 0);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                Rod("Tripod leg", foot + new Vector3(Mathf.Cos(a) * 0.38f, 0.01f, Mathf.Sin(a) * 0.38f), foot + new Vector3(0, 0.7f, 0), 0.018f, RM.Gray, g);
            }
            Rod("Tripod pole", foot + new Vector3(0, 0.6f, 0), head, 0.024f, RM.Gray, g);
            var dir = (aim - head).normalized;
            var rot = Quaternion.LookRotation(dir);
            foreach (float side in new[] { -1f, 1f })
            {
                var c = head + rot * new Vector3(side * 0.13f, 0.05f, 0f);
                var lamp = AddPart("Lamp head", c, new Vector3(0.22f, 0.17f, 0.07f), RM.Gray, g);
                lamp.transform.localRotation = rot;
                var lens = AddPart("Lamp lens", c + dir * 0.036f, new Vector3(0.19f, 0.14f, 0.004f), RM.Lens, g);
                lens.transform.localRotation = rot;
            }
            AddPart("Crossbar", head, new Vector3(0.36f, 0.025f, 0.025f), RM.Gray, g).transform.localRotation = rot;
            var l = new GameObject("Work light beam").AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.localPosition = head + dir * 0.1f;
            l.transform.localRotation = rot;
            l.type = LightType.Spot;
            l.spotAngle = 125f;
            l.range = 9f;
            l.intensity = 2.3f;
            l.color = new Color(1f, 0.97f, 0.92f);
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.7f;
            l.cullingMask = AdditionMask;
        }

        /// <summary>Rough-in jobs: the garage drywall has a doorway cut in it for the bonus room. Invisible blockers keep
        /// clicks from reaching the studs through the drywall from either side.</summary>
        void BuildGarageWallWithDoor()
        {
            const float x0 = -1.92f, x1 = -1.12f, head = 2.10f, h = 2.75f;
            void Piece(float a, float b, float y0, float y1)
            {
                var c = new Vector3((a + b) / 2f, FloorY + (y0 + y1) / 2f, 0.062f);
                var size = new Vector3(b - a, y1 - y0, 0.012f);
                var go = Box("Drywall", c, size, M.Drywall);
                go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                NoCollider(go);
                var block = Box("Drywall click blocker", c, size, M.Drywall);
                block.GetComponent<Renderer>().enabled = false;
                block.layer = AdditionLayer;
            }
            Piece(-3f, x0, 0f, h);
            Piece(x1, 3f, 0f, h);
            Piece(x0, x1, head, h);
        }

        // ================= the garage and yard around the addition =================

        void SetAdditionSolids(bool on)
        {
            var g = solids[Level.Main];
            foreach (var r in additionSolids) g.Remove(r);
            additionSolids.Clear();
            g.Remove(BackWallSolid);
            if (!on) { g.Add(BackWallSolid); return; }
            additionSolids.Add(Rect.MinMaxRect(-3f, -0.05f, -1.92f, 0.16f));   // the garage wall, left of the new doorway
            additionSolids.Add(Rect.MinMaxRect(-1.12f, -0.05f, 3f, 0.16f));    // and right of it
            additionSolids.Add(Rect.MinMaxRect(2.95f, 0.16f, 3.3f, 4.6f));      // east wall
            additionSolids.Add(Rect.MinMaxRect(-3.3f, 4.4f, 3.3f, 4.75f));      // north wall
            additionSolids.Add(Rect.MinMaxRect(-3.3f, 0.16f, -2.95f, 4.6f));    // west wall
            g.AddRange(additionSolids);
        }

        /// <summary>The addition is built against the garage's back wall: its siding and gable come off, and its roof stops
        /// at the wall instead of overhanging into the addition's attic.</summary>
        void SetGarageForAddition(bool on)
        {
            if (garageBackSiding != null) garageBackSiding.SetActive(!on);
            if (garageBackGable != null) garageBackGable.SetActive(!on);
            if (garageRoofNormal != null) foreach (var go in garageRoofNormal) go.SetActive(!on);
            if (garageRoofShort != null) foreach (var go in garageRoofShort) go.SetActive(on);
        }

        bool InAddition => Site != null && level == Level.Main && player != null && player.position.z > 0.09f && Mathf.Abs(player.position.x) < 3f;

        /// <summary>Labels in the bonus room don't show through the garage wall, and the garage's don't show in the room.</summary>
        bool HiddenByAdditionWall(Vector3 world)
        {
            if (Site == null || cam == null) return false;
            bool camIn = cam.transform.position.z > 0.09f, labelIn = world.z > 0.09f;
            if (camIn == labelIn) return false;
            // through the doorway you can still see the other side
            var c = cam.transform.position;
            return !(Mathf.Abs(c.z) < 1.2f && c.x > -2.1f && c.x < -0.9f);
        }

        // ================= what you did: holes, boxes, cables, staples =================

        /// <summary>Rebuilds everything that changes as you work, and the labels on the plan.</summary>
        void RebuildRough()
        {
            var s = Site;
            if (s == null || addition == null) return;
            if (roughLive != null) Destroy(roughLive.gameObject);
            roughLive = new GameObject("Rough-in work").transform;
            roughLive.SetParent(addition, false);
            roughLabels.Clear();
            foreach (var p in s.Plan)
            {
                var b = s.BoxAt(p);
                if (b == null) BuildMark(p); else BuildRoughBox(b);
            }
            foreach (var h in s.Holes) BuildHole(h);
            foreach (var p in s.Pulls) BuildPull(p, RM.Jacket(p.Cable));
            var (top, _) = s.PanelPorts();
            roughLabels.Add((U(top) + new Vector3(0, 0.1f, 0f), "PANEL"));
            if (pullFrom != null) roughLabels.Add((EndPoint(pullFrom) + new Vector3(0, 0.12f, 0), "PULLING FROM HERE"));
            for (int i = 0; i < pullVia.Count; i++) roughLabels.Add((U(s.HolePoint(pullVia[i])) + new Vector3(0, 0.05f, 0), $"via {i + 1}"));
            UpdateRoughPickupLabels();
        }

        Vector3 EndPoint(object end)
        {
            var s = Site;
            return end switch
            {
                RoughBox b => U(s.BoxCenter(b)),
                PanelPoint _ => U(s.PanelPorts().top),
                Hole h => U(s.HolePoint(h)),
                _ => Vector3.zero,
            };
        }

        /// <summary>The builder's mark for a box that isn't up yet: an orange outline where it goes and a crayon line across
        /// the stud.</summary>
        void BuildMark(PlannedBox p)
        {
            var s = Site;
            var def = RoughBoxes.Get(p.Purpose == BoxPurpose.Switches ? "nb2g" : p.Ceiling ? "nbfan" : "nb1g18");
            const float bar = 0.008f;
            GameObject hit;
            if (p.Ceiling)
            {
                var c = U(s.BoxCenter(p, def, 0)) + new Vector3(0, -0.004f, 0);
                float r = (float)def.Width / 2f;
                AddPart("Mark", c + new Vector3(0, 0, r), new Vector3(2 * r, 0.002f, bar), RM.Mark, roughLive);
                AddPart("Mark", c + new Vector3(0, 0, -r), new Vector3(2 * r, 0.002f, bar), RM.Mark, roughLive);
                AddPart("Mark", c + new Vector3(r, 0, 0), new Vector3(bar, 0.002f, 2 * r), RM.Mark, roughLive);
                AddPart("Mark", c + new Vector3(-r, 0, 0), new Vector3(bar, 0.002f, 2 * r), RM.Mark, roughLive);
                hit = AddPart("Mark target", c + new Vector3(0, 0.03f, 0), new Vector3(2 * r + 0.02f, 0.07f, 2 * r + 0.02f), RM.Mark, roughLive, true);
                roughLabels.Add((c + new Vector3(0, -0.06f, 0), $"{p.Id} mark: {p.What}"));
            }
            else
            {
                var w = p.Wall; var m = p.Member;
                double t = Framing.Thick, a0 = m.A + p.Side * t / 2, a1 = a0 + p.Side * def.Width;
                double lo = System.Math.Min(a0, a1), hi = System.Math.Max(a0, a1), y0 = p.Y - def.Height / 2, y1 = p.Y + def.Height / 2;
                WallPart("Mark", w, lo, hi, y1 - bar, y1, 0.004, 0.002, RM.Mark, roughLive);
                WallPart("Mark", w, lo, hi, y0, y0 + bar, 0.004, 0.002, RM.Mark, roughLive);
                WallPart("Mark", w, lo, lo + bar, y0, y1, 0.004, 0.002, RM.Mark, roughLive);
                WallPart("Mark", w, hi - bar, hi, y0, y1, 0.004, 0.002, RM.Mark, roughLive);
                // a crayon tick across the stud's face at the box's top and bottom
                WallPart("Crayon", w, m.A - t / 2, m.A + t / 2, y1 - 0.003, y1 + 0.003, 0.001, 0, RM.Mark, roughLive);
                WallPart("Crayon", w, m.A - t / 2, m.A + t / 2, y0 - 0.003, y0 + 0.003, 0.001, 0, RM.Mark, roughLive);
                hit = WallPart("Mark target", w, lo, hi, y0, y1, 0.02, -def.Depth, RM.Mark, roughLive, true);
                roughLabels.Add((U(w.At((lo + hi) / 2, y1 + 0.06, 0.02)), $"{p.Id} mark: {p.What}"));
            }
            hit.GetComponent<Renderer>().enabled = false;
            MakeClickable(hit, p, "");
        }

        void BuildRoughBox(RoughBox b)
        {
            var s = Site;
            var p = b.Plan; var def = b.Def;
            var mat = def.FanRated ? RM.Steel : RM.BoxBlue;
            const float wall = 0.003f;
            int cables = s.CablesIn(b);
            Vector3 front;
            if (p.Ceiling)
            {
                var c = U(s.BoxCenter(b));
                front = c;
                float dia = (float)def.Width, dep = (float)def.Depth;
                var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                body.name = "Ceiling box";
                body.transform.SetParent(roughLive, false);
                body.transform.localPosition = c + new Vector3(0, dep / 2f, 0);
                body.transform.localScale = new Vector3(dia, dep / 2f, dia);
                body.GetComponent<Renderer>().sharedMaterial = mat;
                body.layer = AdditionLayer;
                Destroy(body.GetComponent<Collider>());
                body.AddComponent<BoxCollider>().size = new Vector3(1.2f, 1.2f, 1.2f);
                MakeClickable(body, b, "");
                var inside = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                inside.transform.SetParent(roughLive, false);
                inside.transform.localPosition = c + new Vector3(0, 0.0015f, 0);
                inside.transform.localScale = new Vector3(dia - 0.006f, 0.001f, dia - 0.006f);
                inside.GetComponent<Renderer>().sharedMaterial = RM.Hole;
                inside.layer = AdditionLayer;
                NoCollider(inside);
                // the bracket nailed to the joist's side
                float jx = (float)p.Member.A + p.Side * (float)Framing.Thick / 2f;
                AddPart("Box bracket", new Vector3((jx + c.x - p.Side * dia / 2f) / 2f, c.y + dep * 0.6f, c.z), new Vector3(Mathf.Abs(c.x - p.Side * dia / 2f - jx) + 0.002f, dep * 0.6f, 0.05f), mat, roughLive);
                if (!b.MadeUp)
                {
                    int i = 0;
                    foreach (var pull in s.PullsAt(b))
                    {
                        Rod("Cable tail", c + new Vector3(i * 0.015f, 0.005f, 0), c + new Vector3(i * 0.015f + 0.03f, -0.16f, 0.02f), 0.01f, RM.Jacket(pull.Cable), roughLive);
                        i++;
                    }
                }
            }
            else
            {
                var w = p.Wall; var m = p.Member;
                double t = Framing.Thick, a0 = m.A + p.Side * t / 2, a1 = a0 + p.Side * def.Width;
                double lo = System.Math.Min(a0, a1), hi = System.Math.Max(a0, a1), y0 = p.Y - def.Height / 2, y1 = p.Y + def.Height / 2;
                double fi = b.SetOutIn * Framing.In, bi = fi - def.Depth;
                WallPart("Box back", w, lo, hi, y0, y1, bi, bi + wall, mat, roughLive);
                WallPart("Box side", w, lo, lo + wall, y0, y1, fi, bi, mat, roughLive);
                WallPart("Box side", w, hi - wall, hi, y0, y1, fi, bi, mat, roughLive);
                WallPart("Box top", w, lo, hi, y1 - wall, y1, fi, bi, mat, roughLive);
                WallPart("Box bottom", w, lo, hi, y0, y0 + wall, fi, bi, mat, roughLive);
                if (def.Gangs == 2) WallPart("Box divider", w, (lo + hi) / 2 - 0.001, (lo + hi) / 2 + 0.001, y0, y1, fi - 0.02, bi, mat, roughLive);
                // the depth-gauge tab against the stud's face, and the two nails through the box into the stud
                WallPart("Depth tab", w, m.A - t / 2, a0, p.Y - 0.012, p.Y + 0.012, fi, fi - 0.004, mat, roughLive);
                var hit = WallPart("Box target", w, lo, hi, y0, y1, fi + 0.005, bi, mat, roughLive, true);
                hit.GetComponent<Renderer>().enabled = false;
                MakeClickable(hit, b, "");
                front = U(w.At((lo + hi) / 2, p.Y, fi));
                var outward = new Vector3((float)w.Nx, 0f, (float)w.Nz);
                if (!b.MadeUp)
                {
                    int i = 0;
                    foreach (var pull in s.PullsAt(b))
                    {
                        var start = U(w.At((lo + hi) / 2 + (i - (cables - 1) / 2.0) * 0.015, p.Y + 0.02, fi - 0.01));
                        Rod("Cable tail", start, start + outward * 0.12f + new Vector3(0, -0.14f, 0), 0.01f, RM.Jacket(pull.Cable), roughLive);
                        i++;
                    }
                }
                else
                {
                    // made up: the jackets end just inside, the grounds spliced, the conductors folded in
                    WallPart("Folded conductors", w, lo + 0.01, hi - 0.01, p.Y - 0.02, p.Y + 0.02, fi - 0.025, fi - 0.045, M.Copper, roughLive);
                    if (b.GroundSpliced) WallPart("Wire nut", w, (lo + hi) / 2 - 0.007, (lo + hi) / 2 + 0.007, p.Y - 0.03, p.Y - 0.012, fi - 0.012, fi - 0.03, M.NutYellow, roughLive);
                }
            }
            string state = b.MadeUp ? "made up" : cables == 0 ? "no cable yet" : cables == 1 ? "1 cable" : $"{cables} cables";
            roughLabels.Add((front + new Vector3(0, p.Ceiling ? -0.08f : 0.09f, 0), $"{p.Id}: {state}"));
        }

        void BuildHole(Hole h)
        {
            var m = h.Member; var w = m.Wall;
            float dia = (float)(h.DiaIn * Framing.In);
            GameObject go;
            if (m.IsPlate)
            {
                var c = U(w.At(h.Pos, w.PlateBottom, w.CavityInset));
                go = Rod("Hole", c - new Vector3(0, 0.002f, 0), c + new Vector3(0, (float)Framing.PlateH + 0.002f, 0), dia, RM.Hole, roughLive, true);
            }
            else
            {
                var st = w.StackAt(m, h.Pos);
                double a0 = st[0].A - Framing.Thick / 2 - 0.002, a1 = st[st.Count - 1].A + Framing.Thick / 2 + 0.002;
                go = Rod("Hole", U(w.At(a0, h.Pos, w.CavityInset)), U(w.At(a1, h.Pos, w.CavityInset)), dia, RM.Hole, roughLive, true);
                if (h.NailPlate) WallPart("Nail plate", w, a0 + 0.002, a1 - 0.002, h.Pos - 0.038, h.Pos + 0.038, 0.0016, 0, RM.Plate, roughLive);
            }
            MakeClickable(go, h, "");
        }

        void BuildPull(Pull p, Material mat)
        {
            var s = Site;
            float dia = p.Cable.Awg <= 10 ? 0.013f : 0.0105f;
            // cables that share a hole or a stud face lie side by side instead of on top of each other
            var off = new Vector3[p.Path.Count];
            for (int i = 0; i < off.Length; i++) off[i] = LaneOffset(p, i, dia);
            // Romex doesn't turn a sharp corner: it sweeps round a bend about 2 in in radius (4-1/2 in is the minimum for NM, 334.24,
            // but a bay corner is drawn tighter than that to stay inside the stud bay)
            int n = p.Path.Count;
            var dirs = new Vector3[n];
            for (int i = 0; i < n; i++) { var d0 = U(p.Path[i].B) - U(p.Path[i].A); dirs[i] = d0.sqrMagnitude > 1e-8f ? d0.normalized : Vector3.up; }
            var cutIn = new float[n]; var cutOut = new float[n];   // how much of each segment's start and end the bend at its vertex takes
            for (int i = 1; i < n; i++)
            {
                if (Vector3.Dot(dirs[i - 1], dirs[i]) > 0.98f || (off[i] - off[i - 1]).sqrMagnitude > 1e-8f) continue;   // straight on, or a jog between lanes
                float lenPrev = (U(p.Path[i - 1].B) - U(p.Path[i - 1].A)).magnitude, lenNext = (U(p.Path[i].B) - U(p.Path[i].A)).magnitude;
                float r = Mathf.Min(0.05f, lenPrev * 0.45f, lenNext * 0.45f);
                cutOut[i - 1] = r; cutIn[i] = r;
            }
            for (int i = 0; i < n; i++)
            {
                var g = p.Path[i];
                var a0 = U(g.A) + off[i] + dirs[i] * cutIn[i];
                var b0 = U(g.B) + off[i] - dirs[i] * cutOut[i];
                var span = new CableSpan { Pull = p, Seg = g };
                MakeClickable(Rod("Cable", a0, b0, dia, mat, roughLive, true), span, "");
                // a short jog where one lane meets the next (or the box it starts or ends at)
                var prevOff = i == 0 ? Vector3.zero : off[i - 1];
                if ((prevOff - off[i]).sqrMagnitude > 1e-8f) Rod("Cable jog", U(g.A) + prevOff, U(g.A) + off[i], dia, mat, roughLive);
                if (i == n - 1 && off[i].sqrMagnitude > 1e-8f) Rod("Cable jog", U(g.B) + off[i], U(g.B), dia, mat, roughLive);
                // the bend into the next segment: a curve from the end of this one to the start of the next
                if (i + 1 < n && cutOut[i] > 0f)
                {
                    var v = U(g.B) + off[i];
                    var from = v - dirs[i] * cutOut[i];
                    var to = v + dirs[i + 1] * cutIn[i + 1];
                    var last = from;
                    const int steps = 6;
                    for (int k = 1; k <= steps; k++)
                    {
                        float t = k / (float)steps;
                        var q = (1 - t) * (1 - t) * from + 2 * (1 - t) * t * v + t * t * to;   // a quadratic curve with the corner as its control point
                        MakeClickable(Rod("Cable bend", last, q, dia, mat, roughLive, true), span, "");
                        last = q;
                    }
                }
            }
            // sharp corners (a jog between lanes) still get a ball at the joint
            for (int i = 1; i < n; i++)
            {
                if (cutIn[i] > 0f) continue;
                var j = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                j.transform.SetParent(roughLive, false);
                j.transform.localPosition = U(p.Path[i].A) + off[i];
                j.transform.localScale = Vector3.one * dia;
                j.GetComponent<Renderer>().sharedMaterial = mat;
                j.layer = AdditionLayer;
                NoCollider(j);
            }
            foreach (double x in p.Staples.Concat(p.Loose))
            {
                var (pt, dir) = PointOn(p, x);
                bool crushed = p.Crushed.Any(c => System.Math.Abs(c - x) < 1e-6);
                bool loose = p.HitsOn(x) < RoughSite.HitsToSet;
                // a started staple stands proud of the cable; a set one sits on it
                var st = AddPart("Staple", pt, new Vector3(dia + 0.012f, loose ? 0.012f : 0.004f, 0.007f), crushed ? M.Red : RM.Plate, roughLive);
                st.transform.localRotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up);
            }
            // a home run's tail goes on into the can, coiled up for trim-out
            foreach (var end in new[] { p.Start, p.End })
                if (end is PanelPoint)
                {
                    var (top, bottom) = s.PanelPorts();
                    var port = (p.Start == end ? p.Path[0].A : p.Path[p.Path.Count - 1].B);
                    bool atTop = System.Math.Abs(port.Y - top.Y) < System.Math.Abs(port.Y - bottom.Y);
                    Rod("Home run tail", U(port), U(port) + new Vector3(0, atTop ? -0.09f : 0.09f, 0), dia, mat, roughLive);
                }
        }

        /// <summary>Where lane k of a shared line sits: 0 on the line, then alternately to one side and the other. Along a
        /// stud or joist run the cables fan out through the wall's thickness; in a level run they stack up.</summary>
        Vector3 LaneOffset(Pull p, int i, float dia)
        {
            int lane = Site.Lane(p, i);
            if (lane == 0) return Vector3.zero;
            float k = ((lane + 1) / 2) * dia * 1.05f * (lane % 2 == 1 ? 1f : -1f);
            var g = p.Path[i];
            var d = U(g.B) - U(g.A);
            if (d.sqrMagnitude < 1e-8f) return Vector3.zero;
            d.Normalize();
            if (Mathf.Abs(d.y) < 0.7f) return Vector3.up * k;   // a level run: stack
            // a vertical run: fan out through the nearest wall's thickness
            FrameWall best = null; double bestD = double.MaxValue;
            foreach (var w in Site.Walls)
            {
                double dn = (g.A.X - w.X0) * -w.Dz + (g.A.Z - w.Z0) * w.Dx;
                double along = (g.A.X - w.X0) * w.Dx + (g.A.Z - w.Z0) * w.Dz;
                // the wall the riser is in: near its line and within its length (at a corner both lines are close)
                double score = System.Math.Abs(dn) + (along < -0.02 || along > w.Length + 0.02 ? 1.0 : 0.0);
                if (score < bestD) { bestD = score; best = w; }
            }
            var n = best == null ? Vector3.forward : new Vector3((float)-best.Dz, 0f, (float)best.Dx);
            // stay inside the stud depth: the fan never reaches the drywall side
            float room = best == null ? 0.03f : (float)best.Depth / 2f - dia / 2f - 0.003f;
            return n * Mathf.Clamp(k, -room, room);
        }

        (Vector3 at, Vector3 dir) PointOn(Pull p, double s)
        {
            for (int i = 0; i < p.Path.Count; i++)
            {
                var g = p.Path[i];
                if (s >= g.S0 - 1e-9 && s <= g.S1 + 1e-9)
                {
                    double f = g.S1 - g.S0 < 1e-9 ? 0 : (s - g.S0) / (g.S1 - g.S0);
                    var o = LaneOffset(p, i, p.Cable.Awg <= 10 ? 0.013f : 0.0105f);
                    var a = U(g.A) + o; var b = U(g.B) + o;
                    var d = b - a;
                    return (Vector3.Lerp(a, b, (float)f), d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.up);
                }
            }
            var last = p.Path[p.Path.Count - 1];
            return (U(last.B), Vector3.up);
        }

        /// <summary>How far along the cable a point you clicked on it is.</summary>
        static double SAt(CableSpan cs, Vector3 hit)
        {
            var a = U(cs.Seg.A); var b = U(cs.Seg.B);
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-6f) return cs.Seg.S0;
            float along = Mathf.Clamp(Vector3.Dot(hit - a, d / len), 0f, len);
            return cs.Seg.S0 + along / len * (cs.Seg.S1 - cs.Seg.S0);
        }

        // ================= materials on the bonus room floor =================

        int CoilLeft(CableDef c)
        {
            var s = Site;
            int used = s != null && s.CableFeet().TryGetValue(c.Id, out int f) ? f : 0;
            return System.Math.Max(0, Carried(c.Id) - used);
        }

        int BoxesLeft(BoxDef d) => System.Math.Max(0, Carried(d.Id) - (Site?.Boxes.Count(b => b.Def == d) ?? 0));

        /// <summary>Rough-in jobs: what you carried in sits on the subfloor a step inside the doorway.</summary>
        void BuildRoughMaterials()
        {
            roughBagLabels.Clear(); roughBagIds.Clear();
            // a pile in the middle of the floor, a step inside the doorway, clear of the walls and their marks
            // everything goes in one grid on the floor: rows across the room, a row further in each time a row fills
            int slot = 0;
            Vector3 Spot() { int k = slot++; return new Vector3(-2.3f + (k % 13) * 0.37f, FloorY, 0.95f + (k / 13) * 0.42f); }
            // used-up coils, stacks and cartons don't take a spot: they get tossed in the back corner, broken down
            var shown = new Dictionary<string, int>();
            bool Empty(string id)
            {
                shown.TryGetValue(id, out int k);
                shown[id] = k + 1;
                return k >= Units(id) - EmptyUnits(id);   // the first ones still have something in them, the rest are spent
            }
            int pile = 0;
            builtEmpties = EmptySignature();
            foreach (var id in tableCables.Concat(tableBoxes).Concat(tableBags).ToList())
            {
                if (!Empty(id)) continue;
                BuildTrash(id, pile++);
            }
            shown.Clear();
            foreach (var def in tableCables.Where(id => !Empty(id)).Select(Catalog.Cable).ToList())
            {
                var go = new GameObject($"Coil {def.Name}");
                go.transform.SetParent(tableItems, false);
                go.transform.localPosition = Spot();
                var coil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                coil.transform.SetParent(go.transform, false);
                coil.transform.localPosition = new Vector3(0, 0.045f, 0);
                coil.transform.localScale = new Vector3(0.3f, 0.045f, 0.3f);
                coil.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(JacketColor(def), 0f, 0.35f);
                NoCollider(coil);
                var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                core.transform.SetParent(go.transform, false);
                core.transform.localPosition = new Vector3(0, 0.046f, 0);
                core.transform.localScale = new Vector3(0.15f, 0.0455f, 0.15f);
                core.GetComponent<Renderer>().sharedMaterial = RM.Cardboard;
                NoCollider(core);
                NoCollider(Box("Wrap", new Vector3(0, 0.047f, 0), new Vector3(0.035f, 0.093f, 0.305f), PanelArt.Mat(new Color(0.9f, 0.9f, 0.9f), 0f, 0.9f), go.transform));
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.045f, 0); col.size = new Vector3(0.3f, 0.1f, 0.3f);
                AddPickup(go, new Pickup { Kind = HeldKind.Cable, Cable = def, Name = def.Name, StockId = def.Id, Label = CoilLabel(def), LabelOffset = new Vector3(0, 0.14f, 0) },
                    $"{def.Name}: grab the end and pull it from box to box (${def.PerFoot:0.00}/ft)");
            }
            foreach (var def in tableBoxes.Where(id => !Empty(id)).Select(RoughBoxes.Get).Where(d => d != null).ToList())
            {
                var go = new GameObject($"Boxes {def.Name}");
                go.transform.SetParent(tableItems, false);
                go.transform.localPosition = Spot();
                var mat = def.FanRated ? RM.Steel : RM.BoxBlue;
                for (int i = 0; i < 3; i++)
                {
                    if (def.Ceiling)
                    {
                        var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        c.transform.SetParent(go.transform, false);
                        c.transform.localPosition = new Vector3(0, 0.03f + i * 0.058f, 0);
                        c.transform.localScale = new Vector3((float)def.Width, 0.028f, (float)def.Width);
                        c.GetComponent<Renderer>().sharedMaterial = mat;
                        NoCollider(c);
                    }
                    else NoCollider(Box("Box", new Vector3(0, 0.04f + i * 0.082f, 0), new Vector3((float)def.Width, 0.08f, (float)def.Height), mat, go.transform));
                }
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.13f, 0); col.size = new Vector3(0.12f, 0.26f, 0.12f);
                AddPickup(go, new Pickup { Kind = HeldKind.NewBox, RoughBox = def, StockId = def.Id, Name = def.Name, Label = $"{def.Short} ({BoxesLeft(def)}{(Units(def.Id) > 1 ? " in all" : "")})", LabelOffset = new Vector3(0, 0.33f, 0) },
                    $"{def.Name}: take one and click a box mark to nail it up");
            }
            foreach (var id in tableBags.Where(id => !Empty(id)).ToList())
            {
                var go = new GameObject("Carton " + id);
                go.transform.SetParent(tableItems, false);
                go.transform.localPosition = Spot();
                var col = id == "wirenut" ? new Color(0.85f, 0.75f, 0.2f) : id == "nailplate" ? new Color(0.55f, 0.57f, 0.6f) : new Color(0.66f, 0.53f, 0.36f);
                NoCollider(Box("Carton", new Vector3(0, 0.04f, 0), new Vector3(0.14f, 0.08f, 0.1f), PanelArt.Mat(col, 0f, 0.3f), go.transform));
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, 0.04f, 0); bc.size = new Vector3(0.15f, 0.09f, 0.11f);
                MakeClickable(go, new RoughBag { Id = id }, BagName(id));
                roughBagLabels.Add((go.transform.position + new Vector3(0, 0.14f, 0), BagLabel(id)));
                roughBagIds.Add(id);
            }
            SetLayer(tableItems, AdditionLayer);
        }

        static string BagName(string id) => id switch
        {
            "staples" => "Box of insulated cable staples",
            "nailplate" => "Box of steel nail plates",
            "wirenut" => "Box of Wirewell wire nuts",
            _ => SupplyHouse.Get(id)?.Name ?? id,
        };

        string BagLabel(string id)
        {
            var s = Site;
            int used = s == null ? 0 : id == "staples" ? s.StaplesUsed : id == "nailplate" ? s.PlatesUsed : id == "wirenut" ? s.WireNutsUsed : 0;
            string what = id == "staples" ? "Staples" : id == "nailplate" ? "Nail plates" : id == "wirenut" ? "Wire nuts" : id;
            return $"{what} ({System.Math.Max(0, Carried(id) - used)})";
        }

        string CoilLabel(CableDef def) => $"{def.Short} ({CoilLeft(def)} ft{(Units(def.Id) > 1 ? " in all" : "")})";

        void UpdateRoughPickupLabels()
        {
            foreach (var p in pickups)
            {
                if (p.Kind == HeldKind.Cable && p.Cable != null && p.StockId != null) p.Label = CoilLabel(p.Cable);
                else if (p.Kind == HeldKind.NewBox && p.RoughBox != null) p.Label = $"{p.RoughBox.Short} ({BoxesLeft(p.RoughBox)}{(Units(p.RoughBox.Id) > 1 ? " in all" : "")})";
            }
            for (int i = 0; i < roughBagLabels.Count; i++)
            {
                string id = roughBagIds.ElementAtOrDefault(i);
                if (id != null) roughBagLabels[i] = (roughBagLabels[i].at, BagLabel(id));
            }
            CheckEmpties();
        }

        // ================= spent materials =================

        readonly List<string> roughBagIds = new List<string>();
        string builtEmpties = "";

        /// <summary>How much of id is left in the room (feet, boxes or pieces).</summary>
        int LeftOf(string id)
        {
            var s = Site;
            if (Catalog.IsCable(id)) return CoilLeft(Catalog.Cable(id));
            if (RoughBoxes.IsBox(id)) return BoxesLeft(RoughBoxes.Get(id));
            int used = s == null ? 0 : id == "staples" ? s.StaplesUsed : id == "nailplate" ? s.PlatesUsed : id == "wirenut" ? s.WireNutsUsed : 0;
            return System.Math.Max(0, Carried(id) - used);
        }

        /// <summary>How many of the coils, stacks or cartons of id you carried in are used up.</summary>
        int EmptyUnits(string id)
        {
            int units = Units(id), per = PerUnit(id);
            if (units == 0 || per >= 1000000) return 0;
            int left = LeftOf(id);
            int stillGoing = (left + per - 1) / per;
            return System.Math.Max(0, units - stillGoing);
        }

        string EmptySignature() => string.Join(",", tableCables.Concat(tableBoxes).Concat(tableBags).Distinct().Select(id => id + ":" + EmptyUnits(id)));

        /// <summary>When a coil, stack or carton runs out, it goes on the pile (once your hands are free of it).</summary>
        void CheckEmpties()
        {
            if (Site == null || tableItems == null) return;
            if (EmptySignature() == builtEmpties) return;
            if (heldItem != null && heldItem.Go != null && heldItem.Go.transform.IsChildOf(tableItems)) return;   // not while you're holding it
            BuildTableItems();
        }

        /// <summary>A spent coil or carton, tossed in the back corner: the cardboard broken down flat, an empty coil's
        /// wrap balled up, the bag a stack of boxes came in.</summary>
        void BuildTrash(string id, int k)
        {
            var go = new GameObject("Spent " + id);
            go.transform.SetParent(tableItems, false);
            // the back corner (north-east, away from the doorway), each piece a little off the last
            float jx = ((k * 37) % 11) / 11f - 0.5f, jz = ((k * 53) % 7) / 7f - 0.5f;
            go.transform.localPosition = new Vector3(2.55f + jx * 0.25f, FloorY + 0.004f + (k % 6) * 0.007f, 3.95f + jz * 0.25f);
            go.transform.localRotation = Quaternion.Euler(0, (k * 47) % 90 - 45, 0);
            if (Catalog.IsCable(id))
            {
                // the shrink wrap off an empty coil, balled up, and its paper label
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "Wrap"; ball.transform.SetParent(go.transform, false);
                ball.transform.localPosition = new Vector3(0, 0.05f, 0);
                ball.transform.localScale = new Vector3(0.16f, 0.09f, 0.13f);
                ball.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(new Color(0.9f, 0.9f, 0.92f), 0f, 0.85f);
                NoCollider(ball);
                NoCollider(Box("Label", new Vector3(0.09f, 0.003f, 0.02f), new Vector3(0.12f, 0.004f, 0.08f), PanelArt.Mat(JacketColor(Catalog.Cable(id)), 0f, 0.3f), go.transform));
            }
            else if (RoughBoxes.IsBox(id))
            {
                // the clear bag the boxes came in, flat on the floor
                NoCollider(Box("Empty bag", new Vector3(0, 0.003f, 0), new Vector3(0.32f, 0.006f, 0.24f), PanelArt.Mat(new Color(0.85f, 0.88f, 0.9f), 0f, 0.9f), go.transform));
            }
            else
            {
                // a carton broken down flat: the four sides in a row, flaps and all
                var col = id == "wirenut" ? new Color(0.85f, 0.75f, 0.2f) : id == "nailplate" ? new Color(0.55f, 0.57f, 0.6f) : new Color(0.66f, 0.53f, 0.36f);
                var m = PanelArt.Mat(col, 0f, 0.3f);
                NoCollider(Box("Flattened carton", new Vector3(0, 0.003f, 0), new Vector3(0.5f, 0.005f, 0.18f), m, go.transform));
                for (int i = 1; i < 4; i++)
                    NoCollider(Box("Fold", new Vector3(-0.25f + i * 0.125f, 0.0058f, 0), new Vector3(0.003f, 0.001f, 0.18f), PanelArt.Mat(col * 0.7f, 0f, 0.3f), go.transform));
            }
        }

        // ================= the tool belt on a rough-in job =================

        void BuildRoughBelt()
        {
            var tools = new List<(GameObject go, Pickup p, string tip)>();
            bool rightAngle = profile.Has("torvik-right-angle"), cordless = profile.Has("torvik-drill-impact");
            string drill = rightAngle ? "Torvik right-angle drill" : cordless ? "Torvik cordless drill" : "Ironside corded drill";
            tools.Add((BuildDrillModel(rightAngle, cordless), new Pickup { Kind = HeldKind.Drill, Name = drill, Label = "Drill", LabelOffset = new Vector3(0, 0.27f, 0) },
                drill + ": bore studs and top plates (R changes the bit)"));
            tools.Add((BuildHammerModel(), new Pickup { Kind = HeldKind.Hammer, Name = "Ironside claw hammer", Label = "Hammer", LabelOffset = new Vector3(0, 0.3f, 0) },
                "Ironside claw hammer: staples, nail plates, and prying a box off"));
            if (profile.Has("kestrel-stapler"))
                tools.Add((BuildStaplerModel(), new Pickup { Kind = HeldKind.Stapler, Name = "Kestrel cable staple gun", Label = "Stapler", LabelOffset = new Vector3(0, 0.22f, 0) },
                    "Kestrel cable staple gun: staples Romex to the framing"));
            if (profile.Has("ironside-pen"))
                tools.Add((BuildMeter("Voltage pen", new Vector3(0.016f, 0.15f, 0.016f), new Color(0.15f, 0.45f, 0.85f), new Color(0.95f, 0.95f, 0.95f)),
                    new Pickup { Kind = HeldKind.Pen, Brand = "Ironside", Name = "Ironside non-contact voltage pen", Label = "Pen", LabelOffset = new Vector3(0, 0.2f, 0) },
                    "Ironside non-contact voltage pen: beeps near anything live"));
            for (int i = 0; i < tools.Count; i++)
            {
                var at = BeltSlot(i, tools.Count);
                AddPouch(at);
                tools[i].go.transform.SetParent(toolBagItems, false);
                tools[i].go.transform.localPosition = at + new Vector3(0, -0.06f, 0);
                AddPickup(tools[i].go, tools[i].p, tools[i].tip);
            }
        }

        GameObject BuildDrillModel(bool rightAngle, bool cordless)
        {
            var go = new GameObject("Drill");
            // made-up colors: Ironside blue-gray, Torvik charcoal with olive
            var body = PanelArt.Mat(cordless || rightAngle ? new Color(0.2f, 0.21f, 0.22f) : new Color(0.25f, 0.36f, 0.5f), 0f, 0.4f);
            var accent = PanelArt.Mat(cordless || rightAngle ? new Color(0.42f, 0.46f, 0.26f) : new Color(0.12f, 0.12f, 0.13f), 0f, 0.4f);
            var chrome = PanelArt.Mat(new Color(0.78f, 0.78f, 0.8f), 1f, 0.7f);
            NoCollider(Box("Grip", new Vector3(0, 0.06f, 0), new Vector3(0.035f, 0.12f, 0.04f), accent, go.transform));
            NoCollider(Box("Motor", new Vector3(0, 0.15f, rightAngle ? 0f : 0.03f), rightAngle ? new Vector3(0.05f, 0.08f, 0.05f) : new Vector3(0.05f, 0.06f, 0.14f), body, go.transform));
            if (cordless || rightAngle) NoCollider(Box("Battery", new Vector3(0, 0.005f, 0.005f), new Vector3(0.06f, 0.035f, 0.08f), body, go.transform));
            else NoCollider(Box("Cord", new Vector3(0, -0.02f, 0), new Vector3(0.01f, 0.06f, 0.01f), accent, go.transform));
            var chuck = Box("Chuck", new Vector3(0, rightAngle ? 0.2f : 0.15f, rightAngle ? 0.03f : 0.115f), new Vector3(0.026f, 0.026f, 0.03f), chrome, go.transform);
            NoCollider(chuck);
            NoCollider(Box("Bit", new Vector3(0, rightAngle ? 0.2f : 0.15f, rightAngle ? 0.08f : 0.17f), new Vector3(0.019f, 0.003f, 0.08f), chrome, go.transform));
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.1f, 0.04f); col.size = new Vector3(0.07f, 0.22f, 0.2f);
            return go;
        }

        GameObject BuildHammerModel()
        {
            var go = new GameObject("Hammer");
            var wood = PanelArt.Mat(new Color(0.72f, 0.55f, 0.32f), 0f, 0.4f);
            var steel = PanelArt.Mat(new Color(0.35f, 0.36f, 0.38f), 0.8f, 0.5f);
            NoCollider(Box("Handle", new Vector3(0, 0.15f, 0), new Vector3(0.025f, 0.3f, 0.018f), wood, go.transform));
            NoCollider(Box("Head", new Vector3(0, 0.3f, 0.01f), new Vector3(0.028f, 0.03f, 0.12f), steel, go.transform));
            var claw = Box("Claw", new Vector3(0, 0.29f, -0.06f), new Vector3(0.02f, 0.02f, 0.05f), steel, go.transform);
            claw.transform.localRotation = Quaternion.Euler(-30f, 0, 0);
            NoCollider(claw);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.16f, 0); col.size = new Vector3(0.05f, 0.33f, 0.14f);
            return go;
        }

        GameObject BuildStaplerModel()
        {
            var go = new GameObject("Staple gun");
            var body = PanelArt.Mat(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.5f);
            var grip = PanelArt.Mat(GripColor, 0f, 0.3f);
            NoCollider(Box("Body", new Vector3(0, 0.09f, 0), new Vector3(0.03f, 0.05f, 0.16f), body, go.transform));
            NoCollider(Box("Handle", new Vector3(0, 0.13f, 0.01f), new Vector3(0.024f, 0.018f, 0.13f), grip, go.transform));
            NoCollider(Box("Nose", new Vector3(0, 0.06f, 0.07f), new Vector3(0.026f, 0.03f, 0.02f), body, go.transform));
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.1f, 0); col.size = new Vector3(0.05f, 0.12f, 0.18f);
            return go;
        }

        string RoughPickupHint(Pickup p)
        {
            if (Site == null) return null;
            switch (p.Kind)
            {
                case HeldKind.Drill:
                    return $"Bit: {Bit.name} (R changes it). Click a stud to bore it where you point; Shift-click another stud on the same wall bores the whole row at that height. Bore a top plate to go up into the attic. ";
                case HeldKind.Hammer:
                    return "Click a cable to drive a staple, a hole (or the stud face over it) for a nail plate, or a box to pry it off. Right-click a cable pulls the nearest staple. ";
                case HeldKind.Stapler:
                    return "Click a cable to staple it to the framing. ";
                case HeldKind.NewBox:
                    return $"Click a box mark to nail it up. Its depth gauge is set {SetOutName(SetOut, p.RoughBox.Ceiling)} (R changes it). ";
                case HeldKind.Cable:
                    return "Click the box (or the panel) the cable starts from, any holes you want it to go through, then the box (or panel) where it ends. It takes the shortest way through the holes you've bored. ";
            }
            return null;
        }

        /// <summary>R: the next drill bit, or the next set-out on the box in your hand.</summary>
        void RoughCycle()
        {
            if (Site == null) return;
            if (heldItem?.Kind == HeldKind.Drill)
            {
                var owned = Enumerable.Range(0, Bits.Length).Where(i => profile.Has(Bits[i].tool)).ToList();
                if (owned.Count == 0) { Say("You only have the one bit."); return; }
                int k = owned.IndexOf(bitIndex);
                bitIndex = owned[(k + 1) % owned.Count];
                Say($"Chucked up the {Bit.name}." + (Bit.dia >= 2 ? " That's for conduit or big bundles: it takes a lot out of a 2x4 (bearing studs: 40% of the width at most)." : ""));
            }
            else if (heldItem?.Kind == HeldKind.NewBox)
            {
                setOutIndex = (setOutIndex + 1) % SetOuts.Length;
                Say($"Depth gauge set: the box's front edge will sit {SetOutName(SetOut, heldItem.RoughBox.Ceiling)}.");
            }
            else Say("R changes the drill bit (with the drill in hand) or a box's depth gauge (with a box in hand).");
        }

        // ================= clicks =================

        /// <summary>A left click on a rough-in job. False: not something this job handles here.</summary>
        bool RoughClick(object target, HeldKind kind)
        {
            var s = Site;
            switch (target)
            {
                case RoughBag bag: Say(BagInfo(bag.Id)); return true;
                case Member m when m.Kind == MemberKind.Joist ? s.Joists.Contains(m) : m.Wall != null && s.Walls.Contains(m.Wall):
                    ClickMember(m, kind); break;
                case Hole h: ClickHole(h, kind); break;
                case PlannedBox p: ClickMark(p, kind); break;
                case RoughBox b: ClickBox(b, kind); break;
                case PanelPoint _: ClickPanelPoint(kind); break;
                case CableSpan cs: ClickCable(cs, kind); break;
                default:
                    if (kind == HeldKind.Cable || kind == HeldKind.NewBox || kind == HeldKind.Drill || kind == HeldKind.Hammer || kind == HeldKind.Stapler)
                    {
                        Say("This job is the rough-in in the bonus room, through the new doorway left of the panel. Use that in there.");
                        return true;
                    }
                    return false;
            }
            ClearIfChanged();
            RebuildRough();
            return true;
        }

        void ClickMember(Member m, HeldKind kind)
        {
            var s = Site;
            if (kind == HeldKind.Cable && pullFrom != null)
            {
                var near = NearestHole(m, lastHit);
                if (near != null) ToggleVia(near);
                else Say("Click a hole to steer the cable through it, or the box (or the panel) where this cable ends.");
                return;
            }
            switch (kind)
            {
                case HeldKind.Drill: Bore(m); return;
                case HeldKind.Hammer:
                {
                    var near = NearestHole(m, lastHit);
                    if (near != null) NailPlate(near);
                    else Say("Hammer: click a cable to staple it, a hole (or the stud face over it) for a nail plate, or a box to pry it off.");
                    return;
                }
                case HeldKind.NewBox:
                {
                    var p = s.Plan.Where(q => q.Member == m && s.BoxAt(q) == null).OrderBy(q => Vector3.Distance(U(s.BoxCenter(q, heldItem.RoughBox, 0)), lastHit)).FirstOrDefault();
                    if (p != null) MountBox(p);
                    else Say($"There's no box marked on that {m.Name}. The builder's marks are the orange outlines: {string.Join(", ", s.Plan.Where(q => s.BoxAt(q) == null).Select(q => q.Id))}.");
                    return;
                }
                case HeldKind.Stapler:
                    Say("Click the cable itself to staple it.");
                    return;
            }
            Say(MemberInfo(m));
        }

        Hole NearestHole(Member m, Vector3 hit)
        {
            var s = Site;
            if (m.Wall == null) return null;
            var w = m.Wall;
            if (m.IsPlate)
            {
                double a = AlongWall(w, hit);
                return s.Holes.Where(h => h.Member == m && System.Math.Abs(h.Pos - a) < 0.07).OrderBy(h => System.Math.Abs(h.Pos - a)).FirstOrDefault();
            }
            double y = hit.y - FloorY;
            return s.Holes.Where(h => !h.Member.IsPlate && h.Member.Wall == w && System.Math.Abs(h.Pos - y) < 0.07 && w.StackAt(m, h.Pos).Contains(h.Member))
                          .OrderBy(h => System.Math.Abs(h.Pos - y)).FirstOrDefault();
        }

        void Bore(Member m)
        {
            var s = Site;
            var bit = Bit;
            if (m.Kind == MemberKind.Joist) { Say(s.WhyCantDrill(m, 0, bit.dia)); return; }
            // Shift-click: the whole row from the last stud you bored to this one, at that stud's height
            if (shiftHeld && rowFrom != null && !m.IsPlate)
            {
                var row = s.Row(rowFrom, m, rowFromY, out string why);
                if (row == null) { Say(why); return; }
                int bored = 0, skipped = 0;
                foreach (var r in row)
                {
                    if (s.WhyCantDrill(r, rowFromY, bit.dia) != null) { skipped++; continue; }
                    if (!Work(WorkAction.Drill)) { Say(status + $" ({bored} bored before that.)"); rowFrom = r; return; }
                    s.Drill(r, rowFromY, bit.dia, bit.name);
                    bored++;
                }
                rowFrom = m;
                Say($"Bored a row of {bored} {Framing.Frac(bit.dia)} in hole(s) at {Framing.FeetIn(rowFromY)}" +
                    (skipped > 0 ? $". {skipped} stud(s) skipped: already bored, doubled up with the one beside it, or in the way." : "."));
                return;
            }
            double pos = m.IsPlate ? AlongWall(m.Wall, lastHit) : lastHit.y - FloorY;
            string no = s.WhyCantDrill(m, pos, bit.dia);
            if (no != null) { Say(no); return; }
            if (!Work(WorkAction.Drill)) return;
            var h = s.Drill(m, pos, bit.dia, bit.name);
            if (m.IsPlate) { Say($"Bored a {h.Size} hole up through the top plate into the attic."); return; }
            rowFrom = m; rowFromY = pos;
            var stack = m.Wall.StackAt(m, pos);
            Say($"Bored a {h.Size} hole through the {(stack.Count > 1 ? "doubled-up " + m.Name + " and " + stack.First(x => x != m).Name : m.Name)} at {Framing.FeetIn(pos)}." +
                (h.NeedsPlate ? $" Only {Framing.Frac(h.EdgeIn)} in of wood to the face: that needs a nail plate (300.4(A)(1))." : "") +
                " Shift-click another stud on this wall to bore the whole row at this height.");
        }

        void NailPlate(Hole h)
        {
            var s = Site;
            string no = s.WhyCantPlate(h);
            if (no != null) { Say(no); return; }
            if (!tableBags.Contains("nailplate")) { Say("Bring a box of nail plates in from your van first."); return; }
            if (s.PlatesUsed + 1 > Carried("nailplate")) { Say("You're out of nail plates. Carry in another box from the van, or the supply house has more."); return; }
            if (!Work(WorkAction.NailPlate)) return;
            s.PutPlate(h);
            Say($"Nailed a steel plate over the {h.Size} hole" + (h.NeedsPlate ? ": it keeps drywall screws out of the cable (300.4(A)(1))." : ". That hole had enough wood around it anyway."));
        }

        void ClickHole(Hole h, HeldKind kind)
        {
            if (kind == HeldKind.Cable && pullFrom != null) { ToggleVia(h); return; }
            if (kind == HeldKind.Hammer) { NailPlate(h); return; }
            if (kind == HeldKind.Drill) { Say("There's a hole there already. Bore beside it, or point at fresh wood."); return; }
            Say(HoleInfo(h));
        }

        void ToggleVia(Hole h)
        {
            if (!pullVia.Remove(h)) pullVia.Add(h);
            Say(pullVia.Count == 0 ? "Not steering through any holes: the cable takes the shortest way."
                : $"Steering the cable through {pullVia.Count} hole(s) you picked, in order. Click one again to drop it. Then click the box (or the panel) where it ends.");
        }

        void ClickMark(PlannedBox p, HeldKind kind)
        {
            if (kind == HeldKind.NewBox) { MountBox(p); return; }
            if (kind == HeldKind.Cable && pullFrom != null) { Say($"Nail a box up at {p.Id} first."); return; }
            Say($"{p.Id}: {p.What}. {p.Label}. " + (p.Ceiling ? "A ceiling box, nailed to the side of the joist." : $"Center {Framing.FeetIn(p.Y)} up, on the side of the {p.Member.Name}.") +
                " Take a box from your stack on the floor and click here to nail it up.");
        }

        void MountBox(PlannedBox p)
        {
            var s = Site;
            var def = heldItem.RoughBox;
            string no = s.WhyCantMount(p, def);
            if (no != null) { Say(no); return; }
            if (BoxesLeft(def) <= 0) { Say($"That was your last {def.Short}. Get more from the van or the supply house."); return; }
            if (!Work(WorkAction.MountBox)) return;
            s.Mount(p, def, SetOut);
            bool impact = profile.Has("torvik-drill-impact");
            Say($"{(impact ? "Screwed" : "Nailed")} a {def.Short} up at {p.Id}, front edge {SetOutName(SetOut, p.Ceiling)}.");
        }

        void ClickBox(RoughBox b, HeldKind kind)
        {
            var s = Site;
            switch (kind)
            {
                case HeldKind.Cable: PullTo(b); return;
                case HeldKind.Hammer:
                {
                    string no = s.WhyCantRemove(b);
                    if (no != null) { Say(no); return; }
                    if (!Work(WorkAction.MountBox)) return;
                    s.Remove(b);
                    Say($"Pried the {b.Def.Short} off at {b.Id}. It goes back on your stack; the mark is still there.");
                    return;
                }
                case HeldKind.None: MakeUpBox(b); return;
                case HeldKind.NewBox: Say($"There's already a {b.Def.Short} at {b.Id}. Pry it off with the hammer to change it."); return;
            }
            Say(BoxInfo(b));
        }

        void MakeUpBox(RoughBox b)
        {
            var s = Site;
            string no = s.WhyCantMakeUp(b);
            if (no != null) { Say(b.MadeUp ? BoxInfo(b) : no); return; }
            bool nut = s.CablesIn(b) >= 2;
            if (nut && !tableBags.Contains("wirenut")) { Say("Bring the wire nuts in from your van first: the grounds get spliced together in here."); return; }
            if (nut && s.WireNutsUsed + 1 > Carried("wirenut")) { Say("You're out of wire nuts. Carry in another box from the van."); return; }
            if (!Work(WorkAction.MakeUp)) return;
            s.MakeUp(b);
            var (need, have, _) = s.Fill(b);
            Say($"Made up {b.Id}: jackets stripped back so a bit of sheath shows inside the box, " + (b.GroundSpliced ? "the grounds spliced with a pigtail for the device, " : "") +
                $"the conductors folded in. Box fill: {need:0.##} of {have:0.##} cu in.");
        }

        void ClickPanelPoint(HeldKind kind)
        {
            if (kind == HeldKind.Cable) { PullTo(Site.Panel); return; }
            Say("The panel's can, from behind. Home runs come down this bay into the top of the can (or up into its bottom). With a coil in hand, click here to start or end a home run. You'll land it on a breaker at trim-out.");
        }

        string EndName(object end) => end switch
        {
            RoughBox b => b.Id,
            PanelPoint _ => "the panel",
            Hole h => $"the hole in the {h.Member.Name}",
            _ => "there",
        };

        void PullTo(object end)
        {
            var s = Site;
            var cable = heldItem.Cable;
            if (cable == null || cable.Kind != CableKind.NM) { Say("Rough-in here is all NM cable (Romex). Bring a coil of it in from the van."); return; }
            if (pullFrom == null)
            {
                pullFrom = end; pullVia.Clear();
                Say($"You fed the end of the {cable.Short} into {EndName(end)}. Click holes to steer it if you like, then click the box (or the panel) where it ends. Right-click stops.");
                return;
            }
            if (end == pullFrom) { Say("That's where this cable starts. Click the box (or the panel) at its other end."); return; }
            var route = s.Route(pullFrom, end, pullVia, out string why);
            if (route == null) { Say(why); return; }
            string no = s.WhyCantPull(cable, route);
            if (no != null) { Say(no); return; }
            var segs = new List<Seg>();
            s.BuildPath(route, segs);
            double len = segs.Count > 0 ? segs[segs.Count - 1].S1 : 0;
            int feet = (int)System.Math.Ceiling((len + Pull.Tail(route[0]) + Pull.Tail(route[route.Count - 1])) / 0.3048);
            int left = CoilLeft(cable);
            if (feet > left) { Say($"That pull takes {feet} ft and there's only {left} ft left in the room. Carry in another coil from the van."); return; }
            if (!Work(WorkAction.PullRun)) return;
            var p = s.AddPull(cable, route);
            int holes = p.Holes.Count();
            Say($"Pulled {p.Feet} ft of {cable.Short} from {EndName(pullFrom)} to {EndName(end)}" + (holes > 0 ? $" through {holes} hole(s)" : "") +
                ". Staple it within a foot of the boxes (8 in at a 1-gang box with no clamps) and every 4-1/2 ft. Click a box (or the panel) to start the next one.");
            pullFrom = null;
            pullVia.Clear();
        }

        void ClickCable(CableSpan cs, HeldKind kind)
        {
            var s = Site;
            var p = cs.Pull;
            if (!s.Pulls.Contains(p)) return;
            if (kind == HeldKind.Stapler || kind == HeldKind.Hammer)
            {
                double at = SAt(cs, lastHit);
                if (!tableBags.Contains("staples")) { Say("Bring a box of cable staples in from your van first."); return; }
                var existing = kind == HeldKind.Hammer ? s.StapleNear(p, at) : null;
                if (existing != null) at = existing.Value;
                double toStart = at, toEnd = p.Length - at;
                var near = toStart <= toEnd ? p.Start : p.End;
                string where = $"{Framing.FeetIn(System.Math.Min(toStart, toEnd))} from {EndName(near)}";
                if (kind == HeldKind.Hammer)
                {
                    // three hits set a staple, the fifth flattens the jacket
                    if (existing != null && p.HitsOn(at) >= RoughSite.HitsToCrush) { Say("That staple's already crushed the jacket. Right-click the cable twice with an empty hand to pull it out and run a new one."); return; }
                    if (existing == null)
                    {
                        string no2 = s.WhyCantStaple(p, at);
                        if (no2 != null) { Say(no2); return; }
                        if (s.StaplesUsed + 1 > Carried("staples")) { Say("You're out of staples. Carry in another box from the van."); return; }
                        if (!Work(WorkAction.Staple)) return;
                    }
                    int h = s.Hit(p, at);
                    Say(h switch
                    {
                        1 => $"Tap. Staple started {where}. Two more hits to set it.",
                        2 => "Whack. One more hit sets it.",
                        3 => $"Whack. Staple set, {where}. Longest unsupported stretch on this cable: {Framing.FeetIn(s.LongestGap(p))}. Stop there: two more hits crush the jacket.",
                        4 => "Whack. That's snug against the jacket now. One more and you'll flatten it.",
                        _ => "WHACK. Too hard: the staple flattened the jacket. A crushed cable is damaged (334.30): right-click it twice with an empty hand to pull it out, and run a new one.",
                    });
                    return;
                }
                string noGun = s.WhyCantStaple(p, at);
                if (noGun != null) { Say(noGun); return; }
                if (s.StaplesUsed + 1 > Carried("staples")) { Say("You're out of staples. Carry in another box from the van."); return; }
                if (!Work(WorkAction.Staple)) return;
                s.Staple(p, at, false);
                Say($"Stapled, {where}. Longest unsupported stretch on this cable: {Framing.FeetIn(s.LongestGap(p))}.");
                return;
            }
            if (kind == HeldKind.Cable && pullFrom != null) { Say("Click a box, the panel or a hole: not another cable."); return; }
            Say(CableInfo(p));
        }

        /// <summary>A right click on a rough-in job. False: the usual (put back what's in your hand).</summary>
        bool RoughRightClick()
        {
            var s = Site;
            if (pullFrom != null)
            {
                pullFrom = null; pullVia.Clear();
                Say("Stopped. You're still holding the coil: click a box (or the panel) to start a cable, or right-click again to set it down.");
                RebuildRough();
                return true;
            }
            var hit = RaycastClickable();
            if (hit?.Target is CableSpan cs && s.Pulls.Contains(cs.Pull))
            {
                if (heldItem == null)
                {
                    if (armedOut != cs.Pull || Time.time - armedAt > 4f)
                    {
                        armedOut = cs.Pull; armedAt = Time.time;
                        Say($"Pull this {cs.Pull.Cable.Short} ({cs.Pull.Feet} ft, {EndName(cs.Pull.Start)} to {EndName(cs.Pull.End)}) back out? It's scrap once it's cut. Right-click it again to pull it.");
                        return true;
                    }
                    armedOut = null;
                    if (!Work(WorkAction.PullRun)) return true;
                    s.RemovePull(cs.Pull);
                    Say($"Pulled the cable back out: {cs.Pull.Feet} ft of scrap, and its staples.");
                    ClearIfChanged(); RebuildRough();
                    return true;
                }
                if (heldItem.Kind == HeldKind.Hammer)
                {
                    double at = SAt(cs, lastHit);
                    int before = cs.Pull.Staples.Count;
                    s.PullStaple(cs.Pull, at);
                    Say(cs.Pull.Staples.Count < before ? "Pulled that staple with the claw." : "There's no staple right there.");
                    ClearIfChanged(); RebuildRough();
                    return true;
                }
            }
            return false;
        }

        // ================= what things are =================

        string RoughTooltip(object t)
        {
            var s = Site;
            if (s == null) return null;
            var kind = heldItem?.Kind ?? HeldKind.None;
            switch (t)
            {
                case Member m when m.Kind == MemberKind.Joist:
                    return "Ceiling joist (2x8)" + (kind == HeldKind.NewBox && s.Plan.Any(q => q.Member == m && s.BoxAt(q) == null) ? ": click to nail the box to it" : "");
                case Member m when m.Wall != null:
                {
                    string lum = $"{Cap(m.Name)} ({(m.Wall.DepthIn > 4 ? "2x6" : "2x4")}, {m.Wall.Name})";
                    if (kind == HeldKind.Drill)
                    {
                        if (shiftHeld && rowFrom != null && !m.IsPlate) return lum + ": bore the whole row from the last stud";
                        string no = s.WhyCantDrill(m, m.IsPlate ? AlongWall(m.Wall, lastHit) : lastHit.y - FloorY, Bit.dia);
                        return lum + ": " + (no ?? $"bore a {Framing.Frac(Bit.dia)} in hole here");
                    }
                    var near = NearestHole(m, lastHit);
                    if (near != null && (kind == HeldKind.Hammer || kind == HeldKind.Cable)) return HoleInfo(near);
                    return lum;
                }
                case Hole h: return HoleInfo(h);
                case PlannedBox p: return $"{p.Id} mark: {p.What}" + (kind == HeldKind.NewBox ? " (click to nail up the box)" : "");
                case RoughBox b: return BoxInfo(b) + (kind == HeldKind.None && !b.MadeUp && s.CablesIn(b) > 0 ? " (click to make it up)" : kind == HeldKind.Cable ? " (click to pull to or from here)" : "");
                case PanelPoint _: return "The panel's can: home runs come in its top" + (kind == HeldKind.Cable ? " (click to pull to or from here)" : "");
                case CableSpan cs:
                {
                    string info = CableInfo(cs.Pull);
                    if (kind == HeldKind.Stapler || kind == HeldKind.Hammer)
                    {
                        double at = SAt(cs, lastHit);
                        var st = kind == HeldKind.Hammer ? s.StapleNear(cs.Pull, at) : null;
                        if (st != null)
                        {
                            int h = cs.Pull.HitsOn(st.Value);
                            return h >= RoughSite.HitsToCrush ? "Crushed staple: the jacket is flattened" : h >= RoughSite.HitsToSet ? $"Staple set ({h} hits). {RoughSite.HitsToCrush - h} more crushes the jacket" : $"Staple started ({h} hit{(h > 1 ? "s" : "")}): {RoughSite.HitsToSet - h} more to set it";
                        }
                        string no = s.WhyCantStaple(cs.Pull, at);
                        return no == null ? (kind == HeldKind.Hammer ? "Click to start a staple here (3 hits sets it, 5 crushes the jacket)" : "Click to staple it here") : no;
                    }
                    return info + (kind == HeldKind.None ? " (right-click twice to pull it out)" : "");
                }
                case RoughBag bag: return BagLabel(bag.Id);
            }
            return null;
        }

        string MemberInfo(Member m)
        {
            if (m.Kind == MemberKind.Joist) return "A 2x8 ceiling joist. Cables cross the attic over the tops of the joists: bore a top plate to get up there.";
            string lum = m.Wall.DepthIn > 4 ? "2x6" : "2x4";
            if (m.IsPlate) return $"The double top plate of the {m.Wall.Name} ({lum}). Bore it in the middle of a bay to run a cable up into the attic.";
            return $"A {lum} {m.Name} in the {m.Wall.Name}" + (m.Wall.Bearing ? " (a bearing wall: holes up to 40% of its width)" : " (non-bearing: holes up to 60% of its width)") +
                ". Take the drill off your belt to bore it.";
        }

        string HoleInfo(Hole h)
        {
            var s = Site;
            int n = s.Pulls.Count(p => p.Anchors.Contains(h));
            string edge = h.Member.IsPlate ? "" : h.NailPlate ? ", nail plate on" : h.NeedsPlate ? $", only {Framing.Frac(h.EdgeIn)} in to the face: needs a nail plate" : "";
            return $"{h.Size} hole in the {h.Member.Name}: {n} of {h.Capacity} cables{edge}";
        }

        string BoxInfo(RoughBox b)
        {
            var s = Site;
            int n = s.CablesIn(b);
            var (need, have, _) = s.Fill(b);
            return $"{b.Id}: {b.Def.Short}, {n} cable(s)" + (n > 0 ? $", fill {need:0.##} of {have:0.##} cu in" : "") + (b.MadeUp ? ", made up" : "") +
                $", set {SetOutName(b.SetOutIn, b.Plan.Ceiling)}";
        }

        string CableInfo(Pull p) =>
            $"{p.Cable.Short}, {EndName(p.Start)} to {EndName(p.End)}: {p.Feet} ft, {p.Staples.Count} staple(s)" + (p.Crushed.Count > 0 ? ", JACKET CRUSHED" : "");

        string BagInfo(string id) => id switch
        {
            "staples" => $"{BagLabel(id)} left. Hold the hammer or the staple gun and click a cable to staple it.",
            "nailplate" => $"{BagLabel(id)} left. Hold the hammer and click a hole that's too close to the face of the stud.",
            "wirenut" => $"{BagLabel(id)} left. They're used when you make up a box with two or more cables: the grounds get spliced.",
            _ => BagName(id),
        };

        // ================= progress, the inspector and the HUD =================

        string RoughBlocker()
        {
            if (lastPayout != null) return "You've been paid for this job. Pick the next work order.";
            var s = Site;
            if (tableCables.Count + tableBoxes.Count == 0 && s.Boxes.Count == 0 && s.Pulls.Count == 0)
                return "Bring Romex, boxes, staples and nail plates in from your van in the driveway (click it, or T beside it). Then go through the new doorway left of the panel.";
            var open = s.Plan.Where(p => s.BoxAt(p) == null).Select(p => p.Id).ToList();
            if (open.Count > 0) return $"Nail up the boxes at the builder's marks: {string.Join(", ", open)}. Take a box from your stack and click its mark.";
            var dry = s.Boxes.Where(b => s.CablesIn(b) == 0).Select(b => b.Id).ToList();
            if (dry.Count > 0) return $"Pull cable to {string.Join(", ", dry)}: bore the studs, grab the end of a coil, and click from box to box (and the panel for the home run).";
            var notMade = s.Boxes.Where(b => !b.MadeUp).Select(b => b.Id).ToList();
            if (notMade.Count > 0) return $"Make up {string.Join(", ", notMade)}: click each box with an empty hand.";
            if (!approved)
                return lastReport != null && !lastReport.Passed && !lastReportIsSelfCheck
                    ? "Fix the inspector's red tags (Tab shows them on the right), then call the inspector again (I)."
                    : "Call the inspector (press I) for the rough inspection.";
            return null;
        }

        void DrawRoughChecklist()
        {
            var s = Site;
            int set = s.Plan.Count(p => s.BoxAt(p) != null), fed = s.Boxes.Count(b => s.CablesIn(b) > 0), made = s.Boxes.Count(b => b.MadeUp);
            bool homeRuns = s.Circuits.All(c => s.Pulls.Any(p => p.HomeRun && p.Boxes.Any(b => b.Plan.Circuit == c.id)));
            Line(set == s.Plan.Count, $"Boxes up at the marks ({set}/{s.Plan.Count})");
            Line(fed == s.Plan.Count && homeRuns, $"Cable to every box, home runs to the panel ({fed}/{s.Plan.Count})");
            Line(made == s.Plan.Count, $"Boxes made up ({made}/{s.Plan.Count})");
            Line(approved, "Rough inspection passed");
            void Line(bool ok, string text) => GUILayout.Label((ok ? "[x] " : "[  ] ") + text, ok ? good : small);
        }

        void DrawRoughPanel()
        {
            var s = Site;
            GUILayout.Space(6);
            GUILayout.Label("<b>The plan</b> (the builder's marks)", wrap);
            foreach (var p in s.Plan)
            {
                var b = s.BoxAt(p);
                string st = b == null ? "no box yet" : $"{b.Def.Short}, {s.CablesIn(b)} cable(s)" + (b.MadeUp ? ", made up" : "");
                GUILayout.Label($"{p.Id}  {p.What}: {st}", b != null && b.MadeUp ? good : small);
            }
            foreach (var c in s.Circuits) GUILayout.Label($"{c.name}: home run to the panel", small);
            if (heldItem?.Kind == HeldKind.Drill) GUILayout.Label($"Drill bit: {Bit.name} (R changes it)", wrap);
            if (heldItem?.Kind == HeldKind.NewBox) GUILayout.Label($"Depth gauge: {SetOutName(SetOut, heldItem.RoughBox.Ceiling)} (R changes it)", wrap);
            if (pullFrom != null) GUILayout.Label($"Pulling from {EndName(pullFrom)}" + (pullVia.Count > 0 ? $", through {pullVia.Count} hole(s) you picked" : ""), good);
            GUILayout.Space(6);
            var feet = s.CableFeet();
            GUILayout.Label($"Materials off your truck: ${job.MaterialCost}" + (feet.Count > 0 ? "  (" + string.Join(", ", feet.Select(kv => $"{kv.Value} ft of {Catalog.Cable(kv.Key)?.Short ?? kv.Key}")) + ")" : ""), wrap);
            GUILayout.Label(tableCables.Count + tableBoxes.Count + tableBags.Count == 0
                ? "Nothing in the bonus room yet. Walk out to your van in the driveway and bring in what this job needs."
                : $"In the bonus room: {tableCables.Count} coil(s), {tableBoxes.Count} stack(s) of boxes, {tableBags.Count} carton(s).", small);
            GUILayout.Space(8);
            if (GUILayout.Button(inspectionCalls == 0 ? "Call the inspector (rough inspection)" : $"Call the inspector (call #{inspectionCalls + 1})", GUILayout.Height(34))) CallInspector();
            if (profile.Level(Skill.CodeKnowledge) >= 2 && GUILayout.Button("Self-check against the code book")) SelfCheck();
        }

        const string RoughHowTo =
            "Rough-in: the bonus room behind the garage is framed and waiting. Go through the new doorway left of the panel. The orange outlines are the builder's marks for the boxes.\n" +
            "At your van (T), bring in coils of Romex, stacks of new-work boxes, and cartons of staples, nail plates and wire nuts. They sit on the floor a step inside the doorway.\n" +
            "Box: take one from a stack and click its mark. R sets its depth gauge: the front edge has to come out flush with the drywall the work order names.\n" +
            "Drill (1 on the belt): click a stud to bore it where you point; Shift-click another stud on the same wall to bore the whole row. Doubled studs get bored together. Bore a top plate to go up into the attic. R changes the bit; mind how close the hole comes to the face (nail plates) and how big it is (40% of a bearing stud, 60% of the others).\n" +
            "Pulling: take a coil, click the box (or the panel's can) where the cable starts, click holes to steer it if you want, then click where it ends. It runs the shortest way through holes you've bored, and over the joists in the attic.\n" +
            "Hammer: click a cable to start a staple, then keep clicking it: 3 hits sets it, a 5th crushes the jacket, a hole for a nail plate, a box to pry it off. The staple gun never crushes. Staple within 12 in of a box (8 in at a 1-gang box with no clamps) and every 4-1/2 ft.\n" +
            "Empty hand: click a box to make it up. Right-click a cable twice to pull it back out (scrap).\n" +
            "Then call the inspector (I). Rough-in ends at the rough inspection: the trim-out comes later.";

        string RoughFingerprint()
        {
            var s = Site;
            if (s == null) return "";
            var sb = new System.Text.StringBuilder("|rough|");
            foreach (var h in s.Holes) sb.Append(h.Id).Append(h.DiaIn).Append(h.NailPlate ? "P" : "").Append(';');
            foreach (var b in s.Boxes) sb.Append(b.Id).Append(b.Def.Id).Append(b.SetOutIn).Append(b.MadeUp ? "M" : "").Append(';');
            foreach (var p in s.Pulls) sb.Append(p.Id).Append(p.Staples.Count).Append('/').Append(p.Loose.Count).Append('/').Append(p.Crushed.Count).Append('/').Append(p.Hits.Values.Sum()).Append(';');
            return sb.ToString();
        }

        void DrawRoughLabels()
        {
            if (Site == null) return;
            foreach (var (at, text) in roughLabels) WorldLabel(at, text, materialLabel, 170);
            foreach (var (at, text) in roughBagLabels) WorldLabel(at, text, materialLabel, 150);
        }

        void ViewAddition()
        {
            LeaveBoxView();
            if (!walkMode) { walkMode = true; cam.fieldOfView = fpFov; }
            GoTo(Level.Main, new Vector3(-1.4f, EyeY, 1.0f), 30f, "The bonus room addition: open framing, ready for rough-in.");
            FacePoint(new Vector3(0.6f, FloorY + 1.1f, 3.4f));
        }
    }
}
