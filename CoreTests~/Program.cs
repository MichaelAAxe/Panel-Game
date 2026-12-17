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
    static CableDef C(string id) => Catalog.Cables.First(c => c.Id == id);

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
    static Job Solve(Levels.Scenario sc, int seed, CodeEdition e = CodeEdition.NEC2026)
    {
        var j = Levels.Scrambled(e, seed, sc);
        j.Panel.BondingScrewInstalled = e == CodeEdition.NEC2023;
        j.ChangeCable(C(j.AnswerCable));
        var def = B(j.AnswerBreaker);
        var slot = j.Panel.Slots.First(x => x.Breaker == null && j.WhyCantInstall(x, def) == null && (!def.TwoPole || j.Panel.SlotBelow(x).Breaker == null));
        Check0(j.InstallBreaker(slot, def));
        var lugs = j.NewBreakerLugs;
        j.Land(j.Cable.Hot, lugs[0]);
        if (j.Cable.Hot2 != null) { j.Land(j.Cable.Hot2, lugs[1]); j.Cable.Hot2.Reidentified = true; }
        else j.Land(j.Cable.Neutral, j.Panel.NeutralBar.First(t => t.ConductorCount == 0));
        j.Land(j.Cable.Ground, j.Panel.GroundBar.First(t => t.ConductorCount == 0));
        foreach (var c in j.Cable.Conductors) c.LandedOn.Torqued = true;
        j.Cable.ConnectorInstalled = true; j.Cable.ConnectorKind = j.Cable.Def.Kind;
        j.DirectoryLabel = j.Room;
        if (j.Kind == CircuitKind.EvCharger) j.ChargerSetting = j.ChargerRequested;
        return j;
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
                if (r.FaultTerminal != null) { r.FaultTerminal.Torqued = true; }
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
          evNm.Cable.ConnectorInstalled = true; evNm.Cable.ConnectorKind = CableKind.NM; }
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

        Electricity();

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

        Console.WriteLine(failures == 0 ? "\nAll checks passed." : $"\n{failures} checks failed.");
        return failures == 0 ? 0 : 1;
    }
}
