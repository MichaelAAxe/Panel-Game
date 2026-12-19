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
        public static string NodeOf(Terminal t) => t.Kind switch
        {
            TerminalKind.BreakerLug => LugNode(t),
            TerminalKind.NeutralBar => NeutralBar,
            TerminalKind.GroundBar => GroundBar,
            TerminalKind.Splice => "sp:" + t.Id,
            _ => "dv:" + t.Id,   // a device's screw or lug in a box
        };
        /// <summary>A box conductor's end, in the box.</summary>
        public static string BoxNode(Conductor c) => "bx:" + c.Id;
        /// <summary>The doorbell chime's TRANS and FRONT terminals, and the button's far side of the bell wire.</summary>
        public const string BellTrans = "bell:trans", BellFront = "bell:front", BellButton = "bell:btn";
        /// <summary>The light fixture a switch box controls: "H" its hot (the switch leg), "N" its neutral, "G" its metal.</summary>
        public static string LightNode(int circuit, string which) => "lt" + which + ":" + circuit;
        /// <summary>A device's face: the narrow (hot) slot, the wide (neutral) slot and the ground hole. A GFCI's face sits
        /// behind its contacts; a plain receptacle's face is its screws' brass and silver strips.</summary>
        public static (string h, string n, string g) FaceNodes(BoxDevice d)
        {
            string g = NodeOf(d.T(d.Def.HasLugs ? "GB" : "G") ?? d.T("NB"));
            switch (d.Def.Kind)
            {
                case DeviceKind.Gfci:
                case DeviceKind.AfciReceptacle: return ("fc:" + d.Tag + ":H", "fc:" + d.Tag + ":N", g);
                case DeviceKind.Receptacle: return (NodeOf(d.T("B1")), NodeOf(d.T("S1")), g);
                case DeviceKind.Disconnect:
                case DeviceKind.TransferSwitch:
                case DeviceKind.MeterSocket: return (NodeOf(d.T("T1")), NodeOf(d.T("T2")), g);
                case DeviceKind.LoadCenter: return (NodeOf(d.T("L1")), NodeOf(d.T("NL")), g);
                default: return (NodeOf(d.T("T1")), NodeOf(d.T("T2")), g);
            }
        }
        /// <summary>A subpanel branch circuit's conductor out at its receptacles and loads.</summary>
        public static string SubNode(BoxCable c, string which) => "sub:" + c.Id + ":" + which;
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
            18 => 0.021, 14 => 0.00828, 12 => 0.00521, 10 => 0.00328, 8 => 0.00206, 6 => 0.0013, 4 => 0.000815, 3 => 0.000646, 2 => 0.000513, 1 => 0.000407, 0 => 0.000323,
            _ => 0.01,
        };

        /// <summary>The equipment ground in NM and MC cable: full size up to 10 AWG, 10 AWG on 8 and 6 AWG cable.</summary>
        public static int GroundAwg(int awg) => awg >= 10 ? awg : 10;

        // ================= build =================

        public static Grid Build(Job job, PowerState st)
        {
            var open = new HashSet<BreakerSlot>();
            bool mainOpen = false, atsGen = false;
            Grid g = null;
            for (int pass = 0; pass < 8; pass++)
            {
                g = new Grid(job, st) { atsGen = atsGen };
                g.Wire(open, mainOpen);
                g.v = g.Net.Solve();
                // a dead short trips a breaker instantly: the magnetic trip, roughly 10 times its rating
                var shorted = g.breakers
                    .Where(b => Math.Abs(Network.Current(b.br, g.v)) > 10 * b.slot.Breaker.Amps)
                    .Select(b => b.slot.Primary).Distinct().ToList();
                if (shorted.Count > 0) { foreach (var s in shorted) open.Add(s); continue; }
                if (!mainOpen && g.mains.Any(b => Math.Abs(Network.Current(b, g.v)) > 10 * job.Panel.MainAmps)) { mainOpen = true; continue; }
                if (!atsGen && g.UtilityLost()) { atsGen = true; continue; }   // the transfer switch starts the generator and transfers
                if (g.AddSecondaries()) g.v = g.Net.Solve();
                break;
            }
            g.Tripped.AddRange(open);
            g.MainTripped = mainOpen;
            return g;
        }

        /// <summary>A doorbell transformer's secondary: once the house is solved, the volts across its primary leads set its
        /// output (16/120 of them for a 16 V one), behind its winding's resistance. Isolated: it doesn't touch ground.</summary>
        bool atsGen;

        /// <summary>A generator job's transfer switch sees less than about 180 V on its UTILITY lugs.</summary>
        bool UtilityLost()
        {
            var box = Job.Box;
            var d = box?.New;
            if (box == null || box.Site != "gen" || !box.GenAuto || d == null || d.Def.Kind != DeviceKind.TransferSwitch) return false;
            return Math.Abs(V(NodeOf(d.T("N1"))) - V(NodeOf(d.T("N2")))) < 180;
        }

        bool AddSecondaries()
        {
            var box = Job.Box;
            if (box == null || box.Place != BoxPlace.Doorbell) return false;
            bool any = false;
            foreach (var d in box.Devices.Where(d => d.Def.Kind == DeviceKind.Transformer && !d.WornOut))
            {
                double vp = Math.Abs(V(BoxNode(d.Leads.Wire("H"))) - V(BoxNode(d.Leads.Wire("N"))));
                if (vp < 1) continue;
                double rint = d.Def.SecVolts * d.Def.SecVolts / d.Def.VA * 0.3;
                Net.Source(NodeOf(d.T("S1")), NodeOf(d.T("S2")), vp * d.Def.SecVolts / 120.0, rint, "xfmr secondary");
                any = true;
            }
            return any;
        }

        void Wire(HashSet<BreakerSlot> open, bool mainOpen)
        {
            var n = Net;
            var p = Job.Panel;
            // the utility's pole transformer: two 120 V windings in series, center tap grounded at the pole
            n.Source("X1", "XN", 120, 0.015, "xfmr:L1");
            n.Source("XN", "X2", 120, 0.015, "xfmr:L2");
            n.R("XN", Network.Earth, 5, "utility ground");
            var svc = Job.Box != null && Job.Box.Place == BoxPlace.Service ? Job.Box : null;
            if (svc == null)
            {
                n.R("X1", "S1", 0.02, "drop:L1");
                n.R("X2", "S2", 0.02, "drop:L2");
                n.R("XN", "SN", 0.02, "drop:N");
            }
            else
            {
                // the drop's conductors end at the weatherhead, tapped (or not) to the SEU that runs down to the meter socket
                n.R("X1", "drop:H", 0.02, "drop:L1");
                n.R("X2", "drop:H2", 0.02, "drop:L2");
                n.R("XN", "drop:N", 0.02, "drop:N");
                foreach (var w in svc.DropTapped) n.R("drop:" + w, "wh:" + w, 0.0004, "tap:" + w);
                WireBox(-1, svc);
            }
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
            // the device box you're working in sits on this circuit
            var box = Job.Box != null && Job.Box.Circuit == k && Job.Box.Place != BoxPlace.Service ? Job.Box : null;
            // a tripped GFCI receptacle at the head of the circuit opens its hot and neutral: everything past it is dead
            // (unless that GFCI is the one in your box: then the box decides)
            bool gfciOpen = c.GfciTripped && !(box != null && box.Place == BoxPlace.GfciHead);
            void Run(string which, Terminal t, double ohms)
            {
                string end = WireEnd(k, which);
                n.R(end, NodeOf(t), t.ContactOhms, "contact:" + t.Id);
                var lineWire = box != null && box.Through ? box.Line?.Wire(which) : null;
                string far = gfciOpen && which != "G" ? "gfci" + which + ":" + k : lineWire != null ? BoxNode(lineWire) : FarEnd(k, which);
                n.R(end, far, ohms, "wire:" + end);
            }
            Run("H", c.Slot.Lug, rw);
            if (c.TwoPole) Run("H2", c.Slot.SecondPole.Lug, rw);
            if (c.Neutral != null) Run("N", c.Neutral, rw);
            if (c.Ground != null) Run("G", c.Ground, rg);
            if (State.HouseLoads)
                foreach (var l in c.Loads) n.R(FarEnd(k, l.A), FarEnd(k, l.B), l.Ohms, "load:" + k);
            if (c.LeakOhms > 0) n.R(FarEnd(k, "H"), FarEnd(k, "G"), c.LeakOhms, "leak:" + k);
            if (box != null) WireBox(k, box);
        }

        /// <summary>The box on circuit k: its cables out to where they go, every conductor end to the screw or splice it's
        /// in, and the devices' insides (a receptacle's brass and silver strips, a GFCI's contacts, a switch, a disconnect's
        /// blades).</summary>
        void WireBox(int k, DeviceBox box)
        {
            var n = Net;
            foreach (var cable in box.Cables)
            {
                double rw = cable.Meters * OhmsPerMeter(cable.Awg), rg = cable.Meters * OhmsPerMeter(GroundAwg(cable.Awg));
                foreach (var w in cable.Wires)
                {
                    string which = DeviceBox.Which(w), node = BoxNode(w);
                    double ohms = which == "G" ? rg : rw;
                    if (box.Place == BoxPlace.Service)
                    {
                        // up to the weatherhead, down to the service disconnect (S1, S2, SN), or out to the ground rods
                        if (cable.Role == CableRole.Line) n.R(node, "wh:" + which, ohms * 0.6, "wire:" + node);
                        else if (cable.Role == CableRole.Load) n.R(node, which == "H" ? "S1" : which == "H2" ? "S2" : "SN", ohms * 0.6, "wire:" + node);
                        else { n.R(node, "rods:meter", ohms, "wire:" + node); n.R("rods:meter", Network.Earth, 25, "meter rods"); }
                        continue;
                    }
                    switch (cable.Role)
                    {
                        case CableRole.Line:
                            // fed from the panel (through the box) or from the outlets before it (the end of the run)
                            if (!box.Through) n.R(FarEnd(k, which), node, ohms, "wire:" + node);
                            break;
                        case CableRole.Load:
                        case CableRole.Whip:
                            n.R(node, FarEnd(k, which), ohms, "wire:" + node);
                            break;
                        case CableRole.Light:
                            n.R(node, LightNode(k, which), ohms, "wire:" + node);
                            break;
                        case CableRole.Gen:
                            n.R(node, "gen:" + which, ohms, "wire:" + node);
                            break;
                        case CableRole.Branch:
                            n.R(node, SubNode(cable, which), ohms, "wire:" + node);
                            break;
                        case CableRole.Bell:
                            // red up to the chime's TRANS, white out to the button (the button's other wire goes on to FRONT)
                            n.R(node, which == "R" ? BellTrans : BellButton, ohms, "wire:" + node);
                            break;
                    }
                }
            }
            if (box.Site == "gen" && atsGen && box.GenAuto)
            {
                // the generator running: two 120 V windings in series, its neutral floating (bonded at the service through the
                // transfer switch's solid neutral), its frame on the feeder's ground
                n.Source("gen:H", "gen:N", 120, 0.06, "generator:L1");
                n.Source("gen:N", "gen:H2", 120, 0.06, "generator:L2");
            }
            if (box.Place == BoxPlace.CeilingFan && box.TwoSwitches)
                n.R(FarEnd(k, "H"), FarEnd(k, "R"), 0.002, "second switch");   // both switches by the door ON: the red is a switched hot too
            if (box.Place == BoxPlace.Doorbell)
            {
                n.R(BellTrans, BellFront, 16, "load:chime");                       // the chime's coil
                if (box.BellPressed) n.R(BellButton, BellFront, 0.05, "button");
                else if (box.VideoDoorbell) n.R(BellButton, BellFront, 60, "load:video doorbell");   // it trickles through the chime to stay charged
            }
            if (State.HouseLoads)
                foreach (var c in box.Branches)
                    foreach (var l in c.Loads) n.R(SubNode(c, l.A), SubNode(c, l.B), l.Ohms, "load:" + c.Label);
            if (box.LightCable != null && State.HouseLoads)
                n.R(LightNode(k, "H"), LightNode(k, "N"), 120.0 * 120.0 / Math.Max(1, box.LightWatts), "load:light");
            foreach (var p in box.Pigtails.Where(p => p.Id.EndsWith(".A")))
                n.R(BoxNode(p), BoxNode(p.Mate), 0.002, "wire:" + BoxNode(p));
            foreach (var w in box.Wires)
                if (w.LandedOn != null) n.R(BoxNode(w), NodeOf(w.LandedOn), w.LandedOn.ContactOhms, "contact:" + (w.LandedOn.Label ?? w.LandedOn.Id));
            foreach (var d in box.Devices)
            {
                string N(string code) => NodeOf(d.T(code));
                switch (d.Def.Kind)
                {
                    case DeviceKind.Receptacle:
                        // the break-off tabs tie the two brass screws together, and the two silver ones
                        n.R(N("B1"), N("B2"), 0.0005, "tab");
                        n.R(N("S1"), N("S2"), 0.0005, "tab");
                        break;
                    case DeviceKind.Gfci:
                    case DeviceKind.AfciReceptacle:
                        if (!d.Tripped)
                        {
                            var (fh, fn, _) = FaceNodes(d);
                            n.R(N("LH"), fh, 0.002, "contacts");
                            n.R(N("LN"), fn, 0.002, "contacts");
                            n.R(N("LH"), N("OH"), 0.002, "contacts");
                            n.R(N("LN"), N("ON"), 0.002, "contacts");
                        }
                        break;
                    case DeviceKind.Switch:
                    case DeviceKind.Dimmer:
                        if (d.On) n.R(N("T1"), N("T2"), d.Def.Kind == DeviceKind.Dimmer ? 0.01 : 0.001, "switch");
                        break;
                    case DeviceKind.LoadCenter:
                    {
                        // the main lugs feed the two bus legs; each breaker ties its space's terminal to its leg
                        n.R(N("NL"), N("NB"), 0.0002, "neutral bar");
                        n.R(N("GB"), "can:" + d.Tag, 0.0002, "ground bar");
                        if (d.Bonded) n.R(N("NB"), "can:" + d.Tag, 0.0002, "bonding screw");
                        for (int sp = 1; sp <= d.Brk.Length; sp++)
                        {
                            if (Sub.BreakerAt(d, sp) == null) continue;
                            n.R(N(Sub.LegA(sp) ? "L1" : "L2"), N("B" + sp), 0.001, "breaker");
                        }
                        break;
                    }
                    case DeviceKind.MeterSocket:
                        // the meter's blades bridge the line jaws to the load jaws (a burned jaw is a bad contact)
                        if (box.MeterIn)
                        {
                            double jaw = d.WornOut ? 0.05 : 0.0006;
                            n.R(N("L1"), N("T1"), jaw, "meter jaw");
                            n.R(N("L2"), N("T2"), 0.0006, "meter jaw");
                        }
                        break;
                    case DeviceKind.TransferSwitch:
                        // utility to load, or generator to load once the utility side has gone dead
                        d.OnGen = atsGen && box.GenAuto;
                        n.R(N(d.OnGen ? "E1" : "N1"), N("T1"), 0.0008, "transfer contacts");
                        n.R(N(d.OnGen ? "E2" : "N2"), N("T2"), 0.0008, "transfer contacts");
                        break;
                    case DeviceKind.SmokeAlarm:
                        // about half a watt between its black and white leads; the red interconnect only signals
                        if (d.Leads != null) n.R(BoxNode(d.Leads.Wire("H")), BoxNode(d.Leads.Wire("N")), 28800, "load:smoke alarm");
                        break;
                    case DeviceKind.CeilingFan:
                        // the motor (about 50 W) on its black lead, the LED light kit (about 18 W) on its blue
                        n.R(BoxNode(d.Leads.Wire("H")), BoxNode(d.Leads.Wire("N")), 288, "load:fan motor");
                        n.R(BoxNode(d.Leads.Wire("L")), BoxNode(d.Leads.Wire("N")), 800, "load:fan light");
                        break;
                    case DeviceKind.LightFixture:
                        if (d.Leads != null) n.R(BoxNode(d.Leads.Wire("H")), BoxNode(d.Leads.Wire("N")), 240, "load:ceiling light");
                        break;
                    case DeviceKind.Transformer:
                        // the primary winding across its black and white leads (a burned-out one is open)
                        if (!d.WornOut) n.R(BoxNode(d.Leads.Wire("H")), BoxNode(d.Leads.Wire("N")), 2400, "xfmr primary");
                        break;
                    case DeviceKind.Disconnect:
                        if (d.On)
                        {
                            // a fusible disconnect only passes power through a pole with a fuse in it
                            if (!d.Def.Fusible || d.Fuses[0] > 0) n.R(N("L1"), N("T1"), 0.0008, "blade");
                            if (!d.Def.Fusible || d.Fuses[1] > 0) n.R(N("L2"), N("T2"), 0.0008, "blade");
                        }
                        break;
                }
            }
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

        /// <summary>What a voltmeter reads between two points (AC, so no sign). A probe on a conductor that connects to
        /// nothing (an open ground, an empty screw) reads 0 against anything: the meter's own resistance pulls the loose
        /// end to the other probe.</summary>
        public double Volts(string a, string b)
        {
            bool fa = Floating(a), fb = Floating(b);
            if (fa != fb) return 0;
            return Math.Abs(V(a) - V(b));
        }

        HashSet<int> reached;

        /// <summary>The node has no path to earth or to the utility (through anything less than about 100 kilohms).</summary>
        public bool Floating(string node)
        {
            if (!Net.TryIndex(node, out int i)) return true;
            if (reached == null)
            {
                reached = new HashSet<int> { 0 };
                var adj = new Dictionary<int, List<int>>();
                foreach (var b in Net.Branches)
                {
                    if (b.R > 1e5) continue;
                    if (!adj.TryGetValue(b.A, out var la)) adj[b.A] = la = new List<int>();
                    if (!adj.TryGetValue(b.B, out var lb)) adj[b.B] = lb = new List<int>();
                    la.Add(b.B); lb.Add(b.A);
                }
                var todo = new Stack<int>(); todo.Push(0);
                while (todo.Count > 0)
                    if (adj.TryGetValue(todo.Pop(), out var next))
                        foreach (var x in next) if (reached.Add(x)) todo.Push(x);
            }
            return !reached.Contains(i);
        }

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
            if (job.Box != null) list.AddRange(BoxProblems(job.Box));
            if (!p.IsServiceEquipment && p.BondingScrewInstalled)
                list.Add("The bonding screw is in, in a feeder panel: neutral current is running on the grounds and the can.");
            if (p.IsServiceEquipment && !p.BondingScrewInstalled)
                list.Add("This service panel has no main bonding jumper: a ground fault can't trip a breaker.");
            return list;
        }

        /// <summary>A box you opened on a service call has to be put back together right: every wire under a screw (not in a
        /// back-stab hole) and tight, nothing loose, the device screwed in and the plate on.</summary>
        public static IEnumerable<string> BoxProblems(DeviceBox box)
        {
            var d = box.Current;
            string where = "in the " + (box.Room.Contains("'") ? box.Room : box.Room.ToLowerInvariant());
            foreach (var t in box.Terminals.Where(t => t.Landed.Count > 0 && (box.DeviceOf(t) == null || box.DeviceOf(t) == d)))
            {
                if (t.PushIn) yield return $"A wire is still pushed into the back-stab hole at the {t.Label} {where}. Move it under the screw.";
                else if (!t.Tight) yield return $"The {t.Label} {where} is loose.";
            }
            foreach (var w in box.LooseEnds) yield return $"A {w.Color} wire's end is loose in the box {where}.";
            if (d == null && box.Place == BoxPlace.Disconnect)
            {
                if (!box.PlateOn) yield return $"The junction box's cover {where} is off.";
            }
            else if (d == null || !d.InBox) yield return $"The device {where} is still pulled out of its box.";
            else if (!box.PlateOn) yield return $"The plate {where} is still off.";
        }
    }
}
