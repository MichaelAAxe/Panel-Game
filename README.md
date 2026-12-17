# Panel wiring game: prototype

Add a 15 A bedroom circuit to an existing 200 A panel, pass the inspector, then flip the breakers on and watch a day in the room.

## Open it in Unity

1. Unzip this folder somewhere, for example `Documents\panel-game`.
2. In Unity Hub, choose **Add > Add project from disk** and pick the folder. Open it with any Unity 6 editor.
3. When Unity finishes importing, press **Play**. The game builds itself in whatever scene is open; no scene setup needed.

## How to play

You're standing in the owner's garage in first person, facing the panel. Your tools are on your tool belt; your materials are on the table.

| Key | Does |
| --- | --- |
| W A S D / arrows | Walk (Shift to run) |
| Mouse | Look around (needs the legacy Input Manager, which new projects have on "Both"; otherwise hold the right mouse button and drag) |
| Left click / E | Use what's under the crosshair: pick up, install, land, tighten, flip a lever |
| Right click / Q | Put back what's in your hand, or let go of a wire |
| 1-7 | Grab a tool from your belt (or look down and click it) |
| Scroll | Lean in (zoom) on small terminals |
| Tab | Free the mouse to use the menus on the sides; Tab again to walk |
| V | Switch to the inspect camera (right-drag to orbit, scroll to zoom) and back |
| I | Call the inspector |
| B | Pop a Buzz pouch |
| C | Career screen |
| F | Finish the job and get paid. If something is still missing, it tells you the next step (the "Next:" line in the top right says the same) |
| Enter | Done typing in the panel directory box (Tab also works and takes you back to walking) |

If the mouse doesn't turn your view, open Edit > Project Settings > Player > Active Input Handling and pick "Both".

You start at the panel. Your materials are on the folding table to the right, and your screwdrivers are in the tool bag on the floor to the left. Use the Look at buttons (Panel, Table, Tool bag), or right-drag to look around and scroll to zoom.

- Click anything on the table or in the bag to pick it up. Right-click puts it back.
- Breaker in hand: click an empty space to snap it on the bus. With an empty hand, click your breaker to take it back out.
- Romex connector in hand: click the knockout at the top right.
- Romex coil in hand: click the knockout to pull the cable in (14/2 or 12/2).
- Empty hand: click a wire end, then a terminal to land it. Right-click lets go.
- Screwdriver in hand: click a terminal to tighten it. A plain screwdriver only snugs it; the torque screwdriver is what passes NEC 110.14(D). Breaker screws take the #2 square or a flat blade; bar screws are slotted. Loose screws glow orange and torqued screws get a green torque-seal mark.
- The panel starts live. Click the main breaker's lever (top of the panel) to turn it OFF before you work. You can't touch anything inside while it's on.
- Every breaker lever works by hand. New breakers go in OFF. When you're done, turn the main ON and your breaker ON to run the day. A tripped breaker sits in the middle: click it once to push it to OFF (reset), then again for ON.
- Type a name in the panel directory box and call the inspector.
- Switch the code era between the 2026 NEC and the 2023 NEC at the top left.
  - 2026 NEC: an outdoor emergency service disconnect feeds this panel, so it is a feeder panel. Take out the green bonding screw with a flat screwdriver and keep grounds off the neutral bar.
  - 2023 NEC: this panel is the service disconnect. Leave the bonding screw in.

## The house

The garage is attached to a furnished single-story rancher. The doorway at the back of the garage opens into the laundry room; from there the hallway leads to every room: kitchen, dining room, living room, main bedroom and bath, hall bath, kid's bedroom, office and the utility room. Every room has its own ceiling light on a working switch (click a switch or press E on it), outlets where code wants them, and smoke alarms.

- Attic: click the hatch in the hallway ceiling (or press E) to pull down the ladder and climb up. You crouch lower toward the eaves. Click the hatch panel to climb back down.
- Crawl space: click the hatch in the utility room floor to drop down. Look up at the light from the hatch and click it to climb out.
- A flashlight comes on in the attic and crawl space.
- "Look at panel" and "Look at table" walk you straight back to the garage. The inspect view (V) only works in the garage.

There are no work orders in the house yet: that's the next phase (device swaps, then fans, then in-wall work). See the design doc's build phases.

## Work orders

Every job is a random work order on a freshly scrambled panel: different existing circuits (including existing 2-pole 240 V breakers), different open spaces and used holes on the bars. You never get the same kind of job twice in a row. "Different work order" deals a new one; "Start this job over" restarts the same one.

- 120 V circuits: bedroom and family room (AFCI), garage and unfinished basement (GFCI), kitchen countertop and laundry (20 A, AFCI + GFCI), bathroom (20 A, GFCI).
- 240 V baseboard heat: two 1,500 W heaters, a continuous load sized at 125%, on a 2-pole breaker.
- Hardwired EV charger: a white wall charger (made-up, no brand) set for 48 A (sometimes 40 A). The work order and the charger's 60 A breaker limit decide the breaker, and 6/2 NM is held to 55 A, so a 48 A charger needs 6/2 MC (65 A at 75 C) on a 60 A 2-pole. Set the charger's current switch in the left panel. MC cable needs an MC connector, not a Romex connector.
- On 240 V jobs the white wire is a hot: mark it with the black tape that sits beside the tool bag (200.7(C)(1)).
- A 2-pole breaker fills the space you click and the one below it.

## Career, tools and fatigue

- Each job pays $400 minus your materials, plus bonuses for passing the first inspection, a safe day and finishing fast. The work order rotates between a bedroom, a garage (GFCI) and a family room.
- To get paid: pass inspection, turn the main and your breaker on and run the day safely, then press "Finish job and get paid".
- Every job and promotion gives a skill point. Open Career (top left) to spend points on 7 skills, buy tools from the tool tree, or go for the next rank (Apprentice, Journeyman, Master, Contractor). Journeyman and Master need a 3-question code quiz.
- Tools come from made-up brands styled on real lines. Bought screwdrivers, the clamp meter and the multimeter show up in the tool bag. Some tools are for later levels.
- The panel starts live. You can work it hot, but a slip near the bus or touching a breaker terminal that is ON zaps you: -30 energy and $40 off your pay. Insulated screwdrivers protect you on screw work. Passing inspection gives XP right away (100 on the first call, 50 after red tags).
- The voltage pen tells you if the panel is live. The multimeter checks your circuit with the main off. The clamp meter adds peak amps to the power test.
- Energy drains as you work. Below 60% you start fumbling. A Buzz caffeine pouch, a water break or lunch refills it. Each pouch gives less than the last, and 3 or more in a day make fine work jittery. A tin of 15 costs $6.
- Your career saves automatically (PlayerPrefs). Career > Rank has a reset button.

Try doing it wrong on purpose: a 20 A breaker on 14 AWG wire, a standard breaker in a bedroom, the off-brand breaker, a neutral on a hole that is already used, hot and neutral swapped, a screw left loose.

## Code layout

- `Assets/PanelGame/Core/`: plain C# with no Unity code. Circuit model, NEC rules tagged by code edition, inspector and power simulation.
- `Assets/PanelGame/Runtime/`: Unity side. Builds the panel from simple shapes, handles clicks and draws the UI (IMGUI for now).
- `CoreTests~/`: checks for the rules and simulation, run outside Unity with `dotnet run --project "CoreTests~"` (.NET 8). Unity ignores folders ending in `~`.

NEC section numbers in the rules were written from memory. Check them against the code book.
