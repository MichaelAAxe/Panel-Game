// Panel swaps (v1.1): an old garage subpanel, fed from a 2-pole breaker in the main panel, comes out and a new main-lug
// load center goes in. Every circuit gets re-landed on new breakers. Where the old feeder is the 3-wire kind (two hots
// and a bare neutral doing double duty as the ground), it gets replaced with 4-wire aluminum SER, and the neutrals and
// grounds get split onto separate bars with the bonding screw out.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    /// <summary>Feeder cable stock and the load center's breaker spaces.</summary>
    public static class Sub
    {
        /// <summary>Aluminum SER (4-wire: two hots, an insulated neutral, a bare ground) on the supply house shelf:
        /// id, hot size (0 = 1/0), ground size, price per foot (guesses, Dec 2026).</summary>
        public static readonly (string id, int awg, int ground, string sizes, double perFoot)[] Feeders =
        {
            ("ser6", 6, 8, "6-6-6-8", 1.45),
            ("ser4", 4, 6, "4-4-4-6", 1.95),
            ("ser2", 2, 4, "2-2-2-4", 2.55),
            ("ser10", 0, 2, "1/0-1/0-1/0-2", 3.60),
        };

        public static string FeederName(string id)
        {
            var f = Feeders.FirstOrDefault(x => x.id == id);
            return f.id == null ? id : $"{f.sizes} aluminum SER cable";
        }

        public static double FeederPerFoot(string id) => Feeders.FirstOrDefault(x => x.id == id).perFoot;
        public static bool IsFeeder(string id) => Feeders.Any(x => x.id == id);

        /// <summary>310.16, 75 C column (SER in the open garage, not buried in insulation: a guess flagged in the changelog).</summary>
        public static int Ampacity(int awg, bool aluminum) => aluminum
            ? awg switch { 8 => 40, 6 => 50, 4 => 65, 3 => 75, 2 => 90, 1 => 100, 0 => 120, _ => 30 }
            : awg switch { 8 => 50, 6 => 65, 4 => 85, 3 => 100, 2 => 115, 1 => 130, 0 => 150, _ => 35 };

        /// <summary>240.4(B): the next standard breaker size up is allowed when the ampacity falls between sizes (up to 800 A).</summary>
        public static bool FeederOk(int awg, bool aluminum, int breaker)
        {
            int a = Ampacity(awg, aluminum);
            if (breaker <= a) return true;
            int next = CableDef.StandardBreakerSizes.First(s => s >= a);
            return breaker <= next;
        }

        /// <summary>The space a breaker terminal belongs to (0 when it's a lug or a bar).</summary>
        public static int SpaceOf(Terminal t)
        {
            if (t == null) return 0;
            string c = BoxDevice.Code(t);
            return c.Length > 1 && c[0] == 'B' && int.TryParse(c.Substring(1), out int k) ? k : 0;
        }

        /// <summary>The space a 2-pole breaker's handle sits in (the upper one), or the space itself.</summary>
        public static int TopSpace(BoxDevice d, int space) => space > 2 && d.Brk[space - 1] == "=" ? space - 2 : space;

        public static BreakerDef BreakerAt(BoxDevice d, int space)
        {
            if (space < 1 || space > d.Brk.Length) return null;
            string id = d.Brk[TopSpace(d, space) - 1];
            return id == null || id == "=" ? null : Catalog.Breaker(id);
        }

        /// <summary>Rows alternate legs, like the main panel: spaces 1-2 on L1, 3-4 on L2, 5-6 on L1...</summary>
        public static bool LegA(int space) => ((space - 1) / 2) % 2 == 0;

        public static string WhyCantSnap(BoxDevice d, int space, BreakerDef def)
        {
            if (d == null || d.Def.Kind != DeviceKind.LoadCenter) return "Snap breakers into the panel.";
            if (d.Old) return "Those old breakers only fit the old panel. Your new breakers go in the new one.";
            if (def.BrandFamily != Catalog.PanelBrand) return $"That breaker isn't listed for a {Catalog.PanelBrand} panel (110.3(B)).";
            if (d.Brk[space - 1] != null) return $"Space {space} already has a breaker in it.";
            if (def.TwoPole)
            {
                if (space + 2 > d.Brk.Length) return "A 2-pole breaker takes this space and the one below it, and there's no space below.";
                if (d.Brk[space + 1] != null) return $"A 2-pole breaker takes spaces {space} and {space + 2}, and {space + 2} is taken.";
            }
            return null;
        }

        public static void Snap(BoxDevice d, int space, BreakerDef def)
        {
            d.Brk[space - 1] = def.Id;
            if (def.TwoPole) d.Brk[space + 1] = "=";
        }

        /// <summary>Pulls the breaker at this space out (both poles). Returns it, or null when a wire is still on it.</summary>
        public static string WhyCantPull(BoxDevice d, int space)
        {
            int top = TopSpace(d, space);
            if (d.Brk[top - 1] == null) return "There's no breaker there.";
            var def = BreakerAt(d, top);
            if (d.T("B" + top).Landed.Count > 0 || def.TwoPole && d.T("B" + (top + 2)).Landed.Count > 0) return "Take its wires off first.";
            return null;
        }

        public static BreakerDef Pull(BoxDevice d, int space)
        {
            int top = TopSpace(d, space);
            var def = BreakerAt(d, top);
            d.Brk[top - 1] = null;
            if (def != null && def.TwoPole) d.Brk[top + 1] = null;
            return def;
        }

        /// <summary>Replace the old feeder with new SER. The old one's wires must be off everything.</summary>
        public static string WhyCantPullFeeder(DeviceBox b, string id)
        {
            if (b.Place != BoxPlace.Subpanel) return "There's no feeder on this job.";
            if (!IsFeeder(id)) return "That isn't feeder cable.";
            if (b.Line.Wires.Any(w => w.LandedOn != null)) return "Take the old feeder's wires off the panel's lugs first.";
            if (b.FeederId == id) return "That feeder is already pulled in.";
            return null;
        }

        public static void PullFeeder(DeviceBox b, string id, int feet)
        {
            var f = Feeders.First(x => x.id == id);
            var old = b.Line;
            var c = new BoxCable { Id = b.FeederId == null ? "sr" : "sr2", Role = CableRole.Line, Awg = f.awg, Meters = old.Meters, Aluminum = true };
            c.Wires.Add(new Conductor { Id = c.Id + ".H", Color = "black", Role = ConductorRole.Hot });
            c.Wires.Add(new Conductor { Id = c.Id + ".H2", Color = "red", Role = ConductorRole.Hot });
            c.Wires.Add(new Conductor { Id = c.Id + ".N", Color = "white", Role = ConductorRole.Neutral });
            c.Wires.Add(new Conductor { Id = c.Id + ".G", Color = "bare", Role = ConductorRole.Ground });
            b.Cables[b.Cables.IndexOf(old)] = c;
            b.FeederId = id;
            b.FeederFeet = feet;
        }

        /// <summary>Feet of feeder to pull: the run from the main panel plus the ends.</summary>
        public static int FeederFeetFor(DeviceBox b) => (int)Math.Ceiling(b.Line.Meters * 3.281) + 4;

        // ---------- the job ----------

        static BoxCable Branch(string id, string label, int awg, bool twoHots, double meters)
        {
            var c = new BoxCable { Id = id, Role = CableRole.Branch, Awg = awg, Meters = meters, Label = label };
            c.Wires.Add(new Conductor { Id = id + ".H", Color = "black", Role = ConductorRole.Hot });
            if (twoHots) c.Wires.Add(new Conductor { Id = id + ".H2", Color = "white", Role = ConductorRole.Hot, Reidentified = true });
            else c.Wires.Add(new Conductor { Id = id + ".N", Color = "white", Role = ConductorRole.Neutral });
            c.Wires.Add(new Conductor { Id = id + ".G", Color = "bare", Role = ConductorRole.Ground });
            return c;
        }

        /// <summary>The garage subpanel: an obsolete 60 A panel on the garage's right wall, fed from a 2-pole breaker in
        /// the main panel. Half the time its feeder is the old 3-wire aluminum SE cable (bare neutral, no ground), with
        /// every neutral and ground on one bonded bar.</summary>
        public static DeviceBox OldSubpanel(Job job, Random rng, int circuit, int feederBreaker, bool threeWire)
        {
            var box = new DeviceBox { Room = "Garage", Circuit = circuit, Place = BoxPlace.Subpanel, Want = DeviceKind.LoadCenter, OldPlate = "cover", OldPlateColor = "", Site = "sub" };
            job.Box = box;
            BoxCable feeder;
            if (threeWire)
            {
                feeder = OutdoorSetups.Seu("fd", CableRole.Line, 4, 6 + rng.Next(4));
                feeder.Aluminum = true;
            }
            else
            {
                feeder = new BoxCable { Id = "fd", Role = CableRole.Line, Awg = feederBreaker > 60 ? 2 : 4, Meters = 6 + rng.Next(4), Aluminum = true };
                feeder.Wires.Add(new Conductor { Id = "fd.H", Color = "black", Role = ConductorRole.Hot });
                feeder.Wires.Add(new Conductor { Id = "fd.H2", Color = "red", Role = ConductorRole.Hot });
                feeder.Wires.Add(new Conductor { Id = "fd.N", Color = "white", Role = ConductorRole.Neutral });
                feeder.Wires.Add(new Conductor { Id = "fd.G", Color = "bare", Role = ConductorRole.Ground });
            }
            box.Cables.Add(feeder);
            // the circuits it feeds: what a garage subpanel usually has on it
            var list = new List<(string label, int awg, bool two, int amps, CircuitLoad[] loads)>
            {
                ("Garage receptacles", 12, false, 20, new[] { new CircuitLoad { Name = "shop vac", Watts = 900 } }),
                ("Garage lights", 14, false, 15, new[] { new CircuitLoad { Name = "shop lights", Watts = 160 } }),
                ("Freezer", 12, false, 20, new[] { new CircuitLoad { Name = "chest freezer", Watts = 250 } }),
                ("Air compressor", 12, true, 20, new[] { new CircuitLoad { Name = "air compressor", A = "H", B = "H2", Watts = 2200 } }),
            };
            if (rng.NextDouble() < 0.5) list.Add(("Welder", 10, true, 30, new[] { new CircuitLoad { Name = "welder (idling)", A = "H", B = "H2", Watts = 800 } }));
            if (rng.NextDouble() < 0.6) list.Add(("Bench receptacles", 12, false, 20, new[] { new CircuitLoad { Name = "battery chargers", Watts = 300 } }));
            var old = box.Old = BoxDevice.Create(Devices.Get("lcold"), "o");
            old.InBox = true;
            old.Bonded = true;
            int space = 1;
            char id = 'a';
            foreach (var (label, awg, two, amps, loads) in list)
            {
                var c = Branch(id.ToString(), label, awg, two, 6 + rng.Next(14));
                id++;
                c.Loads.AddRange(loads);
                box.Cables.Add(c);
                // fill the old panel top down, 2-poles where they fit
                if (two && (space + 2 > old.Brk.Length || old.Brk[space + 1] != null)) space++;
                while (old.Brk[space - 1] != null) space++;
                string bid = two ? (amps >= 30 ? "vl30-2" : "vl20-2") : amps >= 20 ? "vl20" : "vl15";
                Snap(old, space, Catalog.Breaker(bid));
                job.Land(c.Wire("H"), old.T("B" + space));
                if (two) job.Land(c.Wire("H2"), old.T("B" + (space + 2)));
                else job.Land(c.Wire("N"), old.T("NB"));
                job.Land(c.Wire("G"), old.T("NB"));   // the old way: grounds and neutrals together on the one bar
                space++;
                while (space <= old.Brk.Length && old.Brk[space - 1] != null) space++;
            }
            job.Land(feeder.Wire("H"), old.T("L1"));
            job.Land(feeder.Wire("H2"), old.T("L2"));
            job.Land(feeder.Wire("N"), old.T("NL"));
            if (!threeWire) job.Land(feeder.Wire("G"), old.T("NB"));
            foreach (var t in old.Terminals) if (t.Landed.Count > 0) t.Torqued = true;
            return box;
        }
    }
}
