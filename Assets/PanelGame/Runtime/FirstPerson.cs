// First-person play: walk the garage with WASD, look with the mouse, use things under the crosshair, and wear your
// tools on a tool belt (look down and click one, or press 1-7). Tab frees the cursor for the menus; V switches to the
// old orbit "inspect" camera for close panel work.
//
// Keys come from IMGUI events, so they work with either input system. Mouse look with a locked cursor uses the
// legacy Input Manager when the project has it; otherwise hold the right mouse button and drag to look.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        const bool CanLockLook = true;
#else
        const bool CanLockLook = false;
#endif
        const float EyeY = FloorY + 1.62f;
        const float PlayerRadius = 0.2f;
        static readonly Vector3 PlayerStart = new Vector3(0.05f, EyeY, -0.8f);

        bool walkMode = true;
        bool cursorFree;
        Transform player, belt;
        float fpYaw, fpPitch = 12f, fpFov = 60f;
        bool shiftHeld;
        readonly HashSet<KeyCode> keys = new HashSet<KeyCode>();

        bool WindowOpen => careerOpen || lastPayout != null || truckOpen || boardOpen;
        bool LookLocked => walkMode && CanLockLook && !cursorFree && !WindowOpen;
        bool PanelsShown => !LookLocked;

        // things you can't walk through, as x/z rectangles (min x, min z, max x, max z)
        static readonly Rect[] Obstacles =
        {
            Rect.MinMaxRect(-2.9f, -4f, 1.7f, -2.1f),     // car
            Rect.MinMaxRect(0.33f, -0.63f, 1.23f, -0.13f), // material table
            Rect.MinMaxRect(2.35f, -3.0f, 3f, -1.2f),      // workbench
            Rect.MinMaxRect(1.35f, -0.43f, 2.55f, 0.1f),   // shelves
            Rect.MinMaxRect(-2.8f, -0.68f, -2.2f, 0.1f),   // water heater
            Rect.MinMaxRect(2.5f, -0.55f, 3f, -0.05f),     // trash can
        };

        void InitPlayer()
        {
            player = new GameObject("Player").transform;
            belt = new GameObject("Tool belt").transform;
            belt.SetParent(player, false);
            belt.localPosition = new Vector3(0, -0.62f, 0);
            BuildBeltBody();
            ResetPlayer();
        }

        void ResetPlayer()
        {
            if (house != null) GoTo(Level.Main, PlayerStart, 0f, null);
            player.position = PlayerStart;
            fpYaw = 0f; fpPitch = 12f;
            player.rotation = Quaternion.Euler(0, fpYaw, 0);
        }

        void BuildBeltBody()
        {
            var leather = PanelArt.Mat(new Color(0.36f, 0.22f, 0.12f), 0f, 0.35f);
            var denim = PanelArt.Mat(new Color(0.16f, 0.22f, 0.34f), 0f, 0.2f, true, 3f);
            var hips = Box("Hips", new Vector3(0, -0.13f, -0.02f), new Vector3(0.36f, 0.22f, 0.2f), denim, belt); NoCollider(hips);
            // the strap, in short pieces around the front of the waist
            for (int i = -3; i <= 3; i++)
            {
                float a = i * 25f * Mathf.Deg2Rad;
                var piece = Box("Belt strap", new Vector3(Mathf.Sin(a) * 0.19f, -0.02f, Mathf.Cos(a) * 0.13f - 0.02f), new Vector3(0.09f, 0.05f, 0.012f), leather, belt);
                piece.transform.localRotation = Quaternion.Euler(0, i * 25f, 0);
                NoCollider(piece);
            }
            NoCollider(Box("Buckle", new Vector3(0, -0.02f, 0.115f), new Vector3(0.05f, 0.045f, 0.01f), PanelArt.Mat(new Color(0.75f, 0.7f, 0.5f), 0.9f, 0.6f), belt));
        }

        /// <summary>Where tool k of n sits on the belt: an arc of pouches across the front of your waist.</summary>
        Vector3 BeltSlot(int k, int n)
        {
            float a = Mathf.Lerp(-62f, 62f, n <= 1 ? 0.5f : k / (float)(n - 1)) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * 0.27f, -0.13f, Mathf.Cos(a) * 0.19f + 0.0f);
        }

        void AddPouch(Vector3 at)
        {
            var leather = PanelArt.Mat(new Color(0.42f, 0.27f, 0.15f), 0f, 0.35f);
            var p = Box("Pouch", at + new Vector3(0, 0.06f, 0), new Vector3(0.055f, 0.1f, 0.045f), leather, belt);
            p.transform.localRotation = Quaternion.LookRotation(new Vector3(at.x, 0, at.z));
            NoCollider(p);
        }

        // ================= per frame =================

        void UpdateWalk()
        {
            Cursor.lockState = LookLocked && Application.isFocused ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !LookLocked;
            if (!walkMode || player == null) return;

#if ENABLE_LEGACY_INPUT_MANAGER
            if (LookLocked)
            {
                fpYaw += Input.GetAxisRaw("Mouse X") * 2.2f;
                fpPitch = Mathf.Clamp(fpPitch - Input.GetAxisRaw("Mouse Y") * 2.2f, -80f, 85f);
            }
#endif
            if (WindowOpen || GUIUtility.keyboardControl != 0) return;
            var move = Vector3.zero;
            if (keys.Contains(KeyCode.W) || keys.Contains(KeyCode.UpArrow)) move.z += 1;
            if (keys.Contains(KeyCode.S) || keys.Contains(KeyCode.DownArrow)) move.z -= 1;
            if (keys.Contains(KeyCode.D) || keys.Contains(KeyCode.RightArrow)) move.x += 1;
            if (keys.Contains(KeyCode.A) || keys.Contains(KeyCode.LeftArrow)) move.x -= 1;
            if (onLadder) { move = Vector3.zero; walkVel = Vector3.zero; }   // on the ladder: look around, click; climb down to walk
            // v1.7 feel: you speed up and slow down over a tenth of a second instead of starting and stopping dead
            float dtw = Mathf.Min(Time.deltaTime, 0.05f);
            if (move.sqrMagnitude == 0 && walkVel.sqrMagnitude > 1e-4f)
            {
                walkVel = Vector3.Lerp(walkVel, Vector3.zero, 1f - Mathf.Exp(-dtw * 14f));
                var p0 = player.position;
                var st = walkVel * dtw;
                int n0 = Mathf.Max(1, Mathf.CeilToInt(st.magnitude / 0.04f));
                for (int i = 0; i < n0; i++) p0 = Collide(p0 + st / n0);
                player.position = new Vector3(p0.x, EyeHeight(p0.x, p0.z), p0.z);
            }
            else if (move.sqrMagnitude == 0) walkVel = Vector3.zero;
            if (move.sqrMagnitude > 0)
            {
                // sprint while Shift is held, as long as you like (no stamina). Read the key every frame: the GUI
                // events only report Shift now and then, which gave a burst every couple of seconds
                bool sprint = keys.Contains(KeyCode.LeftShift) || keys.Contains(KeyCode.RightShift);
#if ENABLE_LEGACY_INPUT_MANAGER
                sprint |= Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null) sprint |= kb.shiftKey.isPressed;
#endif
                float speed = (sprint ? 4.2f : 1.5f) * (level == Level.Crawl ? 0.45f : level == Level.Attic ? 0.6f : 1f);
                var want = Quaternion.Euler(0, fpYaw, 0) * move.normalized * speed;
                walkVel = Vector3.Lerp(walkVel, want, 1f - Mathf.Exp(-dtw * 12f));
                walkSprint = sprint;
                var step = walkVel * dtw;
                // small sub-steps, so a sprint at a low frame rate can't jump through a thin wall
                int n = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / 0.04f));
                var p = player.position;
                for (int i = 0; i < n; i++) p = Collide(p + step / n);
                player.position = new Vector3(p.x, EyeHeight(p.x, p.z), p.z);
            }
            player.rotation = Quaternion.Euler(0, fpYaw, 0);
            // keep the belt above the floor when you crouch in the attic or crawl on your belly
            float floor = level == Level.Attic ? AtticFloorY : level == Level.Crawl ? CrawlFloorY : FloorY;
            belt.localPosition = new Vector3(0, -Mathf.Min(0.62f, player.position.y - floor - 0.12f), 0);
        }

        /// <summary>Keeps you out of walls and furniture on the level you're on (house, attic or crawl space).</summary>
        Vector3 Collide(Vector3 p)
        {
            var list = solids[level];
            if (list.Count == 0) list = new List<Rect>(Obstacles);
            for (int pass = 0; pass < 3; pass++)
            foreach (var o in list)
            {
                var r = Rect.MinMaxRect(o.xMin - PlayerRadius, o.yMin - PlayerRadius, o.xMax + PlayerRadius, o.yMax + PlayerRadius);
                if (!r.Contains(new Vector2(p.x, p.z))) continue;
                // push out the shortest way
                float l = p.x - r.xMin, rr = r.xMax - p.x, b = p.z - r.yMin, t = r.yMax - p.z;
                float m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(b, t));
                if (m == l) p.x = r.xMin; else if (m == rr) p.x = r.xMax; else if (m == b) p.z = r.yMin; else p.z = r.yMax;
            }
            return p;
        }

        // v1.7 feel: a gentle head bob and footsteps while you walk, a slightly wider view when you sprint
        Vector3 walkVel;
        bool walkSprint;
        float bobPhase, bobAmount;
        int lastStep;
        AudioSource stepSource;
        static AudioClip[] stepClips;

        void ApplyWalkCamera()
        {
            float spd = new Vector2(walkVel.x, walkVel.z).magnitude;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool bobbing = spd > 0.2f && !onLadder && !WindowOpen;
            bobAmount = Mathf.Lerp(bobAmount, bobbing ? Mathf.Clamp01(spd / 4.2f) * 0.6f + 0.4f : 0f, 1f - Mathf.Exp(-dt * 8f));
            if (bobbing) bobPhase += dt * (walkSprint ? 11.5f : 7.4f);
            float h = level == Level.Main ? 1f : 0.5f;   // stooped in the attic, on your belly in the crawl space: less bob
            var bob = new Vector3(Mathf.Cos(bobPhase) * 0.012f, Mathf.Abs(Mathf.Sin(bobPhase)) * 0.022f - 0.011f, 0f) * bobAmount * h;
            var rot = Quaternion.Euler(fpPitch, fpYaw, Mathf.Cos(bobPhase) * 0.35f * bobAmount * h);
            cam.transform.SetPositionAndRotation(player.position + Quaternion.Euler(0, fpYaw, 0) * bob, rot);
            float fov = fpFov + (walkSprint && spd > 2.5f ? 4f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 10f));
            // a footstep at the bottom of each bob
            int stepNo = Mathf.FloorToInt(bobPhase / Mathf.PI);
            if (bobbing && stepNo != lastStep) Footstep(spd);
            lastStep = stepNo;
        }

        void Footstep(float spd)
        {
            if (stepSource == null)
            {
                stepSource = cam.gameObject.AddComponent<AudioSource>();
                stepSource.playOnAwake = false; stepSource.spatialBlend = 0f;
            }
            if (stepClips == null)
            {
                // short soft thumps: a low knock plus a little scuff of filtered noise, four variations
                const int rate = 22050;
                stepClips = new AudioClip[4];
                var rnd = new System.Random(5);
                for (int v = 0; v < 4; v++)
                {
                    int n = (int)(rate * 0.12f);
                    var d = new float[n];
                    float lp = 0, f0 = 70f + v * 9f;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)rate;
                        float env = Mathf.Exp(-t * 38f);
                        lp += ((float)rnd.NextDouble() * 2f - 1f - lp) * 0.18f;   // low-passed noise: the scuff
                        d[i] = (Mathf.Sin(2f * Mathf.PI * f0 * t) * 0.6f + lp * 0.9f) * env;
                    }
                    stepClips[v] = AudioClip.Create("Footstep " + v, n, 1, rate, false);
                    stepClips[v].SetData(d, 0);
                }
            }
            stepSource.pitch = Random.Range(0.9f, 1.1f) * (level == Level.Main ? 1f : 1.15f);
            stepSource.PlayOneShot(stepClips[Random.Range(0, stepClips.Length)], Mathf.Lerp(0.12f, 0.28f, Mathf.Clamp01(spd / 4.2f)));
        }

        /// <summary>Turns you to face a point (walk mode) or flies the inspect camera there.</summary>
        void FacePoint(Vector3 target)
        {
            var d = target - player.position;
            fpYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            fpPitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -80f, 85f);
        }

        // ================= keys =================

        void HandleKeys(Event e)
        {
            if (e.type == EventType.KeyUp && e.keyCode != KeyCode.None) keys.Remove(e.keyCode);
            if (e.type != EventType.KeyDown || e.keyCode == KeyCode.None) return;
            if (GUIUtility.keyboardControl != 0)
            {
                // typing in the directory box: Enter, Esc or Tab finishes typing (Tab also takes you back to walking)
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Tab)
                {
                    GUIUtility.keyboardControl = 0;
                    if (e.keyCode == KeyCode.Tab) cursorFree = false;
                    e.Use();
                }
                return;
            }
            bool first = keys.Add(e.keyCode);
            if (!first) return;                             // ignore key repeat
            switch (e.keyCode)
            {
                case KeyCode.Tab: cursorFree = !cursorFree; e.Use(); break;
                case KeyCode.Escape: cursorFree = true; careerOpen = false; truckOpen = false; boardOpen = false; break;
                case KeyCode.T:
                    if (careerOpen) break;
                    if (truckOpen) truckOpen = false;
                    else OpenTruck(TruckTab.Stock);
                    break;
                case KeyCode.E: if (!WindowOpen) HandleSceneClick(0); break;
                case KeyCode.Q: if (!WindowOpen) HandleSceneClick(1); break;
                case KeyCode.V: ToggleWalk(); break;
                case KeyCode.F5: PostFX.Toggle(); Say(PostFX.Enabled ? "Camera effects on (ambient occlusion, bloom, film look). F5 turns them off." : "Camera effects off. F5 turns them back on."); break;
                case KeyCode.B: PopPouch(); break;
                case KeyCode.C: careerOpen = !careerOpen; break;
                case KeyCode.N: if (lastPayout == null && !careerOpen) { boardOpen = !boardOpen; truckOpen = false; } break;
                case KeyCode.I: if (!WindowOpen) CallInspector(); break;
                case KeyCode.R: if (!WindowOpen) RoughCycle(); break;
                case KeyCode.M:
                    if (heldItem?.Kind == HeldKind.Meter)
                    {
                        meterMode = meterMode == MeterMode.Volts ? MeterMode.Ohms : MeterMode.Volts;
                        Say(meterMode == MeterMode.Volts ? "Meter switched to volts AC." : "Meter switched to ohms. Only measure ohms on a dead circuit: kill the power first.");
                    }
                    break;
                case KeyCode.F:
                    if (CanFinish) FinishJob();
                    else if (!WindowOpen) Say("Not ready to finish yet. " + FinishBlocker());
                    break;
                default:
                    int n = e.keyCode - KeyCode.Alpha1;
                    if (n >= 0 && n < 9 && !WindowOpen) GrabFromBelt(n);
                    break;
            }
        }

        void OnApplicationFocus(bool focus) { if (!focus) keys.Clear(); }

        void ToggleWalk()
        {
            // standing at the job's box: the close-up camera goes there instead
            if (walkMode && NearBox) { EnterBoxView(); return; }
            if (walkMode && !InGarage)
            {
                Say(job.Box != null ? "The inspect view is for close work at the panel or at the box you're working on. Walk up to the box (or use Look at: Box) and press V, or walk back to the garage."
                                    : "The inspect view is for close work at the panel. Walk back to the garage first, or use \"Look at panel\".");
                return;
            }
            walkMode = !walkMode;
            if (walkMode) { boxView = false; cam.fieldOfView = fpFov; Say("Walking. WASD to move, mouse to look, Tab for the menus."); }
            else
            {
                cam.fieldOfView = 52f;
                var fwd = cam.transform.forward;
                SetView(player.position + fwd * 0.6f, fpYaw, fpPitch, 0.6f, true);
                Say("Inspect view: right-drag to orbit, scroll to zoom. Press V to walk again.");
            }
        }

        List<Pickup> BeltTools => pickups.Where(p => p.Go != null && belt != null && p.Go.transform.IsChildOf(belt)).ToList();

        void GrabFromBelt(int n)
        {
            var tools = BeltTools;
            if (n >= tools.Count) return;
            var p = tools[n];
            if (heldItem == p) { PutBack(); return; }
            PickUp(p);
        }

        // ================= compact HUD while walking =================

        void DrawWalkHud(float vw)
        {
            // crosshair
            float cx = vw / 2f, cy = 450f;
            GUI.Label(new Rect(cx - 10, cy - 12, 20, 24), "+", new GUIStyle(title) { alignment = TextAnchor.MiddleCenter });

            // top left: career, energy, what's in your hand
            GUILayout.BeginArea(new Rect(12, 10, 330, 172), GUI.skin.box);
            var f = profile.Fatigue;
            GUILayout.Label($"<b>{profile.Rank}</b>   ${profile.Money}   {profile.Xp} XP", wrap);
            var r = GUILayoutUtility.GetRect(10, 16, GUILayout.ExpandWidth(true));
            GUI.Box(r, "");
            var old = GUI.color;
            GUI.color = f.Energy > 60 ? new Color(0.3f, 0.8f, 0.35f) : f.Energy > 30 ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.95f, 0.3f, 0.25f);
            GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, (r.width - 4) * (float)(f.Energy / 100.0), r.height - 4), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(r.x + 6, r.y - 1, r.width, r.height), $"Energy {f.Energy:0}%", small);
            GUILayout.Label("In hand: " + (heldItem != null ? heldItem.Name : held != null ? $"the {Describe(held)}" : "nothing"), heldItem != null || held != null ? good : small);
            GUILayout.Label(powered ? "Main: ON (panel live)" : "Main: OFF", powered ? danger : good);
            GUILayout.Label("You're in: " + WhereAmI() + "   (" + job.Customer + "' house)", small);
            GUILayout.EndArea();

            // top right: what's left before you get paid
            string next = FinishBlocker();
            float nextH = next == null ? 22f : warn.CalcHeight(new GUIContent("Next: " + next), 284f);
            float titleH = small.CalcHeight(new GUIContent(job.Title.Replace("Work order: ", "")), 284f);
            int lines = job.IsRoughJob ? 4 : job.IsDeviceJob && job.Box.New != null && job.Box.New.Def.Protective ? 4 : 3;
            GUILayout.BeginArea(new Rect(vw - 312, 10, 300, 34 + titleH + lines * 22 + nextH), GUI.skin.box);
            bool ran = lastPower != null && lastPower.Satisfied;
            GUILayout.Label("<b>" + job.Title.Replace("Work order: ", "") + "</b>", small);
            if (job.IsRepair) DrawRepairChecklist();
            else if (job.IsRoughJob) DrawRoughChecklist();
            else if (job.IsDeviceJob) DrawDeviceChecklist();
            else
            {
                GUILayout.Label((approved ? "[x] " : "[  ] ") + "Inspector signed off", approved ? good : small);
                GUILayout.Label((powered && NewCircuitOn ? "[x] " : "[  ] ") + "Main and your breaker ON", powered && NewCircuitOn ? good : small);
                GUILayout.Label((ran ? "[x] " : "[  ] ") + "Power test ran right", ran ? good : small);
            }
            GUILayout.Label(next == null ? "<b>Press F to finish the job and get paid</b>" : "Next: " + next, next == null ? good : warn);
            GUILayout.EndArea();

            // bottom: status line, then the keys
            GUI.Box(new Rect(cx - 380, 900 - 128, 760, 62), "");
            GUI.Label(new Rect(cx - 370, 900 - 124, 740, 58), status, wrap);
            var tools = BeltTools;
            string belt = string.Join("  ", tools.Select((p, i) => $"{i + 1} {p.Label}"));
            GUI.Label(new Rect(12, 900 - 58, vw - 24, 22), "Belt: " + belt, small);
            GUI.Label(new Rect(12, 900 - 34, vw - 24, 22),
                "WASD move  Shift sprint  Mouse look  LMB/E use  RMB/Q put back  Tab menus  " + (Site != null ? "R bit/depth gauge  " : "") + (NearBox ? "V UP CLOSE AT THE BOX" : "V inspect view") + "  M meter volts/ohms  I inspector  T truck  B Buzz  C career  N skip/pick job  " + (CanFinish ? "F FINISH JOB" : "F finish job") + "  F5 camera effects", small);
            var ver = new GUIStyle(small) { alignment = TextAnchor.LowerRight };
            ver.normal.textColor = new Color(1f, 1f, 1f, 0.45f);
            GUI.Label(new Rect(vw - 612, 900 - 20, 600, 18), GameVersion.GameName + "   " + GameVersion.Title, ver);
        }
    }
}
