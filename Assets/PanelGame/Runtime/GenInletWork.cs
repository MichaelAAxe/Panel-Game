// v1.9: the portable generator inlet job. The inlet box stands in beside the panel; the interlock kit sits in its
// package by it until you click it onto the dead front, where its slide plate keeps the main and the generator breaker
// (top spaces on one side) from being ON together. The power test runs on the generator: main OFF, generator breaker ON.
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        GameObject interlockPlate, interlockKitBox;

        bool GenJob => job != null && job.Kind == CircuitKind.GenInlet && !job.IsRepair && job.Box == null;

        /// <summary>The kit is on and the generator breaker sits under its plate.</summary>
        bool Interlocked
        {
            get
            {
                var s = job.NewBreakerSlot;
                return GenJob && job.Panel.InterlockInstalled && s != null && (s.Index - 1) / 2 == 0 && (s.Index - 1) % 2 == job.Panel.InterlockSide;
            }
        }

        void BuildGenInlet()
        {
            var size = new Vector3(0.12f, 0.16f, 0.07f);
            var g = BuildBoxDevice("Generator inlet", new Vector3(0.42f, 0.02f, 0.0f), size, new Color(0.58f, 0.6f, 0.62f),
                "To the generator power inlet outside (30 A, L14-30)", "Generator power inlet box (30 A, 125/250 V): your circuit ends here (put your meter on it)");
            NoCollider(Disk("Inlet", new Vector3(0, -0.01f, -size.z / 2f - 0.01f), 0.06f, 0.02f, M.Black, g));
            Print(g, "POWER INLET  30 A  125/250 V", new Vector3(0, size.y / 2f - 0.045f, -size.z / 2f - 0.003f), 0.007f, new Color(0.1f, 0.1f, 0.12f), TextAnchor.MiddleCenter, size.x * 0.9f);

            // the kit in its package, below the inlet stand-in, until it goes on the panel
            interlockKitBox = Box("Interlock kit", new Vector3(0.42f, -0.16f, 0.0f), new Vector3(0.1f, 0.07f, 0.03f), PanelArt.Mat(new Color(0.72f, 0.6f, 0.42f), 0f, 0.3f));
            Print(interlockKitBox.transform, "IRONSIDE INTERLOCK KIT", new Vector3(0, 0, -0.016f), 0.007f, new Color(0.15f, 0.12f, 0.1f), TextAnchor.MiddleCenter, 0.09f);
            MakeClickable(interlockKitBox, "interlock", "Ironside interlock kit for this panel: click to mount it on the dead front by the main");
            worldLabels.Add((new Vector3(0.42f, -0.215f, -0.06f), "Interlock kit"));

            // the slide plate and the breaker retainer, on the dead front between the main and the top spaces
            interlockPlate = new GameObject("Interlock plate");
            interlockPlate.transform.SetParent(root, false);
            var steel = PanelArt.Mat(new Color(0.7f, 0.71f, 0.72f), 0.75f, 0.55f);
            NoCollider(Box("Slide plate", Vector3.zero, new Vector3(0.062f, 0.034f, 0.003f), steel, interlockPlate.transform));   // no collider: the levers behind it stay clickable
            NoCollider(Box("Slot", new Vector3(0, 0.002f, -0.002f), new Vector3(0.006f, 0.022f, 0.001f), M.SlotDark, interlockPlate.transform));
            NoCollider(Disk("Guide screw", new Vector3(-0.022f, 0, -0.003f), 0.007f, 0.003f, M.Screw, interlockPlate.transform));
            NoCollider(Disk("Guide screw", new Vector3(0.022f, 0, -0.003f), 0.007f, 0.003f, M.Screw, interlockPlate.transform));
            NoCollider(Box("Retainer", new Vector3(0, -0.03f, -0.001f), new Vector3(0.05f, 0.006f, 0.004f), steel, interlockPlate.transform));
            Print(interlockPlate.transform, "GEN", new Vector3(0, -0.009f, -0.0025f), 0.006f, new Color(0.6f, 0.08f, 0.06f), TextAnchor.MiddleCenter, 0.05f);
            RefreshInterlock();
        }

        void RefreshInterlock()
        {
            if (interlockPlate == null) return;
            bool on = job.Panel.InterlockInstalled;
            interlockPlate.SetActive(on);
            if (interlockKitBox != null) interlockKitBox.SetActive(!on);
            if (!on) return;
            float sx = job.Panel.InterlockSide == 0 ? -1f : 1f;
            // the plate slides down over the generator breaker's handle while the main is ON, and up out of its way when the main is OFF
            interlockPlate.transform.localPosition = new Vector3(sx * 0.034f, powered ? 0.226f : 0.238f, -0.068f);
        }

        void ToggleInterlock()
        {
            if (lastPayout != null) { Say("This job's done."); return; }
            var p = job.Panel;
            if (!p.InterlockInstalled)
            {
                var s = job.NewBreakerSlot;
                p.InterlockSide = p.OpenTopSide >= 0 ? p.OpenTopSide : s != null ? (s.Index - 1) % 2 : 1;   // this panel's kit fits the side with the open top spaces
                if (powered && NewCircuitOn && s != null && (s.Index - 1) / 2 == 0)
                {
                    Say("Turn the main or your generator breaker OFF first: the plate can't go on with both handles ON.");
                    return;
                }
                p.InterlockInstalled = true;
                string side = p.InterlockSide == 0 ? "left" : "right";
                Say($"Interlock kit mounted on the dead front, on the {side} beside the main: the slide plate covers the top {side} spaces, and the retainer bolts the backfed breaker there to the panel. " +
                    (s == null ? $"Your 2-pole generator breaker goes in those top {side} spaces." : (s.Index - 1) / 2 == 0 && (s.Index - 1) % 2 == p.InterlockSide ? "Your generator breaker is right under it." : $"Your breaker isn't under it: move it to the top {side} spaces."));
            }
            RefreshInterlock();
            ClearIfChanged();
        }

        /// <summary>Flipping the main or the generator breaker ON with the other one ON. Returns true if it's blocked.</summary>
        bool InterlockStops(bool flippingMain)
        {
            if (!GenJob) return false;
            bool otherOn = flippingMain ? NewCircuitOn : powered;
            if (!otherOn) return false;
            if (Interlocked)
            {
                Say(flippingMain
                    ? "The interlock plate is up beside your generator breaker, and the main can't come ON while that breaker is ON. Turn the generator breaker OFF first."
                    : "The interlock plate is down over your generator breaker's handle while the main is ON. Turn the main OFF (the plate slides up), then the generator breaker ON.");
                return true;
            }
            return false;
        }

        /// <summary>Both ON with nothing to stop it: on a real outage the generator would backfeed the utility.</summary>
        string BackfeedWarning => "WARNING: the main and the generator breaker are both ON, and nothing stops it. With the generator running, it would push power back out the service to the transformer on the pole and into a lineman's hands. That's what the interlock kit is for.";

        string GenBlocker()
        {
            if (powered) return "Generator test: turn the main OFF (the utility's out), then your generator breaker ON. The generator is plugged into the inlet and running.";
            var st = StateOf(job.NewBreakerSlot);
            if (st == LeverState.Tripped) return "Your generator breaker is tripped: click its lever to push it OFF, then click it again for ON.";
            if (st != LeverState.On) return "Turn your generator breaker ON: the generator is plugged into the inlet and running.";
            if (lastPower == null) return "Flip your generator breaker OFF and back ON to run the generator test again.";
            if (!lastPower.Satisfied) return WhyNotSatisfied(lastPower);
            return null;
        }
    }
}
