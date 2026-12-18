// Rough-in (v0.5): new work in open framing, before the drywall goes up. The site is a framed bonus room the owners are
// adding onto the back of the garage: its studs, plates, door and window openings and ceiling joists; the boxes the plan
// calls for; the holes you bore; the cables you pull box to box and home to the panel; the staples; and the rough
// inspection. Plain C#, no Unity, so it can be unit tested outside Unity.
//
// Coordinates: x and z are the game world's, in meters; y is height above the floor (the Runtime adds the floor level).
// The room is on the left of each wall as you walk along it, and its "a" axis runs that way from the wall's start.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PanelGame.Core
{
    /// <summary>A point in the world: x and z in meters, y meters above the floor.</summary>
    public struct P3
    {
        public double X, Y, Z;
        public P3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static P3 operator +(P3 a, P3 b) => new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 operator *(P3 a, double k) => new P3(a.X * k, a.Y * k, a.Z * k);
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public static double Dist(P3 a, P3 b) => (a - b).Length;
        public static P3 Lerp(P3 a, P3 b, double t) => a + (b - a) * t;
    }

    public static class Framing
    {
        public const double In = 0.0254;
        public const double Thick = 1.5 * In;          // the thickness of a 2x
        public const double PlateH = 3 * In;           // double top plate
        public const double SoleH = 1.5 * In;          // bottom plate
        public const double SillH = 1.5 * In;          // the flat 2x under a window
        public const double OnCenter = 16 * In;
        public const double JoistDepth = 7.25 * In;    // 2x8 ceiling joists
        public const double HeaderDepth = 9.25 * In;   // 2x10 headers
        /// <summary>4-1/2 ft: the most NM cable can go between supports (334.30).</summary>
        public const double MaxSupport = 54 * In;

        /// <summary>Inches to the nearest eighth, the way a tape reads: 1-1/4, 3/4, 16.</summary>
        public static string Frac(double inches)
        {
            int eighths = (int)Math.Round(inches * 8);
            int whole = eighths / 8, rem = eighths % 8;
            if (rem == 0) return whole.ToString(CultureInfo.InvariantCulture);
            int num = rem, den = 8;
            while (num % 2 == 0) { num /= 2; den /= 2; }
            return (whole > 0 ? whole + "-" : "") + num + "/" + den;
        }

        public static string InchesOf(double meters) => Frac(meters / In) + " in";

        /// <summary>A height or distance in feet and inches, like 2 ft 8 in.</summary>
        public static string FeetIn(double meters)
        {
            int inches = (int)Math.Round(meters / In);
            return inches >= 12 ? $"{inches / 12} ft {inches % 12} in" : $"{inches} in";
        }
    }

    public enum MemberKind { Stud, King, Jack, Cripple, TopPlate, Joist }

    /// <summary>A piece of framing you can bore: a stud (or a king, jack or cripple at an opening), a wall's double top
    /// plate, or a ceiling joist.</summary>
    public sealed class Member
    {
        public int Index;
        public FrameWall Wall;      // null for a joist
        public MemberKind Kind;
        /// <summary>Walls: center along the wall (for the top plate, its middle). Joists: x.</summary>
        public double A;
        public double Y0, Y1;
        /// <summary>The first or last stud of a wall: boring it goes on through the corner into the next wall.</summary>
        public bool End;
        public bool IsPlate => Kind == MemberKind.TopPlate;
        public double DepthIn => Wall?.DepthIn ?? 7.25;

        public string Name => Kind switch
        {
            MemberKind.King => "king stud",
            MemberKind.Jack => "jack stud",
            MemberKind.Cripple => "cripple stud",
            MemberKind.TopPlate => "top plate",
            MemberKind.Joist => "ceiling joist",
            _ => End ? "corner stud" : "stud",
        };
    }

    /// <summary>A rough opening between the jack studs: a door, a window, or (Panel) the panel's can recessed in a bay,
    /// which nothing gets past.</summary>
    public sealed class Opening
    {
        public double A0, A1;
        public double Sill, Head;
        public bool Door, Panel;
        public double HeaderTop => Head + Framing.HeaderDepth;
        /// <summary>The height range no cable can cross: the doorway, the window and its sill and header, or the can.</summary>
        public double BlockY0 => Panel ? Sill : Door ? 0 : Sill - Framing.SillH;
        public double BlockY1 => Panel ? Head : HeaderTop;
        public string Name => Door ? "doorway" : Panel ? "panel" : "window";
    }

    public sealed class FrameWall
    {
        public string Id, Name;
        public double X0, Z0, Dx, Dz, Length;
        public double Height = 2.75;
        public double DepthIn = 3.5;
        public bool Bearing;
        public readonly List<Opening> Openings = new List<Opening>();
        public readonly List<Member> Members = new List<Member>();
        public Member TopPlate;
        public FrameWall Next, Prev;

        public double Nx => -Dz;
        public double Nz => Dx;
        public double Depth => DepthIn * Framing.In;
        public double PlateBottom => Height - Framing.PlateH;
        /// <summary>A point on the wall: along it, at a height, and inset toward the room (negative: into the cavity).</summary>
        public P3 At(double a, double y, double inset = 0) => new P3(X0 + Dx * a + Nx * inset, y, Z0 + Dz * a + Nz * inset);
        public double CavityInset => -Depth / 2;
        public IEnumerable<Member> Studs => Members.Where(m => !m.IsPlate);

        /// <summary>Lays out the studs: 16 in on center from the wall's start, the corner studs, a king and a jack each side of
        /// every opening with cripples above the header and under a window, and any extra studs (the panel's bay).</summary>
        public void Frame(IEnumerable<double> extraStuds = null)
        {
            const double t = Framing.Thick;
            var extra = (extraStuds ?? Enumerable.Empty<double>()).ToList();
            double sole = Framing.SoleH, top = PlateBottom;
            var spots = new List<(double a, MemberKind k, double y0, double y1)>();
            var centers = new List<double> { t / 2, Length - t / 2 };
            for (double c = Framing.OnCenter; c < Length - 1.5 * t; c += Framing.OnCenter) centers.Add(c);
            foreach (double c in centers)
            {
                var o = Openings.FirstOrDefault(op => !op.Panel && c > op.A0 - 2.5 * t && c < op.A1 + 2.5 * t);
                if (o != null)
                {
                    if (c > o.A0 + t && c < o.A1 - t)
                    {
                        if (!o.Door && o.Sill - Framing.SillH - sole > 0.05) spots.Add((c, MemberKind.Cripple, sole, o.Sill - Framing.SillH));
                        if (top - o.HeaderTop > 0.03) spots.Add((c, MemberKind.Cripple, o.HeaderTop, top));
                    }
                    continue;
                }
                if (extra.Any(e => Math.Abs(e - c) < 0.12)) continue;
                if (Openings.Any(op => op.Panel && c > op.A0 && c < op.A1)) continue;
                spots.Add((c, MemberKind.Stud, sole, top));
            }
            foreach (double e in extra) spots.Add((e, MemberKind.Stud, sole, top));
            foreach (var o in Openings.Where(op => !op.Panel))
            {
                spots.Add((o.A0 - t / 2, MemberKind.Jack, sole, o.Head));
                spots.Add((o.A1 + t / 2, MemberKind.Jack, sole, o.Head));
                spots.Add((o.A0 - 1.5 * t, MemberKind.King, sole, top));
                spots.Add((o.A1 + 1.5 * t, MemberKind.King, sole, top));
            }
            Members.Clear();
            foreach (var s in spots.OrderBy(s => s.a).ThenBy(s => s.y0))
                Members.Add(new Member { Index = Members.Count, Wall = this, Kind = s.k, A = s.a, Y0 = s.y0, Y1 = s.y1,
                    End = Math.Abs(s.a - t / 2) < 1e-6 || Math.Abs(s.a - (Length - t / 2)) < 1e-6 });
            TopPlate = new Member { Index = Members.Count, Wall = this, Kind = MemberKind.TopPlate, A = Length / 2, Y0 = top, Y1 = Height };
            Members.Add(TopPlate);
        }

        /// <summary>The opening that blocks this spot, if any.</summary>
        public Opening BlockedBy(double a, double y) =>
            Openings.FirstOrDefault(o => a > o.A0 - 1e-6 && a < o.A1 + 1e-6 && y > o.BlockY0 && y < o.BlockY1);

        /// <summary>The stud bay this spot is in, as a key (wall, the members either side, and which part of the bay when
        /// an opening splits it), or null if the spot is in a member, an opening or off the wall.</summary>
        public string BayAt(double a, double y)
        {
            const double t = Framing.Thick;
            if (a <= 0 || a >= Length || y <= 0 || y >= PlateBottom) return null;
            if (BlockedBy(a, y) != null) return null;
            var here = Members.Where(m => !m.IsPlate && m.Y0 - 1e-6 <= y && y <= m.Y1 + 1e-6).OrderBy(m => m.A).ToList();
            for (int i = 0; i + 1 < here.Count; i++)
            {
                var l = here[i]; var r = here[i + 1];
                if (a < l.A + t / 2 - 1e-9) return null;
                if (a > r.A - t / 2 + 1e-9) continue;
                // an opening between these two members splits the bay into a part below it and a part above
                int part = Openings.Count(o => o.A1 > l.A && o.A0 < r.A && y >= o.BlockY1);
                return $"{Id}|{l.Index}|{r.Index}|{part}";
            }
            return null;
        }

        /// <summary>The members nailed face to face with this one at this height (a king and its jack, say), in order along
        /// the wall. A hole bored there goes through all of them, the way you'd bore a doubled stud with a long bit.</summary>
        public List<Member> StackAt(Member m, double y)
        {
            const double t = Framing.Thick;
            var here = Studs.Where(s => s.Y0 - 1e-6 <= y && y <= s.Y1 + 1e-6).OrderBy(s => s.A).ToList();
            int i = here.IndexOf(m);
            if (i < 0) return new List<Member> { m };
            int lo = i, hi = i;
            while (lo > 0 && here[lo].A - here[lo - 1].A < t + 0.001) lo--;
            while (hi + 1 < here.Count && here[hi + 1].A - here[hi].A < t + 0.001) hi++;
            return here.GetRange(lo, hi - lo + 1);
        }

        /// <summary>The members on the left and right of a bay key.</summary>
        public (Member left, Member right) BayMembers(string key)
        {
            var p = key.Split('|');
            return (Members[int.Parse(p[1], CultureInfo.InvariantCulture)], Members[int.Parse(p[2], CultureInfo.InvariantCulture)]);
        }
    }

    // ================= boxes =================

    public sealed class BoxDef
    {
        public string Id, Name, Short;
        /// <summary>1 or 2 for wall boxes; 0 for a round ceiling box.</summary>
        public int Gangs;
        public double CubicIn;
        public bool FanRated;
        /// <summary>Built-in cable clamps: the box secures the cable itself, and the clamps count in box fill.</summary>
        public bool Clamps;
        public double Price;
        public bool Ceiling => Gangs == 0;
        public double Width => (Gangs == 0 ? 4.0 : Gangs == 1 ? 2.3 : 4.0) * Framing.In;
        public double Height => (Gangs == 0 ? 4.0 : 3.75) * Framing.In;
        public double Depth => (Ceiling ? 2.25 : CubicIn > 20 ? 3.4 : 2.8) * Framing.In;
        public int Knockouts => Gangs == 1 ? 4 : 6;
    }

    public static class RoughBoxes
    {
        public static readonly List<BoxDef> All = new List<BoxDef>
        {
            new BoxDef { Id = "nb1g18", Name = "1-gang nail-on box, 18 cu in", Short = "1-gang 18 cu in", Gangs = 1, CubicIn = 18, Price = 0.95 },
            new BoxDef { Id = "nb1g22", Name = "1-gang deep nail-on box, 22.5 cu in", Short = "1-gang deep 22.5 cu in", Gangs = 1, CubicIn = 22.5, Price = 1.45 },
            new BoxDef { Id = "nb2g", Name = "2-gang nail-on box, 32 cu in", Short = "2-gang 32 cu in", Gangs = 2, CubicIn = 32, Clamps = true, Price = 2.1 },
            new BoxDef { Id = "nbround", Name = "4 in round ceiling box, 20 cu in (not for fans)", Short = "round ceiling box", Gangs = 0, CubicIn = 20, Clamps = true, Price = 1.9 },
            new BoxDef { Id = "nbfan", Name = "Fan-rated ceiling box, 20.3 cu in (fans to 70 lb)", Short = "fan-rated ceiling box", Gangs = 0, CubicIn = 20.3, FanRated = true, Clamps = true, Price = 7.5 },
        };

        public static BoxDef Get(string id) => All.FirstOrDefault(b => b.Id == id);
        public static bool IsBox(string id) => All.Any(b => b.Id == id);
    }

    public enum BoxPurpose { Receptacle, Switches, Fan }

    /// <summary>A box on the plan: the builder's mark on a stud (or joist) with what goes there.</summary>
    public sealed class PlannedBox
    {
        public string Id;
        public BoxPurpose Purpose;
        public string Circuit;        // "rec" or "light"
        public FrameWall Wall;        // null: in the ceiling
        public Member Member;         // the stud or joist it nails to
        public int Side;              // +1: on the member's side toward larger "a" (walls) or +x (joists)
        /// <summary>Walls: the box's center height. Ceiling: its center's z.</summary>
        public double Y;
        public string Label;
        public bool Ceiling => Wall == null;
        public int Devices => Purpose == BoxPurpose.Receptacle ? 1 : Purpose == BoxPurpose.Switches ? 2 : 0;
        public string What => Purpose switch
        {
            BoxPurpose.Receptacle => "receptacle",
            BoxPurpose.Switches => "fan and light switches",
            _ => "ceiling fan with a light",
        };
    }

    /// <summary>A box you nailed up.</summary>
    public sealed class RoughBox
    {
        public PlannedBox Plan;
        public BoxDef Def;
        /// <summary>How far its front edge sits out past the framing, in inches: set it to the drywall's thickness.</summary>
        public double SetOutIn;
        /// <summary>Made up: the cable jackets stripped back with about 1/2 in of jacket inside, the grounds spliced with a
        /// pigtail for the device, and the conductors folded in.</summary>
        public bool MadeUp;
        public bool GroundSpliced;
        public string Id => Plan.Id;
    }

    /// <summary>The home runs' end: the panel's can, recessed in its own bay of the garage wall. Cables come into it
    /// through a knockout in its top or bottom.</summary>
    public sealed class PanelPoint
    {
        public FrameWall Wall;
        public Opening Can;
        public double X = 0.12;
    }

    public sealed class Hole
    {
        public string Id;
        public Member Member;
        /// <summary>Studs: the hole's height. The top plate: where along the wall.</summary>
        public double Pos;
        public double DiaIn;
        public string Bit;
        public bool NailPlate;
        public string SpaceA, SpaceB;
        /// <summary>Wood left between the hole and the stud's face, in inches (it's bored in the middle).</summary>
        public double EdgeIn => (Member.DepthIn - DiaIn) / 2;
        /// <summary>How many NM cables fit through it.</summary>
        public int Capacity => DiaIn < 0.8 ? 2 : DiaIn < 1.1 ? 3 : DiaIn < 1.6 ? 4 : 6;
        public bool NeedsPlate => EdgeIn < 1.25 - 1e-6;
        public string Size => Framing.Frac(DiaIn) + " in";
    }

    /// <summary>A piece of the cable's path. Along: it runs along framing you can staple it to.</summary>
    public sealed class Seg
    {
        public P3 A, B;
        public bool Along;
        public double S0, S1;
    }

    /// <summary>One cable you pulled: from a box (or the panel) through bored holes to another box (or the panel).</summary>
    public sealed class Pull
    {
        public string Id;
        public CableDef Cable;
        public readonly List<object> Anchors = new List<object>();
        /// <summary>Staples, as meters along the cable from its start.</summary>
        public readonly List<double> Staples = new List<double>();
        /// <summary>Staples a hammer drove too hard: the jacket is crushed there.</summary>
        public readonly List<double> Crushed = new List<double>();
        /// <summary>Staples started with the hammer but not driven home yet (fewer than 3 hits): they don't hold the cable.</summary>
        public readonly List<double> Loose = new List<double>();
        /// <summary>Hammer hits on each staple (set or loose), keyed by its spot along the cable.</summary>
        public readonly Dictionary<double, int> Hits = new Dictionary<double, int>();
        public int HitsOn(double s) => Hits.TryGetValue(s, out int h) ? h : 0;
        public readonly List<Seg> Path = new List<Seg>();
        public double Length => Path.Count == 0 ? 0 : Path[Path.Count - 1].S1;
        public object Start => Anchors[0];
        public object End => Anchors[Anchors.Count - 1];
        public bool HomeRun => Start is PanelPoint || End is PanelPoint;
        public IEnumerable<RoughBox> Boxes => new[] { Start, End }.OfType<RoughBox>();
        public IEnumerable<Hole> Holes => Anchors.OfType<Hole>();
        /// <summary>What you leave at each end: about 10 in in a box (300.14 wants 6 in past the jacket), 3 ft at the panel
        /// so it reaches its breaker at trim-out.</summary>
        public static double Tail(object end) => end is PanelPoint ? 0.9 : 0.25;
        public int Feet => (int)Math.Ceiling((Length + Tail(Start) + Tail(End)) / 0.3048);
        public bool Touches(object end) => Start == end || End == end;
        public object OtherEnd(object end) => Start == end ? End : Start;
    }

    // ================= the site =================

    public sealed class RoughSite
    {
        public readonly List<FrameWall> Walls = new List<FrameWall>();
        public readonly List<Member> Joists = new List<Member>();
        public readonly List<PlannedBox> Plan = new List<PlannedBox>();
        public readonly List<RoughBox> Boxes = new List<RoughBox>();
        public readonly List<Hole> Holes = new List<Hole>();
        public readonly List<Pull> Pulls = new List<Pull>();
        public PanelPoint Panel;
        public double CeilingY = 2.75;
        public double JoistZ0, JoistZ1;
        public double WallFinishIn = 0.5, CeilingFinishIn = 0.625;
        /// <summary>The circuits on the plan: id, amps, and what the work order calls it.</summary>
        public readonly List<(string id, int amps, string name)> Circuits = new List<(string, int, string)>();
        /// <summary>The two boxes the plan wants joined with 3-wire cable (switches to the fan), if any.</summary>
        public string ThreeWireA, ThreeWireB;
        /// <summary>The box the light circuit's home run feeds (power into the switch box).</summary>
        public string LightFeed;
        // what got used up along the way (cut off the coil, then pulled back out; staples pried out)
        public readonly Dictionary<string, int> ScrapFeet = new Dictionary<string, int>();
        public int StaplesWasted, PlatesUsed;
        int nextId;

        public double AtticY => CeilingY + Framing.JoistDepth + 0.015;
        /// <summary>How many earlier cables already run along the same line as this cable's segment i (through the same
        /// hole or bay, on the same stud face). 0 = it has the line to itself; the drawing fans the others out beside it
        /// so cables never overlap.</summary>
        public int Lane(Pull p, int i)
        {
            var g = p.Path[i];
            double dx = g.B.X - g.A.X, dy = g.B.Y - g.A.Y, dz = g.B.Z - g.A.Z, L = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (L < 1e-6) return 0;
            double ux = dx / L, uy = dy / L, uz = dz / L;
            double Off(P3 q) { double ax = q.X - g.A.X, ay = q.Y - g.A.Y, az = q.Z - g.A.Z;
                double t = ax * ux + ay * uy + az * uz; double px = ax - t * ux, py = ay - t * uy, pz = az - t * uz;
                return Math.Sqrt(px * px + py * py + pz * pz); }
            double Along(P3 q) => (q.X - g.A.X) * ux + (q.Y - g.A.Y) * uy + (q.Z - g.A.Z) * uz;
            int n = 0;
            foreach (var q in Pulls)
            {
                if (q == p) break;
                foreach (var h in q.Path)
                {
                    if (Off(h.A) > 0.006 || Off(h.B) > 0.006) continue;
                    double a0 = Math.Min(Along(h.A), Along(h.B)), a1 = Math.Max(Along(h.A), Along(h.B));
                    if (Math.Min(a1, L) - Math.Max(a0, 0) > 0.01) { n++; break; }
                }
            }
            return n;
        }

        public FrameWall Wall(string id) => Walls.FirstOrDefault(w => w.Id == id);
        public RoughBox BoxAt(PlannedBox p) => Boxes.FirstOrDefault(b => b.Plan == p);
        public RoughBox Box(string id) => Boxes.FirstOrDefault(b => b.Id == id);
        public PlannedBox Planned(string id) => Plan.FirstOrDefault(p => p.Id == id);
        public IEnumerable<Pull> PullsAt(object end) => Pulls.Where(p => p.Touches(end));
        public int CablesIn(RoughBox b) => PullsAt(b).Count();
        public int Amps(string circuit) => Circuits.FirstOrDefault(c => c.id == circuit).amps;
        public string CircuitName(string circuit) => Circuits.FirstOrDefault(c => c.id == circuit).name ?? circuit;

        // ---------- geometry ----------

        public P3 BoxCenter(RoughBox b) => BoxCenter(b.Plan, b.Def, b.SetOutIn);

        /// <summary>The middle of the box's open front.</summary>
        public P3 BoxCenter(PlannedBox p, BoxDef def, double setOutIn)
        {
            double half = def.Width / 2 + Framing.Thick / 2;
            if (p.Ceiling)
                return new P3(p.Member.A + p.Side * half, CeilingY - setOutIn * Framing.In, p.Y);
            return p.Wall.At(p.Member.A + p.Side * half, p.Y, setOutIn * Framing.In);
        }

        /// <summary>Where a cable goes into the box: a knockout in its top or bottom near the stud (a ceiling box: its top).</summary>
        public P3 Knockout(RoughBox b, bool top)
        {
            var d = b.Def;
            if (b.Plan.Ceiling)
            {
                var c = BoxCenter(b);
                return new P3(c.X, c.Y + d.Depth + 0.01, c.Z);
            }
            var w = b.Plan.Wall;
            double a = b.Plan.Member.A + b.Plan.Side * (Framing.Thick / 2 + 0.018);
            double y = top ? b.Plan.Y + d.Height / 2 + 0.01 : b.Plan.Y - d.Height / 2 - 0.01;
            return w.At(a, y, -0.03);
        }

        /// <summary>The line up the side of a member where a cable runs and gets stapled (1-1/4 in or more back from the
        /// face, 300.4(D)).</summary>
        static double RiserA(Member m, int towardSide) => m.A + towardSide * (Framing.Thick / 2 + 0.012);

        public P3 HolePoint(Hole h)
        {
            var m = h.Member;
            if (m.Kind == MemberKind.Joist) return new P3(m.A, h.Pos, (JoistZ0 + JoistZ1) / 2);
            var w = m.Wall;
            return m.IsPlate ? w.At(h.Pos, w.Height - Framing.PlateH / 2, w.CavityInset) : w.At(m.A, h.Pos, w.CavityInset);
        }

        public (P3 top, P3 bottom) PanelPorts()
        {
            var w = Panel.Wall; var can = Panel.Can;
            double a = Panel.X - w.X0;   // the garage wall runs along +x
            return (w.At(a, can.Head + 0.03, w.CavityInset), w.At(a, can.Sill - 0.03, w.CavityInset));
        }

        // ---------- spaces ----------

        public const string Attic = "attic";

        /// <summary>The spaces this end of a cable is in: a box's bay (or the attic, over a ceiling box), or for the panel the
        /// part of its bay above the can and the part below.</summary>
        public List<string> SpacesOf(object end)
        {
            switch (end)
            {
                case RoughBox b:
                    if (b.Plan.Ceiling) return new List<string> { Attic };
                    var w = b.Plan.Wall;
                    var c = BoxCenter(b);
                    double a = b.Plan.Member.A + b.Plan.Side * (Framing.Thick / 2 + b.Def.Width / 2);
                    var key = w.BayAt(a, b.Plan.Y);
                    return key == null ? new List<string>() : new List<string> { key };
                case PanelPoint p:
                {
                    var (top, bottom) = PanelPorts();
                    double a2 = p.X - p.Wall.X0;
                    return new[] { p.Wall.BayAt(a2, top.Y), p.Wall.BayAt(a2, bottom.Y) }.Where(k => k != null).ToList();
                }
                case Hole h:
                    return new List<string> { h.SpaceA, h.SpaceB };
            }
            return new List<string>();
        }

        (string a, string b) HoleSpaces(Member m, double pos)
        {
            const double t = Framing.Thick;
            if (m.Kind == MemberKind.Joist) return (Attic, Attic);
            var w = m.Wall;
            if (m.IsPlate) return (w.BayAt(pos, w.PlateBottom - 0.05), Attic);
            var stack = w.StackAt(m, pos);
            Member first = stack[0], last = stack[stack.Count - 1];
            string left = w.BayAt(first.A - t / 2 - 0.002, pos), right = w.BayAt(last.A + t / 2 + 0.002, pos);
            if (first.End && first.A < w.Length / 2) left = w.Prev?.BayAt(w.Prev.Length - t - 0.002, pos);
            if (last.End && last.A > w.Length / 2) right = w.Next?.BayAt(t + 0.002, pos);
            return (left, right);
        }

        // ---------- mounting boxes ----------

        public string WhyCantMount(PlannedBox p, BoxDef def)
        {
            if (BoxAt(p) != null) return $"There's already a box at {p.Id}.";
            if (def.Ceiling != p.Ceiling)
                return p.Ceiling ? $"{p.Id} is in the ceiling: it takes a round ceiling box." : $"{p.Id} is on a wall: that's a ceiling box.";
            if (!p.Ceiling)
            {
                // it has to fit between this stud and the next one
                var w = p.Wall;
                double inner = p.Member.A + p.Side * (Framing.Thick / 2 + def.Width);
                if (w.BayAt(inner - p.Side * 0.004, p.Y) == null || w.BayAt(inner - p.Side * 0.004, p.Y) != w.BayAt(p.Member.A + p.Side * (Framing.Thick / 2 + 0.004), p.Y))
                    return "It won't fit in that bay.";
                if (Holes.Any(h => h.Member == p.Member && Math.Abs(h.Pos - p.Y) < def.Height / 2 + h.DiaIn * Framing.In / 2 + 0.01))
                    return "There's a hole bored in the stud right there.";
            }
            return null;
        }

        public RoughBox Mount(PlannedBox p, BoxDef def, double setOutIn)
        {
            if (WhyCantMount(p, def) != null) return null;
            var b = new RoughBox { Plan = p, Def = def, SetOutIn = setOutIn };
            Boxes.Add(b);
            return b;
        }

        public string WhyCantRemove(RoughBox b) => CablesIn(b) > 0 ? $"Pull the cables out of {b.Id} first." : null;

        public void Remove(RoughBox b) { if (WhyCantRemove(b) == null) Boxes.Remove(b); }

        // ---------- boring holes ----------

        public string WhyCantDrill(Member m, double pos, double diaIn)
        {
            double r = diaIn * Framing.In / 2;
            if (m.Kind == MemberKind.Joist) return "No need to bore the joists: cables run over the top of them in the attic.";
            var w = m.Wall;
            if (m.IsPlate)
            {
                if (pos < 0.06 || pos > w.Length - 0.06) return "Too close to the corner.";
                if (w.Studs.Any(s => s.Y1 >= w.PlateBottom - 0.01 && Math.Abs(s.A - pos) < Framing.Thick / 2 + r + 0.005))
                    return "That's right over a stud. Bore the plate over the middle of a bay.";
                if (w.BayAt(pos, w.PlateBottom - 0.05) == null) return "There's no open bay under the plate there.";
                if (Holes.Any(h => h.Member == m && Math.Abs(h.Pos - pos) < r + h.DiaIn * Framing.In / 2 + 0.02))
                    return "There's already a hole there.";
                return null;
            }
            if (pos < m.Y0 + 0.05 || pos > m.Y1 - 0.05) return $"Too close to the end of the {m.Name}.";
            var stack = w.StackAt(m, pos);
            var thin = stack.FirstOrDefault(s => pos < s.Y0 + 0.05 || pos > s.Y1 - 0.05);
            if (thin != null) return $"The {m.Name} is doubled up with a {thin.Name} there, and that's too close to its end.";
            if (Panel != null && w == Panel.Wall && stack.Any(s => Math.Abs(s.A - (Panel.Can.A0 - Framing.Thick / 2)) < 0.01 || Math.Abs(s.A - (Panel.Can.A1 + Framing.Thick / 2)) < 0.01)
                && pos > Panel.Can.Sill - 0.05 && pos < Panel.Can.Head + 0.05)
                return "The panel's can is right against that stud there. Bore it above or below the panel.";
            if (Holes.Any(h => stack.Contains(h.Member) && Math.Abs(h.Pos - pos) < r + h.DiaIn * Framing.In / 2 + 0.02))
                return stack.Count > 1 ? $"There's already a hole through the doubled studs there." : "There's already a hole there.";
            if (Boxes.Any(b => stack.Contains(b.Plan.Member) && Math.Abs(b.Plan.Y - pos) < b.Def.Height / 2 + r + 0.005))
                return "There's a box nailed to that stud right there.";
            var (sa, sb) = HoleSpaces(m, pos);
            if (sa == null || sb == null) return m.End ? "There's no open bay on the other side of the corner there." : "There's nothing open on the other side.";
            return null;
        }

        public Hole Drill(Member m, double pos, double diaIn, string bit)
        {
            if (WhyCantDrill(m, pos, diaIn) != null) return null;
            var (sa, sb) = HoleSpaces(m, pos);
            var h = new Hole { Id = "h" + (++nextId), Member = m, Pos = pos, DiaIn = diaIn, Bit = bit, SpaceA = sa, SpaceB = sb };
            Holes.Add(h);
            return h;
        }

        /// <summary>The members from one to another along the same wall at this height, for boring a row of holes in one
        /// pass. Null (with a reason) when they aren't on one wall or an opening is in the way.</summary>
        public List<Member> Row(Member from, Member to, double y, out string why)
        {
            why = null;
            if (from.IsPlate || to.IsPlate || from.Wall == null || from.Wall != to.Wall)
            { why = "A row of holes has to be on one wall: click a stud, then Shift-click another stud on the same wall."; return null; }
            var w = from.Wall;
            double a0 = Math.Min(from.A, to.A), a1 = Math.Max(from.A, to.A);
            var block = w.Openings.FirstOrDefault(o => o.A1 > a0 && o.A0 < a1 && y > o.BlockY0 && y < o.BlockY1);
            if (block != null) { why = $"The {block.Name} is in the way at that height."; return null; }
            return w.Studs.Where(m => m.A >= a0 - 1e-6 && m.A <= a1 + 1e-6 && m.Y0 + 0.05 <= y && y <= m.Y1 - 0.05).OrderBy(m => m.A).ToList();
        }

        public string WhyCantPlate(Hole h)
        {
            if (h.NailPlate) return "It already has a nail plate.";
            if (h.Member.IsPlate) return "Nail plates go on the face of a stud, over a hole too close to the edge.";
            return null;
        }

        public void PutPlate(Hole h) { if (WhyCantPlate(h) == null) { h.NailPlate = true; PlatesUsed++; } }

        public string WhyCantPatch(Hole h) => Pulls.Any(p => p.Anchors.Contains(h)) ? "There's a cable through it." : null;

        // ---------- pulling cable ----------

        /// <summary>The cable's path from one point to the next, through the space they share. Each point carries whether
        /// the piece of cable ending there runs along framing you can staple it to.</summary>
        List<(P3 p, bool along)> Leg(object from, object to, string space)
        {
            var pts = LegRaw(from, to, space);
            if (space == Attic || pts.Count < 2) return pts;
            // a hole bored through a corner stud sits in the other wall's cavity: turn the corner behind both walls'
            // studs (where their cavity lines cross) instead of cutting across the inside corner into the room
            var w = Walls.First(x => x.Id == space.Split('|')[0]);
            P3? Corner(object o)
            {
                if (!(o is Hole h) || h.Member.IsPlate || h.Member.Wall == null || h.Member.Wall == w) return null;
                var a = h.Member.Wall;
                double den = w.Dx * a.Nx + w.Dz * a.Nz;
                if (Math.Abs(den) < 1e-6) return null;
                double ci = w.CavityInset;
                double at = (a.CavityInset - ((w.X0 + w.Nx * ci - a.X0) * a.Nx + (w.Z0 + w.Nz * ci - a.Z0) * a.Nz)) / den;
                return w.At(at, h.Pos, ci);
            }
            var cf = Corner(from); var ct = Corner(to);
            if (ct.HasValue)
            {
                int last = pts.Count - 1;
                pts.Insert(last, (ct.Value, pts[last].along));   // the run up to the corner keeps its flag
                pts[last + 1] = (pts[last + 1].p, false);        // the turn into the hole runs along nothing
            }
            if (cf.HasValue) pts.Insert(1, (cf.Value, false));
            return pts;
        }

        List<(P3 p, bool along)> LegRaw(object from, object to, string space)
        {
            var pts = new List<(P3, bool)>();
            if (space == Attic)
            {
                // up out of the plate (or a ceiling box), over the tops of the joists, and down into the next one
                P3 up(object o) => o is Hole h ? HolePoint(h) : Knockout((RoughBox)o, true);
                var a = up(from); var b = up(to);
                var a1 = new P3(a.X, AtticY, a.Z); var b1 = new P3(b.X, AtticY, b.Z);
                pts.Add((a, false)); pts.Add((a1, from is RoughBox)); pts.Add((new P3(a1.X, AtticY, b1.Z), true));
                pts.Add((b1, true)); pts.Add((b, to is RoughBox));
                return pts;
            }
            var w = Walls.First(x => x.Id == space.Split('|')[0]);
            var (ml, mr) = w.BayMembers(space);
            double lowPlate = w.PlateBottom - 0.02;
            bool Boxy(object o) => o is RoughBox || o is PanelPoint;
            bool Plate(object o) => o is Hole ho && ho.Member.IsPlate;

            if (from is Hole h1 && to is Hole h2 && !Plate(h1) && !Plate(h2))
            {
                // straight across the bay from one bored hole to the next: the holes hold it
                pts.Add((HolePoint(h1), false)); pts.Add((HolePoint(h2), false));
                return pts;
            }
            if (Plate(from) && Plate(to))
            {
                var p1 = (Hole)from; var p2 = (Hole)to;
                pts.Add((HolePoint(p1), false)); pts.Add((w.At(p1.Pos, lowPlate, w.CavityInset), false));
                pts.Add((w.At(p2.Pos, lowPlate, w.CavityInset), true)); pts.Add((HolePoint(p2), false));
                return pts;
            }

            // where a cable runs up or down the side of a member in this bay: a box's stud on the box's side, the panel's
            // stud on the panel's side, or a bored stud's side facing this bay
            (Member m, int toward) RiserFor(object o)
            {
                switch (o)
                {
                    case RoughBox rb: return (rb.Plan.Member, rb.Plan.Side);
                    case PanelPoint pp:
                    {
                        double pa = pp.X - w.X0;
                        return Math.Abs(ml.A - pa) <= Math.Abs(mr.A - pa) ? (ml, 1) : (mr, -1);
                    }
                    case Hole ho when !ho.Member.IsPlate:
                        if (ho.Member == ml) return (ml, 1);
                        if (ho.Member == mr) return (mr, -1);
                        return ml.End ? (ml, 1) : (mr, -1);   // a corner hole: up the corner stud on this side
                    case Hole hp:
                        return Math.Abs(ml.A - hp.Pos) <= Math.Abs(mr.A - hp.Pos) ? (ml, 1) : (mr, -1);
                }
                return (ml, 1);
            }
            double HeightOf(object o) => o is Hole ho ? (ho.Member.IsPlate ? lowPlate : ho.Pos) : o is RoughBox rb ? rb.Plan.Y : PanelPorts().top.Y;
            P3 PortToward(object o, double y)
            {
                if (o is RoughBox rb) return Knockout(rb, y >= rb.Plan.Y);
                if (o is PanelPoint) { var (top, bottom) = PanelPorts(); return y >= Panel.Can.Head ? top : bottom; }
                return HolePoint((Hole)o);
            }

            // the riser end: a box or the panel if there is one, otherwise the bored stud (the other end is a plate hole)
            bool flip = !Boxy(from) && (Boxy(to) || Plate(from));
            object rEnd = flip ? to : from, oEnd = flip ? from : to;
            var (rm, toward) = RiserFor(rEnd);
            double ra = RiserA(rm, toward);
            var list = new List<(P3, bool)>();
            if (Boxy(oEnd))
            {
                // two boxes (or a box and the panel) in one bay: up over the top and down the other side
                var (om, otoward) = RiserFor(oEnd);
                double ora = RiserA(om, otoward);
                double yOver = Math.Max(HeightOf(rEnd), HeightOf(oEnd)) + 0.25;
                if (rEnd is PanelPoint || oEnd is PanelPoint) yOver = Math.Min(Math.Max(yOver, Panel.Can.Head + 0.1), lowPlate - 0.02);
                var s0 = PortToward(rEnd, yOver);
                var e0 = PortToward(oEnd, yOver);
                list.Add((s0, false));
                list.Add((w.At(ra, s0.Y, w.CavityInset), false));
                list.Add((w.At(ra, yOver, w.CavityInset), true));
                list.Add((w.At(ora, yOver, w.CavityInset), Math.Abs(ra - ora) < 0.05));
                list.Add((w.At(ora, e0.Y, w.CavityInset), true));
                list.Add((e0, false));
            }
            else
            {
                double yTarget = HeightOf(oEnd);
                var s0 = PortToward(rEnd, yTarget);
                list.Add((s0, false));
                list.Add((w.At(ra, s0.Y, w.CavityInset), false));
                list.Add((w.At(ra, yTarget, w.CavityInset), true));
                if (Plate(oEnd))
                {
                    var hp = (Hole)oEnd;
                    list.Add((w.At(hp.Pos, lowPlate, w.CavityInset), true));   // along the underside of the plate
                    list.Add((HolePoint(hp), false));
                }
                else list.Add((PortToward(oEnd, yTarget), false));
            }
            if (!flip) return list;
            // reversed, each flag moves to the segment's other end
            var back = new List<(P3, bool)>();
            for (int i = list.Count - 1; i >= 0; i--) back.Add((list[i].Item1, i == list.Count - 1 ? false : list[i + 1].Item2));
            return back;
        }

        /// <summary>The space two cable stops share, or null.</summary>
        string Shared(object a, object b) => SpacesOf(a).Intersect(SpacesOf(b)).FirstOrDefault(s => s != null);

        /// <summary>Builds the whole path through the stops, or returns why it can't go that way.</summary>
        public string BuildPath(IList<object> anchors, List<Seg> into)
        {
            into.Clear();
            if (anchors.Count < 2) return "A cable needs two ends.";
            string cur = null;
            var pts = new List<(P3 p, bool along)>();
            for (int i = 0; i + 1 < anchors.Count; i++)
            {
                object a = anchors[i], b = anchors[i + 1];
                var sa = SpacesOf(a); var sb = SpacesOf(b);
                // through a hole, the cable comes out on the side it didn't go in
                if (a is Hole ha && cur != null) sa = new List<string> { ha.SpaceA == cur ? ha.SpaceB : ha.SpaceA };
                string s = sa.Intersect(sb).FirstOrDefault(x => x != null);
                if (s == null) return $"{Describe(a)} and {Describe(b)} aren't in the same bay: thread it through holes between them.";
                var leg = Leg(a, b, s);
                if (pts.Count > 0) leg.RemoveAt(0);
                pts.AddRange(leg);
                cur = s;
            }
            double sum = 0;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double len = P3.Dist(pts[i].p, pts[i + 1].p);
                into.Add(new Seg { A = pts[i].p, B = pts[i + 1].p, Along = pts[i + 1].along, S0 = sum, S1 = sum + len });
                sum += len;
            }
            return null;
        }

        public string Describe(object o) => o switch
        {
            RoughBox b => "box " + b.Id,
            PanelPoint _ => "the panel",
            Hole h => $"the hole in the {h.Member.Name}",
            _ => "that",
        };

        int FreeIn(Hole h, Pull ignore = null) => h.Capacity - Pulls.Count(p => p != ignore && p.Anchors.Contains(h));

        /// <summary>The shortest way from one end to the other through the holes you've bored, passing through the holes you
        /// clicked on the way (in order). Null, with the reason, when there's no way through.</summary>
        public List<object> Route(object from, object to, IList<Hole> via, out string why)
        {
            why = null;
            var stops = new List<object> { from };
            var used = new HashSet<Hole>(via ?? new List<Hole>());
            var targets = new List<object>();
            if (via != null) targets.AddRange(via);
            targets.Add(to);
            var full = new List<object> { from };
            string cur = null;   // the side of the last hole we came out of
            object at = from;
            foreach (var target in targets)
            {
                var leg = Shortest(at, cur, target, used, out string exit);
                if (leg == null)
                {
                    why = target is Hole
                        ? $"There's no way through to {Describe(target)} from {Describe(at)}."
                        : $"There's no way through from {Describe(at)} to {Describe(target)}: bore holes in the studs between them (a row about a foot above the boxes), or go up through the top plates and over.";
                    return null;
                }
                foreach (var h in leg.OfType<Hole>()) used.Add(h);
                full.AddRange(leg);
                at = target;
                cur = exit;
            }
            return full;
        }

        /// <summary>Dijkstra over the holes: the stops after "at" up to and including the target.</summary>
        List<object> Shortest(object at, string atSide, object target, HashSet<Hole> used, out string exit)
        {
            exit = null;
            var startSpaces = atSide != null ? new List<string> { atSide } : SpacesOf(at);
            var goalSpaces = target is Hole th ? new List<string> { th.SpaceA, th.SpaceB } : SpacesOf(target);
            var open = Holes.Where(h => h != target && !used.Contains(h) && FreeIn(h) > 0).ToList();
            // state: (hole index or -1 for the start, the space we're in)
            var dist = new Dictionary<(int, string), double>();
            var prev = new Dictionary<(int, string), (int, string)>();
            var queue = new List<(double d, int node, string space)>();
            P3 pos(int i) => i < 0 ? EndPoint(at) : HolePoint(open[i]);
            foreach (var s in startSpaces.Where(s => s != null)) { dist[(-1, s)] = 0; queue.Add((0, -1, s)); }
            (int, string)? best = null; double bestD = double.MaxValue; string bestExit = null;
            var done = new HashSet<(int, string)>();
            while (queue.Count > 0)
            {
                queue.Sort((x, y) => x.d.CompareTo(y.d));
                var (d, node, space) = queue[0];
                queue.RemoveAt(0);
                if (!done.Add((node, space))) continue;
                if (d >= bestD) break;
                if (goalSpaces.Contains(space))
                {
                    double total = d + P3.Dist(pos(node), EndPoint(target));
                    if (total < bestD)
                    {
                        bestD = total; best = (node, space);
                        bestExit = target is Hole tgt ? (tgt.SpaceA == space ? tgt.SpaceB : tgt.SpaceA) : null;
                    }
                }
                for (int i = 0; i < open.Count; i++)
                {
                    var h = open[i];
                    if (h.SpaceA != space && h.SpaceB != space) continue;
                    if (IsOnPath(prev, (node, space), i)) continue;
                    string other = h.SpaceA == space ? h.SpaceB : h.SpaceA;
                    double nd = d + P3.Dist(pos(node), HolePoint(h)) + (space == Attic ? 0.3 : 0);
                    if (dist.TryGetValue((i, other), out double old) && old <= nd) continue;
                    dist[(i, other)] = nd;
                    prev[(i, other)] = (node, space);
                    queue.Add((nd, i, other));
                }
            }
            if (best == null) return null;
            var chain = new List<object>();
            var k = best.Value;
            while (k.Item1 >= 0) { chain.Add(open[k.Item1]); k = prev[k]; }
            chain.Reverse();
            chain.Add(target);
            exit = bestExit;
            return chain;
        }

        static bool IsOnPath(Dictionary<(int, string), (int, string)> prev, (int, string) k, int hole)
        {
            for (int guard = 0; guard < 500; guard++)
            {
                if (k.Item1 == hole) return true;
                if (k.Item1 < 0 || !prev.TryGetValue(k, out var p)) return false;
                k = p;
            }
            return false;
        }

        P3 EndPoint(object o) => o switch
        {
            RoughBox b => BoxCenter(b),
            PanelPoint _ => PanelPorts().top,
            Hole h => HolePoint(h),
            _ => new P3(),
        };

        public string WhyCantPull(CableDef cable, IList<object> anchors)
        {
            if (cable == null) return "Grab the end of a coil first.";
            if (cable.Kind != CableKind.NM) return "Rough-in here is all NM cable.";
            if (anchors.Count < 2 || !(anchors[0] is RoughBox || anchors[0] is PanelPoint) || !(anchors[anchors.Count - 1] is RoughBox || anchors[anchors.Count - 1] is PanelPoint))
                return "A cable runs from a box (or the panel) to another box (or the panel).";
            if (anchors[0] == anchors[anchors.Count - 1]) return "Both ends are in the same box.";
            foreach (var b in new[] { anchors[0], anchors[anchors.Count - 1] }.OfType<RoughBox>())
                if (CablesIn(b) >= b.Def.Knockouts) return $"Box {b.Id} has no knockouts left.";
            var hs = anchors.OfType<Hole>().ToList();
            if (hs.Distinct().Count() != hs.Count) return "The cable can't go through the same hole twice.";
            foreach (var h in hs) if (FreeIn(h) <= 0) return $"The {h.Size} hole in the {h.Member.Name} is full: bore another one or a bigger one.";
            return BuildPath(anchors, new List<Seg>());
        }

        public Pull AddPull(CableDef cable, IList<object> anchors)
        {
            if (WhyCantPull(cable, anchors) != null) return null;
            var p = new Pull { Id = "c" + (++nextId), Cable = cable };
            p.Anchors.AddRange(anchors);
            BuildPath(p.Anchors, p.Path);
            Pulls.Add(p);
            foreach (var b in p.Boxes) b.MadeUp = false;
            return p;
        }

        /// <summary>Pulls a cable back out. What was cut off the coil for it is scrap now.</summary>
        public void RemovePull(Pull p)
        {
            if (!Pulls.Remove(p)) return;
            ScrapFeet[p.Cable.Id] = (ScrapFeet.TryGetValue(p.Cable.Id, out int f) ? f : 0) + p.Feet;
            StaplesWasted += p.Staples.Count + p.Loose.Count;
            foreach (var b in p.Boxes) b.MadeUp = false;
        }

        // ---------- staples ----------

        public Seg SegAt(Pull p, double s) => p.Path.FirstOrDefault(g => s >= g.S0 - 1e-9 && s <= g.S1 + 1e-9);

        public string WhyCantStaple(Pull p, double s)
        {
            if (s < 0.03 || s > p.Length - 0.03) return "That's in the box.";
            var g = SegAt(p, s);
            if (g == null || !g.Along) return "There's nothing to staple it to there: it's crossing the bay between holes, and the holes hold it.";
            if (p.Staples.Concat(p.Loose).Any(x => Math.Abs(x - s) < 0.05)) return "There's already a staple there.";
            return null;
        }

        /// <summary>Hits it takes with a hammer to drive a staple home, and the hit that crushes the jacket.</summary>
        public const int HitsToSet = 3, HitsToCrush = 5;

        /// <summary>A staple driven home in one go (the staple gun), or crushed outright.</summary>
        public void Staple(Pull p, double s, bool crushed)
        {
            if (WhyCantStaple(p, s) != null) return;
            p.Staples.Add(s);
            p.Hits[s] = crushed ? HitsToCrush : HitsToSet;
            if (crushed) p.Crushed.Add(s);
        }

        /// <summary>The staple near s, set or loose, or null.</summary>
        public double? StapleNear(Pull p, double s)
        {
            foreach (var x in p.Staples.Concat(p.Loose)) if (Math.Abs(x - s) < 0.05) return x;
            return null;
        }

        /// <summary>One hammer hit at s: starts a staple there, or drives the one that's there. Hit 3 sets it,
        /// hit 5 crushes the jacket. Returns the staple's hit count after this hit (0: couldn't).</summary>
        public int Hit(Pull p, double s)
        {
            var near = StapleNear(p, s);
            if (near == null)
            {
                if (WhyCantStaple(p, s) != null) return 0;
                p.Loose.Add(s); p.Hits[s] = 1;
                return 1;
            }
            double x = near.Value;
            int h = p.HitsOn(x);
            if (h >= HitsToCrush) return h;   // already flattened
            h++; p.Hits[x] = h;
            if (h >= HitsToSet && p.Loose.Remove(x)) p.Staples.Add(x);
            if (h >= HitsToCrush) p.Crushed.Add(x);
            return h;
        }

        public void PullStaple(Pull p, double s)
        {
            int i = p.Staples.FindIndex(x => Math.Abs(x - s) < 0.05);
            if (i < 0)
            {
                int j = p.Loose.FindIndex(x => Math.Abs(x - s) < 0.05);
                if (j < 0) return;
                p.Hits.Remove(p.Loose[j]); p.Loose.RemoveAt(j); StaplesWasted++;
                return;
            }
            p.Hits.Remove(p.Staples[i]);
            p.Staples.RemoveAt(i);
            StaplesWasted++;
            // a crushed jacket stays crushed: the cable has to be replaced
        }

        /// <summary>How far from this end of the cable the nearest staple is (along the cable), or infinity.</summary>
        public double StapleFrom(Pull p, object end)
        {
            if (p.Staples.Count == 0) return double.PositiveInfinity;
            return p.Start == end ? p.Staples.Min() : p.Length - p.Staples.Max();
        }

        /// <summary>The farthest the cable can be from a staple at a box: 8 in for a single-gang box with no clamps (the
        /// box can't hold the cable, so the staple does), 12 in for everything else.</summary>
        public static double SecureWithin(object end) =>
            end is RoughBox b && b.Def.Gangs == 1 && !b.Def.Clamps ? 8 * Framing.In : 12 * Framing.In;

        /// <summary>The longest unsupported stretch along framing: between staples, holes and the ends.</summary>
        public double LongestGap(Pull p)
        {
            var supports = new List<double> { 0, p.Length };
            supports.AddRange(p.Staples);
            // every hole the cable passes through holds it
            foreach (var g in p.Path.Where(g => !g.Along)) { supports.Add(g.S0); supports.Add(g.S1); }
            supports.Sort();
            double worst = 0;
            foreach (var g in p.Path.Where(g => g.Along))
            {
                double mid = (g.S0 + g.S1) / 2;
                double lo = supports.Where(x => x <= mid).DefaultIfEmpty(0).Max();
                double hi = supports.Where(x => x >= mid).DefaultIfEmpty(p.Length).Min();
                worst = Math.Max(worst, hi - lo);
            }
            return worst;
        }

        // ---------- making up ----------

        public string WhyCantMakeUp(RoughBox b)
        {
            if (b.MadeUp) return $"{b.Id} is already made up.";
            if (CablesIn(b) == 0) return $"There's no cable in {b.Id} yet.";
            return null;
        }

        /// <summary>Strips the jackets, splices the grounds (with a pigtail for the device) and folds it all in. Returns how
        /// many wire nuts it took.</summary>
        public int MakeUp(RoughBox b)
        {
            if (WhyCantMakeUp(b) != null) return 0;
            b.MadeUp = true;
            // grounds get spliced when more than one cable comes in, or a device needs a pigtail off a single one
            b.GroundSpliced = CablesIn(b) >= 2;
            return b.GroundSpliced ? 1 : 0;
        }

        // ---------- box fill (314.16) ----------

        public static double PerConductor(int awg) => awg switch { 14 => 2.0, 12 => 2.25, 10 => 2.5, 8 => 3.0, _ => 5.0 };

        /// <summary>Box fill: what the conductors, grounds, device yokes and clamps need, and what the box holds.</summary>
        public (double need, double have, string detail) Fill(RoughBox b)
        {
            var cables = PullsAt(b).Select(p => p.Cable).ToList();
            if (cables.Count == 0) return (0, b.Def.CubicIn, "empty");
            int awg = cables.Min(c => c.Awg);
            double unit = PerConductor(awg);
            int wires = cables.Sum(c => c.Wires);
            double grounds = 1 + Math.Max(0, cables.Count - 4) * 0.25;
            int yokes = b.Plan.Devices * 2;
            int clamps = b.Def.Clamps ? 1 : 0;
            double need = (wires + grounds + yokes + clamps) * unit;
            string detail = $"{wires} conductors + {(grounds == 1 ? "1 for the grounds" : grounds.ToString("0.##", CultureInfo.InvariantCulture) + " for the grounds")}" +
                (yokes > 0 ? $" + {yokes} for {(b.Plan.Devices == 1 ? "the device" : "two devices")}" : "") + (clamps > 0 ? " + 1 for the clamps" : "") +
                $" = {(wires + grounds + yokes + clamps).ToString("0.##", CultureInfo.InvariantCulture)} x {unit.ToString("0.##", CultureInfo.InvariantCulture)} cu in ({awg} AWG)";
            return (need, b.Def.CubicIn, detail);
        }

        // ---------- materials ----------

        public Dictionary<string, int> CableFeet()
        {
            var d = new Dictionary<string, int>(ScrapFeet);
            foreach (var p in Pulls) d[p.Cable.Id] = (d.TryGetValue(p.Cable.Id, out int f) ? f : 0) + p.Feet;
            return d;
        }

        public int StaplesUsed => Pulls.Sum(p => p.Staples.Count + p.Loose.Count) + StaplesWasted;
        public int WireNutsUsed => Boxes.Count(b => b.MadeUp && b.GroundSpliced);

        public double MaterialCost
        {
            get
            {
                double c = Boxes.Sum(b => b.Def.Price);
                foreach (var kv in CableFeet()) c += kv.Value * (Catalog.Cables.FirstOrDefault(x => x.Id == kv.Key)?.PerFoot ?? 0);
                c += StaplesUsed * 0.02 + PlatesUsed * 0.5 + WireNutsUsed * 0.15;
                return c;
            }
        }

        public bool AllMounted => Plan.All(p => BoxAt(p) != null);
    }

    // ================= the rough inspection =================

    /// <summary>What the inspector checks before the drywall goes up. Section numbers are the 2023 NEC's; the 2026 NEC is
    /// assumed to keep them (not checked against the 2026 book).</summary>
    public static class RoughRules
    {
        static Dictionary<CodeEdition, string> Both(string s) =>
            new Dictionary<CodeEdition, string> { { CodeEdition.NEC2026, s }, { CodeEdition.NEC2023, s } };

        static Rule R(string id, string title, string section, Func<RoughSite, IEnumerable<string>> check) =>
            new Rule { Id = id, Title = title, Sections = Both(section), Check = j => j.Rough == null ? Array.Empty<string>() : check(j.Rough).ToList() };

        static string Ends(RoughSite s, Pull p) => $"{Name(p.Start)} to {Name(p.End)}";
        static string Name(object o) => o is RoughBox b ? b.Id : o is PanelPoint ? "the panel" : "?";
        static string WallOf(Hole h) => h.Member.Wall?.Name ?? "ceiling";

        public static readonly List<Rule> All = new List<Rule>
        {
            R("rough-boxes-set", "Every box on the plan is set", "work order",
                s => s.Plan.Where(p => s.BoxAt(p) == null).Select(p => $"There's no box at {p.Id} ({p.Label}).")),

            R("rough-fan-box", "A ceiling fan needs a box listed for fan support", "314.27(C)",
                s => s.Boxes.Where(b => b.Plan.Purpose == BoxPurpose.Fan && !b.Def.FanRated)
                    .Select(b => $"{b.Id} is a plain round box. A ceiling fan hangs from its box, so the box has to be listed and marked for fan support: use a fan-rated box.")),

            R("rough-gangs", "Two switches need a 2-gang box", "work order",
                s => s.Boxes.Where(b => b.Plan.Devices > b.Def.Gangs && !b.Plan.Ceiling)
                    .Select(b => $"{b.Id} is a 1-gang box, but the plan puts {b.Plan.Devices} switches there: it needs a 2-gang box.")),

            R("rough-flush", "Boxes set out flush with the finished wall", "314.20",
                s => s.Boxes.Where(b => (b.Plan.Ceiling ? s.CeilingFinishIn : s.WallFinishIn) - b.SetOutIn > 0.25 + 1e-6)
                    .Select(b => $"{b.Id} is set {Framing.Frac(b.SetOutIn)} in out from the framing, so once the {Framing.Frac(b.Plan.Ceiling ? s.CeilingFinishIn : s.WallFinishIn)} in drywall's up its edge sits {Framing.Frac((b.Plan.Ceiling ? s.CeilingFinishIn : s.WallFinishIn) - b.SetOutIn)} in back from the surface. No more than 1/4 in back is allowed: set it out to the drywall gauge.")),

            R("rough-fill", "Box fill", "314.16",
                s => s.Boxes.Select(b => (b, f: s.Fill(b))).Where(x => x.f.need > x.f.have + 1e-6)
                    .Select(x => $"{x.b.Id} is overfilled: {x.f.detail} = {x.f.need:0.##} cu in, and the {x.b.Def.Short} box holds {x.b.Def.CubicIn:0.##}. Use a bigger box.")),

            R("rough-connected", "Every box is wired back to the panel", "work order", Connected),
            R("rough-circuits", "Each circuit is its own: one home run, no loops, no crossing over", "work order", Circuits),

            R("rough-wire-size", "Wire size matches the circuit's breaker", "240.4(D)",
                s => s.Pulls.SelectMany(p => p.Boxes.Select(b => (p, b)).Take(1))
                    .Where(x => x.p.Cable.Awg > (s.Amps(x.b.Plan.Circuit) >= 20 ? 12 : 14))
                    .Select(x => $"The cable from {Ends(s, x.p)} is {x.p.Cable.Awg} AWG on the {s.CircuitName(x.b.Plan.Circuit)}: 14 AWG is only good for 15 A. Pull 12 AWG.")),

            R("rough-three-wire", "Fan and light on separate switches: 3-wire between them", "work order", ThreeWire),
            R("rough-light-feed", "Power comes into the switch box", "404.2(C)", LightFeed),

            R("rough-bored", "Bored holes 1-1/4 in from the face, or a nail plate", "300.4(A)(1)",
                s => s.Holes.Where(h => h.NeedsPlate && !h.NailPlate && !h.Member.IsPlate && s.Pulls.Any(p => p.Anchors.Contains(h)))
                    .Select(h => $"The {h.Size} hole in the {h.Member.Name} ({WallOf(h)}, {Framing.FeetIn(h.Pos)} up) leaves only {Framing.Frac(h.EdgeIn)} in of wood: a drywall screw could find the cable. Put a steel nail plate over it.")),

            R("rough-framing", "Holes the framing can take", "IRC R602.6",
                s => s.Holes.Where(h => h.Member.IsPlate ? h.DiaIn > 0.5 * h.Member.DepthIn : h.DiaIn > (h.Member.Wall.Bearing ? 0.4 : 0.6) * h.Member.DepthIn + 1e-6)
                    .Select(h => h.Member.IsPlate
                        ? $"The {h.Size} hole in the {WallOf(h)}'s top plate takes out more than half of it: the framer wants a steel strap across it (building code, not the NEC, but the inspector writes it up)."
                        : $"The {h.Size} hole in the {h.Member.Name} on the {WallOf(h)} is more than {(h.Member.Wall.Bearing ? 40 : 60)}% of a {Framing.Frac(h.Member.DepthIn)} in stud{(h.Member.Wall.Bearing ? " in a bearing wall" : "")}: the stud has to be doubled. Bore Romex holes with a 3/4 or 1 in bit.")),

            R("rough-secured", "Cable stapled near every box and the panel", "334.30",
                s => s.Pulls.SelectMany(p => new[] { p.Start, p.End }.Select(e => (p, e)))
                    .Where(x => s.StapleFrom(x.p, x.e) > RoughSite.SecureWithin(x.e) + 1e-6)
                    .Select(x => $"The cable into {Name(x.e)} isn't stapled within {Framing.InchesOf(RoughSite.SecureWithin(x.e))} of {(x.e is PanelPoint ? "the panel" : "the box")}" +
                        (x.e is RoughBox b && b.Def.Gangs == 1 && !b.Def.Clamps ? " (a single-gang box with no clamps: 8 in, 314.17(B)(2))." : "."))),

            R("rough-support", "Cable supported every 4-1/2 ft", "334.30",
                s => s.Pulls.Select(p => (p, gap: s.LongestGap(p))).Where(x => x.gap > Framing.MaxSupport + 1e-6)
                    .Select(x => $"The cable from {Ends(s, x.p)} runs {Framing.FeetIn(x.gap)} along the framing without a staple: no more than 4 ft 6 in between supports.")),

            R("rough-damage", "Cable not damaged", "334.30",
                s => s.Pulls.Where(p => p.Crushed.Count > 0)
                    .Select(p => $"A staple driven too hard crushed the jacket on the cable from {Ends(s, p)}. A damaged cable gets replaced: pull it out and run a new one.")),

            R("rough-staples-set", "Staples driven home", "334.30",
                s => s.Pulls.Where(p => p.Loose.Count > 0)
                    .Select(p => $"{p.Loose.Count} staple(s) on the cable from {Ends(s, p)} are only started and don't hold it: hit each one until it's set (3 hits), or pull it.")),

            R("rough-made-up", "Boxes made up: jackets in the box, grounds spliced", "250.148",
                s => s.Boxes.Where(b => s.CablesIn(b) > 0 && !b.MadeUp)
                    .Select(b => $"{b.Id} isn't made up: strip the jackets back (leave 1/4 in or more inside the box), splice the grounds with a pigtail for the device, and fold it all in.")),
        };

        static IEnumerable<string> Connected(RoughSite s)
        {
            foreach (var (id, _, name) in s.Circuits)
            {
                var boxes = s.Boxes.Where(b => b.Plan.Circuit == id).ToList();
                var reached = new HashSet<object> { s.Panel };
                bool grew = true;
                while (grew)
                {
                    grew = false;
                    foreach (var p in s.Pulls)
                    {
                        bool a = reached.Contains(p.Start), b = reached.Contains(p.End);
                        if (a == b) continue;
                        var next = a ? p.End : p.Start;
                        if (next is RoughBox nb && nb.Plan.Circuit != id) continue;
                        reached.Add(next); grew = true;
                    }
                }
                foreach (var b in boxes.Where(b => !reached.Contains(b)))
                    yield return s.CablesIn(b) == 0 ? $"{b.Id} has no cable in it." : $"{b.Id} isn't connected back to the panel on the {name}.";
            }
        }

        static IEnumerable<string> Circuits(RoughSite s)
        {
            foreach (var p in s.Pulls)
            {
                var bs = p.Boxes.ToList();
                if (bs.Count == 2 && bs[0].Plan.Circuit != bs[1].Plan.Circuit)
                    yield return $"The cable from {Ends(s, p)} ties the {s.CircuitName(bs[0].Plan.Circuit)} to the {s.CircuitName(bs[1].Plan.Circuit)}: they're separate circuits on the plan.";
            }
            foreach (var (id, _, name) in s.Circuits)
            {
                var boxes = s.Boxes.Where(b => b.Plan.Circuit == id).ToList();
                var runs = s.Pulls.Where(p => p.HomeRun && p.Boxes.Any(b => b.Plan.Circuit == id)).ToList();
                if (boxes.Count > 0 && runs.Count == 0) yield return $"The {name} has no home run to the panel.";
                if (runs.Count > 1) yield return $"The {name} has {runs.Count} home runs. One cable goes home to the panel; the rest of the boxes chain off it.";
                var inside = s.Pulls.Where(p => p.Boxes.Any() && p.Boxes.All(b => b.Plan.Circuit == id)).ToList();
                if (inside.Count > boxes.Count) yield return $"The cables on the {name} make a loop. Each box should be fed one way only.";
            }
        }

        static IEnumerable<string> ThreeWire(RoughSite s)
        {
            if (s.ThreeWireA == null) yield break;
            var a = s.Box(s.ThreeWireA); var b = s.Box(s.ThreeWireB);
            if (a == null || b == null) yield break;
            var p = s.Pulls.FirstOrDefault(x => x.Touches(a) && x.Touches(b));
            if (p == null) yield return $"Run a cable straight from {a.Id} to {b.Id}: the fan and its light each need their own switched hot.";
            else if (p.Cable.Wires < 3) yield return $"The cable from {a.Id} to {b.Id} is {p.Cable.Short}: the fan and the light each need a switched hot (black and red), so it has to be 3-wire.";
        }

        static IEnumerable<string> LightFeed(RoughSite s)
        {
            if (s.LightFeed == null) yield break;
            var feed = s.Box(s.LightFeed);
            if (feed == null) yield break;
            var run = s.Pulls.FirstOrDefault(p => p.HomeRun && p.Boxes.Any(b => b.Plan.Circuit == feed.Plan.Circuit));
            if (run != null && !run.Touches(feed))
                yield return $"The home run goes to {Name(run.OtherEnd(s.Panel))}. Bring power into the switch box ({feed.Id}): with the feed at the fan, the switch box would need a neutral sent down too.";
        }
    }

    // ================= the site you get sent to =================

    public static class RoughSites
    {
        /// <summary>The bonus room going up behind the garage: about 19 by 14 ft, 9 ft walls, a door from the garage beside
        /// the panel, a window north and one east. The garage wall is the old 2x4 exterior wall; the new walls are 2x6.
        /// Ceiling joists run north-south. receptacles and fan pick what's on the plan.</summary>
        public static RoughSite BonusRoom(bool receptacles, bool fan)
        {
            const double xw = -2.95, xe = 2.95, zs = 0.155, zn = 4.4, t = Framing.Thick;
            var s = new RoughSite();
            FrameWall W(string id, string name, double x0, double z0, double dx, double dz, double len, double depth, bool bearing)
            {
                var w = new FrameWall { Id = id, Name = name, X0 = x0, Z0 = z0, Dx = dx, Dz = dz, Length = len, DepthIn = depth, Bearing = bearing };
                s.Walls.Add(w);
                return w;
            }
            var south = W("S", "garage wall", xw, zs, 1, 0, xe - xw, 3.5, true);
            var east = W("E", "east wall", xe, zs, 0, 1, zn - zs, 5.5, false);
            var north = W("N", "north wall", xe, zn, -1, 0, xe - xw, 5.5, true);
            var west = W("W", "west wall", xw, zn, 0, -1, zn - zs, 5.5, false);
            for (int i = 0; i < 4; i++) { s.Walls[i].Next = s.Walls[(i + 1) % 4]; s.Walls[(i + 1) % 4].Prev = s.Walls[i]; }

            // the doorway from the garage, and the panel's can recessed in its own bay of the garage wall
            south.Openings.Add(new Opening { A0 = -1.92 - xw, A1 = -1.12 - xw, Head = 2.10, Door = true });
            var can = new Opening { A0 = -0.196 - xw, A1 = 0.196 - xw, Sill = 1.05, Head = 1.85, Panel = true };
            south.Openings.Add(can);
            south.Frame(new[] { -0.215 - xw, 0.215 - xw });
            north.Openings.Add(new Opening { A0 = xe - 0.61, A1 = xe + 0.61, Sill = 0.91, Head = 2.10 });
            north.Frame();
            east.Openings.Add(new Opening { A0 = 1.85 - zs, A1 = 2.76 - zs, Sill = 0.91, Head = 2.10 });
            east.Frame();
            west.Frame();
            s.Panel = new PanelPoint { Wall = south, Can = can };

            // 2x8 joists, 16 in on center from the west wall, sitting on the garage wall and the north wall
            s.JoistZ0 = zs - south.Depth; s.JoistZ1 = zn + north.Depth;
            var jx = new List<double> { xw - west.Depth / 2 };
            for (double x = xw + Framing.OnCenter; x < xe - t; x += Framing.OnCenter) jx.Add(x);
            jx.Add(xe + east.Depth / 2);
            foreach (double x in jx)
                s.Joists.Add(new Member { Index = s.Joists.Count, Kind = MemberKind.Joist, A = x, Y0 = s.CeilingY, Y1 = s.CeilingY + Framing.JoistDepth });

            Member Stud(FrameWall w, double nearA) => w.Studs.Where(m => m.Kind == MemberKind.Stud || m.Kind == MemberKind.King)
                .OrderBy(m => Math.Abs(m.A - nearA)).First();
            void P(string id, BoxPurpose purpose, string circuit, FrameWall w, Member m, int side, double y, string label) =>
                s.Plan.Add(new PlannedBox { Id = id, Purpose = purpose, Circuit = circuit, Wall = w, Member = m, Side = side, Y = y, Label = label });
            const double recY = 0.45;   // 16 in to the bottom of the box
            if (receptacles)
            {
                s.Circuits.Add(("rec", 20, "20 A receptacle circuit"));
                P("R1", BoxPurpose.Receptacle, "rec", south, Stud(south, 0.708 - xw), -1, recY, "Garage wall, right of the panel");
                P("R2", BoxPurpose.Receptacle, "rec", east, Stud(east, 0.81), 1, recY, "East wall, near the corner");
                P("R3", BoxPurpose.Receptacle, "rec", north, Stud(north, 1.63), -1, recY, "North wall, right of the window");
                P("R4", BoxPurpose.Receptacle, "rec", north, Stud(north, 4.47), 1, recY, "North wall, left of the window");
                P("R5", BoxPurpose.Receptacle, "rec", west, Stud(west, 2.03), 1, recY, "West wall");
                P("R6", BoxPurpose.Receptacle, "rec", south, Stud(south, 0.41), 1, recY, "Garage wall, left of the door");
            }
            if (fan)
            {
                s.Circuits.Add(("light", 15, "15 A lighting circuit"));
                var king = south.Studs.First(m => m.Kind == MemberKind.King && m.A > -1.12 - xw);
                // 48 in to the top of the box, on the latch side of the door
                P("S1", BoxPurpose.Switches, "light", south, king, 1, 1.219 - 3.75 * Framing.In / 2, "Beside the door: fan and light switches");
                var joist = s.Joists.OrderBy(j => Math.Abs(j.A - (-0.1))).First();
                P("F1", BoxPurpose.Fan, "light", null, joist, 1, 2.28, "Ceiling, middle of the room: fan with a light kit");
                s.ThreeWireA = "S1"; s.ThreeWireB = "F1"; s.LightFeed = "S1";
            }
            return s;
        }
    }
}
