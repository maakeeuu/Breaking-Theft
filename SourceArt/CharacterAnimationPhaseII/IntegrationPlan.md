# Breaking Theft — Phase II integration and acceptance

**Goal**: replace robot-like pose formation with a visibly human, weighted body movement system for Walter and Jesse without changing appearance, world, driving or established controls.

**Baseline**: 0f896f7a3f2e866fc04c0a82343c1af98681df61. Local checkpoint vex-animation-phase2-baseline-20261225 and intact published Windows package. Work exclusively in dot-dev-optimization-vex on the user's own PC.

## Architecture / ownership
- Research: nine actual previous videos, exact time stamps and source causes; human references and lawful movement examples. Do not copy game assets.
- Rig: canonical WW semantic joints survive unchanged; new weighted DEF deformation layer separate from reduced physics skeleton; reproducible native Blender sources; unchanged original FBX and neutral appearance. Preserve existing morph versions, including eyes, hands and phone/grips.
- Locomotion: authored pose data/phase matching and context, distinct characters, directional and start/stop/run/sprint states; no new root owner. Ground locomotion controls the actual collision-resolved trajectory.
- IK and interaction: independent loaded and swing constraints; stance transfer and natural ascent/descent, hand/foot reach, collision-aware furniture and doors. Ordinary stairs use every actual tread, fast stair motion may skip only intentionally.
- Physics: live segment mass-centre and velocity, supports and recovery, active joint targets, bounded partial reactions; preserve vehicle ejection and recovery.
- Root: F7 opt-in independent anatomical readback (actual joint directions, pelvis and thorax angle, excursion, contact times and measured motion changes), coordination, scoped local checkpoint/build delivery and final report.
- Independent QA: compare actual same-route previous and new builds; inspect front, back, side, 45 degrees, close-up and gameplay view. Only QA may run Editor/standalone tests; never stop an unrelated process. Record full-speed actual clips on final binary. No external pushes, no unrelated user changes staged.

## Gate order and evidence
1. Confirm baseline worktree and previous evidence; preserve exact baseline.
2. Before integrating, research and rig audits identify primary causes of the permanent crouch and rigid upper body; agree shared bone/pose interfaces without changing original physical skeleton.
3. Build first candidate after code / assets are complete and compile. Judge basic slow and normal walking first: posture, knee extension in midstance, transfer and counterrotation, shoulders and varied arm motion in both heroes. If these fail, correct architecture before mass interaction capture.
4. Review run/sprint, acceleration/braking, directions including reverse/side, stair transitions, terrain, jumps, native stairs and house, interactions, and local active physics; reject regressions (including input, F6, car).
5. Measure same-route and same-resolution performance before/after; unavailable native counters are unknown, not zero. Separate measured geometry from commands, and compare ranges rather than reward minimal motion.
6. Final build and all final videos from the same package; SHA verification. Distinct video sequences 01–20 as defined in the prompt, with comparison source labelled. No invented footage, motion interpolation, artificial time changes or copied music. Actual final source list and hashes, native Blender assets, reference database, measured outcomes and independent visual observations in final report. Deliver plain absolute Windows executable path in chat and video files/report, with honest residual defects or resource requirements. AAA level is a target, not a proven fact merely because tests pass.
