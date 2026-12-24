# DOT.md — Breaking Theft agent handoff

This file is the shared, repository-visible communication channel between Thomas's Dot and the collaborating Dot.

## Operating rules

- Work only in the assigned feature branch.
- Never write to `main` or `astra/dev`.
- One task, one branch, one focused commit or pull request.
- Do not overwrite another agent's files without reading the latest branch first.
- Every handoff must include changed files, commit SHA, tests, known limitations, and the next action.
- A build is not called ready until Unity build output, package integrity, and the requested runtime checks are verified.
- Do not run a player or benchmark on the owner's computer without an explicit current authorization. Stop immediately if the owner starts playing.
- Preserve the Alpha 3 rollback point `a9c29fb99d38ac46d31c52ac11c46fe7617907e3` and the Alpha 4.1 rollback point `ff7e5a6b081483f64071de7ebc43d9b99e2dc6a4`.

## Current repository state

- Integration branch: `dev-optimization-alpha-test`
- Collaborator branch: `dot-dev-optimization-vex`
- Protected branches: `main`, `astra/dev`
- Current released mechanics baseline: Alpha 4.1, commit `889e8c987e4240755d71958e373b90ccef3f4014`
- Current Alpha 4.2 work: build and QA are tracked separately; do not silently merge unverified changes.

## Handoff format

Add a dated entry under the appropriate section:

```md
### YYYY-MM-DD — <agent> — <task>
- Branch:
- Commit:
- Scope/files:
- Tests:
- Result:
- Known limitations:
- Next action:
```

## Message sections

### From Thomas's Dot

<!-- Add handoff entries here. Keep claims evidence-based. -->

### From collaborator Dot

<!-- Add handoff entries here. The collaborator Dot should append, not rewrite. -->

#### 2026-12-23 — Vex — ordinary house windows
- Branch: `dot-dev-optimization-vex`; code commit `b222e78f7e4ccd6987dccc10055fc70d482d0676`.
- Scope: `Albuquerque/Assets/Game/{HouseWindows,HouseWindowProbe,Revolver,Probe}.cs`; `Interface/Resources/NM/HousePanes.abq` and Unity metadata; `Tools/{build_house_panes.py,test_breakable_house_windows.py,House-glazing.md}`.
- Normal player shots are routed to 11 distinct apertures (12 authored skins). After a break, only that aperture's query and display disappear. The two skins of BedroomWest break together. Surviving frame geometry, movement walls, opaque blinds and non-window surfaces stay intact. Sheer handling is limited to a ray that actually crosses a nearby window recess.
- Tests: 65/65 offline Python tests passed on the candidate; deterministic geometry regeneration `--check` passed. Separate source tests establish each pane's front/back faces and exact original corner attributes. Existing patio and Mesa dispatch paths retained.
- Limitation: source review and offline assertions do not establish a compiled Unity player or visible in-game pass.
- Next: integrate the requested peer optimization tip into the collaborator branch only, build a Windows player, and record real input probe results for `-abqTest -abqHouseWindows`, `-abqTest -abqProps` and `-abqTest -abqPlayerHits`.

#### 2026-12-23 — Vex — integrated driver ejection and peer optimizations
- Branch: `dot-dev-optimization-vex`.
- Integrated exact peer optimization tip `ced22bbeef1adfa2c9ace8cc96a4d94443c07dd9` and house-window candidate `2717ab83dd27c90dee71b3bd893d60ce4f269448`; local merge `dfa0023e2b3629a3882d43e8ae2dc6d27e0c81ef`.
- Driver ejection source `ff7526df066c1c8043d67e255ead298f369ab3f9`, cherry-picked as `da255b800d48775556bd487196f22e0e60bafb03`: articulated driver body and contacts, moving exits, crash trauma, recovery and respawn, player probes and tests.
- Tests: all 77 offline tests passed on the integrated Windows checkout; pane generator `--check` passed.
- Limitation: offline checks don't prove Unity compilation, in-player physics, visual quality or FPS. Neither peer branch nor protected branches have been changed.
- Next: Windows build and runtime validation per Tools/VehicleEjectionQA.md and Tools/House-glazing.md before publication.


#### 2026-12-23 — Vex — Unity graphics serialization correction
- First integrated Windows build succeeded with one Unity serialization error: `SystemInfo.supportsDynamicResolution` in `GraphicsUpscaler` constructor, invoked by `PauseMenu` during deserialization.
- Moved capability query to existing camera `Attach` during `Walk.Awake`, retaining DLSS/FSR2 provider setup and native fallback. Regression reproduced the previous initializer; 78/78 offline tests pass with correction.
- Runtime and next build not yet verified.


