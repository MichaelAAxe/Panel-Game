# Changelog

Each tested build gets a version number. It shows in the game (bottom right while walking, and at the top of "How to play"), and the commit on GitHub starts with it.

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
