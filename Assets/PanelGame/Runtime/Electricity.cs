// Real electricity in the game. The solved wiring (Core/Electric.cs) drives the multimeter (two probes, volts and
// ohms), the voltage pen, the clamp meter, the house lights (they dim on a bad neutral and go dark with the main off),
// GFCI receptacles you can test and reset, and the service calls.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;
using Grid = PanelGame.Core.Grid;   // not UnityEngine.Grid

namespace PanelGame
{
    /// <summary>A point a meter probe can touch that isn't a terminal or a wire end: a main lug, a feeder conductor, the can.</summary>
    public sealed class ProbePoint
    {
        public string Node;      // the network node the probe touches
        public string Tag;       // the conductor a clamp goes around (null if it isn't one)
        public string Name;
    }

    /// <summary>An existing house wire in the panel: an existing circuit's hot, second hot, neutral or ground.</summary>
    public sealed class ExistingWire
    {
        public int Circuit;      // index into Panel.Circuits
        public string Which;     // "H", "H2", "N", "G"
        public Terminal At;      // the terminal it's landed on
        public string Name;
    }

    /// <summary>A receptacle in the house or garage. Which circuit feeds it is worked out from the job's panel.</summary>
    public sealed class ReceptacleRef
    {
        public string Room;
        public int Index;        // the nth receptacle of its kind in the room
        public bool Gfci, Dryer;
    }

    public sealed partial class GameController
    {
        // ================= the solved wiring =================

        Grid power;
        bool powerDirty = true;
        int powerVersion;

        void MarkPowerDirty() => powerDirty = true;

        /// <summary>What the new circuit's device draws when nobody is running the power test: its light, its heaters
        /// (the thermostat is calling), or an EV charger's electronics with no car plugged in.</summary>
        double StandingNewLoad()
        {
            if (job.IsRepair) return 0;
            if (job.Kind == CircuitKind.EvCharger) return 10;
            if (job.DayPhases.Count == 0) return 60;
            // a dryer or range: this is the 240 V part (heater, oven); the 120 V part is below
            return job.DayPhases[0].Where(l => !job.Split || !l.Is120).Sum(l => l.Watts);
        }

        /// <summary>The 120 V part of a dryer's or range's standing load (the drum motor, the clock), hot to neutral.</summary>
        double StandingNewLoad120() =>
            job.IsRepair || !job.Split || job.DayPhases.Count == 0 ? 0 : job.DayPhases[0].Where(l => l.Is120).Sum(l => l.Watts);

        PowerState LiveState(double newWatts = -1) => new PowerState
        {
            MainOn = powered,
            BreakerOn = s => StateOf(s) == LeverState.On,
            NewLoadWatts = newWatts < 0 ? StandingNewLoad() : newWatts,
            NewLoad120Watts = StandingNewLoad120(),
        };

        /// <summary>The house's wiring solved for the switches as they are now. Rebuilt after anything changes.</summary>
        Grid Power
        {
            get
            {
                if (power == null || powerDirty)
                {
                    powerDirty = false;
                    powerVersion++;
                    power = Grid.Build(job, LiveState());
                    if (power.Tripped.Count > 0 || power.MainTripped) ApplyTrips();
                }
                return power;
            }
        }

        /// <summary>A dead short trips breakers instantly; the levers show it and the house goes dark there.</summary>
        void ApplyTrips()
        {
            foreach (var s in power.Tripped) levers[s.Primary] = LeverState.Tripped;
            if (power.MainTripped) powered = false;
            string what = power.MainTripped ? "the main breaker"
                : string.Join(" and ", power.Tripped.Select(s => s.Preexisting ? $"the \"{s.ExistingLabel}\" breaker" : "your breaker"));
            Say($"BANG! A dead short tripped {what}. Find the short before you reset it.");
            zapTime = Time.time;
            power = Grid.Build(job, LiveState());
            RefreshLevers();
        }

        void UpdatePower()
        {
            if (!powerDirty) return;
            var g = Power;
            if (g != null) UpdateHouseLights();
        }

        // ================= house lights follow the voltage =================

        readonly Dictionary<Light, float> lightBase = new Dictionary<Light, float>();

