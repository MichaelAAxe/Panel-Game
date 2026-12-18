// The houses you get sent to. Each plan lists its rooms; the panel's existing circuits are built from them, so the
// receptacles you test in a room are fed by a real breaker in the panel. The hand-built rancher's 3D layout lives in
// Runtime/House.cs; every other house is generated here from a seed: its floor plan (rooms, doors, cased openings,
// windows), paint, floors, siding and the family who lives there. Runtime builds and furnishes whatever plan it gets.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    public enum RoomUse { Bedroom, Kitchen, Dining, Living, Family, Bath, Laundry, Utility, Hall, Office, Garage, Basement }
    public enum FloorKind { Carpet, Oak, Tile, Vinyl }
    public enum OpeningKind { Door, Cased, Window, Slider, FrontDoor }

    public sealed class PlanRoom
    {
        public string Name;
        public RoomUse Use;
        public int Floor;   // 0 main floor, 1 second, 2 third, -1 basement
        /// <summary>Its devices are decorator style (rectangular faces, Decora-type plates).</summary>
        public bool Decora;
        // ---- generated houses only: where the room is (world meters, the garage's panel is at the origin) ----
        public double X0, Z0, X1, Z1;
        public double R = 0.88, G = 0.86, B = 0.82;   // wall paint
        public FloorKind FloorKind = FloorKind.Carpet;
        /// <summary>Walls ("N", "S", "W", "E") that get no automatic receptacles, like behind the kitchen counters.</summary>
        public string NoOutlets = "";
        public double W => X1 - X0;
        public double D => Z1 - Z0;
        public bool Contains(double x, double z) => x >= X0 - 1e-6 && x <= X1 + 1e-6 && z >= Z0 - 1e-6 && z <= Z1 + 1e-6;
    }

    /// <summary>A door, cased opening or window in a wall. ZWall: the wall runs along x at z = Line; otherwise along z at
    /// x = Line. Center and Width are along the wall; Bottom and Top are heights above the floor.</summary>
    public sealed class PlanOpening
    {
        public bool ZWall;
        public double Line, Center, Width, Bottom, Top;
        public OpeningKind Kind;
        public int Into = -1;   // doors: the room the door swings into
        public int Hinge = -1;  // -1: hinged at the low end of the opening, +1 at the high end
        public bool Walk => Kind == OpeningKind.Door || Kind == OpeningKind.Cased;
    }

    public sealed class HousePlan
    {
        public string Id;
        public string Name;       // what the work order calls it, e.g. "a 1970s ranch with a crawl space"
        public int Stories = 1;
        public bool Attic = true, Crawl, Basement, BasementFinished;
        public readonly List<PlanRoom> Rooms = new List<PlanRoom>();
        // ---- generated houses ----
        public bool Generated;
        public int Seed;
        public string Customer = "the Millers";
        public double X0 = -7, X1 = 12, Z0 = -14, Z1 = -4;   // the footprint; Z1 is the garage's back wall
        public double AtticHatchX = -5.5, AtticHatchZ = -7.75, CrawlHatchX = -0.4, CrawlHatchZ = -5.2;
        public double SidingR = 0.86, SidingG = 0.84, SidingB = 0.78, ShingleShade = 0.3, DoorR = 0.12, DoorG = 0.2, DoorB = 0.32;
        public readonly List<PlanOpening> Openings = new List<PlanOpening>();

        public PlanRoom Add(string name, RoomUse use, int floor = 0)
        {
            var r = new PlanRoom { Name = name, Use = use, Floor = floor };
            Rooms.Add(r);
            return r;
        }

        public IEnumerable<PlanRoom> OfUse(RoomUse u) => Rooms.Where(r => r.Use == u);
        public PlanRoom Room(string name) => Rooms.FirstOrDefault(r => r.Name == name);
    }

    public static class Houses
    {
        /// <summary>The garage's door into the house: centered at this x on the garage's back wall (z = -4).</summary>
        public const double GarageDoorX = 1.9, GarageZ = -4, GarageHalfW = 3.3;
        /// <summary>The most rooms a house can have: each room gets its own render layer for its lights.</summary>
        public const int MaxRooms = 11;

        /// <summary>The single-story ranch attached to the garage: 11 rooms, an attic and a crawl space.
        /// Names match the rooms built in Runtime/House.cs.</summary>
        public static HousePlan Rancher()
        {
            var h = new HousePlan { Id = "rancher", Name = "a 1970s ranch with a crawl space", Stories = 1, Attic = true, Crawl = true, Customer = "the Dawsons" };
            h.Add("Kid's bedroom", RoomUse.Bedroom);
            h.Add("Utility room", RoomUse.Utility);
            h.Add("Laundry room", RoomUse.Laundry).Decora = true;
            h.Add("Kitchen", RoomUse.Kitchen).Decora = true;
            h.Add("Dining room", RoomUse.Dining).Decora = true;
            h.Add("Hallway", RoomUse.Hall);
            h.Add("Main bedroom", RoomUse.Bedroom).Decora = true;
            h.Add("Main bathroom", RoomUse.Bath).Decora = true;
            h.Add("Hall bathroom", RoomUse.Bath);
            h.Add("Office", RoomUse.Office);
            h.Add("Living room", RoomUse.Living).Decora = true;
            h.Add("Garage", RoomUse.Garage);
            return h;
        }

        public static readonly string[] Ids = { "rancher" };

        /// <summary>How often a job sends you to the hand-built rancher instead of a generated house.</summary>
        public const double RancherChance = 0.15;

        /// <summary>A house id for a job: the rancher now and then, otherwise a generated house from the seed.</summary>
        public static string PickId(Random rng) => rng.NextDouble() < RancherChance ? "rancher" : "gen-" + rng.Next(1, int.MaxValue);

        public static HousePlan Get(string id)
        {
            if (id != null && id.StartsWith("gen-") && int.TryParse(id.Substring(4), out int seed)) return Generate(seed);
            return Rancher();
        }

        // ================= generated ranch houses =================

        static readonly string[] Surnames =
        {
            "Okafor", "Brennan", "Delgado", "Whitfield", "Nakamura", "Kowalski", "Haddad", "Lindqvist", "Ramirez", "Abernathy",
            "Castellano", "Osei", "Pruitt", "Varga", "Holloway", "Mendoza", "Sato", "Fitzgerald", "Novak", "Ibarra",
            "Thibault", "Ellison", "Marchetti", "Quinlan", "Byrne", "Achebe", "Lindgren", "Petrov", "Gallagher", "Reyes",
        };

        static readonly (string era, double r, double g, double b)[] Sidings =
        {
            ("1960s", 0.86, 0.84, 0.78), ("1970s", 0.74, 0.66, 0.52), ("1980s", 0.62, 0.68, 0.72), ("1990s", 0.9, 0.88, 0.82),
            ("2000s", 0.55, 0.6, 0.55), ("1950s", 0.82, 0.76, 0.62), ("2010s", 0.42, 0.45, 0.48), ("1970s", 0.7, 0.75, 0.68),
        };

        static readonly (double r, double g, double b)[] Paints =
        {
            (0.93, 0.91, 0.86), (0.86, 0.85, 0.82), (0.82, 0.84, 0.84), (0.78, 0.74, 0.66), (0.67, 0.74, 0.65), (0.7, 0.8, 0.9),
            (0.76, 0.79, 0.84), (0.8, 0.76, 0.68), (0.92, 0.88, 0.78), (0.72, 0.68, 0.74), (0.85, 0.78, 0.7), (0.7, 0.85, 0.85),
        };

        /// <summary>A single-story ranch behind the garage. The north band (along the garage) holds the laundry (the
        /// garage door opens into it), a utility room and a bedroom or two; a hallway runs west from the kitchen; the
        /// south band has the main bedroom, two stacked baths and an office or bedroom. The kitchen and dining room
        /// face the garage side, the living room runs across the back to a slider.</summary>
        public static HousePlan Generate(int seed)
        {
            var rng = new Random(seed);
            double Rn(double a, double b) => Math.Round(a + rng.NextDouble() * (b - a), 2);
            var siding = Sidings[rng.Next(Sidings.Length)];
            var h = new HousePlan
            {
                Id = "gen-" + seed, Seed = seed, Generated = true, Stories = 1, Attic = true, Crawl = true,
                Customer = "the " + Surnames[rng.Next(Surnames.Length)] + "s",
                SidingR = siding.r, SidingG = siding.g, SidingB = siding.b, ShingleShade = Rn(0.18, 0.42),
            };
            var doorColors = new[] { (0.12, 0.2, 0.32), (0.45, 0.1, 0.08), (0.1, 0.25, 0.15), (0.08, 0.08, 0.08), (0.9, 0.9, 0.88) };
            (h.DoorR, h.DoorG, h.DoorB) = doorColors[rng.Next(doorColors.Length)];
            bool decora = rng.NextDouble() < 0.5;   // updated houses have decorator devices in the main rooms
            h.Name = $"a {siding.era} ranch with a crawl space";

            double zg = GarageZ;
            double nd = Rn(3.0, 3.6), hd = Rn(1.25, 1.5), sd = Rn(4.6, 5.6);
            double zn = zg - nd, zh = zn - hd, z0 = zh - sd;
            double xp = Rn(3.0, 4.2);                       // where the private wing ends and the kitchen starts
            double lx0 = Rn(0.2, 1.0);                      // laundry from lx0 to xp: the garage door (x 1.9) opens into it
            bool utility = rng.NextDouble() < 0.75;
            double ux0 = utility ? lx0 - Rn(2.4, 3.2) : lx0;
            int northBeds = utility ? 1 : 2;
            var northW = new List<double>();
            for (int i = 0; i < northBeds; i++) northW.Add(Rn(3.0, 3.8));
            int extras = 1;                                 // south band rooms past the baths: an office or a bedroom
            double bw = Rn(2.2, 2.6);
            double needSouth = 3.8 + bw + 2.8 * extras;
            double north = (xp - ux0) + northW.Sum();
            if (north < needSouth) northW[0] += needSouth - north;
            double x0 = Math.Round(ux0 - northW.Sum(), 2);
            double kw = Rn(3.6, 4.6), dw = Rn(3.2, 4.2);
            double xk = xp + kw, x1 = Math.Round(xk + dw, 2);
            h.X0 = x0; h.X1 = x1; h.Z0 = Math.Round(z0, 2); h.Z1 = zg;

            PlanRoom Room(string name, RoomUse use, double a0, double b0, double a1, double b1, FloorKind fk, bool dec, string noOut = "")
            {
                var p = Paints[rng.Next(Paints.Length)];
                var r = h.Add(name, use);
                r.X0 = Math.Round(a0, 2); r.Z0 = Math.Round(b0, 2); r.X1 = Math.Round(a1, 2); r.Z1 = Math.Round(b1, 2);
                (r.R, r.G, r.B) = p; r.FloorKind = fk; r.Decora = dec; r.NoOutlets = noOut;
                return r;
            }
            FloorKind Soft() => rng.NextDouble() < 0.55 ? FloorKind.Carpet : FloorKind.Oak;
            FloorKind Living() => rng.NextDouble() < 0.7 ? FloorKind.Oak : FloorKind.Carpet;

            // ---- north band, west to east ----
            double cx = x0;
            var bedNames = new List<string> { "Kid's bedroom", "Guest bedroom", "Bedroom 3" };
            int bedName = 0;
            var northRooms = new List<PlanRoom>();
            foreach (var w in northW) { northRooms.Add(Room(bedNames[bedName++], RoomUse.Bedroom, cx, zn, cx + w, zg, Soft(), false)); cx += w; }
            if (utility) northRooms.Add(Room("Utility room", RoomUse.Utility, ux0, zn, lx0, zg, FloorKind.Vinyl, false));
            var laundry = Room("Laundry room", RoomUse.Laundry, lx0, zn, xp, zg, rng.NextDouble() < 0.5 ? FloorKind.Tile : FloorKind.Vinyl, decora, "W");
            northRooms.Add(laundry);
            // ---- the hallway ----
            var hall = Room("Hallway", RoomUse.Hall, x0, zh, xp, zn, rng.NextDouble() < 0.5 ? FloorKind.Oak : FloorKind.Carpet, false);
            // ---- south band ----
            double southW = xp - x0, extraW = Math.Max(2.8, Math.Min(3.8, Rn(2.8, 3.8)));
            double mainW = southW - bw - extraW;
            if (mainW > 5.4) { extraW += mainW - 5.4; mainW = 5.4; }
            double bx0 = x0 + mainW, bx1 = bx0 + bw;
            double split = zh - Rn(2.1, 2.5);              // the hall bath (north) and the main bath (south) share this wall
            var mainBed = Room("Main bedroom", RoomUse.Bedroom, x0, z0, bx0, zh, Soft(), decora);
            var mainBath = Room("Main bathroom", RoomUse.Bath, bx0, z0, bx1, split, FloorKind.Tile, decora, "NSWE");
            var hallBath = Room("Hall bathroom", RoomUse.Bath, bx0, split, bx1, zh, FloorKind.Tile, false, "NSWE");
            bool office = rng.NextDouble() < 0.5;
            var extra = Room(office ? "Office" : bedNames[bedName++], office ? RoomUse.Office : RoomUse.Bedroom, bx1, z0, xp, zh, Soft(), false);
            // ---- the open side: kitchen and dining along the garage side, living room across the back ----
            var kitchen = Room("Kitchen", RoomUse.Kitchen, xp, zh, xk, zg, rng.NextDouble() < 0.6 ? FloorKind.Tile : FloorKind.Oak, decora, "N");
            var dining = Room("Dining room", RoomUse.Dining, xk, zh, x1, zg, Living(), decora);
            var living = Room("Living room", RoomUse.Living, xp, z0, x1, zh, Living(), decora);
            // the hand-built rancher's room order is different, but nothing depends on it

            int I(PlanRoom r) => h.Rooms.IndexOf(r);
            void Door(bool zWall, double line, double lo, double hi, PlanRoom into, double width = 0.85)
            {
                // somewhere along the shared stretch, clear of the corners
                double a = lo + 0.15 + width / 2, b = hi - 0.15 - width / 2;
                double c = b <= a ? (lo + hi) / 2 : Rn(a, b);
                h.Openings.Add(new PlanOpening { ZWall = zWall, Line = Math.Round(line, 2), Center = Math.Round(c, 2), Width = width, Top = 2.05, Kind = OpeningKind.Door, Into = I(into), Hinge = rng.NextDouble() < 0.5 ? -1 : 1 });
            }
            void Cased(bool zWall, double line, double lo, double hi, double width)
            {
                width = Math.Min(width, hi - lo - 0.3);
                double c = (lo + hi) / 2;
                h.Openings.Add(new PlanOpening { ZWall = zWall, Line = Math.Round(line, 2), Center = Math.Round(c, 2), Width = Math.Round(width, 2), Top = 2.1, Kind = OpeningKind.Cased });
            }
            // from the garage into the laundry, then the laundry to the hallway
            h.Openings.Add(new PlanOpening { ZWall = true, Line = zg, Center = GarageDoorX, Width = 0.9, Top = 2.05, Kind = OpeningKind.Door, Into = I(laundry), Hinge = -1 });
            foreach (var r in northRooms) Door(true, zn, r.X0, r.X1, r);
            Door(true, zh, mainBed.X0, mainBed.X1, mainBed);
            Door(true, zh, hallBath.X0, hallBath.X1, hallBath, 0.75);
            Door(true, zh, extra.X0, extra.X1, extra);
            Door(false, bx0, mainBath.Z0, mainBath.Z1, mainBath, 0.75);   // the main bath opens off the main bedroom
            Cased(false, xp, zh, zn, 1.1);                                   // hallway into the kitchen
            Cased(false, xk, zh + 0.3, zg - 0.3, Rn(1.8, 2.6));              // kitchen into the dining room
            Cased(true, zh, xp + 0.3, xk - 0.3, Rn(2.2, 3.0));               // kitchen into the living room
            Cased(true, zh, xk + 0.3, x1 - 0.3, Rn(2.0, 3.0));               // dining into the living room

            // ---- outside: front door, slider, windows ----
            h.Openings.Add(new PlanOpening { ZWall = false, Line = x1, Center = Math.Round((dining.Z0 + dining.Z1) / 2, 2), Width = 0.9, Top = 2.05, Kind = OpeningKind.FrontDoor });
            double sc = Rn(living.X0 + 1.4, living.X1 - 1.4);
            h.Openings.Add(new PlanOpening { ZWall = true, Line = z0, Center = Math.Round(sc, 2), Width = 1.8, Top = 2.05, Kind = OpeningKind.Slider });
            foreach (var r in h.Rooms) Windows(h, r, rng);

            // ---- hatches: the attic from the hallway, the crawl space from the utility room (or the hallway) ----
            h.Add("Garage", RoomUse.Garage);   // the garage is the same for every house; it has no plan geometry
            h.AtticHatchX = Math.Round(x0 + Math.Min(2.2, (xp - x0) / 3), 2); h.AtticHatchZ = Math.Round((zh + zn) / 2, 2);
            var under = h.Rooms.FirstOrDefault(r => r.Use == RoomUse.Utility);
            if (under != null) { h.CrawlHatchX = Math.Round(under.X1 - 0.6, 2); h.CrawlHatchZ = Math.Round(under.Z0 + 0.7, 2); }
            else { h.CrawlHatchX = Math.Round(xp - 1.6, 2); h.CrawlHatchZ = Math.Round((zh + zn) / 2, 2); }
            return h;
        }

        /// <summary>Windows on a room's outside walls (not the garage wall), clear of doors and of each other.</summary>
        static void Windows(HousePlan h, PlanRoom r, Random rng)
        {
            bool bath = r.Use == RoomUse.Bath;
            if (r.Use == RoomUse.Hall || r.Use == RoomUse.Utility || r.Use == RoomUse.Laundry) return;
            foreach (var side in new[] { "N", "S", "W", "E" })
            {
                bool zWall = side == "N" || side == "S";
                double line = side == "N" ? r.Z1 : side == "S" ? r.Z0 : side == "W" ? r.X0 : r.X1;
                bool outside = side == "N" ? Math.Abs(line - h.Z1) < 1e-6 : side == "S" ? Math.Abs(line - h.Z0) < 1e-6
                             : side == "W" ? Math.Abs(line - h.X0) < 1e-6 : Math.Abs(line - h.X1) < 1e-6;
                if (!outside) continue;
                double lo = zWall ? r.X0 : r.Z0, hi = zWall ? r.X1 : r.Z1;
                // the stretch of the north wall that's the garage gets no windows
                var spans = new List<(double lo, double hi)> { (lo, hi) };
                if (side == "N") spans = Cut(spans, -GarageHalfW, GarageHalfW);
                foreach (var o in h.Openings.Where(o => o.ZWall == zWall && Math.Abs(o.Line - line) < 1e-6))
                    spans = Cut(spans, o.Center - o.Width / 2 - 0.35, o.Center + o.Width / 2 + 0.35);
                foreach (var (a, b) in spans)
                {
                    double room = b - a - 0.5;
                    if (room < 0.7) continue;
                    double w = bath ? 0.6 : r.Use == RoomUse.Kitchen ? 1.2 : Math.Min(room, rng.NextDouble() < 0.5 ? 1.2 : 1.6);
                    if (w > room) w = Math.Floor(room * 10) / 10;
                    if (w < 0.6) continue;
                    int n = !bath && (b - a) / 3 >= w + 0.4 ? 2 : 1;   // two only if they clear each other
                    for (int i = 0; i < n; i++)
                    {
                        double c = a + (b - a) * (i + 1) / (n + 1);
                        double bottom = bath ? 1.5 : r.Use == RoomUse.Kitchen ? 1.07 : 0.9, top = bath ? 2.0 : 2.05;
                        h.Openings.Add(new PlanOpening { ZWall = zWall, Line = line, Center = Math.Round(c, 2), Width = w, Bottom = bottom, Top = top, Kind = OpeningKind.Window });
                    }
                    if (bath || r.Use == RoomUse.Kitchen) break;   // one is plenty
                }
            }
        }

        static List<(double lo, double hi)> Cut(List<(double lo, double hi)> spans, double a, double b)
        {
            var o = new List<(double, double)>();
            foreach (var (lo, hi) in spans)
            {
                if (b <= lo || a >= hi) { o.Add((lo, hi)); continue; }
                if (a > lo) o.Add((lo, a));
                if (b < hi) o.Add((b, hi));
            }
            return o;
        }
    }
}
