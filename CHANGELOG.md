# Changelog

Each tested build gets a version number. It shows in the game (bottom right while walking, and at the top of "How to play"), and the commit on GitHub starts with it.

## v1.15: real appliances, beds, cabinets and decor (Dec 21, 2026)

The second half of the "everything reworked, real life looking" pass.
- Appliances are modeled, not boxes: a French-door refrigerator with a freezer drawer and bar handles; a range with burner rings, knobs, an oven door with a window and handle, and a drawer; an over-the-range microwave with a keypad and vent grille; a dishwasher with a control strip and handle; a front-load washer and dryer with round glass doors, a control panel and a detergent drawer.
- Kitchen cabinets have real shaker doors, drawer fronts and pulls, a toe kick, and a countertop with an eased edge; upper cabinets and the island match.
- Beds have a frame and headboard, a rounded mattress, a draped quilt and pillow-shaped pillows. TVs are thin flat panels. Interior doors are six-panel doors with lever handles.
- More scanned models (Poly Haven, CC0; see CREDITS.md): a real tree in the yard, a patio table and chairs and a planter on the lawn, framed pictures on the walls, books, vases and photo frames on dressers, a desk lamp, and in the garage a real trash can, bench vise and toolbox.
- Fixed from v1.14: the big house plant's leaves were missing their cut-out (they showed as solid cards).
- Not replaced: the yard shrubs (the free library only has wild scrub, which looked worse than the clipped boxwood) and the garage water heater (jobs hang parts off it).
- Not yet seen in Unity: where each piece faces and sits is checked in code and in test renders only. If something faces the wrong way, floats, or blocks a doorway, say which one and where.

## v1.14: real furniture and plumbing fixtures (Dec 21, 2026)

Asked for by the person: "the sink isn't an actual sink", things around the house don't look finished, as close to real life as possible.
- Real scanned furniture. Twenty photo-scanned 3D models (Poly Haven, CC0; see CREDITS.md) replace the box furniture: the sofa, armchairs and lounge chair, coffee table, dining table and chairs, kitchen stools, the office desk, nightstands and side tables, dressers and cabinets, potted plants, the wall clock, and in the garage the steel shelving, the tool chest and cardboard boxes. Each comes with its real color, bump and roughness maps.
- Real plumbing fixtures, modeled properly instead of flat boxes:
  - Bathroom vanities have an undermount oval basin you can see down into, with a drain, an overflow, a faucet with a spout and two handles, cabinet doors with pulls, and a backsplash.
  - The kitchen sink is a deep stainless bowl dropped into a cutout in the countertop, with a gooseneck pull-down faucet, a strainer and a sink-base cabinet with doors.
  - The laundry sink is a deep utility tub on legs with a faucet.
  - Toilets have a rounded bowl, a seat and lid, a tank with a lid and flush lever, and a supply stop at the wall.
  - Bathtubs are hollow with a sloped back, a rounded rim, an apron, a spout, a valve trim and a shower head on an arm. Showers have a pan with a curb and a drain, a valve and a shower head.
- Tools~/bake_models.py is the script that turned the scans into the game's own compact model files (Resources/Models, about 15 MB).
- Still built from boxes: beds, appliances, kitchen cabinets, TVs. They are next.
- Not yet seen in Unity: where each model faces and sits is checked in code and in test renders only. If a piece faces the wrong way or sits off the wall, say which one and where. The first time the project opens, Unity imports the new model textures (under a minute).

## v1.13: real scanned textures (Dec 20, 2026)

Asked for by the person: photoreal textures from real life. The first pass.
- Walls and ceilings, the garage slab and driveway, plywood, oak floors and the lawn now use real photo-scanned materials (Poly Haven, CC0: free for any game; see CREDITS.md), each with its real bump map and at its real size: drywall mud and roller texture, trowel marks and pores in the concrete, veneer grain, real oak boards with seams, a real lawn. Paint and stain colors still come from the game, so every house's colors stay as they were.
- Receptacles and switches: slotted screw heads, square clamp plates under the side screws, the brass and silver break-off tabs, plaster ears on the strap, captive washers on the mounting screws, the rating stamped on the strap, and TR (and WR) on the face.
- Breakers: the voltage and interrupting rating printed on the face.
- Photos from Google Images can't go in the game (they belong to whoever took them), so the scans come from a free public-domain library instead.
- Not yet seen in Unity. The first time the project opens, Unity imports the new textures (a few seconds).

## v1.12.1: renamed Up To Code (Dec 20, 2026)

Asked for by the person: the game is now called "Up To Code". The window title, the built game (UpToCode.exe) and the Unity menu (Up To Code > Build Windows game) use the new name. The GitHub repository, the project folder and the code's namespace keep the old PanelGame name so nothing breaks. The van still says Michael's: that's the player's electrical company.

## v1.12: one-click game build (Dec 20, 2026)

Asked for by the person: a way to launch the game without opening the project in Unity.
- New Unity menu: Michaels Electrical Simulator > Build Windows game. It makes the start scene (Assets/PanelGame/Scenes/Main.unity, empty: the game builds itself from code), builds a 64-bit Windows game into Builds/Windows-v1.12/ and opens the folder. Double-click MichaelsElectricalSimulator.exe. "Build Mac game" needs Unity's Mac Build Support module.
- Built games keep the see-through glass, leaf cutouts, glowing lights and outdoor fog: those shader variants come from materials made in code, which Unity would otherwise strip from a build. The build makes small keep-alive materials in Resources/ShaderKeep and turns linear fog on in the start scene.
- Not yet run in Unity: the first build will show whether anything else looks different from the editor.

## v1.11.1: the old car is back (Dec 19, 2026)

Asked for by the person: the car in the garage still looked wrong after the v1.8 fix, so it's back to the simple sedan from v1.5 (box body, cabin, roof, dark windshield, rear glass and side windows, round tires and rims, lights, bumpers, plates). The curved v1.6 car (Runtime/CarModel.cs) is still in the code but no longer used.

## v1.11: ceiling fan swaps (Dec 19, 2026)

The last of the four new jobs the person asked for.
- New work order (device work): swap the flush light in the middle of a bedroom (or office) ceiling for a ceiling fan with an LED light kit, 44 in for a small room or 52 in for a big one. The old light is the one the house already shows there.
- Half the rooms have one switch by the door and 14/2 to the light: the fan's blue (light kit) goes in with the blacks. The other half have two switches and 14/3 with the red capped (pre-wired for a fan): black to black for the fan, blue to red for the light, so each switch runs one.
- The box the light hung from is a 1/2 in deep pancake box with no fan rating. Take the old light down, then click the box with a fan brace (old-work brace that expands between the joists, with a fan-rated box) to swap it. Hang the fan on its bracket's side hook while you splice, then hang it on the bracket and push the canopy up.
- Flip the wall switch(es) on from the left panel: the blades spin and the light kit glows.
- New at the supply house, under "Ceiling fans": the made-up brand Galewood 44 in ($119) and 52 in ($149) fans, and the fan brace ($24).
- Red tags: a fan on the pancake box (314.27(C), 422.18), the fan's green not spliced to the bare ground, no power to the fan or its light kit, the blue on the black when the room has two switches, and the canopy left down.
- Test fix: the device-job sweep in the Core checks was running the smoke alarm job through the disconnect's answer key; it now uses the smoke alarm's own, and the fan's.
- Guesses: prices and fees; 2026 section numbers for fan support taken to be the same as 2023.

## v1.10: hardwired smoke alarms (Dec 19, 2026)