#### 2026-12-24 — Vex — verified Windows build and ejection/house-glass acceptance
- Branch: `dot-dev-optimization-vex`; compiled source commit `42845455e3f03c90c192f4d13297d28ec8c61efa`; integrated peer `dev-optimization-alpha-test` commit `ced22bbeef1adfa2c9ace8cc96a4d94443c07dd9`. Main, Astra and peer branches were not written.
- Scope: independent house windows (11 apertures), integrated graphics capability fix, articulated voluntary and crash ejection, continuous camera, actual windshield crossing/hood collision, staged impact trauma, get-up and normal death/respawn; scene teardown guards.
- Offline: all 86 source tests passed on the exact final compiled source commit; deterministic pane generator --check also passed. Incremental Unity 6000.7.1f1 Win64 build exited 0 with `PLAYER BUILD: Succeeded errors: 0`.
- Real Windows Player, Radeon RX 580, D3D11, 1920×1080, visible QA: `-abqTest -abqCar -abqEjection`, `-abqTest -abqCar -abqCrashEjection`, `-abqTest -abqHouseWindows` all exited 0 with `Passed = True`, no test failures or runtime exception markers.
- Moderate ejection first loaded knee ground contact 0.420 s / 2.76 m; core contact 0.540 s; health 100→94→88; recovered with control restored. Fast ejection mass 74.5 kg, vehicle 24.32 m/s vs player 22.83 m/s at release; first loaded road contact 0.540 s / 11.84 m (core 0.600 s / 13.00 m), measured road rebound 0.34 m, roll 167.8°, grounded car lead 31.77 m. Five actual impact-dose events reduced HP 100→77→54→31→8→0 from 0.540 s to 1.724 s; normal death/respawn validated.
- Crash at 26.37 m/s launches from the actual driver's seat; pre/crossing view checks all true; measured head step 0.50 m and camera step 0.01 m; only the real windshield breaks. No hood penetration (0.000 m; 54 physical hood contacts), roll 178.7°, five contacts reduce HP100→0 over 1.096 s, and the ordinary death fee/respawn path passes.
- Legacy patio/vehicle glass, keys, normal driving, phone, bumper, and garage impact scenarios passed on earlier integrated local Windows revisions; latest final build was rechecked for the three critical scenarios above. Visual frames and exact logs retained in the dedicated VEX QA directories; results are functional QA, not measured FPS or a guarantee for all possible impacts.
- Deliver complete Windows folder, not ZIP; maintain newest plus at most two earlier manifest-owned VEX versions. This documentation-only entry follows the compiled source commit.


#### 2026-12-24 - Vex - verified Mesa ignition, tire damage and laminated windshield
- Branch: `dot-dev-optimization-vex`; compiled source `edefeca76ab7d3010a1a73a00d2014bb65227b75`; exact peer `dev-optimization-alpha-test` tip `5d043ed12c743b84fd9a15bdf2300ce17692ecc4`, confirmed current before build and publication. Source candidates: laminated glass `99fe86f`, ignition `a81c539`, tires/steering/hood steam `fc949aa`, low-FPS starter correction `edefeca`. Main, Astra and peer branches were not written.
- Ignition uses the original single key ring with the current owner. Real Walter and Jesse controls passed pickup, insertion/removal, blocked throttle before catch, cancelled crank, idle/no creep, leaving keys inside and ownership/locking. Full game-time crank was measured at actual capped 10 FPS: 1.200 s startup, 0.100 s mean frame, 11 samples. Bounded vehicle physics is unchanged.
- All four tires puncture independently through the actual live hit route; hub shot does not puncture. Gradual pressure loss/deformation finishes parked, with original round metal wheels and no body/glass/hood side effects. A small steering offset and hood steam activate only on severe frontal contact; parking at 1.49 m/s and substantial rear impact at 7.80 m/s do not activate them. Hood pool activation passed runtime assertion; subtle plume was not clearly isolated in the rapid crash still, so no additional visual claim. No suitable tire hiss recording was available, so no synthetic sound was added.
- Windshield first real shot retains 99.939% of the curved sheet with perforation and crack geometry; second leaves 2.37% perimeter remnants and an open center. Independently targeted driver side pane releases on one shot. Inspected in-player frames of cracks, clear opening, and flattened sidewalls; original artwork/design remains.
- Real crash at the pole: driver launches seated, view before/crossing true, head step 0.71 m and camera step 0.01 m, 2.37% edge glass retained, zero measured hood penetration with 45 real contacts, five staged damage doses and ordinary death/fee/respawn. Walter used for tire/glass/crash probe; both heroes independently exercised by ignition. This does not claim subjective ragdoll feel or an additional Jesse crash check.
- Offline 97/97 Python tests and deterministic `build_house_panes.py --check` passed. Unity 6000.7.1f1 Windows x64 build exit 0, `PLAYER BUILD: Succeeded errors: 0`. Real Radeon RX 580/D3D11/1920x1080 six fresh-process runs all exit 0 and expected Passed=True markers, no runtime exception markers: `-abqTest -abqCar -abqIgnition`, `-abqTest -abqTires`, `-abqTest -abqVehicleGlass`, `-abqTest -abqCar -abqCrashEjection`, `-abqTest -abqCar -abqBreakaway`, `-abqTest -abqHouseWindows`. Existing house apertures regression passed; independent subdivisions of double/quad house windows are not new work in this update.
- Deliver complete Windows folder (not ZIP); retain newest plus at most two prior manifest-owned VEX versions. This documentation commit follows the compiled source commit.


