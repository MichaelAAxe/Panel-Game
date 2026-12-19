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
            // supply house prices (made-up brand, priced like a mainstream plug-in breaker line, Dec 2026; guesses)
            B("vl15", "Sparkz 15 A single pole", 15, 1, Protection.Standard, 9),
            B("vl20", "Sparkz 20 A single pole", 20, 1, Protection.Standard, 9),
            B("vl15afci", "Sparkz 15 A AFCI", 15, 1, Protection.AFCI, 48),
            B("vl20afci", "Sparkz 20 A AFCI", 20, 1, Protection.AFCI, 48),
            B("vl15gfci", "Sparkz 15 A GFCI", 15, 1, Protection.GFCI, 47),
            B("vl15df", "Sparkz 15 A dual function (AFCI + GFCI)", 15, 1, Protection.DualFunction, 58),
            new BreakerDef { Id = "ar15afci", Name = "Arcwell 15 A AFCI (other brand)", Amps = 15, Protection = Protection.AFCI, BrandFamily = "Arcwell", Price = 32 },
            B("vl20gfci", "Sparkz 20 A GFCI", 20, 1, Protection.GFCI, 49),
            B("vl20df", "Sparkz 20 A dual function (AFCI + GFCI)", 20, 1, Protection.DualFunction, 60),
            B("vl15-2", "Sparkz 15 A 2-pole", 15, 2, Protection.Standard, 19),
            B("vl20-2", "Sparkz 20 A 2-pole", 20, 2, Protection.Standard, 19),
            B("vl30-2", "Sparkz 30 A 2-pole", 30, 2, Protection.Standard, 21),
            B("vl40-2", "Sparkz 40 A 2-pole", 40, 2, Protection.Standard, 24),
            B("vl50-2", "Sparkz 50 A 2-pole", 50, 2, Protection.Standard, 27),
            B("vl60-2", "Sparkz 60 A 2-pole", 60, 2, Protection.Standard, 33),
            // v0.3: the in-between sizes, and 2-pole GFCI breakers for dryers, ranges and outdoor A/C
            B("vl25-2", "Sparkz 25 A 2-pole", 25, 2, Protection.Standard, 22),
            B("vl35-2", "Sparkz 35 A 2-pole", 35, 2, Protection.Standard, 24),
            B("vl45-2", "Sparkz 45 A 2-pole", 45, 2, Protection.Standard, 28),
            B("vl30-2gfci", "Sparkz 30 A 2-pole GFCI", 30, 2, Protection.GFCI, 128),
            B("vl40-2gfci", "Sparkz 40 A 2-pole GFCI", 40, 2, Protection.GFCI, 135),
            B("vl50-2gfci", "Sparkz 50 A 2-pole GFCI", 50, 2, Protection.GFCI, 142),
            // v1.3: 2-pole GFCI breakers in every size an A/C condenser's nameplate can call for (210.8(F))
            B("vl15-2gfci", "Sparkz 15 A 2-pole GFCI", 15, 2, Protection.GFCI, 122),
            B("vl20-2gfci", "Sparkz 20 A 2-pole GFCI", 20, 2, Protection.GFCI, 124),
            B("vl25-2gfci", "Sparkz 25 A 2-pole GFCI", 25, 2, Protection.GFCI, 126),
            B("vl35-2gfci", "Sparkz 35 A 2-pole GFCI", 35, 2, Protection.GFCI, 132),
            B("vl45-2gfci", "Sparkz 45 A 2-pole GFCI", 45, 2, Protection.GFCI, 138),
            B("vl60-2gfci", "Sparkz 60 A 2-pole GFCI", 60, 2, Protection.GFCI, 156),
        };

        static BreakerDef B(string id, string name, int amps, int poles, Protection prot, int price) =>
            new BreakerDef { Id = id, Name = name, Amps = amps, Poles = poles, Protection = prot, BrandFamily = PanelBrand, Price = price };

        public static BreakerDef Breaker(string id) => Breakers.First(b => b.Id == id);
        public static CableDef Cable(string id) => id == SpdLeads.Id ? SpdLeads : Cables.First(c => c.Id == id);

        /// <summary>v1.8: a whole-home surge protector's own leads, 12 AWG black, red, white and green, already through the
        /// knockout from the protector mounted beside the panel. Not sold by the foot, so not in the supply house list.</summary>
        public static readonly CableDef SpdLeads = new CableDef
        {
            Id = "spd-leads", Name = "Surge protector leads (12 AWG black, red, white, green)", Awg = 12, Wires = 3, JacketColor = "black", Leads = true, PerFoot = 0,
        };
        public static bool IsBreaker(string id) => Breakers.Any(b => b.Id == id);
        public static bool IsCable(string id) => Cables.Any(c => c.Id == id);

        /// <summary>Price per foot from a supply house's posted box prices (Dec 2026): 12/2 NM $144.57 for 250 ft,
        /// 10/3 NM $331.08 for 250 ft, 6/3 NM $472.59 for 125 ft. The other sizes are scaled from those (guesses).</summary>
        public static readonly List<CableDef> Cables = new List<CableDef>
        {
            NM("nm14-2", 14, 2, 0.40), NM("nm12-2", 12, 2, 0.58), NM("nm10-2", 10, 2, 0.95), NM("nm6-2", 6, 2, 2.85),
            NM("nm8-2", 8, 2, 1.65),
            MC("mc6-2", 6, 2, 3.30),
            NM("nm14-3", 14, 3, 0.62), NM("nm12-3", 12, 3, 0.88), NM("nm10-3", 10, 3, 1.32), NM("nm8-3", 8, 3, 2.25), NM("nm6-3", 6, 3, 3.78),
            MC("mc14-2", 14, 2, 0.62), MC("mc12-2", 12, 2, 0.78), MC("mc12-3", 12, 3, 1.15), MC("mc10-2", 10, 2, 1.25),
            MC("mc10-3", 10, 3, 1.65), MC("mc8-3", 8, 3, 2.90), MC("mc6-3", 6, 3, 4.40),
        };

        /// <summary>NM-B jacket colors are an industry convention: white 14, yellow 12, orange 10, black 8 and 6.</summary>
        static CableDef NM(string id, int awg, int wires, double perFoot)
        {
            string color = awg switch { 14 => "white", 12 => "yellow", 10 => "orange", _ => "black" };
            return new CableDef { Id = id, Name = $"{awg}/{wires} NM-B with ground ({color} jacket)", Awg = awg, Wires = wires, JacketColor = color, PerFoot = perFoot };
        }

        static CableDef MC(string id, int awg, int wires, double perFoot) => new CableDef
        {
            Id = id, Name = $"{awg}/{wires} MC with green ground (aluminum armor)", Awg = awg, Wires = wires, JacketColor = "armor", Kind = CableKind.MC, PerFoot = perFoot,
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

        public enum Scenario
        {
            Bedroom, Garage, FamilyRoom, Kitchen, Bathroom, Laundry, Basement, Baseboard, EvCharger,
            WaterHeater, AirConditioner, Dryer, Range, Dishwasher,
            // service calls: something in the house is wrong; find it with your meter and fix it
            LooseNeutral, LooseHot, ServiceNeutral, SharedNeutral, OpenGround, TrippedGfci,
            // device work (v0.4): swap or add a device in a box out in the house
            ReceptacleSwap, GfciSwap, DimmerSwap, WhDisconnect, AcDisconnect, OutdoorReceptacle,
            // device service call (v0.4)
            Backstab,
            // rough-in (v0.5): new work in the open framing of the bonus room going up behind the garage
            RoughReceptacles, RoughFan, RoughRoom,
            // doorbells (v0.8): the transformer on its junction box in the garage
            Doorbell,
            // standby generators (v0.9): the automatic transfer switch on the outside wall
            Generator,
            // service work (v1.0): the meter socket, with the drop cut and re-tapped at the weatherhead
            Service,
            // panel swaps (v1.1): the garage subpanel, and its feeder when it's the old 3-wire kind
            Subpanel,
            // tankless water heaters (v1.2): a gas one's 15 A dedicated receptacle, or an electric one's big 240 V circuit
            GasTankless, ElectricTankless,
            // HVAC (v1.3): an air handler or electric furnace with heat strips, in the attic, the crawl space or the utility room
            AirHandler,
            // everyday dedicated circuits (v1.7): sump pump, refrigerator, over-the-range microwave, garage door opener,
            // heated bathroom floor, well pump, pool pump
            SumpPump, Refrigerator, Microwave, GarageOpener, FloorHeat, WellPump, PoolPump,
            // v1.8: a whole-home surge protector (Type 2 SPD) on a 2-pole breaker at the top of the panel
            SurgeProtector,
            // v1.9: a 30 A power inlet for a portable generator, backfed through a 2-pole breaker under an interlock kit
            GenInlet,
            // v1.10: replace the hallway's old hardwired smoke alarm (device work)
            SmokeAlarm,
            // v1.11: swap a bedroom's ceiling light for a ceiling fan with a light kit (device work)
            CeilingFan,
        }
        public static readonly Scenario[] AllScenarios = (Scenario[])Enum.GetValues(typeof(Scenario));
        public static readonly Scenario[] RepairScenarios =
            { Scenario.LooseNeutral, Scenario.LooseHot, Scenario.ServiceNeutral, Scenario.SharedNeutral, Scenario.OpenGround, Scenario.TrippedGfci, Scenario.Backstab };
        public static readonly Scenario[] DeviceScenarios = { Scenario.ReceptacleSwap, Scenario.GfciSwap, Scenario.DimmerSwap, Scenario.WhDisconnect, Scenario.AcDisconnect, Scenario.OutdoorReceptacle, Scenario.Doorbell, Scenario.Generator, Scenario.Service, Scenario.Subpanel, Scenario.SmokeAlarm, Scenario.CeilingFan };
        public static readonly Scenario[] RoughScenarios = { Scenario.RoughReceptacles, Scenario.RoughFan, Scenario.RoughRoom };
        public static readonly Scenario[] InstallScenarios = AllScenarios.Where(x => !RepairScenarios.Contains(x) && !DeviceScenarios.Contains(x) && !RoughScenarios.Contains(x)).ToArray();
        public static bool IsRepair(Scenario s) => RepairScenarios.Contains(s);
        public static bool IsDevice(Scenario s) => DeviceScenarios.Contains(s);
        public static bool IsRough(Scenario s) => RoughScenarios.Contains(s);
        /// <summary>How often a new work order is a service call, device work or a rough-in, instead of a new circuit.</summary>
        public const double RepairChance = 0.25, DeviceChance = 0.25, RoughChance = 0.2;

        static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (list[i], list[k]) = (list[k], list[i]); }
        }

        /// <summary>One existing circuit to put in the panel, before it has a breaker space.</summary>
        sealed class Unit
        {
            public string Label;
            public CircuitUse Use = CircuitUse.General;
            public string Breaker;
            public int Awg;
            public readonly List<string> Rooms = new List<string>(), Lights = new List<string>();
            public readonly List<CircuitLoad> Loads = new List<CircuitLoad>();
            public bool Gfci;
            public int Spaces => Catalog.Breaker(Breaker).Poles;
            public bool HasNeutral => Use != CircuitUse.Fixed240;
        }

        /// <summary>The circuits a house like this would have: one per room (two small-appliance circuits in the kitchen),
        /// a few appliance circuits and one or two 240 V loads. Small rooms share a circuit when the panel runs short.</summary>
        static List<Unit> PlanUnits(HousePlan plan, Random rng, bool sharedKitchen)
        {
            var req = new List<Unit>();
            var opt = new List<Unit>();
            var big = new List<Unit>();
            var must = new List<Unit>();
            Unit U(string label, string brk, int awg, CircuitUse use = CircuitUse.General)
            {
                var u = new Unit { Label = label, Breaker = brk, Awg = awg, Use = use };
                return u;
            }
            string kitchen = plan.OfUse(RoomUse.Kitchen).Select(r => r.Name).FirstOrDefault();
            var hall = plan.OfUse(RoomUse.Hall).FirstOrDefault();
            foreach (var r in plan.Rooms)
            {
                Unit u;
                switch (r.Use)
                {
                    case RoomUse.Bedroom: case RoomUse.Living: case RoomUse.Family: case RoomUse.Office:
                        u = U(r.Name, "vl15", 14); u.Rooms.Add(r.Name); u.Lights.Add(r.Name); req.Add(u);
                        break;
                    case RoomUse.Dining:
                        // dining room receptacles are small-appliance circuits too; the kitchen lights often ride along
                        u = U(r.Name, "vl20", 12); u.Rooms.Add(r.Name); u.Lights.Add(r.Name);
                        if (kitchen != null) u.Lights.Add(kitchen);
                        req.Add(u);
                        break;
                    case RoomUse.Kitchen:
                        if (sharedKitchen)
                        {
                            u = U("Kitchen counters", "vl20-2", 12, CircuitUse.Shared); u.Rooms.Add(r.Name); u.Gfci = true; req.Add(u);
                        }
                        else
                            for (int i = 1; i <= 2; i++) { u = U($"Kitchen counter {i}", "vl20", 12); u.Rooms.Add(r.Name); u.Gfci = true; req.Add(u); }
                        u = U("Refrigerator", "vl20", 12, CircuitUse.Appliance); u.Loads.Add(new CircuitLoad { Name = "refrigerator", Watts = 150 }); opt.Add(u);
                        opt.Add(U("Dishwasher", "vl20", 12, CircuitUse.Appliance));
                        opt.Add(U("Disposal", "vl15", 14, CircuitUse.Appliance));
                        u = U("Microwave", "vl20", 12, CircuitUse.Appliance); opt.Add(u);
                        big.Add(U("Range", "vl40-2", 8, CircuitUse.Range));
                        break;
                    case RoomUse.Bath:
                        u = U(r.Name, "vl20", 12); u.Rooms.Add(r.Name); u.Lights.Add(r.Name); u.Gfci = true; req.Add(u);
                        break;
                    case RoomUse.Laundry:
                        u = U("Laundry", "vl20", 12); u.Rooms.Add(r.Name); u.Gfci = true; req.Add(u);
                        // the house has a 4-wire dryer receptacle, so the dryer circuit is always there
                        u = U("Dryer", "vl30-2", 10, CircuitUse.Dryer); u.Rooms.Add(r.Name); must.Add(u);
                        break;
                    case RoomUse.Utility:
                        u = U("Furnace", "vl15", 14, CircuitUse.Appliance); u.Loads.Add(new CircuitLoad { Name = "furnace blower", Watts = 450 }); opt.Insert(0, u);
                        big.Add(U("Water heater", "vl30-2", 10, CircuitUse.Fixed240));
                        break;
                    case RoomUse.Hall:
                        u = U(r.Name + " + smoke alarms", "vl15", 14); u.Rooms.Add(r.Name); u.Lights.Add(r.Name); req.Add(u);
                        break;
                    case RoomUse.Garage:
                        u = U("Garage", "vl20", 12); u.Rooms.Add(r.Name); u.Lights.Add(r.Name); u.Gfci = true; req.Add(u);
                        break;
                    case RoomUse.Basement:
                        u = U(r.Name, "vl20", 12); u.Rooms.Add(r.Name); u.Lights.Add(r.Name); u.Gfci = !plan.BasementFinished; req.Add(u);
                        break;
                }
            }
            // laundry and utility lights ride on the hall circuit (the laundry receptacle circuit can't feed lights),
            // and so do the utility room's receptacles
            var hallUnit = req.FirstOrDefault(x => hall != null && x.Rooms.Contains(hall.Name)) ?? req.FirstOrDefault(x => x.Use == CircuitUse.General && x.Lights.Count > 0);
            foreach (var r in plan.Rooms.Where(r => r.Use == RoomUse.Laundry || r.Use == RoomUse.Utility || (r.Use == RoomUse.Kitchen && !req.Any(x => x.Lights.Contains(r.Name)))))
                hallUnit?.Lights.Add(r.Name);
            foreach (var r in plan.OfUse(RoomUse.Utility)) hallUnit?.Rooms.Add(r.Name);
            opt.Add(U("Porch + exterior", "vl15", 14));
            var ac = U("A/C condenser", "vl30-2", 10, CircuitUse.Fixed240); big.Add(ac);

            // a big house shares circuits between small rooms before the panel runs out of spaces
            while (req.Sum(x => x.Spaces) > 15)
            {
                var pair = req.Where(x => x.Use == CircuitUse.General && x.Breaker == "vl15" && !x.Label.Contains("smoke")).OrderBy(x => x.Rooms.Count).Take(2).ToList();
                if (pair.Count < 2) break;
                pair[0].Label += " + " + pair[1].Label;
                pair[0].Rooms.AddRange(pair[1].Rooms);
                pair[0].Lights.AddRange(pair[1].Lights);
                req.Remove(pair[1]);
            }

            var units = new List<Unit>(req);
            int room = 21 - units.Sum(x => x.Spaces);
            foreach (var m in must) { units.Add(m); room -= m.Spaces; }
            Shuffle(big, rng);
            int bigCount = room >= 6 ? rng.Next(must.Count > 0 ? 0 : 1, 3) : must.Count > 0 ? 0 : 1;
            foreach (var b in big.Take(bigCount)) { units.Add(b); room -= 2; }
            var optional = opt.Take(1).ToList();                                     // the furnace (or fridge) is always there
            var rest = opt.Skip(1).ToList(); Shuffle(rest, rng);
            optional.AddRange(rest.Take(rng.Next(2, 5)));
            foreach (var o in optional) if (room-- > 0) units.Add(o);
            return units;
        }

        /// <summary>Things running in a lived-in house: a lamp here, the TV, the fridge, the furnace blower.</summary>
        static void StandingLoads(Unit u, Random rng)
        {
            if (u.Loads.Count > 0) return;
            switch (u.Use)
            {
                case CircuitUse.General:
                    if (u.Label.StartsWith("Living") || u.Label.StartsWith("Family")) u.Loads.Add(new CircuitLoad { Name = "TV and lamps", Watts = 220 });
                    else if (u.Label.StartsWith("Office")) u.Loads.Add(new CircuitLoad { Name = "computer", Watts = 250 });
                    else if (rng.NextDouble() < 0.45) u.Loads.Add(new CircuitLoad { Name = "lamps", Watts = 60 * rng.Next(1, 3) });
                    break;
                case CircuitUse.Fixed240:
                    if (u.Label == "Water heater" && rng.NextDouble() < 0.5) u.Loads.Add(new CircuitLoad { Name = "water heater elements", A = "H", B = "H2", Watts = 4500 });
                    break;
                case CircuitUse.Dryer:
                    if (rng.NextDouble() < 0.2)
                    {
                        u.Loads.Add(new CircuitLoad { Name = "dryer heat", A = "H", B = "H2", Watts = 5000 });
                        u.Loads.Add(new CircuitLoad { Name = "dryer drum motor", Watts = 300 });
                    }
                    break;
            }
        }

        /// <summary>An existing 200 A panel for the house: its circuits in a different order each time, filled from the top
        /// with a few gaps, each with its neutral and ground on the bars (a couple of grounds share a screw, as listed).</summary>
        public static Panel ScrambledPanel(Random rng, HousePlan plan = null, bool sharedKitchen = false, bool openTop = false)
        {
            plan = plan ?? Houses.Rancher();
            var panel = new Panel { BrandFamily = Catalog.PanelBrand, MainAmps = 200 };
            for (int i = 0; i < SlotCount; i++)
                panel.Slots.Add(new BreakerSlot { Index = i + 1, Lug = new Terminal { Id = $"B{i + 1}", Kind = TerminalKind.BreakerLug } });

            var units = PlanUnits(plan, rng, sharedKitchen);
            foreach (var u in units) StandingLoads(u, rng);
            Shuffle(units, rng);
            // 2-pole breakers go in somewhere in the top half, so there are always two rows free in a column for them
            var twoPoles = units.Where(u => u.Spaces == 2).ToList();
            units = units.Where(u => u.Spaces == 1).ToList();
            foreach (var u in twoPoles) units.Insert(rng.Next(Math.Max(1, units.Count / 2)), u);

            const int maxRow = 11; // keep the bottom rows open on both sides
            int gaps = maxRow * 2 - units.Sum(u => u.Spaces);
            var rowPtr = new int[2];
            // v1.8: a job that needs the spaces next to the main (a surge protector) finds the top two rows of one side open
            if (openTop) { int side = rng.Next(2); rowPtr[side] = 2; panel.OpenTopSide = side; gaps = Math.Max(0, gaps - 2); }
            var placed = new List<HouseCircuit>();
            foreach (var u in units)
            {
                var def = Catalog.Breaker(u.Breaker);
                int col = rowPtr[0] == rowPtr[1] ? rng.Next(2) : rowPtr[0] < rowPtr[1] ? 0 : 1;
                if (gaps > 0 && rng.NextDouble() < 0.15) { rowPtr[col]++; gaps--; }    // a spare space left by the last electrician
                if (rowPtr[col] + def.Poles > maxRow) { col = 1 - col; if (rowPtr[col] + def.Poles > maxRow) continue; }
                var top = panel.Slots[rowPtr[col] * 2 + col];
                top.Preexisting = true; top.ExistingLabel = u.Label; top.Breaker = def;
                top.Lug.PreexistingConductors = 1; top.Lug.Torqued = true;
                if (def.TwoPole)
                {
                    var below = panel.SlotBelow(top);
                    Panel.Pair(top, below, def);
                    below.Preexisting = true; below.ExistingLabel = u.Label;
                    below.Lug.PreexistingConductors = 1; below.Lug.Torqued = true;
                }
                rowPtr[col] += def.Poles;
                var c = new HouseCircuit { Label = u.Label, Use = u.Use, Slot = top, Awg = u.Awg, Meters = 8 + rng.Next(18), Gfci = u.Gfci };
                c.Rooms.AddRange(u.Rooms); c.LightRooms.AddRange(u.Lights); c.Loads.AddRange(u.Loads);
                placed.Add(c);
            }

            // neutrals: one per hole, in the order the circuits went in, spread over both bars, leaving room at the bottom
            for (int i = 0; i < NeutralTerminals; i++)
                panel.NeutralBar.Add(new Terminal { Id = $"N{i + 1}", Kind = TerminalKind.NeutralBar, Torqued = true });
            var withNeutral = placed.Where(c => c.Use != CircuitUse.Fixed240).ToList();
            const int perBar = 10;   // the bottom two holes of each bar stay open
            int spare = 2 * perBar - withNeutral.Count;
            var nPtr = new int[2];
            foreach (var c in withNeutral)
            {
                int bar = nPtr[0] == nPtr[1] ? rng.Next(2) : nPtr[0] < nPtr[1] ? 0 : 1;
                if (spare > 0 && rng.NextDouble() < 0.2) { nPtr[bar]++; spare--; }
                if (nPtr[bar] >= perBar) bar = 1 - bar;
                if (nPtr[bar] >= 12) break;
                var t = panel.NeutralBar[bar * 12 + nPtr[bar]];
                t.PreexistingConductors = 1;
                c.Neutral = t;
                nPtr[bar]++;
            }

            // grounds: the ground bar takes two or three under a screw (as listed), leaving the bottom holes open
            for (int i = 0; i < GroundTerminals; i++)
                panel.GroundBar.Add(new Terminal { Id = $"G{i + 1}", Kind = TerminalKind.GroundBar, Torqued = true });
            int perHole = Math.Max(1, (int)Math.Ceiling(placed.Count / 7.0));
            int g = 0, left = placed.Count;
            var order = placed.ToList(); Shuffle(order, rng);
            foreach (var c in order)
            {
                var t = panel.GroundBar[g];
                bool full = t.PreexistingConductors >= perHole;
                bool skip = t.PreexistingConductors > 0 && rng.NextDouble() < 0.25 && (6 - g) * perHole >= left;
                if ((full || skip) && g < GroundTerminals - 3) { g++; t = panel.GroundBar[g]; }
                t.PreexistingConductors++;
                c.Ground = t;
                left--;
            }
            panel.Circuits.AddRange(placed);
            return panel;
        }

        /// <summary>A random work order (never the same kind twice in a row) on a scrambled panel.</summary>
        public static Job Scrambled(CodeEdition edition, int seed, Scenario? only = null, string avoid = null)
        {
            var rng = new Random(seed);
            Scenario sc;
            if (only.HasValue) sc = only.Value;
            else
            {
                double roll = rng.NextDouble();
                var pool = (roll < RepairChance ? RepairScenarios : roll < RepairChance + DeviceChance ? DeviceScenarios
                        : roll < RepairChance + DeviceChance + RoughChance ? RoughScenarios : InstallScenarios)
                    .Where(x => x.ToString() != avoid).ToList();
                sc = pool[rng.Next(pool.Count)];
            }
            var plan = Houses.Get(Houses.PickId(rng));   // a different customer's house each job (the rancher now and then)
            // kitchens are often wired as one shared-neutral (multi-wire) circuit on a 2-pole breaker
            bool shared = sc == Scenario.SharedNeutral || (!IsRepair(sc) && rng.NextDouble() < 0.25);
            var job = new Job { Panel = ScrambledPanel(rng, plan, shared, sc == Scenario.SurgeProtector || sc == Scenario.GenInlet), Scenario = sc.ToString(), HouseId = plan.Id, Customer = plan.Customer };
            if (IsRepair(sc))
            {
                SetUpServiceCall(job, sc, rng, edition, plan);
                job.Title = "Service call: " + job.Title;
                ApplyEdition(job, edition);
                return job;
            }
            if (IsDevice(sc))
            {
                SetUpDeviceJob(job, sc, rng, edition, plan);
                job.Title = "Work order: " + job.Title;
                ApplyEdition(job, edition);
                return job;
            }
            if (IsRough(sc))
            {
                SetUpRoughJob(job, sc, edition);
                job.Title = "Rough-in: " + job.Title;
                ApplyEdition(job, edition);
                return job;
            }
            var phases = new List<List<Load>>();
            void Day(params (string name, int watts)[] loads)
            {
                var acc = new List<Load>();
                foreach (var (name, watts) in loads) { acc.Add(new Load { Name = name, Watts = watts }); phases.Add(acc.ToList()); }
            }
            // one load at a time: each replaces the last (a motor running, then starting, then a defrost cycle)
            void Each(params (string name, int watts)[] loads)
            {
                foreach (var (name, watts) in loads) phases.Add(new List<Load> { new Load { Name = name, Watts = watts } });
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
                case Scenario.WaterHeater:
                    job.Title = "Electric water heater circuit"; job.Room = "Garage"; job.Device = "water heater";
                    job.Kind = CircuitKind.WaterHeater; job.ContinuousLoad = true; job.Fee = 425;
                    job.ApplianceMaxBreaker = 30;
                    job.RatingNote = "The water heater's nameplate: 4,500 W at 240 V (18.8 A). 422.11(E) caps the breaker at 150% of that, rounded up to the next size: 30 A";
                    job.WorkOrder = "The owner is switching from gas to a 50-gallon electric water heater in the garage. Run its 240 V circuit to the disconnect on the wall beside it. It has two 4,500 W elements, and only one heats at a time.";
                    // the thermostats never run both elements together, so the phases replace each other
                    phases.Add(new List<Load> { new Load { Name = "Lower element", Watts = 4500 } });
                    phases.Add(new List<Load> { new Load { Name = "Upper element", Watts = 4500 } });
                    Table("vl20-2 vl25-2 vl30-2 vl40-2 vl30-2gfci vl20", "nm12-2 nm10-2 nm10-3", "vl30-2", "nm10-2");
                    break;
                case Scenario.GasTankless:
                {
                    bool util = HasUtility(plan) && rng.NextDouble() < 0.5;
                    job.Location = util ? "Utility room" : "Garage";
                    job.Title = "Gas tankless water heater receptacle"; job.Room = job.Location; job.Device = "gas tankless water heater";
                    job.RoomRequiresGfci = true; job.ApplianceMaxBreaker = 15; job.Fee = 285;   // GFCI on every tankless job (the person's rule)
                    job.RatingNote = "The tankless heater's installation manual: 120 V on a dedicated 15 A circuit";
                    job.WorkOrder = util
                        ? $"The plumber is hanging a new gas tankless water heater on the utility room wall, where {plan.Customer}' old tank was. It plugs in: run a dedicated 15 A, 120 V circuit to a single receptacle beside it. It draws little (controls, the blower, the igniter), plus its freeze-protection heaters in winter. Tankless heaters get GFCI protection."
                        : "The plumber is hanging a new gas tankless water heater on the garage wall beside the old tank. It plugs in: run a dedicated 15 A, 120 V circuit to a single receptacle under it. It draws little (controls, the blower, the igniter), plus its freeze-protection heaters in winter. Tankless heaters get GFCI protection.";
                    Day(("Controls and blower", 80), ("Igniter and blower at full fire", 150), ("Freeze-protection heaters", 120));
                    Table("vl15 vl20 vl15gfci vl20gfci vl15afci vl15df", "nm14-2 nm12-2", "vl15gfci", "nm14-2");
                    break;
                }
                case Scenario.ElectricTankless:
                {
                    bool util = HasUtility(plan) && rng.NextDouble() < 0.5;
                    job.Location = util ? "Utility room" : "Garage";
                    bool big = rng.NextDouble() < 0.5;
                    int kw = big ? 13 : 11, brk = big ? 60 : 50;
                    double amps = kw * 1000.0 / 240;
                    job.Title = "Electric tankless water heater circuit"; job.Room = job.Location; job.Device = "tankless water heater";
                    job.Kind = CircuitKind.WaterHeater; job.ContinuousLoad = false; job.Fee = 575; job.RoomRequiresGfci = true;
                    job.MinBreakerAmps = brk; job.ApplianceMaxBreaker = brk;
                    job.RatingNote = $"The tankless heater's nameplate and manual: {kw} kW at 240 V ({amps:0.#} A), one {brk} A 2-pole breaker, 6 AWG copper";
                    job.WorkOrder = $"The owner wants endless hot water: a {kw} kW electric tankless water heater goes on the {(util ? "utility room" : "garage")} wall where the tank was. Its manual calls for one {brk} A 2-pole breaker and 6 AWG copper. Run its 240 V circuit to the disconnect beside it, GFCI protected like every tankless heater. (It isn't a storage heater, so 422.13's 125% doesn't apply: size it by the manual.)";
                    phases.Add(new List<Load> { new Load { Name = "Elements at a trickle (one faucet)", Watts = kw * 400 } });
                    phases.Add(new List<Load> { new Load { Name = "Elements at full fire (shower and the sink)", Watts = kw * 1000 } });
                    Table("vl40-2 vl50-2 vl60-2 vl30-2 vl50-2gfci vl60-2gfci", "nm10-2 nm6-2 mc6-2", $"vl{brk}-2gfci", "nm6-2");
                    break;
                }
                case Scenario.AirConditioner:
                {
                    // 1.5 to 5 ton condensers: nameplate MCA, MAX FUSE/BREAKER, the smallest NM that carries the MCA
                    var plates = new[] { (1.5, 12.4, 20, "nm14-2"), (2.0, 15.2, 25, "nm12-2"), (2.5, 18.6, 30, "nm12-2"), (3.0, 21.6, 35, "nm10-2"),
                                         (3.5, 24.1, 40, "nm10-2"), (4.0, 26.3, 45, "nm10-2"), (5.0, 32.0, 50, "nm8-2") };
                    // v1.7: about 3 in 10 are a ductless mini-split heat pump's outdoor unit instead (9,000 to 24,000 BTU)
                    var minis = new[] { (0.75, 10.0, 15, "nm14-2"), (1.0, 13.0, 20, "nm14-2"), (1.5, 16.0, 25, "nm12-2"), (2.0, 19.0, 30, "nm12-2") };
                    bool mini = rng.NextDouble() < 0.3;
                    var (tons, mca, mocp, wire) = mini ? minis[rng.Next(minis.Length)] : plates[rng.Next(plates.Length)];
                    job.Location = "Outside";
                    job.Title = mini ? $"{tons * 12000:#,0} BTU mini-split heat pump circuit" : $"{tons:0.#} ton A/C condenser circuit"; job.Room = "Outside"; job.Device = "A/C condenser";
                    job.Kind = CircuitKind.AirConditioner; job.RoomRequiresGfci = true; job.Fee = 450 + (int)(tons * 40);
                    job.Mca = mca; job.Mocp = mocp;
                    job.AcFused = rng.NextDouble() < 0.6;
                    job.AcDiscAmps = mocp <= 30 ? 30 : 60;
                    job.RatingNote = $"The condenser's nameplate: MCA {mca:0.0} A, MAX FUSE/BREAKER {mocp} A";
                    job.WorkOrder = (mini ? $"Ductless mini-split: the HVAC crew mounted a {tons * 12000:#,0} BTU heat pump's outdoor unit on its pad outside the garage, with its line set running to a wall head inside." : $"New central air: the HVAC crew set a {tons:0.#} ton condenser on its pad outside the garage.") + $" Its nameplate reads MIN CIRCUIT AMPS {mca:0.0}, MAX FUSE/BREAKER {mocp} A. Run its 240 V circuit to the "
                        + (job.AcFused
                            ? $"{job.AcDiscAmps} A fusible disconnect they hung on the wall beside it, and fuse it: two Ampguard fuses from your van, at or under MAX FUSE and not under MCA ({(job.AcDiscAmps <= 30 ? "30" : "60")} A class)."
                            : "non-fused disconnect they hung on the wall beside it.");
                    phases.Add(new List<Load> { new Load { Name = "Compressor and fan on a hot afternoon", Watts = (int)System.Math.Round(mca * 0.8 * 240) } });
                    Table($"vl{mocp}-2gfci vl{mocp}-2 vl20-2 vl30-2gfci vl40-2gfci vl50-2gfci", "nm14-2 nm12-2 nm10-2 nm8-2", $"vl{mocp}-2gfci", wire);
                    break;
                }
                // ---- v1.7: everyday dedicated circuits ----
                case Scenario.SumpPump:
                    job.Title = "Sump pump circuit"; job.Room = "Basement"; job.Device = "sump pump";
                    job.RoomRequiresGfci = true; job.Fee = 325;
                    job.RatingNote = "The sump pump's tag: 1/2 HP, 9.8 A at 115 V, plug-in";
                    job.WorkOrder = $"{plan.Customer}' basement took on water in the last storm. They want the 1/2 HP sump pump on its own circuit, so a tripped breaker somewhere else can't stop it. Run a dedicated 120 V circuit to a single receptacle by the pit. (Unfinished basement receptacles get GFCI protection, and the old sump pump exception is long gone.)";
                    Each(("Sump pump running", 1100), ("Sump pump starting", 1700));
                    Table("vl15 vl20 vl15gfci vl20gfci vl15afci vl20afci", "nm14-2 nm12-2", "vl15gfci", "nm14-2");
                    break;
                case Scenario.Refrigerator:
                    job.Title = "Refrigerator circuit"; job.Room = "Kitchen"; job.Device = "refrigerator";
                    job.RoomRequiresAfci = true; job.RoomRequiresGfci = true; job.Fee = 325;
                    job.RatingNote = "The refrigerator's manual: a dedicated 15 or 20 A, 120 V circuit";
                    job.WorkOrder = "The owner's new French-door refrigerator keeps dimming the kitchen lights when its compressor starts. Give it its own 120 V circuit and receptacle behind it. Every kitchen receptacle gets GFCI protection now, not just the countertops, and kitchen circuits need AFCI.";
                    Each(("Compressor running", 180), ("Compressor starting", 900), ("Defrost heater", 450));
                    Table("vl15 vl20 vl15df vl20df vl15afci vl15gfci", "nm14-2 nm12-2", "vl15df", "nm14-2");
                    break;
                case Scenario.Microwave:
                    job.Title = "Over-the-range microwave circuit"; job.Room = "Kitchen"; job.Device = "microwave";
                    job.RoomRequiresAfci = true; job.RoomRequiresGfci = true; job.MinBreakerAmps = 20; job.Fee = 375;
                    job.RatingNote = "The microwave's installation instructions: a dedicated 20 A, 120 V circuit";
                    job.WorkOrder = "The owner is swapping the range hood for an over-the-range microwave. Its instructions call for its own 20 A circuit, to a receptacle in the cabinet above. It's a kitchen receptacle: GFCI and AFCI both.";
                    Each(("Microwave on high", 1500), ("Microwave and vent fan", 1650));
                    Table("vl15 vl20 vl15df vl20df vl20gfci vl20afci", "nm14-2 nm12-2", "vl20df", "nm12-2");
                    break;
                case Scenario.GarageOpener:
                    job.Title = "Garage door opener receptacle"; job.Room = "Garage"; job.Device = "door opener";
                    job.RoomRequiresGfci = true; job.Fee = 250;
                    job.RatingNote = "The opener's manual: a 120 V receptacle within reach of its 3 ft cord";
                    job.WorkOrder = "New garage door opener: the installer needs a ceiling receptacle where its motor hangs. Run a circuit to it. Garage receptacles get GFCI protection, even up on the ceiling.";
                    Each(("Opener motor", 550), ("Opener motor and light", 650));
                    Table("vl15 vl20 vl15gfci vl20gfci vl15afci vl15df", "nm14-2 nm12-2", "vl15gfci", "nm14-2");
                    break;
                case Scenario.FloorHeat:
                {
                    int w = rng.NextDouble() < 0.5 ? 960 : 1200;
                    job.Title = "Heated bathroom floor circuit"; job.Room = "Bathroom"; job.Device = "floor heat thermostat";
                    job.RoomRequiresGfci = true; job.ContinuousLoad = true; job.Fee = 350;
                    job.RatingNote = $"The heating mat's tag: {w:#,0} W at 120 V ({w / 120.0:0.0} A), a continuous load";
                    job.WorkOrder = $"The tile crew laid an electric heating mat under {plan.Customer}' new bathroom floor: {w:#,0} W at 120 V. Run its circuit to the thermostat box. Floor heat runs for hours, so it counts as a continuous load (125%), and heating under a bathroom floor gets ground-fault protection.";
                    Day(("Floor heat warming up", w));
                    Table("vl15 vl20 vl15gfci vl20gfci vl15afci vl15df", "nm14-2 nm12-2", "vl15gfci", "nm14-2");
                    break;
                }
                case Scenario.WellPump:
                {
                    job.Location = HasUtility(plan) && rng.NextDouble() < 0.5 ? "Utility room" : "Garage";
                    job.Title = "Well pump circuit"; job.Room = job.Location; job.Device = "well pump";
                    job.Kind = CircuitKind.Motor240; job.ApplianceMaxBreaker = 20; job.Fee = 425;
                    job.RatingNote = "The pump's nameplate: 1 HP, 230 V, 8.0 A full load. 430.52 lets an inverse-time breaker go to 250% of that (20 A)";
                    job.WorkOrder = $"{plan.Customer} are on a private well. The new 1 HP submersible pump's control box and pressure switch are on the {job.Location.ToLower()} wall by the pressure tank. Run its 240 V circuit there: two hots and a ground, no neutral.";
                    phases.Add(new List<Load> { new Load { Name = "Pump starting", Watts = 4000 } });
                    phases.Add(new List<Load> { new Load { Name = "Pump running", Watts = 1850 } });
                    Table("vl15-2 vl20-2 vl30-2 vl20 vl20-2gfci vl40-2", "nm14-2 nm12-2 nm10-2", "vl20-2", "nm12-2");
                    break;
                }
                case Scenario.PoolPump:
                    job.Title = "Pool pump circuit"; job.Room = "Outside"; job.Device = "pool pump";
                    job.Kind = CircuitKind.Motor240; job.RoomRequiresGfci = true; job.ApplianceMaxBreaker = 25; job.Fee = 475;
                    job.RatingNote = "The pump's nameplate: 1.5 HP, 230 V, 10 A full load (250% is 25 A)";
                    job.WorkOrder = $"{plan.Customer} are putting in an above-ground pool. Run the 1.5 HP pump's 240 V circuit to its switch box on the post by the filter. Pool pump motors get GFCI protection.";
                    phases.Add(new List<Load> { new Load { Name = "Pump starting", Watts = 5000 } });
                    phases.Add(new List<Load> { new Load { Name = "Pump running", Watts = 2300 } });
                    Table("vl15-2 vl20-2 vl20-2gfci vl25-2gfci vl30-2 vl20gfci", "nm14-2 nm12-2 nm10-2", "vl20-2gfci", "nm12-2");
                    break;
                case Scenario.AirHandler:
                {
                    // heat strip air handlers: MCA = 125% of (strips + blower), MAX = the next breaker size up
                    var units = new[] { (5, 30.4, 35, "nm8-2"), (8, 46.0, 50, "nm6-2"), (10, 56.5, 60, "mc6-2") };
                    var (kw, mca, mocp, wire) = units[rng.Next(units.Length)];
                    var spots = new List<string> { "Attic", "Crawl space" };
                    if (HasUtility(plan)) spots.Add("Utility room");
                    job.Location = spots[rng.Next(spots.Count)];
                    string where = job.Location == "Attic" ? "up in the attic" : job.Location == "Crawl space" ? "down in the crawl space" : "in the utility room closet";
                    job.Title = $"Air handler heat strip feed ({kw} kW)"; job.Room = job.Location; job.Device = "air handler";
                    job.Kind = CircuitKind.AirHandler; job.Fee = 425 + kw * 25;
                    job.Mca = mca; job.Mocp = mocp;
                    job.RatingNote = $"The air handler's nameplate (with its {kw} kW heat kit): MCA {mca:0.0} A, MAX FUSE/BREAKER {mocp} A";
                    job.WorkOrder = $"The HVAC crew swapped {plan.Customer}' old furnace for a heat pump air handler {where}, with a {kw} kW electric heat strip kit for backup heat. Its nameplate reads MIN CIRCUIT AMPS {mca:0.0}, MAX FUSE/BREAKER {mocp} A. Run its 240 V circuit to the disconnect beside it. (The heat runs for hours on a cold night: size the wire for the MCA, not the breaker.)";
                    phases.Add(new List<Load> { new Load { Name = "Blower", Watts = 840 } });
                    phases.Add(new List<Load> { new Load { Name = "Blower", Watts = 840 }, new Load { Name = $"{kw} kW heat strips on a cold night", Watts = kw * 1000 } });
                    Table($"vl{mocp}-2 vl30-2 vl40-2 vl50-2 vl60-2 vl{mocp}-2gfci", "nm10-2 nm8-2 nm6-2 mc6-2", $"vl{mocp}-2", wire);
                    break;
                }
                case Scenario.Dryer:
                    job.Title = "Electric dryer circuit"; job.Room = "Laundry room"; job.Device = "dryer";
                    job.Kind = CircuitKind.Dryer; job.RoomRequiresGfci = true; job.MinBreakerAmps = 30; job.ApplianceMaxBreaker = 30; job.Fee = 450;
                    job.RatingNote = "The dryer's 30 A receptacle (NEMA 14-30) and nameplate";
                    job.WorkOrder = "The laundry is moving to a new spot: run a new circuit for the electric dryer's 4-wire 30 A receptacle. The dryer's 5,000 W heater runs on 240 V; its drum motor and controls run on 120 V.";
                    phases.Add(new List<Load> { new Load { Name = "Drum motor", Watts = 400, Is120 = true } });
                    phases.Add(new List<Load> { new Load { Name = "Drum motor", Watts = 400, Is120 = true }, new Load { Name = "Heater", Watts = 5000 } });
                    Table("vl30-2 vl30-2gfci vl40-2gfci vl20-2 vl20gfci vl40-2", "nm10-2 nm10-3 nm12-3", "vl30-2gfci", "nm10-3");
                    break;
                case Scenario.Range:
                {
                    job.Title = "Electric range circuit"; job.Room = "Kitchen"; job.Device = "range";
                    job.Kind = CircuitKind.Range; job.RoomRequiresGfci = true; job.MinBreakerAmps = 40; job.ApplianceMaxBreaker = 50; job.Fee = 525;
                    job.RatingNote = "The range's 50 A receptacle (NEMA 14-50) and its nameplate (40 A minimum circuit)";
                    job.WorkOrder = "Kitchen remodel: the new electric range needs a 4-wire 50 A receptacle. Its nameplate asks for a 40 or 50 A circuit. The oven and burners run on 240 V; the clock, oven light and controls on 120 V.";
                    var acc = new List<Load> { new Load { Name = "Clock and oven light", Watts = 100, Is120 = true } };
                    phases.Add(acc.ToList());
                    foreach (var (name, watts) in new[] { ("Oven", 3000), ("Front burner", 2000), ("Back burner", 2000) })
                    { acc.Add(new Load { Name = name, Watts = watts }); phases.Add(acc.ToList()); }
                    Table("vl40-2 vl40-2gfci vl50-2gfci vl30-2gfci vl50-2 vl60-2", "nm10-3 nm8-3 nm6-3", "vl40-2gfci", "nm8-3");
                    break;
                }
                case Scenario.GenInlet:
                {
                    int kw = rng.Next(2) == 0 ? 7 : 9;
                    job.Title = "Portable generator inlet and interlock"; job.Room = "Garage"; job.Device = "generator inlet";
                    job.Kind = CircuitKind.GenInlet; job.MinBreakerAmps = 30; job.ApplianceMaxBreaker = 30; job.Fee = 695;
                    job.RatingNote = "The power inlet's rating (30 A, 125/250 V, L14-30) and the generator's 30 A twist-lock outlet";
                    job.WorkOrder = $"{plan.Customer} bought a {kw},500 W portable generator after the last ice storm. Mount a 30 A power inlet box outside and run its circuit to the panel: two hots, a neutral and a ground. The generator backfeeds the panel through a 2-pole 30 A breaker, so the interlock kit for this panel goes on the dead front: its slide plate lets the main or the generator breaker be ON, never both (702.5). The kit only covers the spaces right beside the main, and its retainer holds the backfed breaker in (408.36(D)). When you're done, test it on the generator: main OFF, generator breaker ON.";
                    phases.Add(new List<Load> { new Load { Name = "Furnace, fridge and well pump on the generator", Watts = 3600 }, new Load { Name = "Lights and receptacles", Watts = 1200, Is120 = true } });
                    Table("vl30-2 vl20-2 vl40-2 vl30-2gfci vl30 vl50-2", "nm10-3 nm10-2 nm12-3", "vl30-2", "nm10-3");
                    break;
                }
                case Scenario.SurgeProtector:
                    job.Title = "Whole-home surge protector"; job.Room = "Garage"; job.Device = "surge protector";
                    job.Kind = CircuitKind.Surge; job.ApplianceMaxBreaker = 20; job.Fee = 395;
                    job.RatingNote = "The surge protector's instructions: a 2-pole 15 or 20 A standard breaker, in the spaces nearest the main";
                    job.WorkOrder = $"Lightning took out {plan.Customer}' TV and furnace board last summer. Wire in a whole-home surge protector (Type 2) at the panel: it's already mounted on a knockout beside the can, its 12 AWG leads pushed in. Its instructions call for a 2-pole 15 or 20 A breaker in the spaces closest to the main, with the leads kept short and straight. Black and red to the breaker, white to the neutral bar, green to the ground bar. Since the 2020 code a new or replaced dwelling service needs one (230.67).";
                    phases.Add(new List<Load> { new Load { Name = "Surge protector watching both legs", Watts = 4 }, new Load { Name = "Status lights", Watts = 2, Is120 = true } });
                    Table("vl15-2 vl20-2 vl30-2 vl20 vl20-2gfci vl50-2", "spd-leads", "vl20-2", "spd-leads");
                    break;
                case Scenario.Dishwasher:
                    job.Title = "Dishwasher circuit"; job.Room = "Kitchen"; job.Device = "dishwasher";
                    job.RoomRequiresAfci = true; job.RoomRequiresGfci = true; job.ApplianceMaxBreaker = 20; job.Fee = 375;
                    job.RatingNote = "The dishwasher's nameplate (15 or 20 A circuit)";
                    job.WorkOrder = "The owner is adding a dishwasher where there wasn't one. Run its own 120 V circuit. The pump draws 250 W and the drying heater 1,200 W.";
                    Day(("Wash pump", 250), ("Drying heater", 1200));
                    Table("vl15 vl20 vl15df vl20df vl15afci vl15gfci", "nm14-2 nm12-2", "vl15df", "nm14-2");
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
            var (lo, hi) = RunLength(sc);
            job.RunMeters = System.Math.Round(lo + rng.NextDouble() * (hi - lo), 1);
            job.ChangeCable(Catalog.Cable(job.TableCables[0]));
            if (job.Cable.Def.Leads)
            {
                // the protector's leads come in through its own nipple and locknut: nothing to pull, no connector to add
                job.TableCables.Clear();
                job.Cable.ConnectorInstalled = true; job.Cable.ConnectorKind = CableKind.NM; job.Cable.ConnectorLarge = false;
            }
            ApplyEdition(job, edition);
            return job;
        }

        static bool HasUtility(HousePlan plan) => plan.Rooms.Any(r => r.Use == RoomUse.Utility);

        /// <summary>How far the new circuit runs from the panel, in meters (one way, up and over included).</summary>
        static (double lo, double hi) RunLength(Scenario sc) => sc switch
        {
            Scenario.Bedroom => (12, 22),
            Scenario.FamilyRoom => (10, 18),
            Scenario.Kitchen => (10, 16),
            Scenario.Bathroom => (12, 20),
            Scenario.Laundry => (6, 12),
            Scenario.Basement => (8, 14),
            Scenario.Baseboard => (12, 20),
            Scenario.Garage => (4, 8),
            Scenario.EvCharger => (4, 9),
            Scenario.WaterHeater => (3, 5),
            Scenario.GasTankless => (3, 6),
            Scenario.ElectricTankless => (3, 5),
            Scenario.AirHandler => (10, 18),
            Scenario.AirConditioner => (6, 12),
            Scenario.Dryer => (6, 12),
            Scenario.Range => (10, 16),
            Scenario.Dishwasher => (10, 16),
            Scenario.SumpPump => (6, 14),
            Scenario.Refrigerator => (10, 16),
            Scenario.Microwave => (10, 16),
            Scenario.GarageOpener => (4, 9),
            Scenario.FloorHeat => (12, 20),
            Scenario.WellPump => (4, 12),
            Scenario.PoolPump => (14, 25),
            Scenario.SurgeProtector => (0.3, 0.5),
            Scenario.GenInlet => (4, 9),
            _ => (10, 15),
        };

        // ================= rough-in (v0.5) =================

        /// <summary>New work in the bonus room going up behind the garage: framing done, roof on, no drywall. Set the boxes,
        /// bore the studs, pull the cable, staple it and make up the boxes, then call for the rough inspection. Trim-out (the
        /// devices and the breaker) is a later visit, after the drywall.</summary>
        static void SetUpRoughJob(Job job, Scenario sc, CodeEdition edition)
        {
            bool rec = sc != Scenario.RoughFan, fan = sc != Scenario.RoughReceptacles;
            job.Rough = RoughSites.BonusRoom(rec, fan);
            job.Kind = CircuitKind.Branch120;
            job.Device = "";
            job.CableRun = false;
            job.ChangeCable(Catalog.Cable("nm14-2"));
            job.Room = "Bonus room";
            job.RoomRequiresAfci = true;
            job.Panel.BondingScrewInstalled = edition == CodeEdition.NEC2023;
            string finish = " Drywall will be 1/2 in on the walls and 5/8 in on the ceiling.";
            switch (sc)
            {
                case Scenario.RoughReceptacles:
                    job.Title = "bonus room receptacles";
                    job.WorkOrder = "The owners are adding a bonus room onto the back of the garage. Framing's done and the roof's on. Rough in the room's receptacles: six boxes where the builder marked the studs, all on one new 20 A circuit (12/2), daisy-chained box to box with one home run to the panel. Leave the home run coiled in the panel for trim-out." + finish;
                    job.Fee = 520;
                    break;
                case Scenario.RoughFan:
                    job.Title = "bonus room ceiling fan on two switches";
                    job.WorkOrder = "The owners are adding a bonus room onto the back of the garage. Framing's done and the roof's on. Rough in a ceiling fan with a light kit in the middle of the room, on two switches by the door (one for the fan, one for the light), on a new 15 A lighting circuit: a 14/2 home run into the switch box, and 14/3 from the switches up to the fan box. The fan weighs 32 lb." + finish;
                    job.Fee = 380;
                    break;
                default:
                    job.Title = "the whole bonus room";
                    job.WorkOrder = "The owners are adding a bonus room onto the back of the garage. Framing's done and the roof's on. Rough in the whole room: six receptacles on a new 20 A circuit (12/2, daisy-chained, one home run), and a ceiling fan with a light kit on two switches by the door on a new 15 A lighting circuit (14/2 home run into the switch box, 14/3 up to the fan box). The fan weighs 32 lb." + finish;
                    job.Fee = 860;
                    break;
            }
        }

        // ================= device work (v0.4) =================

        static bool LivingArea(RoomUse u) => u == RoomUse.Bedroom || u == RoomUse.Living || u == RoomUse.Family || u == RoomUse.Office || u == RoomUse.Dining;

        /// <summary>A device work order: a box out in the house with an old device in it, and what the owner wants instead.
        /// The materials (device, plate, lever connectors) come off your truck.</summary>
        static void SetUpDeviceJob(Job job, Scenario sc, Random rng, CodeEdition edition, HousePlan plan)
        {
            var p = job.Panel;
            job.Kind = CircuitKind.Branch120;
            job.Device = "";
            job.CableRun = false;
            job.ChangeCable(Catalog.Cable("nm14-2"));
            p.BondingScrewInstalled = edition == CodeEdition.NEC2023;   // a lived-in house: bonded only where it's the service
            RoomUse UseOf(string room) => plan.Rooms.FirstOrDefault(r => r.Name == room)?.Use ?? RoomUse.Living;
            string The(string room) => "the " + (room.Contains("'") ? room : room.ToLowerInvariant());
            HouseCircuit Pick(Func<HouseCircuit, bool> ok)
            {
                var list = p.Circuits.Where(ok).ToList();
                return list.Count == 0 ? null : list[rng.Next(list.Count)];
            }
            switch (sc)
            {
                case Scenario.ReceptacleSwap:
                {
                    var c = Pick(x => x.Use == CircuitUse.General && !x.Gfci && x.Rooms.Any(r => LivingArea(UseOf(r))))
                        ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0);
                    string room = c.Rooms.Where(r => LivingArea(UseOf(r))).DefaultIfEmpty(c.Rooms[0]).OrderBy(_ => rng.Next()).First();
                    bool mid = rng.NextDouble() < 0.55;
                    // about half these houses had their bedroom and living area breakers swapped for AFCIs at some point
                    if (rng.NextDouble() < 0.5) c.Slot.Breaker = Catalog.Breaker(c.Slot.Breaker.Amps >= 20 ? "vl20afci" : "vl15afci");
                    BoxSetups.Receptacle(job, rng, p.Circuits.IndexOf(c), room, mid, c.Awg, OldReceptacle(plan, room));
                    if (!c.Loads.Any()) c.Loads.Add(new CircuitLoad { Name = "lamps", Watts = 60 });
                    string what = UseOf(room) switch { RoomUse.Bedroom => "by the bed", RoomUse.Office => "under the desk", RoomUse.Dining => "by the buffet", _ => "behind the couch" };
                    job.Title = "Replace a worn receptacle in " + The(room);
                    job.Room = room;
                    job.WorkOrder = $"The receptacle {what} in {The(room)} is worn out: plugs fall right out of it, and the face is cracked. Replace it." +
                        (mid ? " The outlets past it on the same circuit have to keep working." : "");
                    job.Fee = 145;
                    break;
                }
                case Scenario.GfciSwap:
                {
                    bool laundry = rng.NextDouble() < 0.4 && p.Circuits.Any(x => x.Gfci && x.Rooms.Any(r => UseOf(r) == RoomUse.Laundry));
                    var c = laundry ? Pick(x => x.Gfci && x.Rooms.Any(r => UseOf(r) == RoomUse.Laundry))
                                    : Pick(x => x.Use == CircuitUse.General && x.Rooms.Any(r => UseOf(r) == RoomUse.Bath));
                    string room = c.Rooms.First(r => UseOf(r) == (laundry ? RoomUse.Laundry : RoomUse.Bath));
                    bool worn = rng.NextDouble() < 0.5;
                    // the box is the GFCI: there's no other one upstream (an old house, or the worn one you're replacing)
                    c.Gfci = false; c.GfciTripped = false;
                    BoxSetups.GfciHead(job, rng, p.Circuits.IndexOf(c), room, c.Awg, worn, laundry);
                    if (laundry && !c.Loads.Any()) c.Loads.Add(new CircuitLoad { Name = "washer", Watts = 500 });
                    job.Title = (worn ? "Replace the GFCI in " : "GFCI protection for ") + The(room);
                    job.Room = room;
                    job.WorkOrder = (worn
                            ? $"The GFCI receptacle in {The(room)} doesn't trip anymore when the owner presses TEST. Replace it with a new one."
                            : $"{The(room).Substring(0, 1).ToUpperInvariant() + The(room).Substring(1)} has no GFCI protection. Replace the receptacle with a GFCI.")
                        + (laundry ? " It's the first receptacle on the laundry circuit: the new GFCI has to protect the others in the room too." : "");
                    job.Fee = laundry ? 210 : 185;
                    break;
                }
                case Scenario.DimmerSwap:
                {
                    var rooms = plan.Rooms.Where(r => r.Use == RoomUse.Bedroom || r.Use == RoomUse.Office || r.Use == RoomUse.Dining).Select(r => r.Name).ToArray();
                    var c = Pick(x => x.LightRooms.Any(r => rooms.Contains(r))) ?? Pick(x => x.LightRooms.Count > 0);
                    string room = c.LightRooms.Where(r => rooms.Contains(r)).DefaultIfEmpty(c.LightRooms[0]).OrderBy(_ => rng.Next()).First();
                    BoxSetups.SwitchBox(job, rng, p.Circuits.IndexOf(c), room, c.Awg, 60);
                    job.Title = "Put a dimmer on the light in " + The(room);
                    job.Room = room;
                    job.WorkOrder = $"The owner wants to dim the LED ceiling light in {The(room)}. Replace its light switch with an LED dimmer. The light is about 60 W of LED.";
                    job.Fee = 165;
                    break;
                }
                case Scenario.AcDisconnect:
                {
                    var c = p.Circuits.FirstOrDefault(x => x.Use == CircuitUse.Fixed240 && x.Label.StartsWith("A/C")) ?? AddAcCircuit(p, rng);
                    var plates = new[] { (18.6, 30), (21.6, 35), (24.1, 40), (16.2, 30) };
                    var (mca, mocp) = plates[rng.Next(plates.Length)];
                    c.Loads.Clear();
                    c.Loads.Add(new CircuitLoad { Name = "compressor and condenser fan", A = "H", B = "H2", Watts = (int)Math.Round(mca * 0.8 * 240) });
                    OutdoorSetups.AcJBox(job, rng, p.Circuits.IndexOf(c), mca, mocp);
                    job.Title = "Fused disconnect for the A/C condenser";
                    job.Room = "Outside";
                    job.Device = "A/C condenser";
                    job.Mca = mca; job.Mocp = mocp;
                    job.WorkOrder = $"The disconnect beside the A/C condenser rusted through, and the HVAC tech spliced the unit to its circuit in a weatherproof junction box on the wall to keep it running. Put in a new outdoor (NEMA 3R) fusible disconnect there and fuse it per the condenser's nameplate: MIN CIRCUIT AMPS {mca:0.0}, MAX FUSE {mocp} A. The circuit from the panel on LINE, the liquidtight whip to the unit on LOAD. The condenser sits beside the house, off the driveway.";
                    job.Fee = 325;
                    return;
                }
                case Scenario.OutdoorReceptacle:
                {
                    var c = Pick(x => x.Use == CircuitUse.General && x.Label.StartsWith("Porch")) ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Contains("Garage"))
                        ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0);
                    c.Gfci = false; c.GfciTripped = false;
                    OutdoorSetups.OutdoorGfci(job, rng, p.Circuits.IndexOf(c), c.Awg);
                    if (!c.Loads.Any()) c.Loads.Add(new CircuitLoad { Name = "string lights", Watts = 120 });
                    job.Title = "Replace the outdoor receptacle";
                    job.Room = "Outside";
                    job.WorkOrder = "The receptacle on the outside of the garage, beside the big door, quit: its GFCI won't reset, and the flat cover's lid is cracked. It's out in the weather with no roof over it. Replace it with what code wants outdoors now and close it up properly.";
                    job.Fee = 195;
                    return;
                }
                case Scenario.Generator:
                {
                    bool big = rng.NextDouble() < 0.5;
                    double kw = big ? 14 : 10;
                    int amps = big ? 60 : 50, awg = big ? 4 : 6;
                    var c = AddGenCircuit(p, rng, amps, awg);
                    c.Loads.Add(new CircuitLoad { Name = "furnace blower", A = "H", B = "N", Watts = 600 });
                    c.Loads.Add(new CircuitLoad { Name = "refrigerator", A = "H2", B = "N", Watts = 700 });
                    c.Loads.Add(new CircuitLoad { Name = "well pump", A = "H", B = "H2", Watts = 1500 });
                    OutdoorSetups.GenJBox(job, rng, p.Circuits.IndexOf(c), kw, amps, awg);
                    job.Title = "Hook up a standby generator";
                    job.Room = "Outside";
                    job.Device = "standby generator";
                    job.WorkOrder = $"The customer's new {kw:0} kW standby generator is set on its pad by the garage's big door, and its {awg}/3 feeder is pulled to a weatherproof junction box on the garage wall and capped off. That box also splices the essential-loads panel (furnace, fridge, well pump, some lights and receptacles) straight through to its {amps} A 2-pole breaker in the main panel. Replace the junction box with a listed outdoor automatic transfer switch: the main panel's feed on UTILITY (N1, N2), the generator on GENERATOR (E1, E2), the essential-loads panel on LOAD (T1, T2), the three neutrals on its neutral bar and the grounds on its ground bar. The generator's own output breaker is {amps} A. Then test it: turn the transfer switch's breaker in the main panel OFF and make sure the generator starts and picks up the loads.";
                    job.Fee = 650;
                    return;
                }
                case Scenario.Subpanel:
                {
                    bool threeWire = rng.NextDouble() < 0.5;
                    var c = AddGenCircuit(p, rng, 60, 4);
                    c.Label = "Garage subpanel";
                    foreach (var sl in new[] { c.Slot, p.SlotBelow(c.Slot) }) if (sl != null) sl.ExistingLabel = "Garage subpanel";
                    Sub.OldSubpanel(job, rng, p.Circuits.IndexOf(c), 60, threeWire);
                    job.Title = "Replace the garage subpanel";
                    job.Room = "Garage";
                    job.Device = "subpanel";
                    int n = job.Box.Branches.Count();
                    job.WorkOrder = $"The subpanel on the garage's right wall is an obsolete Arcwell: its breakers are hard to find and one of them buzzes. Replace it with a new {Catalog.PanelBrand} main-lug load center and new {Catalog.PanelBrand} breakers, and move all {n} of its circuits over. It's fed from a 60 A 2-pole breaker in the main panel. " +
                        "In a subpanel the neutrals and the grounds stay apart: neutrals on the neutral bar, grounds on the ground bar, and no bonding screw. " +
                        (threeWire ? "Look at the feeder before you order: " : "") + "Fill out the circuit directory when you're done.";
                    job.Fee = 1100;
                    return;
                }
                case Scenario.Service:
                {
                    OutdoorSetups.ServiceSocket(job, rng);
                    job.Title = "Replace the meter socket";
                    job.Room = "Outside";
                    job.Device = "meter socket";
                    string feeds = edition == CodeEdition.NEC2026 ? "the outdoor service disconnect below it" : "the panel in the garage";
                    job.WorkOrder = "The customer's lights flicker and dim whenever the A/C kicks on. The power company pulled the meter, found a burned jaw in the old 100 A meter socket on the garage's driveway wall, and wants it replaced before they'll set the meter for good. " +
                        "Put up a new 200 A ringless meter socket. Kill it first: set your ladder against the wall under the weatherhead, climb up and cut the service drop loose from the SEU (both legs, then the neutral). " +
                        "Then take the cover off and pull the meter, take the old socket down, and put up the new one: the SEU from the weatherhead on the LINE lugs at the top, the SEU to " + feeds + " on the LOAD lugs at the bottom, both bare neutrals and the #4 grounding electrode conductor on the neutral block. " +
                        "Set the meter, close it up, and tap the drop back on with insulated multi-tap connectors (neutral first). " +
                        "(In real life the utility usually cuts and re-taps the drop, or pulls the meter for you: always call them first.)";
                    job.Fee = 900;
                    return;
                }
                case Scenario.SmokeAlarm:
                {
                    var hall = plan.Rooms.FirstOrDefault(r => r.Use == RoomUse.Hall)?.Name ?? plan.Rooms.First(r => r.Use == RoomUse.Bedroom).Name;
                    var c = Pick(x => x.Use == CircuitUse.General && (x.Rooms.Contains(hall) || x.LightRooms.Contains(hall)))
                        ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Any(r => UseOf(r) == RoomUse.Bedroom))
                        ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0);
                    int bedrooms = plan.Rooms.Count(r => r.Use == RoomUse.Bedroom);
                    int alarms = 1 + bedrooms + 1;   // one in each bedroom, this one outside them, one in the living area
                    bool co = rng.NextDouble() < 0.5;
                    BoxSetups.SmokeAlarmBox(job, rng, p.Circuits.IndexOf(c), hall, alarms, co);
                    job.Room = hall;
                    job.Title = co ? "Replace the hallway smoke alarm with a smoke + CO alarm" : "Replace the hallway smoke alarm";
                    job.WorkOrder = $"The hardwired smoke alarm on the {hall.ToLowerInvariant()} ceiling outside the bedrooms is from 2009, and it chirps. Smoke alarms are good for ten years. Swap it for a new hardwired alarm: they're interconnected, {alarms} in the house, so when one sounds they all do. The new alarm's harness won't plug into the old one, so the harness gets swapped too. Kill the circuit, twist the old alarm off its plate, and splice the new harness in: black to the blacks, white to the whites, red (the interconnect) to the reds. Then twist it on and press TEST: every alarm in the house should go off."
                        + (co ? $" {plan.Customer}' home inspector wrote up that there's no carbon monoxide alarm, and the house has an attached garage: this one has to be a combination smoke and CO alarm." : "");
                    job.Fee = co ? 185 : 165;
                    return;
                }
                case Scenario.CeilingFan:
                {
                    // a bedroom that has a plain light on the ceiling (the main bedroom already has a fan)
                    var room = plan.Rooms.Where(r => r.Use == RoomUse.Bedroom && !r.Name.StartsWith("Main")).Select(r => r.Name).OrderBy(_ => rng.Next()).FirstOrDefault()
                        ?? plan.Rooms.FirstOrDefault(r => r.Use == RoomUse.Office)?.Name ?? plan.Rooms.First(r => r.Use == RoomUse.Bedroom).Name;
                    var c = Pick(x => x.Use == CircuitUse.General && (x.LightRooms.Contains(room) || x.Rooms.Contains(room)))
                        ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0);
                    bool two = rng.NextDouble() < 0.5;
                    bool big = rng.NextDouble() < 0.5;
                    BoxSetups.FanBox(job, rng, p.Circuits.IndexOf(c), room, two, c.Awg);
                    job.Room = room;
                    job.Device = "ceiling fan";
                    string r0 = room.Contains("'") ? room : room.ToLowerInvariant();
                    job.Title = "Swap a ceiling light for a fan";
                    job.WorkOrder = $"{char.ToUpperInvariant(plan.Customer[0]) + plan.Customer.Substring(1)} want the flush light on the {r0} ceiling swapped for a {(big ? 52 : 44)} in ceiling fan with a light kit (the room is {(big ? "big enough for a 52" : "small: a 44 in fan")}). Bring the fan from your van. "
                        + (two ? "There are two switches by the door, and the second one doesn't do anything: the builder ran 14/3 up to the light and capped the red, for a fan someday. They want the fan on one switch and its light on the other. "
                               : "There's one switch by the door: the fan and its light can both run off it (the fan's pull chains pick). ")
                        + "Kill the light's circuit, take the old fixture down and look at the box it hung from: a fan weighs a lot more than a light and wobbles while it runs. The fan's leads are black (the motor), blue (the light kit), white and green. When it's up, turn the power on and try it.";
                    job.Fee = two ? 210 : 185;
                    return;
                }
                case Scenario.Doorbell:
                {
                    var c = Pick(x => x.Use == CircuitUse.General && x.Rooms.Contains("Garage")) ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0);
                    bool video = rng.NextDouble() < 0.5;
                    BoxSetups.DoorbellJBox(job, rng, p.Circuits.IndexOf(c), c.Awg, video);
                    job.Room = "Garage";
                    if (video)
                    {
                        job.Title = "Power a video doorbell";
                        job.WorkOrder = "The customer put in a video doorbell at the front door themselves. It keeps rebooting and the chime only rings now and then. The doorbell transformer is on a junction box on the garage's back wall, right of the panel: it's the old 16 V 10 VA kind. The doorbell's box says 16 V, 30 VA. Make it work.";
                        job.Fee = 165;
                    }
                    else
                    {
                        job.Title = "Fix the doorbell";
                        job.WorkOrder = "The doorbell stopped working: nothing happens when you push the button, and the chime in the hallway is silent. The button was replaced last year. The transformer is on a junction box on the garage's back wall, right of the panel. Find out why and fix it.";
                        job.Fee = 145;
                    }
                    return;
                }
                default: // WhDisconnect
                {
                    WaterHeaterDisconnect();
                    return;
                }
            }
            // what the customer wants it to look like: a color (plate to match), and for a plain receptacle, the style
            {
                double x = rng.NextDouble();
                string col = x < 0.45 ? "" : x < 0.75 ? "iv" : x < 0.83 ? "la" : x < 0.92 ? "bk" : "gy";
                job.Box.WantColor = col;
                string cn = Devices.ColorName(col);
                string thing = sc == Scenario.DimmerSwap ? "dimmer" : sc == Scenario.GfciSwap ? "GFCI" : "receptacle";
                job.WorkOrder += col == "" ? $" The customer wants a white {thing} and a white plate."
                    : $" The customer wants {(col == "iv" ? "an" : "a")} {cn} {thing} with a {cn} plate to match{(col == "iv" ? " the rest of the house" : "")}.";
                if (sc == Scenario.ReceptacleSwap)
                {
                    double y = rng.NextDouble();
                    if (y < 0.3) { job.Box.WantDecora = true; job.WorkOrder += " They'd like a decorator (rectangular face) receptacle this time."; }
                    else if (y < 0.5) { job.Box.WantDecora = false; job.WorkOrder += " They want a standard duplex receptacle like the others."; }
                    else job.WorkOrder += " Duplex or decorator is up to you.";
                }
            }
            return;

            void WaterHeaterDisconnect()
            {
                {
                    var c = p.Circuits.FirstOrDefault(x => x.Use == CircuitUse.Fixed240 && x.Label == "Water heater") ?? AddWaterHeaterCircuit(p, rng);
                    c.Loads.Clear();
                    c.Loads.Add(new CircuitLoad { Name = "water heater element", A = "H", B = "H2", Watts = 4500 });
                    BoxSetups.WaterHeaterJBox(job, rng, p.Circuits.IndexOf(c));
                    job.Title = "30 A disconnect for the water heater";
                    job.Room = "Garage";
                    job.Device = "water heater";
                    job.WorkOrder = "The garage water heater is hardwired from a junction box on the wall beside it. The plumber replacing the tank next week wants a disconnect right there, so they can lock it off themselves. Replace the junction box with a 30 A non-fused disconnect: the circuit from the panel on LINE, the whip to the tank on LOAD. (The breaker in the panel is within sight, so the code doesn't require this one: the owner does.)";
                    job.Fee = 295;
                }
            }
        }

        /// <summary>The worn-out receptacle you find in a room: the old non-TR kind, in the room's style.</summary>
        static string OldReceptacle(HousePlan plan, string room) => plan.Rooms.FirstOrDefault(r => r.Name == room)?.Decora == true ? "rec15d" : "rec15";

        /// <summary>Puts a 30 A 2-pole A/C circuit in the panel (10 AWG), in the first two free spaces in a column.</summary>
        /// <summary>A 2-pole breaker with a neutral for a generator transfer switch's utility side (it feeds the essential-loads panel).</summary>
        static HouseCircuit AddGenCircuit(Panel p, Random rng, int amps, int awg)
        {
            var c = AddWaterHeaterCircuit(p, rng);
            var top = c.Slot; var below = p.SlotBelow(top);
            Panel.Pair(top, below, Catalog.Breaker(amps >= 60 ? "vl60-2" : "vl50-2"));
            foreach (var s in new[] { top, below }) { s.Preexisting = true; s.ExistingLabel = "Transfer switch"; s.Lug.PreexistingConductors = 1; s.Lug.Torqued = true; }
            c.Label = "Transfer switch"; c.Use = CircuitUse.Range; c.Awg = awg; c.Meters = 5 + rng.Next(5);
            var n = p.NeutralBar.FirstOrDefault(t => t.PreexistingConductors == 0) ?? p.NeutralBar.Last();
            n.PreexistingConductors++;
            c.Neutral = n;
            return c;
        }

        static HouseCircuit AddAcCircuit(Panel p, Random rng)
        {
            var c = AddWaterHeaterCircuit(p, rng);
            c.Label = "A/C condenser";
            foreach (var s in new[] { c.Slot, p.SlotBelow(c.Slot) }) if (s != null) s.ExistingLabel = "A/C condenser";
            c.Meters = 12 + rng.Next(8);
            return c;
        }

        /// <summary>Puts a 30 A 2-pole water heater circuit in the panel, in the first two free spaces in a column.</summary>
        static HouseCircuit AddWaterHeaterCircuit(Panel p, Random rng)
        {
            var def = Catalog.Breaker("vl30-2");
            var top = p.Slots.First(s => s.Breaker == null && !s.Preexisting && p.SlotBelow(s) is BreakerSlot b && b.Breaker == null && !b.Preexisting);
            var below = p.SlotBelow(top);
            Panel.Pair(top, below, def);
            foreach (var s in new[] { top, below })
            {
                s.Preexisting = true; s.ExistingLabel = "Water heater";
                s.Lug.PreexistingConductors = 1; s.Lug.Torqued = true;
            }
            var g = p.GroundBar.OrderBy(t => t.PreexistingConductors).First();
            g.PreexistingConductors++;
            var c = new HouseCircuit { Label = "Water heater", Use = CircuitUse.Fixed240, Slot = top, Awg = 10, Meters = 6 + rng.Next(6), Ground = g };
            p.Circuits.Add(c);
            return c;
        }

        // ================= service calls =================

        static (string name, int watts) Appliance(RoomUse use) => use switch
        {
            RoomUse.Kitchen => ("toaster", 1100),
            RoomUse.Bath => ("hair dryer", 1500),
            RoomUse.Laundry => ("iron", 1200),
            RoomUse.Garage => ("shop heater", 1500),
            _ => ("space heater", 1500),
        };

        /// <summary>Sets up a troubleshooting call: a real fault in the house, what the owner says, and the loads that
        /// make it show. The fix is always in reach: a terminal to tighten or a button to press.</summary>
        static void SetUpServiceCall(Job job, Scenario sc, Random rng, CodeEdition edition, HousePlan plan)
        {
            var p = job.Panel;
            job.IsRepair = true;
            job.Kind = CircuitKind.Branch120;
            job.Device = "";
            job.CableRun = false;
            job.ChangeCable(Catalog.Cable("nm14-2"));
            p.BondingScrewInstalled = edition == CodeEdition.NEC2023;   // a lived-in house: bonded only where it's the service
            job.Fee = 225;
            RoomUse UseOf(string room) => plan.Rooms.FirstOrDefault(r => r.Name == room)?.Use ?? RoomUse.Living;
            HouseCircuit Pick(Func<HouseCircuit, bool> ok)
            {
                var list = p.Circuits.Where(ok).ToList();
                return list.Count == 0 ? null : list[rng.Next(list.Count)];
            }
            string The(string room) => "the " + (room.Contains("'") ? room : room.ToLowerInvariant());
            HouseCircuit c;
            Terminal t;
            switch (sc)
            {
                case Scenario.LooseNeutral:
                case Scenario.LooseHot:
                {
                    c = Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0 && x.Neutral != null && !x.Gfci)
                        ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0 && x.Neutral != null);
                    string room = c.Rooms[0];
                    var (app, w) = Appliance(UseOf(room));
                    c.Loads.Add(new CircuitLoad { Name = app, Watts = w });
                    bool neutral = sc == Scenario.LooseNeutral;
                    t = neutral ? c.Neutral : c.Slot.Lug;
                    t.Torqued = false; t.Snug = false;
                    t.LooseOhms = neutral ? 3.5 + rng.NextDouble() * 2 : 2.5 + rng.NextDouble() * 1.5;
                    job.FaultTerminal = t; job.FaultCircuit = c;
                    job.Room = room;
                    bool lights = c.LightRooms.Contains(room);
                    job.Title = (neutral ? "dim lights in " : "flickering power in ") + The(room);
                    job.Complaint = (lights ? $"The lights in {The(room)} go dim whenever the {app} runs, and the {app} barely works."
                                            : $"The {app} in {The(room)} barely works, and lamps plugged in there go dim when it runs.")
                                  + (neutral ? "" : " The breaker for that room feels warm.");
                    job.WorkOrder = job.Complaint + $" They left the {app} running so you can see it. Find the problem and fix it.";
                    job.FaultFix = neutral ? $"The neutral for \"{c.Label}\" was loose under its screw on the neutral bar ({t.Id})."
                                           : $"The hot was loose under the \"{c.Label}\" breaker's terminal screw.";
                    break;
                }
                case Scenario.ServiceNeutral:
                {
                    // heavy loads on one leg, light on the other: a bad neutral lets the voltage slide toward the light side
                    var aSide = p.Circuits.Where(x => x.Use == CircuitUse.General && x.Rooms.Count > 0 && Panel.LegA(x.Slot) && !x.SharedNeutral).ToList();
                    Shuffle(aSide, rng);
                    foreach (var x in aSide.Take(2)) { var (app, w) = Appliance(UseOf(x.Rooms[0])); x.Loads.Add(new CircuitLoad { Name = app, Watts = w }); }
                    double Leg(bool a) => p.Circuits.Where(x => Panel.LegA(x.Slot) == a).SelectMany(x => x.Loads).Where(l => l.RatedVolts == 120 && l.A == "H").Sum(l => l.Watts);
                    var more = aSide.Skip(2).GetEnumerator();
                    while (Leg(true) - Leg(false) < 2400 && more.MoveNext())
                        more.Current.Loads.Add(new CircuitLoad { Name = "space heater", Watts = 1500 });
                    t = p.MainNeutralLug;
                    t.Torqued = false; t.Snug = false;
                    t.LooseOhms = 0.9 + rng.NextDouble() * 0.6;
                    job.FaultTerminal = t;
                    var bright = p.Circuits.FirstOrDefault(x => x.Rooms.Count > 0 && !Panel.LegA(x.Slot) && x.Use == CircuitUse.General);
                    job.Room = bright?.Rooms[0] ?? "house";
                    string what = edition == CodeEdition.NEC2026 ? "feeder" : "service";
                    job.Title = "lights brighten and dim around the house";
                    job.Complaint = $"Lights get brighter in some rooms and dimmer in others whenever the heaters kick on. The TV in {The(job.Room)} died last week.";
                    job.WorkOrder = job.Complaint + " The heaters are running now. Find the problem and fix it.";
                    job.FaultFix = $"The incoming {what} neutral was loose in the panel's main neutral lug, so the neutral bar floated toward the heavily loaded leg.";
                    job.Fee = 325;
                    break;
                }
                case Scenario.SharedNeutral:
                {
                    c = p.Circuits.First(x => x.SharedNeutral);
                    c.Loads.Add(new CircuitLoad { Name = "toaster", Watts = 1100 });
                    c.Loads.Add(new CircuitLoad { Name = "stand mixer", A = "H2", B = "N", Watts = 300 });
                    t = c.Neutral;
                    t.Torqued = false; t.Snug = false;
                    t.LooseOhms = 25 + rng.NextDouble() * 35;
                    job.FaultTerminal = t; job.FaultCircuit = c;
                    job.Room = c.Rooms[0];
                    job.Title = "toaster weak, mixer smoking in " + The(job.Room);
                    job.Complaint = "The toaster on one counter barely browns, and the stand mixer on the other counter raced and started to smoke. Both counters are on the same 2-pole breaker.";
                    job.WorkOrder = job.Complaint + " They're both plugged in and on. Find the problem and fix it.";
                    job.FaultFix = $"The shared neutral of the kitchen's multi-wire circuit was burned loose on the neutral bar ({t.Id}). With the neutral gone, the two counters were in series across 240 V.";
                    job.Fee = 275;
                    break;
                }
                case Scenario.OpenGround:
                {
                    c = Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0 && !x.Gfci && x.Ground != null);
                    string room = c.Rooms[0];
                    bool office = UseOf(room) == RoomUse.Office;
                    string app = office ? "desktop computer" : "metal floor lamp";
                    c.Loads.Add(new CircuitLoad { Name = app, Watts = office ? 250 : 100 });
                    c.LeakOhms = 30000; c.LeakName = app;
                    t = c.Ground;
                    t.Torqued = false; t.Snug = false;
                    t.LooseOhms = 1e7;   // the ground slipped out from under the screw: open
                    job.FaultTerminal = t; job.FaultCircuit = c;
                    job.Room = room;
                    job.Title = $"tingle from the {app} in {The(room)}";
                    job.Complaint = $"The owner gets a tingle from the {app}'s metal {(office ? "case" : "pole")} in {The(room)}.";
                    job.WorkOrder = job.Complaint + " Find the problem and fix it.";
                    job.FaultFix = $"The ground for \"{c.Label}\" had slipped out from under its screw on the ground bar ({t.Id}), and the {app} leaks a little current to its frame. With the ground back, that current has a path home instead of through the owner. Tell them to get the {app} looked at.";
                    job.Fee = 250;
                    break;
                }
                case Scenario.Backstab:
                {
                    // the last outlet that works has the wire to the rest of the room burned loose in a back-stab hole
                    c = Pick(x => x.Use == CircuitUse.General && !x.Gfci && x.Rooms.Any(r => LivingArea(UseOf(r))))
                        ?? Pick(x => x.Use == CircuitUse.General && x.Rooms.Count > 0);
                    string room = c.Rooms.FirstOrDefault(r => LivingArea(UseOf(r))) ?? c.Rooms[0];
                    var box = BoxSetups.Receptacle(job, rng, p.Circuits.IndexOf(c), room, true, c.Awg, OldReceptacle(plan, room), backstab: true);
                    // the wire that goes on to the rest of the room: its push-in is burned open
                    t = box.Load.Wire("H").LandedOn;
                    t.LooseOhms = 1e6;
                    c.Loads.Add(new CircuitLoad { Name = "corner lamp", Watts = 60 });
                    c.Loads.Add(new CircuitLoad { Name = "TV", Watts = 150 });
                    job.FaultTerminal = t; job.FaultCircuit = c;
                    job.Room = room;
                    job.Title = "half the outlets dead in " + The(room);
                    job.Complaint = $"Half the outlets in {The(room)} quit, and the TV and the corner lamp won't come on. One outlet in there still works. No breaker is tripped.";
                    job.WorkOrder = job.Complaint + " Find out why and fix it.";
                    job.FaultFix = $"The last working receptacle in {The(room)} was back-stabbed, and the push-in holding the hot that feeds the rest of the room had burned open. You moved the wires under the screws.";
                    job.Fee = 175;
                    break;
                }
                default: // TrippedGfci
                {
                    c = Pick(x => x.Gfci && x.Rooms.Count > 0);
                    c.GfciTripped = true;
                    job.FaultCircuit = c;
                    job.Room = c.Rooms[0];
                    job.Title = "dead outlets in " + The(job.Room);
                    job.Complaint = $"The outlets in {The(job.Room)} stopped working. The owner checked the panel and no breaker is tripped.";
                    job.WorkOrder = job.Complaint + " Find out why and get them working.";
                    job.FaultFix = $"A GFCI receptacle in {The(job.Room)} had tripped. Pressing RESET brought the outlets back. Show the owner where it is and how to reset it.";
                    job.Fee = 95;
                    break;
                }
            }
        }
    }
}
