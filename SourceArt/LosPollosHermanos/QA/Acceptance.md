# Los Pollos: independent acceptance gates

Scope: player at real VEX world district, 1 Unity unit/m. This file records gates, not passes. Existing baseline b806975 is a sealed façade: 38 × 6.4 × 18 block, roof, one unbreakable surface, short generic sign; it does not pass.

* F6: exercise actual keyboard menu flow for all existing entries; ensure unchanged actor, HP, car, controls and grounded safe pose; return, outside main entrance facing the restaurant. Map marker must still point to the site.
* Pedestrian: both actual actors, ordered uninterrupted walk from public door through aisle, cashier, kitchen, service hall and office. Test outer perimeter, curb approach, road-to-lot seam. Do not mark unreachable endpoints as skips/passes.
* Every functional door: identified unique leaf; original closed solid, approach both ways under game input and track angle sign, capsule position and hand response; natural closing, no rebound or stuck leaf.
* Panes: record each unique query/actual solid/renderer; test rays from both sides, use live shot path (sample actual reticle; precise close contact for exhaustive per-pane regression), assert siblings plus fixed opaque frame/colliders still intact, never disable missing geometry to make a test pass.
* Furniture: actual seating input, supported stance and grounded rise on representative open seat for each type present. Check colliders behind visible furniture and rail/room access. Test a real car on the authored lot; distinguish parking stage from physically driven trajectory.
* Day/night: real game clock; same camera in both states. Capture straight-on front, both sides, roof, parking, signs and public / service rooms. Check full-size image for pink, black, lighting leaks, z-fight, hovering/floating or geometric mismatches. Compare the same camera and equivalent era reference. Source and uncertainty in reference database.
* Performance: measure warm real frames without screenshots or frame recording while timing, compared at same place/render settings against baseline if available. Report measurement as frame time, not reciprocal percentile labelled average FPS. Never invent GPU frame latency.
* Ship: standard non-development build with a verified EXE and data; opt-in route is off in normal play. Re-enter the actual executable and do not conflate an isolated QA build with release verification. Never store test state over the owner's saves.
* Evidence: raw player log, geometry/source report, dated stills and continuous gameplay video, explicit failures/waivers, executable/managed identity and source commit. A set of stills is not a walkthrough video.

No gates described here have been run on the new location yet.