        /// <summary>Brightness of a room's lights from the voltage on their circuit: (V/120)^2, so 80 V is less than half
        /// as bright and 150 V is half again brighter. 1 when the room has no circuit in this panel.</summary>
        float RoomSupply(string room)
        {
            if (job == null || job.Panel.Circuits.Count == 0) return 1f;
            var b = job.Box;
            if (b != null && b.LightCable != null && b.Room == room)
            {
                // the switch (or dimmer) you're working on runs this light now: its own fixture, through whatever is in the box
                float lf = (float)(BoxCheck.LightVolts(Power, job) / 120.0);
                var sw = b.Current;
                float level = sw != null && sw.Def.Kind == DeviceKind.Dimmer && sw.On ? (float)sw.Level : 1f;
                return lf * lf * level;
            }
            int k = job.Panel.Circuits.FindIndex(c => c.LightRooms.Contains(room));
            if (k < 0) return 1f;
            var c0 = job.Panel.Circuits[k];
            // lights are on the line side of a GFCI receptacle, so a tripped GFCI doesn't kill them
            string h = c0.GfciTripped ? "gfciH:" + k : Grid.FarEnd(k, "H");
            string n = c0.GfciTripped ? "gfciN:" + k : Grid.FarEnd(k, "N");
            float f = (float)(Power.Volts(h, n) / 120.0);
            return f * f;
        }

        void UpdateHouseLights()
        {
            foreach (var r in rooms) ApplyRoomLight(r);
            ApplyGarageLights();
        }

        // the garage's LED shop lights are on the garage circuit too
        readonly List<Light> garageLights = new List<Light>();
        Material garageLens;
        const float GarageLightIntensity = 0.9f;
        static readonly Color GarageLensGlow = new Color(1f, 0.98f, 0.92f) * 1.8f;

        void ApplyGarageLights()
        {
            float s = Mathf.Min(RoomSupply("Garage"), 2.2f);
            bool lit = s > 0.04f;
            foreach (var l in garageLights)
            {
                if (l == null) continue;
                l.enabled = lit;
                l.intensity = GarageLightIntensity * s;
            }
            if (garageLens != null) PanelArt.SetEmission(garageLens, lit ? GarageLensGlow * s : Color.black);
        }

        /// <summary>Your flashlight comes on in the attic and crawl space, and in any room whose lights have no power.</summary>
        void UpdateFlashlight()
        {
            if (flashlight == null || player == null) return;
            bool dark = false;
            if (walkMode && level == Level.Main && !InGarage)
            {
                var p = player.position;
                foreach (var r in rooms)
                    if (r.Contains(p.x, p.z)) { dark = RoomSupply(r.Name) < 0.15f; break; }
            }
            else if (boxView && boxRoom != null) dark = RoomSupply(boxRoom.Name) < 0.15f || !boxRoom.On;
            bool on = level != Level.Main || dark;
            if (flashlight.enabled != on) flashlight.enabled = on;
            int mask = level != Level.Main ? (1 << AtticLayer) | (1 << CrawlLayer) : HouseLayers;
            if (flashlight.cullingMask != mask) flashlight.cullingMask = mask;
        }

        /// <summary>An invisible click target along a straight (axis-aligned) run of wire, so a probe or clamp can grab it.</summary>
        void WireTarget(Vector3 a, Vector3 b, float thickness, object target, string tooltip)
        {
            var go = new GameObject("Wire target");
            go.transform.SetParent(root, false);
            go.transform.localPosition = (a + b) / 2f;
            var d = b - a;
            go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Abs(d.x) + thickness, Mathf.Abs(d.y) + thickness, Mathf.Abs(d.z) + thickness);
            MakeClickable(go, target, tooltip);
        }

        void ApplyRoomLight(Room r)
        {
            float s = Mathf.Min(RoomSupply(r.Name), 2.2f);
            bool lit = r.On && s > 0.04f;
            foreach (var l in r.Lights)
            {
                if (l == null) continue;
                if (!lightBase.TryGetValue(l, out float b)) lightBase[l] = b = l.intensity;
                l.enabled = lit;
                l.intensity = b * s;
            }
            foreach (var m in r.Glow) PanelArt.SetEmission(m, lit ? m.color * 1.6f * s : Color.black);
        }

        // ================= receptacles =================

