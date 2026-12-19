// Circuit model for the panel wiring game. Plain C#, no UnityEngine, so it can be unit tested outside Unity.
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    public enum CodeEdition { NEC2026, NEC2023 }

    public enum Protection { Standard, AFCI, GFCI, DualFunction }

    public enum ConductorRole { Hot, Neutral, Ground }

    /// <summary>Panel terminals, then the ones in a device box (v0.4): a device's hot (brass) and neutral (silver) screws,
    /// its green ground screw (or a disconnect's ground bar), and a splice (a wire nut or a lever connector).</summary>
    public enum TerminalKind { BreakerLug, NeutralBar, GroundBar, DeviceHot, DeviceNeutral, DeviceGround, Splice, LowVolt }

    /// <summary>NM-B (Romex) is limited to its 60 C ampacity (334.80). MC cable with THHN conductors can use the 75 C
    /// column when the breaker and equipment terminals are rated 75 C (110.14(C)(1)).</summary>
    public enum CableKind { NM, MC }

    /// <summary>What the new circuit feeds: a 120 V branch circuit, a 240 V heater, a hardwired EV charger, a water heater,
    /// an A/C condenser (all 240 V with no neutral), or a dryer or range (120/240 V: two hots, a neutral and a ground).</summary>
    public enum CircuitKind { Branch120, Heat240, EvCharger, WaterHeater, AirConditioner, Dryer, Range, AirHandler, Motor240, Surge, GenInlet }

    public sealed class BreakerDef
    {
        public string Id;
        public string Name;
        public int Amps;
        public int Poles = 1;
        public Protection Protection;
        public string BrandFamily;
        public int Price;

        public bool TwoPole => Poles == 2;
        public bool HasArcFault => Protection == Protection.AFCI || Protection == Protection.DualFunction;
        public bool HasGroundFault => Protection == Protection.GFCI || Protection == Protection.DualFunction;
    }

    public sealed class CableDef
    {
        public string Id;
        public string Name;
        public int Awg;            // copper conductor size
        public string JacketColor; // NM-B industry colors: white 14, yellow 12, orange 10, black 6 and 8; MC is "armor"
        public CableKind Kind = CableKind.NM;
        /// <summary>Insulated conductors besides the ground: 2 (black and white) or 3 (black, red and white).</summary>
        public int Wires = 2;
        /// <summary>Supply house price per foot, in dollars.</summary>
        public double PerFoot;

        /// <summary>A device's own factory leads (a surge protector's), not cable off a box: they come already through
        /// the knockout, and the supply house doesn't sell them by the foot.</summary>
        public bool Leads;

        public string Short => Leads ? $"the protector's {Awg} AWG leads" : $"{Awg}/{Wires} {(Kind == CableKind.MC ? "MC" : "NM")}";

        /// <summary>8 and 6 AWG cable needs a 3/4 in connector; 14 through 10 AWG fits a 3/8 in one.</summary>
        public bool LargeConnector => Awg <= 8;

        /// <summary>Copper ampacity, Table 310.16: 60 C column for NM-B, 75 C column for MC with THHN.</summary>
        public int Ampacity => Awg switch
        {
            14 => Kind == CableKind.MC ? 20 : 15,
            12 => Kind == CableKind.MC ? 25 : 20,
            10 => Kind == CableKind.MC ? 35 : 30,
            8 => Kind == CableKind.MC ? 50 : 40,
            6 => Kind == CableKind.MC ? 65 : 55,
            _ => 0,
        };

        public static readonly int[] StandardBreakerSizes = { 15, 20, 25, 30, 35, 40, 45, 50, 60, 70, 80, 90, 100 };

        /// <summary>Largest breaker allowed on this wire: 240.4(D) caps 14, 12 and 10 AWG at 15, 20 and 30 A; bigger wire
        /// may use the next standard size above its ampacity (240.4(B)).</summary>
        public int MaxBreakerAmps => Awg switch
        {
            14 => 15, 12 => 20, 10 => 30,
            _ => StandardBreakerSizes.First(a => a >= Ampacity),
        };
    }

    public sealed class Terminal
    {
        public string Id;
        public TerminalKind Kind;
        public readonly List<Conductor> Landed = new List<Conductor>();
        public int PreexistingConductors; // wires from the house's existing circuits
        public bool Torqued;   // tightened to the label value with a torque screwdriver (NEC 110.14(D))
        public bool Snug;      // tightened by hand with a plain screwdriver: holds, but not verified to spec
        /// <summary>What to call it in a device box, e.g. "new GFCI's LINE brass screw" (null on panel terminals).</summary>
        public string Label;
        /// <summary>How many conductors it's listed for: 1 for a device screw, more for a splice or a ground bar (0 = not
        /// checked here; the panel rules check the panel).</summary>
        public int Ports;
        /// <summary>A splice made with a lever connector (false: a twist-on wire nut).</summary>
        public bool Lever;
        /// <summary>The wire is pushed into the back-stab hole beside the screw instead of under it. Tightening the screw does
        /// nothing for it, and old ones burn loose.</summary>
        public bool PushIn;

        /// <summary>Electrically tight: no arcing. Torqued or at least snugged down.</summary>
        public bool Tight => !PushIn && (Torqued || Snug);
        public bool IsSplice => Kind == TerminalKind.Splice;
        public bool InBox => Kind >= TerminalKind.DeviceHot;

        /// <summary>Contact resistance when the screw is not tight, in ohms. A freshly landed wire that was never tightened
        /// is about 0.8; a burned, loose old connection can be several ohms, and an open one is effectively infinite.</summary>
        public double LooseOhms = 0.8;

        /// <summary>Resistance of the connection under this screw, in ohms.</summary>
        public double ContactOhms => PushIn ? LooseOhms : Torqued ? 0.0005 : Snug ? 0.002 : LooseOhms;

        public int ConductorCount => Landed.Count + PreexistingConductors;
    }

    public sealed class Conductor
    {
        public string Id;
        public ConductorRole Role;
        public string Color;
        public Terminal LandedOn;
        /// <summary>A white conductor wrapped with black tape so it is marked as a hot (200.7(C)(1)).</summary>
        public bool Reidentified;
        /// <summary>A wire nut twisted onto the end of a spare conductor that isn't landed anywhere.</summary>
        public bool Capped;
        /// <summary>A pigtail's other end: a short piece of wire has two ends you land separately (null for cable wires).</summary>
        public Conductor Mate;
        public bool IsWhite => Color == "white";
    }

    public sealed class Cable
    {
        public CableDef Def;
        public Conductor Hot;
        /// <summary>The white. Null when a 2-wire cable feeds a 240 V load: then the white is the second hot (Hot2).</summary>
        public Conductor Neutral;
        /// <summary>The red in a 3-wire cable, or the white of a 2-wire cable used as a second hot.</summary>
        public Conductor Hot2;
        public Conductor Ground;
        public bool ConnectorInstalled;
        public CableKind ConnectorKind = CableKind.NM;
        /// <summary>The connector in the knockout is the 3/4 in size (for 8 and 6 AWG cable), not the 3/8 in.</summary>
        public bool ConnectorLarge;

        /// <summary>In cable order: black, then red, then white, then the ground.</summary>
        public IEnumerable<Conductor> Conductors => Hot2 != null && Neutral != null
            ? new[] { Hot, Hot2, Neutral, Ground }
            : new[] { Hot, Neutral ?? Hot2, Ground };

        /// <param name="twoHots">A 2-wire cable on a 240 V load: the white is used as a second hot and must be
        /// re-identified. A 3-wire cable always has a red second hot and a white neutral.</param>
        public static Cable Create(CableDef def, bool twoHots = false)
        {
            var c = new Cable
            {
                Def = def,
                Hot = new Conductor { Id = "hot", Role = ConductorRole.Hot, Color = "black" },
                // MC cable carries an insulated green ground; NM has a bare one
                Ground = new Conductor { Id = "ground", Role = ConductorRole.Ground, Color = def.Kind == CableKind.MC || def.Leads ? "green" : "bare" },
            };
            if (def.Wires >= 3)
            {
                c.Hot2 = new Conductor { Id = "hot2", Role = ConductorRole.Hot, Color = "red" };
                c.Neutral = new Conductor { Id = "neutral", Role = ConductorRole.Neutral, Color = "white" };
            }
            else if (twoHots) c.Hot2 = new Conductor { Id = "hot2", Role = ConductorRole.Hot, Color = "white" };
            else c.Neutral = new Conductor { Id = "neutral", Role = ConductorRole.Neutral, Color = "white" };
            return c;
        }
    }

    public sealed class BreakerSlot
    {
        public int Index;
        public BreakerDef Breaker;
        public bool Preexisting;     // a breaker for an existing house circuit
        public string ExistingLabel;
        public Terminal Lug;
        /// <summary>A 2-pole breaker fills this space and the one below it (next row, same side, opposite bus phase).
        /// The upper space holds the breaker and points to SecondPole; the lower one points back with PrimaryPole.</summary>
        public BreakerSlot SecondPole;
        public BreakerSlot PrimaryPole;
        public BreakerSlot Primary => PrimaryPole ?? this;
    }

    /// <summary>Something running on an existing house circuit. A and B are the circuit's conductors at the far end:
    /// "H" hot, "H2" second hot, "N" neutral. Across H and H2 it is a 240 V load; otherwise 120 V.</summary>
    public sealed class CircuitLoad
    {
        public string Name;
        public string A = "H", B = "N";
        public int Watts;
        public int RatedVolts => (A == "H" && B == "H2") || (A == "H2" && B == "H") ? 240 : 120;
        public double Ohms => (double)RatedVolts * RatedVolts / Watts;
    }

    /// <summary>What an existing circuit feeds: general receptacles and lights, one appliance, a shared-neutral
    /// (multi-wire) receptacle circuit, a 120/240 V dryer or range, or a 240 V-only load like a water heater.</summary>
    public enum CircuitUse { General, Appliance, Shared, Dryer, Range, Fixed240 }

    /// <summary>An existing circuit in the house: its breaker, where its neutral and ground land, the rooms it feeds and
    /// what's running on it right now.</summary>
    public sealed class HouseCircuit
    {
        public string Label;                              // the panel directory label
        public CircuitUse Use = CircuitUse.General;
        public readonly List<string> Rooms = new List<string>();       // rooms whose receptacles it feeds
        public readonly List<string> LightRooms = new List<string>();  // rooms whose lights it feeds
        public BreakerSlot Slot;                          // the breaker (upper pole of a 2-pole)
        public Terminal Neutral;                          // null on a 240 V-only circuit (water heater, A/C)
        public Terminal Ground;
        public int Awg = 14;
        public double Meters = 15;                        // one-way length of the run
        public double LeakOhms;                           // an appliance leaking from hot to its metal case (0 = none)
        public string LeakName;
        public readonly List<CircuitLoad> Loads = new List<CircuitLoad>();
        /// <summary>A GFCI receptacle at the start of the circuit protects the rest of it (kitchen counters, baths,
        /// laundry, garage). When it trips, everything past it goes dead until someone presses RESET.</summary>
        public bool Gfci;
        public bool GfciTripped;

        public bool TwoPole => Slot?.SecondPole != null;
        /// <summary>A multi-wire branch circuit: two hots on opposite legs sharing one neutral.</summary>
        public bool SharedNeutral => Use == CircuitUse.Shared;
        public string Room => Rooms.Count > 0 ? Rooms[0] : LightRooms.Count > 0 ? LightRooms[0] : null;
    }

    public sealed class Panel
    {
        public string BrandFamily;
        public int MainAmps;
        /// <summary>True when this panel is the service disconnect (bond neutral to ground here). False when an
        /// outdoor service disconnect feeds it (2026 NEC 230.70): it is then a feeder panel and must not be bonded.</summary>
        public bool IsServiceEquipment;
        /// <summary>The green main bonding screw that ties the neutral bar to the can. Ships installed.</summary>
        public bool BondingScrewInstalled = true;
        /// <summary>v1.9: a generator interlock kit on the dead front: a slide plate that lets the main or the generator
        /// breaker in the top spaces of one side be ON, never both (702.5), with a retainer holding the backfed breaker
        /// (408.36(D)).</summary>
        public bool InterlockInstalled;
        /// <summary>The side the interlock kit covers: 0 = left column (odd spaces), 1 = right (even spaces).</summary>
        public int InterlockSide;
        /// <summary>The side whose top two rows were left open (-1: none).</summary>
        public int OpenTopSide = -1;
        public readonly List<BreakerSlot> Slots = new List<BreakerSlot>();
        public readonly List<Terminal> NeutralBar = new List<Terminal>();
        public readonly List<Terminal> GroundBar = new List<Terminal>();
        /// <summary>The big lug where the incoming service or feeder neutral lands on the neutral bar.</summary>
        public readonly Terminal MainNeutralLug = new Terminal { Id = "NL", Kind = TerminalKind.NeutralBar, PreexistingConductors = 1, Torqued = true };
        /// <summary>The house's existing circuits (empty on the old fixed Level 1 panel).</summary>
        public readonly List<HouseCircuit> Circuits = new List<HouseCircuit>();

        public HouseCircuit CircuitOn(BreakerSlot s) => Circuits.FirstOrDefault(c => c.Slot == s.Primary);

        /// <summary>Which leg of the bus a space's stab is on: rows alternate, so a 2-pole breaker gets both legs.</summary>
        public static bool LegA(BreakerSlot s) => ((s.Index - 1) / 2) % 2 == 0;

        public IEnumerable<Terminal> AllTerminals =>
            Slots.Select(s => s.Lug).Concat(NeutralBar).Concat(GroundBar);

        public BreakerSlot SlotOf(Terminal lug) => Slots.FirstOrDefault(s => s.Lug == lug);

        /// <summary>The space directly below (same side, next row), or null at the bottom.</summary>
        public BreakerSlot SlotBelow(BreakerSlot s) => s.Index + 1 < Slots.Count ? Slots[s.Index + 1] : null;   // Index is 1-based

        public static void Pair(BreakerSlot top, BreakerSlot below, BreakerDef def)
        {
            top.Breaker = def; below.Breaker = def;
            top.SecondPole = below; below.PrimaryPole = top;
        }
    }

    public sealed class Load
    {
        public string Name;
        public int Watts;
        public double Amps(int volts = 120) => (double)Watts / volts;
        public bool Charger;      // an EV charger: draws whatever its current setting allows
        /// <summary>The 120 V part of a 120/240 V appliance (a dryer's drum motor, a range's clock and oven light): it runs
        /// from one hot to the neutral.</summary>
        public bool Is120;
    }

    /// <summary>One wiring job: an existing panel plus the new circuit the player adds.</summary>
    public sealed class Job
    {
        public string Title;
        public string Room;               // e.g. "Bedroom"
        public string WorkOrder = "";
        public bool RoomRequiresAfci;     // NEC 210.12: bedrooms, living areas, kitchens, etc.
        public bool RoomRequiresGfci;     // NEC 210.8(A): bathrooms, kitchens, garages, outdoors, etc.
        public CircuitKind Kind = CircuitKind.Branch120;
        public int Volts => Kind == CircuitKind.Branch120 ? 120 : 240;
        /// <summary>A 120/240 V appliance (dryer, range): two hots, a neutral for its 120 V parts, and a ground.</summary>
        public bool Split => Kind == CircuitKind.Dryer || Kind == CircuitKind.Range || Kind == CircuitKind.Surge || Kind == CircuitKind.GenInlet;
        /// <summary>The circuit needs a neutral: 120 V circuits and 120/240 V appliances.</summary>
        public bool NeedsNeutral => Kind == CircuitKind.Branch120 || Split;
        public int MinBreakerAmps;        // 210.11(C): kitchen counters, laundry and bathrooms need 20 A circuits
        /// <summary>Largest breaker the appliance or its receptacle allows (0 = no limit beyond the wire).</summary>
        public int ApplianceMaxBreaker;
        /// <summary>Where the appliance's limits come from, for the inspector's notes, e.g. "the dryer's 30 A receptacle".</summary>
        public string RatingNote = "";
        public bool ContinuousLoad;       // heat (424.4(B)), water heaters (422.13) and EV charging (625.42): size at 125%
        /// <summary>A/C condenser nameplate (440.4(B)): minimum circuit ampacity, and the largest breaker allowed.</summary>
        public double Mca;
        public int Mocp;
        /// <summary>Equipment sized from its nameplate's MCA and MOCP: an A/C condenser, or an air handler with heat strips.</summary>
        public bool Nameplate => Kind == CircuitKind.AirConditioner || Kind == CircuitKind.AirHandler;
        /// <summary>Where the equipment is: Garage, Utility room, Attic, Crawl space or Outside (v1.3).</summary>
        public string Location = "Garage";
        /// <summary>The A/C circuit ends at a fusible disconnect at the condenser that you fuse from the nameplate (v1.3).</summary>
        public bool AcFused;
        /// <summary>The fusible disconnect's size: 30 (takes 30 A class fuses) or 60 A (60 A class).</summary>
        public int AcDiscAmps = 30;
        /// <summary>The two fuses you put in it, in amps (0: the clip is empty).</summary>
        public readonly int[] AcFuses = new int[2];
        /// <summary>Why this fuse size can't go in the disconnect, or null if it fits its clips.</summary>
        public string WhyCantFuse(int amps) => !AcFused ? "This disconnect is non-fused." 
            : (AcDiscAmps <= 30 ? amps <= 30 : amps > 30 && amps <= 60) ? null
            : AcDiscAmps <= 30 ? $"A {amps} A fuse is a 60 A class fuse: it's too big for a 30 A disconnect's clips."
            : $"A {amps} A fuse is a 30 A class fuse: it's too short for a 60 A disconnect's clips.";
        public int Fee = 400;             // what the homeowner pays for the job
        public string Device = "light";   // what the circuit feeds: light, heater, charger, water heater, A/C condenser, dryer, range, dishwasher
        public string Scenario = "";
        // EV charger: a current-setting switch inside the unit (like the rotary switch on real wall chargers)
        public int ChargerSetting = 16;
        public int ChargerRequested;      // what the owner asked for, in amps
        public int ChargerMaxBreaker;     // the largest breaker in the charger's install instructions
        public static readonly int[] ChargerSettings = { 16, 24, 32, 40, 48 };
        // what's on the table for this job, and the answer key (for tests and hints)
        public readonly List<string> TableBreakers = new List<string>();
        public readonly List<string> TableCables = new List<string>();
        public string AnswerBreaker, AnswerCable;
        public Panel Panel;
        public Cable Cable;
        public string DirectoryLabel = "";
        public bool CableRun = true;      // the new cable has been pulled into the panel (the 3D game starts with it on the bench)
        public double RunMeters = 15;     // one-way length of the new circuit's run
        /// <summary>Cable cut off the box for this run: the run plus a few feet to make up the ends.</summary>
        public int CableFeet => (int)System.Math.Ceiling(RunMeters * 3.281) + 6;
        // ---- service calls (troubleshooting) ----
        public bool IsRepair;             // a troubleshooting call: no new circuit, find and fix what's wrong
        public string Complaint = "";     // what the owner says, in their words
        public Terminal FaultTerminal;    // the bad connection (for tests and the end-of-job report)
        public HouseCircuit FaultCircuit; // the circuit that shows the symptoms
        public string FaultFix = "";      // what the fix was, for the payday screen
        public string HouseId = "rancher";
        /// <summary>Who the house belongs to, for the work order ("the Okafors").</summary>
        public string Customer = "the Dawsons";
        public readonly List<List<Load>> DayPhases = new List<List<Load>>(); // cumulative loads through a simulated day
        // ---- device work (v0.4) ----
        /// <summary>The box you work in on a device job or a device service call (null on panel work).</summary>
        public DeviceBox Box;
        /// <summary>A device work order: swap or add a device in a box out in the house. No new circuit.</summary>
        public bool IsDeviceJob => Box != null && !IsRepair;
        // ---- rough-in (v0.5) ----
        /// <summary>The open framing you rough in: boxes, bored holes, cables and staples (null on other work).</summary>
        public RoughSite Rough;
        /// <summary>A rough-in work order: new work before the drywall, done when the rough inspection passes.</summary>
        public bool IsRoughJob => Rough != null && !IsRepair;

        public BreakerSlot NewBreakerSlot =>
            Panel.Slots.FirstOrDefault(s => !s.Preexisting && s.Breaker != null && s.PrimaryPole == null);

        /// <summary>The new breaker's terminals: one, or two on a 2-pole breaker.</summary>
        public List<Terminal> NewBreakerLugs
        {
            get
            {
                var s = NewBreakerSlot;
                if (s == null) return new List<Terminal>();
                return s.SecondPole == null ? new List<Terminal> { s.Lug } : new List<Terminal> { s.Lug, s.SecondPole.Lug };
            }
        }

        /// <summary>Why the breaker can't go in this space, or null if it can. Your own new breaker doesn't count as in
        /// the way, because it gets pulled first.</summary>
        public string WhyCantInstall(BreakerSlot slot, BreakerDef def)
        {
            if (slot.Preexisting) return "That space has an existing circuit. Pick an empty space.";
            if (def.TwoPole)
            {
                var below = Panel.SlotBelow(slot);
                if (below == null) return "A 2-pole breaker takes this space and the one below it. There is no space below this one.";
                if (below.Preexisting) return "A 2-pole breaker takes this space and the one below it, and the one below has an existing circuit.";
            }
            return null;
        }

        public void Land(Conductor c, Terminal t)
        {
            Unland(c);
            c.Capped = false;   // the wire nut comes off before it goes under a screw
            c.LandedOn = t;
            t.Landed.Add(c);
            t.Torqued = false;
            t.Snug = false;
            // a lever connector holds as soon as its lever snaps down; a wire nut is twisted back on with the new wire
            if (t.IsSplice) t.Snug = true;
        }

        public void Unland(Conductor c)
        {
            if (c.LandedOn == null) return;
            var t = c.LandedOn;
            t.Landed.Remove(c);
            t.Torqued = false;
            t.Snug = false;
            c.LandedOn = null;
            if (t.PushIn)
            {
                // pulled out of the back-stab hole: whatever was burned there is gone with it
                t.PushIn = false;
                t.LooseOhms = 0.8;
            }
            if (t.IsSplice)
            {
                t.Snug = t.Landed.Count > 0;
                if (t.Landed.Count == 0) Box?.Splices.Remove(t);   // an empty connector comes off and goes back in your pocket
            }
        }

        /// <summary>Installs the breaker. Returns false (and installs nothing) if it doesn't fit there.</summary>
        public bool InstallBreaker(BreakerSlot slot, BreakerDef def)
        {
            if (WhyCantInstall(slot, def) != null) return false;
            RemoveBreaker(slot);
            if (def.TwoPole)
            {
                var below = Panel.SlotBelow(slot);
                RemoveBreaker(below);
                Panel.Pair(slot, below, def);
            }
            else slot.Breaker = def;
            return true;
        }

        public void RemoveBreaker(BreakerSlot slot)
        {
            slot = slot.Primary;
            if (slot.Preexisting) return;
            foreach (var s in new[] { slot, slot.SecondPole })
            {
                if (s == null) continue;
                foreach (var c in s.Lug.Landed.ToList()) Unland(c);
                s.Breaker = null;
                s.Lug.Torqued = false;
                s.Lug.Snug = false;
                s.PrimaryPole = null;
            }
            slot.SecondPole = null;
        }

        public void ChangeCable(CableDef def)
        {
            if (Cable != null) foreach (var c in Cable.Conductors) Unland(c);
            Cable = Cable.Create(def, Volts == 240);
        }

        /// <summary>The hot that feeds a 120 V circuit: the black, unless the red of a 3-wire cable is the one on the
        /// breaker.</summary>
        public Conductor ActiveHot
        {
            get
            {
                if (Cable == null) return null;
                bool OnLug(Conductor c) => c?.LandedOn != null && c.LandedOn.Kind == TerminalKind.BreakerLug;
                return Kind == CircuitKind.Branch120 && Cable.Def.Wires >= 3 && OnLug(Cable.Hot2) && !OnLug(Cable.Hot) ? Cable.Hot2 : Cable.Hot;
            }
        }

        /// <summary>Conductors of a 3-wire cable that this circuit doesn't use: the red on a 120 V circuit, the white on a
        /// 240 V-only load. A spare stays unlanded with a wire nut on its end.</summary>
        public List<Conductor> SpareConductors()
        {
            var list = new List<Conductor>();
            if (Cable == null || Cable.Def.Wires < 3 || Split) return list;
            if (Kind == CircuitKind.Branch120) list.Add(ActiveHot == Cable.Hot ? Cable.Hot2 : Cable.Hot);
            else list.Add(Cable.Neutral);
            return list;
        }

        /// <summary>What this job's materials are worth at the supply house: the breaker, the cable cut for the run, the
        /// connector, wire nuts and tape. They come off your truck.</summary>
        public int MaterialCost
        {
            get
            {
                double cost = NewBreakerSlot?.Breaker.Price ?? 0;
                if (Cable != null)
                {
                    if (CableRun) cost += CableFeet * Cable.Def.PerFoot;
                    if (Cable.ConnectorInstalled) cost += Cable.ConnectorKind == CableKind.MC ? (Cable.ConnectorLarge ? 2.5 : 0.9) : (Cable.ConnectorLarge ? 1.5 : 0.4);
                    cost += 0.15 * Cable.Conductors.Count(c => c.Capped);
                    if (Cable.Conductors.Any(c => c.Reidentified)) cost += 0.25;
                }
                if (Box != null) cost += Box.MaterialCost;
                if (Rough != null) cost += Rough.MaterialCost;
                return (int)System.Math.Round(cost);
            }
        }
    }
}
