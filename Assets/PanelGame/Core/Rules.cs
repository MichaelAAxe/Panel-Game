// NEC rules the inspector checks. Each rule is tagged with the code editions it applies to and its
// section number in each edition, so the Code Era setting decides which rules run.
// Section numbers were written from memory of the NEC; check each against the code book.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    public sealed class Violation
    {
        public string RuleId;
        public string Title;    // short rule name, shown alone when hints are off
        public string Section;  // e.g. "NEC 240.4(D)"
        public string Message;
        public List<string> TargetIds = new List<string>(); // conductor, terminal or slot ids to highlight
    }

    public sealed class Rule
    {
        public string Id;
        public string Title;
        public Dictionary<CodeEdition, string> Sections = new Dictionary<CodeEdition, string>();
        public Func<Job, IEnumerable<string>> Check; // yields one message per problem found

        public bool AppliesTo(CodeEdition e) => Sections.ContainsKey(e);

        static Dictionary<CodeEdition, string> Both(string section) =>
            new Dictionary<CodeEdition, string> { { CodeEdition.NEC2026, section }, { CodeEdition.NEC2023, section } };

        public static readonly List<Rule> Level1 = new List<Rule>
        {
            new Rule
            {
                Id = "breaker-installed", Title = "The new circuit has a breaker",
                Sections = Both("110.3(B)"),
                Check = j => j.NewBreakerSlot == null
                    ? new[] { "No breaker installed for the new circuit." }
                    : Array.Empty<string>(),
            },
            new Rule
            {
                Id = "listed-breaker", Title = "Breaker is listed for this panel",
                Sections = Both("110.3(B)"),
                Check = j => j.NewBreakerSlot != null && j.NewBreakerSlot.Breaker.BrandFamily != j.Panel.BrandFamily
                    ? new[] { $"{j.NewBreakerSlot.Breaker.Name} is not listed for a {j.Panel.BrandFamily} panel. It may not seat on the bus." }
                    : Array.Empty<string>(),
            },
            new Rule
            {
                Id = "wire-size", Title = "Wire size matches the breaker",
                Sections = Both("240.4"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    // A/C equipment is protected per its nameplate instead (240.4(G) sends it to Article 440)
                    if (b == null || j.Cable == null || j.Kind == CircuitKind.AirConditioner) return Array.Empty<string>();
                    var d = j.Cable.Def;
                    return b.Amps > d.MaxBreakerAmps
                        ? new[] { d.Awg >= 10
                            ? $"{d.Awg} AWG copper is limited to a {d.MaxBreakerAmps} A breaker (240.4(D)), but a {b.Amps} A breaker is installed."
                            : $"{d.Short} is good for {d.Ampacity} A, so the biggest breaker allowed is {d.MaxBreakerAmps} A (240.4(B)). A {b.Amps} A breaker is installed." }
                        : Array.Empty<string>();
                },
            },
            new Rule
            {
                Id = "two-pole", Title = "A 240 V load gets a 2-pole breaker",
                Sections = Both("240.15(B), 210.4(B)"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    if (b == null || j.Volts != 240 || b.TwoPole) return Array.Empty<string>();
                    return new[] { $"The {j.Device} runs on 240 V: both hots need a 2-pole (common trip) breaker so they open together. A single-pole breaker is installed." };
                },
            },
            new Rule
            {
                Id = "min-rating", Title = "Circuit big enough for what it feeds",
                Sections = Both("210.11(C), 422.10(A)"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    if (b == null || j.MinBreakerAmps == 0 || b.Amps >= j.MinBreakerAmps) return Array.Empty<string>();
                    return new[] { j.Split
                        ? $"{j.RatingNote}: the {j.Device} needs at least a {j.MinBreakerAmps} A circuit. A {b.Amps} A breaker is installed."
                        : $"{j.Room} receptacles need a {j.MinBreakerAmps} A branch circuit. A {b.Amps} A breaker is installed." };
                },
            },
            new Rule
            {
                Id = "appliance-rating", Title = "Breaker no bigger than the appliance allows",
                Sections = Both("110.3(B), 210.21(B), 422.11"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    if (b == null || j.ApplianceMaxBreaker == 0 || b.Amps <= j.ApplianceMaxBreaker) return Array.Empty<string>();
                    return new[] { $"{j.RatingNote}: the breaker can't be bigger than {j.ApplianceMaxBreaker} A. A {b.Amps} A breaker is installed." };
                },
            },
            new Rule
            {
                Id = "ac-nameplate", Title = "HVAC circuit sized from the nameplate",
                Sections = Both("440.4(B), 440.22, 440.32, 424.3(B), 110.3(B)"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    var msgs = new List<string>();
                    if (b == null || j.Cable == null || !j.Nameplate) return msgs;
                    if (b.Amps > j.Mocp)
                        msgs.Add($"{j.RatingNote}: a {b.Amps} A breaker is bigger than the nameplate's maximum of {j.Mocp} A.");
                    if (j.Cable.Def.Ampacity < j.Mca - 0.01)
                        msgs.Add($"{j.RatingNote}: the wire must carry at least {j.Mca:0.0} A, but {j.Cable.Def.Short} is good for {j.Cable.Def.Ampacity} A.");
                    return msgs;
                },
            },
            new Rule
            {
                Id = "ac-fuses", Title = "Fusible disconnect fused from the nameplate",
                Sections = Both("440.22, 240.6, 110.3(B)"),
                Check = j =>
                {
                    var msgs = new List<string>();
                    if (!j.Nameplate || !j.AcFused) return msgs;
                    int a = j.AcFuses[0], c = j.AcFuses[1];
                    if (a == 0 || c == 0) { msgs.Add("A fuse clip in the disconnect is empty: that leg of the condenser gets no power. Fuse both legs."); return msgs; }
                    if (a != c) msgs.Add($"The two fuses don't match ({a} A and {c} A).");
                    int hi = Math.Max(a, c), lo = Math.Min(a, c);
                    if (hi > j.Mocp) msgs.Add($"{j.RatingNote}: {hi} A fuses are bigger than its MAX FUSE of {j.Mocp} A.");
                    if (lo < j.Mca - 0.01) msgs.Add($"{j.RatingNote}: {lo} A fuses are under its minimum circuit ampacity. They'll blow when the compressor starts.");
                    return msgs;
                },
            },
            new Rule
            {
                Id = "four-wire", Title = "Dryer and range circuits are 4-wire",
                Sections = Both("250.140"),
                Check = j => j.Split && j.Cable != null && j.Cable.Neutral == null
                    ? new[] { $"The {j.Device} needs two hots, a neutral and a ground: run {j.Cable.Def.Awg}/3 with ground. Using the ground as the neutral (the old 3-wire hookup) isn't allowed on a new circuit." }
                    : Array.Empty<string>(),
            },
            new Rule
            {
                Id = "continuous", Title = "Continuous load sized at 125%",
                Sections = Both("210.19(A)(1), 210.20(A), 422.13"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    if (b == null || j.Cable == null || !j.ContinuousLoad) return Array.Empty<string>();
                    double load = ContinuousAmps(j);
                    double need = load * 1.25;
                    string why = j.Kind == CircuitKind.EvCharger ? "EV charging is a continuous load (625.42)"
                        : j.Kind == CircuitKind.WaterHeater ? "A storage water heater is a continuous load (422.13)"
                        : "Fixed electric heat is a continuous load (424.4(B))";
                    var msgs = new List<string>();
                    if (b.Amps < need - 0.01)
                        msgs.Add($"{why}: {load:0.#} A x 125% = {need:0.#} A, but the breaker is only {b.Amps} A.");
                    if (j.Cable.Def.Ampacity < need - 0.01)
                        msgs.Add($"{why}: the wire must carry {need:0.#} A, but {j.Cable.Def.Short} is only good for {j.Cable.Def.Ampacity} A" + (j.Cable.Def.Kind == CableKind.NM ? " (NM is held to its 60 C rating, 334.80)." : "."));
                    return msgs;
                },
            },
            new Rule
            {
                Id = "charger-listing", Title = "Charger installed per its instructions",
                Sections = Both("110.3(B)"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    if (b == null || j.Kind != CircuitKind.EvCharger || b.Amps <= j.ChargerMaxBreaker) return Array.Empty<string>();
                    return new[] { $"The charger's instructions allow a {j.ChargerMaxBreaker} A breaker at most. A {b.Amps} A breaker is installed." };
                },
            },
            new Rule
            {
                Id = "gen-interlock", Title = "Generator backfeed only through an interlock",
                Sections = Both("702.5, 408.36(D), 110.3(B)"),
                Check = j =>
                {
                    var msgs = new List<string>();
                    var slot = j.NewBreakerSlot;
                    if (j.Kind != CircuitKind.GenInlet || slot == null) return msgs;
                    var p = j.Panel;
                    if (slot.Breaker.HasGroundFault || slot.Breaker.HasArcFault)
                        msgs.Add("GFCI and AFCI breakers aren't listed to be backfed: the generator would feed the breaker's load terminals. Use a standard 2-pole breaker.");
                    if (!p.InterlockInstalled)
                        msgs.Add("Nothing keeps the main and the generator breaker from both being ON. The generator would backfeed the utility's lines and the transformer on the pole, and a line crew working the outage gets hurt. Install the interlock kit (702.5: transfer equipment that can't connect both sources at once).");
                    else if ((slot.Index - 1) / 2 != 0 || (slot.Index - 1) % 2 != p.InterlockSide)
                        msgs.Add($"The interlock plate only covers the top spaces on the {(p.InterlockSide == 0 ? "left" : "right")}, beside the main. The generator breaker in space {slot.Index} isn't under it, so it isn't interlocked or held down by the kit's retainer (408.36(D)). Move it to the top spaces on the {(p.InterlockSide == 0 ? "left" : "right")}.");
                    return msgs;
                },
            },
            new Rule
            {
                Id = "spd-install", Title = "Surge protector installed per its instructions",
                Sections = Both("230.67, 110.3(B)"),
                Check = j =>
                {
                    var msgs = new List<string>();
                    var slot = j.NewBreakerSlot;
                    if (j.Kind != CircuitKind.Surge || slot == null) return msgs;
                    var b = slot.Breaker;
                    if (b.HasGroundFault || b.HasArcFault)
                        msgs.Add($"{j.RatingNote}. A {(b.HasGroundFault ? "GFCI" : "AFCI")} breaker isn't one: the surge current the protector sends to ground looks like a fault to it, so it trips and leaves the house unprotected.");
                    // the highest row where a 2-pole breaker could have gone, counting your own breaker's spaces as open
                    int Row(BreakerSlot x) => (x.Index - 1) / 2;
                    int best = j.Panel.Slots.Where(x => !x.Preexisting && j.Panel.SlotBelow(x) is BreakerSlot y && !y.Preexisting)
                        .Select(Row).DefaultIfEmpty(0).Min();
                    if (b.TwoPole && Row(slot) > best)
                        msgs.Add($"The surge protector's breaker is in row {Row(slot) + 1}, but row {best + 1} is open closer to the main. Its instructions put it in the spaces nearest the main so the surge path stays short: move it up.");
                    return msgs;
                },
            },
            new Rule
            {
                Id = "reidentify", Title = "White wire used as a hot is re-marked",
                Sections = Both("200.7(C)(1)"),
                Check = j => j.Cable == null ? Array.Empty<string>() : j.Cable.Conductors
                    .Where(c => c.IsWhite && c.Role == ConductorRole.Hot && c.LandedOn != null && c.LandedOn.Kind == TerminalKind.BreakerLug && !c.Reidentified)
                    .Select(c => "The white conductor is used as a hot but isn't re-identified. Wrap it with black tape where it's visible.")
                    .Concat(j.Cable.Conductors.Where(c => c.Role == ConductorRole.Neutral && c.Reidentified)
                    .Select(c => "The neutral is wrapped in black tape, which marks it as a hot. A neutral stays white: take the tape off.")),
            },
            new Rule
            {
                Id = "afci", Title = "AFCI protection for the room",
                Sections = Both("210.12"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    if (b == null || !j.RoomRequiresAfci || b.HasArcFault) return Array.Empty<string>();
                    return new[] { $"{j.Room} circuits need arc-fault (AFCI) protection. Use an AFCI or dual-function breaker." };
                },
            },
            new Rule
            {
                Id = "gfci", Title = "GFCI protection",
                Sections = Both("210.8"),
                Check = j =>
                {
                    var b = j.NewBreakerSlot?.Breaker;
                    if (b == null || !j.RoomRequiresGfci || b.HasGroundFault) return Array.Empty<string>();
                    return new[] { j.Device == "dishwasher" ? "A dishwasher needs ground-fault (GFCI) protection (210.8(D))."
                        : j.Device != null && j.Device.Contains("tankless") ? (j.Volts == 240 ? "A tankless water heater gets GFCI protection wherever it is. Use a 2-pole GFCI breaker." : "A tankless water heater's receptacle gets GFCI protection wherever it is. Use a GFCI breaker.")
                        : j.Device == "pool pump" ? "Pool pump motors need GFCI protection (680.21(C)). Use a 2-pole GFCI breaker."
                        : j.Device == "floor heat thermostat" ? "Electric heat under a bathroom floor needs ground-fault protection (424.99, 210.8(A)). Use a GFCI breaker."
                        : j.Kind == CircuitKind.AirConditioner ? "Outdoor outlets need GFCI protection, and that includes a hardwired A/C condenser (210.8(F)). The exception for listed HVAC equipment expired September 1, 2026. Use a 2-pole GFCI breaker."
                        : j.Split ? $"{j.Room} receptacles up to 250 V need GFCI protection, including the {j.Device}'s 240 V receptacle (210.8(A)). Use a 2-pole GFCI breaker."
                        : $"{j.Room} receptacles need ground-fault (GFCI) protection (210.8(A))." };
                },
            },
            new Rule
            {
                Id = "terminations", Title = "Each conductor lands on the right terminal",
                Sections = Both("200.7, 250.119"),
                Check = j =>
                {
                    var msgs = new List<string>();
                    if (j.Cable == null) return msgs;
                    var spares = j.SpareConductors();
                    foreach (var c in j.Cable.Conductors)
                    {
                        if (spares.Contains(c)) continue;   // see "spare-conductor"
                        if (c.LandedOn == null) { msgs.Add($"The {c.Color} {Name(c.Role)} conductor is not terminated."); continue; }
                        var want = Expected(c.Role);
                        if (c.LandedOn.Kind == TerminalKind.GroundBar && c.Role == ConductorRole.Ground) continue;
                        // A ground on the neutral bar is judged by the "neutral-ground-separation" rule (allowed only in service equipment).
                        if (c.LandedOn.Kind == TerminalKind.NeutralBar && c.Role == ConductorRole.Ground) continue;
                        if (c.LandedOn.Kind != want)
                            msgs.Add($"The {c.Color} {Name(c.Role)} conductor is landed on the {Where(c.LandedOn.Kind)}. It belongs on the {Where(want)}.");
                        else if (want == TerminalKind.BreakerLug && j.Panel.SlotOf(c.LandedOn)?.Preexisting == true)
                            msgs.Add("The new hot conductor is landed on an existing circuit's breaker.");
                    }
                    return msgs;
                },
            },
            new Rule
            {
                Id = "spare-conductor", Title = "Unused conductors capped, not landed",
                Sections = Both("110.12, 110.14(B)"),
                Check = j =>
                {
                    var msgs = new List<string>();
                    foreach (var c in j.SpareConductors())
                    {
                        // an unused white neutral landed on the neutral bar is harmless, and plenty of electricians do it
                        if (c.LandedOn != null && c.Role == ConductorRole.Neutral && c.LandedOn.Kind == TerminalKind.NeutralBar) continue;
                        if (c.LandedOn != null)
                            msgs.Add($"This circuit doesn't use the {c.Color} conductor, but it's landed on the {Where(c.LandedOn.Kind)}. Leave a spare unlanded with a wire nut on its end.");
                        else if (!c.Capped)
                            msgs.Add($"The spare {c.Color} conductor's bare end is loose in the panel. Twist a wire nut onto it.");
                    }
                    return msgs;
                },
            },
            new Rule
            {
                Id = "neutral-ground-separation", Title = "Neutrals and grounds kept apart after the service disconnect",
                Sections = Both("250.24(A)(5), 250.142(B)"),
                Check = j =>
                {
                    if (j.Panel.IsServiceEquipment || j.Cable == null) return Array.Empty<string>();
                    var msgs = new List<string>();
                    if (j.Cable.Ground.LandedOn != null && j.Cable.Ground.LandedOn.Kind == TerminalKind.NeutralBar)
                        msgs.Add("This panel is fed from the outdoor service disconnect, so it is a feeder panel. The ground must go on the ground bar, not the neutral bar.");
                    return msgs;
                },
            },
            new Rule
            {
                Id = "bonding", Title = "Main bonding jumper only at the service disconnect",
                Sections = Both("250.24(B), 250.24(A)(5)"),
                Check = j =>
                {
                    var p = j.Panel;
                    if (p.IsServiceEquipment && !p.BondingScrewInstalled)
                        return new[] { "This panel is the service disconnect, so it needs its main bonding jumper. Put the green bonding screw back." };
                    if (!p.IsServiceEquipment && p.BondingScrewInstalled)
                        return new[] { "The neutral is bonded to the can in a feeder panel. Bonding happens only at the outdoor service disconnect. Remove the green bonding screw." };
                    return Array.Empty<string>();
                },
            },
            new Rule
            {
                Id = "one-neutral-per-terminal", Title = "One neutral per terminal",
                Sections = Both("408.41"),
                // Pre-existing conductors on the neutral bar are the house's existing neutrals.
                Check = j => j.Panel.NeutralBar
                    .Where(t => t.Landed.Count > 0 && t.ConductorCount > 1
                                && (t.PreexistingConductors > 0 || t.Landed.Any(c => c.Role == ConductorRole.Neutral)))
                    .Select(t => $"Neutral bar terminal {t.Id} holds a neutral plus another conductor. Each neutral needs its own terminal."),
            },
            new Rule
            {
                Id = "one-wire-per-lug", Title = "One wire per breaker terminal",
                Sections = Both("110.3(B)"),
                Check = j => j.Panel.Slots.Where(s => s.Lug.ConductorCount > 1)
                    .Select(s => $"Breaker in space {s.Index} has {s.Lug.ConductorCount} wires under one screw (a double tap). It is listed for one."),
            },
            new Rule
            {
                Id = "torque", Title = "Terminals torqued to the label value",
                Sections = Both("110.14(D)"),
                Check = j => j.Panel.AllTerminals.Where(t => t.Landed.Count > 0 && !t.Torqued)
                    .Select(t => $"Terminal {t.Id} was not tightened with a calibrated torque tool."),
            },
            new Rule
            {
                Id = "cable-clamp", Title = "Cable secured to the cabinet",
                Sections = Both("312.5(C)"),
                Check = j => j.Cable != null && !j.Cable.ConnectorInstalled
                    ? new[] { $"The cable enters the panel without a {(j.Cable.Def.Kind == CableKind.MC ? "MC" : "Romex (NM cable)")} connector securing it." }
                    : Array.Empty<string>(),
            },
            new Rule
            {
                Id = "fitting-type", Title = "Connector listed for the cable type",
                Sections = Both("330.40, 110.3(B)"),
                Check = j => j.Cable != null && j.Cable.ConnectorInstalled && j.Cable.ConnectorKind != j.Cable.Def.Kind
                    ? new[] { j.Cable.Def.Kind == CableKind.MC
                        ? "MC cable is held with a Romex (NM) connector. MC needs a fitting listed for MC cable."
                        : "NM cable is in an MC connector. Use a connector listed for NM cable." }
                    : Array.Empty<string>(),
            },
            new Rule
            {
                Id = "fitting-size", Title = "Connector sized for the cable",
                Sections = Both("110.3(B), 312.5(C)"),
                Check = j => j.Cable != null && j.Cable.ConnectorInstalled && j.Cable.ConnectorLarge != j.Cable.Def.LargeConnector
                    ? new[] { j.Cable.Def.LargeConnector
                        ? $"{j.Cable.Def.Short} is too big for a 3/8 in connector. It needs the 3/4 in size."
                        : $"{j.Cable.Def.Short} is loose in a 3/4 in connector: the clamp can't grip it. Use the 3/8 in size." }
                    : Array.Empty<string>(),
            },
            new Rule
            {
                Id = "directory", Title = "Circuit directory filled in",
                Sections = Both("408.4(A)"),
                Check = j => string.IsNullOrWhiteSpace(j.DirectoryLabel) || j.DirectoryLabel.Trim().Length < 3
                    ? new[] { "The panel directory does not say what the new circuit feeds." }
                    : Array.Empty<string>(),
            },
        };

        /// <summary>The continuous current: the charger's setting, or the heaters' full load at 240 V.</summary>
        public static double ContinuousAmps(Job j) => j.Kind == CircuitKind.EvCharger
            ? j.ChargerSetting
            : j.DayPhases.Count == 0 ? 0 : j.DayPhases.Max(p => p.Sum(l => l.Amps(j.Volts)));

        public static TerminalKind Expected(ConductorRole r) => r switch
        {
            ConductorRole.Hot => TerminalKind.BreakerLug,
            ConductorRole.Neutral => TerminalKind.NeutralBar,
            _ => TerminalKind.GroundBar,
        };

        public static string Name(ConductorRole r) => r switch
        {
            ConductorRole.Hot => "hot",
            ConductorRole.Neutral => "neutral",
            _ => "ground",
        };

        public static string Where(TerminalKind k) => k switch
        {
            TerminalKind.BreakerLug => "breaker",
            TerminalKind.NeutralBar => "neutral bar",
            _ => "ground bar",
        };
    }

    public sealed class InspectionReport
    {
        public CodeEdition Edition;
        public readonly List<Violation> Violations = new List<Violation>();
        public int RulesChecked;
        public bool Passed => Violations.Count == 0;
    }

    public static class Inspector
    {
        public static InspectionReport Inspect(Job job, CodeEdition edition, IEnumerable<Rule> rules = null)
        {
            var report = new InspectionReport { Edition = edition };
            foreach (var rule in (rules ?? (job.IsRoughJob ? RoughRules.All : job.IsDeviceJob ? DeviceRules.All : Rule.Level1)).Where(r => r.AppliesTo(edition)))
            {
                report.RulesChecked++;
                string section = rule.Sections[edition];
                foreach (var msg in rule.Check(job))
                    report.Violations.Add(new Violation
                    {
                        RuleId = rule.Id,
                        Title = rule.Title,
                        Section = section.StartsWith("work") ? "Work order" : section.StartsWith("IRC") ? section : "NEC " + section,
                        Message = msg,
                    });
            }
            return report;
        }

        public static string EditionName(CodeEdition e) => e == CodeEdition.NEC2026 ? "2026 NEC" : "2023 NEC";
    }
}
