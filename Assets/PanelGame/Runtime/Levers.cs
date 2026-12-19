// Working breaker levers: the main and every branch breaker are flipped by hand in the scene.
// The main starts ON (the house is live); turn it off before working in the panel.
// A tripped breaker sits in the middle and resets by pushing it to OFF, then back ON.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        enum LeverState { On, Off, Tripped }

        /// <summary>Click target on a branch breaker's lever.</summary>
        sealed class LeverRef { public BreakerSlot Slot; }

        readonly Dictionary<BreakerSlot, LeverState> levers = new Dictionary<BreakerSlot, LeverState>();
        readonly Dictionary<BreakerSlot, Clickable> leverClicks = new Dictionary<BreakerSlot, Clickable>();
        Transform mainHandle;
        Clickable mainClick;
        const float MainHandleY = 0.282f;

        LeverState StateOf(BreakerSlot s) => levers.TryGetValue(s.Primary, out var v) ? v : LeverState.Off;

        /// <summary>The handle you see for this breaker: the wide one on a 2-pole breaker.</summary>
        Transform ActiveHandle(BreakerSlot s)
        {
            s = s.Primary;
            return s.SecondPole != null && twoPoleHandles.TryGetValue(s, out var t) ? t : breakerHandles[s];
        }

        bool NewCircuitOn => job.NewBreakerSlot != null && StateOf(job.NewBreakerSlot) == LeverState.On;

        /// <summary>Existing circuits come in ON, like a lived-in house.</summary>
        void ResetLevers()
        {
            levers.Clear();
            foreach (var s in job.Panel.Slots)
                if (s.Breaker != null && s.PrimaryPole == null) levers[s] = LeverState.On;
        }

        string ServiceSideNote => job.Panel.IsServiceEquipment
            ? "The lugs feeding the main are still live from the utility."
            : "The feeder lugs above the main are still live unless the outdoor disconnect is off.";

        void FlipMain()
        {
            held = null;
            if (!powered && InterlockStops(true)) return;
            powered = !powered;
            if (powered && GenJob && NewCircuitOn)
            {
                lastPower = null;
                Say(BackfeedWarning);
            }
            else if (!powered && GenJob && NewCircuitOn)
            {
                RunDay();   // the utility's off the bus: the generator carries the house
            }
            else if (powered)
            {
                if (NewCircuitOn) RunDay();
                else
                {
                    lastPower = null;
                    Say("Main breaker ON. The panel is live." + (job.NewBreakerSlot == null ? "" : " Your new breaker is still off: flip it on to run the day."));
                }
            }
            else
            {
                lastPower = null;
                Say("Main breaker OFF. The bus and branch circuits are dead, safe to work. " + ServiceSideNote);
            }
            RefreshVisuals();
            CheckRepairAfterPower();
        }

        void FlipLever(BreakerSlot s)
        {
            held = null;
            s = s.Primary;
            var st = StateOf(s);
            bool ours = !s.Preexisting;
            string name = ours ? "Your breaker" : $"The \"{s.ExistingLabel}\" breaker";
            switch (st)
            {
                case LeverState.Tripped:
                    levers[s] = LeverState.Off;
                    lastPower = null;
                    Say($"{name} was tripped. You pushed the lever hard to OFF to reset it. Now flip it ON.");
                    break;
                case LeverState.On:
                    levers[s] = LeverState.Off;
                    if (ours) lastPower = null;
                    Say($"{name} is OFF.");
                    break;
                default:
                    if (ours && GenJob)
                    {
                        // the generator breaker: blocked by the interlock with the main ON; otherwise the generator test
                        if (powered && InterlockStops(false)) break;
                        levers[s] = LeverState.On;
                        if (powered) { lastPower = null; Say(BackfeedWarning); }
                        else RunDay();
                        break;
                    }
                    levers[s] = LeverState.On;
                    if (ours && powered) RunDay();
                    else Say($"{name} is ON." + (powered ? "" : " The main is off, so nothing is live yet."));
                    break;
            }
            RefreshVisuals();
            CheckRepairAfterPower();
        }

        /// <summary>The panel is live and the new circuit is on: run the owner's day on it.</summary>
        void RunDay()
        {
            lastPower = Simulator.Energize(job, LiveState());
            powerPrint = JobFingerprint(false);
            if (lastPower.BreakerTripped && !lastPower.ResetAfterOverload)
            {
                levers[job.NewBreakerSlot] = LeverState.Tripped;
                Say("Your breaker TRIPPED. Turn the main off, find the problem, then reset the breaker: push it to OFF, then ON.");
            }
            else if (!lastPower.Safe) Say("Power's on. Something is wrong: press Tab and read the log on the right.");
            else if (!lastPower.Satisfied) Say("Power's on and nothing is dangerous, but: " + WhyNotSatisfied(lastPower));
            else Say(approved ? "Power's on. The day runs safely. Press F (or the green button) to finish the job and get paid."
                              : "Power's on. The day runs safely. Now call the inspector (I) to sign off, then finish the job.");
        }

        /// <summary>Lever visuals and tooltips. ON tilts toward the center bus, OFF tilts out, TRIPPED sits in the middle.</summary>
        void RefreshLevers()
        {
            foreach (var kv in breakerHandles)
            {
                var slot = kv.Key;
                bool two = slot.SecondPole != null;
                if (twoPoleHandles.TryGetValue(slot, out var wide)) wide.gameObject.SetActive(two);
                // a single handle shows only on a single-pole breaker
                kv.Value.gameObject.SetActive(slot.Breaker != null && !two && slot.PrimaryPole == null);
                if (slot.Breaker == null || slot.PrimaryPole != null) continue;
                var st = StateOf(slot);
                var h = two ? wide : kv.Value;
                bool left = h.localPosition.x < 0;
                float faceX = (left ? -SlotX : SlotX) + (left ? 0.012f : -0.012f);
                float toward = left ? 1f : -1f;   // toward the bus
                float dx = st == LeverState.On ? 0.003f * toward : st == LeverState.Off ? -0.003f * toward : 0f;
                h.localPosition = new Vector3(faceX + dx, h.localPosition.y, h.localPosition.z);
                float tilt = st == LeverState.Tripped ? 0f : 18f * (st == LeverState.On ? -toward : toward);
                h.localRotation = Quaternion.Euler(0f, tilt, 0f);
                var clicks = two ? twoPoleClicks : leverClicks;
                if (clicks.TryGetValue(slot, out var c))
                    c.Tooltip = (two ? "2-pole breaker" : "Breaker") + $" lever, space {slot.Index}: " + (st == LeverState.On ? "ON (click to turn off)" : st == LeverState.Off ? "OFF (click to turn on)" : "TRIPPED (click to reset to off)");
            }
            if (mainHandle != null)
            {
                var p = mainHandle.localPosition;
                mainHandle.localPosition = new Vector3(p.x, MainHandleY + (powered ? 0.007f : -0.007f), p.z);
                mainClick.Tooltip = "Main breaker lever: " + (powered ? "ON (click to turn off before you work)" : "OFF (click to turn on)");
            }
        }

        void DrawLeverStatus()
        {
            GUILayout.Label("<b>Breakers</b>  (click a lever in the panel to flip it)", wrap);
            GUILayout.Label(powered ? "Main: ON. The panel is live." : "Main: OFF. Safe to work.", powered ? danger : good);
            if (job.IsRepair)
            {
                var off = job.Panel.Slots.Where(x => x.Breaker != null && x.PrimaryPole == null && StateOf(x) != LeverState.On).ToList();
                GUILayout.Label(off.Count == 0 ? "House breakers: all ON." : "OFF or tripped: " + string.Join(", ", off.Select(x => $"\"{x.ExistingLabel}\" ({x.Index})")),
                    off.Count == 0 ? small : warn);
                return;
            }
            var s = job.NewBreakerSlot;
            if (s == null) GUILayout.Label("Your breaker: not installed", small);
            else
            {
                var st = StateOf(s);
                GUILayout.Label($"Your breaker (space {s.Index}): " + (st == LeverState.On ? "ON" : st == LeverState.Off ? "OFF" : "TRIPPED: push to OFF, then ON"),
                    st == LeverState.Tripped ? danger : st == LeverState.On ? good : small);
            }
        }
    }
}
