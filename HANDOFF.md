# Handoff: where the panel game stands

A note for whoever picks this project up next (a new collaborator, or a new Claude project). Read this, then
[README.md](README.md) for how to play and [CHANGELOG.md](CHANGELOG.md) for what each build added.

Last updated with v1.15 (Dec 21, 2026).

## Status

- Latest build: **v1.15**: Runtime/Appliances.cs (same pattern as Fixtures.cs): RefrigeratorReal, RangeReal, MicrowaveReal, DishwasherReal (a module with its own countertop piece; GenKitchen's Base leaves a hole for it and the sink), WasherReal, BedReal, TvReal, BaseCabinetsReal, CountertopReal, UpperCabinetsReal, IslandReal, DoorLeafReal (House.DecorateOpening), each with an ...At form. Second scanned batch (14 models: island_tree_02 with leaf cards in Truck.BuildYard, patio set, planter, picture frames via PictureModel, TopDecor on dressers, VaseModel, desk lamp, garage trash can, vise, toolbox); bake_models.py handles separate alpha maps, leaf cards and vertex clustering. Resources/Models is 24 MB. Unverified in Unity.
- Previous build: **v1.14**: Runtime/ModelLib.cs spawns CC0 Poly Haven scanned models baked by Tools~/bake_models.py into Resources/Models (<id>.bytes PGM2 mesh: meters, floor origin, front +Z; maps _d/_n/_m, AO in _m green); Editor/ModelImport.cs sets the import types; BuildGame keeps _METALLICGLOSSMAP variants. HouseRooms/HouseFurnish/Garage swap box furniture for models (FModel, Solid, FaceRoom...), each falling back to the old boxes if a model is missing. Runtime/Fixtures.cs builds plumbing fixtures as real meshes cached by size: VanityReal, KitchenSinkReal, UtilitySinkReal, ToiletReal, BathtubReal, ShowerPanReal (wall-relative form and an ...At form taking the middle of the back edge and the wall it backs onto; they add their own walk rectangles). Facing and placement are unverified in Unity.
- Previous build: **v1.13**: Runtime/ScanTex.cs loads CC0 Poly Haven scans from Resources/ScanTex (color + _n normal, 1K; tinted ones evened to neutral gray, real size in meters); Surfaces.Dress uses them for Drywall/Concrete/Plywood (Surfaces.Scan), BumpFromAlbedo picks up a scan's normal map, DetailTextures.Planks/Grass return scans (PlanksMeters/GrassMeters). Editor/ScanTexImport.cs imports _n as normal maps. Device detail (screw slots, clamp plates, tabs, ears, TR print), breaker fine print. CREDITS.md lists the scans. Only Poly Haven hosts are allowed (ambientCG downloads come from a blocked host).
- Previous build: **v1.12.1**: game renamed "Up To Code" (GameVersion.GameName; ProductName.cs updates PlayerSettings.productName; menu "Up To Code"; exe UpToCode.exe; zips up-to-code-vX.zip). Repo, folder and namespace stay PanelGame.
- Previous build: **v1.12**: Editor/BuildGame.cs menu builds Windows (or Mac) players to Builds/<platform>-v<version>/; creates Scenes/Main.unity (empty, linear fog on to keep fog variants) and Resources/ShaderKeep/*.mat (Standard keyword combos: opaque/cutout/fade/transparent x normal map x emission) so runtime-made materials render in a player. Commit the scene and ShaderKeep materials with their .meta files once Unity makes them.
- Previous build: **v1.11.1**: Garage.BuildCar restored to the v1.5.1 box sedan at the person's request; CarModel.cs is unused (keep it out unless they ask).
- Previous build: **v1.11**: DeviceKind.CeilingFan/LightFixture/FanBrace (HangsFromBox, so WallMounted), BoxPlace.CeilingFan (JBoxSite, CeilingSite; PlateOn = fixture up / canopy up), BoxSetups.FanBox (14/2 or 14/3 with red capped) and FanLeads (H black, L blue, N white, G green), DeviceBox.FanRated/TwoSwitches/BraceUsed + WhyCantBrace/InstallBrace (the brace is a DeviceDef placed through BoxPlaceDevice), BoxCheck.Fan, rules fan-box and ceiling-fan, Grid ties FarEnd R to H for the second switch. Runtime/FanWork.cs: takes the place of the room's HouseRooms ceilingFixtures entry, click What "fan", FlipFanSwitches, UpdateFanJob spins the hub (called from UpdateHouse).
- Previous build: **v1.10**: DeviceKind.SmokeAlarm (WallMounted, harness Leads H/N/R via BoxSetups.AlarmLeads), BoxPlace.SmokeAlarm (JBoxSite; PlateOn = alarm twisted onto its plate), BoxSetups.SmokeAlarmBox (14/3 cables with R), DeviceBox.Alarms/WantCo, BoxCheck.Smoke/AlarmVolts, rule smoke-alarm, Grid load across the harness. Runtime/SmokeWork.cs: ceiling box rig (boxRot = LookRotation(up, forward)), takes the place of the house prop (HouseRooms smokeProps), click What "alarm", PressSmokeTest + procedural temporal-3 beep; EnterBoxView looks up for it.
- Previous build: **v1.9**: Scenario.GenInlet, CircuitKind.GenInlet (Split), Panel.InterlockInstalled/InterlockSide/OpenTopSide, rule gen-interlock, EnergizeSplit gen messages. Runtime/GenInletWork.cs: inlet stand-in, interlock kit package (click target "interlock"), slide plate, InterlockStops in FlipMain/FlipLever, GenJob CanFinish = main OFF + generator breaker ON, GenBlocker.
- Previous build: **v1.8**: Scenario.SurgeProtector, CircuitKind.Surge (counts as Split), CableDef.Leads + Catalog.SpdLeads (pre-pulled leads, not in the supply list; Catalog.Cable falls back to it), ScrambledPanel(openTop) leaves the top two rows of one side open, rule spd-install, EnergizeSplit spd messages, GameController.BuildSurgeProtector. Runtime/JobBoard.cs: N opens the work order board (skip, job-kind filters in PlayerPrefs mes.jobgroups, last 4 scenarios held back via PickJob). CarModel greenhouse zones redone, cabin lining submesh, interior; car glass is PanelArt.Glass.
- Previous build: **v1.7.2**: per-house materials made with new Material/PanelArt.Mat in House.BuildHouse (room floors), HouseBelow (foundation, piers) and Truck.SidingMat/TiledMat now go in houseMats, which RebuildHouse destroys. Rule: anything parented under `house` may use houseMats; never the van or the job root.
- Previous build: **v1.7.1**: FirstPerson walkVel smoothing, head bob/sway and procedural footsteps in ApplyWalkCamera, sprint FOV +4.
- Previous build: **v1.7**: Scenario.SumpPump, Refrigerator, Microwave, GarageOpener, FloorHeat, WellPump, PoolPump; mini-split variant inside AirConditioner; CircuitKind.Motor240 (Energize240 skips the breaker, ampacity and 80% checks on a phase named "... starting"); Levels Each() adds one-at-a-time phases; vl15-2gfci; GameController.BuildDedicatedStandIn; fused A/C meter reads LINE and LOAD. CoreTests has a stress block (every install job x 150 seeds x both eras; 3000 random work orders).
- Previous build: **v1.6**: photoreal pass. Runtime/PostFX.cs (OnRenderImage on the main camera: AO from depth, bloom chain, ACES, grade, vignette, grain, sharpen; F5 toggles, PlayerPrefs mes.postfx) + Resources/PostFX.shader; Resources/Sky.shader + Runtime/Sky.cs (SetupSky, SkyFor(level)); Runtime/Foliage.cs (leaf-card plants, Foliage.Plant); Runtime/DetailTextures.cs (siding, shingles, planks, tile, carpet, grass); Runtime/CarModel.cs (lofted car); PanelArt.Glass (Standard transparent mode); yard reflection probe in BuildYard; Editor/ProductName.cs forces Linear color space.
- Previous build: **v1.5.1**: sprint reads Shift every frame (keys set + legacy Input + Input System), 4.2 m/s, sub-stepped collision.
- Previous build: **v1.5**: Runtime/Rounded.cs (Rounded.Box mesh cache, Rounded.Soften(go, r) swaps a scaled cube for a real-size rounded mesh and sets localScale to 1; never soften the same object twice or scale it afterward). Used in Garage.G, Truck.Vb, Equipment.EB, House.F/OnWall, BoxWork.Cube, breakers.
- Previous build: **v1.4**: printed text (Runtime/Decals.cs Print/LabelPlate/DangerLabel, Resources/LitText.shader with an unlit fallback), labels on panel, breakers (breakerPrint), HVAC, disconnects, meter, ATS, generator, subpanel, van lettering. Game renamed "Michaels Electrical Simulator" (GameVersion.GameName; Editor/ProductName.cs sets PlayerSettings.productName).
- Previous build: **v1.3.1**: every tankless job requires GFCI (person's rule): gas 15 A GFCI, electric 2-pole GFCI.
- Previous build: **v1.3**: HVAC feeds and lighting. CircuitKind.AirHandler, Job.Nameplate/Location/AcFused/AcDiscAmps/AcFuses, Scenario.AirHandler, 7 condenser sizes, rule ac-fuses, nm8-2 and 2-pole GFCI 20/25/35/45/60. Runtime/Equipment.cs builds the condenser outside (fusible disconnect door and fuse clips), the air handler in the attic/crawl/utility room, tankless in the garage or utility room; Runtime/Lighting.cs gives the nearest lamps, the flashlight and the attic/crawl lights soft shadows.
- Previous build: **v1.2**: tankless water heaters. Levels.Scenario.GasTankless (dedicated 15 A GFCI receptacle, ApplianceMaxBreaker 15) and ElectricTankless (Kind WaterHeater, ContinuousLoad false, 50/60 A on 6 AWG); Simulator.Energize240 only applies the 80% steady-load rule when ContinuousLoad or not a water heater. Runtime: BuildGasTankless, BuildTanklessUnit.
- Previous build: **v1.1**: panel swaps. DeviceKind.LoadCenter (lc100, lc125, lcold NotSold; terminals L1 L2 NL NB GB B1..Bn; BoxDevice.Brk, Bonded), BoxPlace.Subpanel (Site "sub"), CableRole.Branch (BoxCable.Label, Loads, Aluminum), Core/Subpanel.cs (Sub: feeders/SER stock, ampacity, breaker spaces, PullFeeder, OldSubpanel setup), StockKind.Feeder, rules sub-feeder, sub-isolated, sub-breakers, Grid.SubNode. Runtime/SubpanelWork.cs: right-wall site, breakers in the bucket, bonding screw, directory and feeder buttons.
- Previous build: **v1.0**: service work. DeviceKind.MeterSocket (meter200, meter100; lugs L1 L2 T1 T2, NB 3 ports), BoxPlace.Service, CableRole.Gec, OutdoorSetups.Seu and ServiceSocket (Site "service"), DeviceBox DropTapped/MeterIn/TapsMade with WhyCantCutDrop, WhyCantTapDrop, WhyCantPullMeter, WhyCantSetMeter; Grid.Build routes the utility through drop:H/H2/N, the taps and the socket to S1/S2/SN; StockKind.Tap ("tapline"); rules meter-socket, drop-taps. Runtime/ServiceWork.cs: the site, pole, ladder (onLadder changes EyeHeight and stops walking), tap/meter/cover clicks, ServiceBlocker.
- Previous build: **v0.9**: standby generators. DeviceKind.TransferSwitch (ats50, ats100; lugs N1 N2 E1 E2 T1 T2, NB, GB), DeviceDef.HasLugs; CableRole.Gen; OutdoorSetups.GenJBox (Site "gen", GenKw, GenBreaker, GenAuto); Levels AddGenCircuit; Grid.Build re-solves with atsGen once UtilityLost() and the generator sources (gen:H/N/H2) switch in; BoxCheck.Outage; rules ats-terminals, ats-rating. Runtime BuildAts, BuildGenerator, generator AUTO/OFF button, genTested (utility breaker off and the loads still powered).
- v0.8: doorbells. DeviceKind.Transformer (DeviceDef.SecVolts/VA, BoxDevice.Leads), BoxPlace.Doorbell, CableRole.Lead/Bell, TerminalKind.LowVolt; BoxSetups.DoorbellJBox; Grid.AddSecondaries (second solve, the secondary as a source scaled from the primary's volts); chime nodes bell:trans/front/btn; rules doorbell-transformer, class2-separation, jbox-cover; Runtime BuildDoorbellSite, PressDoorbell, PlayChime (procedural AudioClip). Scenario.Doorbell is appended at the end of the enum.
- v0.7: outdoor device jobs. DeviceBox.Site ("wh", "ac", "outdoor"), Outdoor/Wet, UnitMca/UnitMocp/WantFused; OutdoorSetups.AcJBox and OutdoorGfci in Core/Devices.cs; fusible disconnects (DeviceDef.Fusible, BoxDevice.Fuses, Devices.FuseId/FuseFits, DeviceBox.WhyCantFuse; Electric.cs opens a pole with no fuse); rules ac-disconnect, weather-resistant, in-use-cover. Runtime/BoxWork.cs places the A/C site on the garage's driveway wall with a condenser (BuildCondenser, acSolid) and the outdoor box on a siding block (BuildOutdoorCover); HeldKind.Fuse. Next: v0.8 doorbells, v0.9 standby generators, v1.0 service work (meter socket, SER/SEU, ladder, re-tapping the drop).
- v0.6.1: spent rough-in materials piled in the corner (RoughWork.cs EmptyUnits/BuildTrash/CheckEmpties), corner-stud cable legs routed behind both walls (RoughIn.cs Leg wraps LegRaw), device colors as id suffixes (rec15tr~iv; Devices.Colored/ColorOf/BaseOf) with DeviceBox.WantColor/WantDecora and the "customer-choice" rule.
- v0.6: a different house and customer each job: Core/Houses.cs Generate(seed) makes a ranch floor plan (rooms, doors, windows, colors, customer); Houses.PickId picks rancher (15%) or gen-N per job; Runtime/House.cs LayOutPlan + RebuildHouse (NewJob rebuilds when job.HouseId changes); Runtime/HouseFurnish.cs furnishes generated rooms from their walls (FSpot/FRun placement, door clearances, KeepPassable grid check). CoreTests~ GeneratedHouses() checks 400 seeds.
- v0.5.9: graphics pass 1 (person chose 'upgrade in place first', URP maybe later): procedural PBR surfaces with normal maps in Runtime/Surfaces.cs, real-size box UVs (Surfaces.WorldMeters + WorldUV, hooked in GameController.Box), higher quality settings, reflection probes. Next graphics ideas: bevelled/rounded lumber and box edges, better models for the van, devices and tools, post-processing once on URP.
- v0.5.8 (rough-in: no room cap on materials, return to truck always allowed; the person's rules).
- v0.5.7 (fix: blank van screen on rough-in jobs; Catalog.Cable(id) throws for non-cable ids, use Catalog.IsCable first).
- v0.5.6 (rough-in: carry in several coils/stacks/cartons of one material; Units/Carried in RoughWork.cs).
- v0.5.5 (cable corners are drawn as arcs, BuildPull in RoughWork.cs).
- v0.5.4 (fix: second hammer hit on a staple was refused).
- v0.5.3: rough-in cables that share a hole or stud face fan out side by side (RoughSite.Lane in Core, LaneOffset in RoughWork.cs).
- v0.5.2: hammer staples take 3 hits to set and the 5th crushes the jacket (person's rule).
- v0.5.1: a small fix on v0.5: every label in the world is blue except the breakers' amps
  (white) and MAIN ON/OFF (red/green), and the bucket on device jobs has a "Your bucket" label (the person couldn't
  find it while testing). The person has started testing in Unity: expect reports.
- v0.5: **rough-in** (a framed bonus room addition behind the garage: bore studs, nail up boxes,
  pull Romex box to box and home to the panel, staple it, make up the boxes, rough inspection).
- v0.4: device work (receptacle, GFCI and dimmer swaps out in the house, a 30 A water heater disconnect, lever
  connectors, a back-stab service call).
- v0.2 through v0.5 have not been played in a real Unity editor yet. They pass the Core checks and compile against
  the Unity API outside Unity (see Checks below), but expect first-run fixes.
- The repo has no `.meta` files or `ProjectSettings/` yet. Whoever first opens it in Unity should commit those.
- Target editor: Unity 6 (6000.7.0f1 is what the owner uses). The game builds itself when you press Play in any
  scene, so there's no scene to set up.

## Checks before each build

1. Core checks (no Unity needed): `dotnet run --project "CoreTests~"` with the .NET 8 SDK. 260 checks at v0.5.2, and
   the last line must read "All checks passed."
2. Unity compile check without Unity: a throwaway `netstandard2.1` class library (LangVersion 9.0) that includes
   `Assets/PanelGame/**/*.cs` and references the NuGet package `UnityEngine.Modules` 2021.3.33. `dotnet build` on it
   must succeed with no errors. This catches API and typing mistakes; it can't catch anything that only shows at run
   time, so play the build too.

## How versions work

- Each build is one commit whose message starts with its version (`v0.4: ...`), an entry at the top of CHANGELOG.md,
  and `GameVersion.Number` / `Title` bumped in `Assets/PanelGame/Core/Version.cs` (it shows in the game).
- Release tags and GitHub Releases are made by the repo owner from those commits.
- Each CHANGELOG entry ends with "Guesses and assumptions to check": anything not verified against the code book or
  a real source goes there.

## Code layout

- `Assets/PanelGame/Core/`: plain C#, no UnityEngine, so it's tested outside Unity.
  - `Model.cs`: panel, slots, terminals, conductors, cables, the job.
  - `Levels.cs`: parts catalog, scrambled panels, every work order and service call.
  - `Rules.cs`: the inspector's NEC rules, each tagged with its section number in the 2023 and 2026 editions.
  - `Electric.cs`: real electricity. The whole house as a resistor network (utility transformer, service, panel,
    every circuit, the device box), solved by nodal analysis. Meters, the pen and the clamp read from it.
  - `Simulator.cs`: runs a new circuit through a simulated day.
  - `Devices.cs`: device work (v0.4): device catalog, the box, its starting wiring, checks and inspector rules.
  - `RoughIn.cs`: rough-in (v0.5): wall framing, the addition's plan, boring holes, routing cables through them
    (shortest path), staples, box fill and the rough inspection's rules.
  - `Supply.cs`: supply house, truck stock, van upgrades. `Career.cs`: money, XP, ranks, skills, tool tree, fatigue.
  - `Houses.cs`: house plans (room names must match the 3D rooms).
- `Assets/PanelGame/Runtime/`: the Unity side, one `partial class GameController` split across files. Everything is
  built from primitives at run time; the UI is IMGUI.
  - `GameController.cs` (job setup, clicks, side panels), `Workspace.cs` (table, tool belt, inspect camera),
    `FirstPerson.cs` (walking, keys, HUD), `Levers.cs`, `PanelArt.cs`, `Electricity.cs` (meters, pen, clamp, lights),
    `CareerUI.cs`, `Truck.cs` (van and supply house screens), `Garage.cs`, `House.cs` / `HouseRooms.cs` /
    `HouseBelow.cs` (the rancher, attic and crawl space), `BoxWork.cs` (the device box rig and its clicks),
    `RoughWork.cs` (the bonus room addition, its framing, and the drill, hammer, box and pulling clicks).
- `CoreTests~/`: the Core checks (Unity ignores folders ending in `~`).

## Rules the owner has set

- **Made-up brands only.** No real brand names, logos, trademarks or color schemes, even for look-alikes. In use:
  Sparkz (panels and breakers), Ironside (starter tools), Kestrel (hand tools), Torvik (power tools and stacking
  bins), Ohmline (meters), Wirewell (wire nuts), Bendrite (conduit tools), Latchway (lever connectors), Buzz (caffeine
  pouches), Bus Bar Electric Supply (the supply house). Use generic words for trademarked product names: "wire nut",
  "lever connector", "stacking bins".
- **Code eras.** The 2026 NEC is the default and the 2023 NEC is a selectable mode. In 2026 mode the indoor panel is a
  feeder panel fed by an outdoor emergency disconnect (bonding screw out, grounds off the neutral bar); in 2023 mode it
  is the service equipment. The owner's rulings on code are final.
- **As realistic as possible**: real materials, real wire colors and sizes, real meter readings.
- Look and feel the owner asked for: ANSI 61 gray panel, darker silver bus, neat square wire routing with 90 degree
  bends, neutrals tucked behind the hots, all world labels blue except breaker amps and MAIN ON/OFF (person's rule, v0.5.1), breaker levers flipped by hand.

## What's next (the owner's queue, in order)

1. **Still to do from the v0.5 list**: stranded THWN off reels through conduit, and outdoor conduit work; trim-out of a
   roughed-in room (devices, the fan, landing the home runs on breakers); finished-house jobs that add a receptacle
   (old-work boxes, fishing wire) and 1-gang to 2-gang box upgrades.
2. **v0.6, more houses**: 2-story and 3-story houses with an attic, a basement or a crawl space, and a different house
   for each work order.
3. **v0.7, panel upgrades and replacements**: re-land a house's existing cables in a new panel.
4. Later (whole-home goals): cutting drywall and fishing wire, old-work boxes, fan boxes with spreader bars, more
   devices (timers, dual switches, fan and fan/light controls), bath exhaust fans, more job ideas from the trade.

## Open questions

- 210.8(F) Exception No. 2 (GFCI for outdoor HVAC) expired Sept 1, 2026, so the A/C job needs GFCI in both eras. An
  appeal was set for the NFPA Standards Council's Dec 15-16, 2026 meeting; check the result.
- Most 2026 section numbers for device work are unverified (see the v0.4 CHANGELOG entry). Prices and job fees are
  guesses except where the CHANGELOG cites a source.
