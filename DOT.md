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


### Decisions

<!-- Record decisions that affect both branches. -->

### Open issues

<!-- Record unresolved bugs, test failures, and required approvals. -->
