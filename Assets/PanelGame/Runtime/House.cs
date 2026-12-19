// The rancher around the garage: a single-story house you can walk through, with an attic you climb into from the
// hallway and a crawl space under the utility room floor. Rooms are built from a hand-made floor plan (rectangles plus
// doors, cased openings and windows); every room has its own paint, floor, ceiling light on a working switch, outlets,
// and furniture (see HouseRooms.cs). The attic and crawl space are in HouseBelow.cs.
//
// Each room lives on its own layer so its ceiling light only lights that room: no light bleeding through walls.
// Walls keep their colliders so you can't click a switch through a wall; nothing else in the house has one.
using System;
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    /// <summary>Something in the house you use with a click or E: a light switch, the attic ladder, the crawl space hatch.</summary>
    public sealed class HouseUse
    {
        public string Name;
        public Action Do;
    }

    public sealed partial class GameController
    {
        enum Level { Main, Attic, Crawl }
        enum Side { N, S, W, E }   // N is the room's +z wall (toward the garage), W its -x wall
        enum OKind { Door, Cased, Window, Slider, FrontDoor }

        sealed class Room
        {
            public string Name;
            public float X0, Z0, X1, Z1;
            public int Index, Layer;
            public Transform T;
            public Material Paint;
            public bool On = true;
            public string NoOutlets = "";   // sides that get no automatic outlets, like "N" behind the kitchen cabinets
            public bool Decora;
            public RoomUse Use;
            public FloorKind Floor;
            public readonly List<Light> Lights = new List<Light>();
            public readonly List<Material> Glow = new List<Material>();
            public float CX => (X0 + X1) / 2f;
            public float CZ => (Z0 + Z1) / 2f;
            public bool Contains(float x, float z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;
        }

        sealed class Opening
        {
            public bool ZWall;          // true: the wall runs along x at z = Line
            public float Line, Center, Width, Bottom, Top;
            public OKind Kind;
            public int Into = -1;       // doors: the room the door swings into
            public int Hinge = -1;      // -1: hinged at the low end of the opening, +1 at the high end
            public bool Walk => Kind == OKind.Door || Kind == OKind.Cased;
        }

        const float HouseCeilY = FloorY + 2.44f;   // 8 ft ceilings
        const float WallT = 0.06f;                 // each room's wall skin; two rooms back to back make a 4.5 in wall
        // the house's footprint: x from HX0 to HX1, z from HZ0 to the garage's back wall at HZ1. Each house sets its own.
        float HX0 = -7f, HX1 = 12f, HZ0 = -14f;
        const float HZ1 = -4f;
        HousePlan housePlan;
        string builtHouseId;
        const int FirstHouseLayer = 8, AtticLayer = 19, CrawlLayer = 20;
        const int HouseLayers = ((1 << 21) - 1) & ~((1 << FirstHouseLayer) - 1);   // layers 8 to 20
        const int Kitchen = 3, Laundry = 2, Utility = 1, Hallway = 5;

        Transform house;
        Level level = Level.Main;
        readonly List<Room> rooms = new List<Room>();
        readonly List<Opening> openings = new List<Opening>();
        readonly Dictionary<Level, List<Rect>> solids = new Dictionary<Level, List<Rect>>
        {
            { Level.Main, new List<Rect>() }, { Level.Attic, new List<Rect>() }, { Level.Crawl, new List<Rect>() },
        };
        readonly Dictionary<string, Material> houseMats = new Dictionary<string, Material>();
        readonly List<(Transform t, Room r)> fans = new List<(Transform, Room)>();
        Light flashlight;
        Color ambSky, ambEquator, ambGround;

        // ================= floor plan =================

        void LayOutRancher()
        {
            rooms.Clear(); openings.Clear(); outletCounts.Clear(); wallDevices.Clear();
            var rancherPlan = Houses.Rancher();
            void R(string name, float x0, float z0, float x1, float z1, Color paint, string noOutlets = "", bool decora = false)
            {
                var r = new Room { Name = name, X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Index = rooms.Count, Layer = FirstHouseLayer + rooms.Count, NoOutlets = noOutlets, Decora = decora };
                r.Paint = HMat("paint " + name, paint, 0f, 0.12f);
                Surfaces.Dress(r.Paint, Surface.Paint, 1.2f, 0.8f);
                r.Use = rancherPlan.Room(name)?.Use ?? RoomUse.Living;
                rooms.Add(r);
            }
            R("Kid's bedroom", -7f, -7f, -3f, -4f, new Color(0.7f, 0.8f, 0.9f));            // 0
            R("Utility room", -3f, -7f, 0.5f, -4f, new Color(0.86f, 0.85f, 0.82f));         // 1
            R("Laundry room", 0.5f, -7f, 3.5f, -4f, new Color(0.82f, 0.84f, 0.84f), "W", true); // 2
            R("Kitchen", 3.5f, -8.5f, 8f, -4f, new Color(0.93f, 0.91f, 0.86f), "N", true);  // 3
            R("Dining room", 8f, -8.5f, 12f, -4f, new Color(0.78f, 0.74f, 0.66f), "", true); // 4
            R("Hallway", -7f, -8.5f, 3.5f, -7f, new Color(0.88f, 0.86f, 0.81f));             // 5
            R("Main bedroom", -7f, -14f, -2f, -8.5f, new Color(0.67f, 0.74f, 0.65f), "", true); // 6
            R("Main bathroom", -2f, -14f, 0.5f, -11f, new Color(0.92f, 0.92f, 0.9f), "NSWE", true); // 7
            R("Hall bathroom", -2f, -11f, 0.5f, -8.5f, new Color(0.7f, 0.85f, 0.85f), "NSWE"); // 8
            R("Office", 0.5f, -14f, 3.5f, -8.5f, new Color(0.76f, 0.79f, 0.84f));             // 9
            R("Living room", 3.5f, -14f, 12f, -8.5f, new Color(0.8f, 0.76f, 0.68f), "", true); // 10

            void D(bool zWall, float line, float center, int into, int hinge) =>
                openings.Add(new Opening { ZWall = zWall, Line = line, Center = center, Width = 0.9f, Top = 2.05f, Kind = OKind.Door, Into = into, Hinge = hinge });
            void C(bool zWall, float line, float center, float width) =>
                openings.Add(new Opening { ZWall = zWall, Line = line, Center = center, Width = width, Top = 2.1f, Kind = OKind.Cased });
            void W(bool zWall, float line, float center, float width, float bottom = 0.9f, float top = 2.05f) =>
                openings.Add(new Opening { ZWall = zWall, Line = line, Center = center, Width = width, Bottom = bottom, Top = top, Kind = OKind.Window });

            D(true, -4f, 1.9f, Laundry, -1);    // from the garage
            D(true, -7f, -4f, 0, -1);
            D(true, -7f, -1.8f, Utility, 1);
            D(true, -7f, 2.6f, Laundry, 1);
            D(true, -8.5f, -3f, 6, 1);
            D(true, -8.5f, -0.75f, 8, -1);
            D(true, -8.5f, 2f, 9, -1);
            D(false, -2f, -12.5f, 7, -1);
            C(false, 3.5f, -7.75f, 1.3f);       // hallway into the kitchen
            C(true, -8.5f, 6f, 3f);             // kitchen into the living room
            C(true, -8.5f, 10f, 3f);            // dining into the living room
            C(false, 8f, -6.25f, 2.4f);         // kitchen into the dining room
            W(true, -4f, -5f, 1.2f);
            W(true, -4f, 6.2f, 1.2f, 1.07f);    // over the kitchen sink
            W(true, -4f, 10f, 1.6f);
            W(true, -14f, -4.5f, 1.6f);
            W(true, -14f, -0.75f, 0.6f, 1.5f, 2.0f);
            W(true, -14f, 2f, 1.2f);
            W(true, -14f, 5.5f, 1.6f);
            W(false, 12f, -9.6f, 0.6f, 1.3f);   // small windows either side of the fireplace
            W(false, 12f, -12.9f, 0.6f, 1.3f);
            openings.Add(new Opening { ZWall = true, Line = -14f, Center = 9.5f, Width = 1.8f, Top = 2.05f, Kind = OKind.Slider });
            openings.Add(new Opening { ZWall = false, Line = 12f, Center = -5f, Width = 0.9f, Top = 2.05f, Kind = OKind.FrontDoor });
        }

        /// <summary>A generated house: its rooms, doors and windows straight from the plan.</summary>
        void LayOutPlan(HousePlan p)
        {
            rooms.Clear(); openings.Clear(); outletCounts.Clear(); wallDevices.Clear();
            foreach (var pr in p.Rooms.Where(x => x.Use != RoomUse.Garage))
            {
                var r = new Room
                {
                    Name = pr.Name, X0 = (float)pr.X0, Z0 = (float)pr.Z0, X1 = (float)pr.X1, Z1 = (float)pr.Z1, Index = rooms.Count,
                    Layer = FirstHouseLayer + rooms.Count, NoOutlets = pr.NoOutlets ?? "", Decora = pr.Decora, Use = pr.Use, Floor = pr.FloorKind,
                };
                r.Paint = HMat("paint " + pr.Name, new Color((float)pr.R, (float)pr.G, (float)pr.B), 0f, 0.12f);
                Surfaces.Dress(r.Paint, Surface.Paint, 1.2f, 0.8f);
                rooms.Add(r);
            }
            // plan room indices skip nothing before the garage (it's listed last), so Into maps straight across
            foreach (var o in p.Openings)
                openings.Add(new Opening
                {
                    ZWall = o.ZWall, Line = (float)o.Line, Center = (float)o.Center, Width = (float)o.Width, Bottom = (float)o.Bottom, Top = (float)o.Top,
                    Into = o.Into, Hinge = o.Hinge,
                    Kind = o.Kind switch { OpeningKind.Door => OKind.Door, OpeningKind.Cased => OKind.Cased, OpeningKind.Window => OKind.Window, OpeningKind.Slider => OKind.Slider, _ => OKind.FrontDoor },
                });
        }

        /// <summary>Tears down the last customer's house (rooms, attic, crawl space, yard) and builds this job's.</summary>
        void RebuildHouse(HousePlan p)
        {
            if (house != null) Destroy(house.gameObject);
            house = null;
            if (flashlight != null) Destroy(flashlight.gameObject);
            flashlight = null;
            boxWall = null; boxRoom = null; boxHidden.Clear();
            foreach (var m in houseMats.Values) if (m != null) Destroy(m);
            houseMats.Clear();
            level = Level.Main;
            BuildHouse(p);
        }

        // ================= build =================

        void BuildHouse(HousePlan p)
        {
            if (house != null) return;
            housePlan = p;
            builtHouseId = p.Id;
            HX0 = (float)p.X0; HX1 = (float)p.X1; HZ0 = (float)p.Z0;
            AtticHatch = new Vector3((float)p.AtticHatchX, 0f, (float)p.AtticHatchZ);
            CrawlHatch = new Vector3((float)p.CrawlHatchX, 0f, (float)p.CrawlHatchZ);
            house = new GameObject("House").transform;
            fans.Clear();
            foreach (var l in solids.Values) l.Clear();
            if (p.Generated) LayOutPlan(p); else LayOutRancher();
            MakeBelowRoots();
            ambSky = RenderSettings.ambientSkyColor; ambEquator = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 6);
            cam.farClipPlane = 40f;

            // the garage: its walls, the panel wall, and everything you can't walk through
            var g = solids[Level.Main];
            g.AddRange(Obstacles);
            g.Add(Rect.MinMaxRect(-3.3f, -4f, -3f, DoorZ - DoorW / 2f));      // left wall, either side of the open garage door
            g.Add(Rect.MinMaxRect(-3.3f, DoorZ + DoorW / 2f, -3f, 0.3f));
            g.Add(Rect.MinMaxRect(3f, -4f, 3.3f, 0.3f));
            g.Add(Rect.MinMaxRect(-3f, -0.05f, 3f, 0.3f));
            g.Add(Rect.MinMaxRect(-3f, -4.06f, 1.45f, -3.99f));
            g.Add(Rect.MinMaxRect(2.35f, -4.06f, 3f, -3.99f));

            var floors = new[]
            {
                HMat("floor carpet blue", new Color(0.55f, 0.6f, 0.66f), 0f, 0.05f, Carpet, 0f),
                HMat("floor utility", new Color(0.62f, 0.62f, 0.6f), 0f, 0.35f, PanelArt.Noise, 0f),
                HMat("floor tile", new Color(0.9f, 0.88f, 0.84f), 0f, 0.55f, Tile, 0f),
                HMat("floor tile", new Color(0.9f, 0.88f, 0.84f), 0f, 0.55f, Tile, 0f),
                HMat("floor oak", new Color(0.78f, 0.6f, 0.42f), 0f, 0.5f, Planks, 0f),
                HMat("floor oak", new Color(0.78f, 0.6f, 0.42f), 0f, 0.5f, Planks, 0f),
                HMat("floor carpet beige", new Color(0.78f, 0.72f, 0.62f), 0f, 0.05f, Carpet, 0f),
                HMat("floor tile", new Color(0.9f, 0.88f, 0.84f), 0f, 0.55f, Tile, 0f),
                HMat("floor tile", new Color(0.9f, 0.88f, 0.84f), 0f, 0.55f, Tile, 0f),
                HMat("floor carpet gray", new Color(0.55f, 0.55f, 0.55f), 0f, 0.05f, Carpet, 0f),
                HMat("floor oak", new Color(0.78f, 0.6f, 0.42f), 0f, 0.5f, Planks, 0f),
            };
            var ceiling = HMat("ceiling", new Color(0.95f, 0.95f, 0.93f), 0f, 0.05f);
            Surfaces.Dress(ceiling, Surface.Drywall, 1.2f, 1.5f);
            foreach (var r in rooms)
            {
                r.T = new GameObject(r.Name).transform;
                r.T.SetParent(house, false);
                float w = r.X1 - r.X0, d = r.Z1 - r.Z0;
                // floors and ceilings get their own material so the planks and tiles are the right size in every room
                var fm = new Material(p.Generated ? FloorFor(r.Floor) : floors[r.Index]) { mainTextureScale = new Vector2(w / 1.2f, d / 1.2f) };
                HB(r, "Floor", new Vector3(r.CX, FloorY - 0.01f, r.CZ), new Vector3(w, 0.02f, d), fm);
                HB(r, "Ceiling", new Vector3(r.CX, HouseCeilY + 0.006f, r.CZ), new Vector3(w, 0.012f, d), ceiling);
                foreach (Side s in Enum.GetValues(typeof(Side))) BuildSide(r, s);
            }
            if (p.Generated) FurnishGenerated(); else BuildRoomContents();
            BuildAttic();
            BuildCrawlSpace();
            BuildYard();

            flashlight = new GameObject("Flashlight").AddComponent<Light>();
            flashlight.transform.SetParent(cam.transform, false);
            flashlight.type = LightType.Spot;
            flashlight.spotAngle = 75f;
            flashlight.range = 8f;
            flashlight.intensity = 1.6f;
            flashlight.color = new Color(1f, 0.96f, 0.88f);
            flashlight.cullingMask = (1 << AtticLayer) | (1 << CrawlLayer);
            flashlight.shadows = LightShadows.None;
            flashlight.enabled = false;

            // the house never moves (except fan blades and switch rockers), so batch it into a few big meshes
            var still = house.GetComponentsInChildren<MeshRenderer>()
                .Where(m => m.name != "Rocker" && !fans.Any(f => m.transform.IsChildOf(f.t)))
                .Select(m => m.gameObject).ToArray();
            StaticBatchingUtility.Combine(still, house.gameObject);
        }

        /// <summary>One side of a room: wall pieces around its doors and windows, baseboard, trim, doors and glass.</summary>
        void BuildSide(Room r, Side s)
        {
            bool zWall = s == Side.N || s == Side.S;
            float line = Line(r, s);
            float a0 = zWall ? r.X0 : r.Z0, a1 = zWall ? r.X1 : r.Z1;
            var ops = openings.Where(o => o.ZWall == zWall && Mathf.Abs(o.Line - line) < 0.01f && o.Center > a0 && o.Center < a1).OrderBy(o => o.Center).ToList();
            float wallH = HouseCeilY - FloorY;
            float cur = a0;
            foreach (var o in ops)
            {
                float lo = o.Center - o.Width / 2f, hi = o.Center + o.Width / 2f;
                WallPiece(r, s, cur, lo, 0f, wallH, true);
                WallPiece(r, s, lo, hi, o.Top, wallH, false);
                if (o.Bottom > 0f) WallPiece(r, s, lo, hi, 0f, o.Bottom, false);
                if (!o.Walk) solids[Level.Main].Add(Strip(r, s, lo, hi));
                DecorateOpening(r, s, o);
                cur = hi;
            }
            WallPiece(r, s, cur, a1, 0f, wallH, true);

            // outlets every 8 ft or so, clear of doors (NEC 210.52(A) wants one within 6 ft of any point along the wall)
            if (r.NoOutlets.Contains(s.ToString())) return;
            bool Blocked(float v) => v < a0 + 0.3f || v > a1 - 0.3f ||
                ops.Any(o => o.Kind != OKind.Window && Mathf.Abs(v - o.Center) < o.Width / 2f + 0.3f);
            for (float p = a0 + 0.55f; p < a1 - 0.3f; p += 2.4f)
            {
                float at = !Blocked(p) ? p : !Blocked(p + 0.9f) ? p + 0.9f : !Blocked(p - 0.9f) ? p - 0.9f : float.NaN;
                if (!float.IsNaN(at)) Outlet(r, s, at, 0.35f, r.Decora ? OutletStyle.Decora : OutletStyle.Duplex);
            }
        }

        static float Line(Room r, Side s) => s == Side.N ? r.Z1 : s == Side.S ? r.Z0 : s == Side.W ? r.X0 : r.X1;

        static Vector3 Inward(Side s) => s == Side.N ? Vector3.back : s == Side.S ? Vector3.forward : s == Side.W ? Vector3.right : Vector3.left;

        /// <summary>A point on side s: along the wall, at world height y, inset meters into the room from the wall line.</summary>
        static Vector3 WP(Room r, Side s, float along, float y, float inset)
        {
            float line = Line(r, s);
            var b = s == Side.N || s == Side.S ? new Vector3(along, y, line) : new Vector3(line, y, along);
            return b + Inward(s) * inset;
        }

        /// <summary>A box size for side s: alongSize along the wall, depth out from it.</summary>
        static Vector3 WS(Side s, float alongSize, float h, float depth) =>
            s == Side.N || s == Side.S ? new Vector3(alongSize, h, depth) : new Vector3(depth, h, alongSize);

        void WallPiece(Room r, Side s, float a, float b, float y0, float y1, bool fullHeight)
        {
            if (b - a < 0.002f || y1 - y0 < 0.002f) return;
            var go = HB(r, "Wall", WP(r, s, (a + b) / 2f, FloorY + (y0 + y1) / 2f, WallT / 2f), WS(s, b - a, y1 - y0, WallT), r.Paint, true);
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (fullHeight) solids[Level.Main].Add(Strip(r, s, a, b));
            if (y0 <= 0f)   // baseboard
                HB(r, "Baseboard", WP(r, s, (a + b) / 2f, FloorY + 0.045f, WallT + 0.006f), WS(s, b - a, 0.09f, 0.012f), HMat("trim", new Color(0.95f, 0.95f, 0.93f), 0f, 0.5f));
        }

        static Rect Strip(Room r, Side s, float a, float b)
        {
            var p = WP(r, s, a, 0, 0); var q = WP(r, s, b, 0, WallT);
            return Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.z, q.z), Mathf.Max(p.x, q.x), Mathf.Max(p.z, q.z));
        }

        void DecorateOpening(Room r, Side s, Opening o)
        {
            var trim = HMat("trim", new Color(0.95f, 0.95f, 0.93f), 0f, 0.5f);
            float lo = o.Center - o.Width / 2f, hi = o.Center + o.Width / 2f, inset = WallT + 0.008f;
            // casing: two legs and a head
            float legH = o.Top - o.Bottom;
            foreach (float a in new[] { lo - 0.035f, hi + 0.035f })
                HB(r, "Casing", WP(r, s, a, FloorY + o.Bottom + legH / 2f, inset), WS(s, 0.07f, legH, 0.016f), trim);
            HB(r, "Casing head", WP(r, s, o.Center, FloorY + o.Top + 0.035f, inset), WS(s, o.Width + 0.14f, 0.07f, 0.016f), trim);

            switch (o.Kind)
            {
                case OKind.Door when o.Into == r.Index:
                {
                    // the door stands open against the jamb, swung into this room
                    float along = o.Center + o.Hinge * (o.Width / 2f + 0.03f);
                    var mid = WP(r, s, along, FloorY + 1.015f, WallT + 0.43f);
                    var size = WS(s, 0.035f, 2.03f, 0.86f);
                    HB(r, "Door", mid, size, HMat("door", new Color(0.96f, 0.96f, 0.94f), 0f, 0.45f));
                    var knob = WP(r, s, along - o.Hinge * 0.035f, FloorY + 0.95f, WallT + 0.8f);
                    HC(r, "Knob", knob, 0.055f, 0.05f, HMat("brushed nickel", new Color(0.72f, 0.72f, 0.7f), 0.85f, 0.6f), s == Side.N || s == Side.S ? new Vector3(0, 0, 90) : new Vector3(90, 0, 0));
                    var a = mid - new Vector3(size.x, 0, size.z) / 2f; var b = mid + new Vector3(size.x, 0, size.z) / 2f;
                    solids[Level.Main].Add(Rect.MinMaxRect(a.x, a.z, b.x, b.z));
                    break;
                }
                case OKind.Window:
                {
                    float h = o.Top - o.Bottom, y = FloorY + o.Bottom + h / 2f;
                    HB(r, "Glass", WP(r, s, o.Center, y, -0.01f), WS(s, o.Width, h, 0.01f), SkyGlass);
                    HB(r, "Sash", WP(r, s, o.Center, y, 0.0f), WS(s, o.Width, 0.04f, 0.03f), trim);   // meeting rail
                    HB(r, "Mullion", WP(r, s, o.Center, y, 0.0f), WS(s, 0.025f, h, 0.025f), trim);
                    HB(r, "Stool", WP(r, s, o.Center, FloorY + o.Bottom - 0.01f, WallT + 0.02f), WS(s, o.Width + 0.18f, 0.025f, 0.1f), trim);
                    if (r.Use == RoomUse.Kitchen || r.Use == RoomUse.Bath) break;
                    // curtains on a rod
                    var fabric = HMat("curtain " + r.Name, Color.Lerp(r.Paint.color, new Color(0.35f, 0.3f, 0.28f), 0.45f), 0f, 0.1f, PanelArt.Noise, 8f);
                    float top = FloorY + o.Top + 0.15f, len = top - (FloorY + 0.03f);
                    HC(r, "Curtain rod", WP(r, s, o.Center, top, WallT + 0.09f), 0.02f, o.Width + 0.6f, HMat("black metal", new Color(0.08f, 0.08f, 0.08f), 0.6f, 0.4f), s == Side.N || s == Side.S ? new Vector3(0, 0, 90) : new Vector3(90, 0, 0));
                    foreach (float side in new[] { -1f, 1f })
                        HB(r, "Curtain", WP(r, s, o.Center + side * (o.Width / 2f + 0.12f), top - len / 2f, WallT + 0.09f), WS(s, 0.34f, len, 0.04f), fabric);
                    break;
                }
                case OKind.Slider:
                {
                    float h = o.Top, y = FloorY + h / 2f;
                    HB(r, "Slider glass", WP(r, s, o.Center, y, -0.01f), WS(s, o.Width, h, 0.01f), SkyGlass);
                    HB(r, "Slider meeting stile", WP(r, s, o.Center, y, 0.01f), WS(s, 0.06f, h, 0.05f), trim);
                    HB(r, "Slider handle", WP(r, s, o.Center + 0.06f, FloorY + 1.0f, 0.05f), WS(s, 0.02f, 0.2f, 0.02f), HMat("black metal", new Color(0.08f, 0.08f, 0.08f), 0.6f, 0.4f));
                    break;
                }
                case OKind.FrontDoor:
                {
                    var paint = HMat("front door", new Color(0.12f, 0.2f, 0.32f), 0.1f, 0.55f);
                    HB(r, "Front door", WP(r, s, o.Center, FloorY + 1.02f, 0.02f), WS(s, o.Width - 0.02f, 2.04f, 0.045f), paint);
                    HB(r, "Door lite", WP(r, s, o.Center, FloorY + 1.6f, 0.0f), WS(s, 0.4f, 0.5f, 0.05f), SkyGlass);
                    HC(r, "Deadbolt", WP(r, s, o.Center - o.Width / 2f + 0.1f, FloorY + 1.1f, 0.06f), 0.06f, 0.03f, HMat("brass", new Color(0.75f, 0.62f, 0.35f), 0.9f, 0.6f), new Vector3(0, 0, 90));
                    HC(r, "Handle", WP(r, s, o.Center - o.Width / 2f + 0.1f, FloorY + 0.95f, 0.07f), 0.06f, 0.06f, HMat("brass", new Color(0.75f, 0.62f, 0.35f), 0.9f, 0.6f), new Vector3(0, 0, 90));
                    break;
                }
            }
        }

        // ================= wall devices =================

        enum OutletStyle { Duplex, Decora, Gfci, Dryer }

        readonly Dictionary<string, int> outletCounts = new Dictionary<string, int>();

        /// <summary>The next receptacle of its kind in a room. Which breaker feeds it is worked out from each job's panel
        /// (Feed in Electricity.cs), so the same receptacle can be on a different circuit next job.</summary>
        ReceptacleRef NextReceptacle(string room, OutletStyle style)
        {
            string key = room + "|" + (style == OutletStyle.Dryer ? "dryer" : style == OutletStyle.Gfci ? "gfci" : "plain");
            outletCounts.TryGetValue(key, out int i);
            outletCounts[key] = i + 1;
            return new ReceptacleRef { Room = room, Index = i, Gfci = style == OutletStyle.Gfci, Dryer = style == OutletStyle.Dryer };
        }

        void Outlet(Room r, Side s, float along, float y, OutletStyle style, float standOff = 0f)
        {
            int first = r.T.childCount;
            var rr = BuildOutlet(r, s, along, y, style, standOff);
            RegisterWallDevice(r, s, along, y, style, first, rr, null);
        }

        /// <summary>Remembers a receptacle or switch and the pieces it's made of, so a device job can open it up.</summary>
        void RegisterWallDevice(Room r, Side s, float along, float y, OutletStyle style, int firstChild, ReceptacleRef rr, Room controls)
        {
            var wd = new WallDevice { Room = r, Side = s, Along = along, Y = y, Style = style, Ref = rr, Switch = controls != null, Controls = controls };
            for (int i = firstChild; i < r.T.childCount; i++) wd.Parts.Add(r.T.GetChild(i).gameObject);
            wallDevices.Add(wd);
        }

        ReceptacleRef BuildOutlet(Room r, Side s, float along, float y, OutletStyle style, float standOff)
        {
            var white = HMat("device white", new Color(0.95f, 0.95f, 0.93f), 0f, 0.55f);
            var slot = HMat("slot", new Color(0.1f, 0.1f, 0.1f), 0f, 0.2f);
            float inset = WallT + 0.003f + standOff;
            if (style == OutletStyle.Dryer)
            {
                var dplate = HB(r, "Dryer outlet plate", WP(r, s, along, FloorY + y, inset), WS(s, 0.115f, 0.115f, 0.006f), white, true);
                var dref = NextReceptacle(r.Name, style);
                MakeClickable(dplate, dref, "Dryer receptacle");
                HC(r, "Dryer outlet face", WP(r, s, along, FloorY + y, inset + 0.004f), 0.07f, 0.006f, white, s == Side.N || s == Side.S ? new Vector3(90, 0, 0) : new Vector3(0, 0, 90));
                foreach (var (dx, dy) in new[] { (-0.016f, 0.008f), (0.016f, 0.008f), (0f, -0.016f), (0f, 0.024f) })
                    HB(r, "Slot", WP(r, s, along + dx, FloorY + y + dy, inset + 0.008f), WS(s, 0.004f, 0.011f, 0.002f), slot);
                return dref;
            }
            // the plate keeps its collider: a meter, a pen or your hand can use the receptacle
            var plate = HB(r, "Outlet plate", WP(r, s, along, FloorY + y, inset), WS(s, 0.07f, 0.115f, 0.006f), white, true);
            var rr = NextReceptacle(r.Name, style);
            MakeClickable(plate, rr, "Receptacle");
            if (style == OutletStyle.Duplex)
            {
                foreach (float dy in new[] { -0.019f, 0.019f })
                {
                    HB(r, "Outlet face", WP(r, s, along, FloorY + y + dy, inset + 0.004f), WS(s, 0.035f, 0.03f, 0.004f), white);
                    foreach (float dx in new[] { -0.006f, 0.006f })
                        HB(r, "Slot", WP(r, s, along + dx, FloorY + y + dy + 0.003f, inset + 0.0065f), WS(s, 0.0025f, 0.008f, 0.001f), slot);
                }
                return rr;
            }
            HB(r, "Decora face", WP(r, s, along, FloorY + y, inset + 0.004f), WS(s, 0.034f, 0.067f, 0.004f), white);
            float[] faces = style == OutletStyle.Gfci ? new[] { -0.022f, 0.022f } : new[] { -0.016f, 0.016f };
            foreach (float dy in faces)
            foreach (float dx in new[] { -0.006f, 0.006f })
                HB(r, "Slot", WP(r, s, along + dx, FloorY + y + dy, inset + 0.0065f), WS(s, 0.0025f, 0.008f, 0.001f), slot);
            if (style == OutletStyle.Gfci)
            {
                HB(r, "Test button", WP(r, s, along, FloorY + y + 0.004f, inset + 0.007f), WS(s, 0.012f, 0.006f, 0.002f), HMat("gfci test", new Color(0.12f, 0.12f, 0.12f), 0f, 0.5f));
                HB(r, "Reset button", WP(r, s, along, FloorY + y - 0.005f, inset + 0.007f), WS(s, 0.012f, 0.006f, 0.002f), white);
            }
            return rr;
        }

        /// <summary>A rocker switch that turns the room's ceiling lights on and off.</summary>
        void LightSwitch(Room r, Side s, float along, Room controls = null)
        {
            controls = controls ?? r;
            int first = r.T.childCount;
            BuildLightSwitch(r, s, along, controls);
            RegisterWallDevice(r, s, along, 1.2f, OutletStyle.Decora, first, null, controls);
        }

        void BuildLightSwitch(Room r, Side s, float along, Room controls)
        {
            var white = HMat("device white", new Color(0.95f, 0.95f, 0.93f), 0f, 0.55f);
            var plate = HB(r, "Switch plate", WP(r, s, along, FloorY + 1.2f, WallT + 0.003f), WS(s, 0.07f, 0.115f, 0.006f), white, true);
            var rocker = HB(r, "Rocker", WP(r, s, along, FloorY + 1.2f, WallT + 0.008f), WS(s, 0.033f, 0.066f, 0.006f), white);
            rocker.transform.localRotation = Quaternion.AngleAxis(controls.On ? -6f : 6f, s == Side.N || s == Side.S ? Vector3.right : Vector3.forward);
            var target = controls;
            var use = new HouseUse { Name = "Light switch" };
            use.Do = () =>
            {
                SetRoomLights(target, !target.On);
                rocker.transform.localRotation = Quaternion.AngleAxis(target.On ? -6f : 6f, s == Side.N || s == Side.S ? Vector3.right : Vector3.forward);
                Say($"{target.Name} lights {(target.On ? "on" : "off")}.");
            };
            MakeClickable(plate, use, $"{target.Name} light switch (click or E)");
        }

        void SetRoomLights(Room r, bool on)
        {
            r.On = on;
            ApplyRoomLight(r);   // how bright also depends on the voltage the room's circuit is getting (Electricity.cs)
        }

        /// <summary>A ceiling light: the Light itself (this room's layer only) plus a glowing fixture made by the caller.</summary>
        Light RoomLight(Room r, Vector3 at, float range, float intensity = 1.1f)
        {
            var l = new GameObject(r.Name + " light").AddComponent<Light>();
            l.transform.SetParent(r.T, false);
            l.transform.position = at;
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = new Color(1f, 0.93f, 0.82f);
            l.cullingMask = 1 << r.Layer;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            r.Lights.Add(l);
            return l;
        }

        Material GlowMat(Room r, Color c)
        {
            var m = PanelArt.Mat(c, 0f, 0.8f);
            PanelArt.SetEmission(m, c * 1.6f);
            r.Glow.Add(m);
            return m;
        }

        // ================= levels: walking between the house, the attic and the crawl space =================

        void GoTo(Level lv, Vector3 at, float yaw, string say)
        {
            level = lv;
            onLadder = false;
            player.position = at;
            fpYaw = yaw; fpPitch = 8f;
            if (flashlight != null) flashlight.enabled = lv != Level.Main;
            // daylight outside the garage door; the attic and crawl space are dark
            if (cam != null) cam.backgroundColor = lv == Level.Main ? SkyColor : new Color(0.02f, 0.02f, 0.025f);
            if (lv == Level.Main) { RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEquator; RenderSettings.ambientGroundColor = ambGround; }
            else
            {
                float k = lv == Level.Attic ? 0.32f : 0.16f;
                RenderSettings.ambientSkyColor = ambSky * k; RenderSettings.ambientEquatorColor = ambEquator * k; RenderSettings.ambientGroundColor = ambGround * k;
            }
            player.position = new Vector3(at.x, EyeHeight(at.x, at.z), at.z);
            if (say != null) Say(say);
        }

        float EyeHeight(float x, float z)
        {
            switch (level)
            {
                case Level.Attic: return AtticFloorY + Mathf.Clamp(AtticHeadroom(z) - 0.18f, 0.45f, 1.3f);
                case Level.Crawl: return CrawlFloorY + 0.36f;
                default: return onLadder ? LadderEyeY : EyeY;
            }
        }

        bool InGarage => level == Level.Main && player != null && player.position.z > -4f && Mathf.Abs(player.position.x) < 3f;

        /// <summary>Outside: the driveway and yard on the garage door side.</summary>
        bool Outside => level == Level.Main && player != null && player.position.z > -4f && player.position.x <= -3f;

        string WhereAmI()
        {
            if (level == Level.Attic) return "Attic";
            if (level == Level.Crawl) return "Crawl space";
            if (onLadder) return "On the ladder, at the weatherhead";
            if (InAddition) return "Bonus room (rough-in)";
            if (InGarage) return "Garage";
            var p = player.position;
            if (Outside) return NearVan ? "Driveway, at your van" : "Driveway";
            return rooms.FirstOrDefault(r => r.Contains(p.x, p.z))?.Name ?? "House";
        }

        void UpdateHouse()
        {
            float dt = Time.deltaTime;
            foreach (var (t, r) in fans) if (r.On && t != null) t.Rotate(0f, 150f * dt, 0f, Space.Self);
        }

        // ================= helpers =================

        GameObject HB(Room r, string name, Vector3 pos, Vector3 size, Material mat, bool keepCollider = false) =>
            HBox(r.T, r.Layer, name, pos, size, mat, keepCollider);

        GameObject HBox(Transform parent, int layer, string name, Vector3 pos, Vector3 size, Material mat, bool keepCollider = false)
        {
            var go = Box(name, pos, size, mat, parent);
            go.layer = layer;
            if (!keepCollider) NoCollider(go);
            return go;
        }

        GameObject HC(Room r, string name, Vector3 pos, float dia, float height, Material mat, Vector3 euler = default) =>
            HCyl(r.T, r.Layer, name, pos, dia, height, mat, euler);

        GameObject HCyl(Transform parent, int layer, string name, Vector3 pos, float dia, float height, Material mat, Vector3 euler = default, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = new Vector3(dia, height / 2f, dia);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) NoCollider(go);
            return go;
        }

        /// <summary>A cylinder from a to b (pipes, cables, ducts, rods).</summary>
        GameObject Tube(Transform parent, int layer, string name, Vector3 a, Vector3 b, float dia, Material mat)
        {
            if ((b - a).sqrMagnitude < 1e-8f) b = a + Vector3.up * 0.001f;
            var go = HCyl(parent, layer, name, (a + b) / 2f, dia, (b - a).magnitude, mat);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            return go;
        }

        /// <summary>Furniture: a box standing on the floor (y0 above the floor, h tall). solid = you can't walk through it.</summary>
        GameObject F(Room r, string name, float x, float z, float w, float d, float y0, float h, Material mat, bool solid = false)
        {
            var go = HB(r, name, new Vector3(x, FloorY + y0 + h / 2f, z), new Vector3(w, h, d), mat);
            Rounded.Soften(go);   // v1.5: furniture has soft edges
            if (solid) solids[Level.Main].Add(Rect.MinMaxRect(x - w / 2f, z - d / 2f, x + w / 2f, z + d / 2f));
            return go;
        }

        /// <summary>A box on the wall face of side s (pictures, mirrors, cabinets): y is the center height above the floor.</summary>
        GameObject OnWall(Room r, Side s, string name, float along, float y, float w, float h, float depth, Material mat)
        {
            var go = HB(r, name, WP(r, s, along, FloorY + y, WallT + depth / 2f), WS(s, w, h, depth), mat);
            Rounded.Soften(go);
            return go;
        }

        Material HMat(string key, Color c, float metallic = 0f, float smoothness = 0.3f, Texture2D tex = null, float tiling = 1f)
        {
            if (houseMats.TryGetValue(key, out var m)) return m;
            m = PanelArt.Mat(c, metallic, smoothness);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (tiling > 0f) m.mainTextureScale = new Vector2(tiling, tiling);
                Surfaces.BumpFromAlbedo(m, tex == Carpet ? 0.6f : 0.8f);   // board seams, grout lines and carpet pile catch the light
            }
            houseMats[key] = m;
            return m;
        }

        /// <summary>A floor for a generated room: oak, tile, carpet or sheet vinyl.</summary>
        Material FloorFor(FloorKind k) => k switch
        {
            FloorKind.Oak => HMat("floor oak", new Color(0.78f, 0.6f, 0.42f), 0f, 0.5f, Planks, 0f),
            FloorKind.Tile => HMat("floor tile", new Color(0.9f, 0.88f, 0.84f), 0f, 0.55f, Tile, 0f),
            FloorKind.Vinyl => HMat("floor utility", new Color(0.62f, 0.62f, 0.6f), 0f, 0.35f, PanelArt.Noise, 0f),
            _ => HMat("floor carpet " + Mathf.Abs(housePlan?.Seed % 3 ?? 0), new[] { new Color(0.55f, 0.6f, 0.66f), new Color(0.78f, 0.72f, 0.62f), new Color(0.55f, 0.55f, 0.55f) }[Mathf.Abs((housePlan?.Seed ?? 0) % 3)], 0f, 0.05f, Carpet, 0f),
        };

        Material SkyGlass
        {
            get
            {
                if (houseMats.TryGetValue("sky glass", out var m)) return m;
                m = HMat("sky glass", new Color(0.7f, 0.82f, 0.95f), 0f, 0.95f);
                PanelArt.SetEmission(m, new Color(0.62f, 0.75f, 0.92f) * 1.1f);
                return m;
            }
        }

        // ---- procedural textures: oak planks, ceramic tile, carpet ----

        static Texture2D planks, tile, carpet;

        static Texture2D Planks
        {
            get
            {
                if (planks != null) return planks;
                const int n = 256, rows = 8;   // 8 boards across 1.2 m: 15 cm (6 in) oak
                planks = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Planks" };
                var rnd = new System.Random(11);
                var px = new Color32[n * n];
                var tint = new float[rows]; var joint = new int[rows];
                for (int i = 0; i < rows; i++) { tint[i] = 0.82f + (float)rnd.NextDouble() * 0.18f; joint[i] = rnd.Next(n); }
                for (int y = 0; y < n; y++)
                {
                    int row = y * rows / n, inRow = y % (n / rows);
                    for (int x = 0; x < n; x++)
                    {
                        float grain = Mathf.PerlinNoise(x * 0.02f + row * 13f, y * 0.45f) * 0.22f + Mathf.PerlinNoise(x * 0.12f, y * 0.9f + row) * 0.08f;
                        float v = tint[row] * (0.85f + grain);
                        if (inRow == 0 || Mathf.Abs(x - joint[row]) < 1) v *= 0.55f;   // the seams between boards
                        byte b = (byte)(255 * Mathf.Clamp01(v));
                        px[y * n + x] = new Color32(b, b, b, 255);
                    }
                }
                planks.SetPixels32(px); planks.Apply(true);
                return planks;
            }
        }

        static Texture2D Tile
        {
            get
            {
                if (tile != null) return tile;
                const int n = 256, tiles = 4;   // 30 cm (12 in) tiles
                tile = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Tile" };
                var rnd = new System.Random(5);
                var shade = new float[tiles * tiles];
                for (int i = 0; i < shade.Length; i++) shade[i] = 0.9f + (float)rnd.NextDouble() * 0.1f;
                var px = new Color32[n * n];
                int size = n / tiles;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool grout = x % size < 2 || y % size < 2;
                    float v = grout ? 0.62f : shade[(y / size) * tiles + x / size] * (0.95f + Mathf.PerlinNoise(x * 0.07f, y * 0.07f) * 0.05f);
                    byte b = (byte)(255 * Mathf.Clamp01(v));
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
                tile.SetPixels32(px); tile.Apply(true);
                return tile;
            }
        }

        static Texture2D Carpet
        {
            get
            {
                if (carpet != null) return carpet;
                const int n = 128;
                carpet = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Carpet" };
                var rnd = new System.Random(3);
                var px = new Color32[n * n];
                for (int i = 0; i < px.Length; i++)
                {
                    byte b = (byte)(255 * (0.8f + (float)rnd.NextDouble() * 0.2f));
                    px[i] = new Color32(b, b, b, 255);
                }
                carpet.SetPixels32(px); carpet.Apply(true);
                return carpet;
            }
        }
    }
}
