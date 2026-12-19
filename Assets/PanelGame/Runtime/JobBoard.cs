// v1.8: the work order board (N). Skip the job in front of you and cycle until one you want comes up, and pick which
// kinds of work the dispatcher sends you. Recent kinds of job are held back so they don't repeat back to back.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        enum JobGroup { NewCircuit, ServiceCall, DeviceWork, BigJob, RoughIn }

        static readonly (JobGroup group, string name, string hint)[] JobGroups =
        {
            (JobGroup.NewCircuit, "New circuits", "Bedrooms, kitchens, appliances, EV chargers, HVAC, pumps"),
            (JobGroup.ServiceCall, "Service calls", "Troubleshooting: dead outlets, loose neutrals, tripped GFCIs"),
            (JobGroup.DeviceWork, "Device work", "Receptacles, GFCIs, dimmers, disconnects, doorbells"),
            (JobGroup.BigJob, "Big jobs", "Standby generators, meter sockets, subpanel swaps"),
            (JobGroup.RoughIn, "Rough-in", "Wiring the open-framed bonus room"),
        };

        bool boardOpen;
        int jobsSkipped;
        bool skipNow;
        readonly List<string> recentScenarios = new List<string>();
        const string GroupsPref = "mes.jobgroups";

        static JobGroup GroupOf(string scenario)
        {
            if (!System.Enum.TryParse(scenario, out Levels.Scenario sc)) return JobGroup.NewCircuit;
            if (Levels.IsRepair(sc)) return JobGroup.ServiceCall;
            if (Levels.IsRough(sc)) return JobGroup.RoughIn;
            if (sc == Levels.Scenario.Generator || sc == Levels.Scenario.Service || sc == Levels.Scenario.Subpanel) return JobGroup.BigJob;
            if (Levels.IsDevice(sc)) return JobGroup.DeviceWork;
            return JobGroup.NewCircuit;
        }

        /// <summary>Which kinds of work you take (all of them unless you turned some off on the board).</summary>
        bool GroupOn(JobGroup g) => (PlayerPrefs.GetInt(GroupsPref, 0) & (1 << (int)g)) == 0;

        void SetGroup(JobGroup g, bool on)
        {
            int mask = PlayerPrefs.GetInt(GroupsPref, 0);
            mask = on ? mask & ~(1 << (int)g) : mask | (1 << (int)g);
            // never let every kind be turned off
            if (JobGroups.All(x => (mask & (1 << (int)x.group)) != 0)) return;
            PlayerPrefs.SetInt(GroupsPref, mask);
            PlayerPrefs.Save();
        }

        /// <summary>The next work order: one of the kinds you take, and not one of the last few kinds you saw.</summary>
        Job PickJob()
        {
            Job fallback = null;
            for (int k = 0; k < 400; k++)
            {
                var j = Levels.Scrambled(edition, jobSeed + k * 104729, null, jobAvoid);
                if (!GroupOn(GroupOf(j.Scenario))) continue;
                fallback = fallback ?? j;
                if (recentScenarios.Contains(j.Scenario) && k < 300) continue;
                return j;
            }
            return fallback ?? Levels.Scrambled(edition, jobSeed, null, jobAvoid);
        }

        void RememberScenario(string sc)
        {
            recentScenarios.Remove(sc);
            recentScenarios.Add(sc);
            while (recentScenarios.Count > 4) recentScenarios.RemoveAt(0);
        }

        void SkipJob()
        {
            jobsSkipped++;
            NewJob();
            Say($"Skipped. New work order: {job.Title}. Press N for the board again.");
        }

        void DrawJobBoard(float vw)
        {
            var rect = new Rect(vw / 2 - 330, 90, 660, 560);
            GUI.Box(rect, "");
            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, rect.height - 24));
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Work order board</b>", title);
            if (GUILayout.Button("Close", GUILayout.Width(80))) boardOpen = false;
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.Label($"<b>Now:</b> {job.Title}", wrap);
            GUILayout.Label($"At {job.Customer}' house. " + (job.IsRepair ? job.Complaint : job.WorkOrder), small);
            GUILayout.Space(8);
            var old = GUI.color; GUI.color = new Color(1f, 0.85f, 0.5f);
            if (GUILayout.Button("Skip this one: give me a different work order", GUILayout.Height(36))) skipNow = true;
            GUI.color = old;
            GUILayout.Label("Skipping costs nothing. Whatever you brought in goes back on the van, and the next job is a different kind from the last few.", small);
            if (jobsSkipped > 0) GUILayout.Label($"Skipped so far: {jobsSkipped}", small);
            GUILayout.Space(10);
            GUILayout.Label("<b>Send me these kinds of work</b>", wrap);
            foreach (var (g, name, hint) in JobGroups)
            {
                GUILayout.BeginHorizontal();
                bool on = GroupOn(g);
                bool now = GUILayout.Toggle(on, " " + name, GUILayout.Width(170));
                if (now != on) SetGroup(g, now);
                GUILayout.Label(hint, small);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("At least one kind stays on. Your picks are saved.", small);
            GUILayout.FlexibleSpace();
            GUILayout.Label("N opens and closes this board.", small);
            GUILayout.EndArea();
            // the new job is built after the window is drawn, so its layout never changes mid-event
            if (skipNow) { skipNow = false; SkipJob(); }
        }
    }
}
