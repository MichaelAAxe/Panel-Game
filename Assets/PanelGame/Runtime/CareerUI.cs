// Career in the game: profile save/load, fatigue and Buzz caffeine pouches, payday, the career screen
// (skills, tool tree, rank quiz) and the test meters.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;
using Grid = PanelGame.Core.Grid;   // not UnityEngine.Grid

namespace PanelGame
{
    public sealed partial class GameController
    {
        const string SaveKey = "PanelGame.Profile";

        Profile profile;
        int inspectionCalls;
        bool approved;          // inspector passed and nothing changed since
        string approvedPrint, powerPrint;   // the state of the work when the inspector signed off / the day ran

        /// <summary>Everything about your work that the inspector or the power test cares about.</summary>
        /// <param name="withLabel">false for the power test: the directory label doesn't change how the circuit runs.</param>
        string JobFingerprint(bool withLabel = true)
        {
            var sb = new System.Text.StringBuilder();
            var nb = job.NewBreakerSlot;
            sb.Append(edition).Append('|').Append(job.Panel.BondingScrewInstalled).Append('|').Append(nb?.Index).Append(nb?.Breaker.Id).Append('|')
              .Append(job.Cable.Def.Id).Append(job.CableRun).Append(job.Cable.ConnectorInstalled).Append(job.Cable.ConnectorKind).Append(job.Cable.ConnectorLarge).Append('|')
              .Append(withLabel ? job.DirectoryLabel : "").Append('|').Append(job.ChargerSetting).Append('|');
            foreach (var c in job.Cable.Conductors)
            {
                var t = c.LandedOn;
                sb.Append(c.Id).Append(':').Append(t?.Id).Append(t != null && t.Torqued ? "T" : t != null && t.Snug ? "S" : "").Append(c.Reidentified ? "R" : "").Append(c.Capped ? "C" : "").Append(';');
            }
            sb.Append(BoxFingerprint());
            sb.Append(RoughFingerprint());
            return sb.ToString();
        }
        bool firstTry;
        JobPayout lastPayout;
        string payoutRankNote;
        Vector2 paydayScroll;

        enum CareerTab { Skills, Tools, Rank }
        bool careerOpen;
        CareerTab careerTab;
        Vector2 careerScroll;
        List<QuizQuestion> quiz;
        int[] quizAnswers;
        string quizResult;

        // ================= save and load =================

        void LoadProfile()
        {
            profile = Profile.Deserialize(PlayerPrefs.GetString(SaveKey, ""));
        }

        void SaveProfile()
        {
            PlayerPrefs.SetString(SaveKey, profile.Serialize());
            PlayerPrefs.Save();
        }

        void OnApplicationQuit() { if (profile != null) SaveProfile(); }

        // ================= fatigue =================

        /// <summary>Spends energy and time on a task. Returns false (and says so) if tired hands fumbled it.</summary>
        /// <param name="live">Is what you're working on live? Default: the panel (the main is ON).</param>
        /// <param name="slip">What a slip touches when it's live.</param>
        bool Work(WorkAction a, bool? live = null, string slip = null)
        {
            if (profile.Fatigue.Work(a, profile)) return true;
            // a slip in a live panel can find the bus; insulated screwdrivers save you on screw work
            bool screw = a == WorkAction.Torque || a == WorkAction.Snug || a == WorkAction.BondScrew;
            bool risky = screw || a == WorkAction.LandWire || a == WorkAction.InstallBreaker || a == WorkAction.RemoveBreaker;
            if ((live ?? powered) && risky && !(screw && Insulated)) { Zap(slip ?? "You slipped and touched the live bus."); return false; }
            Say(a switch
            {
                WorkAction.Torque or WorkAction.Snug or WorkAction.BondScrew => "Your hands slipped and the screwdriver jumped out of the screw. Try again.",
                WorkAction.LandWire => "You fumbled the wire and it missed the terminal. Try again.",
                WorkAction.InstallBreaker => "The breaker didn't seat on the stab. Try again.",
                WorkAction.PullCable => "The cable kinked at the knockout. Try again.",
                _ => "Your tired hands fumbled that. Try again.",
            } + (profile.Fatigue.Energy < 30 ? " You're worn out: pop a Buzz pouch or take a break." : profile.Fatigue.Jittery ? " Too much caffeine: your hands are jittery." : ""));
            return false;
        }