The third of the four new jobs the person asked for.
- New work order (device work): replace the hallway's 2009 hardwired smoke alarm, which chirps. It's the alarm the house already shows on the hall ceiling outside the bedrooms, on a round ceiling box with 14/3 in from the alarm before it and 14/3 on to the next. Every house has 3 to 6 alarms on the interconnect.
- The work: kill the circuit, twist the old alarm off its plate (it hangs on its harness), untwist the wire nuts and take it down, plug the new alarm's harness in, and wire-nut it black to both blacks, white to both whites, red (the interconnect) to both reds. The two bare grounds stay spliced together. Twist it on, then press TEST (left panel): every alarm in the house sounds, in the real three-beep pattern.
- Half the work orders say the home inspector flagged a missing CO alarm (the house has an attached garage), so it must be a combination smoke and CO alarm.
- New at the supply house, under "Smoke and CO alarms": a hardwired photoelectric smoke alarm ($34) and a combination smoke + CO alarm ($56). The made-up brand is "Sentrel".
- What can go wrong: red not spliced with the reds (only this alarm sounds; red tag for IRC R314.4), red on a hot (120 V on the interconnect fries the alarms), no 120 V on the harness (it beeps on its battery), smoke-only where smoke + CO was ordered (IRC R315), and the alarm left hanging.
- Guesses: prices; the inspector cites IRC R314/R315 for the alarms' power, interconnection and CO.

## v1.9: portable generator inlets and interlocks (Dec 19, 2026)

The second of the four new jobs the person asked for.
- New work order: a 30 A power inlet for the customer's portable generator (7,500 or 9,500 W). Run 10/3 with ground to the inlet box (two hots, a neutral, a ground) and backfeed the panel through a standard 2-pole 30 A breaker in the top spaces beside the main.
- The interlock kit (made-up brand "Ironside") is in its package under the inlet box: click it to mount it on the dead front. Its slide plate covers the top spaces on the side the panel left open, and a retainer holds the backfed breaker in.
- The interlock really works: with the main ON you can't turn the generator breaker ON, and with the generator breaker ON you can't turn the main ON. Without the kit nothing stops you, and you get a backfeed warning instead of a test.
- The power test runs on the generator: main OFF, generator breaker ON. The furnace, fridge, well pump and lights run from it, and you finish the job from there.
- Red tags: no interlock (702.5), generator breaker not under the plate or held by its retainer (408.36(D)), a GFCI or AFCI breaker (not listed to be backfed), a breaker under 30 A (it trips under the generator's load), more than 30 A (the inlet's rating), and 10/2 (no neutral for the 120 V loads).
- Guesses: the kit's name and fit are made up; real kits are listed for specific panel models.

## v1.8: surge protectors, job skipping, car glass (Dec 19, 2026)

Asked for by the person: the first of four new jobs, a way to skip work orders, and a fix for the car in the garage.
- New work order: whole-home surge protector (Type 2 SPD). It's already mounted above the panel's top right knockout with its 12 AWG leads (black, red, white, green) in the can, so the job needs only a breaker: a standard 2-pole 15 or 20 A, in the spaces nearest the main (the panel comes with the top two rows of one side open). Black and red on the breaker, white on the neutral bar, green on the ground bar. Two green PROTECTED lights come on when it works. Red tags: a GFCI or AFCI breaker (it trips on the surge current), a breaker over 20 A (its instructions and 240.4(D)), a breaker lower in the panel than an open row nearer the main. The work order cites 230.67 (an SPD for a new or replaced dwelling service).
- Skip jobs: press N (or "Skip / pick work" on the left panel) for the work order board. Skip the job in front of you as many times as you like, for free, and turn off the kinds of work you don't want (new circuits, service calls, device work, big jobs, rough-in); your picks are saved. The last four kinds of job are held back so the same thing doesn't keep coming up.
- The car in the garage: its windshield, side windows and rear glass are now tinted see-through glass with seats, a dashboard and a steering wheel behind them, and the A, B and C pillars and the roof are laid out like a real sedan (the old layout made the glass and paint read as one dark shape). The paint is a lighter blue, the cabin has a dark headliner inside, and there's black trim along the beltline and the cowl.
- Guesses: the protector's instructions (2-pole 15 or 20 A, 12 AWG leads) are made up for a made-up brand; real ones vary, so always read the one in the box.

## v1.7.2: memory leak fixes (Dec 19, 2026)

From the code bug hunt: every new job builds a new customer's house, and some of its materials were never freed, so a long session slowly used more memory and got slower.
- Fixed: each room's floor material, the crawl space's foundation and pier materials, and every siding, lawn, fence and roof material outside are now freed with the house, like the rest of its materials.
- Leaf meshes (v1.6) and the car's meshes are freed with their objects.

## v1.7.1: walking feel (Dec 19, 2026)

Polish, asked for by the person ("polish as much as you can to make playing enjoyable").
- You speed up and slow down smoothly (about a tenth of a second) instead of starting and stopping dead.
- A gentle head bob and a slight sway while walking, a little more when sprinting, less in the attic and crawl space.
- Footsteps: soft procedural thumps, four variations with random pitch, louder when you sprint.
- Sprinting widens the view slightly (4 degrees).
- No drift after a hatch or the ladder.

## v1.7: new everyday jobs, bug hunt (Dec 19, 2026)

Asked for by the person: hunt bugs in the code, look up the work residential electricians really do, and add what belongs.
- New work orders (all with their own nameplates, run lengths, red tags and day of use):
  - Sump pump: dedicated 15 A receptacle by the pit, GFCI (unfinished basement, no sump exception since the 2020 NEC).
  - Refrigerator: dedicated 120 V circuit; every kitchen receptacle needs GFCI (2023 NEC 210.8(A)(6) dropped "serving the countertop") and kitchens need AFCI: dual function.
  - Over-the-range microwave: dedicated 20 A per the instructions, dual function.
  - Garage door opener: ceiling receptacle, GFCI.
  - Heated bathroom floor: 960 or 1,200 W mat, continuous load, ground-fault protected (424.99).
  - Well pump: 1 HP, 230 V, 8 A; breaker up to 250% (430.52) = 20 A; two hots and a ground to the control box by the pressure tank. New circuit kind Motor240: starting inrush doesn't trip the breaker or count as a steady load, and a hot on the neutral bar makes the motor hum and trip its overload.
  - Pool pump: 1.5 HP, 230 V, 10 A, outside, 2-pole GFCI (680.21(C)), breaker 25 A max.
  - Mini-splits: about 3 in 10 A/C jobs are a ductless heat pump's outdoor unit, 9,000 to 24,000 BTU, MCA 10 to 19 A, MAX 15 to 30 A. New part: Sparkz 15 A 2-pole GFCI.
  - Each shows its own box beside the panel (pump control box, pool pump switch box, floor heat thermostat, dedicated receptacle) with a printed label and pilot light.
- Bug hunt: a new stress test runs every install job's textbook answer 150 times in both code eras (inspection, power-up and payday), and builds 3,000 random work orders. All pass.
- Fixed: on a fused A/C disconnect, the meter showed the condenser live with a fuse missing. It now reads the disconnect's LINE side and the LOAD side (to the condenser) separately; a leg with no fuse reads 0 V on the load side.
- Guesses and assumptions to check: pump nameplates and fees are typical values, not one model; 2026 NEC section numbers assumed same as 2023 (210.8, 210.12, 424.99, 430.52, 680.21).

## v1.6: photoreal pass (Dec 19, 2026)

