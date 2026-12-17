// Career systems: money, experience, ranks, character skills, the tool tree and fatigue with Buzz caffeine pouches.
// Plain C#, no Unity, so it can be unit tested outside Unity.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PanelGame.Core
{
    public enum Skill { CodeKnowledge, Workmanship, Speed, Troubleshooting, Safety, Estimating, CustomerRelations }

    public enum Rank { Apprentice, Journeyman, Master, Contractor }

    public enum ToolBranch { HandTools, WirePrep, Testing, PowerTools, ConduitService, RoughIn }

    public enum WorkAction { PickUp, InstallBreaker, RemoveBreaker, PullCable, InstallConnector, LandWire, Snug, Torque, BondScrew, Test,
        // rough-in (v0.5)
        Drill, MountBox, Staple, NailPlate, MakeUp, PullRun }

    // ================= tool tree =================

    public sealed class ToolDef
    {
        public string Id;
        public string Name;
        public string Brand;
        public ToolBranch Branch;
        public int Tier;
        public int Price;
        public Skill? RequiredSkill;
        public int RequiredLevel;
        public string Effect;
        public bool ActiveInLevel1;   // false = bought now, used in later levels
    }

    public static class ToolTree
    {
        /// <summary>Made-up brands, each styled on a real tool line. Never use the real names, logos or color schemes.</summary>
        public static readonly Dictionary<string, string> BrandStyles = new Dictionary<string, string>
        {
            { "Ironside", "Craftsman style: budget starter tools" },
            { "Kestrel", "Klein style: electrician hand tools" },
            { "Torvik", "Milwaukee style: cordless power tools" },
            { "Ohmline", "Fluke style: test meters" },
            { "Wirewell", "Ideal style: wire prep and connections" },
            { "Bendrite", "Greenlee style: conduit and pulling" },
        };

        public static readonly List<ToolDef> All = new List<ToolDef>
        {
            T("ironside-drivers", "Ironside 2-piece screwdriver set (1/4 in flat, #2 Phillips)", "Ironside", ToolBranch.HandTools, 1, 0, "Starter drivers. The flat blade fits breaker and bar screws.", true),
            T("ironside-torque", "Ironside torque screwdriver", "Ironside", ToolBranch.HandTools, 1, 0, "Torques terminals to the label value (NEC 110.14(D)).", true),
            T("kestrel-drivers", "Kestrel cushion-grip screwdriver set", "Kestrel", ToolBranch.HandTools, 2, 85, "Adds 3/16 in flat and #2 square. Screw work costs a quarter less fatigue and time, fewer fumbles.", true),
            T("kestrel-insulated", "Kestrel 1000 V insulated screwdriver set", "Kestrel", ToolBranch.HandTools, 3, 180, "1000 V insulated: protects you when you slip working in a live panel.", true, Skill.Safety, 2),

            T("ironside-stripper", "Ironside wire stripper", "Ironside", ToolBranch.WirePrep, 1, 0, "Strips by hand.", true),
            T("wirewell-auto-stripper", "Wirewell automatic stripper", "Wirewell", ToolBranch.WirePrep, 2, 45, "Landing a wire costs less fatigue and time.", true),
            T("wirewell-tracer", "Wirewell circuit tracer", "Wirewell", ToolBranch.WirePrep, 3, 120, "Finds unlabeled breakers in old houses (later levels).", false, Skill.Troubleshooting, 2),

            T("ironside-pen", "Ironside voltage pen and basic multimeter", "Ironside", ToolBranch.Testing, 1, 0, "The pen beeps near anything live. The basic meter reads volts and ohms to the nearest volt.", true),
            T("ohmline-multimeter", "Ohmline digital multimeter", "Ohmline", ToolBranch.Testing, 2, 150, "Reads to a tenth of a volt and beeps for continuity, so small voltage drops across a bad connection show up.", true),
            T("ohmline-clamp", "Ohmline clamp meter", "Ohmline", ToolBranch.Testing, 3, 260, "Clamp it around any conductor to read the amps on it, and see your circuit's amps in the power test.", true, Skill.Troubleshooting, 2),

            T("ironside-drill", "Ironside corded drill", "Ironside", ToolBranch.PowerTools, 1, 0, "Bores studs on rough-in jobs. Slow, and awkward between studs 16 in apart.", true),
            T("torvik-drill-impact", "Torvik cordless drill and impact driver", "Torvik", ToolBranch.PowerTools, 2, 220, "Bores a third faster than the corded drill, and the impact screws boxes up faster than nailing.", true),
            T("torvik-right-angle", "Torvik right-angle drill", "Torvik", ToolBranch.PowerTools, 3, 380, "Fits between the studs: bores holes in half the time and effort.", true, Skill.Speed, 2),

            T("bendrite-fish-ko", "Bendrite fish tape and manual knockout punch", "Bendrite", ToolBranch.ConduitService, 1, 90, "Fish cable through finished walls, punch new knockouts (later levels).", false),
            T("bendrite-benders", "Bendrite hand benders and hydraulic knockout set", "Bendrite", ToolBranch.ConduitService, 2, 650, "Conduit work for outdoor runs, subpanels and services (later levels).", false, Skill.Workmanship, 2),
            T("torvik-cutter", "Torvik cordless cable cutter and bandsaw", "Torvik", ToolBranch.ConduitService, 3, 400, "Cuts service and feeder cable and conduit for upgrade jobs (later levels).", false, Skill.Speed, 2),

            T("ironside-spade-hammer", "Ironside spade bits (3/4, 1 and 1-1/4 in) and claw hammer", "Ironside", ToolBranch.RoughIn, 1, 0, "Bore studs for Romex, nail up boxes, drive staples and nail plates. A tired swing can crush a cable's jacket.", true),
            T("kestrel-stapler", "Kestrel cable staple gun", "Kestrel", ToolBranch.RoughIn, 2, 65, "Staples Romex to the framing twice as fast, and never crushes the jacket.", true),
            T("kestrel-holesaw", "Kestrel hole saw kit and auger bits", "Kestrel", ToolBranch.RoughIn, 3, 160, "A 7/8 in auger bit bores clean holes faster than a spade bit, and a 2 in hole saw for conduit and big bundles.", true, Skill.Workmanship, 1),
        };

        static ToolDef T(string id, string name, string brand, ToolBranch branch, int tier, int price, string effect, bool active, Skill? req = null, int lvl = 0) =>
            new ToolDef { Id = id, Name = name, Brand = brand, Branch = branch, Tier = tier, Price = price, Effect = effect, ActiveInLevel1 = active, RequiredSkill = req, RequiredLevel = lvl };

        public static ToolDef Get(string id) => All.First(t => t.Id == id);

        public static IEnumerable<string> StarterTools => All.Where(t => t.Price == 0).Select(t => t.Id);

        public static string BranchName(ToolBranch b) => b switch
        {
            ToolBranch.HandTools => "Hand tools",
            ToolBranch.WirePrep => "Wire prep",
            ToolBranch.Testing => "Testing",
            ToolBranch.PowerTools => "Power tools",
            ToolBranch.ConduitService => "Conduit and service",
            _ => "Rough-in",
        };
    }

    // ================= fatigue =================

    /// <summary>Energy bar that drains with work. Low energy slows you down and makes you fumble.</summary>
    public sealed class Fatigue
    {
        public const int PouchesPerTin = 15;
        public const int TinPrice = 6;

        public double Energy = 100;      // 100 = fresh, 0 = spent
        public int PouchesToday;
        public int PouchesInTin = PouchesPerTin;
        public bool LunchTaken;
        public int Minutes;              // job clock
        readonly Random rng;

        public Fatigue(int seed = 12345) { rng = new Random(seed); }

        /// <summary>Three or more pouches in one day give jittery hands on fine work.</summary>
        public bool Jittery => PouchesToday >= 3;

        public string Level => Energy > 60 ? "Fresh" : Energy > 30 ? "Tired" : Energy > 10 ? "Worn out" : "Shaky";

        static bool IsFine(WorkAction a) => a == WorkAction.LandWire || a == WorkAction.Snug || a == WorkAction.Torque || a == WorkAction.BondScrew;

        public static (double energy, int minutes) BaseCost(WorkAction a) => a switch
        {
            WorkAction.PickUp => (0, 0),
            WorkAction.Test => (0.5, 1),
            WorkAction.InstallBreaker => (3, 3),
            WorkAction.RemoveBreaker => (2, 2),
            WorkAction.PullCable => (9, 12),
            WorkAction.InstallConnector => (3, 4),
            WorkAction.LandWire => (3, 3),
            WorkAction.Snug => (1.5, 1),
            WorkAction.Torque => (2.5, 2),
            WorkAction.Drill => (1.2, 1),
            WorkAction.MountBox => (1.5, 2),
            WorkAction.Staple => (0.4, 0),
            WorkAction.NailPlate => (0.5, 1),
            WorkAction.MakeUp => (2.5, 4),
            WorkAction.PullRun => (4, 5),
            _ => (2, 2),
        };

        /// <summary>Chance that a task fails and has to be redone.</summary>
        public double FumbleChance(WorkAction a, Profile p)
        {
            if (a == WorkAction.PickUp || a == WorkAction.Test) return 0;
            double c = Energy > 60 ? 0 : Energy > 30 ? 0.08 : Energy > 10 ? 0.2 : 0.4;
            if (IsFine(a))
            {
                if (Jittery) c += 0.1;
                if (p != null && p.Has("kestrel-drivers") && a != WorkAction.LandWire) c -= 0.05;
            }
            if (p != null) c -= 0.02 * p.Level(Skill.Workmanship);
            return Math.Max(0, c);
        }

        /// <summary>Spends energy and time on a task. Returns false if the player fumbled it.</summary>
        public bool Work(WorkAction a, Profile p)
        {
            var (e, m) = BaseCost(a);
            double mult = 1;
            if (p != null)
            {
                if ((a == WorkAction.Snug || a == WorkAction.Torque || a == WorkAction.BondScrew) && p.Has("kestrel-drivers")) mult *= 0.75;
                if (a == WorkAction.LandWire && p.Has("wirewell-auto-stripper")) mult *= 0.6;
                if (a == WorkAction.Drill) mult *= p.Has("torvik-right-angle") ? 0.5 : p.Has("torvik-drill-impact") ? 0.7 : 1;
                if (a == WorkAction.MountBox && p.Has("torvik-drill-impact")) mult *= 0.7;
                if (a == WorkAction.Staple && p.Has("kestrel-stapler")) mult *= 0.5;
                if (a == WorkAction.MakeUp && p.Has("wirewell-auto-stripper")) mult *= 0.7;
                if (a == WorkAction.PullRun && p.Truck != null && p.Truck.Has("reelrack")) mult *= 0.8;
            }
            double stamina = 1 - 0.08 * (p?.Level(Skill.Safety) ?? 0);
            double speed = 1 - 0.08 * (p?.Level(Skill.Speed) ?? 0);
            double chance = FumbleChance(a, p);
            Energy = Math.Max(0, Energy - e * mult * stamina);
            Minutes += (int)Math.Ceiling(m * mult * speed);
            return rng.NextDouble() >= chance;
        }

        /// <summary>Pops a Buzz caffeine pouch. Each pouch in the same day refills less. Returns the energy gained, or -1 if the tin is empty.</summary>
        public double PopPouch()
        {
            if (PouchesInTin <= 0) return -1;
            double gain = 60 * Math.Pow(0.75, PouchesToday);
            PouchesInTin--;
            PouchesToday++;
            Energy = Math.Min(100, Energy + gain);
            return gain;
        }

        public void WaterBreak() { Energy = Math.Min(100, Energy + 20); Minutes += 10; }

        public bool Lunch()
        {
            if (LunchTaken) return false;
            LunchTaken = true;
            Energy = Math.Min(100, Energy + 45);
            Minutes += 30;
            return true;
        }

        /// <summary>Overnight between jobs: full energy, new day, clock reset. The tin carries over.</summary>
        public void NewDay() { Energy = 100; PouchesToday = 0; LunchTaken = false; Minutes = 0; }
    }

    // ================= profile =================

    public sealed class JobPayout
    {
        public readonly List<(string what, int dollars)> Lines = new List<(string, int)>();
        /// <summary>Lines with no money attached: what came off the truck for this job.</summary>
        public readonly List<string> Notes = new List<string>();
        public int Total => Lines.Sum(l => l.dollars);
        public int Xp;
        public int SkillPoints;
    }

    public sealed class Profile
    {
        public const int MaxSkill = 5;
        public const int JobFee = 400;     // what the homeowner pays
        /// <summary>How much the supply house lets you charge on your account; it's paid out of your next payday.</summary>
        public const int CreditLimit = 750;

        public int Money = 150;
        public int Xp;
        public Rank Rank = Rank.Apprentice;
        public int SkillPoints = 1;
        public int JobsDone;
        public int CleanPasses;            // passed inspection on the first call
        public readonly int[] Skills = new int[Enum.GetValues(typeof(Skill)).Length];
        public readonly HashSet<string> Tools = new HashSet<string>(ToolTree.StarterTools);
        public Fatigue Fatigue = new Fatigue();
        /// <summary>Your service van and the stock on its shelves.</summary>
        public Truck Truck = Truck.Starter();
        /// <summary>The van got the v0.4 device kit (new vans come with it).</summary>
        public bool DeviceKit = true;
        /// <summary>The van got the v0.5 rough-in kit: boxes, staples, nail plates and some 14/3 (new vans come with it).</summary>
        public bool RoughKit = true;
        /// <summary>What you owe on your supply house account.</summary>
        public int Account;

        public int Level(Skill s) => Skills[(int)s];
        public bool Has(string toolId) => Tools.Contains(toolId);

        public bool CanRaise(Skill s) => SkillPoints > 0 && Skills[(int)s] < MaxSkill;

        public bool Raise(Skill s)
        {
            if (!CanRaise(s)) return false;
            Skills[(int)s]++;
            SkillPoints--;
            return true;
        }

        public string WhyCantBuy(ToolDef t)
        {
            if (Has(t.Id)) return "Owned";
            if (t.Tier > 1 && !ToolTree.All.Any(o => o.Branch == t.Branch && o.Tier == t.Tier - 1 && Has(o.Id)))
                return $"Needs a tier {t.Tier - 1} {ToolTree.BranchName(t.Branch).ToLowerInvariant()} tool first";
            if (t.RequiredSkill.HasValue && Level(t.RequiredSkill.Value) < t.RequiredLevel)
                return $"Needs {SkillName(t.RequiredSkill.Value)} {t.RequiredLevel}";
            if (Money < t.Price) return $"Needs ${t.Price}";
            return null;
        }

        public bool Buy(ToolDef t)
        {
            if (WhyCantBuy(t) != null) return false;
            Money -= t.Price;
            Tools.Add(t.Id);
            return true;
        }

        public bool BuyTin()
        {
            if (Money < Fatigue.TinPrice) return false;
            Money -= Fatigue.TinPrice;
            Fatigue.PouchesInTin += Fatigue.PouchesPerTin;
            return true;
        }

        // ---- the supply house and the truck ----

        /// <summary>Estimating gets you a better counter price: 5% per level.</summary>
        public double CounterDiscount => 0.05 * Level(Skill.Estimating);

        public int PriceOf(OrderLine l) => (int)Math.Round(l.ListPrice * (1 - CounterDiscount));
        public int PriceOf(IEnumerable<OrderLine> order) => order.Sum(PriceOf);
        public int CreditLeft => Math.Max(0, CreditLimit - Account);

        /// <summary>Why this order can't go through, or null if it can.</summary>
        public string WhyCantOrder(IList<OrderLine> order)
        {
            if (order == null || order.Count == 0) return "Nothing on the order yet.";
            var coming = order.FirstOrDefault(l => l.Def.Coming != null);
            if (coming != null) return $"The counter doesn't stock {coming.Def.Name} for you yet (coming in {coming.Def.Coming}).";
            double room = Truck.Capacity - Truck.Used, need = order.Sum(l => l.Def.Bulk(l.Units));
            if (need > room + 0.001) return $"It won't fit in the van: the order needs {need:0.#} shelf units and you have {room:0.#} free. Upgrade the van's storage, or use up some stock.";
            int cost = PriceOf(order);
            if (cost > Money + CreditLeft) return $"The order is ${cost}. You have ${Money}, and ${CreditLeft} left on your supply house account.";
            return null;
        }

        /// <summary>Buys the order: cash first, the rest on your supply house account. The stock goes on the truck.</summary>
        public bool Order(IList<OrderLine> order)
        {
            if (WhyCantOrder(order) != null) return false;
            int cost = PriceOf(order);
            int cash = Math.Min(Money, cost);
            Money -= cash;
            Account += cost - cash;
            foreach (var l in order) Truck.Add(l.Def.Id, l.Units);
            return true;
        }

        public string WhyCantUpgrade(TruckUpgrade u)
        {
            if (Truck.Has(u.Id)) return "Owned";
            var before = SupplyHouse.Upgrades.FirstOrDefault(o => o.Branch == u.Branch && o.Tier == u.Tier - 1);
            if (before != null && !Truck.Has(before.Id)) return $"Needs the {before.Name.ToLowerInvariant()} first";
            if (Money < u.Price) return $"Needs ${u.Price} cash";
            return null;
        }

        public bool BuyUpgrade(TruckUpgrade u)
        {
            if (WhyCantUpgrade(u) != null) return false;
            Money -= u.Price;
            Truck.Upgrades.Add(u.Id);
            return true;
        }

        /// <summary>Pays down the supply house account out of a payday, as far as the money goes.</summary>
        void PayAccount(JobPayout pay)
        {
            if (Account <= 0) return;
            int pot = Money + pay.Total;
            int paid = Math.Min(Account, Math.Max(0, pot));
            if (paid <= 0) return;
            pay.Lines.Add(($"Paid on your {SupplyHouse.Name} account" + (paid < Account ? $" (${Account - paid} still owed)" : ""), -paid));
            Account -= paid;
        }

        // ---- ranks ----

        public Rank? NextRank => Rank == Rank.Contractor ? (Rank?)null : Rank + 1;

        /// <summary>Requirements for the next rank, or null when there is none.</summary>
        public string RankRequirement()
        {
            switch (Rank)
            {
                case Rank.Apprentice: return "3 jobs and 450 XP, then pass the journeyman code quiz";
                case Rank.Journeyman: return "8 jobs and 1,400 XP, then pass the master code quiz";
                case Rank.Master: return "$2,000 in the bank and 5 first-time inspection passes";
                default: return null;
            }
        }

        public bool MeetsRankRequirement() => Rank switch
        {
            Rank.Apprentice => JobsDone >= 3 && Xp >= 450,
            Rank.Journeyman => JobsDone >= 8 && Xp >= 1400,
            Rank.Master => Money >= 2000 && CleanPasses >= 5,
            _ => false,
        };

        public bool NeedsQuiz => Rank == Rank.Apprentice || Rank == Rank.Journeyman;

        public bool PromoteIfReady(bool quizPassed)
        {
            if (!MeetsRankRequirement() || (NeedsQuiz && !quizPassed)) return false;
            Rank++;
            SkillPoints++;
            return true;
        }

        // ---- payday ----

        /// <summary>Pays out a finished job. firstTry = the inspection passed on the first call.</summary>
        public JobPayout CompleteJob(Job job, bool firstTry, EnergizeResult power, int minutes)
        {
            var pay = new JobPayout();
            pay.Lines.Add(("Job fee from the homeowner", job.Fee));
            // the materials were bought at the supply house: they come off the truck now
            pay.Notes.AddRange(Truck.UseJobMaterials(job));
            if (firstTry) pay.Lines.Add(("Passed inspection on the first call", 50));
            if (power != null && power.Safe) pay.Lines.Add((job.IsDeviceJob ? "Tested it and it works" : "Safe power test", 25));
            if (job.IsRoughJob) pay.Lines.Add(("Rough inspection passed: ready for drywall", 25));
            if (minutes <= 60) pay.Lines.Add(("Finished in under an hour", 30));
            int tip = 10 * Level(Skill.CustomerRelations) + 5 * Level(Skill.Workmanship);
            if (tip > 0) pay.Lines.Add(("Tip for neat work and good service", tip));

            pay.Xp = 100 + (firstTry ? 50 : 0) + (power != null && power.Safe || job.IsRoughJob ? 25 : 0);
            pay.SkillPoints = 1;
            PayAccount(pay);

            Money += pay.Total;
            Xp += pay.Xp;
            SkillPoints += pay.SkillPoints;
            JobsDone++;
            if (firstTry) CleanPasses++;
            Fatigue.NewDay();
            return pay;
        }

        /// <summary>Pay for a service call: the call fee, a bonus for tracking the problem down with your meter instead of
        /// guessing, and the usual tips. No materials and no inspector.</summary>
        public JobPayout CompleteRepair(Job job, bool diagnosed, bool noZaps, int minutes)
        {
            var pay = new JobPayout();
            pay.Lines.Add(("Service call fee from the homeowner", job.Fee));
            if (diagnosed) pay.Lines.Add(("Found it with your meter (no guessing)", 40));
            if (minutes <= 45) pay.Lines.Add(("Fixed in under 45 minutes", 25));
            int tip = 10 * Level(Skill.CustomerRelations) + 5 * Level(Skill.Troubleshooting);
            if (tip > 0) pay.Lines.Add(("Tip from a happy homeowner", tip));

            pay.Xp = 100 + (diagnosed ? 50 : 0) + (noZaps ? 25 : 0);
            pay.SkillPoints = 1;
            PayAccount(pay);

            Money += pay.Total;
            Xp += pay.Xp;
            SkillPoints += pay.SkillPoints;
            JobsDone++;
            Fatigue.NewDay();
            return pay;
        }

        public static string SkillName(Skill s) => s switch
        {
            Skill.CodeKnowledge => "Code knowledge",
            Skill.Workmanship => "Workmanship",
            Skill.Speed => "Speed",
            Skill.Troubleshooting => "Troubleshooting",
            Skill.Safety => "Safety",
            Skill.Estimating => "Estimating",
            _ => "Customer relations",
        };

        public static string SkillEffect(Skill s) => s switch
        {
            Skill.CodeKnowledge => "Level 2: self-check your work against the code before calling the inspector.",
            Skill.Workmanship => "Fewer fumbles, bigger tips for neat work.",
            Skill.Speed => "Each task takes 8% less time per level.",
            Skill.Troubleshooting => "Level 2: your meter tells you what a reading means (apprentices get this free). Unlocks the clamp meter.",
            Skill.Safety => "Stamina: work drains 8% less energy per level.",
            Skill.Estimating => "5% off supply house prices per level.",
            _ => "Bigger tips from homeowners.",
        };

        // ---- save and load (simple key=value text, no Unity needed) ----

        public string Serialize()
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("money=").Append(Money).Append('\n');
            sb.Append("xp=").Append(Xp).Append('\n');
            sb.Append("rank=").Append((int)Rank).Append('\n');
            sb.Append("points=").Append(SkillPoints).Append('\n');
            sb.Append("jobs=").Append(JobsDone).Append('\n');
            sb.Append("clean=").Append(CleanPasses).Append('\n');
            sb.Append("skills=").Append(string.Join(",", Skills)).Append('\n');
            sb.Append("tools=").Append(string.Join(",", Tools)).Append('\n');
            sb.Append("pouches=").Append(Fatigue.PouchesInTin).Append('\n');
            sb.Append("energy=").Append(Fatigue.Energy.ToString(inv)).Append('\n');
            sb.Append("truck=").Append(Truck.Serialize()).Append('\n');
            sb.Append("truckup=").Append(string.Join(",", Truck.Upgrades)).Append('\n');
            sb.Append("account=").Append(Account).Append('\n');
            sb.Append("devkit=").Append(DeviceKit ? 1 : 0).Append('\n');
            sb.Append("roughkit=").Append(RoughKit ? 1 : 0).Append('\n');
            return sb.ToString();
        }

        public static Profile Deserialize(string text)
        {
            var p = new Profile();
            if (string.IsNullOrEmpty(text)) return p;
            p.DeviceKit = false;
            p.RoughKit = false;
            bool sawTruck = false;
            foreach (var line in text.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                int.TryParse(v, out int n);
                switch (k)
                {
                    case "money": p.Money = n; break;
                    case "xp": p.Xp = n; break;
                    case "rank": p.Rank = (Rank)Math.Max(0, Math.Min(3, n)); break;
                    case "points": p.SkillPoints = n; break;
                    case "jobs": p.JobsDone = n; break;
                    case "clean": p.CleanPasses = n; break;
                    case "skills":
                        var parts = v.Split(',');
                        for (int i = 0; i < Math.Min(parts.Length, p.Skills.Length); i++) int.TryParse(parts[i], out p.Skills[i]);
                        break;
                    case "tools":
                        foreach (var id in v.Split(',')) if (ToolTree.All.Any(t => t.Id == id)) p.Tools.Add(id);
                        break;
                    case "pouches": p.Fatigue.PouchesInTin = n; break;
                    case "energy":
                        if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double e)) p.Fatigue.Energy = e;
                        break;
                    // saves from before v0.3 have no truck line and keep the starter van
                    case "truck": p.Truck.ParseStock(v); sawTruck = true; break;
                    case "devkit": p.DeviceKit = n > 0; break;
                    case "roughkit": p.RoughKit = n > 0; break;
                    case "truckup": p.Truck.ParseUpgrades(v); break;
                    case "account": p.Account = Math.Max(0, n); break;
                }
            }
            // saves from before v0.4: the van gets its device kit once (a save with no truck line has the starter van, kit included)
            if (!sawTruck) { p.DeviceKit = true; p.RoughKit = true; }
            if (!p.DeviceKit) { Truck.AddDeviceKit(p.Truck); p.DeviceKit = true; }
            // saves from before v0.5: the rough-in kit, once
            if (!p.RoughKit) { Truck.AddRoughKit(p.Truck); p.RoughKit = true; }
            return p;
        }
    }

    // ================= rank quiz =================

    public sealed class QuizQuestion
    {
        public string Question;
        public string[] Answers;
        public int Correct;
        public string Section;
    }

    public static class RankQuiz
    {
        public static readonly List<QuizQuestion> Bank = new List<QuizQuestion>
        {
            Q("What is the largest breaker allowed on 14 AWG copper?", new[] { "15 A", "20 A", "30 A" }, 0, "240.4(D)"),
            Q("What is the largest breaker allowed on 12 AWG copper?", new[] { "15 A", "20 A", "25 A" }, 1, "240.4(D)"),
            Q("Which protection does a bedroom circuit need?", new[] { "GFCI", "AFCI", "None" }, 1, "210.12"),
            Q("Which protection do garage receptacles need?", new[] { "AFCI", "GFCI", "None" }, 1, "210.8(A)"),
            Q("In a panel fed from an outdoor service disconnect, the bonding screw is:", new[] { "Installed", "Removed", "Optional" }, 1, "250.24(A)(5)"),
            Q("How many neutrals may share one neutral bar terminal?", new[] { "One", "Two", "Three" }, 0, "408.41"),
            Q("Terminal screws must be tightened:", new[] { "As tight as possible", "To the label torque with a calibrated tool", "Hand tight" }, 1, "110.14(D)"),
            Q("NM cable entering a panel must be:", new[] { "Taped", "Secured with a listed connector or clamp", "Left loose" }, 1, "312.5(C)"),
            Q("Where are neutral and ground bonded together?", new[] { "At every panel", "Only at the service disconnect", "At each outlet" }, 1, "250.24"),
        };

        static QuizQuestion Q(string q, string[] a, int c, string s) => new QuizQuestion { Question = q, Answers = a, Correct = c, Section = s };

        /// <summary>Picks n questions; the journeyman and master quizzes draw different sets.</summary>
        public static List<QuizQuestion> Draw(int n, int seed)
        {
            var rng = new Random(seed);
            return Bank.OrderBy(_ => rng.Next()).Take(n).ToList();
        }
    }
}
