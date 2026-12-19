// Device work (v0.4): the box in the wall behind a receptacle or a switch, or the disconnect beside a water heater. Cables
// come into the box from the panel side and go on to the rest of the circuit (or to the light, or the appliance); their
// conductors land on a device's screws or meet in splices (twist-on wire nuts or lever connectors), with pigtails where a
// device needs one wire from a splice. The box splices into its house circuit in Grid (Electric.cs), so meters at the box
// read real voltages, and swapping line and load, or hot and neutral, does what it does in a real house.
// Plain C#, no UnityEngine, so it can be unit tested outside Unity.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    public enum DeviceKind { Receptacle, Gfci, AfciReceptacle, Switch, Dimmer, Disconnect, Transformer, TransferSwitch, MeterSocket, LoadCenter, SmokeAlarm, CeilingFan, LightFixture, FanBrace }

    /// <summary>Where the box sits on its circuit.</summary>
    public enum BoxPlace
    {
        /// <summary>The last outlet on the run: one cable, fed from the outlets before it.</summary>
        EndOfRun,
        /// <summary>Power comes in on one cable and goes on to the rest of the circuit on another.</summary>
        MidRun,
        /// <summary>The first outlet after the panel: a GFCI here protects everything past it from its LOAD terminals.</summary>
        GfciHead,
        /// <summary>A light switch: power in on one cable, the switched hot out to the light on the other.</summary>
        Switch,
        /// <summary>A 240 V disconnect beside an appliance: the circuit from the panel in, a whip out to the appliance.</summary>
        Disconnect,
        /// <summary>A doorbell transformer on a junction box (v0.8): 120 V in on its leads, 16 V out its screws to the chime.</summary>
        Doorbell,
        /// <summary>The meter socket outside (v1.0): the service drop's SEU in the top, the service conductors out the bottom.</summary>
        Service,
        /// <summary>A subpanel (v1.1): the feeder from the main panel on its main lugs, a branch cable for every circuit.</summary>
        Subpanel,
        /// <summary>A hardwired smoke alarm on a ceiling box (v1.10): 14/3 in from the last alarm and on to the next, the
        /// alarm's harness (black, white, red interconnect) spliced to them, the alarm twisted onto its mounting plate.</summary>
        SmokeAlarm,
        /// <summary>A ceiling light box in a bedroom (v1.11): the switch leg comes in (14/2, or 14/3 for two switches), the
        /// old light fixture comes down and a ceiling fan with a light kit goes up, on a fan-rated box.</summary>
        CeilingFan,
    }

    /// <summary>Where a cable in the box goes: back toward the panel, on to more outlets, up to the light, or to the appliance.</summary>
    public enum CableRole { Line, Load, Light, Whip, Lead, Bell, Gen, Gec, Branch }

    public sealed class DeviceDef
    {
        public string Id, Name, Short;
        public DeviceKind Kind;
        public int Amps = 15;
        public bool TamperResistant = true;
        /// <summary>Rectangular decorator face: it takes a Decora-style plate.</summary>
        public bool Decora;
        /// <summary>Arc-fault protection built in: an AFCI receptacle, or a dual-function (AFCI + GFCI) receptacle.</summary>
        public bool Afci;
        public double Price;
        /// <summary>The device's color: "" white, "iv" ivory, "la" light almond, "bk" black, "gy" gray.</summary>
        public string Color = "";
        /// <summary>A fusible disconnect: two cartridge fuses between its line and load lugs.</summary>
        public bool Fusible;
        /// <summary>Weather-resistant (WR on its face): for damp and wet locations, 406.9.</summary>
        public bool WeatherResistant;
        /// <summary>A transformer's secondary: volts out and its rating in volt-amps.</summary>
        public double SecVolts, VA;
        /// <summary>A load center's breaker spaces.</summary>
        public int Spaces;
        /// <summary>Never on the supply house's shelves (the old panel you're tearing out).</summary>
        public bool NotSold;
        /// <summary>A smoke alarm that's also a carbon monoxide alarm (v1.10).</summary>
        public bool Co;
        /// <summary>A ceiling fan's blade span, in inches (v1.11).</summary>
        public int Inches;
        /// <summary>Mounted on the wall or a box and wired in place (a disconnect, a doorbell transformer): its terminals
        /// are reached where it hangs, it never gets pulled out of a box on its wires.</summary>
        public bool WallMounted => Kind == DeviceKind.Disconnect || Kind == DeviceKind.Transformer || Kind == DeviceKind.TransferSwitch || Kind == DeviceKind.MeterSocket || Kind == DeviceKind.LoadCenter || Kind == DeviceKind.SmokeAlarm || HangsFromBox;
        /// <summary>Hangs from a ceiling box on its own leads: a ceiling fan or a light fixture (v1.11), or a fan brace (it
        /// replaces the box).</summary>
        public bool HangsFromBox => Kind == DeviceKind.CeilingFan || Kind == DeviceKind.LightFixture || Kind == DeviceKind.FanBrace;
        /// <summary>Box lugs torqued to a label value, one conductor each, a ground bar, a cover (a disconnect, a transfer switch).</summary>
        public bool HasLugs => Kind == DeviceKind.Disconnect || Kind == DeviceKind.TransferSwitch || Kind == DeviceKind.MeterSocket || Kind == DeviceKind.LoadCenter;
        /// <summary>Comes in the customer's colors (receptacles, switches, dimmers).</summary>
        public bool Colorable => !WallMounted;

        public bool IsReceptacle => Kind == DeviceKind.Receptacle || Kind == DeviceKind.Gfci || Kind == DeviceKind.AfciReceptacle;
        public bool IsSwitch => Kind == DeviceKind.Switch || Kind == DeviceKind.Dimmer;
        /// <summary>GFCI and AFCI receptacles have LINE and LOAD terminals, TEST and RESET buttons, and protect what's on LOAD.</summary>
        public bool Protective => Kind == DeviceKind.Gfci || Kind == DeviceKind.AfciReceptacle;
        /// <summary>The plate it needs: "duplex", "decora", or "cover" (a disconnect closes its own cover).</summary>
        public string PlateStyle => WallMounted ? "cover" : Decora ? "decora" : "duplex";
    }

    public static class Devices
    {
        /// <summary>Supply house prices, Dec 2026 (guesses, priced like mainstream contractor lines). Brands are made up.</summary>
        public static readonly List<DeviceDef> All = new List<DeviceDef>
        {
            D("rec15tr", "15 A tamper-resistant duplex receptacle", "15 A TR duplex", DeviceKind.Receptacle, 15, true, false, 1.85),
            D("rec15trd", "15 A tamper-resistant decorator receptacle", "15 A TR decorator", DeviceKind.Receptacle, 15, true, true, 2.60),
            D("rec20tr", "20 A tamper-resistant duplex receptacle", "20 A TR duplex", DeviceKind.Receptacle, 20, true, false, 3.90),
            D("rec15", "15 A duplex receptacle (not tamper-resistant)", "15 A duplex (non-TR)", DeviceKind.Receptacle, 15, false, false, 0.95),
            D("rec15d", "15 A decorator receptacle (not tamper-resistant)", "15 A decorator (non-TR)", DeviceKind.Receptacle, 15, false, true, 1.95),
            D("gfci15", "15 A tamper-resistant GFCI receptacle (self-test)", "15 A GFCI", DeviceKind.Gfci, 15, true, true, 19.80),
            D("gfci20", "20 A tamper-resistant GFCI receptacle (self-test)", "20 A GFCI", DeviceKind.Gfci, 20, true, true, 23.90),
            D("afci15", "15 A tamper-resistant AFCI receptacle (outlet branch circuit type)", "15 A AFCI receptacle", DeviceKind.AfciReceptacle, 15, true, true, 38.50, afci: true),
            D("dfr20", "20 A tamper-resistant dual-function receptacle (AFCI + GFCI)", "20 A dual-function", DeviceKind.Gfci, 20, true, true, 46.00, afci: true),
            D("rocker", "15 A single-pole rocker switch (decorator)", "Rocker switch", DeviceKind.Switch, 15, true, true, 3.20),
            D("dimmer", "Single-pole LED dimmer (decorator, 150 W LED / 600 W incandescent)", "LED dimmer", DeviceKind.Dimmer, 5, true, true, 21.90),
            D("disc30", "30 A 240 V non-fused disconnect (general duty, lockable)", "30 A disconnect", DeviceKind.Disconnect, 30, true, false, 64.00),
            // v0.7: outdoor rated (NEMA 3R) disconnects for A/C condensers and the like, and fusible ones
            D("disc60", "60 A 240 V non-fused disconnect (NEMA 3R, outdoor)", "60 A non-fused disconnect", DeviceKind.Disconnect, 60, true, false, 39.00),
            D("disc30f", "30 A 240 V fusible disconnect (NEMA 3R, takes two 30 A class cartridge fuses)", "30 A fusible disconnect", DeviceKind.Disconnect, 30, true, false, 58.00, fusible: true),
            D("disc60f", "60 A 240 V fusible disconnect (NEMA 3R, takes two 60 A class cartridge fuses)", "60 A fusible disconnect", DeviceKind.Disconnect, 60, true, false, 79.00, fusible: true),
            // v0.7: weather-resistant receptacles for outdoors (WR + TR)
            D("gfci15wr", "15 A weather-resistant, tamper-resistant GFCI receptacle (self-test)", "15 A WR GFCI", DeviceKind.Gfci, 15, true, true, 24.50, wr: true),
            D("gfci20wr", "20 A weather-resistant, tamper-resistant GFCI receptacle (self-test)", "20 A WR GFCI", DeviceKind.Gfci, 20, true, true, 27.90, wr: true),
            D("rec15wr", "15 A weather-resistant, tamper-resistant duplex receptacle", "15 A WR duplex", DeviceKind.Receptacle, 15, true, false, 4.10, wr: true),
            D("rec20wr", "20 A weather-resistant, tamper-resistant duplex receptacle", "20 A WR duplex", DeviceKind.Receptacle, 20, true, false, 6.30, wr: true),
            // v0.8: doorbell transformers (Class 2, they mount through a junction box knockout), and the 24 V furnace kind
            T("bell16-10", "Doorbell transformer, 16 V 10 VA (Class 2, mounts on a junction box)", "16 V 10 VA doorbell transformer", 16, 10, 14.50),
            T("bell16-30", "Doorbell transformer, 16 V 30 VA (Class 2, for video doorbells)", "16 V 30 VA doorbell transformer", 16, 30, 22.90),
            // v0.9: automatic transfer switches for standby generators (outdoor, non-service rated, solid neutral)
            D("ats50", "50 A automatic transfer switch (NEMA 3R, 2-pole, solid neutral, non-service rated)", "50 A transfer switch", DeviceKind.TransferSwitch, 50, true, false, 389.00),
            D("ats100", "100 A automatic transfer switch (NEMA 3R, 2-pole, solid neutral, non-service rated)", "100 A transfer switch", DeviceKind.TransferSwitch, 100, true, false, 529.00),
            // v1.0: the meter socket (ringless, 4 jaws, lugs listed for aluminum)
            D("meter200", "200 A ringless meter socket (overhead feed, 4 jaw, lugs AL9CU, NEMA 3R)", "200 A meter socket", DeviceKind.MeterSocket, 200, true, false, 89.00),
            D("meter100", "100 A meter socket (overhead feed, 4 jaw, lugs AL9CU, NEMA 3R)", "100 A meter socket", DeviceKind.MeterSocket, 100, true, false, 58.00),
            // v1.1: main-lug load centers for subpanels, and the obsolete one they replace
            new DeviceDef { Id = "lc100", Name = "Sparkz 100 A 8-space main-lug load center (indoor, with a ground bar kit)", Short = "100 A 8-space load center", Kind = DeviceKind.LoadCenter, Amps = 100, Spaces = 8, Price = 64.00 },
            new DeviceDef { Id = "lc125", Name = "Sparkz 125 A 12-space main-lug load center (indoor, with a ground bar kit)", Short = "125 A 12-space load center", Kind = DeviceKind.LoadCenter, Amps = 125, Spaces = 12, Price = 92.00 },
            new DeviceDef { Id = "lcold", Name = "Arcwell 60 A panel (obsolete)", Short = "Arcwell panel", Kind = DeviceKind.LoadCenter, Amps = 60, Spaces = 8, NotSold = true },
            T("xfmr24-40", "Control transformer, 24 V 40 VA (Class 2, for furnaces and thermostats)", "24 V 40 VA control transformer", 24, 40, 19.50),
            // v1.10: hardwired smoke alarms (made-up brand Sentrel), each with its own plug-in harness, and the old kind they replace
            new DeviceDef { Id = "smoke-pe", Name = "Sentrel hardwired photoelectric smoke alarm (120 V, 10-year sealed battery, interconnectable, with harness)", Short = "Sentrel smoke alarm", Kind = DeviceKind.SmokeAlarm, Amps = 1, Price = 34.00 },
            new DeviceDef { Id = "smoke-co", Name = "Sentrel hardwired combination smoke and CO alarm (120 V, 10-year sealed battery, interconnectable, with harness)", Short = "Sentrel smoke + CO alarm", Kind = DeviceKind.SmokeAlarm, Amps = 1, Price = 56.00, Co = true },
            new DeviceDef { Id = "smoke-old", Name = "Old ionization smoke alarm (2009, 9 V backup)", Short = "old smoke alarm", Kind = DeviceKind.SmokeAlarm, Amps = 1, NotSold = true },
            // v1.11: ceiling fans with LED light kits (made-up brand Galewood), the fan-rated brace they need, and the old fixture
            new DeviceDef { Id = "fan44", Name = "Galewood 44 in ceiling fan with LED light kit (3-speed, black fan lead, blue light lead, fan-rated mounting bracket)", Short = "Galewood 44 in fan", Kind = DeviceKind.CeilingFan, Amps = 1, Inches = 44, Price = 119.00 },
            new DeviceDef { Id = "fan52", Name = "Galewood 52 in ceiling fan with LED light kit (3-speed, black fan lead, blue light lead, fan-rated mounting bracket)", Short = "Galewood 52 in fan", Kind = DeviceKind.CeilingFan, Amps = 1, Inches = 52, Price = 149.00 },
            new DeviceDef { Id = "fanbrace", Name = "Old-work fan brace with a fan-rated box (expands between the joists through the hole, listed for fans up to 70 lb)", Short = "Fan brace and box", Kind = DeviceKind.FanBrace, Amps = 1, Price = 24.00 },
            new DeviceDef { Id = "fixture-old", Name = "Old flush-mount ceiling light (glass dome)", Short = "old ceiling light", Kind = DeviceKind.LightFixture, Amps = 1, NotSold = true },
        };

        static DeviceDef T(string id, string name, string shortName, double volts, double va, double price) =>
            new DeviceDef { Id = id, Name = name, Short = shortName, Kind = DeviceKind.Transformer, Amps = 1, Price = price, SecVolts = volts, VA = va };

        static DeviceDef D(string id, string name, string shortName, DeviceKind kind, int amps, bool tr, bool decora, double price, bool afci = false, bool fusible = false, bool wr = false) =>
            new DeviceDef { Id = id, Name = name, Short = shortName, Kind = kind, Amps = amps, TamperResistant = tr, Decora = decora, Price = price, Afci = afci, Fusible = fusible, WeatherResistant = wr };

        /// <summary>Dual-element time-delay cartridge fuses (made-up brand Ampguard), sold in pairs. A 30 A class fuse
        /// (up to 30 A) fits a 30 A fusible disconnect's clips; 35 to 60 A fits a 60 A one.</summary>
        public static readonly int[] FuseSizes = { 15, 20, 25, 30, 35, 40, 45, 50, 60 };
        public static string FuseId(int amps) => "fuse" + amps;
        public static int FuseAmps(string id) => id != null && id.StartsWith("fuse") && int.TryParse(id.Substring(4), out int a) && FuseSizes.Contains(a) ? a : 0;
        public static bool IsFuse(string id) => FuseAmps(id) > 0;
        /// <summary>Does a fuse of this size fit this disconnect's clips?</summary>
        public static bool FuseFits(DeviceDef disc, int amps) => disc != null && disc.Fusible && (disc.Amps <= 30 ? amps <= 30 : amps > 30 && amps <= 60);

        /// <summary>Device and plate colors. White is the plain id; the others add "~" and a code (rec15tr~iv is an ivory one).</summary>
        public static readonly (string code, string name)[] Colors = { ("", "white"), ("iv", "ivory"), ("la", "light almond"), ("bk", "black"), ("gy", "gray") };
        public static string ColorName(string code) => Colors.FirstOrDefault(c => c.code == (code ?? "")).name ?? "white";
        static bool IsColor(string code) => Colors.Any(c => c.code == code);
        public static string BaseOf(string id) { int i = id?.IndexOf('~') ?? -1; return i < 0 ? id : id.Substring(0, i); }
        public static string ColorOf(string id) { int i = id?.IndexOf('~') ?? -1; return i < 0 ? "" : id.Substring(i + 1); }
        public static string Colored(string baseId, string code) => string.IsNullOrEmpty(code) ? baseId : baseId + "~" + code;

        static readonly Dictionary<string, DeviceDef> variants = new Dictionary<string, DeviceDef>();

        public static DeviceDef Get(string id)
        {
            if (id == null) return null;
            var b = All.FirstOrDefault(d => d.Id == BaseOf(id));
            string c = ColorOf(id);
            if (b == null || c == "") return b;
            if (!b.Colorable || !IsColor(c)) return null;
            lock (variants)
            {
                if (variants.TryGetValue(id, out var v)) return v;
                string cn = ColorName(c);
                v = new DeviceDef
                {
                    Id = id, Name = b.Name + ", " + cn, Short = b.Short + " (" + cn + ")", Kind = b.Kind, Amps = b.Amps, TamperResistant = b.TamperResistant,
                    Decora = b.Decora, Afci = b.Afci, Price = b.Price, Color = c, WeatherResistant = b.WeatherResistant,
                };
                variants[id] = v;
                return v;
            }
        }
        public static bool IsDevice(string id) => Get(id) != null;

        /// <summary>Wall plates: one for a duplex receptacle, one for anything decorator style (GFCI, AFCI, rocker, dimmer).</summary>
        public static readonly (string id, string name, string style, double price)[] Plates =
        {
            ("plate-duplex", "Duplex receptacle wall plate", "duplex", 0.65),
            ("plate-decora", "Decorator wall plate", "decora", 0.65),
            // v0.7: outdoor covers. An in-use ("bubble") cover stays weatherproof with a cord plugged in, and 406.9(B)(1)
            // wants one on every 15 and 20 A receptacle in a wet location; a flat flip-lid cover is only for damp ones.
            ("cover-inuse", "Extra-duty in-use weatherproof cover (bubble cover)", "outdoor", 11.50),
            ("cover-flat", "Weatherproof flip-lid cover (flat, damp locations)", "outdoor", 4.20),
        };
        public static bool IsOutdoorCover(string id) => BaseOf(id) == "cover-inuse" || BaseOf(id) == "cover-flat";
        public static string PlateFor(string style) => style == "decora" ? "plate-decora" : style == "duplex" ? "plate-duplex" : null;
        public static bool IsPlate(string id) => Plates.Any(p => p.id == BaseOf(id)) && IsColor(ColorOf(id)) && !(IsOutdoorCover(id) && ColorOf(id) != "");
        public static string PlateStyleOf(string id) => Plates.FirstOrDefault(p => p.id == BaseOf(id)).style;
    }

    /// <summary>A device in the box: the old one you found there, or the new one you're putting in.</summary>
    public sealed class BoxDevice
    {
        public DeviceDef Def;
        public string Tag;                 // "o" (old) or "n" (new): prefixes its terminal ids
        public readonly List<Terminal> Terminals = new List<Terminal>();
        /// <summary>Pushed into the box and screwed to it. False: pulled out on its wires, in front of the box.</summary>
        public bool InBox;
        /// <summary>A switch, dimmer or disconnect handle is ON.</summary>
        public bool On = true;
        /// <summary>A dimmer's slider, 0.1 to 1.</summary>
        public double Level = 1;
        /// <summary>A GFCI or AFCI receptacle has tripped. New ones ship tripped: they reset once LINE has power.</summary>
        public bool Tripped;
        /// <summary>A worn-out GFCI whose TEST button no longer trips it.</summary>
        public bool WornOut;
        /// <summary>A fusible disconnect's two fuses, in amps (0: the clip is empty).</summary>
        public readonly int[] Fuses = new int[2];
        /// <summary>A doorbell transformer's 120 V leads (black, white, green), spliced to the circuit in the box.</summary>
        public BoxCable Leads;
        /// <summary>A transfer switch is on the generator side (set by the solver from what it sees).</summary>
        public bool OnGen;
        /// <summary>A load center: the breaker in each space (index 0 is space 1). A 2-pole breaker's id is in its upper
        /// space and "=" marks the space below it on the same side.</summary>
        public string[] Brk = new string[0];
        /// <summary>A load center's bonding screw (or strap) ties the neutral bar to the can. Right in service equipment,
        /// wrong in a subpanel.</summary>
        public bool Bonded;
        /// <summary>Its screws' wires and its leads that are spliced to something.</summary>
        public IEnumerable<Conductor> AllWires => Wires.Concat(Leads != null ? Leads.Wires.Where(w => w.LandedOn != null) : Enumerable.Empty<Conductor>());

        public bool Old => Tag == "o";
        public Terminal T(string code) => Terminals.FirstOrDefault(t => t.Id == Tag + "." + code);
        public static string Code(Terminal t) => t.Id.Substring(t.Id.IndexOf('.') + 1);
        public IEnumerable<Conductor> Wires => Terminals.SelectMany(t => t.Landed);

        public string Name => (Old ? "old " : "new ") + Def.Short;

        public static BoxDevice Create(DeviceDef def, string tag)
        {
            var d = new BoxDevice { Def = def, Tag = tag, Tripped = def.Protective };
            if (def.Kind == DeviceKind.LoadCenter) { d.Brk = new string[def.Spaces]; d.Bonded = true; d.On = false; }
            string who = (tag == "o" ? "old " : "new ") + Noun(def) + "'s ";
            void Add(string code, TerminalKind kind, string label, int ports = 1) =>
                d.Terminals.Add(new Terminal { Id = tag + "." + code, Kind = kind, Label = who + label, Ports = ports });
            switch (def.Kind)
            {
                case DeviceKind.Receptacle:
                    Add("B1", TerminalKind.DeviceHot, "top brass screw");
                    Add("B2", TerminalKind.DeviceHot, "bottom brass screw");
                    Add("S1", TerminalKind.DeviceNeutral, "top silver screw");
                    Add("S2", TerminalKind.DeviceNeutral, "bottom silver screw");
                    Add("G", TerminalKind.DeviceGround, "green ground screw");
                    break;
                case DeviceKind.Gfci:
                case DeviceKind.AfciReceptacle:
                    Add("LH", TerminalKind.DeviceHot, "LINE brass screw");
                    Add("LN", TerminalKind.DeviceNeutral, "LINE silver screw");
                    Add("OH", TerminalKind.DeviceHot, "LOAD brass screw");
                    Add("ON", TerminalKind.DeviceNeutral, "LOAD silver screw");
                    Add("G", TerminalKind.DeviceGround, "green ground screw");
                    break;
                case DeviceKind.Switch:
                case DeviceKind.Dimmer:
                    Add("T1", TerminalKind.DeviceHot, "top brass screw");
                    Add("T2", TerminalKind.DeviceHot, "bottom brass screw");
                    Add("G", TerminalKind.DeviceGround, "green ground screw");
                    break;
                case DeviceKind.Disconnect:
                    Add("L1", TerminalKind.DeviceHot, "LINE lug L1");
                    Add("L2", TerminalKind.DeviceHot, "LINE lug L2");
                    Add("T1", TerminalKind.DeviceHot, "LOAD lug T1");
                    Add("T2", TerminalKind.DeviceHot, "LOAD lug T2");
                    Add("GB", TerminalKind.DeviceGround, "ground bar", 3);
                    break;
                case DeviceKind.LoadCenter:
                    Add("L1", TerminalKind.DeviceHot, "main lug L1");
                    Add("L2", TerminalKind.DeviceHot, "main lug L2");
                    Add("NL", TerminalKind.DeviceNeutral, "neutral lug");
                    Add("NB", TerminalKind.DeviceNeutral, "neutral bar", 16);
                    Add("GB", TerminalKind.DeviceGround, "ground bar", 16);
                    for (int sp = 1; sp <= def.Spaces; sp++) Add("B" + sp, TerminalKind.DeviceHot, "breaker in space " + sp);
                    break;
                case DeviceKind.MeterSocket:
                    Add("L1", TerminalKind.DeviceHot, "LINE lug L1 (top)");
                    Add("L2", TerminalKind.DeviceHot, "LINE lug L2 (top)");
                    Add("T1", TerminalKind.DeviceHot, "LOAD lug T1 (bottom)");
                    Add("T2", TerminalKind.DeviceHot, "LOAD lug T2 (bottom)");
                    Add("NB", TerminalKind.DeviceNeutral, "neutral lug block", 3);
                    break;
                case DeviceKind.TransferSwitch:
                    Add("N1", TerminalKind.DeviceHot, "UTILITY lug N1");
                    Add("N2", TerminalKind.DeviceHot, "UTILITY lug N2");
                    Add("E1", TerminalKind.DeviceHot, "GENERATOR lug E1");
                    Add("E2", TerminalKind.DeviceHot, "GENERATOR lug E2");
                    Add("T1", TerminalKind.DeviceHot, "LOAD lug T1");
                    Add("T2", TerminalKind.DeviceHot, "LOAD lug T2");
                    Add("NB", TerminalKind.DeviceNeutral, "neutral bar", 3);
                    Add("GB", TerminalKind.DeviceGround, "ground bar", 3);
                    break;
                case DeviceKind.SmokeAlarm:
                    d.Leads = BoxSetups.AlarmLeads("l" + tag);
                    break;
                case DeviceKind.CeilingFan:
                    d.Leads = BoxSetups.FanLeads("l" + tag);
                    break;
                case DeviceKind.LightFixture:
                    d.Leads = BoxSetups.Leads("l" + tag);
                    break;
                case DeviceKind.Transformer:
                    Add("S1", TerminalKind.LowVolt, "low-voltage screw 1");
                    Add("S2", TerminalKind.LowVolt, "low-voltage screw 2");
                    d.Leads = BoxSetups.Leads("l" + tag);
                    break;
            }
            return d;
        }

        public static string Noun(DeviceDef def) => def.Kind switch
        {
            DeviceKind.Gfci => "GFCI",
            DeviceKind.AfciReceptacle => "AFCI receptacle",
            DeviceKind.Switch => "switch",
            DeviceKind.Dimmer => "dimmer",
            DeviceKind.Disconnect => "disconnect",
            DeviceKind.Transformer => "transformer",
            DeviceKind.SmokeAlarm => "smoke alarm",
            DeviceKind.CeilingFan => "ceiling fan",
            DeviceKind.LightFixture => "light fixture",
            DeviceKind.FanBrace => "fan brace",
            DeviceKind.TransferSwitch => "transfer switch",
            DeviceKind.MeterSocket => "meter socket",
            DeviceKind.LoadCenter => "panel",
            _ => "receptacle",
        };
    }

    /// <summary>A cable coming into the box: black (and red), white, and the ground.</summary>
    public sealed class BoxCable
    {
        public string Id;                  // "a", "b": the order they come into the box (not which one is which)
        public CableRole Role;
        public int Awg = 14;
        public bool Whip;                  // a flexible conduit whip with THHN (black, red, green) instead of NM cable
        public double Meters = 4;          // how far away its far end is
        public readonly List<Conductor> Wires = new List<Conductor>();
        /// <summary>A subpanel's branch circuit: what it's called on the directory and what runs on it.</summary>
        public string Label;
        public readonly List<CircuitLoad> Loads = new List<CircuitLoad>();
        /// <summary>Aluminum service-entrance cable (SER or SEU).</summary>
        public bool Aluminum;
        /// <summary>A 240 V-only branch in a 2-wire cable: black and white are both hots.</summary>
        public bool TwoHots => Wire("H2") != null && Wire("N") == null;

        public Conductor Wire(string which) => Wires.FirstOrDefault(w => DeviceBox.Which(w) == which);
        public string What => Aluminum ? (Wire("G") != null && Wire("N") != null ? $"{Awg} AWG aluminum SER cable" : $"{Awg} AWG aluminum SEU cable") : Whip ? $"{Awg} AWG THHN in a flex whip" : Role == CableRole.Bell ? "18/2 bell wire" : $"{Awg}/{(Wires.Count >= 4 ? 3 : 2)} NM cable";
    }

    /// <summary>The box you work in, what's in it, and how far along the job is.</summary>
    public sealed class DeviceBox
    {
        public string Room;                // e.g. "Kid's bedroom" or "Garage"
        public int Index;                  // which outlet (or switch) of its kind in the room
        public int Circuit;                // index into Panel.Circuits
        public BoxPlace Place;
        public DeviceKind Want;            // what the work order asks for
        public readonly List<BoxCable> Cables = new List<BoxCable>();
        public readonly List<Conductor> Pigtails = new List<Conductor>();   // both ends of every pigtail
        public readonly List<Terminal> Splices = new List<Terminal>();
        public BoxDevice Old, New;
        /// <summary>The plate (or the junction box's blank cover, or the disconnect's cover) is on.</summary>
        public bool PlateOn = true;
        /// <summary>The style of the plate you took off: you can put it back on a device that takes the same style.</summary>
        public string OldPlate = "duplex";
        /// <summary>The color of the plate you took off ("" white, "iv" ivory...).</summary>
        public string OldPlateColor = "iv";
        /// <summary>What the customer asked for: a device and plate color (null: they don't mind), and for a receptacle
        /// swap, decorator (true) or a standard duplex (false), null: up to you.</summary>
        public string WantColor;
        /// <summary>Where the job is: null (a wall box in a room), "wh" (the garage water heater), "ac" (the A/C condenser
        /// outside), "outdoor" (a receptacle on the outside wall).</summary>
        public string Site;
        /// <summary>Outside: damp or wet location rules (406.9). Wet: out in the weather, no roof over it.</summary>
        public bool Outdoor, Wet;
        /// <summary>The condenser's nameplate: minimum circuit ampacity and maximum overcurrent protection (fuse or breaker).</summary>
        public double UnitMca;
        public int UnitMocp;
        /// <summary>The work order asks for a fusible disconnect.</summary>
        public bool WantFused;
        /// <summary>What the disconnect feeds, for messages: "water heater" or "condenser".</summary>
        public string Appliance => Site == "ac" ? "condenser" : Site == "gen" ? "essential-loads panel" : "water heater";
        /// <summary>Standby generator jobs: its size, the breaker on its output, and its switch in AUTO (it starts when the
        /// transfer switch loses the utility).</summary>
        public double GenKw;
        public int GenBreaker;
        public bool GenAuto = true;
        public BoxCable GenCable => Cables.FirstOrDefault(c => c.Role == CableRole.Gen);
        /// <summary>Service jobs: which of the drop's three conductors are tapped to the SEU at the weatherhead ("H", "H2",
        /// "N"), whether the meter is in its jaws, and the old socket's burned jaw.</summary>
        public readonly HashSet<string> DropTapped = new HashSet<string>();
        public bool MeterIn = true;
        public int TapsMade;
        /// <summary>Subpanel jobs: the circuit directory is filled out; the new feeder you pulled (stock id and feet), if the
        /// old one had to go.</summary>
        public bool DirectoryDone;
        public string FeederId;
        public int FeederFeet;
        public IEnumerable<BoxCable> Branches => Cables.Where(c => c.Role == CableRole.Branch);
        public BoxCable GecCable => Cables.FirstOrDefault(c => c.Role == CableRole.Gec);
        public bool? WantDecora;
        /// <summary>Smoke alarm jobs: how many alarms are on the interconnect (this one included), the work order wants a
        /// combination smoke and CO alarm, and you're holding the alarm's TEST button.</summary>
        public int Alarms;
        public bool WantCo, SmokeTestHeld;
        /// <summary>Ceiling fan jobs: the box is on a fan-rated brace (the old one was a light-duty pancake box), and the
        /// switch leg is 14/3 (two switches by the door: black for the fan, red for its light).</summary>
        public bool FanRated, TwoSwitches;
        /// <summary>Doorbell jobs: the customer put in a video doorbell (it needs 16 V at 30 VA), and you're pressing the button right now.</summary>
        public bool VideoDoorbell, BellPressed;
        /// <summary>A junction box with a blank cover: a disconnect's old J-box or a doorbell transformer's box.</summary>
        public bool JBoxSite => Place == BoxPlace.Disconnect || Place == BoxPlace.Doorbell || Place == BoxPlace.Service || Place == BoxPlace.Subpanel || Place == BoxPlace.SmokeAlarm || Place == BoxPlace.CeilingFan;
        /// <summary>A box in the ceiling that something hangs from on its leads (a smoke alarm, a light, a fan).</summary>
        public bool CeilingSite => Place == BoxPlace.SmokeAlarm || Place == BoxPlace.CeilingFan;
        /// <summary>Low-voltage parts outside the box: a transformer's screws, the bell wire. Reached with the cover on.</summary>
        public bool OutsideBox(Terminal t) => t != null && t.Kind == TerminalKind.LowVolt;
        public bool OutsideBox(Conductor w) => CableOf(w)?.Role == CableRole.Bell;
        /// <summary>The color of the plate on the box now.</summary>
        public string PlateColor => NewPlateId != null ? PanelGame.Core.Devices.ColorOf(NewPlateId) : OldPlateColor;
        /// <summary>A plate from the truck went on (a different style than the old one).</summary>
        public string NewPlateId;
        /// <summary>The fixture a switch box controls, in watts.</summary>
        public double LightWatts = 100;
        /// <summary>Everything past this box has to be GFCI protected (a bathroom's or garage's receptacles).</summary>
        public bool ProtectDownstream;
        int spliceSeq, pigtailSeq;

        public static string Which(Conductor w) => w.Id.Substring(w.Id.IndexOf('.') + 1);
        public static string CableId(Conductor w) => w.Id.Substring(0, w.Id.IndexOf('.'));

        public IEnumerable<Conductor> CableWires => Cables.SelectMany(c => c.Wires);
        public IEnumerable<Conductor> Wires => CableWires.Concat(Pigtails).Concat(Devices.Where(d => d.Leads != null).SelectMany(d => d.Leads.Wires));
        public IEnumerable<BoxDevice> Devices => new[] { Old, New }.Where(d => d != null);
        public IEnumerable<Terminal> Terminals => Devices.SelectMany(d => d.Terminals).Concat(Splices);
        public BoxCable Line => Cables.FirstOrDefault(c => c.Role == CableRole.Line);
        public BoxCable Load => Cables.FirstOrDefault(c => c.Role == CableRole.Load || c.Role == CableRole.Whip);
        public BoxCable LightCable => Cables.FirstOrDefault(c => c.Role == CableRole.Light);
        public BoxCable CableOf(Conductor w) => Cables.Concat(Devices.Where(d => d.Leads != null).Select(d => d.Leads)).FirstOrDefault(c => c.Wires.Contains(w));
        public bool IsWire(Conductor c) => Wires.Contains(c);
        public bool Has(Terminal t) => Terminals.Contains(t);
        /// <summary>The device that's in the box (or going in): the new one once it's here, else the old one.</summary>
        public BoxDevice Current => New ?? Old;
        /// <summary>The line from the panel ends in this box and the rest of the circuit is fed through it. Otherwise the box
        /// hangs off the end of the circuit, after its other outlets and lights.</summary>
        public bool Through => Place == BoxPlace.Subpanel || (Place == BoxPlace.MidRun || Place == BoxPlace.GfciHead || Place == BoxPlace.Disconnect) && Load != null;
        public bool Is240 => Place == BoxPlace.Disconnect;
        public BoxDevice DeviceOf(Terminal t) => Devices.FirstOrDefault(d => d.Terminals.Contains(t));

        /// <summary>A new splice with these wires in it: a lever connector (3 ports) or a wire nut (up to 4 wires).</summary>
        public Terminal Splice(Job job, bool lever, params Conductor[] wires)
        {
            spliceSeq++;
            var t = new Terminal { Id = "sp" + spliceSeq, Kind = TerminalKind.Splice, Lever = lever, Ports = lever ? 3 : 4, Label = lever ? "lever connector" : "wire nut" };
            Splices.Add(t);
            foreach (var w in wires) job.Land(w, t);
            t.Snug = true;
            return t;
        }

        /// <summary>A short piece of wire with two ends: one goes in a splice, the other on a device screw.</summary>
        public (Conductor a, Conductor b) AddPigtail(string color, int awg = 0)
        {
            pigtailSeq++;
            var role = color == "white" ? ConductorRole.Neutral : color == "bare" || color == "green" ? ConductorRole.Ground : ConductorRole.Hot;
            var a = new Conductor { Id = "p" + pigtailSeq + ".A", Color = color, Role = role };
            var b = new Conductor { Id = "p" + pigtailSeq + ".B", Color = color, Role = role };
            a.Mate = b; b.Mate = a;
            Pigtails.Add(a); Pigtails.Add(b);
            return (a, b);
        }

        /// <summary>Throws away a pigtail whose two ends are both free.</summary>
        public bool TossPigtail(Conductor end)
        {
            if (end?.Mate == null || end.LandedOn != null || end.Mate.LandedOn != null) return false;
            Pigtails.Remove(end); Pigtails.Remove(end.Mate);
            return true;
        }

        /// <summary>Wire size of a box conductor: its cable's, or the smallest number (biggest wire) in the box for a pigtail.</summary>
        public int AwgOf(Conductor w)
        {
            var c = CableOf(w);
            if (c != null) return c.Awg;
            return Cables.Count > 0 ? Cables.Min(x => x.Awg) : 14;   // pigtails are cut from the same size wire
        }

        /// <summary>Why you can't get at the wires in the box (the plate or cover is on), or null if you can.</summary>
        public string WhyCantReach() =>
            !PlateOn ? null
            : Place == BoxPlace.Service ? "Take the meter socket's cover off first (empty hand on it)."
            : Place == BoxPlace.Subpanel ? "Take the panel's cover off first (a screwdriver on it)."
            : Place == BoxPlace.SmokeAlarm ? "Twist the smoke alarm off its mounting plate first (empty hand on it)."
            : Place == BoxPlace.CeilingFan ? (Current?.Def.Kind == DeviceKind.CeilingFan ? "Lower the fan's canopy first (empty hand on the fan)." : "Take the light's dome off and drop the fixture first (empty hand on it).")
            : !JBoxSite ? "Take the plate off first (a screwdriver on its screw)."
            : New == null || Place == BoxPlace.Doorbell ? "Take the junction box's cover off first (a screwdriver on its screws)." : "Open the disconnect's cover first.";

        /// <summary>Why this wire can't go on that terminal, or null if it can.</summary>
        public string WhyCantLand(Conductor w, Terminal t)
        {
            var reach = WhyCantReach();
            if (reach != null && !(OutsideBox(t) && OutsideBox(w))) return reach;
            if (t.IsSplice && t.Landed.Count >= t.Ports && !t.Landed.Contains(w))
                return t.Lever ? "That lever connector is full: it has 3 ports. Use another one." : "That wire nut can't take another wire.";
            var d = DeviceOf(t);
            if (d != null && d.Def.Kind == DeviceKind.LoadCenter && Sub.SpaceOf(t) > 0 && Sub.BreakerAt(d, Sub.SpaceOf(t)) == null)
                return $"There's no breaker in space {Sub.SpaceOf(t)}. Snap one in first.";
            if (d != null && d.InBox && !d.Def.WallMounted) return $"The {d.Name} is screwed into the box. Back its screws out and pull it out first.";
            if (d != null && d.Def.WallMounted && t.Ports == 1 && t.Landed.Count >= 1 && !t.Landed.Contains(w))
                return $"The {t.Label} already has a wire in it. A lug takes one conductor.";
            return null;
        }

        // ---------- the steps ----------

        public string WhyCantRemovePlate() => !PlateOn ? "The plate is already off." : null;

        // ---------- the service (v1.0): the meter and the drop ----------

        /// <summary>A ringless socket: the cover holds the meter in, so the cover comes off first, then the meter pulls straight out.</summary>
        public string WhyCantPullMeter()
        {
            if (Place != BoxPlace.Service) return "There's no meter here.";
            if (!MeterIn) return "The meter is already out.";
            if (PlateOn) return "Take the socket's cover off first: on a ringless socket the cover holds the meter in.";
            return null;
        }

        public string WhyCantSetMeter()
        {
            if (Place != BoxPlace.Service) return "There's no meter here.";
            if (MeterIn) return "The meter is already in.";
            var d = Current;
            if (d == null || !d.InBox) return "There's no meter socket on the wall to plug it into.";
            if (PlateOn) return "Take the cover off to set the meter.";
            return null;
        }

        /// <summary>Cutting the drop at the weatherhead: the two legs first, the neutral last (so nothing on the house
        /// is left with its neutral gone while the legs are still on).</summary>
        public string WhyCantCutDrop(string w)
        {
            if (Place != BoxPlace.Service) return "There's no service drop on this job.";
            if (!DropTapped.Contains(w)) return "That conductor is already cut loose.";
            if (w == "N" && (DropTapped.Contains("H") || DropTapped.Contains("H2"))) return "Cut both legs first: the neutral comes off last.";
            return null;
        }

        public void CutDrop(string w) => DropTapped.Remove(w);

        /// <summary>Tapping the drop back on: the neutral first, then the legs. Each tap is one insulated multi-tap connector.</summary>
        public string WhyCantTapDrop(string w, bool haveConnector)
        {
            if (Place != BoxPlace.Service) return "There's no service drop on this job.";
            if (DropTapped.Contains(w)) return "That one is already tapped.";
            if (w != "N" && !DropTapped.Contains("N")) return "Tap the neutral first: the legs go on after it.";
            if (!haveConnector) return "You need an insulated multi-tap connector from the truck.";
            return null;
        }

        public void TapDrop(string w) { DropTapped.Add(w); TapsMade++; }

        public string WhyCantPullOut(BoxDevice d)
        {
            if (d == null) return "There's nothing in the box.";
            if (PlateOn) return Place == BoxPlace.Disconnect && New == null ? "Take the junction box's cover off first." : "Take the plate off first.";
            if (!d.InBox) return $"The {d.Name} is already out of the box.";
            return null;
        }

        /// <summary>Loose ends that would be shoved into the box bare.</summary>
        public IEnumerable<Conductor> LooseEnds => Wires.Where(w => w.LandedOn == null && !w.Capped);

        public string WhyCantMount(BoxDevice d)
        {
            if (d == null) return "There's no device to put in.";
            if (d.InBox) return $"The {d.Name} is already screwed in.";
            if (d == New && Old != null) return $"The {Old.Name} is still hanging out of the box. Take its wires off and set it aside first.";
            if (d == Old && New != null) return $"Your {New.Name} is out here too: only one device goes in the box.";
            var loose = LooseEnds.FirstOrDefault();
            if (loose != null) return $"A {loose.Color} wire's end is loose. Land it, splice it or cap it before you fold the wires into the box.";
            if (!d.Def.WallMounted && !d.Wires.Any()) return $"Nothing is landed on the {d.Name} yet.";
            return null;
        }

        public string WhyCantRemoveOld()
        {
            if (Old == null) return "The old device is already out.";
            if (Old.Def.Kind == DeviceKind.LoadCenter)
                return Old.Wires.Any() ? "Take every wire off the old panel first: the feeder and all the circuits." : null;
            if (Old.Def.Kind == DeviceKind.MeterSocket)
                return MeterIn ? "Pull the meter first." : Old.Wires.Any() ? "Take every conductor off the old socket's lugs first." : null;
            if (Old.Def.Kind == DeviceKind.SmokeAlarm)
                return PlateOn ? "Twist the old alarm off its mounting plate first." : Old.AllWires.Any() ? "Untwist the wire nuts on the old alarm's harness first (black, white and red)." : null;
            if (Old.Def.Kind == DeviceKind.LightFixture)
                return PlateOn ? "Drop the old fixture off the box first." : Old.AllWires.Any() ? "Untwist the wire nuts on the old fixture's leads first (black, white and green)." : null;
            if (Old.Def.Kind == DeviceKind.Transformer)
                return Old.AllWires.Any() ? "Untwist the wire nuts on the old transformer's leads and take the bell wires off its screws first." : null;
            if (Old.InBox) return $"The {Old.Name} is still screwed into the box.";
            if (Old.Wires.Any()) return $"Take the wires off the {Old.Name} first.";
            return null;
        }

        public string WhyCantPlaceNew(DeviceDef def)
        {
            if (New != null) return $"Your {New.Name} is already here.";
            if (def.Kind == DeviceKind.Transformer)
            {
                if (Place != BoxPlace.Doorbell) return "A transformer mounts on a junction box, not in a device box.";
                if (Old != null) return "Take the old transformer off the box first.";
                return null;
            }
            if (Place == BoxPlace.Doorbell) return "This job is the doorbell transformer.";
            if (def.Kind == DeviceKind.CeilingFan || def.Kind == DeviceKind.FanBrace || Place == BoxPlace.CeilingFan)
            {
                if (Place != BoxPlace.CeilingFan) return def.Kind == DeviceKind.FanBrace ? "A fan brace is for hanging a ceiling fan." : "A ceiling fan hangs from a ceiling box: this job isn't one.";
                if (def.Kind == DeviceKind.FanBrace) return WhyCantBrace();
                if (def.Kind != DeviceKind.CeilingFan) return "This job is the ceiling fan.";
                if (Old != null) return "Take the old light fixture down first.";
                return null;
            }
            if (def.Kind == DeviceKind.SmokeAlarm || Place == BoxPlace.SmokeAlarm)
            {
                if (Place != BoxPlace.SmokeAlarm) return "A smoke alarm goes on the ceiling, not in this box.";
                if (def.Kind != DeviceKind.SmokeAlarm) return "This job is the smoke alarm.";
                if (Old != null) return "Take the old smoke alarm and its harness off first.";
                return null;
            }
            if (def.Kind == DeviceKind.LoadCenter || Place == BoxPlace.Subpanel)
            {
                if (Place != BoxPlace.Subpanel) return "A load center is for a panel job.";
                if (def.Kind != DeviceKind.LoadCenter) return "This job is the subpanel.";
                if (Old != null) return "Take the old panel off the wall first.";
                return null;
            }
            if (def.Kind == DeviceKind.MeterSocket || Place == BoxPlace.Service)
            {
                if (Place != BoxPlace.Service) return "A meter socket is service equipment: it goes where the service drop comes in.";
                if (def.Kind != DeviceKind.MeterSocket) return "This job is the meter socket.";
                if (Old != null) return "Take the old meter socket off the wall first.";
                return null;
            }
            if (def.Kind == DeviceKind.TransferSwitch || Site == "gen")
            {
                if (Site != "gen") return "A transfer switch is for a generator hookup.";
                if (def.Kind != DeviceKind.TransferSwitch) return "This job is the generator's transfer switch.";
                if (PlateOn) return "Take the junction box's cover off first.";
                if (Splices.Count > 0) return "Take the wires out of the old wire nuts first, so they're free to land in the transfer switch.";
                return null;
            }
            if (def.Kind == DeviceKind.Disconnect)
            {
                if (Place != BoxPlace.Disconnect) return "A disconnect doesn't go in a wall box.";
                if (PlateOn) return "Take the junction box's cover off first.";
                if (Splices.Count > 0) return "Take the wires out of the old wire nuts first, so they're free to land in the disconnect.";
                if (Outdoor && def.Amps < 60 && def.Id == "disc30") return "That 30 A disconnect is an indoor (NEMA 1) one. Outside it has to be rainproof: a NEMA 3R disconnect.";
                return null;
            }
            if (Place == BoxPlace.Disconnect) return $"This job is the {Appliance}'s disconnect.";
            if (PlateOn) return "Take the plate off first.";
            if (Old != null && Old.InBox) return $"Pull the {Old.Name} out of the box first.";
            return null;
        }

        public string WhyCantRemoveNew()
        {
            if (New == null) return "You haven't put a new device here.";
            if (New.Def.Kind == DeviceKind.LoadCenter)
                return New.Wires.Any() ? "Take the wires off the new panel first." : New.Brk.Any(x => x != null) ? "Pull the breakers out of it first." : null;
            if (New.Def.Kind == DeviceKind.Transformer)
                return New.AllWires.Any() ? $"Take the wires off the {New.Name} first (its leads and its screws)." : null;
            if (New.Def.Kind == DeviceKind.SmokeAlarm)
                return PlateOn ? "Twist the alarm off its mounting plate first." : New.AllWires.Any() ? $"Untwist the wire nuts on the {New.Name}'s harness first." : null;
            if (New.Def.Kind == DeviceKind.CeilingFan)
                return PlateOn ? "Lower the fan's canopy first." : New.AllWires.Any() ? "Untwist the wire nuts on the fan's leads first." : null;
            if (New.InBox) return $"The {New.Name} is screwed in. Back its screws out first.";
            if (New.Wires.Any()) return $"Take the wires off the {New.Name} first.";
            return null;
        }

        /// <summary>Swapping the light-duty box for a fan brace with a fan-rated box: the old fixture down, nothing hanging
        /// from the box yet.</summary>
        public string WhyCantBrace()
        {
            if (Place != BoxPlace.CeilingFan) return "A fan brace is for hanging a ceiling fan.";
            if (FanRated) return "The box is already a fan-rated box on a brace.";
            if (Old != null) return "Take the old light fixture down first.";
            if (New != null) return "Take the fan back down off the box first.";
            return null;
        }

        /// <summary>The old pancake box comes out, the brace goes up through the hole and spins out tight between the joists,
        /// the new box bolts to it and the cable comes into it, its splices (a capped red) riding along.</summary>
        public void InstallBrace() { FanRated = true; BraceUsed = true; }
        public bool BraceUsed;

        /// <summary>Plate (or cover) back on. plateId: a plate in your hand from the truck, or null to reuse the old one.</summary>
        public string WhyCantPlate(string plateId)
        {
            if (PlateOn) return "The plate is already on.";
            var d = Current;
            if (d == null || !d.InBox) return "Screw the device into the box first.";
            string need = d.Def.PlateStyle == "cover" ? "cover" : Outdoor ? "outdoor" : d.Def.PlateStyle;
            if (need == "cover") return null;
            if (plateId == null)
                return OldPlate == need ? null : $"The old {OldPlate} plate doesn't fit a {d.Def.Short}: it takes a {need} plate. Bring one in from the van.";
            return PanelGame.Core.Devices.PlateStyleOf(plateId) == need ? null : $"That's a {PanelGame.Core.Devices.PlateStyleOf(plateId)} plate. The {d.Def.Short} takes a {need} plate.";
        }

        /// <summary>The device is in, screwed down, every end is terminated and the plate is on.</summary>
        public bool ClosedUp => PlateOn && Current != null && Current.InBox && !LooseEnds.Any();

        /// <summary>What this box's job used off the truck, at supply house prices.</summary>
        public double MaterialCost =>
            (New != null ? New.Def.Price + New.Brk.Where(x => x != null && x != "=").Sum(x => Catalog.Breaker(x)?.Price ?? 0) : 0) + (FeederId != null ? FeederFeet * Sub.FeederPerFoot(FeederId) : 0) + (NewPlateId != null ? (PanelGame.Core.Devices.IsOutdoorCover(NewPlateId) ? 8 : 0.65) : 0) + 0.48 * SplicesMadeLever + 0.15 * SplicesMadeNut
            + (New != null ? New.Fuses.Count(f => f > 0) * 6.5 : 0) + (BraceUsed ? PanelGame.Core.Devices.Get("fanbrace").Price : 0);

        /// <summary>Can this fuse go in clip k (0 or 1) of the new disconnect?</summary>
        public string WhyCantFuse(int k, int amps)
        {
            var d = New;
            if (d == null || d.Def.Kind != DeviceKind.Disconnect) return "Put the disconnect up first.";
            if (!d.Def.Fusible) return $"The {d.Def.Short} is non-fused: it has no fuse clips.";
            if (PlateOn) return "Open the disconnect's cover first (handle OFF).";
            if (d.Fuses[k] > 0) return $"There's already a {d.Fuses[k]} A fuse in that clip. Pull it first (empty hand).";
            if (!PanelGame.Core.Devices.FuseFits(d.Def, amps)) return d.Def.Amps <= 30 ? $"A {amps} A fuse is a 60 A class fuse: it's too big for a 30 A disconnect's clips." : $"A {amps} A fuse is a 30 A class fuse: it's too short for a 60 A disconnect's clips.";
            return null;
        }
        /// <summary>Lever connectors and wire nuts you used for new splices on this job (they come off the truck).</summary>
        public int SplicesMadeLever, SplicesMadeNut;
    }

    /// <summary>The boxes each device job starts with, wired the way you'd find them.</summary>
    public static class BoxSetups
    {
        static Conductor W(string cable, string which, string color, ConductorRole role) => new Conductor { Id = cable + "." + which, Color = color, Role = role };

        public static BoxCable Cable(string id, CableRole role, int awg, double meters, bool twoHots = false, bool whip = false)
        {
            var c = new BoxCable { Id = id, Role = role, Awg = awg, Meters = meters, Whip = whip };
            c.Wires.Add(W(id, "H", "black", ConductorRole.Hot));
            if (whip) c.Wires.Add(W(id, "H2", "red", ConductorRole.Hot));
            else if (twoHots) c.Wires.Add(W(id, "H2", "white", ConductorRole.Hot));
            else c.Wires.Add(W(id, "N", "white", ConductorRole.Neutral));
            c.Wires.Add(W(id, "G", whip ? "green" : "bare", ConductorRole.Ground));
            return c;
        }

        /// <summary>A doorbell transformer's 18 AWG leads: black, white and green.</summary>
        public static BoxCable Leads(string id)
        {
            var c = new BoxCable { Id = id, Role = CableRole.Lead, Awg = 18, Meters = 0.15, Whip = true };
            c.Wires.Add(W(id, "H", "black", ConductorRole.Hot));
            c.Wires.Add(W(id, "N", "white", ConductorRole.Neutral));
            c.Wires.Add(W(id, "G", "green", ConductorRole.Ground));
            return c;
        }

        /// <summary>A smoke alarm's plug-in harness: 18 AWG black, white and red (interconnect) leads.</summary>
        public static BoxCable AlarmLeads(string id)
        {
            var c = new BoxCable { Id = id, Role = CableRole.Lead, Awg = 18, Meters = 0.15, Whip = true };
            c.Wires.Add(W(id, "H", "black", ConductorRole.Hot));
            c.Wires.Add(W(id, "N", "white", ConductorRole.Neutral));
            c.Wires.Add(W(id, "R", "red", ConductorRole.Hot));
            return c;
        }

        /// <summary>A ceiling fan's leads (v1.11): black for the fan motor, blue for the light kit, white, and green.</summary>
        public static BoxCable FanLeads(string id)
        {
            var c = new BoxCable { Id = id, Role = CableRole.Lead, Awg = 18, Meters = 0.2, Whip = true };
            c.Wires.Add(W(id, "H", "black", ConductorRole.Hot));
            c.Wires.Add(W(id, "L", "blue", ConductorRole.Hot));
            c.Wires.Add(W(id, "N", "white", ConductorRole.Neutral));
            c.Wires.Add(W(id, "G", "green", ConductorRole.Ground));
            return c;
        }

        /// <summary>The bedroom ceiling light (v1.11): the switch leg from the door comes into a light-duty pancake box, 14/2
        /// (one switch) or 14/3 (two switches, the red capped: the house was wired for a fan someday). The old fixture's
        /// black, white and green are wire-nutted to the cable's black, white and bare.</summary>
        public static DeviceBox FanBox(Job job, Random rng, int circuit, string room, bool twoSwitches, int awg = 14)
        {
            var box = new DeviceBox { Room = room, Circuit = circuit, Place = BoxPlace.CeilingFan, Want = DeviceKind.CeilingFan, OldPlate = "cover", OldPlateColor = "", Site = "fan", TwoSwitches = twoSwitches };
            job.Box = box;
            var line = twoSwitches ? Cable3("a", CableRole.Line, awg, 3 + rng.Next(3)) : Cable("a", CableRole.Line, awg, 3 + rng.Next(3));
            box.Cables.Add(line);
            var old = box.Old = BoxDevice.Create(PanelGame.Core.Devices.Get("fixture-old"), "o");
            old.InBox = true;
            box.Splice(job, false, line.Wire("H"), old.Leads.Wire("H"));
            box.Splice(job, false, line.Wire("N"), old.Leads.Wire("N"));
            box.Splice(job, false, line.Wire("G"), old.Leads.Wire("G"));
            if (twoSwitches) box.Splice(job, false, line.Wire("R"));   // capped
            return box;
        }

        /// <summary>14/3 between smoke alarms: black, white, the red interconnect, and the bare ground.</summary>
        static BoxCable Cable3(string id, CableRole role, int awg, double meters)
        {
            var c = new BoxCable { Id = id, Role = role, Awg = awg, Meters = meters };
            c.Wires.Add(W(id, "H", "black", ConductorRole.Hot));
            c.Wires.Add(W(id, "R", "red", ConductorRole.Hot));
            c.Wires.Add(W(id, "N", "white", ConductorRole.Neutral));
            c.Wires.Add(W(id, "G", "bare", ConductorRole.Ground));
            return c;
        }

        /// <summary>The hallway smoke alarm (v1.10): a ceiling box with 14/3 in from the alarm before it and 14/3 on to the
        /// next, the old alarm's harness wire-nutted black, white and red to both cables' black, white and red, the two bare
        /// grounds spliced together (the alarm has no ground lead), and the old alarm twisted onto its mounting plate.</summary>
        public static DeviceBox SmokeAlarmBox(Job job, Random rng, int circuit, string room, int alarms, bool wantCo)
        {
            var box = new DeviceBox { Room = room, Circuit = circuit, Place = BoxPlace.SmokeAlarm, Want = DeviceKind.SmokeAlarm, OldPlate = "cover", OldPlateColor = "", Site = "smoke", Alarms = alarms, WantCo = wantCo };
            job.Box = box;
            bool lineFirst = rng.NextDouble() < 0.5;
            var line = Cable3(lineFirst ? "a" : "b", CableRole.Line, 14, 4 + rng.Next(6));
            var load = Cable3(lineFirst ? "b" : "a", CableRole.Load, 14, 3 + rng.Next(5));
            box.Cables.Add(lineFirst ? line : load); box.Cables.Add(lineFirst ? load : line);
            var old = box.Old = BoxDevice.Create(PanelGame.Core.Devices.Get("smoke-old"), "o");
            old.InBox = true;
            box.Splice(job, false, line.Wire("H"), load.Wire("H"), old.Leads.Wire("H"));
            box.Splice(job, false, line.Wire("N"), load.Wire("N"), old.Leads.Wire("N"));
            box.Splice(job, false, line.Wire("R"), load.Wire("R"), old.Leads.Wire("R"));
            box.Splice(job, false, line.Wire("G"), load.Wire("G"));
            return box;
        }

        /// <summary>The doorbell: a 14/2 from a garage circuit into a junction box on the garage wall, the transformer
        /// through its knockout with its leads wire-nutted in the box, and 18/2 bell wire (red to the chime's TRANS, white
        /// to the button and on to FRONT) on its low-voltage screws.</summary>
        public static DeviceBox DoorbellJBox(Job job, Random rng, int circuit, int awg, bool video)
        {
            var box = new DeviceBox { Room = "Garage", Circuit = circuit, Place = BoxPlace.Doorbell, Want = DeviceKind.Transformer, OldPlate = "cover", OldPlateColor = "", Site = "bell", VideoDoorbell = video };
            job.Box = box;
            var line = Cable("a", CableRole.Line, awg, 4 + rng.Next(6));
            box.Cables.Add(line);
            var bell = new BoxCable { Id = "b", Role = CableRole.Bell, Awg = 18, Meters = 9 + rng.Next(6) };
            bell.Wires.Add(W("b", "R", "red", ConductorRole.Hot));
            bell.Wires.Add(W("b", "W", "white", ConductorRole.Neutral));
            box.Cables.Add(bell);
            var old = box.Old = BoxDevice.Create(PanelGame.Core.Devices.Get("bell16-10"), "o");
            old.InBox = true;
            old.WornOut = !video;   // the dead-doorbell call: its primary winding burned open
            box.Splice(job, false, line.Wire("H"), old.Leads.Wire("H"));
            box.Splice(job, false, line.Wire("N"), old.Leads.Wire("N"));
            box.Splice(job, false, line.Wire("G"), old.Leads.Wire("G"));
            bool swap = rng.NextDouble() < 0.5;   // AC: either wire on either screw
            job.Land(bell.Wire(swap ? "W" : "R"), old.T("S1"));
            job.Land(bell.Wire(swap ? "R" : "W"), old.T("S2"));
            Tight(old);
            return box;
        }

        static void Tight(BoxDevice d) { foreach (var t in d.Terminals) if (t.Landed.Count > 0) t.Snug = true; }

        /// <summary>Two cables in the box: which one comes from the panel is random, so you have to find the line.</summary>
        static (BoxCable line, BoxCable load) TwoCables(DeviceBox box, Random rng, int awg, CableRole second)
        {
            bool lineFirst = rng.NextDouble() < 0.5;
            var line = Cable(lineFirst ? "a" : "b", CableRole.Line, awg, 3 + rng.Next(5));
            var load = Cable(lineFirst ? "b" : "a", second, awg, 3 + rng.Next(5));
            box.Cables.Add(lineFirst ? line : load);
            box.Cables.Add(lineFirst ? load : line);
            return (line, load);
        }

        /// <summary>Grounds of every cable twisted together under a wire nut with a bare pigtail to the device's green screw.</summary>
        static void GroundBundle(Job job, DeviceBox box, BoxDevice dev)
        {
            var (pa, pb) = box.AddPigtail("bare");
            box.Splice(job, false, box.Cables.Select(c => c.Wire("G")).Append(pa).ToArray());
            job.Land(pb, dev.T("G"));
        }

        /// <summary>A plain receptacle at the end of a run, or in the middle with the next outlets fed through its screws
        /// (sometimes pushed into the back-stab holes).</summary>
        public static DeviceBox Receptacle(Job job, Random rng, int circuit, string room, bool midRun, int awg, string oldDevice = "rec15", bool backstab = false)
        {
            var box = new DeviceBox { Room = room, Index = rng.Next(1000), Circuit = circuit, Place = midRun ? BoxPlace.MidRun : BoxPlace.EndOfRun, Want = DeviceKind.Receptacle };
            job.Box = box;
            var old = box.Old = BoxDevice.Create(Devices.Get(oldDevice), "o");
            old.InBox = true;
            box.OldPlate = old.Def.PlateStyle;
            if (!midRun)
            {
                var a = Cable("a", CableRole.Line, awg, 3 + rng.Next(6));
                box.Cables.Add(a);
                job.Land(a.Wire("H"), old.T("B1"));
                job.Land(a.Wire("N"), old.T("S1"));
                job.Land(a.Wire("G"), old.T("G"));
            }
            else
            {
                var (line, load) = TwoCables(box, rng, awg, CableRole.Load);
                bool lineTop = rng.NextDouble() < 0.5;
                job.Land(line.Wire("H"), old.T(lineTop ? "B1" : "B2"));
                job.Land(load.Wire("H"), old.T(lineTop ? "B2" : "B1"));
                job.Land(line.Wire("N"), old.T(lineTop ? "S1" : "S2"));
                job.Land(load.Wire("N"), old.T(lineTop ? "S2" : "S1"));
                GroundBundle(job, box, old);
            }
            Tight(old);
            if (backstab)
                foreach (var t in new[] { "B1", "B2", "S1", "S2" }.Select(old.T).Where(t => t.Landed.Count > 0)) { t.PushIn = true; t.LooseOhms = 0.01; }
            return box;
        }

        /// <summary>The first outlet on a GFCI-protected circuit: a worn GFCI to replace, or a plain receptacle to upgrade.</summary>
        /// <param name="downstream">More receptacles past this one (a laundry room's): two cables, and they have to end
        /// up on LOAD. Without it (a bathroom's only receptacle) there's one cable, from the panel.</param>
        public static DeviceBox GfciHead(Job job, Random rng, int circuit, string room, int awg, bool oldIsGfci, bool downstream)
        {
            var box = new DeviceBox { Room = room, Index = rng.Next(1000), Circuit = circuit, Place = BoxPlace.GfciHead, Want = DeviceKind.Gfci, ProtectDownstream = downstream };
            job.Box = box;
            BoxCable line, load = null;
            if (downstream) (line, load) = TwoCables(box, rng, awg, CableRole.Load);
            else { line = Cable("a", CableRole.Line, awg, 3 + rng.Next(5)); box.Cables.Add(line); }
            var old = box.Old = BoxDevice.Create(Devices.Get(oldIsGfci ? (awg <= 12 ? "gfci20" : "gfci15") : "rec15"), "o");
            old.InBox = true;
            old.Tripped = false;
            if (oldIsGfci)
            {
                old.WornOut = true;
                job.Land(line.Wire("H"), old.T("LH")); job.Land(line.Wire("N"), old.T("LN"));
                if (load != null) { job.Land(load.Wire("H"), old.T("OH")); job.Land(load.Wire("N"), old.T("ON")); }
            }
            else
            {
                bool lineTop = rng.NextDouble() < 0.5;
                job.Land(line.Wire("H"), old.T(lineTop ? "B1" : "B2")); job.Land(line.Wire("N"), old.T(lineTop ? "S1" : "S2"));
                if (load != null) { job.Land(load.Wire("H"), old.T(lineTop ? "B2" : "B1")); job.Land(load.Wire("N"), old.T(lineTop ? "S2" : "S1")); }
            }
            if (load != null) GroundBundle(job, box, old);
            else job.Land(line.Wire("G"), old.T("G"));
            Tight(old);
            box.OldPlate = oldIsGfci ? "decora" : "duplex";
            return box;
        }

        /// <summary>A light switch box: the line hot and the switch leg on the switch, the neutrals spliced in the back,
        /// the grounds bundled with a pigtail to the switch's green screw.</summary>
        public static DeviceBox SwitchBox(Job job, Random rng, int circuit, string room, int awg, double lightWatts)
        {
            var box = new DeviceBox { Room = room, Index = rng.Next(1000), Circuit = circuit, Place = BoxPlace.Switch, Want = DeviceKind.Dimmer, LightWatts = lightWatts };
            job.Box = box;
            var (line, light) = TwoCables(box, rng, awg, CableRole.Light);
            var old = box.Old = BoxDevice.Create(Devices.Get("rocker"), "o");
            old.InBox = true;
            bool lineTop = rng.NextDouble() < 0.5;
            job.Land(line.Wire("H"), old.T(lineTop ? "T1" : "T2"));
            job.Land(light.Wire("H"), old.T(lineTop ? "T2" : "T1"));
            box.Splice(job, false, line.Wire("N"), light.Wire("N"));
            GroundBundle(job, box, old);
            Tight(old);
            box.OldPlate = "decora"; box.OldPlateColor = "";
            return box;
        }

        /// <summary>The water heater's circuit ends in a junction box on the wall beside it, spliced to the whip with wire
        /// nuts: the line's black to the whip's black, its taped white to the red, bare to green.</summary>
        public static DeviceBox WaterHeaterJBox(Job job, Random rng, int circuit)
        {
            var box = new DeviceBox { Room = "Garage", Circuit = circuit, Place = BoxPlace.Disconnect, Want = DeviceKind.Disconnect, OldPlate = "cover", Site = "wh" };
            job.Box = box;
            var line = Cable("a", CableRole.Line, 10, 3 + rng.Next(3), twoHots: true);
            var whip = Cable("b", CableRole.Whip, 10, 1.5, whip: true);
            line.Wire("H2").Reidentified = true;
            box.Cables.Add(line); box.Cables.Add(whip);
            box.Splice(job, false, line.Wire("H"), whip.Wire("H"));
            box.Splice(job, false, line.Wire("H2"), whip.Wire("H2"));
            box.Splice(job, false, line.Wire("G"), whip.Wire("G"));
            return box;
        }
    }

    public static class OutdoorSetups
    {
        /// <summary>The A/C condenser outside: the old disconnect rusted off and the HVAC tech left the circuit spliced to
        /// the condenser's whip in a weatherproof junction box on the wall. 10 AWG UF from the panel (black, white taped
        /// red as the second hot, bare), liquidtight whip to the unit (black, red, green).</summary>
        public static DeviceBox AcJBox(Job job, Random rng, int circuit, double mca, int mocp)
        {
            var box = new DeviceBox
            {
                Room = "Outside", Circuit = circuit, Place = BoxPlace.Disconnect, Want = DeviceKind.Disconnect, OldPlate = "cover",
                Site = "ac", Outdoor = true, Wet = true, UnitMca = mca, UnitMocp = mocp, WantFused = true,
            };
            job.Box = box;
            var line = BoxSetups.Cable("a", CableRole.Line, 10, 6 + rng.Next(6), twoHots: true);
            var whip = BoxSetups.Cable("b", CableRole.Whip, 10, 1.5, whip: true);
            line.Wire("H2").Reidentified = true;
            box.Cables.Add(line); box.Cables.Add(whip);
            box.Splice(job, false, line.Wire("H"), whip.Wire("H"));
            box.Splice(job, false, line.Wire("H2"), whip.Wire("H2"));
            box.Splice(job, false, line.Wire("G"), whip.Wire("G"));
            return box;
        }

        /// <summary>Aluminum SEU service cable: two black insulated conductors with the bare neutral
        /// wrapped around them.</summary>
        public static BoxCable Seu(string id, CableRole role, int awg, double meters)
        {
            var c = new BoxCable { Id = id, Role = role, Awg = awg, Meters = meters };
            c.Wires.Add(new Conductor { Id = id + ".H", Color = "black", Role = ConductorRole.Hot });
            c.Wires.Add(new Conductor { Id = id + ".H2", Color = "black", Role = ConductorRole.Hot });
            c.Wires.Add(new Conductor { Id = id + ".N", Color = "bare", Role = ConductorRole.Neutral });
            return c;
        }

        /// <summary>The meter socket on the garage's driveway wall: corroded, one jaw burned. SEU (2/0 Al) up the wall to the
        /// weatherhead where the drop is tapped on, SEU down to the service disconnect, and the grounding electrode
        /// conductor (#4 bare copper) to the ground rods.</summary>
        public static DeviceBox ServiceSocket(Job job, Random rng)
        {
            var box = new DeviceBox { Room = "Outside", Circuit = 0, Place = BoxPlace.Service, Want = DeviceKind.MeterSocket, OldPlate = "cover", OldPlateColor = "", Site = "service", Outdoor = true, Wet = true };
            job.Box = box;
            var line = Seu("a", CableRole.Line, 2, 4);
            var load = Seu("b", CableRole.Load, 2, 1.5 + rng.NextDouble());
            var gec = new BoxCable { Id = "c", Role = CableRole.Gec, Awg = 4, Meters = 3 };
            gec.Wires.Add(new Conductor { Id = "c.G", Color = "bare", Role = ConductorRole.Ground });
            box.Cables.Add(line); box.Cables.Add(load); box.Cables.Add(gec);
            var old = box.Old = BoxDevice.Create(PanelGame.Core.Devices.Get("meter100"), "o");
            old.InBox = true;
            old.WornOut = true;
            old.On = false;
            job.Land(line.Wire("H"), old.T("L1")); job.Land(line.Wire("H2"), old.T("L2"));
            job.Land(load.Wire("H"), old.T("T1")); job.Land(load.Wire("H2"), old.T("T2"));
            job.Land(line.Wire("N"), old.T("NB")); job.Land(load.Wire("N"), old.T("NB")); job.Land(gec.Wire("G"), old.T("NB"));
            foreach (var t in old.Terminals) if (t.Landed.Count > 0) t.Torqued = true;
            foreach (var w in new[] { "H", "H2", "N" }) box.DropTapped.Add(w);
            return box;
        }

        /// <summary>A cable with two hots and a neutral: black, red, white and bare (6/3 or 4/3 NM).</summary>
        public static BoxCable Cable3(string id, CableRole role, int awg, double meters)
        {
            var c = new BoxCable { Id = id, Role = role, Awg = awg, Meters = meters };
            c.Wires.Add(new Conductor { Id = id + ".H", Color = "black", Role = ConductorRole.Hot });
            c.Wires.Add(new Conductor { Id = id + ".H2", Color = "red", Role = ConductorRole.Hot });
            c.Wires.Add(new Conductor { Id = id + ".N", Color = "white", Role = ConductorRole.Neutral });
            c.Wires.Add(new Conductor { Id = id + ".G", Color = "bare", Role = ConductorRole.Ground });
            return c;
        }

        /// <summary>The generator hookup: the essential-loads panel's feeder from the main panel spliced straight through a
        /// weatherproof junction box on the garage wall, and the new generator's feeder capped off in the same box.</summary>
        public static DeviceBox GenJBox(Job job, Random rng, int circuit, double kw, int breaker, int awg)
        {
            var box = new DeviceBox
            {
                Room = "Outside", Circuit = circuit, Place = BoxPlace.Disconnect, Want = DeviceKind.TransferSwitch, OldPlate = "cover", OldPlateColor = "",
                Site = "gen", Outdoor = true, Wet = true, GenKw = kw, GenBreaker = breaker,
            };
            job.Box = box;
            var line = Cable3("a", CableRole.Line, awg, 4 + rng.Next(4));
            var load = Cable3("b", CableRole.Load, awg, 3 + rng.Next(4));
            var gen = Cable3("c", CableRole.Gen, awg, 2 + rng.Next(2));
            box.Cables.Add(line); box.Cables.Add(load); box.Cables.Add(gen);
            foreach (var w in new[] { "H", "H2", "N", "G" }) box.Splice(job, false, line.Wire(w), load.Wire(w));
            foreach (var w in gen.Wires) w.Capped = true;
            return box;
        }

        /// <summary>The receptacle on the outside wall: an old indoor-grade GFCI that quit, under a cracked flat cover.</summary>
        public static DeviceBox OutdoorGfci(Job job, Random rng, int circuit, int awg)
        {
            var box = BoxSetups.GfciHead(job, rng, circuit, "Outside", awg, true, false);
            box.Site = "outdoor"; box.Outdoor = true; box.Wet = true;
            box.OldPlate = "outdoor"; box.OldPlateColor = "";
            return box;
        }
    }

    /// <summary>Checks of a device job against a solved grid: does it work, and is it wired right?</summary>
    public static class BoxCheck
    {
        /// <summary>Solves the house with every breaker on, as the inspector or the owner would see it: switches and the
        /// disconnect ON, and a GFCI reset if it will reset. The box's real switch positions are put back afterward.</summary>
        public static Grid Live(Job job, bool handleOn = true, bool reset = true)
        {
            var box = job.Box;
            var saved = box.Devices.Select(d => (d, d.On, d.Tripped)).ToList();
            try
            {
                foreach (var d in box.Devices) d.On = handleOn;
                var g = Grid.Build(job, new PowerState());
                if (reset)
                {
                    bool again = false;
                    foreach (var d in box.Devices.Where(d => d.Def.Protective && d.Tripped))
                        if (CanReset(g, d)) { d.Tripped = false; again = true; }
                    if (again) g = Grid.Build(job, new PowerState());
                }
                return g;
            }
            finally
            {
                foreach (var (d, on, tripped) in saved) { d.On = on; d.Tripped = tripped; }
            }
        }

        /// <summary>A GFCI or AFCI receptacle only latches when its LINE terminals have power (since UL 943's 2006
        /// revision a GFCI wired backwards won't reset).</summary>
        public static bool CanReset(Grid g, BoxDevice d) =>
            d.Def.Protective && g.Volts(Grid.NodeOf(d.T("LH")), Grid.NodeOf(d.T("LN"))) > 90;

        /// <summary>The device's face: hot to neutral, hot to ground, neutral to ground.</summary>
        public static (double hn, double hg, double ng) Face(Grid g, BoxDevice d)
        {
            var (h, n, gr) = Grid.FaceNodes(d);
            return (g.Volts(h, n), g.Volts(h, gr), g.Volts(n, gr));
        }

        /// <summary>The narrow slot (hot) and the wide slot (neutral), each to ground. Reversed polarity puts the 120 V on the wide one.</summary>
        public static (double hot, double neutral) FaceToGround(Grid g, BoxDevice d)
        {
            var (h, n, gr) = Grid.FaceNodes(d);
            return (g.Volts(h, gr), g.Volts(n, gr));
        }

        /// <summary>What the outlets past this box get (hot to neutral, or hot to hot on 240 V).</summary>
        public static double Downstream(Grid g, Job job)
        {
            int k = job.Box.Circuit;
            return job.Box.Is240 ? g.Volts(Grid.FarEnd(k, "H"), Grid.FarEnd(k, "H2")) : g.Volts(Grid.FarEnd(k, "H"), Grid.FarEnd(k, "N"));
        }

        /// <summary>Volts across the doorbell chime's coil (TRANS to FRONT).</summary>
        public static double ChimeVolts(Grid g) => g.Volts(Grid.BellTrans, Grid.BellFront);

        /// <summary>Volts across the two service legs past the meter (what the house gets).</summary>
        public static double ServiceVolts(Grid g) => g.Volts("S1", "S2");

        /// <summary>The house with the transfer switch's utility breaker OFF: a power outage, as the transfer switch sees it.</summary>
        public static Grid Outage(Job job)
        {
            var slot = job.Panel.Circuits[job.Box.Circuit].Slot;
            return Grid.Build(job, new PowerState { BreakerOn = s => s != slot });
        }

        /// <summary>The house live with someone holding the doorbell button.</summary>
        public static Grid Pressed(Job job)
        {
            bool was = job.Box.BellPressed;
            job.Box.BellPressed = true;
            try { return Live(job); } finally { job.Box.BellPressed = was; }
        }

        public static double LightVolts(Grid g, Job job) => g.Volts(Grid.LightNode(job.Box.Circuit, "H"), Grid.LightNode(job.Box.Circuit, "N"));

        /// <summary>Groups of box conductors that are connected without going through a device (splices and pigtails).</summary>
        public static bool SplicedTogether(DeviceBox box, Conductor x, Conductor y)
        {
            var seen = new HashSet<Conductor> { x };
            var todo = new Stack<Conductor>(); todo.Push(x);
            while (todo.Count > 0)
            {
                var c = todo.Pop();
                if (c == y) return true;
                var next = new List<Conductor>();
                if (c.Mate != null) next.Add(c.Mate);
                if (c.LandedOn != null && c.LandedOn.IsSplice) next.AddRange(c.LandedOn.Landed);
                foreach (var n in next) if (seen.Add(n)) todo.Push(n);
            }
            return false;
        }

        /// <summary>Everything still keeping the device job from working, solved from the live grid (empty = it works).</summary>
        public static List<string> NotWorking(Job job, Grid g, bool circuitOn)
        {
            var list = new List<string>();
            var box = job.Box;
            var d = box.Current;
            string room = box.Room.Contains("'") ? box.Room : box.Room.ToLowerInvariant();
            if (d == null || d != box.New) { list.Add($"Install the new {Noun(box.Want)}."); return list; }
            if (!d.InBox) list.Add($"Fold the wires in and screw the {d.Name} into the box.");
            else if (!box.PlateOn) list.Add(d.Def.Kind == DeviceKind.Disconnect ? "Close the disconnect's cover." : d.Def.Kind == DeviceKind.LoadCenter ? "Put the panel's cover back on." : d.Def.Kind == DeviceKind.MeterSocket ? "Put the socket's cover back on over the meter." : d.Def.Kind == DeviceKind.Transformer ? "Put the junction box's cover back on." : d.Def.Kind == DeviceKind.SmokeAlarm ? "Twist the alarm onto its mounting plate." : d.Def.Kind == DeviceKind.CeilingFan ? "Fold the splices up into the box and push the fan's canopy up to the ceiling." : "Put a plate on.");
            if (!circuitOn) { list.Add("Turn the main and the circuit's breaker back ON."); return list; }
            switch (d.Def.Kind)
            {
                case DeviceKind.Switch:
                case DeviceKind.Dimmer:
                {
                    double v = LightVolts(g, job);
                    if (!d.On) list.Add($"Turn the {d.Name} on and check the light.");
                    else if (v < 100) list.Add($"The {room} light doesn't come on with the {d.Name} on ({v:0} V at the fixture).");
                    break;
                }
                case DeviceKind.Disconnect:
                {
                    double v = Downstream(g, job);
                    if (!d.On) list.Add("Turn the disconnect's handle ON.");
                    else if (v < 216) list.Add($"The {box.Appliance} gets {v:0} V instead of 240 V.");
                    break;
                }
                case DeviceKind.LoadCenter:
                {
                    foreach (var c in box.Branches)
                        foreach (var l in c.Loads)
                        {
                            double v = g.Volts(Grid.SubNode(c, l.A), Grid.SubNode(c, l.B));
                            if (v < l.RatedVolts * 0.9) { list.Add($"The {l.Name} ({c.Label}) gets {v:0} V instead of {l.RatedVolts} V."); break; }
                        }
                    break;
                }
                case DeviceKind.MeterSocket:
                {
                    double v = ServiceVolts(g);
                    if (!box.MeterIn) list.Add("Put the meter back in its jaws.");
                    else if (box.DropTapped.Count < 3) list.Add("Tap the service drop back on at the weatherhead (ladder, insulated multi-tap connectors).");
                    else if (v < 230) list.Add($"The service gets {v:0} V across the legs instead of 240 V.");
                    break;
                }
                case DeviceKind.TransferSwitch:
                {
                    double v = Downstream(g, job);
                    if (v < 216) list.Add($"The essential-loads panel gets {v:0} V from the utility instead of 240 V.");
                    else
                    {
                        double vg = Downstream(Outage(job), job);
                        if (!box.GenAuto) list.Add("Put the generator's switch in AUTO, so it starts when the power goes out.");
                        else if (vg < 216) list.Add($"With the transfer switch's utility breaker OFF, the generator doesn't pick up the loads ({vg:0} V at the essential-loads panel).");
                    }
                    break;
                }
                case DeviceKind.SmokeAlarm:
                {
                    var (powered, fried, linked) = Smoke(job, g);
                    if (fried) list.Add("Every alarm in the house screams, then this one goes quiet and smells burnt: there's 120 V on the red interconnect. It only ever connects to the other alarms' reds.");
                    else if (!powered) list.Add($"The new alarm's green power light stays off ({AlarmVolts(g, d):0} V on its harness): it's running on its battery. Its black and white go to the circuit's black and white.");
                    else if (!linked) list.Add($"Press TEST: only this alarm sounds. The other {box.Alarms - 1} don't join in: its red lead has to be spliced with both cables' reds.");
                    break;
                }
                case DeviceKind.CeilingFan:
                {
                    var (fan, light, split) = Fan(job, g);
                    if (fan < 100) list.Add($"Flip the wall switch on: the fan doesn't turn ({fan:0} V on its black and white leads).");
                    else if (light < 100) list.Add($"The fan turns, but its light kit stays dark ({light:0} V on its blue and white leads).");
                    else if (box.TwoSwitches && !split) list.Add("The fan and its light both come on with the left switch, and the right switch by the door does nothing. With 14/3, the fan's black goes to the black and its blue (the light) to the red.");
                    break;
                }
                case DeviceKind.Transformer:
                {
                    double v = ChimeVolts(Pressed(job));
                    if (v < ChimeMin) list.Add($"Press the doorbell: the chime doesn't ring ({v:0} V at the chime).");
                    else if (v > ChimeMax) list.Add($"Press the doorbell: the chime slams and buzzes. It's getting {v:0} V, and a doorbell chime is made for 16 V.");
                    else if (box.VideoDoorbell && d.Def.VA < 30) list.Add($"The video doorbell keeps rebooting: the {d.Def.Short} can't keep it powered. It wants 16 V at 30 VA.");
                    break;
                }
                default:
                {
                    var (hn, hg, ng) = Face(g, d);
                    if (d.Def.Protective && d.Tripped)
                        list.Add(CanReset(g, d) ? $"The {d.Name} is tripped (new ones ship tripped). Press RESET." : $"The {d.Name} won't reset: no power on its LINE terminals.");
                    else if (!Diagnose.Normal(hn)) list.Add($"The new receptacle reads {hn:0} V hot to neutral.");
                    else if (hg < 100 || ng > 10) list.Add($"The new receptacle reads H-G {hg:0} V and N-G {ng:0} V: something's wrong with its ground or polarity.");
                    break;
                }
            }
            if (box.Through && box.Place != BoxPlace.Disconnect && box.Place != BoxPlace.Subpanel && !(d.Def.Protective && d.Tripped))
            {
                double v = Downstream(g, job);
                if (v < 108) list.Add($"The outlets past this box get {v:0} V. The circuit has to keep going to them.");
            }
            return list;
        }

        /// <summary>Volts across a smoke alarm's black and white harness leads.</summary>
        public static double AlarmVolts(Grid g, BoxDevice d) =>
            d?.Leads == null ? 0 : g.Volts(Grid.BoxNode(d.Leads.Wire("H")), Grid.BoxNode(d.Leads.Wire("N")));

        /// <summary>The smoke alarm job: does the alarm have 120 V, is its red interconnect carrying line voltage (it fries),
        /// and is its red spliced to both cables' reds (so TEST sets off every alarm in the house)?</summary>
        public static (bool powered, bool fried, bool linked) Smoke(Job job, Grid g)
        {
            var box = job.Box; var d = box.Current;
            if (d?.Leads == null || d.Def.Kind != DeviceKind.SmokeAlarm) return (false, false, false);
            bool powered = AlarmVolts(g, d) > 100;
            var red = d.Leads.Wire("R");
            double vr = g.Volts(Grid.BoxNode(red), Grid.BoxNode(d.Leads.Wire("N")));
            bool fried = red.LandedOn != null && vr > 60;
            bool linked = box.Cables.Select(c => c.Wire("R")).Where(w => w != null).All(w => SplicedTogether(box, red, w));
            return (powered, fried, linked);
        }

        /// <summary>The ceiling fan job, with both wall switches on: volts on the fan's motor (black to white) and on its light
        /// kit (blue to white), and whether each of the two switches runs one of them (blue on the red, black on the black).</summary>
        public static (double fan, double light, bool split) Fan(Job job, Grid g)
        {
            var box = job.Box; var d = box.Current;
            if (d?.Leads == null || d.Def.Kind != DeviceKind.CeilingFan) return (0, 0, false);
            var n = Grid.BoxNode(d.Leads.Wire("N"));
            double fan = g.Volts(Grid.BoxNode(d.Leads.Wire("H")), n), light = g.Volts(Grid.BoxNode(d.Leads.Wire("L")), n);
            var line = box.Line;
            bool split = line?.Wire("R") != null && SplicedTogether(box, d.Leads.Wire("L"), line.Wire("R")) && SplicedTogether(box, d.Leads.Wire("H"), line.Wire("H"))
                && !SplicedTogether(box, d.Leads.Wire("L"), line.Wire("H"));
            return (fan, light, split);
        }

        /// <summary>A 16 V chime rings from about 9 V; much past 18 V it hammers and its coil cooks.</summary>
        public const double ChimeMin = 9, ChimeMax = 18;

        public static string Noun(DeviceKind k) => k switch
        {
            DeviceKind.Transformer => "doorbell transformer",
            DeviceKind.SmokeAlarm => "smoke alarm",
            DeviceKind.CeilingFan => "ceiling fan",
            DeviceKind.Gfci => "GFCI receptacle",
            DeviceKind.AfciReceptacle => "AFCI receptacle",
            DeviceKind.Switch => "switch",
            DeviceKind.Dimmer => "dimmer",
            DeviceKind.Disconnect => "disconnect",
            _ => "receptacle",
        };
    }

    /// <summary>What the inspector checks on a device job.</summary>
    public static class DeviceRules
    {
        static Dictionary<CodeEdition, string> Ed(string nec2023, string nec2026) =>
            new Dictionary<CodeEdition, string> { { CodeEdition.NEC2023, nec2023 }, { CodeEdition.NEC2026, nec2026 } };
        static Dictionary<CodeEdition, string> Both(string s) => Ed(s, s);

        static readonly string[] None = Array.Empty<string>();

        static bool Afci(Job j) => j.Panel.Circuits[j.Box.Circuit].Slot.Breaker.HasArcFault;
        static bool BreakerGfci(Job j) => j.Panel.Circuits[j.Box.Circuit].Slot.Breaker.HasGroundFault;

        /// <summary>Rooms where 210.8(A) wants GFCI protection on 125 V receptacles (dwelling units).</summary>
        public static bool GfciRoom(string room) =>
            room.Contains("bath") || room.Contains("Bath") || room == "Garage" || room == "Outside" || room.StartsWith("Kitchen") || room.StartsWith("Laundry") || room.StartsWith("Basement");
        /// <summary>Rooms on the 210.12(A) list for AFCI protection.</summary>
        public static bool AfciRoom(string room) =>
            !GfciRoom(room) || room.StartsWith("Kitchen") || room.StartsWith("Laundry");

        public static readonly List<Rule> All = new List<Rule>
        {
            new Rule
            {
                Id = "work-order", Title = "The device the work order asks for", Sections = Both("work order"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null) return new[] { $"The work order is for a new {BoxCheck.Noun(b.Want)}, and the old device is still here." };
                    bool ok = b.Want switch
                    {
                        DeviceKind.Receptacle => d.Def.IsReceptacle,
                        DeviceKind.Gfci => d.Def.Kind == DeviceKind.Gfci,
                        DeviceKind.Dimmer => d.Def.Kind == DeviceKind.Dimmer,
                        DeviceKind.Switch => d.Def.IsSwitch,
                        _ => d.Def.Kind == b.Want,
                    };
                    return ok ? None : new[] { $"The work order asks for a {BoxCheck.Noun(b.Want)}. A {d.Def.Short} is installed." };
                },
            },
            new Rule
            {
                Id = "customer-choice", Title = "The color and style the customer asked for", Sections = Both("customer's request"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || (b.WantColor == null && b.WantDecora == null)) return None;
                    var o = new List<string>();
                    if (b.WantColor != null && d.Def.Color != b.WantColor)
                        o.Add($"The customer asked for {PanelGame.Core.Devices.ColorName(b.WantColor)}. The new {BoxCheck.Noun(b.Want)} is {PanelGame.Core.Devices.ColorName(d.Def.Color)}.");
                    if (b.WantDecora.HasValue && d.Def.IsReceptacle && d.Def.Decora != b.WantDecora.Value)
                        o.Add(b.WantDecora.Value ? "The customer asked for a decorator (rectangular face) receptacle." : "The customer asked for a standard duplex receptacle, not a decorator.");
                    if (b.WantColor != null && b.PlateOn && b.PlateColor != b.WantColor)
                        o.Add($"The plate is {PanelGame.Core.Devices.ColorName(b.PlateColor)}: the customer wants {PanelGame.Core.Devices.ColorName(b.WantColor)} to match. Put a new plate on.");
                    return o.ToArray();
                },
            },
            new Rule
            {
                Id = "receptacle-secured", Title = "Receptacle screwed in, plate on", Sections = Ed("406.5, 406.6", "406.14, 406.16"),
                Check = j =>
                {
                    var d = j.Box.Current;
                    if (d == null || !d.Def.IsReceptacle) return None;
                    if (!d.InBox) return new[] { $"The {d.Name} is hanging out of the box. Fold the wires in and screw it to the box." };
                    if (!j.Box.PlateOn) return new[] { "There's no plate on the receptacle: live terminals are exposed." };
                    return None;
                },
            },
            new Rule
            {
                Id = "switch-secured", Title = "Switch screwed in, plate on", Sections = Ed("404.9(A), 404.10(B)", "406.40(A)"),
                Check = j =>
                {
                    var d = j.Box.Current;
                    if (d == null || !d.Def.IsSwitch) return None;
                    if (!d.InBox) return new[] { $"The {d.Name} is hanging out of the box. Fold the wires in and screw it to the box." };
                    if (!j.Box.PlateOn) return new[] { "There's no plate on the switch." };
                    return None;
                },
            },
            new Rule
            {
                Id = "disconnect-closed", Title = "Disconnect mounted and its cover closed", Sections = Both("110.12(A), 110.27(A)"),
                Check = j =>
                {
                    var d = j.Box.Current;
                    if (d == null || !d.Def.HasLugs) return None;
                    return j.Box.PlateOn ? None : new[] { $"The {BoxDevice.Noun(d.Def)}'s cover is open: its live lugs are exposed." };
                },
            },
            new Rule
            {
                Id = "ac-disconnect", Title = "A/C disconnect: rated for the unit, fused per its nameplate", Sections = Both("440.12(A), 440.22, 110.3(B)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (b.Site != "ac" || d == null || d.Def.Kind != DeviceKind.Disconnect) return None;
                    var o = new List<string>();
                    double rla = b.UnitMca / 1.25;
                    if (d.Def.Amps < 1.15 * rla) o.Add($"The {d.Def.Short} is too small: an A/C disconnect has to be rated at least 115% of the compressor's load ({1.15 * rla:0.#} A here).");
                    if (b.WantFused && !d.Def.Fusible) o.Add("The work order asks for a fusible disconnect, fused at the unit per its nameplate.");
                    if (d.Def.Fusible)
                    {
                        if (d.Fuses[0] == 0 || d.Fuses[1] == 0) o.Add("A fuse clip is empty: that leg of the condenser gets no power.");
                        else
                        {
                            if (d.Fuses[0] != d.Fuses[1]) o.Add($"The two fuses don't match ({d.Fuses[0]} A and {d.Fuses[1]} A).");
                            int hi = Math.Max(d.Fuses[0], d.Fuses[1]), lo = Math.Min(d.Fuses[0], d.Fuses[1]);
                            if (hi > b.UnitMocp) o.Add($"{hi} A fuses are bigger than the nameplate's MAX FUSE of {b.UnitMocp} A.");
                            if (lo < b.UnitMca) o.Add($"{lo} A fuses are smaller than the unit's minimum circuit ampacity ({b.UnitMca:0.#} A): they'll blow when the compressor starts.");
                        }
                    }
                    return o;
                },
            },
            new Rule
            {
                Id = "weather-resistant", Title = "Weather-resistant receptacle outdoors", Sections = Both("406.9(A), 406.9(B)(1)"),
                Check = j =>
                {
                    var d = j.Box.New;
                    return j.Box.Outdoor && d != null && d.Def.IsReceptacle && !d.Def.WeatherResistant
                        ? new[] { "Receptacles outdoors have to be weather-resistant (WR on the face). This one is an indoor receptacle." }
                        : None;
                },
            },
            new Rule
            {
                Id = "in-use-cover", Title = "Wet location: extra-duty in-use cover", Sections = Both("406.9(B)(1)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (!b.Outdoor || !b.Wet || d == null || !d.Def.IsReceptacle || !b.PlateOn) return None;
                    string cover = b.NewPlateId != null ? PanelGame.Core.Devices.BaseOf(b.NewPlateId) : "old flat";
                    return cover == "cover-inuse" ? None
                        : new[] { "Out in the weather, a 15 or 20 A receptacle needs an extra-duty in-use (bubble) cover that stays weatherproof with a cord plugged in. A flat flip-lid cover is only for damp locations." };
                },
            },
            new Rule
            {
                Id = "sub-feeder", Title = "Subpanel feeder: four wires, sized for its breaker, on the right lugs", Sections = Both("215.2(A), 240.4(B), 310.16, 215.6"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || d.Def.Kind != DeviceKind.LoadCenter) return None;
                    var o = new List<string>();
                    var f = b.Line;
                    int amps = j.Panel.Circuits[b.Circuit].Slot.Breaker.Amps;
                    if (f.Wire("G") == null)
                    {
                        o.Add("The feeder is still the old 3-wire cable. A subpanel needs a 4-wire feeder: two hots, an insulated neutral and a separate equipment ground. Pull new SER.");
                        return o;
                    }
                    if (!Sub.FeederOk(f.Awg, f.Aluminum, amps)) o.Add($"The {f.Awg} AWG {(f.Aluminum ? "aluminum " : "")}feeder is good for {Sub.Ampacity(f.Awg, f.Aluminum)} A, on a {amps} A breaker in the main panel.");
                    bool lugs = Connected(b, f.Wire("H"), d.T("L1")) && Connected(b, f.Wire("H2"), d.T("L2")) || Connected(b, f.Wire("H"), d.T("L2")) && Connected(b, f.Wire("H2"), d.T("L1"));
                    if (!lugs) o.Add("The feeder's two hots aren't on the main lugs (L1 and L2).");
                    if (!Connected(b, f.Wire("N"), d.T("NL"))) o.Add("The feeder's neutral isn't on the panel's neutral lug.");
                    if (!Connected(b, f.Wire("G"), d.T("GB"))) o.Add("The feeder's bare ground isn't on the ground bar.");
                    if (d.Def.Amps < amps) o.Add($"A {d.Def.Amps} A panel on a {amps} A feeder breaker.");
                    return o;
                },
            },
            new Rule
            {
                Id = "sub-isolated", Title = "Subpanel: neutrals isolated from the grounds, no bonding screw", Sections = Both("250.24(A)(5), 250.142(B), 408.40"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || d.Def.Kind != DeviceKind.LoadCenter) return None;
                    var o = new List<string>();
                    if (d.Bonded) o.Add("The green bonding screw is in: it ties the neutral bar to the can. In a subpanel the neutral is bonded only back at the service, so take it out.");
                    int g = d.T("NB").Landed.Concat(d.T("NL").Landed).Count(w => w.Role == ConductorRole.Ground);
                    if (g > 0) o.Add($"{g} ground wire{(g > 1 ? "s are" : " is")} on the neutral bar. In a subpanel the grounds go on the ground bar.");
                    int n = d.T("GB").Landed.Count(w => w.Role == ConductorRole.Neutral);
                    if (n > 0) o.Add($"{n} neutral{(n > 1 ? "s are" : " is")} on the ground bar. Neutrals go on the isolated neutral bar.");
                    return o;
                },
            },
            new Rule
            {
                Id = "sub-breakers", Title = "Each circuit on a breaker that protects its wire", Sections = Both("240.4(D), 240.15(B), 408.4(A)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || d.Def.Kind != DeviceKind.LoadCenter) return None;
                    var o = new List<string>();
                    foreach (var c in b.Branches)
                    {
                        var hots = c.Wires.Where(w => DeviceBox.Which(w).StartsWith("H")).ToList();
                        var defs = hots.Select(w => w.LandedOn != null && d.Terminals.Contains(w.LandedOn) ? Sub.BreakerAt(d, Sub.SpaceOf(w.LandedOn)) : null).ToList();
                        if (defs.Any(x => x == null)) { o.Add($"\"{c.Label}\": a hot isn't on a breaker."); continue; }
                        int max = c.Awg >= 14 ? 15 : c.Awg == 12 ? 20 : c.Awg == 10 ? 30 : c.Awg == 8 ? 40 : 55;
                        if (defs[0].Amps > max) o.Add($"\"{c.Label}\" is {c.Awg} AWG on a {defs[0].Amps} A breaker: {max} A is the most that wire takes.");
                        if (c.TwoHots)
                        {
                            int s0 = Sub.TopSpace(d, Sub.SpaceOf(hots[0].LandedOn)), s1 = Sub.TopSpace(d, Sub.SpaceOf(hots[1].LandedOn));
                            if (!defs[0].TwoPole || s0 != s1 || hots[0].LandedOn == hots[1].LandedOn) o.Add($"\"{c.Label}\" is a 240 V circuit: its two hots go on the two poles of one 2-pole breaker.");
                        }
                        else if (defs[0].TwoPole) o.Add($"\"{c.Label}\" is a 120 V circuit on one pole of a 2-pole breaker. Use a single-pole breaker.");
                        if (c.Wire("N") is Conductor nw && nw.LandedOn != d.T("NB")) o.Add($"\"{c.Label}\": the white isn't on the neutral bar.");
                        if (c.Wire("G") is Conductor gw && gw.LandedOn != d.T("GB") && gw.LandedOn != d.T("NB")) o.Add($"\"{c.Label}\": the ground isn't on the ground bar.");
                    }
                    if (!b.DirectoryDone) o.Add("The circuit directory on the door is blank. Label every breaker (408.4(A)).");
                    return o;
                },
            },
            new Rule
            {
                Id = "meter-socket", Title = "Meter socket: line on top, load on the bottom, neutrals and the GEC on the neutral block", Sections = Both("230.66, 250.24(A), 110.3(B)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || d.Def.Kind != DeviceKind.MeterSocket) return None;
                    var o = new List<string>();
                    bool On(BoxCable c, string a, string z) => c != null && (Connected(b, c.Wire("H"), d.T(a)) && Connected(b, c.Wire("H2"), d.T(z)) || Connected(b, c.Wire("H"), d.T(z)) && Connected(b, c.Wire("H2"), d.T(a)));
                    if (!On(b.Line, "L1", "L2")) o.Add("The SEU from the weatherhead isn't on the LINE lugs at the top of the socket. Line on the bottom puts the meter's jaws in backwards and the load lugs stay live with the meter pulled.");
                    if (!On(b.Load, "T1", "T2")) o.Add("The service conductors to the disconnect aren't on the LOAD lugs at the bottom.");
                    foreach (var c in new[] { b.Line, b.Load })
                        if (c != null && !Connected(b, c.Wire("N"), d.T("NB"))) o.Add($"The {(c == b.Line ? "drop side" : "load side")} SEU's bare neutral isn't on the neutral lug block.");
                    var gec = b.GecCable?.Wire("G");
                    if (gec != null && !Connected(b, gec, d.T("NB"))) o.Add("The grounding electrode conductor to the ground rods isn't landed on the neutral (250.24(A)).");
                    if (d.Def.Amps < 200) o.Add("The work order calls for a 200 A meter socket.");
                    if (!b.MeterIn) o.Add("The meter isn't in the socket.");
                    return o;
                },
            },
            new Rule
            {
                Id = "drop-taps", Title = "Service drop re-tapped with listed insulated connectors", Sections = Both("110.14(B), 230.81"),
                Check = j =>
                {
                    var b = j.Box;
                    if (b.Place != BoxPlace.Service) return None;
                    var miss = new[] { "H", "H2", "N" }.Where(w => !b.DropTapped.Contains(w)).ToList();
                    return miss.Count == 0 ? None : new[] { $"The service drop isn't tapped back on at the weatherhead ({string.Join(", ", miss.Select(w => w == "N" ? "neutral" : "a leg"))})." };
                },
            },
            new Rule
            {
                Id = "ats-terminals", Title = "Transfer switch: utility, generator and load on the right lugs", Sections = Both("702.5, 110.3(B)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || d.Def.Kind != DeviceKind.TransferSwitch) return None;
                    var o = new List<string>();
                    bool On(BoxCable c, string a, string z) => c != null && (Connected(b, c.Wire("H"), d.T(a)) && Connected(b, c.Wire("H2"), d.T(z)) || Connected(b, c.Wire("H"), d.T(z)) && Connected(b, c.Wire("H2"), d.T(a)));
                    if (!On(b.Line, "N1", "N2")) o.Add("The feed from the main panel isn't on the UTILITY lugs (N1, N2).");
                    if (!On(b.GenCable, "E1", "E2")) o.Add("The generator's feeder isn't on the GENERATOR lugs (E1, E2). Wired backwards, the generator can backfeed the utility side.");
                    if (!On(b.Load, "T1", "T2")) o.Add("The essential-loads panel isn't on the LOAD lugs (T1, T2).");
                    foreach (var c in new[] { b.Line, b.GenCable, b.Load })
                        if (c != null && !Connected(b, c.Wire("N"), d.T("NB"))) o.Add($"The {c.What}'s white neutral isn't on the transfer switch's neutral bar.");
                    return o;
                },
            },
            new Rule
            {
                Id = "ats-rating", Title = "Transfer switch rated for the generator", Sections = Both("110.3(B), 702.5"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    return d != null && d.Def.Kind == DeviceKind.TransferSwitch && d.Def.Amps < b.GenBreaker
                        ? new[] { $"The {d.Def.Short} is smaller than the generator's {b.GenBreaker} A output breaker." }
                        : None;
                },
            },
            new Rule
            {
                Id = "doorbell-transformer", Title = "Doorbell transformer matches the chime and the doorbell", Sections = Both("110.3(B)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || d.Def.Kind != DeviceKind.Transformer) return None;
                    var o = new List<string>();
                    if (d.Def.SecVolts != 16) o.Add($"The chime is listed for a 16 V transformer. A {d.Def.SecVolts:0} V one overdrives its coil.");
                    if (b.VideoDoorbell && d.Def.VA < 30) o.Add($"The video doorbell's instructions call for 16 V at 30 VA or more. The {d.Def.Short} is too small.");
                    return o;
                },
            },
            new Rule
            {
                Id = "class2-separation", Title = "Class 2 bell wire kept apart from the 120 V wiring", Sections = Ed("725.136(A)", "725.136(A)"),
                Check = j =>
                {
                    var b = j.Box;
                    if (b.Place != BoxPlace.Doorbell) return None;
                    var o = new List<string>();
                    foreach (var w in b.CableWires.Where(w => b.CableOf(w).Role == CableRole.Bell && w.LandedOn != null && !b.OutsideBox(w.LandedOn)))
                        o.Add($"The {w.Color} bell wire is spliced in with the 120 V wiring. Bell wire lands only on the transformer's low-voltage screws, outside the box.");
                    foreach (var w in b.Wires.Where(w => b.CableOf(w)?.Role != CableRole.Bell && w.LandedOn != null && b.OutsideBox(w.LandedOn)))
                        o.Add($"A 120 V {w.Color} wire is on the transformer's {w.LandedOn.Label}: that puts line voltage on the doorbell wiring.");
                    return o;
                },
            },
            new Rule
            {
                Id = "smoke-alarm", Title = "Smoke alarm powered, interconnected and the right kind", Sections = Both("110.3(B), IRC R314.4, R315"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (b.Place != BoxPlace.SmokeAlarm || d == null || d.Def.Kind != DeviceKind.SmokeAlarm) return None;
                    var o = new List<string>();
                    var g = BoxCheck.Live(j);
                    var (powered, fried, linked) = BoxCheck.Smoke(j, g);
                    if (fried) o.Add("The red interconnect lead is spliced to a hot: it puts 120 V on every alarm's interconnect terminal. Red goes only with the reds.");
                    if (!powered) o.Add("The alarm has no 120 V on its harness: a hardwired alarm must run from the house wiring, with its battery as the backup (IRC R314.6).");
                    if (!linked) o.Add($"The alarm isn't interconnected: its red lead has to be spliced with the red of both cables, so when one alarm sounds all {b.Alarms} do (IRC R314.4).");
                    if (b.WantCo && !d.Def.Co) o.Add("The house has an attached garage: the alarm outside the bedrooms has to detect carbon monoxide too (IRC R315). Put up a combination smoke and CO alarm.");
                    if (!b.PlateOn) o.Add("The alarm isn't twisted onto its mounting plate: it's hanging on its harness.");
                    return o;
                },
            },
            new Rule
            {
                Id = "fan-box", Title = "Ceiling fan hung from a box listed for fan support", Sections = Ed("314.27(C), 422.18", "314.27(C), 422.18"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (b.Place != BoxPlace.CeilingFan || d == null || d.Def.Kind != DeviceKind.CeilingFan || b.FanRated) return None;
                    return new[] { $"The {d.Def.Inches} in fan hangs from a light-duty pancake box that isn't marked for fan support. A ceiling fan has to be supported by a box listed and marked \"acceptable for fan support\" (314.27(C)): swap it for a fan brace and fan-rated box." };
                },
            },
            new Rule
            {
                Id = "ceiling-fan", Title = "Ceiling fan and its light kit wired to the switches", Sections = Both("110.3(B), 404.2"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (b.Place != BoxPlace.CeilingFan || d == null || d.Def.Kind != DeviceKind.CeilingFan) return None;
                    var o = new List<string>();
                    var (fan, light, split) = BoxCheck.Fan(j, BoxCheck.Live(j));
                    if (fan < 100) o.Add($"The fan motor gets {fan:0} V: its black lead goes to the switched black.");
                    if (light < 100) o.Add($"The light kit gets {light:0} V: its blue lead goes to a switched hot (the red with 14/3, in with the blacks with 14/2).");
                    if (b.TwoSwitches && fan >= 100 && light >= 100 && !split) o.Add("The room has two switches and 14/3 to the fan: the work order wants the fan on one and the light on the other. Black to black, blue to red.");
                    if (!b.PlateOn) o.Add("The fan's canopy is hanging down the downrod: the splices are showing. Push it up and screw it to the bracket.");
                    return o;
                },
            },
            new Rule
            {
                Id = "jbox-cover", Title = "Junction box closed with its cover", Sections = Both("314.25, 314.28(C)"),
                Check = j => j.Box.Place == BoxPlace.Doorbell && !j.Box.PlateOn ? new[] { "The junction box is open: put its blank cover back on over the splices." } : None,
            },
            new Rule
            {
                Id = "box-ends", Title = "Every conductor in the box terminated", Sections = Both("110.14(B), 110.12"),
                Check = j => j.Box.LooseEnds.Select(w => $"A {w.Color} {(w.Mate != null ? "pigtail's" : "wire's")} bare end is loose in the box. Land it, splice it, or cap it with a wire nut."),
            },
            new Rule
            {
                Id = "one-per-screw", Title = "One wire per device screw", Sections = Both("110.3(B)"),
                Check = j => j.Box.Devices.SelectMany(d => d.Terminals).Where(t => t.Ports > 0 && t.Landed.Count > t.Ports)
                    .Select(t => $"The {t.Label} has {t.Landed.Count} wires under it, and it's listed for {(t.Ports == 1 ? "one" : t.Ports.ToString())}. Splice them with a pigtail."),
            },
            new Rule
            {
                Id = "box-tight", Title = "Screws, lugs and splices tight", Sections = Both("110.14, 110.14(D)"),
                Check = j =>
                {
                    var msgs = new List<string>();
                    foreach (var t in j.Box.Terminals.Where(t => t.Landed.Count > 0))
                    {
                        var d = j.Box.DeviceOf(t);
                        if (d != null && d.Old) continue;   // the old device is coming out
                        if (t.PushIn) msgs.Add($"A wire is pushed into the back-stab hole at the {t.Label}. Land it under the screw.");
                        else if (d != null && d.Def.HasLugs && !t.Torqued)
                            msgs.Add($"The {t.Label} wasn't torqued to the value on the {BoxDevice.Noun(d.Def)}'s label.");
                        else if (!t.Tight) msgs.Add($"The {t.Label} is loose.");
                    }
                    return msgs;
                },
            },
            new Rule
            {
                Id = "polarity", Title = "Hot on brass, neutral on silver", Sections = Both("200.11"),
                Check = j =>
                {
                    var d = j.Box.New;
                    if (d == null || !d.Def.IsReceptacle) return None;
                    var g = BoxCheck.Live(j);
                    var (hot, neutral) = BoxCheck.FaceToGround(g, d);
                    return neutral > 60 && hot < 30
                        ? new[] { "Reversed polarity: the hot is on the silver (neutral) side. The wide slot and a lamp's socket shell are live." }
                        : None;
                },
            },
            new Rule
            {
                Id = "device-ground", Title = "Device connected to the equipment ground", Sections = Ed("250.146, 404.9(B), 250.8", "250.146, 406.40(B), 250.8"),
                Check = j =>
                {
                    var d = j.Box.New;
                    if (d == null || d.Def.Kind == DeviceKind.MeterSocket || d.Def.Kind == DeviceKind.LoadCenter) return None;   // see sub-isolated; the meter socket is bonded through its neutral block: see meter-socket
                    if (d.Def.Kind == DeviceKind.SmokeAlarm) return None;   // no ground lead: the grounds splice together (see ground-splice)
                    if (d.Def.Kind == DeviceKind.Transformer || d.Def.Kind == DeviceKind.CeilingFan)
                    {
                        var lg = d.Leads.Wire("G"); var cg = j.Box.Line?.Wire("G");
                        return cg != null && !BoxCheck.SplicedTogether(j.Box, lg, cg) ? new[] { $"The {BoxDevice.Noun(d.Def)}'s green lead isn't spliced to the circuit's bare ground." } : None;
                    }
                    var g = Grid.Build(j, new PowerState { MainOn = false });
                    double r = g.Ohms(Grid.FaceNodes(d).g, Grid.GroundBar);
                    if (d.Def.HasLugs)
                    {
                        var msgs = new List<string>();
                        string what = BoxDevice.Noun(d.Def);
                        if (r > 2) msgs.Add($"The {what}'s metal can isn't bonded: land the circuit's bare ground on its ground bar.");
                        var whipG = j.Box.Load?.Wire("G");
                        if (whipG != null && !Connected(j.Box, whipG, d.T("GB"))) msgs.Add($"The {(j.Box.Load.Whip ? "whip's green" : "load cable's bare")} ground isn't on the {what}'s ground bar, so the {j.Box.Appliance} isn't grounded.");
                        var genG = j.Box.GenCable?.Wire("G");
                        if (genG != null && !Connected(j.Box, genG, d.T("GB"))) msgs.Add("The generator feeder's bare ground isn't on the ground bar, so the generator's frame isn't grounded.");
                        return msgs;
                    }
                    return r > 2 ? new[] { $"The {d.Name}'s green screw isn't connected to the equipment ground." } : None;
                },
            },
            new Rule
            {
                Id = "ground-splice", Title = "Grounds spliced so the device can come out", Sections = Both("250.148(B)"),
                Check = j =>
                {
                    var b = j.Box;
                    var grounds = b.Cables.Select(c => c.Wire("G")).Where(w => w != null).ToList();
                    if (grounds.Count < 2 || b.Place == BoxPlace.Disconnect || b.Place == BoxPlace.Subpanel) return None;
                    for (int i = 1; i < grounds.Count; i++)
                        if (!BoxCheck.SplicedTogether(b, grounds[0], grounds[i]))
                            return new[] { "The grounds of the two cables only meet on the device. Splice them together with a pigtail to the green screw, so taking the device out doesn't break the ground to the outlets past it." };
                    return None;
                },
            },
            new Rule
            {
                Id = "tamper-resistant", Title = "Tamper-resistant receptacle", Sections = Ed("406.4(D)(5), 406.12", "406.12(D)(5), 406.26"),
                Check = j =>
                {
                    var d = j.Box.New;
                    return d != null && d.Def.IsReceptacle && !d.Def.TamperResistant
                        ? new[] { "Receptacles in a house have to be tamper-resistant, replacements included. This one isn't (no TR on its face)." }
                        : None;
                },
            },
            new Rule
            {
                Id = "receptacle-rating", Title = "Receptacle rating fits the circuit", Sections = Both("210.21(B)(3)"),
                Check = j =>
                {
                    var d = j.Box.New;
                    int amps = j.Panel.Circuits[j.Box.Circuit].Slot.Breaker.Amps;
                    return d != null && d.Def.IsReceptacle && d.Def.Amps > amps
                        ? new[] { $"A {d.Def.Amps} A receptacle on a {amps} A circuit: a 15 A circuit takes 15 A receptacles only." }
                        : None;
                },
            },
            new Rule
            {
                Id = "gfci-replacement", Title = "Replacement receptacle GFCI protected", Sections = Ed("406.4(D)(3), 210.8(A)", "406.12(D)(3), 210.8(A)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || !d.Def.IsReceptacle || !GfciRoom(b.Room) || BreakerGfci(j)) return None;
                    if (d.Def.Kind == DeviceKind.Gfci) return None;   // a GFCI wired backwards is caught by "line-load"
                    var c = j.Panel.Circuits[b.Circuit];
                    if (c.Gfci && b.Place != BoxPlace.GfciHead) return None;   // protected by the GFCI at the head of the circuit
                    return new[] { $"Receptacles in the {b.Room.ToLowerInvariant()} need GFCI protection, and a replacement has to have it too. Nothing protects this one." };
                },
            },
            new Rule
            {
                Id = "gfci-downstream", Title = "Outlets past the GFCI on its LOAD side", Sections = Both("210.8(A)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || d.Def.Kind != DeviceKind.Gfci || !b.ProtectDownstream || b.Load == null) return None;
                    var g = BoxCheck.Live(j);
                    if (!BoxCheck.CanReset(g, d)) return None;   // wired backwards: see line-load
                    // trip it: whatever is protected goes dead
                    bool was = d.Tripped;
                    d.Tripped = true;
                    double v = BoxCheck.Downstream(Grid.Build(j, new PowerState()), j);
                    d.Tripped = was;
                    return v > 60
                        ? new[] { $"The receptacles past this one in the {b.Room.ToLowerInvariant()} stay live when the GFCI trips: they're fed from LINE. Land the cable that goes on to them on the LOAD terminals." }
                        : None;
                },
            },
            new Rule
            {
                Id = "line-load", Title = "Supply on the LINE terminals", Sections = Both("110.3(B), 404.6(C)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null) return None;
                    if (d.Def.Protective)
                    {
                        var g = BoxCheck.Live(j, reset: false);
                        if (BoxCheck.CanReset(g, d)) return None;
                        // no power on LINE: is the supply on LOAD?
                        double onLoad = g.Volts(Grid.NodeOf(d.T("OH")), Grid.NodeOf(d.T("ON")));
                        return onLoad > 90
                            ? new[] { $"Line and load are reversed: the supply from the panel is on the LOAD terminals. The {d.Name} won't reset, and its face is dead." }
                            : None;
                    }
                    if (d.Def.Kind == DeviceKind.Disconnect)
                    {
                        var g = BoxCheck.Live(j, handleOn: false);
                        double t1 = Math.Abs(g.V(Grid.NodeOf(d.T("T1")))), t2 = Math.Abs(g.V(Grid.NodeOf(d.T("T2"))));
                        return t1 > 60 || t2 > 60
                            ? new[] { $"The supply is on the LOAD lugs (T1, T2). With the handle OFF, the blades and the {j.Box.Appliance}'s wires are still live. The panel's circuit lands on L1 and L2." }
                            : None;
                    }
                    return None;
                },
            },
            new Rule
            {
                Id = "afci-replacement", Title = "Replacement receptacle AFCI protected", Sections = Ed("406.4(D)(4), 210.12", "406.12(D)(4), 210.12"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || !d.Def.IsReceptacle || !AfciRoom(b.Room) || Afci(j)) return None;
                    if (d.Def.Afci) return None;
                    return new[] { $"The {b.Room.ToLowerInvariant()} is on the AFCI list, so a replacement receptacle there needs AFCI protection. The circuit's breaker is a plain one: use an AFCI receptacle" + (GfciRoom(b.Room) ? " that's also a GFCI (dual function)" : "") + " (or the circuit needs an AFCI breaker)." };
                },
            },
            new Rule
            {
                Id = "switch-hot", Title = "The switch opens the hot", Sections = Ed("404.2(B)", "406.30(B)"),
                Check = j =>
                {
                    var b = j.Box; var d = b.New;
                    if (d == null || !d.Def.IsSwitch || b.LightCable == null) return None;
                    bool on = d.On;
                    d.On = false;
                    var off = Grid.Build(j, new PowerState());
                    d.On = on;
                    double socket = Math.Abs(off.V(Grid.LightNode(b.Circuit, "H")));
                    return socket > 60
                        ? new[] { "With the switch off, the light's hot wire is still live: the switch is in the neutral. Switches go in the hot (black) only." }
                        : None;
                },
            },
            new Rule
            {
                Id = "box-reidentify", Title = "White used as a hot is re-marked", Sections = Both("200.7(C)(1)"),
                Check = j => j.Box.Wires.Where(w => w.IsWhite && w.LandedOn != null && w.LandedOn.Kind == TerminalKind.DeviceHot && !w.Reidentified
                                                    && !(j.Box.DeviceOf(w.LandedOn)?.Old ?? false))
                    .Select(w => $"A white wire is landed on the {w.LandedOn.Label} as a hot but isn't marked. Wrap it with black tape."),
            },
        };

        static bool Connected(DeviceBox box, Conductor w, Terminal t)
        {
            if (w.LandedOn == t) return true;
            return t.Landed.Any(x => BoxCheck.SplicedTogether(box, w, x));
        }
    }
}