Asked for by the person: much more realistic, "almost real life" assets and photorealism instead of a cartoony look. Built from a short look at the game in Unity on the person's PC, then in code.
- Camera effects (new Runtime/PostFX.cs, Resources/PostFX.shader, no packages needed): ambient occlusion (contact shadows in corners, behind breakers, under the car and furniture), bloom on lamps and daylight, a filmic ACES tone curve with exposure, a gentle color grade (a little less saturation, slightly warm), vignette, fine film grain and a light sharpen. **F5** turns them on and off (saved).
- Linear color space: an editor script switches the project to Linear (realistic light falloff and blending). Unity reimports once.
- A real sky (Resources/Sky.shader, Runtime/Sky.cs): blue overhead, a hazy horizon matching the distance fog, the sun where the daylight comes from, slow high clouds. Reflection probes now reflect the sky, and a new yard probe makes glass, paint and chrome outside reflect the house, trees and sky.
- Plants (new Runtime/Foliage.cs): shrubs, the hedge, the maple's crown and house plants are now hundreds of leaf-cluster cards with drawn leaves (veins, midribs, color variation) around a dark core, lit as soft clumps, with real cut-out shadows. No more green balls.
- Sharper textures (new Runtime/DetailTextures.cs), 2 to 4 times the resolution: vinyl siding with embossed grain and lap shadows, architectural shingles with granules and tab shadows, oak strip flooring with growth rings and knots, porcelain tile with veining and recessed grout, loop-pile carpet, and a colored lawn with individual blades, dry blades and clover (was green carpet).
- Outside windows: clear glass that reflects the sky, with a dim room and gathered curtains behind it (were flat black).
- The owner's car (new Runtime/CarModel.cs): a curved lofted body with a sloped hood and rounded nose and tail, a cabin with raked windshield and painted roof and pillars, tires with shoulders and sidewalls, five-spoke alloy rims with center caps and brake rotors, wheel wells, mirrors, door seams and handles, wrap-around lamps, grille, wipers. Clear-coat metallic paint.
- Garage: the job table is a scuffed plywood top on a black steel frame (was a white slab); faded tote lids; cardboard boxes have a cardboard texture.
- Not yet seen in Unity. If anything looks wrong (too dark or bright, a dark band at the screen edge), press F5 to compare, and tell me.

## v1.5.1: real sprint (Dec 18, 2026)

Reported by the person: holding Shift only gave a fast step every 2 or 3 seconds.
- Cause: Shift was read from the GUI's events, which only report it now and then.
- Fix: Shift is read every frame now. Hold it to sprint (4.2 m/s, walking is 1.5), for as long as you like: no stamina. Slower in the attic and the crawl space.
- Movement takes small sub-steps, so sprinting at a low frame rate can't slip through a thin wall.

## v1.5: rounded, softer shapes (Dec 18, 2026)

Asked for by the person: fewer hard edges, like the car, for a more realistic look.
- New: rounded boxes (Runtime/Rounded.cs). Boxes get rounded edges and corners with smooth shading, so light rolls over an edge instead of stopping at a hard line. Same size and place as before; textures keep their scale.
- The car: a rounded body, cabin, hood, trunk, bumpers, lights and windows. The van: rounded cab, cab top, hood and bumpers, and softened panels.
- Rounded too: the condenser, air handlers, tankless heaters and disconnects; all the house's furniture and appliances, and wall-hung things (cabinets, pictures, mirrors); the garage's workbench, shelves, totes and water heater parts; every part of the device, service, generator and subpanel jobs that's thick enough to show it; breakers and the main breaker have molded-looking edges.
- Walls, floors and ceilings stay square so they still meet cleanly.
- Not yet seen in Unity.

## v1.4: detailed assets, logos and labels; renamed Michaels Electrical Simulator (Dec 18, 2026)

