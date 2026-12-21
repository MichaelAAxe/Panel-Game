# Michaels Electrical Simulator

(Formerly "Panel Game". The repository and the code namespace keep the old name, PanelGame, so nothing breaks.)

An electrician game built on the US NEC and real US materials. Add new circuits to a lived-in house's 200 A panel and pass the inspector, swap receptacles, GFCIs and switches out in the house, rough in a new addition's open walls (bore studs, nail up boxes, pull and staple Romex), or take service calls where something in the house is really wrong and track it down with your meter. Electricity is simulated for real: current goes out on the hot and comes back on the neutral (or, when something's wrong, the ground), so every meter reading is the real one.

See [CHANGELOG.md](CHANGELOG.md) for what changed in each version.

## Open it in Unity

1. Unzip this folder somewhere, for example `Documents\panel-game`.
2. In Unity Hub, choose **Add > Add project from disk** and pick the folder. Open it with any Unity 6 editor.
3. When Unity finishes importing, press **Play**. The game builds itself in whatever scene is open; no scene setup needed.

## Make a game you can launch without Unity

Open the project in Unity once, then use the menu **Michaels Electrical Simulator > Build Windows game**. It builds a regular Windows game into `Builds/Windows-v<version>/` in the project folder and opens that folder. Double-click `MichaelsElectricalSimulator.exe` to play. To share it, zip the whole folder (the .exe needs the `_Data` folder and the DLLs beside it). Builds stay out of git.

## How to play

You're standing in the owner's garage in first person, facing the panel. Your tools are on your tool belt. Your materials are on your service van in the driveway, out the open garage door on the left: bring what the job needs in to the table.

| Key | Does |
| --- | --- |
| W A S D / arrows | Walk (Shift to run) |
| Mouse | Look around (needs the legacy Input Manager, which new projects have on "Both"; otherwise hold the right mouse button and drag) |
| Left click / E | Use what's under the crosshair: pick up, install, land, tighten, flip a lever |
| Right click / Q | Put back what's in your hand, or let go of a wire |
| N | Work order board: skip this job, pick the kinds of work you want |
| 1-7 | Grab a tool from your belt (or look down and click it) |
| Scroll | Lean in (zoom) on small terminals |
| Tab | Free the mouse to use the menus on the sides; Tab again to walk |
| V | Switch to the inspect camera (right-drag to orbit, scroll to zoom) and back. Standing at a device job's box, V gets you up close to it |
| M | Switch the multimeter between volts and ohms (while you hold it) |
| I | Call the inspector |
| R | Rough-in jobs: change the drill bit (drill in hand) or a box's depth gauge (box in hand) |
| T | Truck screen: what's on the van, the supply house, van upgrades, tool tree |
| B | Pop a Buzz pouch |
| C | Career screen |
| F | Finish the job and get paid. If something is still missing, it tells you the next step (the "Next:" line in the top right says the same) |
| Enter | Done typing in the panel directory box (Tab also works and takes you back to walking) |

If the mouse doesn't turn your view, open Edit > Project Settings > Player > Active Input Handling and pick "Both".

You start at the panel. The folding table to the right starts empty: walk out the garage door to your van (or press the Van button under Look at), click it or press T, and put this job's breaker, cable and connectors on the table. Your tools are on your belt. Use the Look at buttons (Panel, Table, Tool belt, Van), or right-drag to look around and scroll to zoom.

- Click anything on the table or your belt to pick it up. Right-click puts it back.
- Breaker in hand: click an empty space to snap it on the bus. With an empty hand, click your breaker to take it back out.
- Connector in hand: click the knockout at the top right. 3/8 in connectors fit 14 through 10 AWG cable; 8 and 6 AWG need a 3/4 in one. MC cable needs an MC connector.
- Coil in hand: click the knockout to pull the cable in. The run takes the feet shown on the coil's tooltip, off the truck.
- 3-wire cable (black, red, white): land what the circuit uses. Hold the wire nuts and click a spare conductor's end to cap it (click again to take the nut off).
- Empty hand: click a wire end, then a terminal to land it. Right-click lets go.
- Screwdriver in hand: click a terminal to tighten it. A plain screwdriver only snugs it; the torque screwdriver is what passes NEC 110.14(D). Breaker screws take the #2 square or a flat blade; bar screws are slotted. Loose screws glow orange and torqued screws get a green torque-seal mark.
- The panel starts live. Click the main breaker's lever (top of the panel) to turn it OFF before you work. You can work it hot, but slips and live terminals zap you.
- Every breaker lever works by hand. New breakers go in OFF. When you're done, turn the main ON and your breaker ON to run the day. A tripped breaker sits in the middle: click it once to push it to OFF (reset), then again for ON.
- Type a name in the panel directory box and call the inspector.
- Switch the code era between the 2026 NEC and the 2023 NEC at the top left.
  - 2026 NEC: an outdoor emergency service disconnect feeds this panel, so it is a feeder panel. Take out the green bonding screw with a flat screwdriver and keep grounds off the neutral bar.
  - 2023 NEC: this panel is the service disconnect. Leave the bonding screw in.

## Rough-in jobs

Some work orders are a rough-in: the new bonus room behind the garage is framed with its walls open, through a doorway cut in the panel wall left of the panel. Bring coils of Romex, stacks of new-work boxes and cartons of staples, nail plates and wire nuts in from the van: they go on the bonus room floor.

- The orange outlines are the builder's marks. Take a box from a stack and click its mark; R sets how far the box sticks out past the studs (match the drywall).
- Drill: click a stud to bore it, Shift-click another stud on the same wall to bore the whole row. Bore a top plate to get up into the attic. R changes the bit.
- Coil in hand: click the box (or the panel's can) the cable starts from, any holes you want it to go through, then where it ends.
- Hammer: staple a cable (click the staple 3 times to set it; a 5th hit crushes the jacket), nail a plate over a hole that's too close to the face, pry a box off. The staple gun is faster and never crushes a jacket.
- Empty hand on a box: make it up. Then call the inspector for the rough inspection.

## The house

Every job is at a different customer's house. The garage is the same each time, and it's attached to a furnished single-story ranch that's generated for that job (now and then it's the hand-built 1970s rancher). The doorway at the back of the garage always opens into the laundry room; from there a hallway leads to the bedrooms, two baths, an office or another bedroom, the kitchen, dining room and living room, and usually a utility room. Room sizes, doors, windows, floors, paint and siding change from house to house. Every room has its own ceiling light on a working switch (click a switch or press E on it), outlets where code wants them, and smoke alarms.

- Attic: click the hatch in the hallway ceiling (or press E) to pull down the ladder and climb up. You crouch lower toward the eaves. Click the hatch panel to climb back down.
- Crawl space: click the hatch in the utility room floor (or the hallway floor when the house has no utility room) to drop down. Look up at the light from the hatch and click it to climb out.
- A flashlight comes on in the attic and crawl space.
- "Look at panel" and "Look at table" walk you straight back to the garage. The inspect view (V) works in the garage, and up close at the box on a device job.

Every receptacle in the house and garage is fed by a real breaker in that job's panel, and every room's lights run on a real circuit: they dim on a bad neutral, get too bright on a lost service neutral, and go dark with the main off (your flashlight comes on in a dark room). Service calls send you into the house to test them.

Fans and in-wall work come in later builds.

## Device work

About 3 in 10 work orders are device jobs out in the house: replace a worn receptacle, put in a GFCI, put a dimmer on a room's light, put a 30 A disconnect on the garage water heater, put a fused rainproof disconnect on the A/C condenser outside, replace the outdoor receptacle with a weather-resistant GFCI under an in-use (bubble) cover, or fix a doorbell (a dead transformer, or a video doorbell that needs a 16 V 30 VA one). A doorbell's transformer is on a junction box beside the panel: its leads splice to the circuit in the box, the bell wire goes on its low-voltage screws, and the left panel has a button to press the doorbell. Generator hookups: replace the junction box by the standby generator with a transfer switch (utility, generator and load on their lugs, the neutrals on its bar), then turn its breaker off in the main panel to check the generator picks up the loads. Service work: replace the meter socket on the driveway wall. Turn the main off, climb your ladder to the weatherhead and cut the drop loose (legs first, neutral last), take the cover off and pull the meter, swap the socket (SEU from the weatherhead on LINE at the top, the SEU going down on LOAD at the bottom, neutrals and the ground wire on the neutral block), meter in, cover on, then climb back up and tap the drop on with insulated multi-tap connectors (neutral first). Panel swaps: replace the old garage subpanel with a new load center and new breakers, re-land every circuit (neutrals and grounds on separate bars, bonding screw out), and pull new 4-wire aluminum SER when the old feeder has no ground. A fusible disconnect takes a cartridge fuse in each pair of clips: size them from the condenser's nameplate (at or under MAX FUSE, never under MCA). The job's receptacle or switch is cut into the drywall as a real box you can open up. Look at: Box walks you there; press V beside it to get up close and V again to walk.

- Bring the device (and a plate, lever connectors or wire nuts if you want them) in from the van. On a device job they go in a bucket by the box, not on the garage table.
- Turn the circuit's breaker off at the panel first, or work it live with insulated screwdrivers and risk a zap on a fumble.
- Screwdriver: on the plate's screw takes the plate off; on the mounting screws pulls the device out of the box on its wires (or screws it back in); on a terminal screw tightens it. Use the torque screwdriver on the disconnect's lugs.
- Empty hand: click a wire's end to take it off its screw (or out of a back-stab hole or a lever connector), then click a screw to wrap it under. Click the old device to set it aside once its wires are off.
- Device or plate in hand: click the box. Lever connectors or wire nuts in hand: click wire ends to join them. The buttons in the left panel cut pigtails.
- Receptacle: hot on brass, neutral on silver, ground on green, one wire per screw. Two cables come in on a receptacle in the middle of a run: keep both on it (or pigtail them) so the outlets past it keep working. A GFCI's supply goes on LINE, and LOAD feeds the outlets past it; press TEST, then RESET, before you finish.
- Put the plate back on, turn the breaker on, check that it works (your meter or pen reads the box live), call the inspector (I) and finish (F).

Smoke alarms (v1.10): swap the hallway's old hardwired alarm on its ceiling box. Twist it off, take its harness out of the wire nuts, splice the new alarm's harness black, white and red (interconnect) to both 14/3 cables, twist it on and press TEST: every alarm in the house sounds. Some work orders want a combination smoke and CO alarm (attached garage).

Ceiling fans (v1.11): swap a bedroom's flush light for a ceiling fan with a light kit. The old pancake box isn't rated for a fan: put a fan brace in first (314.27(C)). Black to black, blue (the light) to the red with 14/3 and two switches, or in with the blacks with 14/2, white to white, green to bare. Flip the wall switches from the left panel and watch it spin.

## Meters and real electricity

- Voltage pen: hold it to a wire, a terminal or a receptacle. It beeps on anything live, and it tells you when a neutral or ground is live and shouldn't be.
- Multimeter: everyone starts with a basic one (reads to the nearest volt); the Ohmline from the tool tree reads tenths and beeps for continuity. Click a receptacle for all three readings (hot to neutral, hot to ground, neutral to ground), or click one point for the red probe and another for the black. Probes go on breaker terminals, bus stabs, bar screws, the existing house wires in the gutter, the main lugs, the incoming feeder conductors, the main neutral lug and the can. M switches to ohms (only on dead circuits).
- Volts across one connection (a wire and its own screw) means current is fighting through a bad connection. Tight connections read about 0 V.
- Clamp meter (tool tree): click a conductor to read its amps. Around a whole cable it should read zero; current on a feeder ground means the neutral is bonded where it shouldn't be.
- Apprentices (and anyone with Troubleshooting 2) see what a reading means under the meter.

## Service calls

About 3 in 10 work orders are service calls in a lived-in house. The owner tells you what's wrong; you find it, fix it, and turn everything back on. There's no inspector and no materials.

- Dim lights in a room (a loose neutral): about 40 V neutral to ground at the receptacles while the heater runs.
- Flickering power (a loose hot at the breaker terminal): low hot to neutral with nothing on the neutral.
- Lights brighten and dim around the house (a loose service or feeder neutral at the main neutral lug): one leg reads low and the other high.
- Toaster weak, mixer smoking (a lost shared neutral on a multi-wire kitchen circuit): the two counters end up in series across 240 V.
- A tingle from a metal lamp or computer (an open ground with a leaky appliance): the frame reads line voltage.
- Dead outlets, no breaker tripped (a tripped GFCI): find the GFCI receptacle (its RESET button is popped out) and press it with an empty hand.
- Half the outlets in a room dead, the TV and lamp won't come on (a back-stabbed receptacle whose push-in burned open): the last receptacle that still works has the wire to the rest of the room in a back-stab hole. Open it up, pull the wires out of the holes, wrap them under the screws and close it back up.

Tighten the bad connection with a screwdriver (turn its breaker off first, or wear insulated drivers). Finding the problem with your meter before you fix it pays a bonus.

## Work orders

Every job is a random work order on a freshly scrambled panel: different existing circuits (including existing 2-pole 240 V breakers), different open spaces and used holes on the bars. You never get the same kind of job twice in a row, and the last few kinds are held back. Press N (or "Skip / pick work") for the work order board: skip the job as often as you like, free, and turn off the kinds of work you don't want. "Start this job over" restarts the same one.

- 120 V circuits: bedroom and family room (AFCI), garage and unfinished basement (GFCI), kitchen countertop and laundry (20 A, AFCI + GFCI), bathroom (20 A, GFCI).
- 240 V baseboard heat: two 1,500 W heaters, a continuous load sized at 125%, on a 2-pole breaker.
- 240 V appliances: water heater, central A/C condenser, electric dryer and range, and a 120 V dishwasher (see below).
- Hardwired EV charger: a white wall charger (made-up, no brand) set for 48 A (sometimes 40 A). The work order and the charger's 60 A breaker limit decide the breaker, and 6/2 NM is held to 55 A, so a 48 A charger needs 6/2 MC (65 A at 75 C) on a 60 A 2-pole. Set the charger's current switch in the left panel. MC cable needs an MC connector, not a Romex connector.
- On 240 V jobs with 2-wire cable the white wire is a hot: mark it with the black tape on your belt (200.7(C)(1)).
- Water heater: two 4,500 W elements (one heats at a time), a continuous load at 125% (422.13), and its nameplate allows 30 A at most.
- Central A/C: size the wire to the nameplate's minimum circuit amps and the breaker to its max fuse/breaker (440). The breaker can be bigger than the wire's usual limit (240.4(G)). It needs a 2-pole GFCI breaker: the HVAC exception in 210.8(F) expired Sept 1, 2026.
- Dryer (30 A) and range (40 or 50 A): 4-wire circuits (250.140) with a neutral for the 120 V parts, on a 2-pole GFCI breaker (210.8(A)).
- Dishwasher: its own 120 V circuit, GFCI (210.8(D)) and AFCI.
- Gas tankless water heater: a dedicated 15 A, 120 V receptacle in the garage for the unit's controls, igniter and freeze protection. 15 A because the manual says so (a 20 A breaker fails), GFCI on every tankless job, in any room.
- A/C condenser (v1.3): 1.5 to 5 ton units, nameplate MCA 12.4 to 32 A and MAX FUSE/BREAKER 20 to 50 A, outside on a pad by the garage with the disconnect on the wall. About 6 jobs in 10 it's a fusible disconnect: open its door and put in two matching Ampguard fuses from your van, at or under MAX FUSE and not under MCA.
- Air handler heat strip feed (v1.3): a heat pump air handler with a 5, 8 or 10 kW heat kit (MCA 30.4, 46 or 56.5 A; MAX 35, 50 or 60 A), in the attic, the crawl space or the utility room, with its own disconnect. Size the wire to the MCA: 10 kW needs 6 AWG MC (65 A), because 6/2 NM is only 55 A.
- Electric tankless water heater: 11 kW on a 50 A or 13 kW on a 60 A 2-pole, 6 AWG copper, to a disconnect beside the unit, on a 2-pole GFCI breaker. Sized by the manual's breaker, not 125%: it only heats while water runs, so it isn't a continuous load like a tank.
- Sump pump (v1.7): a dedicated 15 A receptacle by the pit in the unfinished basement, GFCI (no sump exception).
- Refrigerator (v1.7): its own 120 V circuit behind the fridge. Every kitchen receptacle gets GFCI now, and kitchens need AFCI: a dual function breaker.
- Over-the-range microwave (v1.7): a dedicated 20 A circuit to the cabinet above the range, dual function (GFCI + AFCI).
- Garage door opener (v1.7): a ceiling receptacle, GFCI like every garage receptacle.
- Heated bathroom floor (v1.7): a 960 or 1,200 W mat at 120 V, a continuous load (125%), with ground-fault protection.
- Well pump (v1.7): 1 HP at 230 V (8 A) to the control box by the pressure tank, two hots and a ground; 430.52 caps an inverse-time breaker at 250% (20 A). Motor inrush doesn't trip the breaker.
- Pool pump (v1.7): 1.5 HP at 230 V (10 A) outside, on a 2-pole GFCI (680.21(C)); breaker no bigger than 25 A.
- Whole-home surge protector (v1.8): a Type 2 SPD already mounted above the panel, its leads in the can. A standard 2-pole 15 or 20 A breaker in the spaces nearest the main (not GFCI or AFCI); black and red on the breaker, white to the neutral bar, green to the ground bar (230.67).
- Portable generator inlet (v1.9): 10/3 to a 30 A L14-30 inlet box, backfed through a standard 2-pole 30 A breaker in the top spaces beside the main, under an interlock kit you mount on the dead front (702.5, 408.36(D)). The interlock really blocks the main and the generator breaker from both being ON; test it on the generator with the main OFF.
- Mini-split heat pumps (v1.7): about 3 in 10 condenser jobs are a 9,000 to 24,000 BTU ductless outdoor unit (MCA 10 to 19 A, MAX 15 to 30 A; new 15 A 2-pole GFCI breaker).
- A 2-pole breaker fills the space you click and the one below it.

## Your van and the supply house

Press T (or click the van) for the truck screen. Its tabs:

- On the truck: everything on the van's shelves. Standing at the van, put things on the table: up to 7 breakers, 3 coils and 3 bags. Anything on the table can go back on the truck. What you used comes off the truck when you get paid.
- Supply house: Bus Bar Electric Supply. Open a section, add boxes, coils, breakers, devices or plates to your order and buy it. Devices and plates come in white, ivory, light almond, black and gray (a section for each color): device jobs say which color the customer wants. Cash goes first and the rest goes on your account (up to $750), which comes out of your next payday. A run in the middle of a job takes 40 minutes and 8 energy; the "Restock the truck" button on the payday screen is free.
- Van upgrades: more shelf room (steel shelving, stacking bins, a high-roof van) and racks (ladder, conduit tube, wire reels). Paid in cash.
- Tool tree: the same as on the career screen.

The van has 100 units of shelf room to start. A 250 ft box of 14/2 or 12/2 takes 6, a breaker half a unit, a bag of connectors 1.

## Career, tools and fatigue

- Each install pays its fee, plus bonuses for passing the first inspection, a safe day and finishing in under an hour. You paid for the materials at the supply house; they come off the truck when you finish. Anything owed on your supply house account comes out of the payday first. Service calls pay a call fee plus a bonus for finding the problem with your meter.
- To get paid on an install: pass inspection, turn the main and your breaker on and run the day safely, then press "Finish job and get paid". On a service call: fix the problem and turn the main and every breaker back on.
- Every job and promotion gives a skill point. Open Career (top left) to spend points on 7 skills, buy tools from the tool tree, or go for the next rank (Apprentice, Journeyman, Master, Contractor). Journeyman and Master need a 3-question code quiz.
- Tools come from made-up brands styled on real lines. Bought screwdrivers, the clamp meter and the multimeter show up on your tool belt. Some tools are for later levels.
- The panel starts live. You can work it hot, but a slip near the bus or touching a breaker terminal that is ON zaps you: -30 energy and $40 off your pay. Insulated screwdrivers protect you on screw work. Passing inspection gives XP right away (100 on the first call, 50 after red tags).
- The voltage pen, multimeter and clamp meter read the real wiring (see Meters above). The clamp meter also adds your circuit's amps to the power test.
- Energy drains as you work. Below 60% you start fumbling. A Buzz caffeine pouch, a water break or lunch refills it. Each pouch gives less than the last, and 3 or more in a day make fine work jittery. A tin of 15 costs $6.
- Your career saves automatically (PlayerPrefs). Career > Rank has a reset button.

Try doing it wrong on purpose: a 20 A breaker on 14 AWG wire, a standard breaker in a bedroom, the off-brand breaker, a neutral on a hole that is already used, hot and neutral swapped, a screw left loose.

## Working on it together

- New here? Start with [HANDOFF.md](HANDOFF.md): where things stand, the checks to run, the owner's rules and what's next.
- The code lives in the GitHub repo. Each tested build is one commit whose message starts with its version (v0.2, v0.3...), with an entry in CHANGELOG.md.
- Unity makes a `.meta` file for every asset and a `ProjectSettings/` folder the first time it opens the project. Whoever opens it first should commit those, so both of you get the same asset IDs. `Library/` and `Temp/` stay out of git.

## Code layout

- `Assets/PanelGame/Core/`: plain C# with no Unity code. Circuit model, NEC rules tagged by code edition, inspector, power simulation, and the electrical network solver (`Electric.cs`: nodal analysis of the utility transformer, service, panel and every house circuit).
- `Assets/PanelGame/Runtime/`: Unity side. Builds the panel from simple shapes, handles clicks and draws the UI (IMGUI for now).
- `CoreTests~/`: checks for the rules and simulation, run outside Unity with `dotnet run --project "CoreTests~"` (.NET 8). Unity ignores folders ending in `~`.

NEC section numbers in the rules were written from memory. Check them against the code book.
