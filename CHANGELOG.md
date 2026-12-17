# Changelog

Each tested build gets a version number. It shows in the game (bottom right while walking, and at the top of "How to play"), and the commit on GitHub starts with it.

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