Asked for by the person: remodel the assets with logos, writing and labels, more detail, closer to real life, and rename the game from "Panel Game" to "Michaels Electrical Simulator".
- Printed text: a new system prints real text on things (Runtime/Decals.cs with Resources/LitText.shader). The ink takes light and shadow like paint, so labels go dark in a dark attic instead of glowing. Displays (the tankless heater's temperature) glow.
- Main panel: SPARKZ brand under the main, "200 MAIN" on the main's label, ON/OFF by its handle, a load center rating label (200 A, 120/240 V, 30 spaces, service equipment, 22,000 A rating) and a DANGER sticker on the back of the can. Every breaker has its rating printed on its face and its type under it (AFCI, GFCI, DF, 2-POLE, or ARCWELL for the other brand).
- HVAC: the condenser has a COOLRIDGE badge (tons, SEER2), a full nameplate (model, serial, volts, RLA/LRA, fan FLA, MCA, MAX FUSE, R-454B charge) and a WARNING sticker; air handlers get a badge, nameplate, warning sticker and a printed filter (20 x 25 x 1, MERV 8, air flow arrow). Disconnects get rating labels (amps, fused or not, fuse class, NEMA 3R) and ON/OFF; Ampguard fuses are printed with their size.
- Water heaters: the garage tank says HEARTHLINE 50 GAL with a yellow Energy Guide label and an element rating label; the FLOWMARK tankless units have a badge, a rating line, a side rating label (GFCI required) and a glowing 120 F display.
- Device and service work: disconnect covers have rating labels and DANGER stickers; fuses inside are printed; the transfer switch cover has an IRONSIDE label and a two-sources DANGER sticker; the generator has an IRONSIDE badge with its kW; the doorbell transformer has a Class 2 rating label; GFCIs say TEST and RESET; the utility meter has a face with its LCD reading, kWh, UTILITY PROPERTY and its ratings; the meter socket and service disconnect are labeled; the subpanel cover has its brand (SPARKZ or the old ARCWELL) and a circuit directory card that fills in when you do it.
- Your van has your shop's lettering on both sides: MICHAEL'S ELECTRICAL, services, a made-up 555 phone number. The owner's car has license plates.
- Renamed: "Michaels Electrical Simulator" shows bottom right and in How to play, and the Unity project's product name (window title) is set to it by an editor script. The repository and code namespace keep "PanelGame" so nothing breaks.
- Not yet seen in Unity: every label is placed blind; tell us any that float, clip or read backwards.

## v1.3.1: GFCI on every tankless (Dec 18, 2026)

The person's rule: tankless water heaters get GFCI protection wherever they are.
- Gas tankless: the 15 A receptacle circuit needs a GFCI breaker in the utility room too, not just the garage.
- Electric tankless: now needs a 2-pole GFCI breaker (50 or 60 A). Both sizes are sold at the supply house.

## v1.3: HVAC feeds, condensers outside, and lighting (Dec 18, 2026)

Asked for by the person: HVAC heater feeds, tankless receptacle runs, A/C condenser feeds in many sizes using fuses and a fusible disconnect on the outside wall, every job's equipment more detailed, better lighting, heaters in the attic and crawl spaces, tankless in utility rooms and garages, condensers outside.
- New install job: "Air handler heat strip feed". A heat pump air handler with a 5 kW (MCA 30.4 A, MAX 35 A), 8 kW (46 A, 50 A) or 10 kW (56.5 A, 60 A) heat kit, up in the attic on a platform in a drain pan, down in the crawl space on blocks, or standing in the utility room (it replaces the house's own). Its 60 A disconnect hangs beside it. The inspector checks the breaker against MAX and the wire against MCA: 10/2 under 5 kW fails, and 6/2 NM (55 A) under 10 kW fails, so 10 kW takes 6/2 MC (65 A). A breaker under the heat load trips on a cold night.
- A/C condenser job: now 1.5 to 5 tons (MCA 12.4 to 32 A, MAX FUSE/BREAKER 20 to 50 A), wire from 14/2 up to the new 8/2 NM, a 2-pole GFCI breaker in every size (210.8(F)). The condenser sits outside on its pad past the garage's big door with its line set into the wall; the disconnect is on the outside wall.
- Fusible disconnects on about 6 condenser jobs in 10: a 30 A (30 A class fuses) or 60 A (35 to 60 A) disconnect. Click its latch to open the door, then click each pair of fuse clips to put in a fuse from your van (each click is the next size you have). Empty clip: that leg is dead. Under MCA: the fuse blows when the compressor starts. Over MAX FUSE or mismatched: red tag (440.22). Payday takes the fuses off the van.
- Tankless jobs: the gas or electric unit now hangs on the garage wall or the utility room wall (about half each). A garage receptacle needs GFCI (210.8(A)); in the utility room a plain 15 A breaker passes. An electric tankless in the garage replaces the old tank.
- More detail: the condenser has a finned coil, a wire guard, a fan grille with rings and spokes, service valves, an insulated suction line and a liquid line into a line-set cover, an access panel with screws and a nameplate; disconnects have rain hoods, hinges, handles, hasps and liquidtight whips; air handlers have doors, louvers, filters, plenums, flex duct takeoffs, refrigerant lines and a trapped condensate drain; tankless units have a display, isolation valves (red and blue), a gas shutoff and PVC vents. Every metered box got cover screws and a seam.
- Lighting: the three ceiling lights closest to you cast soft shadows (the rest don't, to keep it fast), the garage shop lights too; your flashlight, the attic bulb and the crawl space light cast soft shadows; shadows reach 30 m outside; more lights are drawn per pixel; a warmer ambient.
- Guesses: the air handler and condenser nameplates (realistic but made up), fees, utility room tankless needing no GFCI or AFCI (no 210.8(A) or 210.12 location there unless it's a laundry area: tell us if your AHJ says otherwise). The meter still reads the condenser's disconnect as live with a fuse missing; the power test catches it.
- Not yet seen in Unity: all the new equipment and the shadow changes.

## v1.2: tankless water heaters (Dec 18, 2026)

Asked for by the person: tankless water heaters, and gas units that just need a dedicated 15 A receptacle, as job scopes.
- New install job: "Gas tankless water heater receptacle". The plumber hung a gas tankless on the garage wall; it needs a dedicated 120 V receptacle for its controls, igniter and freeze-protection heaters (about 350 W at most). The manual asks for a 15 A circuit: a 20 A breaker fails, and the receptacle is in a garage, so it needs GFCI (210.8(A)). 14/2 NM, a 15 A GFCI breaker. Fee $285.
- New install job: "Electric tankless water heater". An 11 kW (50 A) or 13 kW (60 A) whole-house unit at 240 V, 6 AWG copper (NM or MC) to a disconnect beside it. Fee $575.
- Sizing rule: a tank water heater is a continuous load (422.13: breaker at 125% of the nameplate). A tankless only heats while water runs, so it's sized by the breaker its manual asks for, and the simulator no longer flags it for running near 80% of its breaker.
- In the garage: a white tankless cabinet with a display, copper pipes, a vent (gas) or a disconnect (electric), and the receptacle or disconnect you meter.
- Guesses: the gas unit's loads, the fees, and treating an electric tankless as not continuous (true for the units' manuals we know of; check the nameplate). Big electric units that need two or three 40 A circuits aren't in yet.
- Not yet seen in Unity: the tankless units are drawn blind.

## v1.1.1: purple van fixed (Dec 18, 2026)

Reported by the person: the service van's textures turned purple.
- Cause: the van shared its materials with the customer's house. Each new job builds a new house and throws the old house's materials away, so the van was left holding deleted materials, which Unity draws bright purple.
- Fix: the van has its own materials now, kept for the whole game.

## v1.1: panel swaps and SER (Dec 18, 2026)

Asked for by the person: panel swaps that re-land the existing circuits, with SER aluminum cable.
- New device job: "Replace the garage subpanel". An obsolete "Arcwell" subpanel on the garage's right wall, fed from a 60 A 2-pole breaker in the main panel, with 4 to 6 circuits: garage receptacles, garage lights, a freezer, a 240 V air compressor (12/2 with its white re-marked), sometimes a 240 V welder (10/2) and bench receptacles. Fee $1,100.
- Half the time the feeder is the old 3-wire kind: 4 AWG aluminum SE cable with a bare neutral and no ground, and every neutral and ground together on one bonded bar. That feeder has to go: pull in new 4-wire aluminum SER (black, red, white, bare) from the left panel.
- The work: breaker off in the main panel, cover off (screwdriver), every wire off the old panel, old panel down, new main-lug load center up (100 A 8-space or 125 A 12-space), new Sparkz breakers snapped in from your bucket, feeder on the main lugs, neutral lug and ground bar, each circuit's hot on its breaker, whites on the neutral bar, grounds on the ground bar, the green bonding screw OUT, every terminal torqued, the circuit directory filled out, cover on.
- Real electricity: the load center's bus legs alternate by row like the main panel; each branch circuit runs to its own loads. Every load on the subpanel has to run at the end.
- Supply house: a "Panels and feeders" section: two load centers and aluminum SER in 6-6-6-8, 4-4-4-6, 2-2-2-4 and 1/0-1/0-1/0-2, by the foot. Breakers for the new panel go in your bucket on this job. Payday takes the panel, every breaker in it and the SER you pulled.
- Inspector: a 4-wire feeder sized for its 60 A breaker (6 AWG aluminum, 50 A, is too small; 4 AWG, 65 A, is right) on the right lugs (215.2(A), 240.4(B), 310.16, 215.6); neutrals isolated, grounds on the ground bar, no bonding screw (250.24(A)(5), 250.142(B), 408.40); each circuit on a breaker its wire can take, 240 V circuits on a 2-pole and 120 V ones on a single pole, a filled-out directory (240.4(D), 240.15(B), 408.4(A)); only Sparkz breakers in a Sparkz panel (110.3(B)); everything torqued.
- Guesses: SER ampacity uses the 75 C column (exposed in the garage, not in insulation), prices and the fee; 2026 NEC section numbers assumed to match 2023.
- Not yet: replacing the main panel itself (a service change with the utility), SER from an outdoor service disconnect to an indoor panel.
- Not yet seen in Unity: the subpanel, its breakers and the bucket breakers are drawn blind.

## v1.0: service work (Dec 18, 2026)

Asked for by the person: meter enclosures, SEU aluminum service cable, a ladder up to where the power comes in, cutting the drop to kill the socket, and tapping it back on with insulated multi-tap connectors.
- New device job: "Replace the meter socket". The lights dim when the A/C starts; the utility found a burned jaw in the old 100 A socket on the garage's driveway wall and wants a new 200 A ringless socket before they set the meter for good. Fee $900.
- The site: the socket on the siding, 2 AWG aluminum SEU up the wall to the weatherhead (strapped), the triplex drop sagging in from a utility pole past the driveway and dead-ended on a clevis, three drip loops tapped under the weatherhead. Below the socket: the SEU to the outdoor service disconnect (2026 mode) or into the wall to the panel (2023 mode), and a #4 bare copper grounding electrode conductor down to the ground rod.
- Your fiberglass extension ladder is footed under the weatherhead (every van has one now; the ladder rack upgrade just gets it off the floor). Click it, or the left panel button, to climb up or down. On the ladder you can look around and work the taps, not walk.
- The steps, enforced like a real job: main OFF (never cut under load), climb, cut both legs, then the neutral last. Lift the cover's latch (on a ringless socket the cover holds the meter in), pull the meter, take the SEUs and GEC off the old lugs, take the old socket down, hang the new one, line on top (L1, L2), load on the bottom (T1, T2), both bare neutrals and the GEC on the neutral block, torque every lug, meter in, cover on, climb back up, tap the neutral on first, then the legs, climb down, main ON.
- Real electricity: the drop feeds the SEU only through the taps you leave on; the meter's blades bridge the line jaws to the load jaws (the burned jaw is a bad contact). Pull the meter with the drop still on and the line lugs stay live (your meter reads 120 V to ground on them) while the house goes dark. Cut the legs and the socket is dead.
- Supply house: a "Meter sockets and service" section: 200 A and 100 A ringless sockets (lugs rated AL9CU) and "Tapline" insulated multi-tap connectors (3-pack). Payday takes the socket and every connector you used off the truck.
- Inspector: line on the LINE lugs and load on the LOAD lugs, both neutrals and the GEC on the neutral block (230.66, 250.24(A), 110.3(B)), a 200 A socket per the work order, the meter in, the cover on, every lug torqued, and the drop tapped back on (110.14(B), 230.81).
- The work order says it plainly: in real life the utility cuts and re-taps the drop, or pulls the meter for you. Call them first.
- Not yet: SER cable (4-wire) for a feeder from an outdoor disconnect to an indoor panel; that comes with panel swaps. The meter-main combo and a 200 A service-rated transfer switch are also later.
- Guesses: socket and connector prices, the fee, the jaw resistance, 2026 NEC section numbers assumed to match 2023.
- Not yet seen in Unity: the socket, the drop, the pole and the ladder are drawn blind.

## v0.9: standby generators (Dec 18, 2026)

Asked for by the person: whole-home generators as job scopes.
- New device job: "Hook up a standby generator". A 10 kW or 14 kW generator sits on its pad by the garage's big door, its 6/3 or 4/3 feeder pulled to a weatherproof junction box on the garage wall and capped. The same box splices the essential-loads panel (furnace, fridge, well pump) straight through to a 50 or 60 A 2-pole breaker in the main panel.
- Replace the junction box with an outdoor automatic transfer switch: the main panel's feed on UTILITY (N1, N2), the generator on GENERATOR (E1, E2), the essential-loads panel on LOAD (T1, T2), the three neutrals on its neutral bar (solid neutral), the grounds on its ground bar, every lug torqued.
- Real electricity: the generator is two 120 V windings with its neutral carried through the transfer switch to the service bond. When the transfer switch sees less than about 180 V on UTILITY and the generator's switch is in AUTO, the generator starts and the switch moves the load over. Nothing feeds back up the utility side.
- Test it like on a real job: turn the transfer switch's breaker OFF in the main panel; the generator should pick up the essential loads (the job checks this before the inspector). The generator's AUTO/OFF switch is on the left panel; the generator's label shows RUNNING while it carries the load.
- Supply house: "Generators and transfer switches" with a 50 A and a 100 A transfer switch.
- Inspector: utility, generator and load on the right lugs and all three neutrals on the bar (702.5, 110.3(B)), the transfer switch rated for the generator's output breaker, grounds on the ground bar (the generator's frame grounded through its feeder), cover closed, lugs torqued.
- Not a whole-house 200 A service-rated transfer switch yet: that goes in at the service, so it comes with the service work in v1.0.
- Guesses: prices, generator sizes and loads, fees; the NEC section numbers for 2026 are assumed to match 2023.
- Not yet seen in Unity: the generator and transfer switch are drawn blind.

## v0.8: doorbells (Dec 18, 2026)

Asked for by the person: doorbell circuits, transformers and chimes as job scopes.
- New device job, two kinds: "Fix the doorbell" (nothing happens at the button; the transformer's primary burned open) and "Power a video doorbell" (the customer put one in and it keeps rebooting on the old 16 V 10 VA transformer).
- The transformer hangs on a junction box on the garage's back wall, right of the panel: a 14/2 from a garage circuit into the box, the transformer through its knockout with its black, white and green leads wire-nutted to the circuit inside, and 18/2 bell wire (red to the chime's TRANS, white to the button and on to FRONT) on its two low-voltage screws outside the box.
- Real electricity: the transformer steps the circuit's 120 V down (16/120 of whatever its leads see, behind its winding's resistance), isolated from ground. Your meter reads 120 V on a dead transformer's leads and 0 V on its screws. The chime rings at about 9 to 18 V; a 24 V furnace transformer makes it slam and buzz.
- Press the doorbell from the left panel: you hear a two-note ding-dong (made in code), or nothing, or a harsh buzz. The job needs one good ring before the inspector.
- The bell wire and the low-voltage screws can be worked with the box's cover on and the circuit live (no zap risk); the 120 V splices need the cover off.
- Supply house: a "Doorbells and low voltage" section with a 16 V 10 VA and a 16 V 30 VA doorbell transformer, and a 24 V 40 VA control transformer (the wrong one for a chime).
- Inspector: the transformer matches the chime (16 V) and the video doorbell (30 VA) (110.3(B)), bell wire never spliced in with the 120 V wiring and no 120 V on the low-voltage screws (725.136(A)), the green lead spliced to the ground, the junction box's cover back on (314.25, 314.28(C)), splices tight and no loose ends.
- Guesses: the 2026 NEC section for Class 2 separation (725.136(A) as in 2023), transformer prices, the chime's resistance and ring range, fees.
- Not yet seen in Unity: the transformer and bell wire are drawn blind.

## v0.7: outdoor A/C disconnects and weatherproof receptacles (Dec 18, 2026)

Asked for by the person (the first part of a long list; doorbells, generators and service work come in the next builds):
- New disconnects at the supply house: a 60 A non-fused (NEMA 3R, rainproof), a 30 A fusible and a 60 A fusible (both NEMA 3R). The 30 A non-fused one from v0.4 stays indoor-only (NEMA 1).
- Cartridge fuses ("Ampguard" dual-element time-delay, sold in pairs): 15 to 30 A (30 A class) and 35 to 60 A (60 A class). A 30 A disconnect only takes 30 A class fuses, a 60 A one only 60 A class.
- New device job: the A/C condenser's disconnect, outside. The condenser sits on its pad by the garage's big door, with the old disconnect gone and the circuit spliced to its whip in a weatherproof junction box. Read the nameplate (MCA and MAX FUSE, on the unit and in the work order), take the junction box off, hang a fusible 3R disconnect, land the panel on LINE and the whip on LOAD, torque the lugs, and snap a fuse into each pair of clips (empty hand pulls one back out). The inspector checks 440.12(A) (disconnect at least 115% of the compressor's load current), 440.22 and the nameplate (fuses at or under MAX FUSE, never under MCA, both the same), 110.3(B), and that it's rainproof. A missing fuse leaves that leg open and the condenser gets no 240 V.
- New device job: the outdoor receptacle on the garage wall beside the big door. An old indoor-grade GFCI under a cracked flat cover quit. Put in a weather-resistant, tamper-resistant GFCI (15 or 20 A to match the breaker) under an in-use (bubble) cover. The inspector checks 406.9(A) and (B)(1): weather-resistant receptacles outside, and an in-use cover in a wet location.
- Supply house: an "Outdoor" section (WR/TR GFCIs and receptacles, 15 and 20 A, the in-use cover and a flat weatherproof cover), a "Fuses" section, and the new disconnects under "Disconnects".
- Already in the game from earlier builds, for reference: water heater circuits and A/C condenser circuits run from the panel (v0.1 to v0.3 panel jobs), baseboard heat circuits, and the 30 A water heater disconnect job (v0.4).
- Guesses: prices of the new disconnects, fuses and covers; the condenser nameplates used (MCA 16.2 to 24.1 A, MAX FUSE 30 to 40 A); how often each job comes up. The 2026 NEC section numbers are assumed the same as 2023's.
- Not yet seen in Unity: the condenser, the weatherproof box and covers, and the fuse clips are drawn blind. Tell me if anything floats or sits in the wrong place.

## v0.6.1: spent materials, device colors, cleaner corners (Dec 18, 2026)

Asked for by the person:
- Rough-in: when a coil, a stack of boxes or a carton runs out, it leaves the grid on the floor and gets tossed in the back corner of the room (north-east, away from the doorway): cartons broken down flat, an empty coil's wrap balled up, the bag a stack of boxes came in. If you're still holding it when it runs out, it goes on the pile when you let go.
- Rough-in: cables that go through a bored corner stud now turn the corner behind both walls' studs, where the two walls' cavities meet. Before, they cut across the inside corner and stuck out past the stud faces (where the drywall goes). Cables fanned out side by side up a stud also stay inside the stud depth now, and near a corner they fan through the right wall. A new core test checks that no cable gets past the stud faces.
- Device jobs: the customer now asks for a color: white, ivory, light almond, black or gray, with a plate to match. On a receptacle swap they may also want a decorator receptacle, or a standard duplex like the others. It's in the work order, and the inspector writes up the wrong color, the wrong style, or an old plate that doesn't match ("customer's request").
- Supply house: a section for each color (ivory, light almond, black, gray) with every receptacle, GFCI, switch and dimmer in that color, and both wall plates in 2-packs. White stays as before. The van's device kit is still white, so a colored job means a stop at the supply house.
- Guesses: how often each color is asked for (white 45%, ivory 30%, black 9%, light almond 8%, gray 8%) and the colored plate prices.

## v0.6: a different house and customer each job (Dec 18, 2026)

Asked for by the person: more than one house, so every job is a different customer, generated procedurally.
- Each work order now comes with its own customer (a made-up family name, shown on the work order, the HUD and the job's first message) and its own single-story ranch, generated from a seed. About 85% of jobs get a generated house and the hand-built 1970s rancher still turns up now and then.
- Generated floor plans: a laundry room off the garage (the garage door always opens into it), a utility room most of the time, one or two bedrooms along the garage side, a hallway, a main bedroom with its own bath, a hall bath, an office or another bedroom, and a kitchen, dining room and living room on the open side. Room sizes, door positions and swings, windows, flooring (oak, tile, carpet, vinyl), wall paint, siding, shingle and front door colors all vary. Every room is reachable, every outside wall gets windows (never on the garage wall), and there's a front door and a back slider.
- Generated rooms are furnished from their own walls: beds against a wall with no door, nightstands, dressers, closet doors, a TV and ceiling fan in the main bedroom; a desk, monitor and bookshelves in an office; a kitchen counter run with fridge, range and microwave, a sink under the window, dishwasher, uppers, and an island when there's room; a dining table with chairs and a chandelier; a living room with a TV wall, sofa, coffee table and armchair; baths with a tub or glass shower, vanity, mirror, toilet and exhaust fan; washer and dryer in the laundry; air handler, freezer and shelving in the utility room.
- Code items in every generated house: GFCI receptacles along the kitchen counter about every 4 ft (210.8(A)(6), 210.52(C)(1)), a GFCI beside each bath vanity (210.8(A)(1), 210.52(D)), a GFCI and a 30 A dryer receptacle in the laundry (210.8(A)(10)), smoke alarms in each bedroom and the hallway (IRC R314.3), a light switch on the latch side of each room's door, and outlets along the walls as before.
- The attic hatch is in the hallway; the crawl space hatch is in the utility room (or the hallway when there's no utility room). The attic, crawl space and roof are sized to each house.
- Furniture keeps door swings, hatches and the path between doorways clear. If a room's furniture would still cut off a doorway or a switch, that room's furniture stops being solid so you can't get trapped.
- Not yet seen in Unity: the furniture layout is worked out from the walls and checked in code only. Tell me about anything floating, overlapping or blocking a door.

## v0.5.9: graphics pass 1 (Dec 17, 2026)

Picked by the person: upgrade the look in place first (same renderer), URP later.
- New realistic surfaces made in code (Runtime/Surfaces.cs, no texture files): SPF lumber with grain, growth rings and knots; OSB flakes; drywall; orange-peel paint; troweled concrete with pinholes and hairline cracks; roofing felt; kraft cardboard; brushed metal. Each has a matching bump (normal) map, so light rakes across the grain, the flakes and the pores.
- Real-size textures: boxes made with these materials get UVs in meters, so a stud and a whole wall show the same grain size instead of stretching, wood grain runs along the board, and neighboring boards are offset so they don't match.
- Bump maps added to the house's oak floors, tile, carpet, the siding, shingles and fence, and to every painted or metal part (the panel, boxes, conduit).
- Quality: shadows reach 14 m with 4 cascades at very high resolution, 4x anti-aliasing, anisotropic filtering, 8 per-pixel lights.
- Reflection probes in the garage and the bonus room, so metal reflects the room around it.
- Not yet seen in Unity: the texture look (colors, scale, bump strength) is tuned blind and may need a pass once you've played it.

## v0.5.8: no room limit, send it back anytime (Dec 17, 2026)

- Rough-in: no limit on how much you carry into the bonus room. The only limit is what's on your van. Everything is laid out in rows across the floor, a row further in as each one fills.
- Every coil, stack and carton in the room can go back to the truck at any time, even after you've pulled, nailed up or stapled from it (what's already in the walls stays there). There's also a "Send it all back to the truck" button.

## v0.5.7: van screen fix (Dec 17, 2026)

- Fix: on a rough-in job the van's "On the truck" tab came up blank. v0.5.6 looked up every item as if it might be a cable, and the cable lookup throws on a box or a carton. Now it checks what the item is first.
- If a van tab ever throws again, the window shows the error in red instead of going blank (and Unity's Console logs it).

## v0.5.6: carry in more than one (Dec 17, 2026)

- On a rough-in job you can now carry in several coils, stacks and cartons of the same material, as many as the job needs. Each trip from the van brings one more unit: a 250 ft coil of cable, a stack of 10 boxes, a carton of 100 staples, 10 nail plates or 25 wire nuts. What you've carried in (up to what's on the van) is what you can pull, nail up and use. Room: 6 coils, 8 stacks, 6 cartons. Unit sizes are guesses. The garage table and the device bucket still hold one of each.

## v0.5.5: rounded cable bends (Dec 17, 2026)

- Pulled cables now sweep round their corners (a curve about 2 in in radius, drawn as a short arc) instead of turning in a sharp point with a ball at the joint. Where a cable jogs between lanes at a shared hole it still has a joint. Look, not rules: the inspector doesn't check bend radius yet (NM's minimum is 5 times its diameter, 334.24). Not yet seen in Unity.

## v0.5.4: second hammer hit (Dec 17, 2026)

- Fix: the second and later hammer hits on a staple were refused with "There's already a staple there", so a staple stayed at one hit. Hits 2 to 5 now count.

## v0.5.3: cables no longer overlap (Dec 17, 2026)

- Rough-in cables that share a hole or run along the same stud face now lie side by side (stacked in a level run, fanned through the wall's thickness on a vertical one) instead of drawing on top of each other. Staples follow their cable. Not yet checked on screen in Unity: the lane spacing (about one cable width) is a guess.

## v0.5.2: hammering staples (Dec 17, 2026)

- Stapling with the hammer now takes hits instead of a random chance: the first click starts a staple, the third sets it, the fourth is snug, and the fifth crushes the jacket. Hover a staple to see its hit count. A started staple (1 or 2 hits) stands proud of the cable, doesn't hold it, and gets written up at the rough inspection. The staple gun still sets a staple in one shot and never crushes.

## v0.5.1: labels (Dec 17, 2026)

- Your bucket on a device job now has a "Your bucket" label over it, so it's easy to find by the box.
- Every label in the world is now blue (tools, the panel's wire labels, knockout hints, box labels), except the breakers' amp labels (white) and the main's MAIN ON / MAIN OFF (red / green).

## v0.5: rough-in (Dec 17, 2026)

- Rough-in work orders (about 1 in 5 jobs): wire a new bonus room addition behind the garage while its walls are still open. Three scopes: six receptacles daisy-chained on a 20 A circuit and home-run to the panel; a ceiling fan with its light, on two switches (14/2 home run into a 2-gang switch box, 14/3 from there up to a fan-rated box); or the whole room.
- The addition is framed for real: 2x4 and 2x6 studs 16 in on center, bottom and double top plates, king and jack studs, headers and cripples at the doorway and two windows, 2x8 ceiling joists, a shed roof dried in with felt, OSB sheathing outside. Its south wall is the garage's panel wall seen from behind, with a doorway cut into it left of the panel; the panel's can sits in its bay with the house's existing circuits coming down into its top. Two tripod work lights light it.
- The builder marked where every box goes (orange outlines with the box's name). Take a box from a stack you brought in and click its mark. New-work boxes: 1-gang 18 and 22.5 cu in, 2-gang 32 cu in, a round ceiling box, and a fan-rated ceiling box. R sets the box's depth gauge (1/2 in out, 5/8 in out, or flush): the front edge has to end up flush with the drywall the work order names.
- Drill (1 on the belt): click a stud where you want the hole; Shift-click another stud on the same wall bores the whole row at that height. A king stud and its jack get bored together. Bore a top plate to go up into the attic and over the joists. R changes the bit: 3/4, 1 and 1-1/4 in spade bits, and with the Kestrel kit a 7/8 in auger bit and a 2 in hole saw. You can't bore the studs right beside the panel's can.
- Pulling cable: take a coil, click the box (or the panel's can) where the cable starts, optionally click holes to steer it, then click where it ends. It runs the shortest way through the holes you've bored: up the stud from the box, through the row, around corners, or up through a top plate and across the attic over the joists. Each pull leaves about 10 in in a box and 3 ft at the panel. Right-click a cable twice with an empty hand to pull it back out (it's scrap).
- Hammer: click a cable to drive a staple (hit it too hard and you crush the jacket, more often when you're tired), a hole or the stud face over it for a steel nail plate, a box to pry it off. Right-click a cable with the hammer pulls a staple. The Kestrel staple gun staples twice as fast and never crushes.
- Empty hand on a box: make it up (jackets stripped back, grounds spliced with a pigtail and a wire nut when two or more cables come in, conductors folded in).
- The rough inspection checks: every box up, the right box for the job (fan-rated for the fan, 2-gang for two switches), boxes set out flush with the finished wall and ceiling (314.20), box fill (314.16), every box connected to the panel with one home run per circuit and no loops or cross-connected circuits, 12 AWG on the 20 A circuit (240.4(D)), 3-wire from the switches to the fan, the light circuit's power into the switch box (404.2(C)), holes 1-1/4 in from the face or a nail plate (300.4(A)(1)), holes no bigger than 40% of a bearing stud or 60% of others (IRC R602.6), staples within 12 in of a box (8 in at a 1-gang box with no clamps) and every 4-1/2 ft (334.30, 314.17), no crushed cable (334.30), boxes made up with grounds spliced (250.148). No power test: the job ends at the rough inspection, and the trim-out comes in a later build.
- Truck and supply house: new-work boxes (cases of 25, packs of 10, fan boxes each), a box of 500 insulated cable staples, and a box of 25 nail plates. Your van gets a rough-in kit once: boxes, staples, nail plates and a 50 ft coil of 14/3. On a rough-in job, what you carry in from the van goes on the bonus room floor instead of the garage table.
- The drills, the spade bits and hammer, the staple gun and the hole saw kit in the tool tree now work. The cordless drill and the right-angle drill bore faster, the impact driver screws boxes up faster, the wire reel rack speeds pulls.

Guesses and assumptions to check:
- The 2026 NEC section numbers in the rough inspection are the 2023 ones (314.16, 314.17, 314.20, 314.27(C), 300.4(A)(1), 334.30, 250.148); no renumbering was found in what's published about the 2026 Chapter 3 changes. The 2026 edition also requires cable staples and straps to be listed (UL 2239) and cable ties to be listed (300.13(E)), per [EC&M](https://www.ecmag.com/magazine/articles/article-detail/wired-for-change-chapter-3-of-the-2026-nec); every staple in the game is a listed one.
- Hole limits are the IRC's for studs (R602.6: 40% of a bearing stud's width, 60% of a non-bearing one), and the 5/8 in edge distance isn't checked. Top plates: a hole over half the plate's width fails.
- How the box makeup counts wire nuts, the cable lengths left in boxes, box fill counts for the 2-gang box's clamps, the crush chance with a hammer, prices for boxes, staples and nail plates, and job fees are guesses.
- Pulling a cable out of the wall turns all of it into scrap; in real life you'd sometimes reuse a long piece.

## v0.4: device work (Dec 17, 2026)

- Device work orders (about 3 in 10 jobs): replace a worn receptacle (at the end of a run, or in the middle with the outlets past it fed through its screws), put in a GFCI (a bathroom, or the first receptacle on the laundry circuit so it protects the rest of the room), put an LED dimmer on a room's light, and replace the water heater's junction box with a 30 A non-fused disconnect.
- The box opens up in the house: the job's receptacle or switch is cut into the drywall as a real single-gang box with its plate, the old device, the cables coming in (labeled A and B, but not which one comes from the panel), the grounds twisted together with a pigtail to the green screw, and every screw and wire end clickable. Look at: Box walks you there, and V beside it gets you up close.
- The work, step by step: a screwdriver takes the plate off and backs out the mounting screws, so the device comes out of the box on its wires. Set the new device out in front, move each wire across (empty hand on a wire, then on a screw), tighten each screw, set the old device aside, screw the new one into the box and put a plate on. Brass is for the hot, silver for the neutral, green for the ground. A GFCI has LINE and LOAD screws (a yellow sticker covers LOAD), and it ships tripped: turn the power on, press RESET, then TEST and RESET again before you finish.
- Splices: Latchway lever connectors (made up: 3 ports, gray body, black levers) and twist-on wire nuts (up to 4 wires; one alone caps a wire). Buttons in the left panel cut black, white and bare (or green) pigtails from scrap.
- Your bucket: on a device job, what you bring in from the van goes in a bucket by the box instead of on the garage table. The old plate goes there when you take it off, and the old device when you're done with it.
- The water heater disconnect: take the junction box's cover off, untwist its three wire nuts, hang the disconnect, land the panel's black and taped white on LINE (L1, L2), the whip's black and red on LOAD (T1, T2) and both grounds on the ground bar, torque the lugs, close the cover and turn the handle on. Like a real one, the cover won't open with the handle ON. The disconnect (about $64) isn't in the van's starter stock: buy one at the supply house.
- New service call: half the outlets in a room are dead because the last working receptacle was back-stabbed and the push-in feeding the rest of the room burned open. Pull the wires out of the back-stab holes, wrap them under the screws and close it back up.
- The meter, pen and clamp work in the box: a receptacle's slots, any screw, any wire end, any single wire. A switch you're working on runs its room's light for real (and the dimmer's slider dims it).
- New inspector checks for device work: the device the work order asked for, screwed in and plated, every conductor terminated, one wire per screw, tight connections, polarity, the device grounded and the grounds spliced so the device can come out, tamper-resistant and AFCI/GFCI protection on a replacement receptacle, the receptacle's rating, GFCI LINE and LOAD, a switch that opens the hot, and a white used as a hot re-marked.
- At the supply house: 15 A and 20 A tamper-resistant receptacles (duplex and decorator), GFCI, AFCI and dual-function receptacles, a rocker switch, an LED dimmer, the 30 A disconnect, duplex and decorator plates, and lever connectors. Your van gets a starter kit of devices, plates and lever connectors once.
- Meter fix: a probe on a wire that connects to nothing (an open ground, an empty screw) now reads 0 V against anything, the way a real meter does, instead of picking up a voltage it couldn't see.

Guesses and assumptions to check:
- The 2026 NEC moved device-type switches into Article 406 ([EC&M](https://www.ecmag.com/magazine/articles/article-detail/switched-on--what-s-new-in-chapter-4-of-the-2026-nec), [Building Code Forum](https://www.thebuildingcodeforum.com/forum/threads/device-type-switches-now-live-in-article-406-of-the-2026-nec.39092/latest)), and 406.12(D)(3) is its GFCI replacement rule. The other 2026 section numbers the inspector quotes for device work (406.12(D)(4) and (D)(5), 406.14, 406.16, 406.26, 406.30(B), 406.40(A) and (B)) are unverified guesses.
- Device and plate prices, job fees and the AFCI receptacle shipping tripped like a GFCI are guesses.
- A worn GFCI or a missing one gets replaced with a GFCI receptacle; a dual-function receptacle counts as one too.
- The disconnect's cover interlock and its torque label are modeled on general-duty non-fused disconnects in general, not any one product.

## v0.3: supply house and service truck (Dec 17, 2026)

- Your service van (a plain white cargo van, no brand) is backed up to the garage door, which is open now, with a driveway, a fenced side yard and a roof on the house. The table starts empty: walk out to the van (or use Look at: Van), click it or press T, and put this job's breaker, cable and connectors on the table. Anything you don't need goes back on the truck.
- Truck stock: the van starts with what a residential electrician carries (14/2 and 12/2 Romex, a little 10/2, common breakers, 3/8 in Romex connectors, wire nuts). A job's materials come off the truck when you get paid: the breaker, the feet of cable the run took (each coil's tooltip says how much), a connector and any wire nuts.
- Supply house: Bus Bar Electric Supply (a made-up name). 250 ft boxes (125 ft for 8 and 6 AWG) or 50 ft coils, breakers, connector bags and wire nuts. Pay cash, or put up to $750 on your account; it comes out of your next payday. Restocking from the payday screen is free. A run in the middle of a job takes 40 minutes (30 with the stacking bins) and 8 energy. Estimating gets you 5% off per level.
- Van upgrades, paid in cash, and you can see each one on the van. Storage: steel shelving, Torvik stacking bins (low-stock warnings, faster runs) and a high-roof van. Racks: ladder rack, conduit tube and wire reel rack (their jobs come in later builds).
- More materials. Romex: 14/2, 12/2, 10/2, 6/2, 14/3, 12/3, 10/3, 8/3, 6/3. MC: 14/2, 12/2, 12/3, 10/2, 10/3, 8/3, 6/2, 6/3. 2-pole breakers 15 to 60 A (new 25, 35 and 45 A) and 2-pole GFCI breakers (30, 40 and 50 A). 3/4 in Romex and MC connectors for 8 and 6 AWG; 3/8 in ones fit 14 through 10.
- 3-wire cable has a black, a red and a white. On a 120 V circuit, land one hot and cap the spare with a wire nut. On a 240 V-only load, cap the white (or leave it on the neutral bar).
- New work orders: water heater (two 4,500 W elements, 30 A max on its nameplate), central A/C condenser (random nameplate MCA and max breaker), electric dryer (30 A, 4-wire) and range (40 or 50 A, 4-wire), and a dishwasher. Each has a stand-in by the panel with a pilot light: the water heater disconnect, the A/C disconnect, a 14-30R or 14-50R receptacle, the dishwasher's junction box.
- New inspector checks: breaker within the appliance's nameplate (110.3(B), 422.11), A/C sized to its MCA and max breaker (440.4(B), 440.22, 440.32; 240.4(G) lets the breaker go above the wire's usual limit), 4-wire for new dryer and range circuits (250.140), spare conductors capped and not on a breaker (110.14(B)), connector sized for the cable (110.3(B), 312.5(C)), water heater sized at 125% (422.13).
- Dryer and range circuits run both halves for real: the 240 V heat between the hots, the 120 V motor or clock from the black to the neutral. The meter reads X-Y, X-N, Y-N and N-G at the receptacle; a red and white swapped, a missing neutral or a neutral on the ground bar each show up the way they would in a house.
- Tool tree: a new Rough-in branch (spade bits and hammer, staple gun, hole saw kit), and the conduit branch now has a fish tape and knockout punch, benders, and a cordless cutter. These are for later builds.

Guesses and assumptions to check:
- Prices are guesses, except three cable prices taken from a supply house's online list in Dec 2026 (12/2 NM 250 ft $144.57, 10/3 NM 250 ft $331.08, 6/3 NM 125 ft $472.59). Job fees, upgrade prices and the $750 credit limit are guesses.
- A/C condensers need GFCI protection in both code eras. 210.8(F) Exception No. 2, which let listed HVAC equipment skip GFCI, expired September 1, 2026. A proposal to extend it to 2028 (TIA 1924) was rejected by Code-Making Panel 2; an appeal was to go to the NFPA Standards Council at its Dec 15-16 meeting, and the result wasn't published when this build was made. Some states have variances (Colorado's runs to Nov 18, 2027). Sources: [NAHB](https://www.nahb.org/blog/2026/08/sept-1-deadline-for-outdoor-air-conditioners-gfci), [EC&M on the TIA](https://www.ecmweb.com/national-electrical-code/article/55399136/tia-proposed-to-extend-expiration-date-of-sec-2108f-exception-no-2), [EC&M on Colorado](https://www.ecmweb.com/national-electrical-code/news/55423870/colorado-grants-one-year-gfci-variance-for-outdoor-hvac-equipment).
- Dryer and range receptacles need GFCI under 210.8(A) (laundry areas and kitchens, receptacles up to 250 V), and the dishwasher needs GFCI (210.8(D)) and AFCI. The 2026 rules for these new jobs were assumed to match the 2023 NEC.

## v0.2: real electricity (Dec 17, 2026)

- Real electricity: the whole house is solved as a circuit, from the utility transformer through the service, the panel and every existing circuit out to its receptacles and loads. Current goes out on the hot and back on the neutral, or on the ground when something's wrong.
- Working multimeter: click a receptacle for hot to neutral, hot to ground and neutral to ground, or place red and black probes on any two points (breaker terminals, bus stabs, bar screws, existing wires, main lugs, feeder conductors, the main neutral lug, the can). M switches volts and ohms. Everyone starts with a basic meter; the Ohmline reads tenths and beeps for continuity.
- Voltage pen reads the real wiring, and calls out a live neutral or ground.
- Clamp meter is now a tool you hold: clamp any conductor, a whole cable, or the feeder ground.
- Service calls (about a third of work orders): loose neutral (about 40 V neutral to ground), loose hot, loose service or feeder neutral (lights brighten and dim), lost shared neutral on a kitchen multi-wire circuit, open ground with a leaky appliance, and a tripped GFCI the owner can't find. Fix it with a screwdriver or the GFCI's RESET button; finding it with your meter first pays a bonus.
- Every receptacle in the house is fed by a real breaker in that job's panel. GFCI receptacles have working TEST and RESET buttons.
- House and garage lights follow the voltage on their circuit: dim, too bright or dark. Your flashlight comes on in a room with no power.
- Two receptacles in the garage: a GFCI at the workbench and a duplex on the panel wall.
- The utility room's receptacles are on the hallway circuit, and every house has its dryer circuit.

## v0.1: first playable build (Dec 17, 2026)

- Wire a 30-space, 200 A Sparkz load center to the NEC, with a 2026 code mode (the indoor panel is a feeder panel, bond screw out) and a 2023 mode (the indoor panel is service equipment).
- Hands-on 3D workspace: breakers, cable, connectors and tape on a table; screwdrivers and testers on a tool belt; hand-operated main and branch breaker levers; live work with zaps.
- Random work orders on scrambled panels, including a 240 V baseboard heater and a hardwired EV charger on 6/2 MC with a 60 A 2-pole breaker.
- Inspector, pay and XP; career with a tool tree, skills, ranks, fatigue and energy pouches.
- First-person walking, a furnished garage, and an 11-room rancher with an attic and a crawl space.