        // ================= working live =================

        int zaps;
        float zapTime = -10f;
        bool inspectionXpGiven;

        /// <summary>XP for a passed inspection, once per job: 100 on the first call, 50 after red tags.</summary>
        string AwardInspectionXp()
        {
            if (inspectionXpGiven) return "";
            inspectionXpGiven = true;
            int xp = firstTry ? 100 : 50;
            profile.Xp += xp;
            SaveProfile();
            return $" +{xp} XP" + (firstTry ? " (first try)" : "") + "." +
                (profile.NextRank.HasValue && profile.MeetsRankRequirement() ? $" You qualify for {profile.NextRank}: open Career > Rank." : "");
        }
        const int ZapCost = 40;
        bool Insulated => profile.Has("kestrel-insulated");

        /// <summary>A breaker terminal is live when the solved wiring puts voltage on it (main and that breaker ON).</summary>
        bool IsLiveLug(Terminal t) => t.Kind == TerminalKind.BreakerLug && System.Math.Abs(Power.V(Grid.LugNode(t))) > 40;

        void Zap(string what)
        {
            zaps++;
            zapTime = Time.time;
            profile.Fatigue.Energy = System.Math.Max(0, profile.Fatigue.Energy - 30);   // a jolt takes it out of you
            SaveProfile();
            Say($"ZAP! {what} -30 energy, and ${ZapCost} off your pay for first aid and lost time." +
                (Insulated ? "" : " Insulated screwdrivers (tool tree) protect you on screw work.") + " Turning the main off is safest.");
        }

        void PopPouch()
        {
            double gain = profile.Fatigue.PopPouch();
            if (gain < 0) { Say("Your tin of Buzz pouches is empty. Buy another tin."); return; }
            Say($"Popped a Buzz caffeine pouch: +{gain:0} energy." + (profile.Fatigue.Jittery ? " That's a lot of caffeine today: fine work gets jittery." : ""));
            SaveProfile();
        }

        // ================= HUD =================

