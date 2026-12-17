// Turns the power on and runs the new circuit through a simulated day (or an overnight charge).
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    public enum EventSeverity { Good, Info, Warning, Danger }

    public sealed class SimEvent
    {
        public EventSeverity Severity;
        public string Text;
        public SimEvent(EventSeverity s, string t) { Severity = s; Text = t; }
    }

    public sealed class EnergizeResult
    {
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public bool LightOn;          // the room's light (or heater, or charger) ran at some point
        public bool BreakerTripped;
        public bool ResetAfterOverload; // a correct overload trip; the owner unplugs something and resets the breaker
        public bool WireOverheated;
        public bool ShockHazard;
        public bool FireHazard;
        public bool CustomerUnhappy;  // it works, but not the way the work order asked
        public double PeakAmps;

        /// <summary>Safe = nothing dangerous happened (a correct trip counts as safe).</summary>
        public bool Safe => !WireOverheated && !ShockHazard && !FireHazard;

        /// <summary>The job is done: safe, it ran, it isn't left tripped and the owner got what they asked for.</summary>
        public bool Satisfied => Safe && LightOn && !(BreakerTripped && !ResetAfterOverload) && !CustomerUnhappy;

        internal void Add(EventSeverity s, string t) => Events.Add(new SimEvent(s, t));
    }

    public static class Simulator
    {
        /// <param name="state">The real switch positions. When given, each step of the day also reports what a meter
        /// at the device and a clamp on the hot would read, solved from the real wiring.</param>
        public static EnergizeResult Energize(Job job, PowerState state = null)
        {
            var r = new EnergizeResult();
            var panel = job.Panel;
            measureState = state;
            if (!panel.IsServiceEquipment && panel.BondingScrewInstalled)
            {
                string amps = "";
                if (state != null)
                {
                    var g = Grid.Build(job, new PowerState { MainOn = true, BreakerOn = state.BreakerOn });
                    amps = $" A clamp on the feeder ground reads {g.Clamp("feeder:G"):0.0} A that belongs on the neutral.";
                }
                r.Add(EventSeverity.Danger, "The bonding screw is still in, but this panel is fed from the outdoor disconnect. Neutral current now flows on the feeder ground and the metal can (objectionable current)." + amps + " Shock hazard!");
                r.ShockHazard = true;
            }
            if (panel.IsServiceEquipment && !panel.BondingScrewInstalled)
            {
                r.Add(EventSeverity.Danger, "The service panel has no main bonding jumper. A ground fault has no path back to the utility neutral, so breakers will not trip on a fault. Shock hazard!");
                r.ShockHazard = true;
            }

            if (job.NewBreakerSlot == null) { r.Add(EventSeverity.Info, $"Main is on. There is no breaker for the new circuit, so the {job.Device} stays off."); return r; }
            return job.Volts == 240 ? Energize240(job, r) : Energize120(job, r);
        }

        static readonly TerminalKind[] Bars = { TerminalKind.NeutralBar, TerminalKind.GroundBar };

        [System.ThreadStatic] static PowerState measureState;

        /// <summary>What a meter at the device and a clamp on the hot read with this much load running.</summary>
        static string Measure(Job job, double watts)
        {
            var st = measureState;
            if (st == null) return "";
            var g = Grid.Build(job, new PowerState { MainOn = true, BreakerOn = st.BreakerOn, NewLoadWatts = watts });
            return job.Volts == 240
                ? $" Meter across the {job.Device}'s two hots: {g.NewDeviceVolts:0} V. Clamp on a hot: {g.NewHotAmps:0.0} A."
                : $" Meter at the {job.Device}: {g.NewDeviceVolts:0.0} V. Clamp on the hot: {g.NewHotAmps:0.0} A.";
        }

        static EnergizeResult Energize120(Job job, EnergizeResult r)
        {
            var slot = job.NewBreakerSlot;
            var cable = job.Cable;
            var lugs = job.NewBreakerLugs;
            bool OnBreaker(Conductor c) => c.LandedOn != null && lugs.Contains(c.LandedOn);
            bool groundOnNeutralBar = cable.Ground.LandedOn != null && cable.Ground.LandedOn.Kind == TerminalKind.NeutralBar;

            var onLug = cable.Conductors.Where(OnBreaker).ToList();
            if (onLug.Count == 0) { r.Add(EventSeverity.Info, $"The {slot.Breaker.Amps} A breaker is on, but nothing is connected to it. The room stays dark."); return r; }

            bool badSeat = slot.Breaker.BrandFamily != job.Panel.BrandFamily;
            if (badSeat)
            {
                r.Add(EventSeverity.Warning, "The off-brand breaker sits loosely on the bus. You hear a faint buzz.");
                r.FireHazard = true;
            }

            // Whatever is landed on the breaker becomes live.
            var live = onLug.Contains(cable.Hot) ? cable.Hot : onLug.Contains(cable.Ground) ? cable.Ground : cable.Neutral;

            if (live.Role == ConductorRole.Ground)
            {
                r.Add(EventSeverity.Danger, "The bare ground is on the breaker. Every metal box, plate screw and fixture on this circuit is now live. Shock hazard!");
                r.ShockHazard = true;
                return r;
            }

            if (live.Role == ConductorRole.Neutral)
            {
                // Reversed polarity: light works through the hot conductor returning on a bar.
                if (cable.Hot.LandedOn != null && Bars.Contains(cable.Hot.LandedOn.Kind))
                {
                    r.Add(EventSeverity.Danger, "Hot and neutral are swapped. The light works, but the lamp socket shell and the wide receptacle slot are now live. Shock hazard!");
                    r.ShockHazard = true;
                    r.LightOn = true;
                }
                else
                {
                    r.Add(EventSeverity.Info, "The white neutral is on the breaker and the black hot goes nowhere. The room stays dark.");
                }
                return r;
            }

            // Normal case: the black hot is on the breaker.
            if (OnBreaker(cable.Ground))
            {
                r.Add(EventSeverity.Danger, "The bare ground shares the breaker with the hot. Every metal box and fixture on this circuit is now live. Shock hazard!");
                r.ShockHazard = true;
                return r;
            }
            if (OnBreaker(cable.Neutral))
            {
                if (cable.Neutral.LandedOn == cable.Hot.LandedOn)
                    r.Add(EventSeverity.Info, "Hot and neutral are under the same breaker screw, so the light sees no voltage. Nothing turns on.");
                else
                {
                    r.Add(EventSeverity.Danger, "The neutral is on the other pole of the 2-pole breaker, so the 120 V loads get 240 V. The bulb flashes and pops, and anything plugged in is cooked. Fire risk!");
                    r.FireHazard = true;
                }
                return r;
            }

            if (cable.Neutral.LandedOn != null && cable.Neutral.LandedOn.Kind == TerminalKind.BreakerLug)
            {
                // the light now sits between two hots: same leg of the bus means no voltage, opposite legs mean 240 V
                var other = job.Panel.SlotOf(cable.Neutral.LandedOn);
                if (other != null && Panel.LegA(other) == Panel.LegA(slot))
                    r.Add(EventSeverity.Info, "Your white is on another circuit's breaker on the same leg of the bus, so both ends of the light sit at the same voltage. Nothing turns on.");
                else
                {
                    r.Add(EventSeverity.Danger, "Your white is on another circuit's breaker on the other leg of the bus, so the 120 V light gets 240 V. The bulb flashes and pops. Fire risk!");
                    r.FireHazard = true;
                }
                return r;
            }

            bool neutralOk = cable.Neutral.LandedOn != null && Bars.Contains(cable.Neutral.LandedOn.Kind);
            bool groundOk = cable.Ground.LandedOn != null && Bars.Contains(cable.Ground.LandedOn.Kind);

            if (!neutralOk)
            {
                r.Add(EventSeverity.Info, "The hot is live but the neutral is not connected (open neutral). Nothing turns on.");
                return r;
            }
            if (!groundOk)
                r.Add(EventSeverity.Warning, "No equipment ground. Everything works, but a fault would leave metal parts live instead of tripping the breaker.");
            else if (groundOnNeutralBar && !job.Panel.IsServiceEquipment)
                r.Add(EventSeverity.Warning, "The new circuit's ground is on the neutral bar of a feeder panel, so it carries some neutral current back (a parallel path). It works, but it is a code violation and a shock risk during a fault.");

            var looseTerminals = new[] { cable.Hot.LandedOn, cable.Neutral.LandedOn }.Where(t => !t.Tight).ToList();
            bool loose = looseTerminals.Count > 0 || badSeat;
            var b = slot.Breaker;
            int wireLimit = cable.Def.Ampacity;

            foreach (var phase in job.DayPhases)
            {
                double amps = phase.Sum(l => l.Amps());
                r.PeakAmps = System.Math.Max(r.PeakAmps, amps);
                string what = string.Join(" + ", phase.Select(l => l.Name));
                r.LightOn = true;

                if (loose && amps > 5)
                {
                    if (b.HasArcFault)
                    {
                        r.Add(EventSeverity.Warning, $"{what} ({amps:0.0} A): a loose terminal starts arcing. The AFCI breaker detects it and trips. Good catch by the breaker, but the connection still needs torquing.");
                        r.BreakerTripped = true;
                        return r;
                    }
                    r.Add(EventSeverity.Danger, $"{what} ({amps:0.0} A): a loose terminal is arcing and heating inside the panel. A standard breaker does not see it. Fire risk!");
                    r.FireHazard = true;
                    return r;
                }

                if (amps > b.Amps)
                {
                    r.Add(EventSeverity.Good, $"{what} draws {amps:0.0} A, more than the {b.Amps} A breaker allows. It trips and protects the wire. That is the breaker doing its job.");
                    r.Add(EventSeverity.Info, $"The owner unplugs the {phase.Last().Name.ToLowerInvariant()} and resets the breaker. Everything else comes back on.");
                    r.BreakerTripped = true;
                    r.ResetAfterOverload = true;
                    return r;
                }

                if (amps > wireLimit)
                {
                    r.Add(EventSeverity.Danger, $"{what} draws {amps:0.0} A through {cable.Def.Awg} AWG wire rated for {wireLimit} A. The {b.Amps} A breaker does not trip and the wire in the wall overheats. Fire risk!");
                    r.WireOverheated = true;
                    r.FireHazard = true;
                    return r;
                }

                r.Add(EventSeverity.Good, $"{what}: {amps:0.0} A on a {b.Amps} A breaker. All good." + Measure(job, phase.Sum(l => l.Watts)));
            }
            return r;
        }

        /// <summary>240 V loads (baseboard heat, EV charger): two hots on a 2-pole breaker and a ground, no neutral.</summary>
        static EnergizeResult Energize240(Job job, EnergizeResult r)
        {
            var slot = job.NewBreakerSlot;
            var cable = job.Cable;
            var lugs = job.NewBreakerLugs;
            var b = slot.Breaker;
            bool ev = job.Kind == CircuitKind.EvCharger;
            string dev = ev ? "charger" : "heater";
            bool OnBreaker(Conductor c) => c.LandedOn != null && lugs.Contains(c.LandedOn);
            var hots = new[] { cable.Hot, cable.Hot2 };

            if (b.BrandFamily != job.Panel.BrandFamily)
            {
                r.Add(EventSeverity.Warning, "The off-brand breaker sits loosely on the bus. You hear a faint buzz.");
                r.FireHazard = true;
            }
            if (OnBreaker(cable.Ground))
            {
                r.Add(EventSeverity.Danger, $"The ground is on the breaker. The {dev}'s metal case is now live. Shock hazard!");
                r.ShockHazard = true;
                return r;
            }

            var landed = hots.Where(OnBreaker).ToList();
            if (landed.Count == 0) { r.Add(EventSeverity.Info, $"The breaker is on, but neither hot is connected to it. The {dev} stays off."); return r; }
            if (landed.Count == 1)
            {
                var other = hots.First(h => h != landed[0]);
                if (other.LandedOn != null && other.LandedOn.Kind == TerminalKind.GroundBar)
                {
                    r.Add(EventSeverity.Danger, $"One hot is on the ground bar. The {dev}'s current returns on the grounding path and the metal parts carry voltage. Shock hazard!");
                    r.ShockHazard = true;
                }
                else if (other.LandedOn != null && other.LandedOn.Kind == TerminalKind.NeutralBar)
                    r.Add(EventSeverity.Info, ev
                        ? "One hot is on the neutral bar, so the charger sees 120 V instead of 240 V. It shows a wiring fault and won't charge."
                        : "One hot is on the neutral bar, so the heater only gets 120 V and puts out a quarter of its heat. The room never warms up.");
                else
                    r.Add(EventSeverity.Info, $"Only one leg of the 240 V circuit is connected. The {dev} has no power.");
                return r;
            }
            if (landed[0].LandedOn == landed[1].LandedOn)
            {
                r.Add(EventSeverity.Info, $"Both hots are under the same breaker screw, on the same leg of the bus. There's no voltage between them, so the {dev} stays off.");
                return r;
            }

            bool groundOk = cable.Ground.LandedOn != null && Bars.Contains(cable.Ground.LandedOn.Kind);
            if (!groundOk)
            {
                if (ev)
                {
                    r.Add(EventSeverity.Info, "The charger runs its ground check at power-up and finds no ground. Its light blinks red and it refuses to charge.");
                    return r;
                }
                r.Add(EventSeverity.Warning, "No equipment ground. The heater works, but a fault would leave its metal case live instead of tripping the breaker.");
            }
            else if (cable.Ground.LandedOn.Kind == TerminalKind.NeutralBar && !job.Panel.IsServiceEquipment)
                r.Add(EventSeverity.Warning, "The ground is on the neutral bar of a feeder panel. It works, but neutral and ground must stay separate here.");

            bool loose = landed.Any(h => !h.LandedOn.Tight) || b.BrandFamily != job.Panel.BrandFamily;
            int ampacity = cable.Def.Ampacity;

            var phases = ev
                ? new List<List<Load>> { new List<Load> { new Load { Name = $"Car charging at {job.ChargerSetting} A", Watts = job.ChargerSetting * 240, Charger = true } } }
                : job.DayPhases;
            foreach (var phase in phases)
            {
                double amps = phase.Sum(l => l.Amps(240));
                r.PeakAmps = System.Math.Max(r.PeakAmps, amps);
                string what = string.Join(" + ", phase.Select(l => l.Name));
                r.LightOn = true;

                if (loose && amps > 5)
                {
                    r.Add(EventSeverity.Danger, $"{what} ({amps:0.0} A for hours): a loose terminal heats up and starts to arc. The breaker can't see it. Fire risk!");
                    r.FireHazard = true;
                    return r;
                }
                if (amps > b.Amps)
                {
                    r.Add(EventSeverity.Warning, $"{what} draws {amps:0.0} A on a {b.Amps} A breaker. It trips within minutes, every time. The breaker is too small for this load.");
                    r.BreakerTripped = true;
                    return r;
                }
                if (amps > ampacity)
                {
                    r.Add(EventSeverity.Danger, $"{what} pushes {amps:0.0} A through {cable.Def.Short} rated for {ampacity} A. The breaker holds and the cable in the wall cooks. Fire risk!");
                    r.WireOverheated = true;
                    r.FireHazard = true;
                    return r;
                }
                if (amps * 1.25 > b.Amps + 0.01)
                {
                    r.Add(EventSeverity.Warning, $"{what}: {amps:0.0} A is more than 80% of the {b.Amps} A breaker. After a couple of hours of steady load the breaker heats up and trips.");
                    r.BreakerTripped = true;
                    return r;
                }
                if (amps * 1.25 > ampacity + 0.01)
                    r.Add(EventSeverity.Warning, $"{what}: {amps:0.0} A for hours keeps {cable.Def.Short} warm. It holds, but the wire is undersized for a continuous load.");
                r.Add(EventSeverity.Good, (ev
                    ? $"{what} overnight: {amps * 240 / 1000:0.0} kW on a {b.Amps} A 2-pole breaker. The charger's light glows green."
                    : $"{what}: {amps:0.0} A on a {b.Amps} A 2-pole breaker. The room warms up.") + Measure(job, phase.Sum(l => l.Watts)));
            }

            if (ev && job.ChargerRequested > 0 && job.ChargerSetting < job.ChargerRequested)
            {
                r.Add(EventSeverity.Info, $"In the morning the owner checks the app: the car only charged at {job.ChargerSetting} A. The work order asked for {job.ChargerRequested} A.");
                r.CustomerUnhappy = true;
            }
            return r;
        }
    }
}
