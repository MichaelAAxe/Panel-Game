using System;
using System.Linq;
using PanelGame.Core;

static class Program
{
    static int failures;

    static void Check(bool ok, string name)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
        if (!ok) failures++;
    }

    static BreakerDef B(string id) => Catalog.Breakers.First(b => b.Id == id);
    static CableDef C(string id) => Catalog.Cable(id);

    /// Wires Level 1 the correct way: 15 A AFCI, 14/2, every terminal right and torqued.
    static Job Correct(CodeEdition e = CodeEdition.NEC2026)
    {
        var j = Levels.Level1(e);
        if (e == CodeEdition.NEC2026) j.Panel.BondingScrewInstalled = false; // feeder panel: bond removed
        var slot = j.Panel.Slots.First(s => !s.Preexisting);
        j.InstallBreaker(slot, B("vl15afci"));
        j.Land(j.Cable.Hot, slot.Lug);
        j.Land(j.Cable.Neutral, j.Panel.NeutralBar.First(t => t.ConductorCount == 0));
        j.Land(j.Cable.Ground, j.Panel.GroundBar.First(t => t.ConductorCount == 0));
        foreach (var c in j.Cable.Conductors) c.LandedOn.Torqued = true;
        j.Cable.ConnectorInstalled = true;
        j.DirectoryLabel = "Bedroom 2";
        return j;
    }

    static bool Has(Job j, string rule, CodeEdition e = CodeEdition.NEC2026) =>
        Inspector.Inspect(j, e).Violations.Any(v => v.RuleId == rule);

    /// Wires a scrambled work order with its answer-key breaker and cable, the right way.
    static Job Solve(Levels.Scenario sc, int seed, CodeEdition e = CodeEdition.NEC2026, string cable = null)
    {
        var j = Levels.Scrambled(e, seed, sc);
        j.Panel.BondingScrewInstalled = e == CodeEdition.NEC2023;
        j.ChangeCable(C(cable ?? j.AnswerCable));
        var def = B(j.AnswerBreaker);
        var slot = j.Panel.Slots.First(x => x.Breaker == null && j.WhyCantInstall(x, def) == null && (!def.TwoPole || j.Panel.SlotBelow(x).Breaker == null));
        Check0(j.InstallBreaker(slot, def));
        WireUp(j);
        j.DirectoryLabel = j.Room;
        if (j.Kind == CircuitKind.EvCharger) j.ChargerSetting = j.ChargerRequested;
        if (j.AcFused) j.AcFuses[0] = j.AcFuses[1] = j.Mocp;
        if (j.Kind == CircuitKind.GenInlet) { j.Panel.InterlockInstalled = true; j.Panel.InterlockSide = (slot.Index - 1) % 2; }
        return j;
    }

    static Terminal OpenNeutral(Job j) => j.Panel.NeutralBar.First(t => t.ConductorCount == 0);
    static Terminal OpenGround(Job j) => j.Panel.GroundBar.First(t => t.ConductorCount == 0);

    /// Lands the job's cable on its breaker the way an electrician would: hots on the breaker, the neutral on the neutral
    /// bar when the circuit uses one, the ground on the ground bar, a wire nut on any spare, everything torqued, and the
    /// right connector in the knockout.
    static void WireUp(Job j)
    {
        var lugs = j.NewBreakerLugs;
        var cab = j.Cable;
        j.Land(cab.Hot, lugs[0]);
        if (j.Volts == 240)
        {
            j.Land(cab.Hot2, lugs[1]);
            if (cab.Hot2.IsWhite) cab.Hot2.Reidentified = true;
        }
        if (cab.Neutral != null && j.NeedsNeutral) j.Land(cab.Neutral, OpenNeutral(j));
        j.Land(cab.Ground, OpenGround(j));
        foreach (var sp in j.SpareConductors()) { j.Unland(sp); sp.Capped = true; }
        foreach (var c in cab.Conductors) if (c.LandedOn != null) c.LandedOn.Torqued = true;
        cab.ConnectorInstalled = true; cab.ConnectorKind = cab.Def.Kind; cab.ConnectorLarge = cab.Def.LargeConnector;
    }

    static bool Passes(Job j, CodeEdition e = CodeEdition.NEC2026)
    {
        var r = Inspector.Inspect(j, e);
        foreach (var v in r.Violations) Console.WriteLine("   red tag: " + v.Section + " " + v.Message);
        return r.Passed;
    }

    /// Swaps in another breaker in the same space and lands the hots back on it.
    static void SwapBreaker(Job j, string id)
    {
        var s = j.NewBreakerSlot;
        j.InstallBreaker(s, B(id));
        var lugs = j.NewBreakerLugs;
        j.Land(j.Cable.Hot, lugs[0]); lugs[0].Torqued = true;
        if (j.Volts == 240 && lugs.Count > 1) { j.Land(j.Cable.Hot2, lugs[1]); lugs[1].Torqued = true; }
    }

    static void Check0(bool ok) { if (!ok) throw new Exception("setup failed"); }

    static Job SolveEv(bool full)
    {
        for (int seed = 1; ; seed++)
        {
            var j = Levels.Scrambled(CodeEdition.NEC2026, seed, Levels.Scenario.EvCharger);
            if ((j.ChargerRequested == 48) == full) return Solve(Levels.Scenario.EvCharger, seed);
        }
    }

    static bool Near(double v, double want, double tol) => Math.Abs(v - want) <= tol;

    static Grid On(Job j, double newWatts = 0) => Grid.Build(j, new PowerState { NewLoadWatts = newWatts });

    /// Real electricity: the solver, meter readings and the service calls.
    static void Electricity()
    {
        // a healthy house
        var j = Solve(Levels.Scenario.Bedroom, 3);
        var g = On(j, 60);
        Check(Near(g.Volts(Grid.BusA, Grid.BusB), 240, 4) && Near(g.Volts(Grid.BusA, Grid.NeutralBar), 120, 3), "bus reads 240 V leg to leg and 120 V leg to neutral");
        Check(Near(g.NewDeviceVolts, 119, 2.5) && Near(g.NewHotAmps, 0.5, 0.05), "new 60 W light gets about 119 V and draws half an amp");
        Check(g.Clamp("wire:C:hot", "wire:C:neutral") < 0.001, "clamp around the whole new cable reads zero: all current comes back on the neutral");
        Check(g.Volts(Grid.NeutralBar, Grid.GroundBar) < 1.5, "neutral to ground in the panel reads almost nothing");
        bool rooms = true;
        for (int k = 0; k < j.Panel.Circuits.Count; k++)
        {
            var c = j.Panel.Circuits[k];
            if (c.Use != CircuitUse.General || c.Rooms.Count == 0) continue;
            var (hn, hg, ng) = g.Receptacle(k);
            if (!Diagnose.Normal(hn) || ng > 3 || Math.Abs(hn - hg) > 3) { rooms = false; Console.WriteLine($"   {c.Label}: {hn:0.0} {hg:0.0} {ng:0.0}"); }
        }
        Check(rooms, "every room's receptacles read normal in a healthy house");
        Check(g.Tripped.Count == 0 && Repairs.Problems(j, g).Count == 0, "a healthy house has no problems and trips nothing");
        var off = Grid.Build(j, new PowerState { MainOn = false, NewLoadWatts = 60 });
        Check(off.Volts(Grid.BusA, Grid.NeutralBar) < 1 && Near(off.Volts(Grid.LineL1, Grid.NeutralBar), 120, 3), "main off: the bus is dead but the line lugs above the main are still live");
        var lightOff = Grid.Build(j, new PowerState { MainOn = false, BreakerOn = s => s != j.NewBreakerSlot, NewLoadWatts = 60 });
        Check(Near(lightOff.Ohms(Grid.NewEnd(j.Cable.Hot), Grid.NeutralBar), 240, 2), "ohms, power off: your hot to the neutral bar reads the 60 W bulb, about 240 ohms");
        j.Unland(j.Cable.Ground);
        var floating = Grid.Build(j, new PowerState { MainOn = false, NewLoadWatts = 60 });
        Check(double.IsInfinity(floating.Ohms(Grid.NewEnd(j.Cable.Ground), Grid.GroundBar)), "ohms: an unlanded ground reads open (OL)");
        var sim = Simulator.Energize(Solve(Levels.Scenario.Bedroom, 3), new PowerState());
        Check(sim.Events.Any(e => e.Text.Contains("Meter at the light")), "the power test reports real meter and clamp readings");
        var bonded = Solve(Levels.Scenario.Bedroom, 3); bonded.Panel.BondingScrewInstalled = true;
        var gb = On(bonded);
        Check(gb.Clamp("feeder:G") > 0.2 && Simulator.Energize(bonded, new PowerState()).Events.Any(e => e.Text.Contains("feeder ground reads")), "2026: bond screw left in puts neutral current on the feeder ground, and the clamp sees it");

        // swapped hot and neutral: the light works, but its shell is live
        var rev = Solve(Levels.Scenario.Bedroom, 3);
        rev.Land(rev.Cable.Neutral, rev.NewBreakerSlot.Lug); rev.Land(rev.Cable.Hot, rev.Panel.NeutralBar.First(t => t.ConductorCount == 0));
        foreach (var c in rev.Cable.Conductors) c.LandedOn.Torqued = true;
        var gr = On(rev, 60);
        Check(Near(gr.NewDeviceVolts, 119, 3) && Near(gr.Volts(Grid.NewFar("neutral"), Grid.NewFar("ground")), 119, 3), "reversed polarity: the light works and the white reads 120 V to ground");
        // open neutral with the light on: no voltage hot to neutral, line voltage neutral to ground
        var openN = Solve(Levels.Scenario.Bedroom, 3); openN.Unland(openN.Cable.Neutral);
        var go = On(openN, 60);
        Check(go.NewDeviceVolts < 1 && go.Volts(Grid.NewFar("neutral"), Grid.NewFar("ground")) > 115, "open neutral: 0 V hot to neutral, 120 V neutral to ground");

        // ---- service calls: broken at the start, fixed by the fix ----
        foreach (var sc in Levels.RepairScenarios)
        foreach (var ed in new[] { CodeEdition.NEC2026, CodeEdition.NEC2023 })
        {
            bool ok = true;
            for (int seed = 1; seed <= 30; seed++)
            {
                var r = Levels.Scrambled(ed, seed, sc);
                var before = Repairs.Problems(r, On(r));
                if (sc == Levels.Scenario.Backstab) FixBackstab(r);
                else if (r.FaultTerminal != null) { r.FaultTerminal.Torqued = true; }
                if (r.FaultCircuit != null) r.FaultCircuit.GfciTripped = false;
                var after = Repairs.Problems(r, On(r));
                if (!r.IsRepair || before.Count == 0 || after.Count > 0)
                {
                    ok = false;
                    Console.WriteLine($"   {sc} {ed} seed {seed}: before [{string.Join(" | ", before)}] after [{string.Join(" | ", after)}]");
                    break;
                }
            }
            Check(ok, $"{sc} ({ed}): something is wrong at the start and the fix clears it, 30 scrambles");
        }

        var ln = Levels.Scrambled(CodeEdition.NEC2026, 4, Levels.Scenario.LooseNeutral);
        int fk = ln.Panel.Circuits.IndexOf(ln.FaultCircuit);
        var gl = On(ln);
        var rec = gl.Receptacle(fk);
        double across = gl.Volts(Grid.WireEnd(fk, "N"), Grid.NeutralBar);
        Console.WriteLine($"   loose neutral: H-N {rec.hn:0.0}  H-G {rec.hg:0.0}  N-G {rec.ng:0.0}  across the neutral terminal {across:0.0} V");
        Check(Near(rec.ng, 40, 12) && rec.hn < 95 && Near(across, rec.ng, 3), "loose neutral with a heater on: about 40 V neutral to ground, and the same across the bad terminal");
        Check(Diagnose.Receptacle(rec.hn, rec.hg, rec.ng).Contains("neutral"), "the meter's hint points at the neutral");

        var lh = Levels.Scrambled(CodeEdition.NEC2026, 4, Levels.Scenario.LooseHot);
        int hk = lh.Panel.Circuits.IndexOf(lh.FaultCircuit);
        var gh = On(lh);
        var rh = gh.Receptacle(hk);
        Check(rh.hg < 100 && rh.ng < 3 && gh.Volts(Grid.WireEnd(hk, "H"), Grid.LugNode(lh.FaultCircuit.Slot.Lug)) > 15, "loose hot: low hot to ground, nothing on the neutral, volts across the breaker terminal");

        var sn = Levels.Scrambled(CodeEdition.NEC2026, 6, Levels.Scenario.ServiceNeutral);
        var gs = On(sn);
        double la = gs.Volts(Grid.BusA, Grid.NeutralBar), lb = gs.Volts(Grid.BusB, Grid.NeutralBar);
        Console.WriteLine($"   loose feeder neutral: L1-N {la:0.0}  L2-N {lb:0.0}  L1-L2 {gs.Volts(Grid.BusA, Grid.BusB):0.0}");
        Check(la < 112 && lb > 128 && Near(la + lb, gs.Volts(Grid.BusA, Grid.BusB), 0.5) && gs.Volts(Grid.BusA, Grid.BusB) > 230, "loose feeder neutral: the loaded leg sags and the other leg climbs, and the two still add up to the full 240 V across");

        var mw = Levels.Scrambled(CodeEdition.NEC2026, 8, Levels.Scenario.SharedNeutral);
        int mk = mw.Panel.Circuits.IndexOf(mw.FaultCircuit);
        var gm = On(mw);
        double toaster = gm.LoadVolts(mk, mw.FaultCircuit.Loads.First(l => l.Name == "toaster"));
        double mixer = gm.LoadVolts(mk, mw.FaultCircuit.Loads.First(l => l.Name == "stand mixer"));
        Console.WriteLine($"   shared neutral open: toaster {toaster:0} V, mixer {mixer:0} V");
        Check(toaster < 90 && mixer > 150 && Near(toaster + mixer, 240, 6), "shared neutral gone: the toaster starves and the mixer gets cooked");

        var og = Levels.Scrambled(CodeEdition.NEC2026, 9, Levels.Scenario.OpenGround);
        int ok2 = og.Panel.Circuits.IndexOf(og.FaultCircuit);
        var gg = On(og);
        var ro = gg.Receptacle(ok2);
        Check(ro.hg < 5 && ro.ng > 100 && Diagnose.Normal(ro.hn) && Math.Abs(gg.V(Grid.FarEnd(ok2, "G"))) > 100, "open ground with a leaky appliance: hot to ground 0, neutral to ground 120, the frame is live");

        var gf = Levels.Scrambled(CodeEdition.NEC2026, 10, Levels.Scenario.TrippedGfci);
        int gk = gf.Panel.Circuits.IndexOf(gf.FaultCircuit);
        var rg2 = On(gf).Receptacle(gk);
        bool lugLive = Near(On(gf).Volts(Grid.LugNode(gf.FaultCircuit.Slot.Lug), Grid.NeutralBar), 120, 4);
        Check(rg2.hn < 1 && rg2.hg < 1 && lugLive, "tripped GFCI: the outlets read dead while the breaker terminal reads 120 V");

        // every scrambled house: each room with receptacles has a circuit, every circuit has a neutral (if it needs one) and a ground
        bool wired = true;
        for (int sd = 1; sd <= 120; sd++)
        {
            var hj = Levels.Scrambled(CodeEdition.NEC2026, sd);
            var plan = Houses.Get(hj.HouseId);
            foreach (var room in plan.Rooms.Where(r => r.Use != RoomUse.Utility))
                if (!hj.Panel.Circuits.Any(c => c.Rooms.Contains(room.Name))) { wired = false; Console.WriteLine($"   seed {sd}: no circuit for {room.Name}"); }
            foreach (var c in hj.Panel.Circuits)
                if (c.Ground == null || (c.Use != CircuitUse.Fixed240 && c.Neutral == null)) { wired = false; Console.WriteLine($"   seed {sd}: {c.Label} is missing a neutral or ground"); }
            if (!wired) break;
        }
        Check(wired, "every room has a circuit, and every circuit lands its neutral and ground, 120 houses");
    }

    /// v0.3: 3-wire cable, spares and wire nuts, connector sizes, and the new appliance circuits.
    static void Appliances()
    {
        // ---- 3-wire cable on a 120 V circuit: the red is a spare ----
        var b3 = Solve(Levels.Scenario.Bedroom, 3, CodeEdition.NEC2026, "nm14-3");
        Check(b3.Cable.Conductors.Count() == 4 && b3.Cable.Hot2.Color == "red" && b3.Cable.Neutral.IsWhite, "14/3 has a black, a red, a white and a ground");
        Check(Passes(b3) && Simulator.Energize(b3).LightOn, "14/3 on a bedroom circuit with the red capped passes and lights the room");
        b3.Cable.Hot2.Capped = false;
        Check(Has(b3, "spare-conductor"), "a spare red with a bare end fails");
        b3.Land(b3.Cable.Hot2, OpenNeutral(b3)); b3.Cable.Hot2.LandedOn.Torqued = true;
        Check(Has(b3, "spare-conductor"), "a spare red landed on the neutral bar fails");
        var red = Solve(Levels.Scenario.Bedroom, 3, CodeEdition.NEC2026, "nm14-3");
        red.Land(red.Cable.Hot2, red.NewBreakerLugs[0]); red.Unland(red.Cable.Hot); red.Cable.Hot.Capped = true; red.NewBreakerLugs[0].Torqued = true;
        Check(red.ActiveHot == red.Cable.Hot2 && Passes(red) && Simulator.Energize(red).LightOn, "using the red as the hot and capping the black works too");
        Check(Near(On(red, 60).NewDeviceVolts, 119, 2.5), "the meter reads the red's 120 V at the light");
        var land = Solve(Levels.Scenario.Bedroom, 3, CodeEdition.NEC2026, "nm14-3");
        land.Land(land.Cable.Hot2, land.NewBreakerLugs[0]);
        Check(Has(land, "one-wire-per-lug") && Has(land, "spare-conductor"), "black and red under one breaker screw fails");

        // ---- 240 V loads on 3-wire: the white is the spare ----
        var wh3 = Solve(Levels.Scenario.WaterHeater, 2, CodeEdition.NEC2026, "nm10-3");
        Check(Passes(wh3) && Simulator.Energize(wh3).Satisfied, "10/3 to a water heater with the white capped passes");
        wh3.Land(wh3.Cable.Neutral, OpenNeutral(wh3)); wh3.Cable.Neutral.LandedOn.Torqued = true;
        Check(!Has(wh3, "spare-conductor"), "an unused white landed on the neutral bar is allowed");

        // ---- connector sizes ----
        var big = SolveEv(false);
        big.Cable.ConnectorLarge = false;
        Check(Has(big, "fitting-size"), "6 AWG cable in a 3/8 in connector fails");
        var small = Solve(Levels.Scenario.Bedroom, 3); small.Cable.ConnectorLarge = true;
        Check(Has(small, "fitting-size"), "14/2 in a 3/4 in connector fails");
        var sum = Solve(Levels.Scenario.Bedroom, 3, CodeEdition.NEC2026, "nm14-3");
        Check(sum.MaterialCost > 0 && sum.CableFeet == (int)Math.Ceiling(sum.RunMeters * 3.281) + 6, "material cost counts the feet pulled for this run");

        // ---- water heater ----
        var wh = Solve(Levels.Scenario.WaterHeater, 4);
        Check(Passes(wh) && Simulator.Energize(wh).Satisfied && wh.DayPhases.Max(p => p.Sum(l => l.Watts)) == 4500, "water heater: 30 A 2-pole and 10/2 pass; the elements never run together");
        SwapBreaker(wh, "vl40-2");
        Check(Has(wh, "appliance-rating") && Has(wh, "wire-size"), "a 40 A breaker on the water heater fails its nameplate and 10 AWG");
        var wh12 = Solve(Levels.Scenario.WaterHeater, 4, CodeEdition.NEC2026, "nm12-2"); SwapBreaker(wh12, "vl20-2");
        var whSim = Simulator.Energize(wh12);
        Check(Has(wh12, "continuous") && whSim.BreakerTripped, "20 A on a 4,500 W water heater fails 125% (422.13) and trips after a while");

        // ---- A/C condenser ----
        Job AcWith(double mca)
        {
            for (int sd = 1; ; sd++)
            {
                var a = Levels.Scrambled(CodeEdition.NEC2026, sd, Levels.Scenario.AirConditioner);
                if (Math.Abs(a.Mca - mca) < 0.01) return Solve(Levels.Scenario.AirConditioner, sd);
            }
        }
        var ac = AcWith(18.6);
        Check(ac.AnswerCable == "nm12-2" && Passes(ac) && Simulator.Energize(ac).Satisfied, "A/C MCA 18.6 / max 30: a 30 A GFCI breaker on 12 AWG passes (240.4(G))");
        var acNoGfci = AcWith(18.6); SwapBreaker(acNoGfci, "vl30-2");
        Check(Has(acNoGfci, "gfci"), "A/C without GFCI fails 210.8(F) in 2026");
        Check(Has(acNoGfci, "gfci", CodeEdition.NEC2023), "and in the 2023 era, now that the HVAC exception has expired");
        var acBig = AcWith(18.6); SwapBreaker(acBig, "vl35-2");
        Check(Has(acBig, "ac-nameplate"), "a 35 A breaker over a 30 A nameplate maximum fails 440");
        var acThin = AcWith(18.6); acThin.ChangeCable(C("nm14-2")); WireUp(acThin);
        Check(Has(acThin, "ac-nameplate") && !Has(acThin, "wire-size"), "14 AWG under an 18.6 A MCA fails the nameplate, not 240.4(D)");
        var acSmall = AcWith(26.3); SwapBreaker(acSmall, "vl25-2");
        var acTrip = Simulator.Energize(acSmall);
        Check(acTrip.BreakerTripped && !acTrip.Satisfied, "a breaker under the MCA trips when the compressor starts");

        // ---- dryer: 120/240 V, 4-wire, GFCI ----
        var dr = Solve(Levels.Scenario.Dryer, 5);
        var drSim = Simulator.Energize(dr, new PowerState());
        foreach (var ev in drSim.Events) Console.WriteLine("   " + ev.Severity + ": " + ev.Text);
        Check(Passes(dr) && drSim.Satisfied, "dryer: 30 A 2-pole GFCI and 10/3 pass and dry clothes");
        Check(drSim.Events.Any(x => x.Text.Contains("X-Y 2") && x.Text.Contains("X-N 1")), "the dryer's receptacle reads about 240 V across the hots and 120 V hot to neutral");
        var g3 = Grid.Build(dr, new PowerState { NewLoadWatts = 5000, NewLoad120Watts = 400 });
        double ib = g3.NewWireAmps(dr.Cable.Hot), ir = g3.NewWireAmps(dr.Cable.Hot2), iw = g3.NewWireAmps(dr.Cable.Neutral);
        Check(Near(ib - ir, iw, 0.2) && Near(iw, 3.3, 0.3), "the black carries the motor too: the difference between the hots comes back on the white");
        var dr2 = Solve(Levels.Scenario.Dryer, 5, CodeEdition.NEC2026, "nm10-2");
        Check(Has(dr2, "four-wire") && !Simulator.Energize(dr2).Satisfied, "10/2 to a dryer fails 250.140, and with no neutral it won't start");
        var drN = Solve(Levels.Scenario.Dryer, 5); drN.Unland(drN.Cable.Neutral);
        Check(Simulator.Energize(drN).Events.Any(x => x.Text.Contains("won't start")), "dryer with an open neutral: the drum motor won't start");
        var drL = Solve(Levels.Scenario.Dryer, 5); drL.Unland(drL.Cable.Hot2);
        Check(Simulator.Energize(drL).Events.Any(x => x.Text.Contains("never gets hot")), "dryer with one leg open: the drum turns but no heat");
        var drG = Solve(Levels.Scenario.Dryer, 5); drG.Land(drG.Cable.Neutral, OpenGround(drG)); drG.Cable.Neutral.LandedOn.Torqued = true;
        var drGs = Simulator.Energize(drG);
        Check(drGs.BreakerTripped && Has(drG, "terminations"), "dryer neutral on the ground bar: the GFCI breaker trips, and it fails inspection");
        var drX = Solve(Levels.Scenario.Dryer, 5); SwapBreaker(drX, "vl30-2");
        Check(Has(drX, "gfci"), "dryer without GFCI fails 210.8(A) (laundry, 240 V receptacles)");
        var drSwap = Solve(Levels.Scenario.Dryer, 5);
        drSwap.Land(drSwap.Cable.Neutral, drSwap.NewBreakerLugs[1]); drSwap.Land(drSwap.Cable.Hot2, OpenNeutral(drSwap));
        foreach (var c in drSwap.Cable.Conductors) if (c.LandedOn != null) c.LandedOn.Torqued = true;
        Check(Simulator.Energize(drSwap).FireHazard, "red and white swapped: the 120 V motor gets 240 V");

        // ---- range ----
        var rg = Solve(Levels.Scenario.Range, 6);
        Check(Passes(rg) && Simulator.Energize(rg).Satisfied, "range: 40 A 2-pole GFCI and 8/3 pass and cook");
        var rg50 = Solve(Levels.Scenario.Range, 6); SwapBreaker(rg50, "vl50-2gfci");
        Check(Has(rg50, "wire-size"), "50 A on 8/3 NM fails (40 A at 60 C)");
        var rg6 = Solve(Levels.Scenario.Range, 6, CodeEdition.NEC2026, "nm6-3"); SwapBreaker(rg6, "vl50-2gfci");
        Check(Passes(rg6), "50 A on 6/3 NM passes");
        var rg60 = Solve(Levels.Scenario.Range, 6, CodeEdition.NEC2026, "nm6-3"); SwapBreaker(rg60, "vl60-2");
        Check(Has(rg60, "appliance-rating") && Has(rg60, "gfci"), "60 A on a 50 A range receptacle fails, and it needs GFCI");
        var rg30 = Solve(Levels.Scenario.Range, 6); SwapBreaker(rg30, "vl30-2gfci");
        Check(Has(rg30, "min-rating"), "30 A for a range that asks for 40 fails");

        // ---- dishwasher ----
        var dw = Solve(Levels.Scenario.Dishwasher, 7);
        Check(Passes(dw) && Simulator.Energize(dw).Satisfied, "dishwasher: 15 A dual function and 14/2 pass");
        var dwA = Solve(Levels.Scenario.Dishwasher, 7); SwapBreaker(dwA, "vl15afci");
        Check(Inspector.Inspect(dwA, CodeEdition.NEC2026).Violations.Any(v => v.RuleId == "gfci" && v.Message.Contains("210.8(D)")), "dishwasher without GFCI fails 210.8(D)");

        // ---- v1.2 tankless water heaters ----
        var gt = Solve(Levels.Scenario.GasTankless, 7);
        Check(Passes(gt) && Simulator.Energize(gt).Satisfied, "gas tankless: 15 A GFCI and 14/2 to a dedicated receptacle pass");
        var gt20 = Solve(Levels.Scenario.GasTankless, 7, CodeEdition.NEC2026, "nm12-2"); SwapBreaker(gt20, "vl20gfci");
        Check(Has(gt20, "appliance-rating"), "gas tankless on a 20 A breaker fails the 15 A the unit asks for");
        var gtA = Solve(Levels.Scenario.GasTankless, 7); SwapBreaker(gtA, "vl15afci");
        Check(Has(gtA, "gfci"), "gas tankless receptacle in the garage needs GFCI");
        foreach (int seed in new[] { 3, 7, 11, 19 })
        {
            var et = Solve(Levels.Scenario.ElectricTankless, seed);
            Check(Passes(et) && Simulator.Energize(et).Satisfied, $"electric tankless seed {seed}: the manual's breaker on 6/2 passes, not upsized 125%");
        }
        // ---- v1.3 HVAC feeds ----
        var acSizes = new System.Collections.Generic.HashSet<int>(); int fusedN = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            var acj = Solve(Levels.Scenario.AirConditioner, seed);
            acSizes.Add(acj.Mocp); if (acj.AcFused) fusedN++;
            if (!(Passes(acj) && Simulator.Energize(acj).Satisfied)) { Check(false, $"A/C seed {seed} ({acj.Mca} A MCA, {acj.Mocp} A max) passes with its answer"); break; }
        }
        Check(acSizes.Count >= 6 && fusedN > 5 && fusedN < 55, "A/C condensers come in many sizes, some with fusible disconnects");
        Job FusedAc() { for (int sd = 1; ; sd++) { var x = Solve(Levels.Scenario.AirConditioner, sd); if (x.AcFused && x.Mca > 16) return x; } }
        var fa = FusedAc(); fa.AcFuses[1] = 0;
        Check(Has(fa, "ac-fuses") && !Simulator.Energize(fa).Satisfied, "fusible A/C disconnect with an empty clip: one leg dead, and it fails");
        var fb = FusedAc(); fb.AcFuses[0] = fb.AcFuses[1] = 60;
        Check(Has(fb, "ac-fuses") || fb.Mocp == 60, "fuses over MAX FUSE fail");
        var fc = FusedAc(); fc.AcFuses[0] = fc.AcFuses[1] = 15;
        Check(Has(fc, "ac-fuses") && !Simulator.Energize(fc).Satisfied, "fuses under the MCA blow on the compressor start and fail");
        Check(fc.WhyCantFuse(fc.AcDiscAmps <= 30 ? 40 : 20) != null && fc.WhyCantFuse(fc.AcDiscAmps <= 30 ? 30 : 60) == null, "fuse class has to fit the disconnect's clips");
        var spots = new System.Collections.Generic.HashSet<string>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var ah = Solve(Levels.Scenario.AirHandler, seed);
            spots.Add(ah.Location);
            if (!(Passes(ah) && Simulator.Energize(ah).Satisfied)) { Check(false, $"air handler seed {seed} ({ah.Mca} A MCA) passes with its answer"); break; }
        }
        Check(spots.Contains("Attic") && spots.Contains("Crawl space"), "air handlers go in the attic and the crawl space");
        Job AhOf(double mca) { for (int sd = 1; ; sd++) { var x = Levels.Scrambled(CodeEdition.NEC2026, sd, Levels.Scenario.AirHandler); if (System.Math.Abs(x.Mca - mca) < 0.01) return Solve(Levels.Scenario.AirHandler, sd); } }
        var ah10 = AhOf(56.5); ah10.ChangeCable(C("nm6-2")); WireUp(ah10);
        Check(Has(ah10, "ac-nameplate"), "10 kW heat strips on 6/2 NM (55 A) fail the 56.5 A MCA");
        var ah5 = AhOf(30.4); ah5.ChangeCable(C("nm10-2")); WireUp(ah5); SwapBreaker(ah5, "vl30-2");
        Check(Has(ah5, "ac-nameplate"), "5 kW heat strips on 10/2 (30 A) fail the 30.4 A MCA");
        var ah8 = AhOf(46.0); SwapBreaker(ah8, "vl40-2");
        Check(!Simulator.Energize(ah8).Satisfied, "8 kW heat strips on a 40 A breaker trip on a cold night");
        var tsp = new System.Collections.Generic.HashSet<string>();
        for (int seed = 1; seed <= 30; seed++) { var t = Solve(Levels.Scenario.GasTankless, seed); tsp.Add(t.Location); if (!Passes(t)) { Check(false, $"gas tankless seed {seed} in the {t.Location} passes"); break; } }
        Check(tsp.Contains("Garage") && tsp.Contains("Utility room"), "tankless heaters go in the garage or the utility room");
        Job TanklessIn(Levels.Scenario sc, string where) { for (int sd = 1; ; sd++) { var x = Levels.Scrambled(CodeEdition.NEC2026, sd, sc); if (x.Location == where) return Solve(sc, sd); } }
        var gu = TanklessIn(Levels.Scenario.GasTankless, "Utility room"); SwapBreaker(gu, "vl15");
        Check(Has(gu, "gfci"), "gas tankless in the utility room still needs GFCI (every tankless does)");
        var eu = TanklessIn(Levels.Scenario.ElectricTankless, "Utility room"); SwapBreaker(eu, eu.Mocp > 0 ? $"vl{eu.Mocp}-2" : (eu.MinBreakerAmps == 60 ? "vl60-2" : "vl50-2"));
        Check(Has(eu, "gfci"), "electric tankless on a plain 2-pole breaker fails: it needs a 2-pole GFCI");
        var etS = Solve(Levels.Scenario.ElectricTankless, 7); SwapBreaker(etS, "vl30-2");
        Check(!Passes(etS), "electric tankless on a 30 A breaker fails");
    }

    /// v0.3: the service truck, the supply house and the payday.
    static void Truck()
    {
        var p = new Profile();
        Check(p.Truck.Count("nm14-2") == 250 && p.Truck.Count("vl15afci") == 2 && p.Truck.Used < p.Truck.Capacity, "the starter van carries common stock with room to spare");
        var box = new OrderLine { Def = SupplyHouse.Get("nm10-3") };
        Check(p.WhyCantOrder(new[] { box }) == null && p.PriceOf(box) == 330, "a 250 ft box of 10/3 is $330 at the counter");
        int money = p.Money;
        Check(p.Order(new[] { box }) && p.Truck.Count("nm10-3") == 250 && p.Money == 0 && p.Account == 330 - money, "an order is paid in cash first, the rest goes on the account");
        var huge = new OrderLine { Def = SupplyHouse.Get("nm6-3"), Count = 12 };
        Check(p.WhyCantOrder(new[] { huge }).Contains("won't fit"), "the van can't take more than its shelves hold");
        Check(p.WhyCantOrder(new[] { new OrderLine { Def = SupplyHouse.Get("lever") } }) == null && SupplyHouse.Get("lever").Kind == StockKind.Lever, "lever connectors are on the counter now, a box of 50");
        p.Account = Profile.CreditLimit;
        Check(p.WhyCantOrder(new[] { new OrderLine { Def = SupplyHouse.Get("vl20") } }).Contains("account"), "no cash and a maxed-out account: no order");
        p.Account = 0; p.Money = 1000;
        Check(p.WhyCantUpgrade(SupplyHouse.Upgrade("bins")).Contains("shelving"), "stacking bins need the shelving first");
        int cap = p.Truck.Capacity;
        Check(p.BuyUpgrade(SupplyHouse.Upgrade("shelving")) && p.Truck.Capacity == cap + 60 && p.Money == 650, "shelving adds 60 units of room for $350");
        p.BuyUpgrade(SupplyHouse.Upgrade("bins"));
        Check(p.Truck.SupplyRunMinutes == 30, "with the bins, a supply run takes 30 minutes");

        // a finished job takes its materials off the truck
        var job = Solve(Levels.Scenario.Bedroom, 3, CodeEdition.NEC2026, "nm14-3");
        var q = new Profile { Money = 0, Account = 100 };
        q.Truck.Add("nm14-3", 250);
        int had = q.Truck.Count("nm14-3");   // the starter's rough-in kit carries a short coil of 14/3 too
        int feet = job.CableFeet;
        var pay = q.CompleteJob(job, true, Simulator.Energize(job), 45);
        Check(q.Truck.Count("nm14-3") == had - feet && q.Truck.Count("vl15afci") == 1 && q.Truck.Count("nmc38") == 24 && q.Truck.Count("wirenut") == 99,
            "payday takes the breaker, the feet pulled, a connector and a wire nut off the truck");
        Check(pay.Notes.Count == 4 && q.Account == 0 && pay.Lines.Any(l => l.what.Contains("account") && l.dollars == -100), "the payday lists what was used and pays off the account");

        // saves
        q.Truck.Upgrades.Add("ladderrack");
        var back = Profile.Deserialize(q.Serialize());
        Check(back.Truck.Count("nm14-3") == q.Truck.Count("nm14-3") && back.Truck.Has("ladderrack") && back.Account == q.Account && back.Truck.Stock.Count == q.Truck.Stock.Count, "the truck's stock, upgrades and account save and load");
        var old = Profile.Deserialize("money=500\nxp=10\n");
        Check(old.Money == 500 && old.Truck.Count("nm12-2") == 250, "a save from before v0.3 gets the starter van");
        var emptied = new Profile(); emptied.Truck.Stock.Clear();
        Check(Profile.Deserialize(emptied.Serialize()).Truck.Stock.Count == 0, "an empty van stays empty after loading");
        Check(SupplyHouse.Items.Count(d => d.Kind == StockKind.Cable) == Catalog.Cables.Count && SupplyHouse.Items.Count(d => d.Kind == StockKind.Breaker) == Catalog.Breakers.Count,
            "the supply house stocks every cable and breaker in the catalog");
        Check(ToolTree.All.GroupBy(t => t.Branch).All(gr => gr.Select(t => t.Tier).Distinct().OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3 })), "every tool branch has tiers 1, 2 and 3, so each can be bought in order");
    }


    // ================= v0.4: device work =================

    /// Reports a refused step without stopping the run (a refused step means the solve below it is wrong too).
    static void Ok(string why, string step)
    {
        if (why == null) return;
        Console.WriteLine($"   setup refused at {step}: {why}");
        failures++;
    }

    /// Plate off and the old device pulled out on its wires, the way you open a box.
    static DeviceBox Open(Job j)
    {
        var b = j.Box;
        Ok(b.WhyCantRemovePlate(), "plate off");
        b.PlateOn = false;
        if (b.Old != null) { Ok(b.WhyCantPullOut(b.Old), "pull out"); b.Old.InBox = false; }
        return b;
    }

    static BoxDevice NewDevice(Job j, string id)
    {
        // the customer's color; a test about something else doesn't care about duplex or decorator
        if (Devices.Get(id)?.Kind != DeviceKind.Disconnect) id = Devices.Colored(Devices.BaseOf(id), j.Box.WantColor);
        if (j.Box.WantDecora.HasValue && Devices.Get(id).IsReceptacle && Devices.Get(id).Decora != j.Box.WantDecora.Value) j.Box.WantDecora = null;
        Ok(j.Box.WhyCantPlaceNew(Devices.Get(id)), "place " + id);
        return j.Box.New = BoxDevice.Create(Devices.Get(id), "n");
    }

    /// Lands a wire and tightens the screw (torque: a lug tightened to its label value).
    static void Put(Job j, Conductor w, Terminal t, bool torque = false)
    {
        Ok(j.Box.WhyCantLand(w, t), "land " + w.Id + " on " + t.Label);
        j.Land(w, t);
        if (torque) t.Torqued = true; else t.Snug = true;
    }

    /// The wire on the old device's green screw: the bundle's bare pigtail, or the cable's own ground.
    static Conductor GroundLead(DeviceBox b) => b.Old.T("G").Landed.FirstOrDefault();

    /// Old device set aside, the new one screwed in, RESET pressed on a GFCI, the plate on.
    static void CloseUp(Job j, string plate = null)
    {
        var b = j.Box;
        if (b.Old != null) { Ok(b.WhyCantRemoveOld(), "remove the old device"); b.Old = null; }
        Ok(b.WhyCantMount(b.New), "mount");
        b.New.InBox = true;
        Ok(b.WhyCantPlate(plate), "plate");
        b.NewPlateId = plate; b.PlateOn = true;
        if (b.New.Def.Protective && BoxCheck.CanReset(BoxCheck.Live(j, reset: false), b.New)) b.New.Tripped = false;
    }

    static string PlateFor(DeviceBox b, BoxDevice d) =>
        d.Def.PlateStyle == "cover" || (d.Def.PlateStyle == b.OldPlate && (b.WantColor == null || b.OldPlateColor == b.WantColor)) ? null
        : Devices.Colored(Devices.PlateFor(d.Def.PlateStyle), b.WantColor);

    /// Receptacle swap done right: line on the top screws (or LINE), load on the bottom (or LOAD), ground lead on green.
    static Job SolveReceptacle(int seed, CodeEdition e = CodeEdition.NEC2026, string id = null, bool reverse = false)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.ReceptacleSwap);
        var b = Open(j);
        var brk = j.Panel.Circuits[b.Circuit].Slot.Breaker;
        var d = NewDevice(j, id ?? (brk.HasArcFault ? "rec15tr" : "afci15"));
        bool prot = d.Def.Protective;
        Put(j, b.Line.Wire(reverse ? "N" : "H"), d.T(prot ? "LH" : "B1"));
        Put(j, b.Line.Wire(reverse ? "H" : "N"), d.T(prot ? "LN" : "S1"));
        if (b.Load != null)
        {
            Put(j, b.Load.Wire(reverse ? "N" : "H"), d.T(prot ? "OH" : "B2"));
            Put(j, b.Load.Wire(reverse ? "H" : "N"), d.T(prot ? "ON" : "S2"));
        }
        Put(j, GroundLead(b), d.T("G"));
        CloseUp(j, PlateFor(b, d));
        return j;
    }

    static Job FindReceptacle(Func<Job, bool> want, CodeEdition e = CodeEdition.NEC2026)
    {
        for (int seed = 1; seed < 400; seed++)
        {
            var j = Levels.Scrambled(e, seed, Levels.Scenario.ReceptacleSwap);
            if (want(j)) return j;
        }
        throw new Exception("no such receptacle job");
    }

    static int SeedOf(Levels.Scenario sc, Func<Job, bool> want)
    {
        for (int seed = 1; seed < 400; seed++) if (want(Levels.Scrambled(CodeEdition.NEC2026, seed, sc))) return seed;
        throw new Exception("no seed for " + sc);
    }

    /// GFCI swap done right: a dual-function device where the room needs AFCI too, supply on LINE, the rest on LOAD.
    static Job SolveGfci(int seed, CodeEdition e = CodeEdition.NEC2026, bool reversed = false, bool allOnLine = false)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.GfciSwap);
        var b = Open(j);
        var brk = j.Panel.Circuits[b.Circuit].Slot.Breaker;
        bool afci = DeviceRules.AfciRoom(b.Room) && !brk.HasArcFault;
        var d = NewDevice(j, afci ? "dfr20" : brk.Amps >= 20 ? "gfci20" : "gfci15");
        var gl = GroundLead(b);
        if (allOnLine && b.Load != null)
        {
            // both cables on LINE through pigtails: the outlets past it work but aren't protected
            var (ha, hb) = b.AddPigtail("black"); var (na, nb) = b.AddPigtail("white");
            foreach (var w in new[] { b.Line.Wire("H"), b.Load.Wire("H"), b.Line.Wire("N"), b.Load.Wire("N") }) j.Unland(w);
            b.Splice(j, true, b.Line.Wire("H"), b.Load.Wire("H"), ha); b.SplicesMadeLever++;
            b.Splice(j, true, b.Line.Wire("N"), b.Load.Wire("N"), na); b.SplicesMadeLever++;
            Put(j, hb, d.T("LH")); Put(j, nb, d.T("LN"));
        }
        else
        {
            // reversed: the cable from the panel on LOAD and the one going on to the other outlets on LINE
            var onLine = reversed && b.Load != null ? b.Load : b.Line;
            var onLoad = reversed ? b.Line : b.Load;
            if (b.Load == null) onLoad = null;
            Put(j, onLine.Wire("H"), d.T("LH"));
            Put(j, onLine.Wire("N"), d.T("LN"));
            if (onLoad != null)
            {
                Put(j, onLoad.Wire("H"), d.T("OH"));
                Put(j, onLoad.Wire("N"), d.T("ON"));
            }
        }
        Put(j, gl, d.T("G"));
        CloseUp(j, PlateFor(b, d));
        return j;
    }

    static Job SolveDimmer(int seed, CodeEdition e = CodeEdition.NEC2026, bool inNeutral = false)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.DimmerSwap);
        var b = Open(j);
        var d = NewDevice(j, "dimmer");
        if (inNeutral)
        {
            // the hots spliced together and the dimmer put in the neutrals: the light dims, but its socket stays live
            j.Unland(b.Line.Wire("N")); j.Unland(b.LightCable.Wire("N"));
            j.Unland(b.Line.Wire("H")); j.Unland(b.LightCable.Wire("H"));
            b.Splice(j, false, b.Line.Wire("H"), b.LightCable.Wire("H")); b.SplicesMadeNut++;
            Put(j, b.Line.Wire("N"), d.T("T1"));
            Put(j, b.LightCable.Wire("N"), d.T("T2"));
        }
        else
        {
            Put(j, b.Line.Wire("H"), d.T("T1"));
            Put(j, b.LightCable.Wire("H"), d.T("T2"));
        }
        Put(j, GroundLead(b), d.T("G"));
        CloseUp(j, PlateFor(b, d));
        return j;
    }

    /// The junction box's wire nuts off, the disconnect hung in its place: panel on L1/L2, whip on T1/T2, both grounds
    /// on the ground bar, every lug torqued.
    static Job SolveDisconnect(int seed, CodeEdition e = CodeEdition.NEC2026, bool swapped = false, bool torque = true)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.WhDisconnect);
        var b = j.Box;
        b.PlateOn = false;
        foreach (var w in b.Wires.ToList()) j.Unland(w);
        var d = NewDevice(j, "disc30");
        var supply = swapped ? b.Load : b.Line;
        var whip = swapped ? b.Line : b.Load;
        Put(j, supply.Wire("H"), d.T("L1"), torque);
        Put(j, supply.Wire("H2"), d.T("L2"), torque);
        Put(j, whip.Wire("H"), d.T("T1"), torque);
        Put(j, whip.Wire("H2"), d.T("T2"), torque);
        Put(j, b.Line.Wire("G"), d.T("GB"), torque);
        Put(j, b.Load.Wire("G"), d.T("GB"), torque);
        CloseUp(j);
        return j;
    }

    /// The A/C condenser's junction box replaced with a rainproof fusible disconnect, fused at the nameplate's MAX FUSE.
    static Job SolveAc(int seed, CodeEdition e = CodeEdition.NEC2026, string disc = null, int fuse = -1, bool torque = true)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.AcDisconnect);
        var b = j.Box;
        b.PlateOn = false;
        foreach (var w in b.Wires.ToList()) j.Unland(w);
        var d = NewDevice(j, disc ?? (b.UnitMocp > 30 ? "disc60f" : "disc30f"));
        Put(j, b.Line.Wire("H"), d.T("L1"), torque);
        Put(j, b.Line.Wire("H2"), d.T("L2"), torque);
        Put(j, b.Load.Wire("H"), d.T("T1"), torque);
        Put(j, b.Load.Wire("H2"), d.T("T2"), torque);
        Put(j, b.Line.Wire("G"), d.T("GB"), torque);
        Put(j, b.Load.Wire("G"), d.T("GB"), torque);
        if (d.Def.Fusible)
        {
            int a = fuse < 0 ? b.UnitMocp : fuse;
            for (int k = 0; k < 2; k++) if (a > 0) { Ok(b.WhyCantFuse(k, a), "fuse"); d.Fuses[k] = a; }
        }
        CloseUp(j);
        return j;
    }

    /// The outdoor receptacle: a weather-resistant GFCI under an in-use (bubble) cover.
    static Job SolveOutdoor(int seed, CodeEdition e = CodeEdition.NEC2026, string id = null, string cover = "cover-inuse")
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.OutdoorReceptacle);
        var b = Open(j);
        var brk = j.Panel.Circuits[b.Circuit].Slot.Breaker;
        var d = NewDevice(j, id ?? (brk.Amps >= 20 ? "gfci20wr" : "gfci15wr"));
        var gl = GroundLead(b);
        Put(j, b.Line.Wire("H"), d.T("LH"));
        Put(j, b.Line.Wire("N"), d.T("LN"));
        if (b.Load != null) { Put(j, b.Load.Wire("H"), d.T("OH")); Put(j, b.Load.Wire("N"), d.T("ON")); }
        Put(j, gl, d.T("G"));
        CloseUp(j, cover);
        return j;
    }

    /// The doorbell transformer swapped: cover off, the old one's wire nuts and bell wires off, the new one through the
    /// knockout, its leads wire-nutted black to black, white to white, green to bare, the bell wire on its screws.
    static Job SolveDoorbell(int seed, CodeEdition e = CodeEdition.NEC2026, string id = "bell16-30", bool lineOnScrews = false, bool groundLead = true, bool coverOn = true)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.Doorbell);
        var b = j.Box;
        Ok(b.WhyCantRemovePlate(), "cover off");
        b.PlateOn = false;
        foreach (var t in b.Splices.ToList()) foreach (var w in t.Landed.ToList()) j.Unland(w);
        foreach (var w in b.Old.Wires.ToList()) j.Unland(w);
        Ok(b.WhyCantRemoveOld(), "old transformer off");
        b.Old = null;
        var d = NewDevice(j, id);
        d.InBox = true;
        var bell = b.Cables.First(c => c.Role == CableRole.Bell);
        if (lineOnScrews)
        {
            // the bell wire twisted straight onto the 120 V splices, the transformer's screws left empty
            b.Splice(j, false, b.Line.Wire("H"), d.Leads.Wire("H"), bell.Wire("R"));
            b.Splice(j, false, b.Line.Wire("N"), d.Leads.Wire("N"), bell.Wire("W"));
        }
        else
        {
            b.Splice(j, false, b.Line.Wire("H"), d.Leads.Wire("H"));
            b.Splice(j, false, b.Line.Wire("N"), d.Leads.Wire("N"));
            Put(j, bell.Wire("R"), d.T("S1")); Put(j, bell.Wire("W"), d.T("S2"));
        }
        if (groundLead) b.Splice(j, false, b.Line.Wire("G"), d.Leads.Wire("G"));
        else { b.Line.Wire("G").Capped = true; d.Leads.Wire("G").Capped = true; }
        b.SplicesMadeNut += 3;
        if (coverOn) { Ok(b.WhyCantPlate(null), "cover on"); b.PlateOn = true; }
        return j;
    }

    /// The hallway smoke alarm: twisted off, the old harness unspliced, the new alarm's black, white and red wire-nutted to
    /// both cables' black, white and red, twisted back on.
    static Job SolveSmoke(int seed, string id = null, bool redToHot = false, bool skipRed = false, CodeEdition e = CodeEdition.NEC2026)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.SmokeAlarm);
        var b = j.Box;
        b.PlateOn = false;
        foreach (var t in b.Splices.ToList()) foreach (var w in t.Landed.ToList()) j.Unland(w);
        Ok(b.WhyCantRemoveOld(), "old alarm off");
        b.Old = null;
        Ok(b.WhyCantPlaceNew(Devices.Get(id ?? (b.WantCo ? "smoke-co" : "smoke-pe"))), "new alarm");
        var d = NewDevice(j, id ?? (b.WantCo ? "smoke-co" : "smoke-pe"));
        d.InBox = true;
        var x = b.Cables[0]; var y = b.Cables[1];
        if (redToHot) b.Splice(j, false, x.Wire("H"), y.Wire("H"), d.Leads.Wire("H"), d.Leads.Wire("R"));
        else b.Splice(j, false, x.Wire("H"), y.Wire("H"), d.Leads.Wire("H"));
        b.Splice(j, false, x.Wire("N"), y.Wire("N"), d.Leads.Wire("N"));
        if (!skipRed && !redToHot) b.Splice(j, false, x.Wire("R"), y.Wire("R"), d.Leads.Wire("R"));
        else { b.Splice(j, false, x.Wire("R"), y.Wire("R")); if (skipRed) d.Leads.Wire("R").Capped = true; }
        b.Splice(j, false, x.Wire("G"), y.Wire("G"));
        b.PlateOn = true;
        return j;
    }

    /// The ceiling fan: the old fixture dropped and unspliced, a fan brace in its place, the fan hung and spliced (black to
    /// black, blue to red with 14/3 or in with the blacks with 14/2, white to white, green to bare), canopy up.
    static Job SolveFan(int seed, CodeEdition e = CodeEdition.NEC2026, bool brace = true, bool blueOnBlack = false, bool skipGround = false, string id = "fan52")
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.CeilingFan);
        var b = j.Box;
        b.PlateOn = false;
        foreach (var t in b.Splices.ToList()) foreach (var w in t.Landed.ToList()) if (b.CableOf(w)?.Role == CableRole.Lead) j.Unland(w);
        Ok(b.WhyCantRemoveOld(), "old fixture down");
        b.Old = null;
        if (brace) { Ok(b.WhyCantPlaceNew(Devices.Get("fanbrace")), "fan brace"); b.InstallBrace(); }
        Ok(b.WhyCantPlaceNew(Devices.Get(id)), "fan up");
        var d = NewDevice(j, id);
        d.InBox = true;
        var line = b.Line;
        // the old splices are still on the cable's wires (one wire each now): take them off and splice fresh
        foreach (var w in line.Wires) if (w.LandedOn != null) j.Unland(w);
        b.Splices.RemoveAll(t => t.Landed.Count == 0);
        bool two = line.Wire("R") != null;
        if (two && !blueOnBlack) { b.Splice(j, false, line.Wire("H"), d.Leads.Wire("H")); b.Splice(j, false, line.Wire("R"), d.Leads.Wire("L")); }
        else { b.Splice(j, false, line.Wire("H"), d.Leads.Wire("H"), d.Leads.Wire("L")); if (two) b.Splice(j, false, line.Wire("R")); }
        b.Splice(j, false, line.Wire("N"), d.Leads.Wire("N"));
        if (!skipGround) b.Splice(j, false, line.Wire("G"), d.Leads.Wire("G"));
        else { b.Splice(j, false, line.Wire("G")); d.Leads.Wire("G").Capped = true; }
        b.PlateOn = true;
        return j;
    }

    /// The generator hookup: the junction box's splices off, a transfer switch hung in its place, utility on N1/N2,
    /// generator on E1/E2, load on T1/T2, the three neutrals on the bar, the grounds on the ground bar, all torqued.
    static Job SolveGen(int seed, CodeEdition e = CodeEdition.NEC2026, string ats = null, bool swapped = false, bool genNeutral = true)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.Generator);
        var b = j.Box;
        b.PlateOn = false;
        foreach (var w in b.Wires.ToList()) { j.Unland(w); w.Capped = false; }
        var d = NewDevice(j, ats ?? (b.GenBreaker > 50 ? "ats100" : "ats50"));
        d.InBox = true;
        var util = swapped ? b.GenCable : b.Line;
        var gen = swapped ? b.Line : b.GenCable;
        Put(j, util.Wire("H"), d.T("N1"), true); Put(j, util.Wire("H2"), d.T("N2"), true);
        Put(j, gen.Wire("H"), d.T("E1"), true); Put(j, gen.Wire("H2"), d.T("E2"), true);
        Put(j, b.Load.Wire("H"), d.T("T1"), true); Put(j, b.Load.Wire("H2"), d.T("T2"), true);
        foreach (var c in new[] { b.Line, b.GenCable, b.Load })
        {
            if (c != b.GenCable || genNeutral) Put(j, c.Wire("N"), d.T("NB"), true); else c.Wire("N").Capped = true;
            Put(j, c.Wire("G"), d.T("GB"), true);
        }
        b.PlateOn = true;
        return j;
    }

    /// Meter socket replacement done right: cut the drop (legs, then neutral), cover off, meter out, old socket down,
    /// new 200 A socket with line on top and load on the bottom, neutrals and the GEC on the neutral block, meter in,
    /// cover on, re-tap (neutral first).
    static Job SolveService(int seed, CodeEdition e = CodeEdition.NEC2026, string socket = "meter200", bool swapped = false, bool gec = true, bool retap = true)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.Service);
        var b = j.Box;
        foreach (var w in new[] { "H", "H2", "N" }) { Ok(b.WhyCantCutDrop(w), "cut " + w); b.CutDrop(w); }
        Ok(b.WhyCantRemovePlate(), "cover off"); b.PlateOn = false;
        Ok(b.WhyCantPullMeter(), "pull meter"); b.MeterIn = false;
        foreach (var w in b.Old.Wires.ToList()) j.Unland(w);
        Ok(b.WhyCantRemoveOld(), "old socket off"); b.Old = null;
        var d = NewDevice(j, socket);
        d.InBox = true;
        var top = swapped ? b.Load : b.Line;
        var bottom = swapped ? b.Line : b.Load;
        Put(j, top.Wire("H"), d.T("L1"), true); Put(j, top.Wire("H2"), d.T("L2"), true);
        Put(j, bottom.Wire("H"), d.T("T1"), true); Put(j, bottom.Wire("H2"), d.T("T2"), true);
        Put(j, b.Line.Wire("N"), d.T("NB"), true); Put(j, b.Load.Wire("N"), d.T("NB"), true);
        if (gec) Put(j, b.GecCable.Wire("G"), d.T("NB"), true);
        Ok(b.WhyCantSetMeter(), "set meter"); b.MeterIn = true;
        b.PlateOn = true;
        if (retap) foreach (var w in new[] { "N", "H", "H2" }) { Ok(b.WhyCantTapDrop(w, true), "tap " + w); b.TapDrop(w); }
        return j;
    }

    /// Subpanel swap done right: cover off, every wire off the old panel, old panel down, new SER if the feeder is the
    /// 3-wire kind, new load center with its bonding screw out, feeder on the main lugs, neutral lug and ground bar, a new
    /// breaker per circuit, neutrals on the neutral bar and grounds on the ground bar, torqued, directory, cover on.
    static Job SolveSub(int seed, CodeEdition e = CodeEdition.NEC2026, string feeder = null, string panel = "lc125", bool bonded = false,
                        bool groundsOnNeutral = false, bool directory = true, Func<BoxCable, string> breakerFor = null, bool keepOldFeeder = false)
    {
        var j = Levels.Scrambled(e, seed, Levels.Scenario.Subpanel);
        var b = j.Box;
        Ok(b.WhyCantRemovePlate(), "cover off"); b.PlateOn = false;
        foreach (var w in b.Old.Wires.ToList()) j.Unland(w);
        Ok(b.WhyCantRemoveOld(), "old panel off"); b.Old = null;
        bool threeWire = b.Line.Wire("G") == null;
        if (!keepOldFeeder && (threeWire || feeder != null))
        {
            string id = feeder ?? "ser4";
            Ok(Sub.WhyCantPullFeeder(b, id), "pull feeder");
            Sub.PullFeeder(b, id, Sub.FeederFeetFor(b));
        }
        var d = NewDevice(j, panel);
        d.InBox = true;
        d.Bonded = bonded;
        var f = b.Line;
        Put(j, f.Wire("H"), d.T("L1"), true); Put(j, f.Wire("H2"), d.T("L2"), true); Put(j, f.Wire("N"), d.T("NL"), true);
        if (f.Wire("G") != null) Put(j, f.Wire("G"), d.T("GB"), true);
        int sp = 1;
        foreach (var c in b.Branches)
        {
            string bid = breakerFor?.Invoke(c) ?? (c.TwoHots ? (c.Awg <= 10 ? "vl30-2" : "vl20-2") : c.Awg <= 12 ? "vl20" : "vl15");
            var def = Catalog.Breaker(bid);
            while (Sub.WhyCantSnap(d, sp, def) != null) sp++;
            Sub.Snap(d, sp, def);
            Put(j, c.Wire("H"), d.T("B" + sp));
            if (c.TwoHots) Put(j, c.Wire("H2"), d.T("B" + (sp + 2)));
            else Put(j, c.Wire("N"), d.T("NB"));
            Put(j, c.Wire("G"), d.T(groundsOnNeutral ? "NB" : "GB"));
            sp++;
        }
        foreach (var t in d.Terminals) if (t.Landed.Count > 0) t.Torqued = true;
        b.DirectoryDone = directory;
        b.PlateOn = true;
        return j;
    }

    /// Moves every back-stabbed wire under its screw and tightens it.
    static void FixBackstab(Job j)
    {
        var b = Open(j);
        foreach (var t in b.Old.Terminals.Where(t => t.PushIn).ToList())
            foreach (var w in t.Landed.ToList()) { j.Unland(w); j.Land(w, t); t.Snug = true; }
        b.Old.InBox = true;
        b.PlateOn = true;
    }

    static bool Works(Job j) => BoxCheck.NotWorking(j, BoxCheck.Live(j), true).Count == 0;

    // ================= rough-in (v0.5) =================

    /// Staples a cable near both ends and every meter or so along the framing.
    static void StapleAlong(RoughSite s, Pull p)
    {
        s.Staple(p, 0.1, false);
        s.Staple(p, p.Length - 0.1, false);
        foreach (var g in p.Path.Where(g => g.Along))
            for (double x = g.S0 + 0.05; x < g.S1 - 0.02; x += 1.0) s.Staple(p, x, false);
    }

    /// Roughs in the receptacle circuit the right way: boxes set out for 1/2 in drywall, a row of 3/4 in holes about a foot
    /// above the boxes all the way around, the chain pulled box to box from the panel, stapled, made up.
    static void RoughReceptacles(RoughSite s, string cable = "nm12-2")
    {
        foreach (var p in s.Plan.Where(p => p.Circuit == "rec")) Check0(s.Mount(p, RoughBoxes.Get("nb1g18"), 0.5) != null);
        foreach (var w in s.Walls) foreach (var m in w.Studs.ToList()) if (s.WhyCantDrill(m, 0.8, 0.75) == null) s.Drill(m, 0.8, 0.75, "3/4 in spade bit");
        object prev = s.Panel;
        foreach (var id in new[] { "R1", "R2", "R3", "R4", "R5", "R6" })
        {
            var b = s.Box(id);
            var route = s.Route(prev, b, null, out string why);
            if (route == null) throw new Exception("no route to " + id + ": " + why);
            Check0(s.AddPull(C(cable), route) != null);
            prev = b;
        }
        foreach (var p in s.Pulls) StapleAlong(s, p);
        foreach (var b in s.Boxes) s.MakeUp(b);
    }

    /// Roughs in the fan and light: a 2-gang switch box and a fan box, a 14/2 home run above the panel into the switch box,
    /// 14/3 up through the top plate and over the joists to the fan box.
    static void RoughFan(RoughSite s, string legCable = "nm14-3", string fanBox = "nbfan", string switchBox = "nb2g")
    {
        var south = s.Wall("S");
        Check0(s.Mount(s.Planned("S1"), RoughBoxes.Get(switchBox), 0.5) != null);
        Check0(s.Mount(s.Planned("F1"), RoughBoxes.Get(fanBox), 0.625) != null);
        var s1 = s.Box("S1");
        double a1 = s1.Plan.Member.A;
        foreach (var m in south.Studs.Where(m => m.A > a1 + 0.05 && m.A < s.Panel.Can.A0).ToList()) Check0(s.Drill(m, 2.0, 0.75, "3/4 in spade bit") != null);
        Check0(s.Drill(south.TopPlate, a1 + 0.065, 0.75, "3/4 in spade bit") != null);
        var home = s.Route(s.Panel, s1, null, out string why1);
        if (home == null) throw new Exception("no home run route: " + why1);
        Check0(s.AddPull(C("nm14-2"), home) != null);
        var leg = s.Route(s1, s.Box("F1"), null, out string why2);
        if (leg == null) throw new Exception("no fan route: " + why2);
        Check0(s.AddPull(C(legCable), leg) != null);
        foreach (var p in s.Pulls.Where(p => p.Boxes.Any(b => b.Plan.Circuit == "light"))) StapleAlong(s, p);
        foreach (var b in s.Boxes.Where(b => b.Plan.Circuit == "light")) s.MakeUp(b);
    }

    /// How far any cable point gets into the room past the studs' room-side faces (0 if none). Ceiling runs don't count.
    static double Intrusion(RoughSite s)
    {
        double worst = 0;
        foreach (var p in s.Pulls)
            foreach (var g in p.Path)
                for (int k = 0; k <= 10; k++)
                {
                    double t = k / 10.0;
                    double x = g.A.X + (g.B.X - g.A.X) * t, y = g.A.Y + (g.B.Y - g.A.Y) * t, z = g.A.Z + (g.B.Z - g.A.Z) * t;
                    if (s.Walls.Any(w => y > w.PlateBottom)) { if (y > s.Walls.Min(w => w.PlateBottom)) continue; }
                    double inside = s.Walls.Min(w => (x - w.X0) * w.Nx + (z - w.Z0) * w.Nz);
                    if (inside > worst) { worst = inside; Console.WriteLine($"  intrusion {inside * 1000:0} mm at ({x:0.000},{y:0.00},{z:0.000})"); }
                }
        return worst;
    }

    static Job RoughJob(Levels.Scenario sc) => Levels.Scrambled(CodeEdition.NEC2026, 7, sc);
    static bool Fails(Job j, string rule) => Inspector.Inspect(j, CodeEdition.NEC2026).Violations.Any(v => v.RuleId == rule);
    static bool Clean(Job j) => Inspector.Inspect(j, CodeEdition.NEC2026).Passed;

    static void RoughIn()
    {
        var s = RoughSites.BonusRoom(true, true);
        var south = s.Wall("S"); var north = s.Wall("N");
        Check(s.Walls.Count == 4 && s.Walls.All(w => w.Studs.Count() > 8) && s.Joists.Count > 12, "bonus room: four framed walls and ceiling joists");
        Check(south.Studs.Count(m => m.Kind == MemberKind.King) == 2 && south.Studs.Count(m => m.Kind == MemberKind.Jack) == 2 && south.Studs.Any(m => m.Kind == MemberKind.Cripple),
            "the doorway is framed with kings, jacks and cripples over the header");
        Check(north.Studs.Count(m => m.Kind == MemberKind.Cripple && m.Y1 < 1) >= 2, "cripples hold up the window's sill");
        Check(south.BayAt(-1.5 - south.X0, 0.8) == null, "no cable can cross the doorway");
        string below = south.BayAt(0.1 - south.X0, 0.8), above = south.BayAt(0.1 - south.X0, 2.0);
        Check(below != null && above != null && below != above, "the panel's can splits its bay into above and below");
        Check(s.SpacesOf(s.Panel).Count == 2, "home runs come into the can from above or below");
        var panelStud = south.Studs.First(m => Math.Abs(m.A - (0.215 - south.X0)) < 0.01);
        Check(s.WhyCantDrill(panelStud, 1.4, 0.75) != null && s.WhyCantDrill(panelStud, 2.0, 0.75) == null, "you can't bore the panel's stud where the can is");
        Check(s.WhyCantDrill(south.TopPlate, south.Studs.First(m => m.Kind == MemberKind.Stud && !m.End).A, 0.75) != null, "you can't bore the top plate right over a stud");
        var corner = s.Wall("W").Studs.Last();
        var ch = s.Drill(corner, 0.8, 0.75, "3/4 in spade bit");
        Check(ch != null && ch.SpaceA.StartsWith("W|") && ch.SpaceB.StartsWith("S|"), "boring a corner stud goes through into the next wall");

        // ---- the receptacle circuit, done right ----
        var j = RoughJob(Levels.Scenario.RoughReceptacles);
        Check(j.IsRoughJob && !j.IsDeviceJob && j.Rough.Plan.Count == 6 && j.Rough.Circuits.Count == 1, "rough-in work order: six receptacle boxes on one circuit");
        Check(Fails(j, "rough-boxes-set") && !Inspector.Inspect(j, CodeEdition.NEC2026).Passed, "the inspector won't pass an empty room");
        var r = j.Rough;
        RoughReceptacles(r);
        var report = Inspector.Inspect(j, CodeEdition.NEC2026);
        Check(report.Passed, "receptacles daisy-chained from the panel, stapled and made up pass the rough inspection" +
            (report.Passed ? "" : ": " + string.Join(" | ", report.Violations.Select(v => v.Message))));
        Check(r.Pulls.Count == 6 && r.Pulls.Count(p => p.HomeRun) == 1, "one home run, five box-to-box cables");
        var feet = r.CableFeet()["nm12-2"];
        Check(feet > 50 && feet < 120, $"the chain takes a believable amount of 12/2 ({feet} ft)");
        Check(r.Pulls.All(p => p.Holes.All(h => h.Member.Wall != null && !h.Member.IsPlate)), "the chain stays in the walls, through the studs");

        Check(Intrusion(r) < 0.003, $"every cable stays behind the stud faces, corners included (worst {Intrusion(r) * 1000:0} mm into the room)");
        // ---- what the inspector writes up ----
        var p1 = r.Pulls.First(p => p.HomeRun);
        var nearBox = p1.Staples.Max();
        r.PullStaple(p1, nearBox);
        Check(Fails(j, "rough-secured"), "no staple within 8 in of a single-gang box: written up");
        r.Staple(p1, nearBox, false);
        Check(Clean(j), "staple it back: clean");

        r.Staple(p1, p1.Length / 2 > 0.4 ? 0.2 : 0.15, true);
        Check(Fails(j, "rough-damage"), "a staple that crushed the jacket: the cable has to be replaced");
        p1.Crushed.Clear();

        // cables through the same hole or along the same stud face fan out instead of overlapping
        {
            int maxLane = 0; bool lone = true;
            foreach (var pp in r.Pulls) for (int ii = 0; ii < pp.Path.Count; ii++) { int ln = r.Lane(pp, ii); maxLane = Math.Max(maxLane, ln); }
            lone = r.Pulls.Count > 0 && r.Lane(r.Pulls[0], 0) == 0;
            Check(lone, "the first cable on a line has it to itself");
            Check(maxLane >= 1, "the chain's cables share a box's stud and holes: a later one gets its own lane");
        }

        // the hammer: 3 hits set a staple, the 5th crushes the jacket
        var pHit = r.Pulls.First(p => !p.HomeRun);
        double spot = Enumerable.Range(1, 400).Select(i => i * 0.01).First(x => x < pHit.Length && r.WhyCantStaple(pHit, x) == null);
        int used0 = r.StaplesUsed;
        Check(r.Hit(pHit, spot) == 1 && pHit.Loose.Count == 1 && r.StaplesUsed == used0 + 1, "first hammer hit starts a staple (one staple used)");
        Check(Fails(j, "rough-staples-set"), "a staple that's only started: written up");
        r.Hit(pHit, spot + 0.01);
        Check(r.Hit(pHit, spot) == 3 && pHit.Loose.Count == 0 && pHit.Staples.Contains(spot) && pHit.Crushed.Count == 0 && r.StaplesUsed == used0 + 1, "third hit sets it, no damage, still one staple");
        Check(r.Hit(pHit, spot) == 4 && pHit.Crushed.Count == 0, "fourth hit: snug, still no damage");
        Check(r.Hit(pHit, spot) == 5 && pHit.Crushed.Count == 1 && Fails(j, "rough-damage"), "fifth hit crushes the jacket");
        pHit.Crushed.Clear();
        r.PullStaple(pHit, spot);
        Check(Clean(j), "pull that staple: clean again");

        var box1 = r.Box("R1");
        box1.SetOutIn = 0;
        Check(Fails(j, "rough-flush"), "a box nailed flush with the studs ends up 1/2 in behind the drywall (314.20)");
        box1.SetOutIn = 0.5;

        r.Boxes[2].MadeUp = false;
        Check(Fails(j, "rough-made-up"), "a box that isn't made up: written up");
        r.MakeUp(r.Boxes[2]);

        // a 1-1/4 in hole leaves too little wood: a nail plate fixes it
        var mid = r.Pulls.First(p => p.Holes.Any(h => !h.Member.End && h.Member.Wall.Id == "E"));
        var hole = mid.Holes.First(h => !h.Member.End && h.Member.Wall.Id == "E");
        hole.DiaIn = 1.25;
        Check(!hole.NeedsPlate && Math.Abs(hole.EdgeIn - 2.125) < 1e-9, "a 1-1/4 in hole in a 2x6 still leaves 2-1/8 in of wood: no nail plate needed");
        hole.DiaIn = 0.75;
        var sHole = r.Pulls.SelectMany(p => p.Holes).First(h => h.Member.Wall.Id == "S" && !h.Member.End);
        sHole.DiaIn = 1.25;
        Check(Fails(j, "rough-bored"), "a 1-1/4 in hole in a 2x4 leaves 1-1/8 in of wood: written up without a nail plate (300.4(A)(1))");
        r.PutPlate(sHole);
        Check(!Fails(j, "rough-bored"), "a steel nail plate over it fixes that");
        sHole.DiaIn = 2.0;
        Check(Fails(j, "rough-framing"), "a 2 in hole saw through a bearing 2x4 is too big for the stud");
        sHole.DiaIn = 0.75; sHole.NailPlate = false;
        Check(Clean(j), "back to clean");

        // too many cables in a small box
        var r1 = r.Box("R1"); var r6 = r.Box("R6");
        var extra = r.Route(r1, r6, null, out _);
        Check(extra != null, "a third cable can be routed into R1");
        var x = r.AddPull(C("nm12-2"), extra);
        Check(Fails(j, "rough-fill") && Fails(j, "rough-circuits"), "three 12/2 into an 18 cu in box is overfilled, and it makes a loop");
        r.RemovePull(x);
        foreach (var b in r.Boxes.Where(b => !b.MadeUp)) r.MakeUp(b);
        Check(r.ScrapFeet["nm12-2"] > 0, "a cable pulled back out is scrap");

        // wrong wire size on the 20 A circuit
        var j2 = RoughJob(Levels.Scenario.RoughReceptacles);
        RoughReceptacles(j2.Rough, "nm14-2");
        Check(Fails(j2, "rough-wire-size"), "14/2 on the 20 A receptacle circuit: written up (240.4(D))");

        // a second home run
        var j3 = RoughJob(Levels.Scenario.RoughReceptacles);
        RoughReceptacles(j3.Rough);
        var r3 = j3.Rough;
        var r6b = r3.Box("R6");
        var again = r3.Route(r3.Panel, r6b, null, out _);
        if (again != null) r3.AddPull(C("nm12-2"), again);
        Check(again == null || Fails(j3, "rough-circuits"), "two home runs on one circuit: written up");

        // steering: R6 to R1 the long way round on purpose, through a hole you pick on the north wall
        var viaN = r.Holes.First(h => h.Member.Wall.Id == "N" && !h.Member.End);
        var steered = r.Route(r.Box("R6"), r.Box("R1"), new[] { viaN }, out string steerWhy);
        Check(steered != null && steered.Contains(viaN) && steered.OfType<Hole>().Any(h => h.Member.Wall.Id == "E"),
            "you can steer a cable through a hole you pick (the long way round the room) " + steerWhy);
        var bare = RoughSites.BonusRoom(true, false);
        foreach (var p in bare.Plan) bare.Mount(p, RoughBoxes.Get("nb1g18"), 0.5);
        Check(bare.Route(bare.Box("R1"), bare.Box("R2"), null, out string noWay) == null && noWay.Contains("bore"), "no holes bored: no way through, and it says why");

        // ---- the fan and light ----
        var jf = RoughJob(Levels.Scenario.RoughFan);
        RoughFan(jf.Rough);
        var rf = Inspector.Inspect(jf, CodeEdition.NEC2026);
        Check(rf.Passed, "fan and light: 14/2 home run into the 2-gang switch box, 14/3 over the joists to a fan box, pass" +
            (rf.Passed ? "" : ": " + string.Join(" | ", rf.Violations.Select(v => v.Message))));
        var fanLeg = jf.Rough.Pulls.First(p => !p.HomeRun);
        Check(fanLeg.Holes.Any(h => h.Member.IsPlate) && fanLeg.Path.Any(g => g.A.Y > jf.Rough.CeilingY + 0.1), "the 14/3 goes up through the top plate and over the joists");
        Check(jf.Rough.Pulls.First(p => p.HomeRun).Path.Max(g => g.A.Y) > 1.85, "the home run comes into the top of the can");
        var (need, have, _) = jf.Rough.Fill(jf.Rough.Box("S1"));
        Check(Math.Abs(need - 22) < 0.01 && have == 32, "switch box fill: 5 conductors + grounds + two yokes + clamps = 11 x 2.0 = 22 cu in");

        var jf2 = RoughJob(Levels.Scenario.RoughFan);
        RoughFan(jf2.Rough, legCable: "nm14-2");
        Check(Fails(jf2, "rough-three-wire"), "14/2 up to the fan: no separate switched hots for the fan and light");
        var jf3 = RoughJob(Levels.Scenario.RoughFan);
        RoughFan(jf3.Rough, fanBox: "nbround");
        Check(Fails(jf3, "rough-fan-box"), "a plain round box can't hold a fan (314.27(C))");
        var jf4 = RoughJob(Levels.Scenario.RoughFan);
        RoughFan(jf4.Rough, switchBox: "nb1g18");
        Check(Fails(jf4, "rough-gangs") && Fails(jf4, "rough-fill"), "two switches in a 1-gang box: wrong box, and overfilled");
        var jf5 = RoughJob(Levels.Scenario.RoughFan);
        RoughFan(jf5.Rough);
        var fl = jf5.Rough.Pulls.First(p => !p.HomeRun);
        foreach (var st in fl.Staples.Where(v => v > 0.4 && v < fl.Length - 0.4).ToList()) jf5.Rough.PullStaple(fl, st);
        Check(Fails(jf5, "rough-support"), "the 14/3 across the attic without staples: more than 4-1/2 ft unsupported");

        // ---- the whole room and the truck ----
        var jr = RoughJob(Levels.Scenario.RoughRoom);
        RoughReceptacles(jr.Rough); RoughFan(jr.Rough);
        var rr = Inspector.Inspect(jr, CodeEdition.NEC2026);
        Check(rr.Passed && jr.Rough.Circuits.Count == 2, "whole room: two circuits, both pass" + (rr.Passed ? "" : ": " + string.Join(" | ", rr.Violations.Select(v => v.Message))));
        var t = PanelGame.Core.Truck.Starter();
        int boxesBefore = t.Count("nb1g18"), feetBefore = t.Count("nm12-2"), staplesBefore = t.Count("staples");
        var used = t.UseJobMaterials(jr);
        Check(t.Count("nb1g18") == boxesBefore - 6 && t.Count("nm12-2") < feetBefore && t.Count("staples") < staplesBefore && t.Count("nbfan") == 1,
            "payday takes the boxes, the cable, the staples and the fan box off the truck");
        Check(jr.MaterialCost > 30 && jr.MaterialCost < 200, $"rough-in materials cost about what they should (${jr.MaterialCost})");
        var old = new Profile(); var text = old.Serialize().Replace("roughkit=1", "roughkit=0");
        var back = Profile.Deserialize(text);
        Check(back.Truck.Count("nbfan") == old.Truck.Count("nbfan") + 2 && Profile.Deserialize(back.Serialize()).Truck.Count("nbfan") == back.Truck.Count("nbfan"),
            "an older save gets the rough-in kit once");
        Check(Levels.Scrambled(CodeEdition.NEC2023, 11, Levels.Scenario.RoughRoom).Title.StartsWith("Rough-in"), "rough-in work orders are titled as such");

        // a king stud and its jack are nailed together: one hole goes through both
        var sd = RoughSites.BonusRoom(true, false);
        var east = sd.Wall("E");
        var king = east.Studs.First(m => m.Kind == MemberKind.King);
        var jack = east.Studs.First(m => m.Kind == MemberKind.Jack && System.Math.Abs(m.A - king.A) < Framing.Thick + 0.001);
        Check(east.StackAt(king, 0.8).Count == 2 && east.StackAt(king, 2.3).Count == 1, "the king and jack are doubled up below the header, the king alone above it");
        var kh = sd.Drill(king, 0.8, 0.75, "3/4 in spade bit");
        Check(kh != null && kh.SpaceA != null && kh.SpaceB != null && kh.SpaceA != kh.SpaceB, "boring a king stud beside its jack goes through both, bay to bay");
        Check(sd.WhyCantDrill(jack, 0.8, 0.75) != null && sd.WhyCantDrill(jack, 0.8, 0.75).Contains("doubled"), "and the jack behind it already has that hole");
    }

    static void DeviceJobs()
    {
        // every device job starts in a working house with the old device in its box, and the right fix passes in both eras
        foreach (var sc in Levels.DeviceScenarios)
        foreach (var ed in new[] { CodeEdition.NEC2026, CodeEdition.NEC2023 })
        {
            bool ok = true;
            for (int seed = 1; seed <= 25 && ok; seed++)
            {
                var start = Levels.Scrambled(ed, seed, sc);
                var before = Repairs.Problems(start, On(start));
                bool startOk = start.IsDeviceJob && start.Box.PlateOn && (start.Box.Old == null || start.Box.Old.InBox) && before.Count == 0
                               && Has(start, "work-order", ed) && BoxCheck.NotWorking(start, BoxCheck.Live(start), true).Count > 0;
                var j = sc switch
                {
                    Levels.Scenario.ReceptacleSwap => SolveReceptacle(seed, ed),
                    Levels.Scenario.GfciSwap => SolveGfci(seed, ed),
                    Levels.Scenario.DimmerSwap => SolveDimmer(seed, ed),
                    Levels.Scenario.AcDisconnect => SolveAc(seed, ed),
                    Levels.Scenario.OutdoorReceptacle => SolveOutdoor(seed, ed),
                    Levels.Scenario.Doorbell => SolveDoorbell(seed, ed),
                    Levels.Scenario.Generator => SolveGen(seed, ed),
                    Levels.Scenario.Service => SolveService(seed, ed),
                    Levels.Scenario.Subpanel => SolveSub(seed, ed),
                    Levels.Scenario.SmokeAlarm => SolveSmoke(seed, e: ed),
                    Levels.Scenario.CeilingFan => SolveFan(seed, ed),
                    _ => SolveDisconnect(seed, ed),
                };
                var report = Inspector.Inspect(j, ed);
                var broken = BoxCheck.NotWorking(j, BoxCheck.Live(j), true);
                var after = Repairs.Problems(j, On(j));
                if (!startOk || !report.Passed || broken.Count > 0 || after.Count > 0)
                {
                    ok = false;
                    Console.WriteLine($"   {sc} {ed} seed {seed}: start ok {startOk} [{string.Join(" | ", before)}]; red tags [{string.Join(" | ", report.Violations.Select(v => v.Section + " " + v.Message))}]; not working [{string.Join(" | ", broken)}]; problems [{string.Join(" | ", after)}]");
                }
            }
            Check(ok, $"{sc} ({ed}): starts working, and the right fix works and passes, 25 scrambles");
        }
        int devJobs = Enumerable.Range(1, 200).Count(sd => Levels.Scrambled(CodeEdition.NEC2026, sd).IsDeviceJob);
        Check(devJobs > 30 && devJobs < 100, $"about 3 in 10 random work orders are device jobs ({devJobs} of 200)");

        // ---- receptacles ----
        var mid = FindReceptacle(x => x.Box.Place == BoxPlace.MidRun);
        int mk = mid.Box.Circuit;
        var gm = BoxCheck.Live(mid);
        var face = BoxCheck.Face(gm, mid.Box.Old);
        Check(Diagnose.Normal(face.hn) && Diagnose.Normal(face.hg) && face.ng < 3 && Diagnose.Normal(BoxCheck.Downstream(gm, mid)),
            "mid-run receptacle at the start: 120 V at its face and at the outlets past it");
        var mb = Open(mid);
        mid.Unland(mb.Line.Wire("H"));
        var gcut = BoxCheck.Live(mid);
        Check(BoxCheck.Face(gcut, mb.Old).hn < 1 && BoxCheck.Downstream(gcut, mid) < 1 && Math.Abs(gcut.V(Grid.BoxNode(mb.Line.Wire("H")))) > 110,
            "pull the line's black off: the receptacle and everything past it go dead, and the loose black is still hot");
        Check(mb.WhyCantMount(mb.Old) != null && Has(mid, "box-ends"), "a loose black: it can't be folded into the box, and it fails inspection");
        var offMain = Grid.Build(mid, new PowerState { MainOn = false });
        Check(Math.Abs(offMain.V(Grid.BoxNode(mb.Line.Wire("H")))) < 1, "main off: the loose black is dead");

        int sPlain = SeedOf(Levels.Scenario.ReceptacleSwap, x => !x.Panel.Circuits[x.Box.Circuit].Slot.Breaker.HasArcFault);
        int sAfci = SeedOf(Levels.Scenario.ReceptacleSwap, x => x.Panel.Circuits[x.Box.Circuit].Slot.Breaker.HasArcFault);
        Check(Has(SolveReceptacle(sPlain, id: "rec15tr"), "afci-replacement") && Has(SolveReceptacle(sPlain, CodeEdition.NEC2023, "rec15tr"), "afci-replacement", CodeEdition.NEC2023),
            "plain breaker: a plain TR receptacle in a bedroom or living area fails 406.12(D)(4) (406.4(D)(4) in 2023)");
        Check(Passes(SolveReceptacle(sPlain, id: "afci15")), "plain breaker: an AFCI receptacle passes");
        Check(Passes(SolveReceptacle(sAfci, id: "rec15tr")), "AFCI breaker: a plain TR receptacle passes");
        Check(Has(SolveReceptacle(sAfci, id: "rec15"), "tamper-resistant"), "a receptacle without TR fails 406.26 (406.12 in 2023)");
        int s15 = SeedOf(Levels.Scenario.ReceptacleSwap, x => x.Panel.Circuits[x.Box.Circuit].Slot.Breaker.Amps == 15 && x.Panel.Circuits[x.Box.Circuit].Slot.Breaker.HasArcFault);
        Check(Has(SolveReceptacle(s15, id: "rec20tr"), "receptacle-rating"), "a 20 A receptacle on a 15 A circuit fails 210.21(B)(3)");
        int sMid = SeedOf(Levels.Scenario.ReceptacleSwap, x => x.Box.Place == BoxPlace.MidRun && x.Panel.Circuits[x.Box.Circuit].Slot.Breaker.HasArcFault);
        var rev = SolveReceptacle(sMid, id: "rec15tr", reverse: true);
        var fr = BoxCheck.FaceToGround(BoxCheck.Live(rev), rev.Box.New);
        Check(Has(rev, "polarity") && fr.neutral > 110 && fr.hot < 3 && Diagnose.Normal(BoxCheck.Face(BoxCheck.Live(rev), rev.Box.New).hn),
            "hot and neutral swapped: it still reads 120 V across, but the wide slot is the live one, and it fails 200.11");
        var two = Levels.Scrambled(CodeEdition.NEC2026, sMid, Levels.Scenario.ReceptacleSwap);
        var tb = Open(two); var td = NewDevice(two, "rec15tr");
        Put(two, tb.Line.Wire("H"), td.T("B1")); two.Land(tb.Load.Wire("H"), td.T("B1"));
        Put(two, tb.Line.Wire("N"), td.T("S1")); Put(two, tb.Load.Wire("N"), td.T("S2")); Put(two, GroundLead(tb), td.T("G"));
        CloseUp(two, PlateFor(tb, td));
        Check(Has(two, "one-per-screw"), "two blacks under one brass screw fails 110.3(B)");
        var gs = Levels.Scrambled(CodeEdition.NEC2026, sMid, Levels.Scenario.ReceptacleSwap);
        var gb = Open(gs); var gd = NewDevice(gs, "rec15tr");
        Put(gs, gb.Line.Wire("H"), gd.T("B1")); Put(gs, gb.Line.Wire("N"), gd.T("S1"));
        Put(gs, gb.Load.Wire("H"), gd.T("B2")); Put(gs, gb.Load.Wire("N"), gd.T("S2"));
        gs.Unland(gb.Load.Wire("G")); gb.Load.Wire("G").Capped = true;
        Put(gs, GroundLead(gb), gd.T("G"));
        CloseUp(gs, PlateFor(gb, gd));
        Check(Has(gs, "ground-splice") && !Has(gs, "device-ground"), "the outgoing cable's ground capped off by itself fails 250.148(B)");
        var nog = Levels.Scrambled(CodeEdition.NEC2026, sMid, Levels.Scenario.ReceptacleSwap);
        var nb = Open(nog); var nd = NewDevice(nog, "rec15tr");
        Put(nog, nb.Line.Wire("H"), nd.T("B1")); Put(nog, nb.Line.Wire("N"), nd.T("S1"));
        Put(nog, nb.Load.Wire("H"), nd.T("B2")); Put(nog, nb.Load.Wire("N"), nd.T("S2"));
        var lead = GroundLead(nb); nog.Unland(lead); lead.Capped = true;
        CloseUp(nog, PlateFor(nb, nd));
        var gng = BoxCheck.Live(nog);
        Check(Has(nog, "device-ground") && BoxCheck.Face(gng, nb.New).hg < 5 && BoxCheck.NotWorking(nog, gng, true).Any(m => m.Contains("ground")),
            "no ground on the green screw: hot to ground reads nothing, and it fails 250.146");
        var loose = Levels.Scrambled(CodeEdition.NEC2026, sMid, Levels.Scenario.ReceptacleSwap);
        var lb = Open(loose); var ld = NewDevice(loose, "rec15tr");
        loose.Land(lb.Line.Wire("H"), ld.T("B1"));
        Put(loose, lb.Line.Wire("N"), ld.T("S1")); Put(loose, lb.Load.Wire("H"), ld.T("B2")); Put(loose, lb.Load.Wire("N"), ld.T("S2")); Put(loose, GroundLead(lb), ld.T("G"));
        CloseUp(loose, PlateFor(lb, ld));
        Check(Has(loose, "box-tight"), "a screw left loose fails 110.14");

        // ---- GFCIs ----
        int sLaundry = SeedOf(Levels.Scenario.GfciSwap, x => x.Box.ProtectDownstream);
        int sBath = SeedOf(Levels.Scenario.GfciSwap, x => !x.Box.ProtectDownstream);
        var lj = SolveGfci(sLaundry);
        var lg = BoxCheck.Live(lj);
        double onward = BoxCheck.Downstream(lg, lj);
        lj.Box.New.Tripped = true;
        double tripped = BoxCheck.Downstream(Grid.Build(lj, new PowerState()), lj);
        lj.Box.New.Tripped = false;
        Check(Passes(lj) && Diagnose.Normal(onward) && tripped < 1, "laundry GFCI with the next outlets on LOAD: they work, and they go dead when it trips");
        var rv = SolveGfci(sLaundry, reversed: true);
        var rg = BoxCheck.Live(rv);
        Check(!BoxCheck.CanReset(rg, rv.Box.New) && Has(rv, "line-load") && BoxCheck.Face(rg, rv.Box.New).hn < 1
              && BoxCheck.NotWorking(rv, rg, true).Any(m => m.Contains("won't reset")),
            "GFCI with the panel on LOAD: it won't reset, its face is dead, and it fails");
        var line = SolveGfci(sLaundry, allOnLine: true);
        Check(Has(line, "gfci-downstream") && !Has(line, "line-load") && line.Box.SplicesMadeLever == 2,
            "both cables pigtailed to LINE: the rest of the laundry stays live when it trips, and it fails 210.8(A)");
        var bath = SolveGfci(sBath);
        Check(Passes(bath) && bath.Box.Cables.Count == 1, "bathroom GFCI on one cable passes");
        var plainBath = Levels.Scrambled(CodeEdition.NEC2026, sBath, Levels.Scenario.GfciSwap);
        var pbb = Open(plainBath); var pbd = NewDevice(plainBath, "rec15tr");
        Put(plainBath, pbb.Line.Wire("H"), pbd.T("B1")); Put(plainBath, pbb.Line.Wire("N"), pbd.T("S1")); Put(plainBath, GroundLead(pbb), pbd.T("G"));
        CloseUp(plainBath, PlateFor(pbb, pbd));
        Check(Has(plainBath, "gfci-replacement") && Has(plainBath, "work-order"), "a plain receptacle where the work order wants a GFCI fails 406.12(D)(3)");
        var newGfci = BoxDevice.Create(Devices.Get("gfci15"), "n");
        Check(newGfci.Tripped, "a new GFCI comes out of the box tripped");

        // ---- dimmers ----
        int sDim = 3;
        var dj = SolveDimmer(sDim);
        var dg = BoxCheck.Live(dj);
        dj.Box.New.On = false;
        double offV = BoxCheck.LightVolts(Grid.Build(dj, new PowerState()), dj);
        dj.Box.New.On = true;
        Check(Passes(dj) && BoxCheck.LightVolts(dg, dj) > 110 && offV < 1, "dimmer in the hot: the light comes on, and off when it's off");
        var dn = SolveDimmer(sDim, inNeutral: true);
        Check(Has(dn, "switch-hot") && Has(dn, "box-reidentify"), "dimmer in the neutral: the socket stays live when it's off, and it fails 406.30 (404.2 in 2023)");

        // ---- water heater disconnect ----
        var wj = SolveDisconnect(2);
        var wd = wj.Box.New;
        wd.On = false;
        var woff = Grid.Build(wj, new PowerState());
        bool deadOff = BoxCheck.Downstream(woff, wj) < 1 && Math.Abs(woff.V(Grid.NodeOf(wd.T("T1")))) < 1 && Math.Abs(woff.V(Grid.NodeOf(wd.T("L1")))) > 110;
        wd.On = true;
        Check(Passes(wj) && deadOff && BoxCheck.Downstream(BoxCheck.Live(wj), wj) > 225, "30 A disconnect: 240 V to the water heater, and the handle OFF kills the load side only");
        Check(Has(SolveDisconnect(2, swapped: true), "line-load"), "panel on T1/T2: the blades stay live with the handle off, and it fails");
        Check(Has(SolveDisconnect(2, torque: false), "box-tight"), "lugs snugged by feel instead of torqued fails 110.14(D)");
        var un = SolveDisconnect(2);
        un.Box.Line.Wire("H2").Reidentified = false;
        Check(Has(un, "box-reidentify"), "the white in the 10/2 without its tape fails 200.7(C)(1)");
        var wjb = Levels.Scrambled(CodeEdition.NEC2026, 2, Levels.Scenario.WhDisconnect);
        wjb.Box.PlateOn = false;
        Check(wjb.Box.WhyCantPlaceNew(Devices.Get("disc30")) != null, "the disconnect can't go up until the old wire nuts are off");
        Check(wjb.Box.Splices.Count == 3 && wjb.Box.Splices.All(t => t.Landed.Count == 2), "the junction box has three wire nuts, two wires each");

        // ---- A/C condenser disconnect, outside (v0.7) ----
        int sAc = SeedOf(Levels.Scenario.AcDisconnect, x => x.Box.UnitMocp > 30);
        var aj = SolveAc(sAc);
        Check(Passes(aj) && aj.Box.New.Def.Id == "disc60f" && BoxCheck.Downstream(BoxCheck.Live(aj), aj) > 225, "condenser over 30 A MAX FUSE: a 60 A fusible disconnect fused at MAX FUSE passes and feeds 240 V");
        Check(aj.WorkOrder.Contains("MCA") || aj.WorkOrder.Contains("nameplate"), "the A/C work order gives the nameplate");
        var ajb = Levels.Scrambled(CodeEdition.NEC2026, sAc, Levels.Scenario.AcDisconnect);
        ajb.Box.PlateOn = false;
        foreach (var w in ajb.Box.Wires.ToList()) ajb.Unland(w);
        Check(ajb.Box.WhyCantPlaceNew(Devices.Get("disc30")) != null && ajb.Box.WhyCantPlaceNew(Devices.Get("disc60")) == null, "outside, the indoor 30 A disconnect is refused; a NEMA 3R one goes up");
        Check(Has(SolveAc(sAc, disc: "disc60"), "ac-disconnect"), "a non-fused disconnect where the work order asks for fusing is written up");
        Check(Has(SolveAc(sAc, fuse: 60), "ac-disconnect"), "fuses over the nameplate's MAX FUSE are written up (440.22)");
        Check(ajb.Box.WhyCantFuse(0, 40) != null, "no fuse goes in before the disconnect is up");
        var half = SolveAc(sAc);
        half.Box.New.Fuses[1] = 0;
        Check(!Works(half) && Has(half, "ac-disconnect"), "one fuse missing: that leg is open, the condenser gets no 240 V, and it fails");
        var small = Levels.Scrambled(CodeEdition.NEC2026, SeedOf(Levels.Scenario.AcDisconnect, x => x.Box.UnitMocp <= 30), Levels.Scenario.AcDisconnect);
        small.Box.PlateOn = false;
        foreach (var w in small.Box.Wires.ToList()) small.Unland(w);
        small.Box.New = BoxDevice.Create(Devices.Get("disc30f"), "n");
        Check(small.Box.WhyCantFuse(0, 40) != null && small.Box.WhyCantFuse(0, 30) == null, "a 30 A fusible disconnect takes 30 A class fuses only");
        var dl = SolveAc(sAc);
        dl.Box.New.On = false;
        bool dead = BoxCheck.Downstream(Grid.Build(dl, new PowerState()), dl) < 1;
        Check(dead, "handle OFF: the condenser is dead");

        // ---- outdoor receptacle (v0.7) ----
        var oj = SolveOutdoor(3);
        Check(Passes(oj) && Works(oj), "outdoor GFCI: weather-resistant, under an in-use cover, passes and works");
        Check(Has(SolveOutdoor(3, id: oj.Panel.Circuits[oj.Box.Circuit].Slot.Breaker.Amps >= 20 ? "gfci20" : "gfci15"), "weather-resistant"), "an indoor-grade GFCI outside fails 406.9 (weather-resistant)");
        Check(Has(SolveOutdoor(3, cover: "cover-flat"), "in-use-cover"), "a flat cover out in the rain fails 406.9(B)(1): it needs an in-use cover");
        Check(Devices.IsPlate("cover-inuse") && !Devices.IsPlate("cover-inuse~iv") && SupplyHouse.Get("cover-inuse") != null && SupplyHouse.Get("fuse35") != null, "the supply house sells in-use covers (gray only) and fuses");
        var payJob = SolveAc(sAc);
        var pp = new Profile();
        pp.Truck.Add("disc60f", 1); pp.Truck.Add(Devices.FuseId(payJob.Box.UnitMocp), 2);
        pp.CompleteJob(payJob, true, null, 40);
        Check(pp.Truck.Count("disc60f") == 0 && pp.Truck.Count(Devices.FuseId(payJob.Box.UnitMocp)) == 0, "payday takes the fusible disconnect and both fuses off the truck");

        // ---- doorbells (v0.8) ----
        int sDead = SeedOf(Levels.Scenario.Doorbell, x => !x.Box.VideoDoorbell), sVid = SeedOf(Levels.Scenario.Doorbell, x => x.Box.VideoDoorbell);
        var deadBell = Levels.Scrambled(CodeEdition.NEC2026, sDead, Levels.Scenario.Doorbell);
        var deadG = BoxCheck.Pressed(deadBell);
        var ol = deadBell.Box.Old.Leads;
        Check(BoxCheck.ChimeVolts(deadG) < 1 && deadG.Volts(Grid.BoxNode(ol.Wire("H")), Grid.BoxNode(ol.Wire("N"))) > 110
            && deadG.Volts(Grid.NodeOf(deadBell.Box.Old.T("S1")), Grid.NodeOf(deadBell.Box.Old.T("S2"))) < 1, "deadBell doorbell: 120 V on the old transformer's leads, 0 V out its screws: its primary is burned open");
        var bj = SolveDoorbell(sDead, id: "bell16-10");
        double ring = BoxCheck.ChimeVolts(BoxCheck.Pressed(bj)), idle = BoxCheck.ChimeVolts(BoxCheck.Live(bj));
        Check(Passes(bj) && Works(bj) && ring > BoxCheck.ChimeMin && ring < BoxCheck.ChimeMax && idle < 1, $"a new 16 V 10 VA transformer: the chime rings when the button's pressed ({ring:0.0} V) and rests when it's not");
        var vj = SolveDoorbell(sVid, id: "bell16-10");
        Check(Has(vj, "doorbell-transformer") && !Works(vj), "video doorbell on a 10 VA transformer: it keeps rebooting, and it's written up");
        Check(Passes(SolveDoorbell(sVid)) && Works(SolveDoorbell(sVid)), "video doorbell on a 16 V 30 VA transformer works and passes");
        var hv = SolveDoorbell(sDead, id: "xfmr24-40");
        Check(Has(hv, "doorbell-transformer") && BoxCheck.ChimeVolts(BoxCheck.Pressed(hv)) > BoxCheck.ChimeMax, "a 24 V furnace transformer overdrives the 16 V chime and fails");
        var lv = SolveDoorbell(sDead, lineOnScrews: true);
        Check(Has(lv, "class2-separation") && BoxCheck.ChimeVolts(BoxCheck.Pressed(lv)) > 100, "bell wire spliced onto the 120 V in the box: line voltage on the doorbell wiring, and it fails");
        Check(Has(SolveDoorbell(sDead, groundLead: false), "device-ground"), "the transformer's green lead capped off instead of spliced to the ground fails");
        Check(Has(SolveDoorbell(sDead, coverOn: false), "jbox-cover"), "the junction box left open fails");
        var bjb = Levels.Scrambled(CodeEdition.NEC2026, sDead, Levels.Scenario.Doorbell);
        Check(bjb.Box.WhyCantLand(bjb.Box.Cables.First(c => c.Role == CableRole.Bell).Wire("R"), bjb.Box.Old.T("S1")) == null || bjb.Box.Old.T("S1").Landed.Count > 0,
            "the bell wire on the transformer's screws can be worked with the box's cover on");
        Check(bjb.Box.WhyCantRemoveOld() != null && bjb.Box.WhyCantPlaceNew(Devices.Get("bell16-30")) != null, "the old transformer stays until its wires are off, and the new one waits for it");
        Check(SupplyHouse.Get("bell16-30") != null && SupplyHouse.Get("bell16-30~iv") == null && Devices.Get("bell16-10~bk") == null, "the supply house sells doorbell transformers (no colors)");

        // ---- standby generator (v0.9) ----
        int sBig = SeedOf(Levels.Scenario.Generator, x => x.Box.GenBreaker == 60);
        var gj = SolveGen(sBig);
        var outG = BoxCheck.Outage(gj);
        double util = BoxCheck.Downstream(BoxCheck.Live(gj), gj), gen = BoxCheck.Downstream(outG, gj);
        int gk = gj.Box.Circuit;
        double back = Math.Abs(outG.V(Grid.BoxNode(gj.Box.Line.Wire("H"))));
        Check(Passes(gj) && util > 225 && gen > 220 && gj.Box.New.OnGen && back < 1, $"transfer switch: the loads run on the utility ({util:0} V), and on the generator with the utility breaker off ({gen:0} V), with nothing fed back up the utility side");
        Check(outG.Volts(Grid.FarEnd(gk, "H"), Grid.FarEnd(gk, "N")) > 110 && outG.Volts(Grid.FarEnd(gk, "H2"), Grid.FarEnd(gk, "N")) > 110, "on the generator, the 120 V loads get 120 V (neutral through the transfer switch's solid neutral)");
        Check(Has(SolveGen(sBig, ats: "ats50"), "ats-rating"), "a 50 A transfer switch on a 60 A generator is written up");
        var sw = SolveGen(sBig, swapped: true);
        Check(Has(sw, "ats-terminals") && !Works(sw), "generator and utility swapped: written up, and the loads don't transfer");
        var gnn = SolveGen(sBig, genNeutral: false);
        Check(Has(gnn, "ats-terminals"), "the generator's neutral left off the neutral bar is written up");
        var gjb = Levels.Scrambled(CodeEdition.NEC2026, sBig, Levels.Scenario.Generator);
        gjb.Box.PlateOn = false;
        Check(gjb.Box.WhyCantPlaceNew(Devices.Get("ats100")) != null && gjb.Box.WhyCantPlaceNew(Devices.Get("disc60")) != null, "the transfer switch waits for the splices to come apart, and a plain disconnect is refused");
        Check(BoxCheck.Downstream(BoxCheck.Live(gjb), gjb) > 225 && BoxCheck.Downstream(BoxCheck.Outage(gjb), gjb) < 1, "before the job, the essential loads run on the utility and go dark in an outage");
        gj.Box.GenAuto = false;
        Check(!Works(gj), "generator switch OFF: no transfer, and the job isn't done");
        gj.Box.GenAuto = true;

        // ---- service work (v1.0) ----
        var sj = SolveService(3);
        double sv = BoxCheck.ServiceVolts(BoxCheck.Live(sj));
        Check(Passes(sj) && sv > 230 && sj.Box.TapsMade == 3, $"meter socket swapped and the drop re-tapped: the house gets {sv:0} V across the legs, three taps made");
        var sst = Levels.Scrambled(CodeEdition.NEC2026, 3, Levels.Scenario.Service);
        Check(sst.Box.WhyCantCutDrop("N") != null && sst.Box.WhyCantPullMeter() != null && sst.Box.WhyCantRemoveOld() != null,
            "the neutral can't be cut before the legs, the meter stays in until the cover's off, and the old socket stays until the meter's out");
        sst.Box.CutDrop("H"); sst.Box.CutDrop("H2");
        double cutV = BoxCheck.Live(sst).V(Grid.BoxNode(sst.Box.Line.Wire("H")));
        Check(cutV < 1, $"with the drop's legs cut, the socket's line side is dead ({cutV:0.0} V)");
        var hot = Levels.Scrambled(CodeEdition.NEC2026, 3, Levels.Scenario.Service);
        hot.Box.PlateOn = false; hot.Box.MeterIn = false;
        double lineV = BoxCheck.Live(hot).V(Grid.BoxNode(hot.Box.Line.Wire("H"))), loadV = BoxCheck.ServiceVolts(BoxCheck.Live(hot));
        Check(lineV > 100 && loadV < 1, $"meter pulled with the drop still on: the line lugs stay live ({lineV:0} V to ground) and the house goes dark ({loadV:0} V)");
        Check(Has(SolveService(3, swapped: true), "meter-socket"), "line and load swapped on the meter socket is written up");
        Check(Has(SolveService(3, gec: false), "meter-socket"), "the grounding electrode conductor left off is written up");
        Check(Has(SolveService(3, socket: "meter100"), "meter-socket"), "a 100 A socket where the work order calls for 200 A is written up");
        var nt = SolveService(3, retap: false);
        Check(Has(nt, "drop-taps") && !Works(nt), "the drop left cut: written up, and the house stays dark");
        Check(nt.Box.WhyCantTapDrop("H", true) != null && nt.Box.WhyCantTapDrop("N", false) != null && nt.Box.WhyCantTapDrop("N", true) == null,
            "re-tapping: the neutral goes on first, and each tap needs a connector off the truck");
        var q2 = new Profile();
        q2.Truck.Add("meter200", 1); q2.Truck.Add("tapline", 3);
        var spay = q2.CompleteJob(SolveService(3), true, null, 40);
        Check(q2.Truck.Count("meter200") == 0 && q2.Truck.Count("tapline") == 0 && SupplyHouse.Get("tapline") != null && SupplyHouse.Get("meter200").Group == "Meter sockets and service",
            "payday takes the meter socket and the three multi-tap connectors off the truck; the supply house sells both");

        // ---- panel swaps (v1.1) ----
        int s3 = SeedOf(Levels.Scenario.Subpanel, x => x.Box.Line.Wire("G") == null);
        int s4 = SeedOf(Levels.Scenario.Subpanel, x => x.Box.Line.Wire("G") != null);
        var sb = SolveSub(s3);
        var sg = BoxCheck.Live(sb);
        Check(Passes(sb) && Works(sb) && sb.Box.FeederId == "ser4", "old 3-wire feeder replaced with 4-4-4-6 SER, new panel, every circuit moved: passes and every load runs");
        Check(Passes(SolveSub(s4)), "a 4-wire feeder can stay: swap the panel and move the circuits");
        Check(Has(SolveSub(s3, bonded: true), "sub-isolated"), "the bonding screw left in a subpanel is written up");
        Check(Has(SolveSub(s4, groundsOnNeutral: true), "sub-isolated"), "grounds on the neutral bar in a subpanel are written up");
        var kept = SolveSub(s3, keepOldFeeder: true);
        Check(Has(kept, "sub-feeder"), "keeping the old 3-wire feeder (no equipment ground) is written up");
        Check(Has(SolveSub(s4, feeder: "ser6"), "sub-feeder"), "6 AWG aluminum SER (50 A) on the 60 A feeder breaker is written up");
        Check(Has(SolveSub(s4, directory: false), "sub-breakers"), "a blank circuit directory is written up");
        Check(Has(SolveSub(s4, breakerFor: c => c.TwoHots ? "vl30-2" : "vl30-2"), "sub-breakers"), "a 120 V circuit on a 2-pole breaker is written up");
        Check(Has(SolveSub(s4, breakerFor: c => c.TwoHots ? "vl40-2" : c.Awg <= 12 ? "vl20" : "vl15"), "sub-breakers"), "a 240 V circuit on a breaker bigger than its wire is written up");
        var sst2 = Levels.Scrambled(CodeEdition.NEC2026, s4, Levels.Scenario.Subpanel);
        Check(sst2.Box.WhyCantRemoveOld() != null && sst2.Box.WhyCantPlaceNew(Devices.Get("lc125")) != null && Works(sst2) == false,
            "the old panel stays until its wires are off, and the new one waits for it");
        var lcNew = BoxDevice.Create(Devices.Get("lc125"), "n");
        Check(Sub.WhyCantSnap(lcNew, 1, Catalog.Breaker("ar15afci")) != null && Sub.WhyCantSnap(lcNew, 11, Catalog.Breaker("vl30-2")) != null && Sub.WhyCantSnap(lcNew, 1, Catalog.Breaker("vl20")) == null,
            "only Sparkz breakers snap in, and a 2-pole needs the space below it");
        var oldCircuitV = BoxCheck.Live(sst2).Volts(Grid.SubNode(sst2.Box.Branches.First(), "H"), Grid.SubNode(sst2.Box.Branches.First(), "N"));
        Check(oldCircuitV > 110, $"before the job the old panel runs the garage circuits ({oldCircuitV:0} V)");
        var q3 = new Profile();
        q3.Truck.Add("lc125", 1); q3.Truck.Add("ser4", 50); q3.Truck.Add("vl20", 6); q3.Truck.Add("vl15", 2); q3.Truck.Add("vl20-2", 2); q3.Truck.Add("vl30-2", 2);
        int brk = q3.Truck.Count("vl20");
        q3.CompleteJob(SolveSub(s3), true, null, 40);
        Check(q3.Truck.Count("lc125") == 0 && q3.Truck.Count("ser4") < 50 && q3.Truck.Count("vl20") < brk && SupplyHouse.Get("ser4") != null && SupplyHouse.Get("lcold") == null,
            "payday takes the panel, the breakers and the SER off the truck; the supply house sells SER and new load centers, not the old Arcwell");

        // ---- splices ----
        var job2 = Levels.Scrambled(CodeEdition.NEC2026, sMid, Levels.Scenario.ReceptacleSwap);
        var b2 = Open(job2);
        var (pa, pb) = b2.AddPigtail("black");
        var (qa, qb) = b2.AddPigtail("black");
        var lev = b2.Splice(job2, true, pa, qa);
        Check(lev.Ports == 3 && b2.WhyCantLand(b2.Line.Wire("H"), lev) == null, "a lever connector takes 3 wires");
        job2.Land(b2.Line.Wire("H"), lev);
        Check(b2.WhyCantLand(b2.Load.Wire("H"), lev) != null, "a full lever connector refuses a 4th");
        job2.Unland(pa); job2.Unland(qa); job2.Unland(b2.Line.Wire("H"));
        Check(!b2.Splices.Contains(lev) && b2.TossPigtail(pa) && !b2.Pigtails.Contains(pb), "an emptied connector comes off, and a free pigtail can be thrown away");
        Check(b2.WhyCantLand(b2.Load.Wire("H"), b2.Old.T("B1")) == null && b2.Old.InBox == false, "wires land on a device once it's pulled out");
        b2.Old.InBox = true;
        Check(b2.WhyCantLand(b2.Load.Wire("H"), b2.Old.T("B1")) != null, "...and not while it's screwed into the box");

        // ---- back-stab service call ----
        var bs = Levels.Scrambled(CodeEdition.NEC2026, 5, Levels.Scenario.Backstab);
        var bg = On(bs);
        int bk = bs.Box.Circuit;
        var bf = BoxCheck.Face(bg, bs.Box.Old);
        Check(bs.IsRepair && !bs.IsDeviceJob && Diagnose.Normal(bf.hn) && bg.LoadVolts(bk, bs.FaultCircuit.Loads.First(l => l.Name == "TV")) < 1,
            "back-stab call: the box's own receptacle works and the rest of the room is dead");
        FixBackstab(bs);
        var bfix = On(bs);
        Check(Repairs.Problems(bs, bfix).Count == 0 && bfix.LoadVolts(bk, bs.FaultCircuit.Loads.First(l => l.Name == "TV")) > 110,
            "moving the wires under the screws brings the TV back");

        // ---- truck and saves ----
        var q = new Profile();
        Check(q.Truck.Count("rec15tr") == 10 && q.Truck.Count("lever") == 50 && q.Truck.Count("plate-decora") == 10, "the starter van has receptacles, plates and lever connectors");
        var djob = SolveDimmer(sDim);
        djob.Box.SplicesMadeLever = 2;
        int dimmers = q.Truck.Count("dimmer"), levers = q.Truck.Count("lever");
        var dpay = q.CompleteJob(djob, true, null, 40);
        Check(dimmers == 2 && q.Truck.Count("dimmer") == 1 && q.Truck.Count("lever") == levers - 2 && dpay.Notes.Any(n => n.Contains("dimmer")), "payday takes the dimmer and the lever connectors off the truck");
        var v03 = Profile.Deserialize("money=500\ntruck=nm14-2*250,vl20*1\n");
        Check(v03.Truck.Count("rec15tr") == 10 && v03.Truck.Count("nm14-2") == 250 && v03.DeviceKit, "a v0.3 save gets the device kit once");
        var again = Profile.Deserialize(v03.Serialize());
        Check(again.Truck.Count("rec15tr") == 10, "...and not again on the next load");
        Check(Profile.Deserialize("money=500\nxp=10\n").Truck.Count("rec15tr") == 10, "a save from before v0.3 gets one kit with the starter van");
        Check(SupplyHouse.Items.Count(d => d.Kind == StockKind.Device) == Devices.All.Count(d => !d.NotSold) + 4 * Devices.All.Count(d => d.Colorable) && SupplyHouse.Get("disc30") != null && SupplyHouse.Get("plate-decora") != null
            && SupplyHouse.Get("rec15tr~iv") != null && SupplyHouse.Get("plate-decora~bk") != null && SupplyHouse.Get("disc30~iv") == null,
            "the supply house sells every device and both wall plates, in white, ivory, light almond, black and gray (no colored disconnects)");

        // ---- what the customer asked for ----
        int sCol = SeedOf(Levels.Scenario.ReceptacleSwap, x => x.Box.WantColor == "iv" && x.Panel.Circuits[x.Box.Circuit].Slot.Breaker.HasArcFault && x.Box.WantDecora == null);
        var colJob = SolveReceptacle(sCol, id: "rec15tr");
        Check(Passes(colJob) && colJob.Box.New.Def.Color == "iv" && colJob.WorkOrder.Contains("ivory"), "an ivory request: an ivory receptacle with the old ivory plate passes");
        var white = Levels.Scrambled(CodeEdition.NEC2026, sCol, Levels.Scenario.ReceptacleSwap);
        white.Box.WantColor = "bk";
        var cwb = Open(white);
        var cwd = white.Box.New = BoxDevice.Create(Devices.Get("rec15tr"), "n");
        Put(white, cwb.Line.Wire("H"), cwd.T("B1")); Put(white, cwb.Line.Wire("N"), cwd.T("S1"));
        if (cwb.Load != null) { Put(white, cwb.Load.Wire("H"), cwd.T("B2")); Put(white, cwb.Load.Wire("N"), cwd.T("S2")); }
        Put(white, GroundLead(cwb), cwd.T("G"));
        CloseUp(white, null);
        Check(Has(white, "customer-choice"), "a white receptacle and the old ivory plate where the customer asked for black: written up");
        int sDec = SeedOf(Levels.Scenario.ReceptacleSwap, x => x.Box.WantDecora == true && x.Panel.Circuits[x.Box.Circuit].Slot.Breaker.HasArcFault);
        var decJob = Levels.Scrambled(CodeEdition.NEC2026, sDec, Levels.Scenario.ReceptacleSwap);
        Check(decJob.WorkOrder.Contains("decorator"), "a decorator request is in the work order");
        Check(Devices.Get("rocker~gy")?.Short == "Rocker switch (gray)" && Devices.Get("plate-duplex~zz") == null && !Devices.IsPlate("plate-duplex~zz"), "colored ids: names, and unknown colors are refused");
    }

    static int Main()
    {
        var good = Correct();
        var rep = Inspector.Inspect(good, CodeEdition.NEC2026);
        foreach (var v in rep.Violations) Console.WriteLine("   unexpected: " + v.Section + " " + v.Message);
        Check(rep.Passed, "correct job passes 2026 inspection");
        var good23 = Correct(CodeEdition.NEC2023);
        foreach (var v in Inspector.Inspect(good23, CodeEdition.NEC2023).Violations) Console.WriteLine("   unexpected 2023: " + v.Section + " " + v.Message);
        Check(Inspector.Inspect(good23, CodeEdition.NEC2023).Passed, "correct job passes 2023 inspection (bond left in)");
        Check(Simulator.Energize(good23).Safe, "2023 service panel with bond is safe");
        var sim = Simulator.Energize(good);
        foreach (var e in sim.Events) Console.WriteLine("   " + e.Severity + ": " + e.Text);
        Check(sim.Safe && sim.LightOn, "correct job is safe and the light turns on");
        Check(sim.BreakerTripped, "15 A breaker trips on the 18.8 A heater + vacuum load");

        var fresh = Levels.Level1();
        Check(Has(fresh, "breaker-installed"), "empty job fails: no breaker");

        var j = Correct(); var s = j.NewBreakerSlot; j.InstallBreaker(s, B("vl20afci")); j.Land(j.Cable.Hot, s.Lug); s.Lug.Torqued = true;
        Check(Has(j, "wire-size"), "20 A breaker on 14 AWG fails 240.4(D)");
        Check(Simulator.Energize(j).WireOverheated, "20 A breaker on 14 AWG overheats the wire");
        j.ChangeCable(C("nm12-2"));
        j.Land(j.Cable.Hot, s.Lug); j.Land(j.Cable.Neutral, j.Panel.NeutralBar.First(t => t.ConductorCount == 0)); j.Land(j.Cable.Ground, j.Panel.GroundBar.First(t => t.ConductorCount == 0));
        foreach (var c in j.Cable.Conductors) c.LandedOn.Torqued = true; j.Cable.ConnectorInstalled = true;
        Check(!Has(j, "wire-size"), "20 A breaker on 12 AWG is fine");
        Check(Simulator.Energize(j).Safe, "20 A on 12 AWG runs the day safely");

        j = Correct(); s = j.NewBreakerSlot; j.InstallBreaker(s, B("vl15")); j.Land(j.Cable.Hot, s.Lug); s.Lug.Torqued = true;
        Check(Has(j, "afci"), "standard breaker in a bedroom fails 210.12");

        j = Correct(); s = j.NewBreakerSlot; j.InstallBreaker(s, B("ar15afci")); j.Land(j.Cable.Hot, s.Lug); s.Lug.Torqued = true;
        Check(Has(j, "listed-breaker"), "other-brand breaker fails 110.3(B)");
        Check(!Simulator.Energize(j).Safe, "other-brand breaker is a fire hazard");

        j = Correct(); j.Land(j.Cable.Neutral, j.Panel.NeutralBar.First(t => t.PreexistingConductors > 0)); j.Cable.Neutral.LandedOn.Torqued = true;
        Check(Has(j, "one-neutral-per-terminal"), "neutral on an occupied hole fails 408.41");

        j = Correct(CodeEdition.NEC2023); j.Land(j.Cable.Ground, j.Panel.NeutralBar.First(t => t.ConductorCount == 0)); j.Cable.Ground.LandedOn.Torqued = true;
        Check(Inspector.Inspect(j, CodeEdition.NEC2023).Passed, "2023: ground on the neutral bar is allowed in the service panel");
        j = Correct(); j.Land(j.Cable.Ground, j.Panel.NeutralBar.First(t => t.ConductorCount == 0)); j.Cable.Ground.LandedOn.Torqued = true;
        Check(Has(j, "neutral-ground-separation"), "2026: ground on the neutral bar of a feeder panel fails");

        j = Correct(); j.Panel.BondingScrewInstalled = true;
        Check(Has(j, "bonding"), "2026: bonding screw left in a feeder panel fails");
        Check(Simulator.Energize(j).ShockHazard, "2026: bonded feeder panel puts current on grounds");
        j = Correct(CodeEdition.NEC2023); j.Panel.BondingScrewInstalled = false;
        Check(Has(j, "bonding", CodeEdition.NEC2023), "2023: service panel without its bond fails");

        j = Correct(); j.Land(j.Cable.Neutral, j.NewBreakerSlot.Lug); j.Land(j.Cable.Hot, j.Panel.NeutralBar.First(t => t.ConductorCount == 0));
        foreach (var c in j.Cable.Conductors) c.LandedOn.Torqued = true;
        Check(Has(j, "terminations"), "swapped hot and neutral fails");
        Check(Simulator.Energize(j).ShockHazard, "swapped hot and neutral is a shock hazard");

        j = Correct(); j.Land(j.Cable.Ground, j.NewBreakerSlot.Lug); j.NewBreakerSlot.Lug.Torqued = true;
        Check(Has(j, "one-wire-per-lug"), "two wires on the breaker fails as a double tap");
        Check(Simulator.Energize(j).ShockHazard, "ground on the breaker is a shock hazard");

        j = Correct(); j.NewBreakerSlot.Lug.Torqued = false;
        Check(Has(j, "torque"), "untorqued lug fails 110.14(D)");
        var loose = Simulator.Energize(j);
        Check(loose.BreakerTripped && loose.Safe, "AFCI trips on the loose connection");

        j = Correct(); j.InstallBreaker(j.NewBreakerSlot, B("vl15")); j.Land(j.Cable.Hot, j.Panel.Slots.First(x => !x.Preexisting && x.Breaker != null).Lug);
        Check(Simulator.Energize(j).FireHazard, "standard breaker misses the loose connection: fire hazard");

        j = Correct(); j.NewBreakerSlot.Lug.Snug = true; j.NewBreakerSlot.Lug.Torqued = false;
        Check(Has(j, "torque") && Simulator.Energize(j).Safe, "snugged with a plain screwdriver: no arcing, but fails 110.14(D)");

        j = Correct(); j.Cable.ConnectorInstalled = false; j.DirectoryLabel = "";
        Check(Has(j, "cable-clamp") && Has(j, "directory"), "no connector and no label both fail");

        j = Correct(); j.Unland(j.Cable.Neutral);
        var open = Simulator.Energize(j);
        Check(!open.LightOn, "open neutral leaves the light off");


        // ---- room variants ----
        var g = Correct(); g = Levels.Level1(CodeEdition.NEC2026, 1);
        Check(g.RoomRequiresGfci && !g.RoomRequiresAfci, "garage job needs GFCI, not AFCI");
        g.Panel.BondingScrewInstalled = false;
        var gs = g.Panel.Slots.First(x => !x.Preexisting);
        g.InstallBreaker(gs, B("vl15afci"));
        Check(Has(g, "gfci"), "AFCI-only breaker on the garage job fails 210.8(A)");
        g.InstallBreaker(gs, B("vl15gfci"));
        Check(!Has(g, "gfci"), "GFCI breaker on the garage job passes 210.8(A)");

        // ---- v1.8: whole-home surge protector ----
        {
            var sp = Solve(Levels.Scenario.SurgeProtector, 3);
            Check(sp.Cable.Def.Leads && sp.Cable.ConnectorInstalled && sp.TableCables.Count == 0, "surge protector: its leads come pre-pulled, no cable on the table");
            Check((sp.NewBreakerSlot.Index - 1) / 2 == 0 && Passes(sp), "surge protector on a 2-pole 20 A in the top spaces passes");
            Check(Simulator.Energize(sp).Events.Any(x => x.Text.Contains("PROTECTED")), "surge protector lights up PROTECTED");
            var sg = Solve(Levels.Scenario.SurgeProtector, 3); SwapBreaker(sg, "vl20-2gfci");
            Check(Has(sg, "spd-install"), "surge protector on a GFCI breaker gets a red tag");
            var s30 = Solve(Levels.Scenario.SurgeProtector, 3); SwapBreaker(s30, "vl30-2");
            Check(Has(s30, "appliance-rating") && Has(s30, "wire-size"), "surge protector on 30 A fails its instructions and 240.4(D)");
            var spLow = Levels.Scrambled(CodeEdition.NEC2026, 3, Levels.Scenario.SurgeProtector);
            spLow.ChangeCable(Catalog.SpdLeads); spLow.Cable.ConnectorInstalled = true;
            var spLowSlot = spLow.Panel.Slots.Last(x => x.Breaker == null && spLow.Panel.SlotBelow(x) is BreakerSlot y && y.Breaker == null);
            Check0(spLow.InstallBreaker(spLowSlot, B("vl20-2"))); WireUp(spLow); spLow.DirectoryLabel = "Surge protector";
            Check(Has(spLow, "spd-install") && !Has(spLow, "terminations"), "surge protector spLow in the panel gets moved up");
            var noN = Solve(Levels.Scenario.SurgeProtector, 4); noN.Unland(noN.Cable.Neutral);
            Check(Simulator.Energize(noN).Events.Any(x => x.Text.Contains("dark")), "surge protector with no neutral stays dark");
        }

        // ---- v1.9: portable generator inlet + interlock ----
        {
            var gi = Solve(Levels.Scenario.GenInlet, 5);
            Check(gi.Panel.OpenTopSide == (gi.NewBreakerSlot.Index - 1) % 2 && (gi.NewBreakerSlot.Index - 1) / 2 == 0 && Passes(gi), "generator inlet: 30 A 2-pole under the interlock passes");
            Check(Simulator.Energize(gi).Events.Any(x => x.Text.Contains("interlock")), "generator inlet runs the house on the generator");
            var gn = Solve(Levels.Scenario.GenInlet, 5); gn.Panel.InterlockInstalled = false;
            Check(Has(gn, "gen-interlock"), "generator inlet with no interlock kit gets a 702.5 red tag");
            var gw = Solve(Levels.Scenario.GenInlet, 5); gw.Panel.InterlockSide = 1 - gw.Panel.InterlockSide;
            Check(Has(gw, "gen-interlock"), "generator breaker on the other side from the kit gets a red tag");
            var gg = Solve(Levels.Scenario.GenInlet, 5); SwapBreaker(gg, "vl30-2gfci");
            Check(Has(gg, "gen-interlock"), "a GFCI breaker can't be backfed");
            var g20 = Solve(Levels.Scenario.GenInlet, 5); SwapBreaker(g20, "vl20-2");
            Check(Has(g20, "min-rating") && Simulator.Energize(g20).BreakerTripped, "a 20 A generator breaker is too small and trips");
            var gTwo = Solve(Levels.Scenario.GenInlet, 5, CodeEdition.NEC2026, "nm10-2");
            Check(Has(gTwo, "four-wire"), "10/2 to the inlet fails: it needs a neutral");
        }

        // ---- v1.10: hardwired smoke alarms ----
        {
            var sm = SolveSmoke(7);
            Check(sm.Box.Alarms >= 3 && Passes(sm) && BoxCheck.NotWorking(sm, BoxCheck.Live(sm), true).Count == 0, "smoke alarm: new harness spliced black/white/red passes and works");
            var smo = Levels.Scrambled(CodeEdition.NEC2026, 7, Levels.Scenario.SmokeAlarm);
            Check(smo.Box.WhyCantReach() != null && smo.Box.Splices.Count == 4, "smoke alarm: twisted on at the start, four splices in the box");
            var smr = SolveSmoke(7, skipRed: true);
            Check(Has(smr, "smoke-alarm") && BoxCheck.NotWorking(smr, BoxCheck.Live(smr), true).Any(m => m.Contains("only this alarm")), "smoke alarm without its red spliced isn't interconnected");
            var smh = SolveSmoke(7, redToHot: true);
            Check(Has(smh, "smoke-alarm") && BoxCheck.NotWorking(smh, BoxCheck.Live(smh), true).Any(m => m.Contains("interconnect")), "red interconnect on the hot fries the alarms");
            int coSeed = Enumerable.Range(1, 60).First(sd => Levels.Scrambled(CodeEdition.NEC2026, sd, Levels.Scenario.SmokeAlarm).Box.WantCo);
            var smc = SolveSmoke(coSeed, "smoke-pe");
            Check(Has(smc, "smoke-alarm"), "a smoke-only alarm where the work order wants smoke + CO gets a red tag");
            Check(Passes(SolveSmoke(coSeed)), "a combination smoke + CO alarm passes");
        }

        // ---- v1.11: ceiling fans ----
        {
            int s2 = Enumerable.Range(1, 60).First(sd => !Levels.Scrambled(CodeEdition.NEC2026, sd, Levels.Scenario.CeilingFan).Box.TwoSwitches);
            int s3 = Enumerable.Range(1, 60).First(sd => Levels.Scrambled(CodeEdition.NEC2026, sd, Levels.Scenario.CeilingFan).Box.TwoSwitches);
            var f0 = Levels.Scrambled(CodeEdition.NEC2026, s3, Levels.Scenario.CeilingFan);
            Check(!f0.Box.FanRated && f0.Box.WhyCantReach() != null && f0.Box.Splices.Count == 4 && BoxCheck.Live(f0).Volts(Grid.BoxNode(f0.Box.Old.Leads.Wire("H")), Grid.BoxNode(f0.Box.Old.Leads.Wire("N"))) > 110,
                "ceiling fan: the old light is up and lit, on a light-duty box, the 14/3's red capped");
            var fa = SolveFan(s2); var fb = SolveFan(s3);
            Check(Passes(fa) && Passes(fb) && BoxCheck.NotWorking(fa, BoxCheck.Live(fa), true).Count == 0 && BoxCheck.NotWorking(fb, BoxCheck.Live(fb), true).Count == 0,
                "ceiling fan on a brace: 14/2 (blue with the blacks) and 14/3 (blue on red) both pass and run");
            var fnb = SolveFan(s2, brace: false);
            Check(Has(fnb, "fan-box") && !Passes(fnb), "a fan on the old pancake box gets red-tagged (314.27(C))");
            var fbb = SolveFan(s3, blueOnBlack: true);
            Check(Has(fbb, "ceiling-fan") && BoxCheck.NotWorking(fbb, BoxCheck.Live(fbb), true).Any(m => m.Contains("does nothing")), "with 14/3 and the blue on the black, the second switch does nothing");
            var fng = SolveFan(s2, skipGround: true);
            Check(Has(fng, "device-ground"), "a fan with its green lead capped off fails the ground check");
            var fo = Levels.Scrambled(CodeEdition.NEC2026, s2, Levels.Scenario.CeilingFan);
            Check(fo.Box.WhyCantPlaceNew(Devices.Get("fanbrace")) != null && fo.Box.WhyCantPlaceNew(Devices.Get("fan52")) != null, "no brace or fan until the old light is down");
            var fm = SolveFan(s3);
            Check(fm.Box.MaterialCost >= 149 + 24, "the fan and the brace come off the truck");
        }

        // ---- scrambled work orders ----
        bool allPass = true;
        foreach (var sc in Levels.InstallScenarios)
        foreach (var ed in new[] { CodeEdition.NEC2026, CodeEdition.NEC2023 })
        for (int seed = 1; seed <= 25; seed++)
        {
            var sj = Solve(sc, seed, ed);
            var r = Inspector.Inspect(sj, ed);
            var sr = Simulator.Energize(sj);
            if (!r.Passed || !sr.Satisfied)
            {
                allPass = false;
                Console.WriteLine($"   {sc} seed {seed} {ed}: " + string.Join(" | ", r.Violations.Select(v => v.Message).Concat(sr.Events.Select(x => x.Severity + " " + x.Text))));
            }
        }
        Check(allPass, "every scenario's answer key passes inspection and runs the day, both eras, 25 scrambles each");
        Check(Enumerable.Range(1, 200).All(sd =>
        {
            var pj = Levels.Scrambled(CodeEdition.NEC2026, sd);
            return pj.Panel.Slots.Any(x => x.Breaker == null && pj.Panel.SlotBelow(x)?.Breaker == null)
                && pj.Panel.NeutralBar.Any(t => t.ConductorCount == 0) && pj.Panel.GroundBar.Any(t => t.ConductorCount == 0);
        }), "every scrambled panel has room for a 2-pole breaker, a neutral and a ground");
        Check(Enumerable.Range(1, 400).Select(sd => Levels.Scrambled(CodeEdition.NEC2026, sd).Scenario).Distinct().Count() == Levels.AllScenarios.Length, "all scenarios show up, service calls included");
        Check(Levels.Scrambled(CodeEdition.NEC2026, 5, null, "Kitchen").Scenario != "Kitchen", "never the same scenario twice in a row");

        Check(C("nm6-2").Ampacity == 55 && C("nm6-2").MaxBreakerAmps == 60 && C("mc6-2").Ampacity == 65, "6 AWG: NM 55 A (60 C), MC 65 A (75 C)");

        var ev = SolveEv(true);
        Check(Simulator.Energize(ev).Events.Any(x => x.Text.Contains("green")), "EV charger at 48 A on 60 A and 6/2 MC charges");
        var evNm = SolveEv(true); evNm.ChangeCable(C("nm6-2"));
        { var l = evNm.NewBreakerLugs; evNm.Land(evNm.Cable.Hot, l[0]); evNm.Land(evNm.Cable.Hot2, l[1]); evNm.Cable.Hot2.Reidentified = true;
          evNm.Land(evNm.Cable.Ground, evNm.Panel.GroundBar.First(t => t.ConductorCount == 0)); foreach (var c in evNm.Cable.Conductors) c.LandedOn.Torqued = true;
          evNm.Cable.ConnectorInstalled = true; evNm.Cable.ConnectorKind = CableKind.NM; evNm.Cable.ConnectorLarge = true; }
        Check(Has(evNm, "continuous") && !Has(evNm, "wire-size"), "6/2 NM on a 48 A charger fails the 125% rule (NM is 55 A), not 240.4");
        var ev50 = SolveEv(true); ev50.InstallBreaker(ev50.NewBreakerSlot, B("vl50-2"));
        { var l = ev50.NewBreakerLugs; ev50.Land(ev50.Cable.Hot, l[0]); ev50.Land(ev50.Cable.Hot2, l[1]); foreach (var t in l) t.Torqued = true; }
        Check(Has(ev50, "continuous") && Simulator.Energize(ev50).BreakerTripped, "48 A on a 50 A breaker fails 125% and trips after a few hours");
        var evTape = SolveEv(true); evTape.Cable.Hot2.Reidentified = false;
        Check(Has(evTape, "reidentify"), "white used as a hot without tape fails 200.7(C)(1)");
        var evFit = SolveEv(true); evFit.Cable.ConnectorKind = CableKind.NM;
        Check(Has(evFit, "fitting-type"), "MC cable in a Romex connector fails 330.40");
        var evGnd = SolveEv(true); evGnd.Unland(evGnd.Cable.Ground);
        Check(!Simulator.Energize(evGnd).Satisfied, "charger with no ground refuses to charge");
        var evLow = SolveEv(true); evLow.ChargerSetting = 32;
        Check(Simulator.Energize(evLow).CustomerUnhappy && Inspector.Inspect(evLow, CodeEdition.NEC2026).Passed, "charger set below the work order: passes code, owner unhappy");
        var ev40 = SolveEv(false);
        Check(ev40.AnswerCable == "nm6-2" && Inspector.Inspect(ev40, CodeEdition.NEC2026).Passed, "40 A charger on a 50 A breaker with 6/2 NM passes");

        var bb = Solve(Levels.Scenario.Baseboard, 3);
        var bslot = bb.NewBreakerSlot;
        bb.InstallBreaker(bslot, B("vl15-2")); { var l = bb.NewBreakerLugs; bb.Land(bb.Cable.Hot, l[0]); bb.Land(bb.Cable.Hot2, l[1]); foreach (var t in l) t.Torqued = true; }
        Check(Has(bb, "continuous") && Simulator.Energize(bb).BreakerTripped, "3,000 W of baseboard on a 15 A 2-pole fails 125% and nuisance trips");
        bb.InstallBreaker(bslot, B("vl20")); bb.Land(bb.Cable.Hot, bslot.Lug); bslot.Lug.Torqued = true;
        Check(Has(bb, "two-pole") && !Simulator.Energize(bb).LightOn, "single-pole breaker on a 240 V heater fails and heats nothing");

        var kit = Solve(Levels.Scenario.Kitchen, 2); var ks = kit.NewBreakerSlot;
        kit.InstallBreaker(ks, B("vl15df")); kit.Land(kit.Cable.Hot, ks.Lug); ks.Lug.Torqued = true;
        Check(Has(kit, "min-rating"), "15 A on kitchen countertop receptacles fails 210.11(C)");
        var bath = Solve(Levels.Scenario.Bathroom, 2); var bs2 = bath.NewBreakerSlot;
        bath.InstallBreaker(bs2, B("vl20afci")); bath.Land(bath.Cable.Hot, bs2.Lug); bs2.Lug.Torqued = true;
        Check(Has(bath, "gfci") && !Has(bath, "afci"), "bathroom needs GFCI, AFCI-only fails");

        var tp = Levels.Scrambled(CodeEdition.NEC2026, 4);
        var bottom = tp.Panel.Slots[Levels.SlotCount - 1];
        Check(tp.WhyCantInstall(bottom, B("vl60-2")) != null && !tp.InstallBreaker(bottom, B("vl60-2")), "2-pole breaker can't go in the bottom space");
        var above = tp.Panel.Slots.FirstOrDefault(x => x.Breaker == null && tp.Panel.SlotBelow(x)?.Preexisting == true);
        Check(above == null || tp.WhyCantInstall(above, B("vl60-2")) != null, "2-pole breaker can't overlap an existing circuit");
        var tw = Solve(Levels.Scenario.EvCharger, 7); var top = tw.NewBreakerSlot; var low = top.SecondPole;
        tw.RemoveBreaker(low);
        Check(top.Breaker == null && low.Breaker == null && tw.NewBreakerSlot == null, "removing either pole removes the whole 2-pole breaker");

        Appliances();
        Electricity();
        Truck();
        DeviceJobs();
        RoughIn();
        GeneratedHouses();

        // ---- career ----
        var p = new Profile();
        Check(p.Has("ironside-drivers") && p.Has("ironside-torque") && !p.Has("kestrel-drivers"), "starter tools owned, Kestrel set not");
        Check(p.WhyCantBuy(ToolTree.Get("ohmline-clamp")) != null, "tier 3 clamp meter locked without the multimeter and skill");
        p.Money = 1000;
        Check(p.Buy(ToolTree.Get("kestrel-drivers")) && p.Money == 915, "buying the Kestrel set costs $85");
        Check(!p.Buy(ToolTree.Get("ohmline-clamp")), "clamp meter still needs the multimeter first");
        p.Buy(ToolTree.Get("ohmline-multimeter"));
        Check(p.WhyCantBuy(ToolTree.Get("ohmline-clamp")).Contains("Troubleshooting"), "clamp meter then needs Troubleshooting 2");

        var f = new Fatigue(1);
        double g1 = f.PopPouch(), g2 = f.PopPouch();
        Check(g2 < g1 || f.Energy == 100, "second Buzz pouch refills less than the first");
        f.Energy = 5;
        Check(f.FumbleChance(WorkAction.Torque, null) >= 0.4, "shaky hands fumble often below 10%");
        f.Energy = 100;
        Check(f.FumbleChance(WorkAction.Torque, null) == 0, "fresh hands never fumble");
        f.PouchesToday = 3; f.Energy = 100;
        Check(f.FumbleChance(WorkAction.Torque, null) > 0 && f.FumbleChance(WorkAction.PullCable, null) == 0, "3 pouches: jittery on fine work only");
        var f2 = new Fatigue(2); double before = f2.Energy; f2.Work(WorkAction.PullCable, null);
        Check(f2.Energy < before && f2.Minutes > 0, "pulling cable drains energy and takes time");
        var tough = new Profile(); tough.Skills[(int)Skill.Safety] = 5;
        var f3 = new Fatigue(2); f3.Work(WorkAction.PullCable, tough);
        Check(100 - f3.Energy < before - f2.Energy, "Safety (stamina) slows the drain");

        var pr = new Profile();
        var done = Correct();
        var pay = pr.CompleteJob(done, true, Simulator.Energize(done), 45);
        Check(pay.Total > 300 && pr.Xp == 175 && pr.JobsDone == 1 && pr.SkillPoints == 2, "payday: money, XP and a skill point");
        pr.Xp = 500; pr.JobsDone = 3;
        Check(!pr.PromoteIfReady(false) && pr.PromoteIfReady(true) && pr.Rank == Rank.Journeyman, "journeyman needs the quiz");
        Check(pr.Raise(Skill.Speed) && pr.Level(Skill.Speed) == 1, "spend a skill point");
        var back = Profile.Deserialize(pr.Serialize());
        Check(back.Money == pr.Money && back.Rank == pr.Rank && back.Level(Skill.Speed) == 1 && back.Tools.SetEquals(pr.Tools), "profile saves and loads");
        Check(RankQuiz.Draw(3, 1).Count == 3, "quiz draws 3 questions");

        // ---- v1.6 bug hunt: every install job, many seeds, both code eras: the textbook answer passes, power-up and
        // payday don't throw; any random work order builds without throwing ----
        foreach (var sc in Levels.InstallScenarios)
        foreach (var ed in new[] { CodeEdition.NEC2026, CodeEdition.NEC2023 })
        {
            string bad = null;
            for (int seed = 1; seed <= 150 && bad == null; seed++)
            {
                try
                {
                    var fj = Solve(sc, seed, ed);
                    var frep = Inspector.Inspect(fj, ed);
                    if (!frep.Passed) { bad = $"seed {seed}: " + string.Join(" | ", frep.Violations.Select(v => v.Section + " " + v.Message)); break; }
                    var power = Simulator.Energize(fj);
                    var payday = new Profile().CompleteJob(fj, true, power, 45);
                    if (payday.Total <= 0) bad = $"seed {seed}: payday {payday.Total}";
                }
                catch (Exception ex) { bad = $"seed {seed}: {ex.GetType().Name} {ex.Message}"; }
            }
            if (bad != null) Console.WriteLine($"   {sc} {ed} {bad}");
            Check(bad == null, $"{sc} ({ed}): the textbook answer passes and pays, 150 scrambles");
        }
        {
            string bad = null;
            for (int seed = 1; seed <= 3000 && bad == null; seed++)
            {
                try { var rj = Levels.Scrambled(seed % 2 == 0 ? CodeEdition.NEC2026 : CodeEdition.NEC2023, seed * 7919, null, null); Simulator.Energize(rj); if (rj.Cable == null) bad = $"seed {seed}: {rj.Scenario} has no cable (the panel view's wire loop needs one)"; }
                catch (Exception ex) { bad = $"seed {seed}: {ex.GetType().Name} {ex.Message}"; }
            }
            if (bad != null) Console.WriteLine("   " + bad);
            Check(bad == null, "3000 random work orders build and power up without an error");
        }

        Console.WriteLine(failures == 0 ? "\nAll checks passed." : $"\n{failures} checks failed.");
        return failures == 0 ? 0 : 1;
    }

    /// v0.6: a different customer's house each job, generated from a seed.
    static void GeneratedHouses()
    {
        bool ok = true; string why = "";
        var shapes = new System.Collections.Generic.HashSet<string>();
        for (int seed = 1; seed <= 400 && ok; seed++)
        {
            var h = Houses.Generate(seed);
            var rooms = h.Rooms.Where(r => r.Use != RoomUse.Garage).ToList();
            void Fail(string m) { if (ok) { ok = false; why = $"seed {seed}: {m}"; } }
            if (rooms.Count > Houses.MaxRooms) Fail($"{rooms.Count} rooms");
            if (h.Rooms.Select(r => r.Name).Distinct().Count() != h.Rooms.Count) Fail("two rooms share a name");
            foreach (var r in rooms)
            {
                if (r.W < 1.9 || r.D < 1.2) Fail($"{r.Name} is only {r.W:0.0} x {r.D:0.0} m");
                if (r.X0 < h.X0 - 1e-6 || r.X1 > h.X1 + 1e-6 || r.Z0 < h.Z0 - 1e-6 || r.Z1 > h.Z1 + 1e-6) Fail($"{r.Name} sticks out of the house");
                foreach (var q in rooms)
                    if (q != r && Math.Min(r.X1, q.X1) - Math.Max(r.X0, q.X0) > 0.01 && Math.Min(r.Z1, q.Z1) - Math.Max(r.Z0, q.Z0) > 0.01) Fail($"{r.Name} overlaps {q.Name}");
            }
            double area = rooms.Sum(r => r.W * r.D), foot = (h.X1 - h.X0) * (h.Z1 - h.Z0);
            if (Math.Abs(area - foot) > 0.05) Fail($"rooms cover {area:0.0} of {foot:0.0} m2");
            foreach (RoomUse u in new[] { RoomUse.Kitchen, RoomUse.Laundry, RoomUse.Hall, RoomUse.Bath, RoomUse.Living, RoomUse.Bedroom })
                if (!h.OfUse(u).Any()) Fail($"no {u}");
            var laundry = h.OfUse(RoomUse.Laundry).First();
            if (!(laundry.X0 < Houses.GarageDoorX - 0.5 && laundry.X1 > Houses.GarageDoorX + 0.5 && Math.Abs(laundry.Z1 - Houses.GarageZ) < 1e-6)) Fail("the garage door doesn't open into the laundry");
            // every room reachable from the laundry through doors and cased openings
            bool Joins(PlanOpening o, PlanRoom a)
            {
                if (o.ZWall) return (Math.Abs(a.Z0 - o.Line) < 1e-6 || Math.Abs(a.Z1 - o.Line) < 1e-6) && o.Center - o.Width / 2 >= a.X0 - 1e-6 && o.Center + o.Width / 2 <= a.X1 + 1e-6;
                return (Math.Abs(a.X0 - o.Line) < 1e-6 || Math.Abs(a.X1 - o.Line) < 1e-6) && o.Center - o.Width / 2 >= a.Z0 - 1e-6 && o.Center + o.Width / 2 <= a.Z1 + 1e-6;
            }
            var seen = new System.Collections.Generic.HashSet<PlanRoom> { laundry };
            var todo = new System.Collections.Generic.Queue<PlanRoom>(seen);
            while (todo.Count > 0)
            {
                var a = todo.Dequeue();
                foreach (var o in h.Openings.Where(o => o.Walk && Joins(o, a)))
                    foreach (var b in rooms.Where(b => b != a && !seen.Contains(b) && Joins(o, b))) { seen.Add(b); todo.Enqueue(b); }
            }
            if (seen.Count != rooms.Count) Fail("can't walk to " + string.Join(", ", rooms.Where(r => !seen.Contains(r)).Select(r => r.Name)));
            foreach (var o in h.Openings.Where(o => o.Kind == OpeningKind.Door && o.Into >= 0))
                if (!Joins(o, h.Rooms[o.Into])) Fail("a door swings into a room it isn't in");
            if (!h.Openings.Any(o => o.Kind == OpeningKind.FrontDoor)) Fail("no front door");
            foreach (var w in h.Openings.Where(o => o.Kind == OpeningKind.Window))
            {
                if (w.ZWall && Math.Abs(w.Line - h.Z1) < 1e-6 && Math.Abs(w.Center) < Houses.GarageHalfW + w.Width / 2) Fail("a window in the garage wall");
                foreach (var o in h.Openings.Where(o => o != w && o.ZWall == w.ZWall && Math.Abs(o.Line - w.Line) < 1e-6))
                    if (Math.Abs(o.Center - w.Center) < (o.Width + w.Width) / 2 + 0.1) Fail("a window runs into another opening");
            }
            var hall = h.OfUse(RoomUse.Hall).First();
            if (!hall.Contains(h.AtticHatchX - 0.75, h.AtticHatchZ - 0.3) || !hall.Contains(h.AtticHatchX + 0.75, h.AtticHatchZ + 0.3)) Fail("the attic hatch isn't in the hallway");
            if (!rooms.Any(r => r.Contains(h.CrawlHatchX - 0.3, h.CrawlHatchZ - 0.4) && r.Contains(h.CrawlHatchX + 0.3, h.CrawlHatchZ + 0.4))) Fail("the crawl hatch isn't inside one room");
            shapes.Add($"{h.X0:0.0}/{h.X1:0.0}/{h.Z0:0.0}/{rooms.Count(r => r.Use == RoomUse.Bedroom)}");
        }
        Check(ok, "400 generated houses: rooms fit the footprint without overlapping, every room is reachable, doors and windows sit right" + (ok ? "" : ": " + why));
        Check(shapes.Count > 100, $"generated houses differ ({shapes.Count} different shapes in 400)");
        var g1 = Houses.Generate(42); var g2 = Houses.Generate(42);
        Check(g1.Rooms.Count == g2.Rooms.Count && g1.X0 == g2.X0 && g1.Customer == g2.Customer && g1.Openings.Count == g2.Openings.Count, "the same seed builds the same house");
        int gen = 0, ranch = 0;
        for (int sd = 1; sd <= 200; sd++)
        {
            var j = Levels.Scrambled(CodeEdition.NEC2026, sd);
            if (j.HouseId.StartsWith("gen-")) gen++; else ranch++;
            if (Houses.Get(j.HouseId).Customer != j.Customer) { gen = -999; break; }
        }
        Check(gen > 140 && ranch > 10, $"most jobs go to a generated house, now and then the rancher ({gen} generated, {ranch} rancher in 200)");
    }
}