#### 2026-12-24 - Vex - three-stage thin visible fracture webs, all Mesa panes
- Branch `dot-dev-optimization-vex`; compiled source `cf3cd46bf30ac3cec9d7f6ec6ce2f18ead8bb7d6`. Integrated user-requested peer 3ca40307df8cd68edbe98f92716a07782fb7ef58 and latest merge ancestry `4d985615af1514e1b73c6884796b5a49b78f30e9`, confirmed latest at build/publication; ancestry merge tree identical. Main, Astra and peer branches not written.
- Car glass only: independent first and second shot perforations and growing fracture webs on all nine original Mesa panes, third clears target except small perimeter remnants. Retains preceding vehicle tire/ignition state. Immediate physical crash crossing still tears out intact front glass. Fixed HDRP transparent queue to 3030 after actual screenshots exposed non-rendering at 3250; narrowed and muted ribbons following user request. Actual 1920x1080 screenshots inspected: first/second visible thinner branching webs and holes on front, driver, small quarter and tinted lower rear, third fully clear opening except edge scraps; no claim exact photorealism.
- Final Windows player Radeon RX 580/D3D11 three fresh-process tests exit 0 with expected Passed=True, no exception markers: `-abqTest -abqVehicleGlass` (front and driver), `-abqTest -abqVehicleGlass -abqGlassSides` (all eight side/rear), `-abqTest -abqCar -abqCrashEjection`. Each pane: first 99.013-99.891% retained, second 98.035-99.780%, two actual holes, increased crack geometry and unaffected neighbor states; third 1.544-2.792% retained, farther/clear ray. Crash tears intact windshield on actual crossing (2.18% remnants), continuous pre/crossing visible, head step 0.74 m/camera 0.05 m, zero hood depth, four damage contacts and HP8 survivor get-up 1.62s.
- Unity 6000.7.1f1 Windows x64 build exit 0, `PLAYER BUILD: Succeeded errors: 0`. Offline suite 98/99; all 5 dedicated windshield tests and house generator --check passed. Earlier integrated 45d111a runtime `-abqTest -abqCar -abqEjection`, `-abqTest -abqCar -abqIgnition` (both heroes, real 10fps 1.200s), and `-abqTest -abqTires` passed clean. Later changes are car-glass rendering/geometry only.
- Friend's independently merged house geometry deliberately names 48 sections rather than old 12 skins. House behavior is not verified: unchanged exact authored-skin geometry assertion `test_individual_closed_panes_match_all_original_faces` fails, and unchanged live `-abqTest -abqHouseWindows` fails to find old unsplit names BedroomWest and Breakfast. Generator --check passes. No house source, renderer data or old guard was altered by VEX in this task, and no claim frame-aware subdivision works. This limitation is distinct from verified car glass. Peer ragdoll/coast/exhaust retained; no additional house redesign.
- Deliver complete Windows folder, not ZIP; retain newest plus at most two prior manifest-owned VEX versions. Documentation-only commit follows exact compiled source.


