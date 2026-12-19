// The supply house and your service truck. You buy stock at the counter (Bus Bar Electric Supply, a made-up name), it
// rides on the truck's shelves, and each job's materials come off the truck: the breaker you installed, the feet of
// cable you pulled, a connector, and a wire nut for each spare conductor. Upgrades give the van more room.
// Plain C#, no Unity, so it can be unit tested outside Unity.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PanelGame.Core
{
    public enum StockKind { Cable, Breaker, Connector, WireNut, Coming, Device, Plate, Lever, Box, Staples, NailPlate, Fuse, Tap, Feeder }

    /// <summary>Something the supply house sells. Cable is counted in feet, everything else in pieces.</summary>
    public sealed class StockDef
    {
        public string Id;            // the catalog id for breakers and cable
        public string Name;
        public string Group;
        public StockKind Kind;
        public string Unit = "pc";   // "ft" for cable
        public int PackQty = 1;      // a box of cable, a bag of connectors, a box of wire nuts
        public double PackPrice;
        public string PackName = "each";
        public int SmallQty;         // a 50 ft coil (0 = sold only by the pack)
        public double SmallPrice;
        public double PackBulk;      // room a full pack takes on the truck's shelves, in shelf units
        public string UsedFor = "";
        public string Coming;        // not stocked yet: which build brings it

        public bool IsCable => Kind == StockKind.Cable;
        /// <summary>Shelf room for this many units (feet or pieces).</summary>
        public double Bulk(int units) => PackQty <= 0 ? 0 : units * PackBulk / PackQty;
        public string Amount(int units) => IsCable || Kind == StockKind.Feeder ? $"{units} ft" : $"{units} pc";
    }

    public sealed class TruckUpgrade
    {
        public string Id, Name, Branch, Effect;
        public int Tier, Price, Capacity;
        /// <summary>What it's for beyond the room it adds, when that part comes in a later build.</summary>
        public string Later;
    }

    /// <summary>One line on a supply house order: packs (or small coils) of one item.</summary>
    public sealed class OrderLine
    {
        public StockDef Def;
        public bool Small;
        public int Count = 1;
        public int Units => Count * (Small ? Def.SmallQty : Def.PackQty);
        public double ListPrice => Count * (Small ? Def.SmallPrice : Def.PackPrice);
        public string What => Small ? $"{Count} x {Def.SmallQty} ft coil of {Def.Name}" : $"{Count} x {Def.PackName} of {Def.Name}";
    }

    public static class SupplyHouse
    {
        public const string Name = "Bus Bar Electric Supply";

        public static readonly List<StockDef> Items = Build();

        static List<StockDef> Build()
        {
            var list = new List<StockDef>();
            // cable: 250 ft boxes (125 ft for 8 and 6 AWG) or a 50 ft coil at about 15% more per foot
            foreach (var c in Catalog.Cables.OrderBy(c => c.Kind).ThenByDescending(c => c.Awg).ThenBy(c => c.Wires))
            {
                int box = c.Awg <= 8 ? 125 : 250;
                double bulk = (c.Awg >= 12 ? 6 : c.Awg == 10 ? 8 : 10) + (c.Wires >= 3 ? 2 : 0) + (c.Kind == CableKind.MC ? 1 : 0);
                list.Add(new StockDef
                {
                    Id = c.Id, Name = c.Name, Kind = StockKind.Cable, Unit = "ft",
                    Group = c.Kind == CableKind.MC ? "MC cable" : "Romex (NM-B)",
                    PackQty = box, PackPrice = Math.Round(c.PerFoot * box, 2), PackName = $"{box} ft box",
                    SmallQty = 50, SmallPrice = Math.Round(c.PerFoot * 50 * 1.15, 2), PackBulk = bulk,
                    UsedFor = CableUse(c),
                });
            }
            foreach (var b in Catalog.Breakers)
                list.Add(new StockDef
                {
                    Id = b.Id, Name = b.Name, Kind = StockKind.Breaker, Group = "Breakers", PackPrice = b.Price, PackBulk = 0.5,
                    UsedFor = b.BrandFamily != Catalog.PanelBrand ? "Listed for Arcwell panels only. It won't seat right in a Sparkz panel."
                        : b.TwoPole ? (b.HasGroundFault ? "240 V with GFCI: dryers, ranges, outdoor A/C" : "240 V loads: heat, water heaters, A/C, EV chargers")
                        : b.Protection switch
                        {
                            Protection.AFCI => "Bedrooms, living areas (210.12)",
                            Protection.GFCI => "Garages, baths, basements, outdoors (210.8)",
                            Protection.DualFunction => "Kitchens, laundry, dishwashers: AFCI and GFCI in one",
                            _ => "Plain 120 V circuits",
                        },
                });
            void Add(string id, string name, string group, StockKind kind, int qty, double price, string packName, double bulk, string use, string coming = null) =>
                list.Add(new StockDef { Id = id, Name = name, Group = group, Kind = kind, PackQty = qty, PackPrice = price, PackName = packName, PackBulk = bulk, UsedFor = use, Coming = coming });
            Add("nmc38", "3/8 in Romex connector", "Connectors", StockKind.Connector, 25, 10, "bag of 25", 1, "NM cable 14 through 10 AWG");
            Add("nmc34", "3/4 in Romex connector", "Connectors", StockKind.Connector, 10, 15, "bag of 10", 1, "NM cable 8 and 6 AWG");
            Add("mcc38", "3/8 in MC connector", "Connectors", StockKind.Connector, 25, 22, "bag of 25", 1, "MC cable 14 through 10 AWG");
            Add("mcc34", "3/4 in MC connector", "Connectors", StockKind.Connector, 10, 25, "bag of 10", 1, "MC cable 8 and 6 AWG");
            Add("wirenut", "Wirewell twist-on wire nut", "Wire nuts and splicing", StockKind.WireNut, 100, 15, "box of 100", 1, "Cap a spare conductor, or splice wires in a box");
            Add("lever", "Latchway 3-port lever connector", "Wire nuts and splicing", StockKind.Lever, 50, 24, "box of 50", 1, "Splices and pigtails in device boxes: lift the lever, push the wire in, snap it down");
            // v1.1: aluminum SER for subpanel feeders, sold by the foot off a reel
            foreach (var f in Sub.Feeders)
                list.Add(new StockDef { Id = f.id, Name = Sub.FeederName(f.id), Group = "Panels and feeders", Kind = StockKind.Feeder, PackQty = 25, PackPrice = Math.Round(f.perFoot * 25, 2), PackName = "25 ft", PackBulk = 1.5,
                    UsedFor = $"Subpanel feeders: {Sub.Ampacity(f.awg, true)} A (310.16, 75 C), 4-wire with a bare ground" });
            // v1.0: insulated multi-tap connectors for re-tapping a service drop to the SEU at the weatherhead
            Add("tapline", "Tapline insulated multi-tap connector (2/0-#6, AL/CU, 3 port)", "Meter sockets and service", StockKind.Tap, 3, 66, "3-pack", 0.5,
                "Tapping the service drop to the SEU at the weatherhead: strip, push in, torque the set screws, cap the ports");
            // devices (v0.4): each, or a contractor 10-pack of the everyday receptacle
            foreach (var d in Devices.All.Where(x => !x.NotSold))
            {
                bool pack = d.Id == "rec15tr";
                list.Add(new StockDef
                {
                    Id = d.Id, Name = d.Name, Group = d.Kind == DeviceKind.Disconnect ? "Disconnects" : d.Kind == DeviceKind.CeilingFan || d.Kind == DeviceKind.FanBrace ? "Ceiling fans" : d.Kind == DeviceKind.SmokeAlarm ? "Smoke and CO alarms" : d.Kind == DeviceKind.Transformer ? "Doorbells and low voltage" : d.Kind == DeviceKind.TransferSwitch ? "Generators and transfer switches" : d.Kind == DeviceKind.MeterSocket ? "Meter sockets and service" : d.Kind == DeviceKind.LoadCenter ? "Panels and feeders" : d.WeatherResistant ? "Outdoor" : d.IsSwitch ? "Switches and dimmers" : "Receptacles",
                    Kind = StockKind.Device, PackQty = pack ? 10 : 1, PackPrice = Math.Round(d.Price * (pack ? 10 : 1), 2), PackName = pack ? "contractor 10-pack" : "each",
                    PackBulk = d.HasLugs ? 3 : pack ? 2 : 0.3,
                    UsedFor = DeviceUse(d),
                });
            }
            foreach (var (id, name, _, price) in Devices.Plates.Where(x => !Devices.IsOutdoorCover(x.id)))
                list.Add(new StockDef { Id = id, Name = name, Group = "Wall plates", Kind = StockKind.Plate, PackQty = 10, PackPrice = Math.Round(price * 10, 2), PackName = "pack of 10", PackBulk = 0.5,
                    UsedFor = id == "plate-duplex" ? "Round-slot duplex receptacles" : "Decorator devices: GFCI, AFCI, rocker switches, dimmers" });
            // v0.7: outdoor covers and cartridge fuses
            foreach (var (id, name, _, price) in Devices.Plates.Where(x => Devices.IsOutdoorCover(x.id)))
                list.Add(new StockDef { Id = id, Name = name, Group = "Outdoor", Kind = StockKind.Plate, PackQty = 1, PackPrice = price, PackName = "each", PackBulk = 0.4,
                    UsedFor = id == "cover-inuse" ? "Any 15 or 20 A receptacle out in the weather (406.9(B)(1)): it stays closed with a cord plugged in" : "Damp locations only, like under a covered porch (406.9(A))" });
            foreach (int a in Devices.FuseSizes)
                list.Add(new StockDef { Id = Devices.FuseId(a), Name = $"Ampguard {a} A dual-element time-delay cartridge fuse ({(a <= 30 ? "30" : "60")} A class)", Group = "Fuses", Kind = StockKind.Fuse,
                    PackQty = 2, PackPrice = a <= 30 ? 13 : 19, PackName = "pair", PackBulk = 0.1, UsedFor = $"Fusible disconnects: fuse at the nameplate's MAX FUSE or below, never under its MCA ({(a <= 30 ? "30" : "60")} A disconnects)" });
            // the same devices and plates in the other colors customers ask for, a section per color (sold each, plates in 2-packs)
            foreach (var (code, cname) in Devices.Colors.Where(c => c.code != ""))
            {
                string grp = char.ToUpperInvariant(cname[0]) + cname.Substring(1) + " devices and plates";
                foreach (var d in Devices.All.Where(x => x.Colorable))
                {
                    var v = Devices.Get(Devices.Colored(d.Id, code));
                    list.Add(new StockDef { Id = v.Id, Name = v.Name, Group = grp, Kind = StockKind.Device, PackQty = 1, PackPrice = Math.Round(v.Price, 2), PackName = "each", PackBulk = 0.3, UsedFor = DeviceUse(v) });
                }
                foreach (var (id, name, _, price) in Devices.Plates.Where(x => !Devices.IsOutdoorCover(x.id)))
                    list.Add(new StockDef { Id = Devices.Colored(id, code), Name = name + ", " + cname, Group = grp, Kind = StockKind.Plate, PackQty = 2, PackPrice = Math.Round(price * 2 + 0.3, 2), PackName = "2-pack", PackBulk = 0.1,
                        UsedFor = id == "plate-duplex" ? "Round-slot duplex receptacles" : "Decorator devices: GFCI, AFCI, rocker switches, dimmers" });
            }
            // rough-in (v0.5): new-work boxes, staples and nail plates
            foreach (var b in RoughBoxes.All)
            {
                int qty = b.Id == "nb1g18" ? 25 : b.Id == "nb1g22" ? 25 : b.Id == "nbfan" ? 1 : 10;
                list.Add(new StockDef
                {
                    Id = b.Id, Name = b.Name, Group = "Boxes (new work)", Kind = StockKind.Box, PackQty = qty,
                    PackPrice = Math.Round(b.Price * qty, 2), PackName = qty == 1 ? "each" : $"case of {qty}", PackBulk = qty == 1 ? 0.5 : qty >= 25 ? 3 : 2,
                    UsedFor = b.Id switch
                    {
                        "nb1g18" => "Receptacles and single switches with one or two cables",
                        "nb1g22" => "Where three cables meet, or a bulky GFCI",
                        "nb2g" => "Two switches side by side",
                        "nbround" => "Ceiling lights only: not listed to hold a fan",
                        _ => "Ceiling fans to 70 lb (314.27(C))",
                    },
                });
            }
            Add("staples", "Insulated cable staples", "Rough-in", StockKind.Staples, 500, 9, "box of 500", 1, "Securing Romex to the framing (334.30)");
            Add("nailplate", "Steel nail plates", "Rough-in", StockKind.NailPlate, 25, 12.5, "box of 25", 1, "Over holes closer than 1-1/4 in to the face of a stud (300.4(A)(1))");
            Add("thhn", "THWN-2 stranded wire on spools", "Conduit", StockKind.Coming, 500, 0, "500 ft spool", 4, "Pulling through conduit", "a later build");
            Add("pvc", "3/4 in PVC conduit and fittings", "Conduit", StockKind.Coming, 10, 0, "10 ft sticks", 3, "Outdoor runs", "a later build");
            Add("oldwork", "Old-work boxes", "Boxes (old work)", StockKind.Coming, 10, 0, "box of 10", 2, "Adding outlets and switches in finished walls", "a later build");
            return list;
        }

        static string DeviceUse(DeviceDef d) => d.Id switch
        {
            "rec15tr" => "Everyday receptacle swaps (tamper-resistant: required in houses)",
            "rec15trd" => "Same, in decorator style",
            "rec20tr" => "20 A circuits that need a 20 A receptacle",
            "rec15" => "Not tamper-resistant: not allowed in a house (406.12)",
            "gfci15" => "Baths, garages, outdoors: protects what's on its LOAD side",
            "gfci20" => "20 A GFCI: baths, laundry, kitchens",
            "afci15" => "Replacing receptacles in bedrooms and living areas on a plain breaker (406.4(D)(4))",
            "dfr20" => "Laundry and kitchen replacements: AFCI and GFCI in one",
            "rocker" => "Plain on/off for lights",
            "dimmer" => "Dimming LED and incandescent lights",
            "ats50" => "Standby generators up to 50 A output (about 10 kW)",
            "ats100" => "Standby generators up to 100 A output",
            "lc100" => "Subpanels up to 100 A: 8 spaces, main lugs, separate ground bar",
            "lc125" => "Subpanels up to 125 A: 12 spaces, main lugs, separate ground bar",
            "meter200" => "Meter socket replacements: 200 A services (the drop's SEU on top, the service on the bottom)",
            "meter100" => "Old 100 A services only",
            "bell16-10" => "Plain doorbell chimes: 16 V",
            "bell16-30" => "Video doorbells (and chimes): 16 V at 30 VA",
            "fan44" => "Ceiling fan swaps in small rooms (up to about 12 ft square)",
            "fan52" => "Ceiling fan swaps in bigger rooms",
            "fanbrace" => "Any fan hung where a light was: the old box isn't rated for a fan (314.27(C))",
            "xfmr24-40" => "Furnaces and thermostats: 24 V is too much for a 16 V chime",
            _ => "Water heaters and other 240 V appliances: a disconnect within sight",
        };

        static string CableUse(CableDef c)
        {
            string use = c.Awg switch
            {
                14 => c.Wires >= 3 ? "15 A: 3-way switches, fans on two switches" : "15 A circuits: lights, bedrooms, dishwashers",
                12 => c.Wires >= 3 ? "20 A: shared-neutral kitchen circuits" : "20 A circuits: kitchens, baths, laundry, garages",
                10 => c.Wires >= 3 ? "30 A dryers" : "30 A 240 V: water heaters, A/C",
                8 => "40 A ranges and cooktops",
                _ => c.Wires >= 3 ? "50 A ranges, subpanels" : "50-60 A 240 V: EV chargers",
            };
            return use + (c.Kind == CableKind.MC ? " (MC: where it's exposed or the job calls for it)" : "");
        }

        public static StockDef Get(string id) => Items.FirstOrDefault(d => d.Id == id);

        /// <summary>The connector that fits this cable: Romex or MC, 3/8 in or 3/4 in.</summary>
        public static string ConnectorFor(CableKind kind, bool large) => (kind == CableKind.MC ? "mcc" : "nmc") + (large ? "34" : "38");
        public static string ConnectorFor(CableDef def) => ConnectorFor(def.Kind, def.LargeConnector);

        public static readonly List<TruckUpgrade> Upgrades = new List<TruckUpgrade>
        {
            new TruckUpgrade { Id = "shelving", Name = "Steel van shelving", Branch = "Storage", Tier = 1, Price = 350, Capacity = 60,
                Effect = "Steel shelves down both sides of the cargo area: 60 more units of stock." },
            new TruckUpgrade { Id = "bins", Name = "Torvik stacking bins", Branch = "Storage", Tier = 2, Price = 280, Capacity = 40,
                Effect = "Modular stacking bins for small parts: 40 more units, low-stock warnings on the truck screen, and supply runs take 10 minutes less." },
            new TruckUpgrade { Id = "highroof", Name = "High-roof van", Branch = "Storage", Tier = 3, Price = 2500, Capacity = 120,
                Effect = "Trade up to a high-roof van you can stand up in: 120 more units." },
            new TruckUpgrade { Id = "ladderrack", Name = "Ladder rack", Branch = "Racks", Tier = 1, Price = 450, Capacity = 15,
                Effect = "Ladders ride on the roof instead of inside: 15 more units.", Later = "Every van carries a fiberglass extension ladder for service work; the rack just gets it off the floor." },
            new TruckUpgrade { Id = "conduittube", Name = "Conduit tube", Branch = "Racks", Tier = 2, Price = 180, Capacity = 10,
                Effect = "A locking tube on the rack for 10 ft sticks: 10 more units.", Later = "Conduit work comes in a later build." },
            new TruckUpgrade { Id = "reelrack", Name = "Wire reel rack", Branch = "Racks", Tier = 3, Price = 320, Capacity = 20,
                Effect = "Spools of wire on a rack by the back doors: 20 more units, and on rough-in jobs your Romex comes off a reel stand, so pulls go a fifth faster.", Later = "Spools of THWN for conduit work come in a later build." },
        };

        public static TruckUpgrade Upgrade(string id) => Upgrades.FirstOrDefault(u => u.Id == id);
    }

    /// <summary>Your van: what's on its shelves, and its upgrades.</summary>
    public sealed class Truck
    {
        public const int BaseCapacity = 100;
        /// <summary>Below this many units of a stocked item, the bins upgrade flags it as running low.</summary>
        public const int LowFeet = 60, LowPieces = 2;

        public readonly Dictionary<string, int> Stock = new Dictionary<string, int>();
        public readonly HashSet<string> Upgrades = new HashSet<string>();

        public int Capacity => BaseCapacity + Upgrades.Select(SupplyHouse.Upgrade).Where(u => u != null).Sum(u => u.Capacity);
        public double Used => Stock.Sum(kv => SupplyHouse.Get(kv.Key)?.Bulk(kv.Value) ?? 0);
        public bool Has(string upgrade) => Upgrades.Contains(upgrade);
        public int Count(string id) => id != null && Stock.TryGetValue(id, out var n) ? n : 0;
        /// <summary>Minutes for a run to the supply house in the middle of a job.</summary>
        public int SupplyRunMinutes => Has("bins") ? 30 : 40;
        public const int SupplyRunEnergy = 8;

        public void Add(string id, int units)
        {
            if (units <= 0) return;
            Stock[id] = Count(id) + units;
        }

        /// <summary>Takes up to this many units off the truck. Returns how many came off.</summary>
        public int Take(string id, int units)
        {
            int have = Count(id), took = Math.Min(have, Math.Max(0, units));
            if (have - took > 0) Stock[id] = have - took; else Stock.Remove(id);
            return took;
        }

        public bool Low(string id)
        {
            var d = SupplyHouse.Get(id);
            if (d == null || Count(id) == 0) return false;
            return d.IsCable ? Count(id) < LowFeet : d.Kind == StockKind.Breaker ? Count(id) < LowPieces : Count(id) < 6;
        }

        /// <summary>The van you start with: the common stuff a residential electrician carries.</summary>
        public static Truck Starter()
        {
            var t = new Truck();
            t.Add("nm14-2", 250); t.Add("nm12-2", 250); t.Add("nm10-2", 50);
            foreach (var b in new[] { "vl15", "vl15", "vl20", "vl20", "vl15afci", "vl15afci", "vl20afci", "vl15gfci", "vl20gfci", "vl20df", "vl15df", "vl20-2", "vl30-2" })
                t.Add(b, 1);
            t.Add("nmc38", 25);
            t.Add("wirenut", 100);
            AddDeviceKit(t);
            AddRoughKit(t);
            return t;
        }

        /// <summary>v0.5: the boss stocked every van for rough-in (saves from before v0.5 get it once, on load).</summary>
        public static void AddRoughKit(Truck t)
        {
            t.Add("nb1g18", 25); t.Add("nb1g22", 10); t.Add("nb2g", 4); t.Add("nbround", 2); t.Add("nbfan", 2);
            t.Add("staples", 500); t.Add("nailplate", 25);
            t.Add("nm14-3", 50);
        }

        /// <summary>v0.4: the boss stocked every van for device work (saves from before v0.4 get it once, on load).</summary>
        public static void AddDeviceKit(Truck t)
        {
            t.Add("rec15tr", 10); t.Add("gfci15", 2); t.Add("rocker", 2); t.Add("dimmer", 2);
            t.Add("plate-duplex", 10); t.Add("plate-decora", 10);
            t.Add("lever", 50);
        }

        /// <summary>Takes a finished job's materials off the truck. Returns what came off, for the payday screen.</summary>
        public List<string> UseJobMaterials(Job job)
        {
            var used = new List<string>();
            void Use(string id, int units, string what)
            {
                int took = Take(id, units);
                if (took > 0) used.Add($"{what}: {SupplyHouse.Get(id)?.Amount(took) ?? took.ToString()}");
            }
            var slot = job.NewBreakerSlot;
            if (slot != null) Use(slot.Breaker.Id, 1, slot.Breaker.Name);
            if (job.Cable != null && job.CableRun)
            {
                Use(job.Cable.Def.Id, job.CableFeet, job.Cable.Def.Short);
                if (job.Cable.ConnectorInstalled)
                    Use(SupplyHouse.ConnectorFor(job.Cable.ConnectorKind, job.Cable.ConnectorLarge), 1, "Cable connector");
                int caps = job.Cable.Conductors.Count(c => c.Capped);
                if (caps > 0) Use("wirenut", caps, "Wire nuts");
            }
            if (job.AcFused && job.NewBreakerSlot != null)
                foreach (var g in job.AcFuses.Where(f => f > 0).GroupBy(f => f)) Use(Devices.FuseId(g.Key), g.Count(), $"{g.Key} A fuses");
            var site = job.Rough;
            if (site != null)
            {
                foreach (var kv in site.CableFeet()) Use(kv.Key, kv.Value, Catalog.Cable(kv.Key).Short);
                foreach (var g in site.Boxes.GroupBy(b => b.Def.Id)) Use(g.Key, g.Count(), g.First().Def.Name);
                if (site.StaplesUsed > 0) Use("staples", site.StaplesUsed, "Cable staples");
                if (site.PlatesUsed > 0) Use("nailplate", site.PlatesUsed, "Nail plates");
                if (site.WireNutsUsed > 0) Use("wirenut", site.WireNutsUsed, "Wire nuts");
            }
            var box = job.Box;
            if (box != null)
            {
                if (box.New != null) Use(box.New.Def.Id, 1, box.New.Def.Name);
                if (box.New != null) foreach (var g in box.New.Brk.Where(x => x != null && x != "=").GroupBy(x => x)) Use(g.Key, g.Count(), Catalog.Breaker(g.Key).Name);
                if (box.FeederId != null) Use(box.FeederId, box.FeederFeet, Sub.FeederName(box.FeederId));
                if (box.NewPlateId != null) Use(box.NewPlateId, 1, SupplyHouse.Get(box.NewPlateId)?.Name ?? "Wall plate");
                if (box.New != null) foreach (var g in box.New.Fuses.Where(f => f > 0).GroupBy(f => f)) Use(Devices.FuseId(g.Key), g.Count(), $"{g.Key} A fuses");
                if (box.BraceUsed) Use("fanbrace", 1, Devices.Get("fanbrace").Name);
                if (box.SplicesMadeLever > 0) Use("lever", box.SplicesMadeLever, "Lever connectors");
                if (box.SplicesMadeNut > 0) Use("wirenut", box.SplicesMadeNut, "Wire nuts");
                if (box.TapsMade > 0) Use("tapline", box.TapsMade, "Multi-tap connectors");
            }
            return used;
        }

        public string Serialize() => string.Join(",", Stock.Where(kv => kv.Value > 0).Select(kv => kv.Key + "*" + kv.Value.ToString(CultureInfo.InvariantCulture)));

        public void ParseStock(string v)
        {
            Stock.Clear();
            foreach (var part in (v ?? "").Split(','))
            {
                int star = part.IndexOf('*');
                if (star <= 0) continue;
                string id = part.Substring(0, star);
                if (SupplyHouse.Get(id) == null) continue;
                if (int.TryParse(part.Substring(star + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0) Stock[id] = n;
            }
        }

        public void ParseUpgrades(string v)
        {
            Upgrades.Clear();
            foreach (var id in (v ?? "").Split(',')) if (SupplyHouse.Upgrade(id) != null) Upgrades.Add(id);
        }
    }
}
