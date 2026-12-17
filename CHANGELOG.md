# Changelog

Each tested build gets a version number. It shows in the game (bottom right while walking, and at the top of "How to play"), and the commit on GitHub starts with it.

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
