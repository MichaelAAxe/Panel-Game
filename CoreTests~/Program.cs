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
        foreach (var sc in Levels.AllScenarios)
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
        Check(Enumerable.Range(1, 60).Select(sd => Levels.Scrambled(CodeEdition.NEC2026, sd).Scenario).Distinct().Count() == Levels.AllScenarios.Length, "all scenarios show up");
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