        void DrawCareerHud()
        {
            var f = profile.Fatigue;
            GUILayout.Label($"<b>{profile.Rank}</b>   ${profile.Money}   {profile.Xp} XP   Job clock {f.Minutes} min", wrap);

            // energy bar
            var r = GUILayoutUtility.GetRect(10, 18, GUILayout.ExpandWidth(true));
            GUI.Box(r, "");
            var fill = new Rect(r.x + 2, r.y + 2, (r.width - 4) * (float)(f.Energy / 100.0), r.height - 4);
            var col = f.Energy > 60 ? new Color(0.3f, 0.8f, 0.35f) : f.Energy > 30 ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.95f, 0.3f, 0.25f);
            var old = GUI.color; GUI.color = col; GUI.DrawTexture(fill, Texture2D.whiteTexture); GUI.color = old;
            GUI.Label(new Rect(r.x + 6, r.y, r.width, r.height), $"Energy {f.Energy:0}%  ({f.Level}{(f.Jittery ? ", jittery" : "")})", small);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"Buzz pouch ({f.PouchesInTin})")) PopPouch();
            if (GUILayout.Button("Water break")) { f.WaterBreak(); Say("Water break: +20 energy, 10 minutes."); }
            GUI.enabled = !f.LunchTaken;
            if (GUILayout.Button("Lunch")) { f.Lunch(); Say("Lunch: +45 energy, 30 minutes."); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"Buy Buzz tin (${Fatigue.TinPrice})")) { Say(profile.BuyTin() ? "Bought a tin of 15 Buzz pouches." : "Not enough money for a tin."); SaveProfile(); }
            if (GUILayout.Button(profile.SkillPoints > 0 ? $"Career ({profile.SkillPoints} pts)" : "Career")) { careerOpen = true; }
            GUILayout.EndHorizontal();
        }

        // ================= job flow =================

        void ResetJobState()
        {
            inspectionCalls = 0;
            zaps = 0;
            inspectionXpGiven = false;
            approved = false;
            firstTry = false;
            lastPayout = null;
        }

        bool CanFinish => job.IsRepair ? lastPayout == null && RepairBlocker() == null
            : job.IsRoughJob ? lastPayout == null && RoughBlocker() == null
            : job.IsDeviceJob ? lastPayout == null && DeviceBlocker() == null
            : GenJob ? lastPayout == null && approved && !powered && NewCircuitOn && lastPower != null && lastPower.Satisfied   // tested on the generator
            : lastPayout == null && approved && powered && NewCircuitOn && lastPower != null && lastPower.Satisfied;

        /// <summary>The next thing to do before you can finish and get paid, or null when you can finish now.</summary>
        string FinishBlocker()
        {
            if (job.IsRepair) return RepairBlocker();
            if (job.IsRoughJob) return RoughBlocker();
            if (job.IsDeviceJob) return DeviceBlocker();
            if (lastPayout != null) return "You've been paid for this job. Pick the next work order.";
            if (job.NewBreakerSlot == null)
                return tableBreakers.Count == 0 ? "Bring a breaker in from your van in the driveway: click the van, or press T beside it." : "Install your new breaker in the panel.";
            if (!job.CableRun)
                return tableCables.Count == 0 ? "Bring a coil of cable (and connectors) in from your van in the driveway." : "Pull your cable into the panel and land the wires.";
            if (!approved)
                return lastReport != null && !lastReport.Passed && !lastReportIsSelfCheck
                    ? "Fix the inspector's red tags (press Tab to read them on the right), then call the inspector again (I)."
                    : "Call the inspector (press I) to sign off your work.";
            if (GenJob) return GenBlocker();
            if (!powered) return "Turn the main breaker ON.";
            var st = StateOf(job.NewBreakerSlot);
            if (st == LeverState.Tripped) return "Your breaker is tripped: click its lever to push it OFF, then click it again for ON.";
            if (st != LeverState.On) return "Turn your new breaker ON to run the day.";
            if (lastPower == null) return "Flip your breaker OFF and back ON to run the day again.";
            if (!lastPower.Satisfied) return WhyNotSatisfied(lastPower);
            return null;
        }

        string WhyNotSatisfied(EnergizeResult p)
        {
            if (!p.Safe) return "The power test found a hazard. Press Tab and read the log on the right, fix it, and call the inspector again.";
            if (p.BreakerTripped && !p.ResetAfterOverload) return "Your breaker tripped. Turn the main off, find the problem (press Tab to read the log), then reset your breaker.";
            if (p.CustomerUnhappy && job.Kind == CircuitKind.EvCharger)
                return $"The owner asked for {job.ChargerRequested} A charging, but the charger is set to {job.ChargerSetting} A. Click the charger to change its setting, call the inspector again, then flip your breaker off and on.";
            if (!p.LightOn) return $"The {job.Device} never came on. Press Tab and read the log on the right.";
            return "The power test didn't go the way the work order asked. Press Tab and read the log on the right.";
        }

        void FinishJob()
        {
            if (job.Box != null) RebuildBoxRig();   // counts the connectors you used, so they come off the truck
            lastPayout = job.IsRepair ? profile.CompleteRepair(job, diagnosed, zaps == 0, profile.Fatigue.Minutes)
                       : job.IsRoughJob ? profile.CompleteJob(job, firstTry, null, profile.Fatigue.Minutes)   // no power until trim-out
                       : job.IsDeviceJob ? profile.CompleteJob(job, firstTry, new EnergizeResult { LightOn = true }, profile.Fatigue.Minutes)
                       : profile.CompleteJob(job, firstTry, lastPower, profile.Fatigue.Minutes);
            if (zaps > 0)
            {
                lastPayout.Lines.Add(($"Zapped working live x{zaps} (first aid, lost time)", -ZapCost * zaps));
                profile.Money -= ZapCost * zaps;
            }
            payoutRankNote = profile.MeetsRankRequirement() && profile.NextRank.HasValue
                ? $"You qualify for {profile.NextRank}! Open Career > Rank."
                : profile.NextRank.HasValue ? $"Next rank, {profile.NextRank}: {profile.RankRequirement()}." : "You are at the top rank.";
            SaveProfile();
            RebuildVan();   // what you used came off the shelves
        }

        // ================= career window =================

        void DrawCareerWindow(float vw)
        {
            var rect = new Rect(vw / 2 - 380, 60, 760, 760);
            GUI.Box(rect, "");
            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Career</b>   {profile.Rank}   ${profile.Money}   {profile.Xp} XP   {profile.JobsDone} jobs   Skill points: {profile.SkillPoints}", title);
            if (GUILayout.Button("Close", GUILayout.Width(80))) { careerOpen = false; quiz = null; }
            GUILayout.EndHorizontal();
            careerTab = (CareerTab)GUILayout.Toolbar((int)careerTab, new[] { "Skills", "Tool tree", "Rank" });
            GUILayout.Space(6);
            careerScroll = GUILayout.BeginScrollView(careerScroll);
            switch (careerTab)
            {
                case CareerTab.Skills: SkillsTab(); break;
                case CareerTab.Tools: ToolsTab(); break;
                default: RankTab(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void SkillsTab()
        {
            GUILayout.Label("Earn a skill point for every finished job and every promotion. Max 5 per skill.", small);
            foreach (Skill s in System.Enum.GetValues(typeof(Skill)))
            {
                GUILayout.BeginHorizontal();
                int lvl = profile.Level(s);
                GUILayout.Label($"<b>{Profile.SkillName(s)}</b>  {new string('#', lvl)}{new string('-', Profile.MaxSkill - lvl)}  {lvl}/{Profile.MaxSkill}", wrap, GUILayout.Width(330));
                GUI.enabled = profile.CanRaise(s);
                if (GUILayout.Button("+", GUILayout.Width(32))) { profile.Raise(s); SaveProfile(); }
                GUI.enabled = true;
                GUILayout.Label(Profile.SkillEffect(s), small);
                GUILayout.EndHorizontal();
            }
        }

        void ToolsTab()
        {
            GUILayout.Label("Brands are made up, each styled on a real tool line. New tools go straight onto your tool belt.", small);
            foreach (var kv in ToolTree.BrandStyles) GUILayout.Label($"<b>{kv.Key}</b>: {kv.Value}", small);
            GUILayout.Space(6);
            foreach (ToolBranch b in System.Enum.GetValues(typeof(ToolBranch)))
            {
                GUILayout.Label($"<b>{ToolTree.BranchName(b)}</b>", wrap);
                GUILayout.BeginHorizontal();
                for (int tier = 1; tier <= 3; tier++)
                {
                    var t = ToolTree.All.FirstOrDefault(x => x.Branch == b && x.Tier == tier);
                    GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(232), GUILayout.MinHeight(118));
                    if (t == null) { GUILayout.Label($"Tier {tier}: none", small); GUILayout.EndVertical(); continue; }
                    GUILayout.Label($"<b>Tier {tier}</b>  {t.Name}", small);
                    GUILayout.Label(t.Effect + (t.ActiveInLevel1 ? "" : ""), small);
                    string why = profile.WhyCantBuy(t);
                    if (why == "Owned") GUILayout.Label("Owned", good);
                    else if (why != null) GUILayout.Label(why, warn);
                    else if (GUILayout.Button($"Buy ${t.Price}"))
                    {
                        profile.Buy(t);
                        SaveProfile();
                        RebuildToolBag();
                        Say($"Bought the {t.Name}." + (t.ActiveInLevel1 ? " It's on your tool belt." : " You'll use it in later levels."));
                    }
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
        }

        void RankTab()
        {
            GUILayout.Label($"<b>Current rank: {profile.Rank}</b>", wrap);
            GUILayout.Label("Apprentice -> Journeyman -> Master -> Contractor. Red tags show full hints until you are a journeyman; after that you need Code knowledge 3 to keep them.", small);
            if (!profile.NextRank.HasValue) { GUILayout.Label("You are a contractor: the top rank.", good); }
            else
            {
                GUILayout.Label($"Next: {profile.NextRank}. Needs {profile.RankRequirement()}.", wrap);
                GUILayout.Label($"You have {profile.JobsDone} jobs, {profile.Xp} XP, ${profile.Money}, {profile.CleanPasses} first-time passes.", small);
                if (profile.MeetsRankRequirement())
                {
                    if (!profile.NeedsQuiz)
                    {
                        if (GUILayout.Button($"Become a {profile.NextRank}")) { profile.PromoteIfReady(true); SaveProfile(); Say($"You are now a {profile.Rank}!"); }
                    }
                    else if (quiz == null)
                    {
                        if (GUILayout.Button("Take the code quiz (3 questions, pass with 2)"))
                        {
                            quiz = RankQuiz.Draw(3, System.Environment.TickCount);
                            quizAnswers = new[] { -1, -1, -1 };
                            quizResult = null;
                        }
                    }
                    else DrawQuiz();
                }
            }
            if (quizResult != null) GUILayout.Label(quizResult, wrap);
            GUILayout.Space(20);
            if (GUILayout.Button("Reset career (start over as a new apprentice)", GUILayout.Width(360)))
            {
                profile = new Profile();
                SaveProfile();
                RebuildVan();
                NewJob();
                careerOpen = false;
            }
        }

        void DrawQuiz()
        {
            for (int i = 0; i < quiz.Count; i++)
            {
                GUILayout.Label($"<b>{i + 1}. {quiz[i].Question}</b>", wrap);
                quizAnswers[i] = GUILayout.SelectionGrid(quizAnswers[i], quiz[i].Answers, quiz[i].Answers.Length);
            }
            GUI.enabled = quizAnswers.All(a => a >= 0);
            if (GUILayout.Button("Submit answers"))
            {
                int right = quiz.Select((q, i) => quizAnswers[i] == q.Correct ? 1 : 0).Sum();
                bool pass = right >= 2;
                var review = string.Join("\n", quiz.Select((q, i) => $"{(quizAnswers[i] == q.Correct ? "Right" : "Wrong")}: {q.Question} {q.Answers[q.Correct]} (NEC {q.Section})"));
                if (pass && profile.PromoteIfReady(true)) quizResult = $"Passed {right}/3. You are now a {profile.Rank}! +1 skill point.\n{review}";
                else quizResult = $"{right}/3: not this time. Study the code book and try again.\n{review}";
                quiz = null;
                SaveProfile();
            }
            GUI.enabled = true;
        }

        // ================= payday window =================

        void DrawPayday(float vw)
        {
            var rect = new Rect(vw / 2 - 280, 110, 560, 600);
            GUI.Box(rect, "");
            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            GUILayout.Label(job.IsRepair ? "<b>Call complete: payday</b>" : "<b>Job complete: payday</b>", title);
            paydayScroll = GUILayout.BeginScrollView(paydayScroll, GUILayout.Height(400));
            if (job.IsRepair && !string.IsNullOrEmpty(job.FaultFix)) GUILayout.Label("What was wrong: " + job.FaultFix, small);
            foreach (var (what, dollars) in lastPayout.Lines)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(what, wrap);
                GUILayout.FlexibleSpace();
                GUILayout.Label((dollars < 0 ? "-$" : "$") + Mathf.Abs(dollars), dollars < 0 ? warn : good, GUILayout.Width(80));
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"<b>Total: ${lastPayout.Total}</b>    +{lastPayout.Xp} XP    +{lastPayout.SkillPoints} skill point", wrap);
            GUILayout.Label($"Bank: ${profile.Money}" + (profile.Account > 0 ? $"    Still owed at {SupplyHouse.Name}: ${profile.Account}" : ""), wrap);
            if (lastPayout.Notes.Count > 0)
                GUILayout.Label("<b>Off the truck:</b> " + string.Join(", ", lastPayout.Notes), small);
            var low = profile.Truck.Stock.Keys.Where(profile.Truck.Low).Select(id => SupplyHouse.Get(id)?.Name).Where(n => n != null).ToList();
            if (profile.Truck.Has("bins") && low.Count > 0) GUILayout.Label("Running low: " + string.Join(", ", low), warn);
            GUILayout.Label(payoutRankNote, small);
            GUILayout.EndScrollView();
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restock the truck", GUILayout.Height(32))) { restockFree = true; OpenTruck(TruckTab.Supply); }
            if (GUILayout.Button("Skills and tools", GUILayout.Height(32))) { careerOpen = true; }
            if (GUILayout.Button("Next work order", GUILayout.Height(32))) { NewJob(); }
            GUILayout.EndHorizontal();
            GUILayout.Label("Restocking on the way home is free: no time comes off the next job.", small);
            GUILayout.EndArea();
        }
    }
}