        /// <summary>Which circuit feeds this receptacle, and which hot of a shared-neutral circuit.</summary>
        (HouseCircuit c, int k, int pole) Feed(ReceptacleRef rr)
        {
            var list = job.Panel.Circuits;
            var cands = new List<int>();
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (rr.Dryer ? c.Use == CircuitUse.Dryer : c.Rooms.Contains(rr.Room) && (c.Use == CircuitUse.General || c.Use == CircuitUse.Shared))
                    cands.Add(i);
            }
            if (!rr.Dryer)
            {
                // GFCI-style receptacles are on the GFCI-protected circuits (counters, baths, laundry, garage)
                var match = cands.Where(i => list[i].Gfci == rr.Gfci).ToList();
                if (match.Count > 0) cands = match;
            }
            if (cands.Count == 0) return (null, -1, 1);
            int k = cands[rr.Index % cands.Count];
            int pole = list[k].SharedNeutral ? 1 + (rr.Index / cands.Count) % 2 : 1;
            return (list[k], k, pole);
        }

        string ReceptacleName(ReceptacleRef rr) =>
            (rr.Dryer ? "dryer receptacle" : rr.Gfci ? "GFCI receptacle" : "receptacle") + " in the " + (rr.Room.Contains("'") ? rr.Room : rr.Room.ToLowerInvariant());

        string ReceptacleTooltip(ReceptacleRef rr)
        {
            string n = ReceptacleName(rr);
            n = char.ToUpperInvariant(n[0]) + n.Substring(1);
            if (!rr.Gfci) return n + " (test it with your meter or pen)";
            var (c, _, _) = Feed(rr);
            return n + (c != null && c.GfciTripped ? ": the RESET button is popped out (empty hand presses it)" : ": empty hand presses TEST; meter or pen to test it");
        }

        /// <summary>An empty hand on a GFCI receptacle presses its buttons: RESET when it has tripped, TEST when it hasn't.</summary>
        void PressGfci(ReceptacleRef rr)
        {
            var (c, k, _) = Feed(rr);
            if (!rr.Gfci) { Say("A receptacle. Test it with your meter or pen."); return; }
            if (c == null) { Say("This GFCI isn't connected to anything in this panel."); return; }
            if (c.GfciTripped)
            {
                if (Power.Volts("gfciH:" + k, "gfciN:" + k) < 90)
                {
                    Say("You press RESET, but it won't latch: no power is reaching the GFCI. Check its breaker and the main.");
                    return;
                }
                c.GfciTripped = false;
                MarkPowerDirty();
                Say("Click. You pressed RESET and the GFCI latched. Everything it protects has power again." +
                    (job.IsRepair && job.FaultCircuit == c ? " Show the owner where it is and how to reset it." : ""));
                if (job.IsRepair && job.FaultCircuit == c) diagnosed = true;   // you found it
            }
            else
            {
                if (!Work(WorkAction.Test)) return;
                c.GfciTripped = true;
                MarkPowerDirty();
                Say("You pressed TEST: the GFCI clicks off, and everything it protects goes dead. Press RESET to bring it back.");
            }
            CheckRepairAfterPower();
        }

        // ================= meters =================

        enum MeterMode { Volts, Ohms }
        MeterMode meterMode = MeterMode.Volts;

        sealed class Probe
        {
            public string Node, Name;
            public string Across;   // the node on the other side of this wire's terminal screw, if it's a wire
            public string WireTag;  // the wire's clamp tag, for the current through that connection
        }

        Probe redProbe, blackProbe;
        ReceptacleRef meterOutlet;      // the meter's probes are in a receptacle: three readings
        BoxDevice meterOnBox;           // the meter's probes are in the slots of the receptacle in the job's box
        bool meterOnDevice;             // the meter is on the new circuit's device
        string[] clampTags;
        string clampName;
        GameObject redMarker, blackMarker;
        Vector3 lastHit;
        bool diagnosed;                 // a service call's problem showed up on your meter (or you found the GFCI)
        int ohmsVersion = -1;
        string ohmsKey;
        double ohmsCache;

        bool FineMeter => profile.Has("ohmline-multimeter");
        bool MeterHints => profile.Level(Skill.Troubleshooting) >= 2 || profile.Rank == Rank.Apprentice;

        string Fv(double v) => FineMeter ? $"{v:0.0} V" : $"{System.Math.Round(v):0} V";

        static string Fohm(double r) =>
            double.IsInfinity(r) ? "OL" : r < 10 ? $"{r:0.00} Ω" : r < 1000 ? $"{r:0.0} Ω" : r < 1e6 ? $"{r / 1000:0.00} kΩ" : $"{r / 1e6:0.0} MΩ";

        void ResetMeters()
        {
            redProbe = blackProbe = null; meterOutlet = null; meterOnBox = null; meterOnDevice = false; clampTags = null; clampName = null;
            if (redMarker != null) Destroy(redMarker);
            if (blackMarker != null) Destroy(blackMarker);
            redMarker = blackMarker = null;
        }

        /// <summary>Where a probe touching this lands in the wiring, and what to call it.</summary>
        bool ProbeOf(object target, out Probe p)
        {
            p = null;
            switch (target)
            {
                case Terminal t:
                    p = new Probe { Node = Grid.NodeOf(t), Name = TerminalName(t) };
                    return true;
                case Conductor bc when IsBoxWire(bc):
                    p = new Probe { Node = Grid.BoxNode(bc), Name = BoxWireName(bc), WireTag = BoxWireTag(bc),
                                    Across = bc.LandedOn != null ? Grid.NodeOf(bc.LandedOn) : null };
                    return true;
                case Conductor c when job.CableRun && !job.IsRepair:
                    p = new Probe { Node = Grid.NewEnd(c), Name = $"your {c.Color} wire", WireTag = "wire:" + Grid.NewEnd(c),
                                    Across = c.LandedOn != null ? Grid.NodeOf(c.LandedOn) : null };
                    return true;
                case ExistingWire w:
                    p = new Probe { Node = Grid.WireEnd(w.Circuit, w.Which), Name = w.Name, Across = Grid.NodeOf(w.At),
                                    WireTag = "wire:" + Grid.WireEnd(w.Circuit, w.Which) };
                    return true;
                case ProbePoint pp:
                    p = new Probe { Node = pp.Node, Name = pp.Name, WireTag = pp.Tag,
                                    Across = pp.Node == Grid.FeederNeutral ? Grid.NeutralBar : pp.Node == Grid.FeederGround ? Grid.GroundBar : null };
                    return true;
                case BreakerSlot s:
                    p = s.Breaker == null
                        ? new Probe { Node = Grid.Bus(s), Name = $"bus stab in space {s.Index}" }
                        : new Probe { Node = Grid.LugNode(s.Lug), Name = $"breaker terminal in space {s.Index}" };
                    return true;
                case LeverRef lr:
                    p = new Probe { Node = Grid.LugNode(lr.Slot.Lug), Name = $"breaker terminal in space {lr.Slot.Index}" };
                    return true;
            }
            return false;
        }

        static string TerminalName(Terminal t) =>
            t.Label != null ? t.Label
            : t.Id == "NL" ? "main neutral lug"
            : t.Kind == TerminalKind.BreakerLug ? $"breaker terminal in space {t.Id.Substring(1)}"
            : t.Kind == TerminalKind.NeutralBar ? $"neutral bar terminal {t.Id}" : $"ground bar terminal {t.Id}";

        /// <summary>What you find when you put a screwdriver on the bad connection of a service call.</summary>
        string LooseFound(Terminal t, bool torque)
        {
            string did = torque ? "torqued it to the label value" : "snugged it down";
            if (t.LooseOhms > 1e5)
                return $"The wire had slipped out from under the {TerminalName(t)}. You pushed it back under the screw and {did}.";
            if (t == job.Panel.MainNeutralLug)
                return $"Found it: the main neutral lug was loose, and the set screw turned almost a full turn before it bit. The conductor's end is dark from heat. You {did}.";
            return $"Found it: the screw on the {TerminalName(t)} turned half a turn before it bit, and the insulation next to it is browned from heat. You {did}.";
        }

        void MeterClick(object target)
        {
            if (target is ReceptacleRef rr)
            {
                ResetMeters();
                meterOutlet = rr;
                Work(WorkAction.Test);
                NoteOutletDiagnosis(rr);
                Say($"Probes in the {ReceptacleName(rr)}. Read the meter at the top of the screen.");
                return;
            }
            if (target is BoxPart bp)
            {
                var bd = bp.Device ?? job.Box?.Current;
                if ((bp.What == "face" || bp.What == "plate") && bd != null && bd.Def.IsReceptacle)
                {
                    ResetMeters();
                    meterOnBox = bd;
                    Work(WorkAction.Test);
                    Say($"Probes in the {bd.Name}'s slots. Read the meter at the top of the screen.");
                    return;
                }
                Say("Put the probes on a screw or a wire's end (take the cover off first), or in a receptacle's slots.");
                return;
            }
            if (target as string == "device" || target as string == "charger")
            {
                ResetMeters();
                meterOnDevice = true;
                Work(WorkAction.Test);
                Say($"Probes on the {job.Device}'s terminals. Read the meter at the top of the screen.");
                return;
            }
            if (!ProbeOf(target, out var p))
            {
                Say("Touch the probes to a terminal screw, a wire, a lug, a bus stab or the can, or put them in a receptacle.");
                return;
            }
            meterOutlet = null; meterOnDevice = false; clampTags = null;
            if (redProbe == null || blackProbe != null)
            {
                redProbe = p; blackProbe = null;
                if (blackMarker != null) { Destroy(blackMarker); blackMarker = null; }
                redMarker = PlaceMarker(redMarker, new Color(0.85f, 0.08f, 0.06f));
                Say($"Red probe on the {p.Name}. Now touch the black probe to a second point.");
            }
            else
            {
                blackProbe = p;
                blackMarker = PlaceMarker(blackMarker, new Color(0.05f, 0.05f, 0.05f));
                Work(WorkAction.Test);
                NoteProbeDiagnosis();
                Say($"Black probe on the {p.Name}. Read the meter at the top of the screen. Click again to move the red probe.");
            }
        }

        GameObject PlaceMarker(GameObject old, Color c)
        {
            if (old != null) Destroy(old);
            var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            m.name = "Probe tip";
            m.transform.SetParent(root, false);
            m.transform.position = lastHit;
            m.transform.localScale = Vector3.one * 0.007f;
            m.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(c, 0f, 0.6f);
            NoCollider(m);
            return m;
        }

        void ClampClick(object target)
        {
            string[] tags = null; string name = null;
            switch (target)
            {
                case ExistingWire w: tags = new[] { "wire:" + Grid.WireEnd(w.Circuit, w.Which) }; name = w.Name; break;
                case Conductor bc when IsBoxWire(bc): tags = new[] { BoxWireTag(bc) }; name = "the " + BoxWireName(bc); break;
                case Conductor c when job.CableRun && !job.IsRepair: tags = new[] { "wire:" + Grid.NewEnd(c) }; name = $"your {c.Color} wire"; break;
                case ProbePoint p when p.Tag != null: tags = new[] { p.Tag }; name = p.Name; break;
                case string s when s == "knockout" && job.CableRun && !job.IsRepair:
                    tags = job.Cable.Conductors.Select(c => "wire:" + Grid.NewEnd(c)).ToArray();
                    name = "your whole cable (every conductor together)";
                    break;
            }
            if (tags == null)
            {
                Say("Close the clamp's jaws around one conductor: an existing wire in the gutter, one of your wires, an incoming feeder conductor, or your whole cable where it comes in.");
                return;
            }
            ResetMeters();
            clampTags = tags; clampName = name;
            Work(WorkAction.Test);
            if (job.IsRepair && job.FaultCircuit != null && target is ExistingWire ew && ew.Circuit == job.Panel.Circuits.IndexOf(job.FaultCircuit)
                && job.FaultTerminal != null && !job.FaultTerminal.Tight) diagnosed = true;
            Say($"Clamp around {name}. Read it at the top of the screen.");
        }

        void PenClick(object target)
        {
            Work(WorkAction.Test);
            string node; string what;
            bool groundedConductor = false;
            if (target is ReceptacleRef rr)
            {
                var (c, k, pole) = Feed(rr);
                if (c == null) { Say("The pen stays quiet. This receptacle isn't fed from this panel."); return; }
                node = Grid.FarEnd(k, pole == 2 ? "H2" : "H");
                what = "the receptacle's hot slot";
            }
            else if (target as string == "device" || target as string == "charger") { node = Grid.NewFar(job.ActiveHot ?? job.Cable.Hot); what = $"the {job.Device}'s hot terminal"; }
            else if (target is BoxPart bp)
            {
                var bd = bp.Device ?? job.Box?.Current;
                if (bd == null || bp.What == "box" || bp.What == "jbox" || bp.What == "mount") { Say("Hold the pen against a wire, a screw or a receptacle's slot."); return; }
                if (bd.Def.IsReceptacle) { node = Grid.FaceNodes(bd).h; what = $"the {bd.Name}'s hot slot"; }
                else
                {
                    // a switch or a disconnect: the pen picks up whichever of its hot terminals is live
                    var g0 = Power;
                    node = bd.Terminals.Where(t => t.Kind == TerminalKind.DeviceHot).Select(Grid.NodeOf).OrderByDescending(x => System.Math.Abs(g0.V(x))).First();
                    what = "the " + bd.Name;
                }
            }
            else if (ProbeOf(target, out var p))
            {
                node = p.Node; what = "the " + p.Name;
                groundedConductor = target is ExistingWire w ? w.Which == "N" || w.Which == "G"
                    : target is Terminal t ? t.Kind == TerminalKind.NeutralBar || t.Kind == TerminalKind.GroundBar || t.Kind == TerminalKind.DeviceNeutral || t.Kind == TerminalKind.DeviceGround
                    : target is Conductor cd ? cd.Role != ConductorRole.Hot
                    : target is ProbePoint pp && (pp.Node == Grid.FeederNeutral || pp.Node == Grid.FeederGround || pp.Node == Grid.Can);
            }
            else { Say("Hold the pen against a wire, a terminal or a receptacle."); return; }
            double v = System.Math.Abs(Power.V(node));
            if (v > 40)
                Say($"The pen beeps and flashes red on {what}: LIVE." + (groundedConductor
                    ? " That's a neutral or ground, and it shouldn't be live: something upstream is open or loose."
                    : " You can work it hot, but one slip will zap you. Turning it off is safest."));
            else Say($"The pen stays quiet on {what}: no voltage. Test before touch, every time.");
        }

        // ---- service call diagnosis: did your meter show the problem? ----

        void NoteOutletDiagnosis(ReceptacleRef rr)
        {
            if (!job.IsRepair || diagnosed) return;
            var (c, k, pole) = Feed(rr);
            if (c == null) return;
            var (hn, hg, ng) = Power.Receptacle(k, pole);
            bool abnormal = !Diagnose.Normal(hn) || hg < 100 || ng > 10;
            if (abnormal && (c == job.FaultCircuit || job.FaultCircuit == null)) diagnosed = true;
        }

        void NoteProbeDiagnosis()
        {
            if (!job.IsRepair || diagnosed || redProbe == null || blackProbe == null) return;
            if (!Power.Has(redProbe.Node) || !Power.Has(blackProbe.Node)) return;
            double v = Power.Volts(redProbe.Node, blackProbe.Node);
            bool across = (redProbe.Across != null && redProbe.Across == blackProbe.Node) || (blackProbe.Across != null && blackProbe.Across == redProbe.Node);
            if (across && v > 3) diagnosed = true;
            // a loose service neutral shows as lopsided leg voltages anywhere in the panel
            bool legToNeutral = new[] { redProbe.Node, blackProbe.Node }.Contains(Grid.NeutralBar);
            if (job.Scenario == "ServiceNeutral" && legToNeutral && v > 20 && !Diagnose.Normal(v)) diagnosed = true;
        }

        // ---- the readout ----

        double OhmsBetween(string a, string b)
        {
            string key = a + "|" + b;
            if (ohmsVersion != powerVersion || ohmsKey != key)
            {
                ohmsCache = Power.Ohms(a, b);
                ohmsVersion = powerVersion; ohmsKey = key;
            }
            return ohmsCache;
        }

        /// <summary>The lines on the meter's screen, and a hint about what they mean (or null).</summary>
        (string title, string reading, string hint) MeterScreen()
        {
            var g = Power;
            if (heldItem?.Kind == HeldKind.Clamp)
            {
                if (clampTags == null) return ("Clamp meter (amps AC)", "Click a conductor to close the jaws around it.", null);
                double a = g.Clamp(clampTags);
                string hint = null;
                if (clampTags.Length > 1) hint = a < 0.05 ? "Zero around a whole cable is right: everything that goes out comes back on the neutral." : "Current around the whole cable means some of it is coming back another way: on the ground, or through something it shouldn't.";
                else if (clampTags[0] == "feeder:G" && a > 0.2) hint = "Current on the feeder ground means the neutral is tied to ground somewhere it shouldn't be (a bond screw in a feeder panel).";
                return ("Clamp meter (amps AC)", $"{a:0.00} A around {clampName}", MeterHints ? hint : null);
            }
            string name = FineMeter ? "Ohmline multimeter" : "Ironside multimeter";
            string mode = meterMode == MeterMode.Volts ? "V~ volts AC" : "Ω ohms";
            string title = $"{name}   [{mode}]   M switches";
            if (meterOutlet != null)
            {
                var (c, k, pole) = Feed(meterOutlet);
                if (c == null) return (title, $"{ReceptacleName(meterOutlet)}: 0 V everywhere. It isn't fed from this panel.", null);
                if (meterOutlet.Dryer)
                {
                    double l1l2 = g.Volts(Grid.FarEnd(k, "H"), Grid.FarEnd(k, "H2")), l1n = g.Volts(Grid.FarEnd(k, "H"), Grid.FarEnd(k, "N")),
                        l2n = g.Volts(Grid.FarEnd(k, "H2"), Grid.FarEnd(k, "N")), ng0 = g.Volts(Grid.FarEnd(k, "N"), Grid.FarEnd(k, "G"));
                    return (title, $"Dryer receptacle: X-Y {Fv(l1l2)}   X-N {Fv(l1n)}   Y-N {Fv(l2n)}   N-G {Fv(ng0)}",
                        MeterHints ? "A 4-wire dryer receptacle: 240 V between the two hots, 120 V from each hot to neutral." : null);
                }
                var (hn, hg, ng) = g.Receptacle(k, pole);
                if (meterMode == MeterMode.Ohms && hn > 2) return (title, "VOLTAGE PRESENT. Switch to volts (M), or kill the power before you measure ohms.", null);
                return (title, $"{ReceptacleName(meterOutlet)}:   H-N {Fv(hn)}    H-G {Fv(hg)}    N-G {Fv(ng)}",
                    MeterHints ? Diagnose.Receptacle(hn, hg, ng) : null);
            }
            if (meterOnBox != null && job.Box != null && job.Box.Devices.Contains(meterOnBox))
            {
                var (fh, fn, fg) = Grid.FaceNodes(meterOnBox);
                double hn = g.Volts(fh, fn), hg = g.Volts(fh, fg), ng = g.Volts(fn, fg);
                if (meterMode == MeterMode.Ohms && System.Math.Max(hn, System.Math.Max(hg, ng)) > 2) return (title, "VOLTAGE PRESENT. Switch to volts (M), or kill the power before you measure ohms.", null);
                return (title, $"{Cap(meterOnBox.Name)}:   H-N {Fv(hn)}    H-G {Fv(hg)}    N-G {Fv(ng)}", MeterHints ? Diagnose.Receptacle(hn, hg, ng) : null);
            }
            if (meterOnDevice)
            {
                if (!job.CableRun || job.IsRepair) return (title, "Nothing is wired to it yet.", null);
                string fx = Grid.NewFar("hot"), fy = Grid.NewFar("hot2"), fn = Grid.NewFar("neutral"), fg = Grid.NewFar("ground");
                if (job.Split)
                {
                    // a 4-wire dryer or range receptacle: X and Y are the hots, then the neutral and the ground
                    double xy = g.Volts(fx, fy), xn = g.Volts(fx, fn), yn = g.Volts(fy, fn), ngr = g.Volts(fn, fg);
                    if (meterMode == MeterMode.Ohms && xy > 2) return (title, "VOLTAGE PRESENT. Switch to volts (M), or kill the power before you measure ohms.", null);
                    return (title, $"{job.Device}:  X-Y {Fv(xy)}   X-N {Fv(xn)}   Y-N {Fv(yn)}   N-G {Fv(ngr)}",
                        MeterHints ? "Healthy: 240 V between the two hots, 120 V from each hot to neutral, and close to 0 V neutral to ground. A loose or missing neutral shows up as uneven hot-to-neutral readings under load." : null);
                }
                if (job.Volts == 240)
                {
                    double hh = g.Volts(fx, fy), h1 = g.Volts(fx, fg), h2 = g.Volts(fy, fg);
                    if (job.Kind == CircuitKind.AirConditioner && job.AcFused)
                    {
                        // v1.6 fix: the line side of the fusible disconnect is live whatever the fuses are; the load side
                        // (to the condenser) only gets a leg through a fuse that's in its clip
                        bool f1 = job.AcFuses[0] > 0, f2 = job.AcFuses[1] > 0;
                        double lh1 = f1 ? h1 : 0, lh2 = f2 ? h2 : 0, lhh = f1 && f2 ? hh : 0;
                        return (title, $"Disconnect LINE: hot to hot {Fv(hh)}   LOAD (condenser): hot to hot {Fv(lhh)}   L1-G {Fv(lh1)}   L2-G {Fv(lh2)}",
                            MeterHints ? (f1 && f2 ? "Both fuses in: line and load sides read the same, 240 V hot to hot." : "A leg with no fuse in its clip reads 0 V on the load side. The condenser needs both.") : null);
                    }
                    return (title, $"{job.Device}: hot to hot {Fv(hh)}    hot 1 to ground {Fv(h1)}    hot 2 to ground {Fv(h2)}", MeterHints ? "240 V hot to hot and 120 V from each hot to ground is a healthy 240 V circuit." : null);
                }
                string fh = Grid.NewFar(job.ActiveHot ?? job.Cable.Hot);   // the red, when a 3-wire cable's red is the hot in use
                var (dh, dg, dn) = (g.Volts(fh, fn), g.Volts(fh, fg), g.Volts(fn, fg));
                return (title, $"{job.Device}:   H-N {Fv(dh)}    H-G {Fv(dg)}    N-G {Fv(dn)}", MeterHints ? Diagnose.Receptacle(dh, dg, dn) : null);
            }
            if (redProbe == null) return (title, "Click a point for the red probe, then another for the black. Or click a receptacle.", null);
            if (blackProbe == null) return (title, $"Red on the {redProbe.Name}. Click a second point for the black probe.", null);
            // a point that isn't connected to anything (a dead breaker terminal with nothing on it) reads nothing
            double v = g.Has(redProbe.Node) && g.Has(blackProbe.Node) ? g.Volts(redProbe.Node, blackProbe.Node) : 0;
            string pair = $"red: {redProbe.Name}   black: {blackProbe.Name}";
            bool acrossConn = (redProbe.Across != null && redProbe.Across == blackProbe.Node) || (blackProbe.Across != null && blackProbe.Across == redProbe.Node);
            if (meterMode == MeterMode.Volts)
            {
                string hint = null;
                if (acrossConn)
                {
                    string tag = redProbe.Across == blackProbe.Node ? redProbe.WireTag : blackProbe.WireTag;
                    hint = Diagnose.AcrossConnection(v, tag != null ? System.Math.Abs(g.Amps(tag)) : 0);
                }
                return (title, $"{Fv(v)} AC        ({pair})", MeterHints ? hint : null);
            }
            if (v > 2) return (title, $"VOLTAGE PRESENT ({Fv(v)}). Switch to volts (M), or kill the power.        ({pair})", null);
            double r = OhmsBetween(redProbe.Node, blackProbe.Node);
            string beep = !double.IsInfinity(r) && r < 30 && FineMeter ? "   BEEP" : "";
            return (title, $"{Fohm(r)}{beep}        ({pair})",
                MeterHints ? (double.IsInfinity(r) ? "OL means open: no path between the probes." : r < 1 ? "Near zero ohms: the two points are connected (continuity)." : "A resistance in between: usually a load, like a bulb or a heater, between the probes.") : null);
        }

        GUIStyle meterStyle;

        /// <summary>The meter's screen, at the top of the view while you hold the multimeter or the clamp meter.</summary>
        void DrawMeterReadout(float vw)
        {
            var k = heldItem?.Kind ?? HeldKind.None;
            if (k != HeldKind.Meter && k != HeldKind.Clamp) return;
            var (title0, reading, hint) = MeterScreen();
            if (meterStyle == null)
            {
                meterStyle = new GUIStyle(wrap) { fontSize = 16, fontStyle = FontStyle.Bold };
                meterStyle.normal.textColor = new Color(0.65f, 1f, 0.7f);
            }
            // centered over the 3D view, clear of the side panels (or the walking HUD's corner boxes)
            float left = PanelsShown ? LeftPanelW : 350f, right = PanelsShown ? RightPanelW : 324f;
            float avail = vw - left - right;
            float w = Mathf.Clamp(avail - 16f, 300f, 660f), x = left + (avail - w) / 2f;
            float readH = Mathf.Max(24f, meterStyle.CalcHeight(new GUIContent(reading), w - 20));
            float hintH = hint != null ? warn.CalcHeight(new GUIContent(hint), w - 20) + 4 : 0;
            float h = 36f + readH + hintH;
            GUI.Box(new Rect(x, 8, w, h), "");
            GUI.Box(new Rect(x, 8, w, h), "");
            GUI.Label(new Rect(x + 10, 10, w - 20, 20), "<b>" + title0 + "</b>", small);
            GUI.Label(new Rect(x + 10, 30, w - 20, readH), reading, meterStyle);
            if (hint != null) GUI.Label(new Rect(x + 10, 34 + readH, w - 20, hintH), hint, warn);
        }

        // ================= service calls =================

        int repairVersion = -1;
        List<string> repairCache;
        bool repairDone;   // the house reads normal with everything on, and you've been told

        /// <summary>What's still wrong with the house, with everything switched back on (empty: fixed). Solved again only
        /// after something changes, because the GUI asks every frame.</summary>
        List<string> RepairProblems()
        {
            var g = Power;   // brings powerVersion up to date
            if (repairCache == null || repairVersion != powerVersion)
            {
                repairCache = Repairs.Problems(job, Grid.Build(job, new PowerState()));
                repairVersion = powerVersion;
            }
            return repairCache;
        }

        /// <summary>The "To get paid" lines for a service call (right panel and walking HUD).</summary>
        void DrawRepairChecklist()
        {
            bool fixedIt = RepairProblems().Count == 0, on = powered && AllBreakersOn;
            GUILayout.Label((diagnosed ? "[x] " : "[  ] ") + "Found it with your meter (bonus)", diagnosed ? good : small);
            GUILayout.Label((fixedIt ? "[x] " : "[  ] ") + "Fixed: every room reads normal", fixedIt ? good : small);
            GUILayout.Label((on ? "[x] " : "[  ] ") + "Main and every breaker back ON", on ? good : small);
        }

        bool AllBreakersOn => job.Panel.Slots.Where(s => s.Breaker != null && s.PrimaryPole == null).All(s => StateOf(s) == LeverState.On);

        string RepairBlocker()
        {
            if (lastPayout != null) return "You've been paid for this job. Pick the next work order.";
            var left = RepairProblems();
            if (left.Count > 0)
                return job.Scenario == "TrippedGfci"
                    ? $"Find out why the outlets in the {job.Room.ToLowerInvariant()} are dead. Your meter or pen will tell you if power is getting there."
                    : $"Find the problem and fix it. Start with your meter at a receptacle in the {job.Room.ToLowerInvariant()}, then work back to the panel.";
            if (!powered) return "Turn the main breaker back ON: the owner wants their power back.";
            var off = job.Panel.Slots.FirstOrDefault(s => s.Breaker != null && s.PrimaryPole == null && StateOf(s) != LeverState.On);
            if (off != null) return $"Turn the \"{off.ExistingLabel}\" breaker (space {off.Index}) back ON.";
            return null;
        }

        /// <summary>After anything that could finish a service call: say so once, when the house is back to normal.</summary>
        void CheckRepairAfterPower()
        {
            if (!job.IsRepair || lastPayout != null) return;
            bool done = powered && AllBreakersOn && RepairProblems().Count == 0;
            if (done && !repairDone) Say(status + " Everything's back on and every room reads normal. Press F to finish the call and get paid.");
            repairDone = done;
        }
    }
}