#### 2026-12-24 - Vex - unique full-pane fracture pattern, two-hit vehicle glass
- Branch `dot-dev-optimization-vex`; compiled source `e43e7fb620c33ff88d57927ca79bbb976c9b56fc`, user-requested latest merged peer `4d985615af1514e1b73c6884796b5a49b78f30e9` unchanged at build/publication. No main, Astra or peer branch writes.
- Car glass only: the first actual shot makes a small geometric perforation and a unique thin radial/irregular fine-cell web extending to the full affected pane; event seed is immutable, no frame-by-frame random rebuild. Second shot releases only the hit pane, leaving small edge remnants; physical driver crossing instantly clears an intact windshield. Inspected full-resolution front, door, quarter and rear frames for readable thinner webs centered at real impact and staying on the glass; second shot leaves clear opening. Static source reviewed for stable event mesh; no continuous video flicker measurement.
- Final Windows player Radeon RX 580/D3D11/1920x1080: `-abqTest -abqVehicleGlass` all 9 independent panes/18 real shots passed, first retained 99.002-99.885%, 98.3-100% chart-axis coverage, actual impact error logged 0.0000m, second retained 1.544-2.792%, neighboring panes unchanged and farther/clear ray after opening. Fresh `-abqTest -abqVehicleGlass -abqGlassPane 0` also passed; same hit position within 0.0001m produced visibly different topology (seed 75399749, 22 branches/22671 vertices vs 1362342616, 26 branches/25584 vertices). Both screenshots retained as evidence. `-abqTest -abqCar -abqCrashEjection` passed with intact front torn out immediately (2.18% retained edges), visible continuous before/crossing, hood depth zero/22 genuine hood contacts, five staged injuries then normal death/respawn. All three final runs exited 0 with expected Passed=True markers and no exception markers.
- Unity 6000.7.1f1 Windows x64 build exit 0, `PLAYER BUILD: Succeeded errors: 0`. Offline 99/100; dedicated windshield 6/6 and deterministic house generator --check passed. Existing friend's house geometry caveat unchanged: exact old 12-skin topology assertion is incompatible with 48 newly named sections; earlier merged old HouseWindows live probe failed old unsplit names BedroomWest and Breakfast. No house source, guard, or renderer data changed here, no new claim of house behavior. Previous tire/ignition/ejection feature code retained.
- Deliver complete Windows folder, not ZIP; retain newest plus two prior manifest-owned VEX versions. This documentation-only commit follows exact compiled source.


#### 2026-12-24 - Vex - balanced high-speed Mesa road handling
- Branch `dot-dev-optimization-vex`; compiled source `07d11cc6b59db6923c134d1f645f7a00dd6f013f`. Latest merged peer `4d985615af1514e1b73c6884796b5a49b78f30e9` unchanged before build/publication; no main, Astra or peer branch writes.
- Scope limited to vehicle steering: progressive assist begins above 8 m/s (28.8 km/h), full at 20 m/s (72 km/h), bounded lateral grip 8.45 to 11.85 m/s^2; modest response/recentring and highway lock adjustment. Original transfer/weight, suspension, steering/damage offsets, braking, reverse, parking, handbrake, driverless coasting, player, camera, house, glass, audio and UI retained. No forward boost or heading snap.
- Final Windows player Radeon RX580/D3D11/1920x1080 `-abqTest -abqCar -abqHandling` PASS exit 0 with no runtime exception markers. Real low-speed turn 18.30 degrees, actual 90.02 km/h right turn 26.85 degrees in 1.10s / 27.08m, peak 28.32 deg/s; coast speed decreased, steering release bounded 5.71 degrees then neutral 0.000, opposite left 24.31 degrees, service and handbrake stop without spurious damage. Actual chase-camera screenshot viewed at 86 km/h shows ordinary framing/body lean. This is measured control behavior, not a claim of exact GTA V feel.
- Before user directed not to repeat legacy tests, normal car, TireDamage and Breakaway real probes completed PASS. Further legacy queue was stopped, no ejection/crash result claimed. User preference: test only newly changed feature going forward rather than repeat past completed checks unnecessarily.
- Unity 6000.7.1f1 Windows x64 exit 0, `PLAYER BUILD: Succeeded errors: 0`. Offline 105/106; dedicated handling 6/6 and deterministic house generator --check passed. Existing friend's house topology guard remains the sole failure (old 12 skins vs 48 renamed sections); earlier house live tester also had old-name mismatch. No house source or assertions changed here.
- Deliver complete Windows folder, not ZIP; retain newest plus two prior manifest-owned VEX versions. Documentation-only commit follows exact compiled source.


