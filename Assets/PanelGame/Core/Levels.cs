// Parts catalog and level setup. Brand names are made up; real breakers only fit panels of their own family.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PanelGame.Core
{
    public static class Catalog
    {
        public const string PanelBrand = "Sparkz";

        public static readonly List<BreakerDef> Breakers = new List<BreakerDef>
        {
            new BreakerDef { Id = "vl15", Name = "Sparkz 15 A single pole", Amps = 15, Protection = Protection.Standard, BrandFamily = PanelBrand, Price = 6 },
            new BreakerDef { Id = "vl20", Name = "Sparkz 20 A single pole", Amps = 20, Protection = Protection.Standard, BrandFamily = PanelBrand, Price = 6 },
            new BreakerDef { Id = "vl15afci", Name = "Sparkz 15 A AFCI", Amps = 15, Protection = Protection.AFCI, BrandFamily = PanelBrand, Price = 45 },
            new BreakerDef { Id = "vl20afci", Name = "Sparkz 20 A AFCI", Amps = 20, Protection = Protection.AFCI, BrandFamily = PanelBrand, Price = 45 },
            new BreakerDef { Id = "vl15gfci", Name = "Sparkz 15 A GFCI", Amps = 15, Protection = Protection.GFCI, BrandFamily = PanelBrand, Price = 42 },
            new BreakerDef { Id = "vl15df", Name = "Sparkz 15 A dual function (AFCI + GFCI)", Amps = 15, Protection = Protection.DualFunction, BrandFamily = PanelBrand, Price = 55 },
            new BreakerDef { Id = "ar15afci", Name = "Arcwell 15 A AFCI (other brand)", Amps = 15, Protection = Protection.AFCI, BrandFamily = "Arcwell", Price = 32 },
            new BreakerDef { Id = "vl20gfci", Name = "Sparkz 20 A GFCI", Amps = 20, Protection = Protection.GFCI, BrandFamily = PanelBrand, Price = 44 },
            new BreakerDef { Id = "vl20df", Name = "Sparkz 20 A dual function (AFCI + GFCI)", Amps = 20, Protection = Protection.DualFunction, BrandFamily = PanelBrand, Price = 57 },
            new BreakerDef { Id = "vl15-2", Name = "Sparkz 15 A 2-pole", Amps = 15, Poles = 2, BrandFamily = PanelBrand, Price = 14 },
            new BreakerDef { Id = "vl20-2", Name = "Sparkz 20 A 2-pole", Amps = 20, Poles = 2, BrandFamily = PanelBrand, Price = 14 },
            new BreakerDef { Id = "vl30-2", Name = "Sparkz 30 A 2-pole", Amps = 30, Poles = 2, BrandFamily = PanelBrand, Price = 16 },
            new BreakerDef { Id = "vl40-2", Name = "Sparkz 40 A 2-pole", Amps = 40, Poles = 2, BrandFamily = PanelBrand, Price = 18 },
            new BreakerDef { Id = "vl50-2", Name = "Sparkz 50 A 2-pole", Amps = 50, Poles = 2, BrandFamily = PanelBrand, Price = 22 },
            new BreakerDef { Id = "vl60-2", Name = "Sparkz 60 A 2-pole", Amps = 60, Poles = 2, BrandFamily = PanelBrand, Price = 26 },
        };

        public static BreakerDef Breaker(string id) => Breakers.First(b => b.Id == id);
        public static CableDef Cable(string id) => Cables.First(c => c.Id == id);

        public static readonly List<CableDef> Cables = new List<CableDef>
        {
            new CableDef { Id = "nm14-2", Name = "14/2 NM-B with ground (white jacket)", Awg = 14, JacketColor = "white", Price = 18 },
            new CableDef { Id = "nm12-2", Name = "12/2 NM-B with ground (yellow jacket)", Awg = 12, JacketColor = "yellow", Price = 27 },
            new CableDef { Id = "nm10-2", Name = "10/2 NM-B with ground (orange jacket)", Awg = 10, JacketColor = "orange", Price = 45 },
            new CableDef { Id = "nm6-2", Name = "6/2 NM-B with ground (black jacket)", Awg = 6, JacketColor = "black", Price = 110 },
            new CableDef { Id = "mc6-2", Name = "6/2 MC with green ground (aluminum armor)", Awg = 6, JacketColor = "armor", Kind = CableKind.MC, Price = 150 },
        };
    }

    public static class Levels
    {
        public const int SlotCount = 30;
        public const int NeutralTerminals = 24; // two split bars of 12
        public const int GroundTerminals = 10;

        static readonly string[] ExistingCircuits =
        {
            "Kitchen counter 1", "Kitchen counter 2", "Bathroom", "Laundry", "Living room",
            "Hall + stairs", "Primary bedroom", "Refrigerator", "Dishwasher", "Garage", "Basement lights", "Furnace",
        };

        /// <summary>
        /// 2026 NEC: one- and two-family homes get an outdoor emergency service disconnect, so the indoor panel becomes a
        /// feeder panel (neutral isolated, bond removed). 2023 NEC: the indoor panel is the service equipment and stays bonded.
        /// </summary>
        public static void ApplyEdition(Job job, CodeEdition edition)
        {
            job.Panel.IsServiceEquipment = edition == CodeEdition.NEC2023;
        }

        public const int VariantCount = 3;

        /// <summary>Level 1: add a new 120 V circuit to an existing 200 A panel. The variant picks the room, so the
        /// protection it needs changes: bedroom and family room need AFCI (210.12), garage receptacles need GFCI (210.8(A)).</summary>
        public static Job Level1(CodeEdition edition = CodeEdition.NEC2026, int variant = 0)
        {
            var panel = new Panel { BrandFamily = Catalog.PanelBrand, MainAmps = 200 };
            var std15 = Catalog.Breakers[0];
            for (int i = 0; i < SlotCount; i++)
            {
                var slot = new BreakerSlot { Index = i + 1, Lug = new Terminal { Id = $"B{i + 1}", Kind = TerminalKind.BreakerLug } };
                if (i < ExistingCircuits.Length)
                {
                    slot.Preexisting = true;
                    slot.Breaker = std15;
                    slot.ExistingLabel = ExistingCircuits[i];
                    slot.Lug.PreexistingConductors = 1;
                    slot.Lug.Torqued = true;
                }
                panel.Slots.Add(slot);
            }
            for (int i = 0; i < NeutralTerminals; i++)
                panel.NeutralBar.Add(new Terminal { Id = $"N{i + 1}", Kind = TerminalKind.NeutralBar, PreexistingConductors = i % 12 < 6 ? 1 : 0, Torqued = true });
            for (int i = 0; i < GroundTerminals; i++)
                panel.GroundBar.Add(new Terminal { Id = $"G{i + 1}", Kind = TerminalKind.GroundBar, PreexistingConductors = i < 4 ? 1 : 0, Torqued = true });

            var job = new Job { Panel = panel };
            Load a, b, c;
            switch (((variant % VariantCount) + VariantCount) % VariantCount)
            {
                case 1:
                    job.Title = "Level 1: Garage workbench circuit";
                    job.Room = "Garage";
                    job.RoomRequiresGfci = true;
                    job.WorkOrder = "Add a new circuit for receptacles at the garage workbench and one shop light. The owner runs a 1,200 W air compressor and sometimes a shop vac.";
                    a = new Load { Name = "Shop light", Watts = 60 }; b = new Load { Name = "Air compressor", Watts = 1200 }; c = new Load { Name = "Shop vac", Watts = 1000 };
                    break;
                case 2:
                    job.Title = "Level 1: Family room circuit";
                    job.Room = "Family room";
                    job.RoomRequiresAfci = true;
                    job.WorkOrder = "Add a new circuit for the family room: a 200 W TV setup, and receptacles where the owner runs a 1,500 W space heater.";
                    a = new Load { Name = "TV", Watts = 200 }; b = new Load { Name = "Space heater", Watts = 1500 }; c = new Load { Name = "Vacuum", Watts = 700 };
                    break;
                default:
                    job.Title = "Level 1: Add a bedroom circuit";
                    job.Room = "Bedroom";
                    job.RoomRequiresAfci = true;
                    job.WorkOrder = "Add a new circuit for Bedroom 2. It feeds one 60 W ceiling light and receptacles where the owner runs a 1,500 W space heater.";
                    a = new Load { Name = "Ceiling light", Watts = 60 }; b = new Load { Name = "Space heater", Watts = 1500 }; c = new Load { Name = "Vacuum", Watts = 700 };
                    break;
            }
            job.TableBreakers.AddRange(Catalog.Breakers.Take(7).Select(x => x.Id));
            job.TableCables.AddRange(new[] { "nm14-2", "nm12-2" });
            job.ChangeCable(Catalog.Cables[0]);
            ApplyEdition(job, edition);
            job.DayPhases.Add(new List<Load> { a });
            job.DayPhases.Add(new List<Load> { a, b });
            job.DayPhases.Add(new List<Load> { a, b, c });
            return job;
        }
            // ================= scrambled work orders =================

        public enum Scenario { Bedroom, Garage, FamilyRoom, Kitchen, Bathroom, Laundry, Basement, Baseboard, EvCharger }
        public static readonly Scenario[] AllScenarios = (Scenario[])Enum.GetValues(typeof(Scenario));

        static readonly string[] Existing120 =
        {
            "Kitchen counter 1", "Kitchen counter 2", "Bathroom", "Laundry", "Living room", "Hall + stairs",
            "Primary bedroom", "Bedroom 2", "Refrigerator", "Dishwasher", "Disposal", "Microwave", "Garage",
            "Basement lights", "Furnace", "Dining room", "Smoke alarms", "Porch + exterior",
        };
        static readonly (string label, string breaker)[] Existing240 =
        {
            ("Dryer", "vl30-2"), ("Range", "vl40-2"), ("Water heater", "vl30-2"), ("A/C condenser", "vl30-2"),
        };

        static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (list[i], list[k]) = (list[k], list[i]); }
        }

        /// <summary>An existing 200 A panel with a different mix of circuits each time: 120 V circuits and a couple of
        /// existing 2-pole 240 V circuits, filled from the top with a few gaps, and used holes on the bars.</summary>
        public static Panel ScrambledPanel(Random rng)
        {
            var panel = new Panel { BrandFamily = Catalog.PanelBrand, MainAmps = 200 };
            for (int i = 0; i < SlotCount; i++)
                panel.Slots.Add(new BreakerSlot { Index = i + 1, Lug = new Terminal { Id = $"B{i + 1}", Kind = TerminalKind.BreakerLug } });

            var units = new List<(string label, BreakerDef def)>();
            var names = Existing120.ToList(); Shuffle(names, rng);
            foreach (var n in names.Take(rng.Next(8, 13)))
            {
                bool twenty = n.StartsWith("Kitchen") || n == "Bathroom" || n == "Laundry" || n == "Dishwasher" || n == "Disposal" || n == "Microwave" || n == "Garage";
                units.Add((n, Catalog.Breaker(twenty ? "vl20" : "vl15")));
            }
            var big = Existing240.ToList(); Shuffle(big, rng);
            foreach (var (label, id) in big.Take(rng.Next(1, 3))) units.Add((label, Catalog.Breaker(id)));
            Shuffle(units, rng);

            const int maxRow = 11; // keep the bottom rows open on both sides
            var rowPtr = new int[2];
            int neutrals = 0;
            foreach (var (label, def) in units)
            {
                int col = rowPtr[0] == rowPtr[1] ? rng.Next(2) : rowPtr[0] < rowPtr[1] ? 0 : 1;
                if (rng.NextDouble() < 0.15) rowPtr[col]++;                 // a spare space left by the last electrician
                if (rowPtr[col] + def.Poles > maxRow) { col = 1 - col; if (rowPtr[col] + def.Poles > maxRow) continue; }
                var top = panel.Slots[rowPtr[col] * 2 + col];
                top.Preexisting = true; top.ExistingLabel = label; top.Breaker = def;
                top.Lug.PreexistingConductors = 1; top.Lug.Torqued = true;
                if (def.TwoPole)
                {
                    var below = panel.SlotBelow(top);
                    Panel.Pair(top, below, def);
                    below.Preexisting = true; below.ExistingLabel = label;
                    below.Lug.PreexistingConductors = 1; below.Lug.Torqued = true;
                    if (label == "Dryer" || label == "Range") neutrals++;   // 120/240 V appliances bring a neutral
                }
                else neutrals++;
                rowPtr[col] += def.Poles;
            }

            for (int i = 0; i < NeutralTerminals; i++)
                panel.NeutralBar.Add(new Terminal { Id = $"N{i + 1}", Kind = TerminalKind.NeutralBar, Torqued = true });
            var nPtr = new int[2];
            for (int n = 0; n < neutrals; n++)
            {
                int bar = nPtr[0] == nPtr[1] ? rng.Next(2) : nPtr[0] < nPtr[1] ? 0 : 1;
                if (rng.NextDouble() < 0.2) nPtr[bar]++;
                if (nPtr[bar] >= 10) bar = 1 - bar;
                if (nPtr[bar] >= 10) break;
                panel.NeutralBar[bar * 12 + nPtr[bar]].PreexistingConductors = 1;
                nPtr[bar]++;
            }
            for (int i = 0; i < GroundTerminals; i++)
                panel.GroundBar.Add(new Terminal { Id = $"G{i + 1}", Kind = TerminalKind.GroundBar, Torqued = true });
            int grounds = rng.Next(3, 7), g = 0;
            for (int i = 0; i < GroundTerminals - 2 && g < grounds; i++)
            {
                if (rng.NextDouble() < 0.2) continue;
                panel.GroundBar[i].PreexistingConductors = 1; g++;
            }
            return panel;
        }

        /// <summary>A random work order (never the same kind twice in a row) on a scrambled panel.</summary>
        public static Job Scrambled(CodeEdition edition, int seed, Scenario? only = null, string avoid = null)
        {
            var rng = new Random(seed);
            var pool = AllScenarios.Where(x => x.ToString() != avoid).ToList();
            var sc = only ?? pool[rng.Next(pool.Count)];
            var job = new Job { Panel = ScrambledPanel(rng), Scenario = sc.ToString() };
            var phases = new List<List<Load>>();
            void Day(params (string name, int watts)[] loads)
            {
                var acc = new List<Load>();
                foreach (var (name, watts) in loads) { acc.Add(new Load { Name = name, Watts = watts }); phases.Add(acc.ToList()); }
            }
            void Table(string breakers, string cables, string answerBreaker, string answerCable)
            {
                var b = breakers.Split(' ').ToList(); Shuffle(b, rng);
                job.TableBreakers.AddRange(b);
                job.TableCables.AddRange(cables.Split(' '));
                job.AnswerBreaker = answerBreaker; job.AnswerCable = answerCable;
            }

            switch (sc)
            {
                case Scenario.Bedroom:
                    int n = rng.Next(2, 5);
                    job.Title = $"Bedroom {n} circuit"; job.Room = $"Bedroom {n}"; job.RoomRequiresAfci = true;
                    job.WorkOrder = $"Add a new circuit for Bedroom {n}: one 60 W ceiling light and receptacles where the owner runs a 1,500 W space heater.";
                    Day(("Ceiling light", 60), ("Space heater", 1500), ("Vacuum", 700));
                    Table("vl15 vl20 vl15afci vl20afci ar15afci vl15gfci", "nm14-2 nm12-2", "vl15afci", "nm14-2");
                    break;
                case Scenario.Garage:
                    job.Title = "Garage workbench circuit"; job.Room = "Garage"; job.RoomRequiresGfci = true;
                    job.WorkOrder = "Add a circuit for receptacles at the garage workbench and one shop light. The owner runs a 1,200 W air compressor and sometimes a shop vac.";
                    Day(("Shop light", 60), ("Air compressor", 1200), ("Shop vac", 1000));
                    Table("vl15 vl20 vl15gfci vl20gfci vl15afci vl20-2", "nm14-2 nm12-2", "vl15gfci", "nm14-2");
                    break;
                case Scenario.FamilyRoom:
                    job.Title = "Family room circuit"; job.Room = "Family room"; job.RoomRequiresAfci = true;
                    job.WorkOrder = "Add a new circuit for the family room: a 200 W TV setup, and receptacles where the owner runs a 1,500 W space heater.";
                    Day(("TV", 200), ("Space heater", 1500), ("Vacuum", 700));
                    Table("vl15 vl20 vl15afci vl20afci vl15df ar15afci", "nm14-2 nm12-2", "vl15afci", "nm14-2");
                    break;
                case Scenario.Kitchen:
                    job.Title = "Kitchen countertop circuit"; job.Room = "Kitchen";
                    job.RoomRequiresAfci = true; job.RoomRequiresGfci = true; job.MinBreakerAmps = 20; job.Fee = 450;
                    job.WorkOrder = "The owner is remodeling and wants another small-appliance circuit for the new countertop receptacles: toaster, coffee maker and a microwave.";
                    Day(("Toaster", 1100), ("Coffee maker", 900), ("Microwave", 1200));
                    Table("vl15 vl20 vl20gfci vl20afci vl20df vl15df", "nm14-2 nm12-2", "vl20df", "nm12-2");
                    break;
                case Scenario.Bathroom:
                    job.Title = "Bathroom receptacle circuit"; job.Room = "Bathroom";
                    job.RoomRequiresGfci = true; job.MinBreakerAmps = 20;
                    job.WorkOrder = "New bathroom in the basement: a dedicated circuit for the vanity receptacles and vanity light. Two people get ready at once with hair dryers.";
                    Day(("Vanity light", 120), ("Hair dryer", 1500), ("Second hair dryer", 1500));
                    Table("vl15 vl20 vl15gfci vl20gfci vl20afci vl20df", "nm14-2 nm12-2", "vl20gfci", "nm12-2");
                    break;
                case Scenario.Laundry:
                    job.Title = "Laundry room circuit"; job.Room = "Laundry room"; job.Device = "light";
                    job.RoomRequiresAfci = true; job.RoomRequiresGfci = true; job.MinBreakerAmps = 20;
                    job.WorkOrder = "Moving the laundry upstairs: add the laundry room's receptacle circuit for the washer, plus where the owner irons and steams clothes.";
                    Day(("Washer", 1000), ("Iron", 1200), ("Clothes steamer", 900));
                    Table("vl20 vl20afci vl20gfci vl20df vl15df vl15gfci", "nm14-2 nm12-2", "vl20df", "nm12-2");
                    break;
                case Scenario.Basement:
                    job.Title = "Basement workshop circuit"; job.Room = "Basement"; job.RoomRequiresGfci = true;
                    job.WorkOrder = "Unfinished basement workshop: receptacles for a work light, a dehumidifier that runs all the time, and a 1,500 W table saw.";
                    Day(("Work light", 100), ("Dehumidifier", 600), ("Table saw", 1500));
                    Table("vl15 vl20 vl15gfci vl20gfci vl15afci vl20afci", "nm14-2 nm12-2", "vl20gfci", "nm12-2");
                    break;
                case Scenario.Baseboard:
                    int b = rng.Next(2, 5);
                    job.Title = "240 V baseboard heat"; job.Room = $"Bedroom {b}"; job.Device = "heater";
                    job.Kind = CircuitKind.Heat240; job.ContinuousLoad = true; job.Fee = 450;
                    job.WorkOrder = $"Bedroom {b} is always cold. Add a 240 V circuit for two 1,500 W baseboard heaters on one thermostat. The cable has two conductors and a ground.";
                    Day(("Baseboard heater 1", 1500), ("Baseboard heater 2", 1500));
                    Table("vl15-2 vl20-2 vl30-2 vl20 vl20afci vl15afci", "nm14-2 nm12-2 nm10-2", "vl20-2", "nm12-2");
                    break;
                default: // EV charger
                    bool full = rng.NextDouble() < 0.7;
                    job.Title = "Hardwired EV charger"; job.Room = "Garage"; job.Device = "charger";
                    job.Kind = CircuitKind.EvCharger; job.ContinuousLoad = true; job.Fee = 750;
                    job.ChargerRequested = full ? 48 : 40; job.ChargerMaxBreaker = 60; job.ChargerSetting = 16;
                    job.WorkOrder = $"Install the owner's white wall charger in the garage, hardwired, set for {job.ChargerRequested} A charging. Its instructions allow up to a 60 A breaker. The load calculation is done: the service has room.";
                    phases.Add(new List<Load> { new Load { Name = "Car charging", Watts = job.ChargerRequested * 240, Charger = true } });
                    Table("vl30-2 vl40-2 vl50-2 vl60-2 vl20gfci vl20-2", "nm10-2 nm6-2 mc6-2",
                        full ? "vl60-2" : "vl50-2", full ? "mc6-2" : "nm6-2");
                    break;
            }
            job.Title = "Work order: " + job.Title;
            foreach (var p in phases) job.DayPhases.Add(p);
            job.ChangeCable(Catalog.Cable(job.TableCables[0]));
            ApplyEdition(job, edition);
            return job;
        }
    }
}
