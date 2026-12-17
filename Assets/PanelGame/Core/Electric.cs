// Real electricity. The house's wiring becomes a resistor network: the utility transformer's two 120 V halves (L1 and
// L2, 240 V apart) with the center tap grounded, the service drop, the outdoor disconnect (2026) or service panel (2023),
// the main breaker, the bus, every breaker, the wires out to each room and the loads there, and back on the neutral, or
// on the ground when something is wrong. Every screw terminal is a small resistance that grows when it's loose.
//
// Nodal analysis solves it, so meters read what real meters read: about 120 V hot to neutral, 240 V across the legs,
// about 40 V across a loose neutral with a heater running, 0 V hot to neutral and 120 V neutral to ground when a neutral
// is open and something is plugged in.
//
// Split phase is modeled with signed voltages (+120 V on L1, -120 V on L2). That is exact for resistive loads, which is
// everything the game runs: heaters, lamps, toasters, chargers.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    /// <summary>A resistor network with voltage sources, solved by nodal analysis.</summary>
    public sealed class Network
    {
        public const string Earth = "earth";
        /// <summary>Every node leaks to earth through 1 gigohm, so a wire that connects to nothing still has a voltage (0).</summary>
        const double Leak = 1e-9;

        readonly Dictionary<string, int> index = new Dictionary<string, int>();
        readonly List<string> names = new List<string>();
        public readonly List<Branch> Branches = new List<Branch>();

        /// <summary>A resistor, optionally with a source in series. With nothing connected, V(A) - V(B) = Emf.</summary>
        public sealed class Branch
        {
            public int A, B;
            public double R;
            public double Emf;
            public string Tag;
        }

        public Network() { Node(Earth); }

        public int Count => names.Count;
        public bool Has(string n) => index.ContainsKey(n);
        public bool TryIndex(string n, out int i) => index.TryGetValue(n, out i);
        public string Name(int i) => names[i];

        public int Node(string n)
        {
            if (index.TryGetValue(n, out int i)) return i;
            i = names.Count;
            index[n] = i;
            names.Add(n);
            return i;
        }

        public Branch R(string a, string b, double ohms, string tag = null)
        {
            var br = new Branch { A = Node(a), B = Node(b), R = Math.Max(ohms, 1e-5), Tag = tag };
            Branches.Add(br);
            return br;
        }

        public Branch Source(string plus, string minus, double volts, double ohms, string tag = null)
        {
            var br = R(plus, minus, ohms, tag);
            br.Emf = volts;
            return br;
        }

        /// <summary>Every node's voltage to earth. sourcesOn false zeroes the sources (how an ohmmeter sees the circuit);
        /// inject adds currents into nodes, in amps.</summary>
        public double[] Solve(bool sourcesOn = true, IList<(int node, double amps)> inject = null)
        {
            int n = names.Count - 1;   // earth (node 0) is the reference
            var g = new double[n, n + 1];
            for (int i = 0; i < n; i++) g[i, i] = Leak;
            foreach (var br in Branches)
            {
                double y = 1.0 / br.R;
                int a = br.A - 1, b = br.B - 1;
                if (a >= 0) g[a, a] += y;
                if (b >= 0) g[b, b] += y;
                if (a >= 0 && b >= 0) { g[a, b] -= y; g[b, a] -= y; }
                if (sourcesOn && br.Emf != 0)
                {
                    // Norton equivalent: a source of Emf/R pushing into A and out of B
                    double cur = br.Emf * y;
                    if (a >= 0) g[a, n] += cur;
                    if (b >= 0) g[b, n] -= cur;
                }
            }
            if (inject != null)
                foreach (var (node, amps) in inject)
                    if (node > 0) g[node - 1, n] += amps;

            // Gaussian elimination with partial pivoting; the matrix is sparse, so most rows skip
            for (int col = 0; col < n; col++)
            {
                int piv = col;
                double best = Math.Abs(g[col, col]);
                for (int r = col + 1; r < n; r++)
                {
                    double v = Math.Abs(g[r, col]);
                    if (v > best) { best = v; piv = r; }
                }
                if (piv != col)
                    for (int c = col; c <= n; c++) { double t = g[col, c]; g[col, c] = g[piv, c]; g[piv, c] = t; }
                double d = g[col, col];
                for (int r = col + 1; r < n; r++)
                {
                    double f = g[r, col];
                    if (f == 0) continue;
                    f /= d;
                    for (int c = col; c <= n; c++) g[r, c] -= f * g[col, c];
                }
            }
            var volts = new double[n + 1];
            for (int r = n - 1; r >= 0; r--)
            {
                double s = g[r, n];
                for (int c = r + 1; c < n; c++) s -= g[r, c] * volts[c + 1];
                volts[r + 1] = s / g[r, r];
            }
            return volts;
        }

        /// <summary>Current through a branch from A to B.</summary>
        public static double Current(Branch br, double[] v, bool sourcesOn = true) => (v[br.A] - v[br.B] - (sourcesOn ? br.Emf : 0)) / br.R;
    }

    /// <summary>What's switched on when the network is built.</summary>
    public sealed class PowerState
    {
        public bool MainOn = true;
        /// <summary>Is this breaker's lever ON? Asked with the upper pole of a 2-pole breaker.</summary>
        public Func<BreakerSlot, bool> BreakerOn = s => true;
        /// <summary>What the new circuit's device draws right now, in watts at its rated voltage (0 = off). On a dryer or
        /// range this is the 240 V part (heater, oven, burners).</summary>
        public double NewLoadWatts;
        /// <summary>A dryer's or range's 120 V part (drum motor, clock, controls), from the black to the neutral.</summary>
        public double NewLoad120Watts;
        /// <summary>The house's existing loads are running.</summary>
        public bool HouseLoads = true;
    }

    /// <summary>The job's whole electrical system, built from the panel and the house and solved.</summary>
    public sealed class Grid
    {
        public readonly Job Job;
        public readonly PowerState State;
        public readonly Network Net = new Network();
        double[] v;
        readonly List<(BreakerSlot slot, Network.Branch br)> breakers = new List<(BreakerSlot, Network.Branch)>();
        readonly List<Network.Branch> mains = new List<Network.Branch>();

        /// <summary>Breakers a dead short tripped while solving (the instant, magnetic part of the trip curve).</summary>
        public readonly List<BreakerSlot> Tripped = new List<BreakerSlot>();
        public bool MainTripped;

        Grid(Job job, PowerState st) { Job = job; State = st; }

        // ---- node names ----
        public const string BusA = "BA", BusB = "BB", NeutralBar = "NB", GroundBar = "GB", Can = "CAN";
        public const string LineL1 = "L1", LineL2 = "L2", FeederNeutral = "FN", FeederGround = "FG";
        public static string Bus(BreakerSlot s) => Panel.LegA(s) ? BusA : BusB;
        public static string LugNode(Terminal t) => "LUG:" + t.Id;
        public static string NodeOf(Terminal t) =>
            t.Kind == TerminalKind.BreakerLug ? LugNode(t) : t.Kind == TerminalKind.NeutralBar ? NeutralBar : GroundBar;
        /// <summary>An existing circuit's wire where it lands in the panel ("H" hot, "H2" second hot, "N", "G").</summary>
        public static string WireEnd(int circuit, string which) => which + ":" + circuit;
        /// <summary>An existing circuit's conductor out at its receptacles and loads.</summary>
        public static string FarEnd(int circuit, string which) => "d" + which + ":" + circuit;
        /// <summary>The new cable's conductor where it is (or would be) landed in the panel, and out at the device.</summary>
        public static string NewEnd(Conductor c) => "C:" + c.Id;
        public static string NewFar(Conductor c) => "dev:" + c.Id;
        public static string NewFar(string id) => "dev:" + id;

        public static double OhmsPerMeter(int awg) => awg switch
        {
            14 => 0.00828, 12 => 0.00521, 10 => 0.00328, 8 => 0.00206, 6 => 0.0013, 4 => 0.000815, 3 => 0.000646, 2 => 0.000513,
            _ => 0.01,
        };

        /// <summary>The equipment ground in NM and MC cable: full size up to 10 AWG, 10 AWG on 8 and 6 AWG cable.</summary>
        public static int GroundAwg(int awg) => awg >= 10 ? awg : 10;

        // ================= build =================

        public static Grid Build(Job job, PowerState st)
        {
            var open = new HashSet<BreakerSlot>();
            bool mainOpen = false;
            Grid g = null;
            for (int pass = 0; pass < 8; pass++)
            {
                g = new Grid(job, st);
                g.Wire(open, mainOpen);
                g.v = g.Net.Solve();
                // a dead short trips a breaker instantly: the magnetic trip, roughly 10 times its rating
                var shorted = g.breakers
                    .Where(b => Math.Abs(Network.Current(b.br, g.v)) > 10 * b.slot.Breaker.Amps)
                    .Select(b => b.slot.Primary).Distinct().ToList();
                if (shorted.Count > 0) { foreach (var s in shorted) open.Add(s); continue; }
                if (!mainOpen && g.mains.Any(b => Math.Abs(Network.Current(b, g.v)) > 10 * job.Panel.MainAmps)) { mainOpen = true; continue; }
                break;
            }
            g.Tripped.AddRange(open);
            g.MainTripped = mainOpen;
            return g;
        }

        void Wire(HashSet<BreakerSlot> open, bool mainOpen)
        {
            var n = Net;
            var p = Job.Panel;
            // the utility's pole transformer: two 120 V windings in series, center tap grounded at the pole
            n.Source("X1", "XN", 120, 0.015, "xfmr:L1");
            n.Source("XN", "X2", 120, 0.015, "xfmr:L2");
            n.R("XN", Network.Earth, 5, "utility ground");
            n.R("X1", "S1", 0.02, "drop:L1");
            n.R("X2", "S2", 0.02, "drop:L2");
            n.R("XN", "SN", 0.02, "drop:N");
            // service or feeder conductors to the indoor panel's main lugs and neutral lug
            n.R("S1", LineL1, 0.012, "feeder:L1");
            n.R("S2", LineL2, 0.012, "feeder:L2");
            n.R("SN", FeederNeutral, 0.012, "feeder:N");
            if (!p.IsServiceEquipment)
            {
                // 2026: the outdoor disconnect is the service equipment, so the neutral is bonded out there, to its can
                // and its ground rods. The indoor panel gets a separate feeder ground (EGC).
                n.R("SN", "SG", 0.0005, "outdoor bond");
                n.R("SG", Network.Earth, 25, "outdoor rods");
                n.R("SG", FeederGround, 0.02, "feeder:G");
            }
            else n.R(FeederGround, Network.Earth, 25, "feeder:G");   // 2023: the grounding electrode conductor to the rods
            n.R(FeederGround, GroundBar, 0.0005, "contact:GL");
            n.R(FeederNeutral, NeutralBar, p.MainNeutralLug.ContactOhms, "contact:" + p.MainNeutralLug.Id);
            if (State.MainOn && !mainOpen)
            {
                mains.Add(n.R(LineL1, BusA, 0.0008, "main:L1"));
                mains.Add(n.R(LineL2, BusB, 0.0008, "main:L2"));
            }
            n.R(GroundBar, Can, 0.0005, "ground bar to can");
            if (p.BondingScrewInstalled) n.R(NeutralBar, Can, 0.0005, "bond");

            foreach (var s in p.Slots)
            {
                if (s.Breaker == null) continue;
                var prim = s.Primary;
                if (open.Contains(prim) || !State.BreakerOn(prim)) continue;
                // an off-brand breaker doesn't seat right on the stab: a hot spot
                double r = 0.004 + (s.Breaker.BrandFamily != p.BrandFamily ? 0.15 : 0);
                breakers.Add((s, n.R(Bus(s), LugNode(s.Lug), r, "brk:" + s.Index)));
            }

            for (int k = 0; k < p.Circuits.Count; k++) WireCircuit(k, p.Circuits[k]);
            WireNewCircuit();
        }

        void WireCircuit(int k, HouseCircuit c)
        {
            var n = Net;
            double rw = c.Meters * OhmsPerMeter(c.Awg), rg = c.Meters * OhmsPerMeter(GroundAwg(c.Awg));
            // a tripped GFCI receptacle at the head of the circuit opens its hot and neutral: everything past it is dead
            bool gfciOpen = c.GfciTripped;
            void Run(string which, Terminal t, double ohms)
            {
                string end = WireEnd(k, which);
                n.R(end, NodeOf(t), t.ContactOhms, "contact:" + t.Id);
                string far = gfciOpen && which != "G" ? "gfci" + which + ":" + k : FarEnd(k, which);
                n.R(end, far, ohms, "wire:" + end);
            }
            Run("H", c.Slot.Lug, rw);
            if (c.TwoPole) Run("H2", c.Slot.SecondPole.Lug, rw);
            if (c.Neutral != null) Run("N", c.Neutral, rw);
            if (c.Ground != null) Run("G", c.Ground, rg);
            if (State.HouseLoads)
                foreach (var l in c.Loads) n.R(FarEnd(k, l.A), FarEnd(k, l.B), l.Ohms, "load:" + k);
            if (c.LeakOhms > 0) n.R(FarEnd(k, "H"), FarEnd(k, "G"), c.LeakOhms, "leak:" + k);
        }

        void WireNewCircuit()
        {
            var j = Job;
            if (!j.CableRun || j.Cable == null || j.IsRepair) return;
            int awg = j.Cable.Def.Awg;
            double rw = j.RunMeters * OhmsPerMeter(awg), rg = j.RunMeters * OhmsPerMeter(GroundAwg(awg));
            foreach (var c in j.Cable.Conductors)
            {
                Net.R(NewEnd(c), NewFar(c), c.Role == ConductorRole.Ground ? rg : rw, "wire:" + NewEnd(c));
                if (c.LandedOn != null) Net.R(NewEnd(c), NodeOf(c.LandedOn), c.LandedOn.ContactOhms, "contact:" + c.LandedOn.Id);
            }
            // the device end: 240 V loads sit across the two hots (black and red, or black and a re-marked white); 120 V loads
            // from the hot that's in use (black, or the red of a 3-wire cable) to the white neutral
            if (State.NewLoadWatts > 0)
            {
                if (j.Volts == 240) Net.R(NewFar("hot"), NewFar("hot2"), 240.0 * 240.0 / State.NewLoadWatts, "load:new");
                else Net.R(NewFar(j.ActiveHot), NewFar("neutral"), 120.0 * 120.0 / State.NewLoadWatts, "load:new");
            }
            if (State.NewLoad120Watts > 0 && j.Split)
                Net.R(NewFar("hot"), NewFar("neutral"), 120.0 * 120.0 / State.NewLoad120Watts, "load:new120");
        }

        // ================= readings =================

        public bool Has(string node) => Net.Has(node);

        /// <summary>Voltage to earth (what a non-contact pen senses).</summary>
        public double V(string node) => Net.TryIndex(node, out int i) ? v[i] : 0;

        /// <summary>What a voltmeter reads between two points (AC, so no sign).</summary>
        public double Volts(string a, string b) => Math.Abs(V(a) - V(b));

        /// <summary>Signed current through every branch with this tag, summed (amps).</summary>
        public double Amps(string tag) => Net.Branches.Where(b => b.Tag == tag).Sum(b => Network.Current(b, v));

        /// <summary>What a clamp meter reads around these conductors together (a whole cable reads the leftover current
        /// that isn't coming back on the neutral: current leaking to ground).</summary>
        public double Clamp(params string[] wireTags) => Math.Abs(wireTags.Sum(Amps));

        /// <summary>What an ohmmeter reads between two points: sources off, the meter pushes a small current through.
        /// Returns infinity for an open circuit.</summary>
        public double Ohms(string a, string b)
        {
            if (a == b) return 0;
            if (!Net.TryIndex(a, out int ia) || !Net.TryIndex(b, out int ib)) return double.PositiveInfinity;
            var vv = Net.Solve(false, new[] { (ia, 1.0), (ib, -1.0) });
            double r = vv[ia] - vv[ib];
            return r > 4e7 ? double.PositiveInfinity : r;
        }

        /// <summary>Connections that are heating up: contact resistance times current squared, in watts.</summary>
        public IEnumerable<(string terminal, double watts, double amps)> HotSpots(double minWatts = 10)
        {
            foreach (var b in Net.Branches)
            {
                if (b.Tag == null) continue;
                bool contact = b.Tag.StartsWith("contact:");
                bool seat = b.Tag.StartsWith("brk:") && b.R > 0.1;
                if (!contact && !seat) continue;
                double i = Network.Current(b, v), w = i * i * b.R;
                if (w >= minWatts) yield return (contact ? b.Tag.Substring(8) : "breaker seat " + b.Tag.Substring(4), w, Math.Abs(i));
            }
        }

        /// <summary>The voltage a load is getting right now.</summary>
        public double LoadVolts(int circuit, CircuitLoad l) => Volts(FarEnd(circuit, l.A), FarEnd(circuit, l.B));

        /// <summary>Reading at one of a circuit's receptacles: hot to neutral, hot to ground, neutral to ground. pole 2 is
        /// the second hot of a shared-neutral circuit.</summary>
        public (double hn, double hg, double ng) Receptacle(int circuit, int pole = 1)
        {
            string h = FarEnd(circuit, pole == 2 ? "H2" : "H"), nn = FarEnd(circuit, "N"), g = FarEnd(circuit, "G");
            return (Volts(h, nn), Volts(h, g), Volts(nn, g));
        }

        /// <summary>Hot to neutral at the new circuit's device (or hot to hot on a 240 V circuit).</summary>
        public double NewDeviceVolts => Job.Cable == null ? 0 : Job.Volts == 240 ? Volts(NewFar("hot"), NewFar("hot2")) : Volts(NewFar(Job.ActiveHot), NewFar("neutral"));
        /// <summary>A clamp on the hot that feeds the device (the black, or the red when it's the one in use).</summary>
        public double NewHotAmps => Job.Cable == null ? 0 : Math.Abs(Amps("wire:" + NewEnd(Job.ActiveHot)));
        /// <summary>A clamp on one of the new cable's conductors.</summary>
        public double NewWireAmps(Conductor c) => c == null ? 0 : Math.Abs(Amps("wire:" + NewEnd(c)));
    }

    /// <summary>What a reading means, the way an experienced electrician would read it.</summary>
    public static class Diagnose
    {
        public static bool Normal(double v120) => v120 >= 108 && v120 <= 132;

        /// <summary>Hot to neutral, hot to ground and neutral to ground at a 120 V receptacle.</summary>
        public static string Receptacle(double hn, double hg, double ng)
        {
            if (hn < 3 && hg < 3 && ng < 3) return "Dead: the breaker is off or tripped, a GFCI is tripped, or the hot is open.";
            if (hn < 15 && ng > 90) return "Hot to neutral reads almost nothing, but neutral to ground reads line voltage: an open neutral. With something plugged in, the load pulls the dead neutral up to the hot's voltage.";
            if (hg < 15 && ng > 90 && Normal(hn)) return "Hot to ground reads almost nothing and neutral to ground reads line voltage: the ground is open, and something on the circuit is leaking onto it. The metal parts are live.";
            if (hg < 15 && Normal(hn)) return "The ground is open (no voltage hot to ground). Things work, but a fault would leave metal live.";
            if (hn > 132) return "Too much voltage hot to neutral. On a shared-neutral circuit or with a bad service neutral, one side of the 240 V gets more than its share.";
            if (hn < 108 && ng > 8) return "Low hot to neutral with voltage on the neutral: current is fighting through a loose or burned neutral connection somewhere between here and the panel.";
            if (hn < 108 && ng < 8) return "Low on the hot side with almost nothing on the neutral: a loose or burned hot connection (a breaker terminal or a splice).";
            if (ng > 4) return "Normal hot to neutral, but a few volts neutral to ground: normal voltage drop on a loaded neutral, unless it keeps climbing.";
            return "Normal: about 120 V hot to neutral and hot to ground, and almost nothing neutral to ground.";
        }

        /// <summary>Volts read across one connection (probe on the wire, probe on its terminal).</summary>
        public static string AcrossConnection(double volts, double amps)
        {
            if (volts < 0.5) return "Almost no voltage across the connection: it's tight (or nothing is flowing through it).";
            if (volts < 3) return "A little voltage across one connection: it's starting to go bad.";
            return $"{volts:0} V across one connection is a bad, loose or burned connection: current is fighting through it and making heat ({volts * amps:0} W).";
        }
    }

    /// <summary>Checks for service calls: is the house back to normal?</summary>
    public static class Repairs
    {
        /// <summary>Everything still wrong with the house, solved with the main and every breaker ON. Empty = fixed.</summary>
        public static List<string> Problems(Job job, Grid g)
        {
            var list = new List<string>();
            var p = job.Panel;
            for (int k = 0; k < p.Circuits.Count; k++)
            {
                var c = p.Circuits[k];
                if (c.GfciTripped) list.Add($"{c.Label}: a GFCI receptacle on this circuit is tripped, so its outlets are dead.");
                foreach (var l in c.Loads)
                {
                    double got = g.LoadVolts(k, l), rated = l.RatedVolts;
                    if (got < rated * 0.9 || got > rated * 1.1)
                        list.Add($"{c.Label}: the {l.Name} gets {got:0} V instead of {rated} V.");
                }
                if (c.Ground != null)
                {
                    double frame = g.Volts(Grid.FarEnd(k, "G"), Grid.GroundBar);
                    if (frame > 30) list.Add($"{c.Label}: the metal parts on this circuit read {frame:0} V to ground. Shock hazard!");
                }
            }
            foreach (var (term, watts, _) in g.HotSpots(15))
                list.Add($"The connection at {term} is heating up ({watts:0} W).");
            if (!p.IsServiceEquipment && p.BondingScrewInstalled)
                list.Add("The bonding screw is in, in a feeder panel: neutral current is running on the grounds and the can.");
            if (p.IsServiceEquipment && !p.BondingScrewInstalled)
                list.Add("This service panel has no main bonding jumper: a ground fault can't trip a breaker.");
            return list;
        }
    }
}