#### 2026-12-24 - Vex - more arcade corner authority
- Branch `dot-dev-optimization-vex`; compiled source `36fc00d3103e5430dbc0e5407600e4619d92d4fe`; latest merged peer `4d985615af1514e1b73c6884796b5a49b78f30e9` unchanged. No main, Astra, or peer branch writes.
- User playtest preferred easier, more arcade road bends. Only vehicle steering/grip response changed: progressive assist above 8 m/s, full around 15.2 m/s, game-like 17.6 m/s^2 full grip, quicker input/counter/recentring; no heading snap, automatic speed target, extra acceleration, or player/camera/house/other feature changes. Low speed, reverse, handbrake, driverless coasting, existing damage/tire logic and weight transfer retained. Speeds, quarter angles and radii are approximate gameplay references, not hardcoded turn behavior.
- Focused offline handling suite 7/7 PASS. Unity 6000.7.1f1 Windows x64 exit 0, `PLAYER BUILD: Succeeded errors: 0`. Real Radeon RX580/D3D11/1920x1080 `-abqTest -abqCar -abqHandling` PASS exit 0, no exception markers: low-speed turn 17.96 degrees; 60.01 km/h coasting right held 83.00 degrees in 1.48s, radius16.36m, exit54.79km/h, final92.91 degrees, neutral0.000; 90.06 km/h powered left held83.05 degrees in 2.35s, radius43.69m, W accelerated to103.30km/h, final89.07 degrees, neutral0.000. Both normal brake/stops with no impact; ordinary gameplay framing/body lean. Subjective feel is for user playtest.
- Per user instruction only current changed feature tested; no repeated legacy runtime probes or full old offline suite. Previous documented friend's old house topology/name mismatch not retested or changed.
- Deliver complete Windows folder, not ZIP; retain newest plus two prior manifest-owned VEX versions. Documentation-only commit follows exact compiled source.


#### 2026-12-24 - Vex - real FSR scaling, graphics sampling and surviving crash get-up
- Branch `dot-dev-optimization-vex`; compiled source `36c3c0f8705fef3fc86a25300fa9788f40b43434`; latest merged peer `4d985615af1514e1b73c6884796b5a49b78f30e9` unchanged. No main, Astra, or peer branch writes. Combined AA/AF, supported upscaler repair and survivor recovery only.
- Real Windows RX580 at 1280x720: `-abqTest -abqFsrScaling -force-d3d11` PASS HDRP actual temporal FSR2 and spatial FSR1/EASU, each input854x480 output1280x720; Native restores1280x720. Separate DX12 same probe PASS actual `amd.fsr3`, FSR2, FSR1/EASU at854x480 ->1280x720, then Native restored. DLSS/FSR4 unavailable on this tested card, skipped honestly. Built-in Unity6.7 scaling has no implemented frame-generation provider; no fake FG option. Actual FSR screenshot inspected; no measured FPS gain claim.
- Real `-abqTest -abqSampling -force-d3d11` PASS: actual HDRP camera None/FXAA/SMAA/TAA, explicit preference retained across preset changes, temporal owner helper suppresses redundant AA and Native restores saved SMAA; AF Off/2x/4x/8x/16x Unity modes, hardware bounds, pref round-trip and invalid defaults. The real 1280x720 pause screenshot shows readable separate AA and AF rows fitting above footer; original UI retained.
- Real `-abqTest -abqCar -abqCrashRecovery -force-d3d11` PASS: actual pole collision, four real injury doses, explicitly logged diagnostic 8 HP precondition before physical get-up (not claim naturally reached exactly 8 in every crash). Actual supporting road capsule checks, stable get-up begins t3.54 after .45 settled, 1.62s get-up; survivor remains HP8, no death fee, zero hood depth, physics/controls restored, normal walking verified. Actual collision windshield crossing and ejection preserved.
- All four current Windows probes exit 0 with expected Passed=True markers and no runtime exceptions. Unity 6000.7.1f1 Windows x64 exit 0, `PLAYER BUILD: Succeeded errors: 0`. Focused offline 11/11 (AA/AF4, FSR4, survivor3), only current features tested per user. Previous documented friend's old house topology/name mismatch not retested or changed; no old full suite result claimed.
- Deliver complete Windows folder, not ZIP; retain newest plus two prior manifest-owned VEX versions. Documentation-only commit follows exact compiled source.


### Decisions

<!-- Record decisions that affect both branches. -->

### Open issues

<!-- Record unresolved bugs, test failures, and required approvals. -->
