# Los Pollos Hermanos — native acceptance, 2026-12-27

## Scope and evidence

VEX baseline `b806975cf84b94bec9b9171b95cb9b4f6248abdb`, local checkpoint `vex-before-pollos-20261227`. The verified candidate is Pollos02 (Unity 6000.7.1f1, Windows x64, non-development QA identity `ABQ QA/Breaking Theft QA Pollos02`; Radeon RX 580, D3D11, 1920×1080, medium quality, DXR off). All paths below are on the owner PC under `C:/Users/Walter/Breaking-Theft-Vex/QA/`. No other branch was merged or modified. No copied television audio or stills in shipping assets. See source database for period/reference confidence and Integration.md for reproducible bake.

## Candidate history

- Bake01 succeeded; all three models were mapped to HDRP. Fixed exterior-side ochre walls incorrectly visible from the dining room; 450 aperture rays through 18 openings, unchanged 76 proxies and 89 markers in the reimport. Added scoped side seating for tabletop clearance.
- Pollos01 actual player: 355 pass, two fail for rear door approach / complete door inventory. Both tours arrived but Jesse exhibited an undetected-by-old-gate .18m automatic controller step at the BOH immediate turn. The building was too dark in daytime shade and indoor lighting. Rejected; not delivered.
- Pollos02: repaired rear landing and 7.8% ramp with continuous physical support; local flat BOH leaf envelope suppresses the nonphysical auto-step, other gait and door solver intact; corrected local practical fixtures and night sign lighting. No global graphic change. The full QA test now separately asserts smooth interior travel, not just reaching each endpoint.

## Actual game verification

- `Pollos-buildQA02.log`: editor exit 0, `POLLOS BAKE OK 190675 triangles; 293 renderers ... 224 physical solids, 20 independent panes, 5 physical leaves, 22 seats, 43 local luminaires and 2 equipment loops`, player build succeeded, zero build errors.
- `Pollos02-immediate.log`: exit 0, both actual heroes traverse the original exact BOH turn without vertical spike or airborne frames; maxDY 0.00000.
- `Pollos02-doors.log`: exit 0, strict 10/10 real crossings of all 5 doors, both directions, no skipped endpoint. Rear staff door approx ±79.3°; all leave and auto-return settle to closed, zero rebound.
- `Pollos02-all.log`: exit 0 and 399 PASS / 0 FAIL, no runtime exception in the log. Actual F6 opens all old destinations unchanged; both protagonists follow continuous unlocked restaurant walk; 36 smooth flat interior segments and 4 road-to-parking crossings with no spikes or airborne samples; complete perimeter walk. 10/10 doors; 20 panes tested for physical and shot-layer contacts both faces, one actual player reticle shot and 19 individual native glass-handler contacts. All 20 broken independently, fixed frames, neighbours and remaining collisions preserved. 22/22 selected seats for Walter and 3/3 classes for Jesse, all 25 grounded natural rises. Actual driver boards/starts vehicle and traverses 11/11 parking/service-loop waypoints, exits to walkable pavement. 16 actual HDRP frames, day and night. Visual acceptance by independent reference and QA specialists, not a photograph-perfect or AAA-parity claim.
- `Pollos02-views/`: all 16 1920×1080 actual game-camera stills. `ReferencesVisualQA.md` explains improvements and deviations; references linked only, no protected frames embedded in project.
- `Pollos02-film.log`: exit 0, 63 PASS / 0 FAIL; continuous actual player-controlled perimeter, entry, dining, counter, kitchen, office. 2333 rendered camera frames, 0 black/pink, capture simulation at 15 fps. Raw sequence and timing CSV `Pollos02-film/tour_frames/`. Recording is silent (no protected music); simulated playback timing is independent of real GPU throughput.

## Profiling caveat

Candidate02 CPU-frame P95 front 5.71 ms, dining 5.70 ms, distant Walter control 5.71 ms (909 samples each); main-thread P95 2.08/2.09/2.12 ms. Frame timing output from isolated hidden QA player, not an actual screen-present FPS guarantee. GPU and render-thread latency unavailable on this backend; no claim about GPU-FPS parity. Local bounded spot/area influence and distance culling are implemented. The older standalone .NET map and road harnesses are preexisting stale tests (missing FuelTank/FuelStations stubs) and not passed; the actual current in-player F6/road checks supersede their pertinent behavior. Existing separate source regressions for doors, glass, birds, road and Pollos pass where supported.

## Known limitations

Restaurant is screen-reference-based geometry with original Blender models; dimensions of the production-set interior and less visible behind-house/service elements are estimated, not verified historical blueprints. Existing sparse Albuquerque surroundings and site orientation are retained/adapted to the current playable road network. No scripted NPCs or story, no functional restaurant order/cooking system (only prepared location and interaction points), no unsupported exact menu text/price claims. Drive-through infrastructure is traversable; no service NPC. Global graphics pipeline remains as before. No paid services. Additional final-shipping verification and source commit are reported with the build.
## Final release gate

- `Pollos-buildRelease01.log`: ordinary Production.Build succeeded, zero build errors; source assets unchanged visually from QA02. Local baked navigation built from the actual static collider geometry plus synthetic **navigation-only** parking surface, not an extra physical collider. 551 NavMesh triangles, 227 static movement sources + lot, 3 floor sources, 17 moving leaf solids excluded (future NPCs must request/wait for real doors rather than walk through a closed leaf). 9/9 connected editor paths across entry, counter, kitchen, office and rear landing. Built-in `com.unity.modules.ai` only, no external dependency.
- `Pollos-release01.log`: actual shipping `Breaking Theft.exe` with opt-in QA flags and independent output, product Breaking Theft, `development=False`, exit 0, 23 PASS / 0 FAIL, no runtime exception. Confirmed all F6 destinations, correct location placement, world-offset navigation registered and PathComplete from F6 to office (8 corners, 27.90m), camera capture `Pollos-release01/Release_F6.camera.png`. Actual normal build managed assembly SHA-256 `9CB7D27DF8AC5589C85193CEB3A6C1D3057FE4F210E3800397E4177AC37CA4BE` and 193 shipping files, 1,146,999,555 bytes, excluding Unity backup directory. Normal gameplay disables the opt-in QA harness.
- Verified walkthrough: `C:/Users/Walter/Breaking-Theft-Vex/QA/Pollos02-film/LosPollos-Walkthrough.mp4`, 1024x576, 2:35.53, 2333/2333 actual decoded frames, no blank frames, silent; SHA256 `4EA0CF276EECEBAEABBBE72FEBF4CD1C08538C1154B9EBAFD239A786841F3C6D`, 71,092,323 bytes. No exact frame-rate performance claim; playback is game-time at 15fps.

## Team deliverables

1. Reference research: `References.md`, `References/{FrameRegister.csv,Measurements.csv,Footprint.svg}`, visuals `ReferencesVisualQA.md`.
2. Exterior: `Exterior/LosPollosExterior.blend`, generator, validation outputs, original logo/print reconstruction and full site layout/continuous rear approach.
3. Dining: `Interior/CustomerDining.blend`, original chairs/booths/counter/menu, finish and aperture audits, 20 seat witnesses.
4. Kitchen/office: `Kitchen/KitchenAndOffice.blend`, original appliances/stock/office/packaging, reimport checks and licenses/source notes.
5. Integration: complete HDRP prefab and three original FBX inputs, local audio/lights, shared doors, independently breakable glass, site-local navigation, scoped furniture/footstep/character support.
6. Independent QA: 399 full-game checks, focused immediate and door checks, 16 verified visual states, verified walkthrough, and 23 final shipping checks.