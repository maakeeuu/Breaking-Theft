# Contextual traversal polish — QA09 (2026-12-27 UTC)

User feedback after the first playable build: the body snapped and both knees folded together near the top edge; the camera flew upward too abruptly. User explicitly prioritized external appearance and requested a global picky check. Original release `bd05a26` remains intact.

## Corrected causes

- High climb: distinct staggered lead/trailing foot paths, hip-relative hanging extension, lead foot planted first, pelvis weight transfer and delayed rear leg. Stable IK pole/continuity scoring prevents instantaneous candidate changes. The high lift uses a monotone Hermite curve through the previous physical clearance waypoints. The broad-platform crossing has more time to transfer support.
- Far-side descent: real drop height sets a minimum time; hand/ankle/knee continuity moves with the descending body instead of accumulating lag and snapping into standing pose. Early shoe clearance and root-relative carried targets; smooth release of support-driven torso shift. High hand acquisition starts earlier and eases toward the grip; full palm stays anchored.
- Low/medium vault: localized airborne foot and partial wrist continuity, early shoe clearance, support release damping, small pelvis lift and more time according to rise/drop; ordinary step-over and other grip shapes retained.
- Camera: vertical inertia independent of collider/root, recovery continues after landing, predictive safe boom before occlusion on far side, actual-camera vertical rate limit only when collision checks allow. Standard look control and collision constraints retained; no global graphic settings or ordinary locomotion tuning changed.
- QA: actual world and root-relative camera speed/acceleration/jerk, joint positions/derivatives, 0.70 s recovery, all 3×3 gait/frame-rate cases per hero, skinned mesh sampling including 2.4m boundaries.

## Actual QA evidence

QA08 intermediate: 483/483 actual player checks, 66 trials. QA09 final candidate: 483/483 actual player checks, 66 trials (50 successes, 16 intended refusals/cancels), four actual Albuquerque passages. Zero sampled skeletal joint-center penetration in completed trials. Both heroes complete all valid heights up to 2.4 m and reject 2.6–3 m. All 18 combinations of walk/run/sprint and requested 30/60/120 FPS completed; real measured rate ~27.96–103.48 FPS under instrumented QA. 25 source contract checks passed after freeze (5+2+5+3+3+4+3). Prior geometry suite 131/131 was not rerun here; live path clearance was.

| Actual measured witness | Before | QA09 |
|---|---:|---:|
| Narrow 1.8 m camera vertical peak, Walter (m/s; QA05) | 26.38 | 3.17 |
| Narrow 1.8 m camera vertical peak, Jesse (m/s; QA05) | 23.08 | 3.17 |
| Narrow 1.8 m root acceleration, Jesse (m/s²; QA07) | 78.93 | 30.62 |
| Narrow 1.8 m peak joint speed, Jesse (m/s; QA07, foot snap) | 67.05 | 13.84 |
| High 2.4 m peak joint speed, Walter (m/s; QA07, wrist snap) | 32.46 | 12.12 |
| High 2.4 m peak joint speed, Jesse (m/s; QA07, wrist snap) | 24.97 | 12.35 |
| Low 0.6 m peak joint speed, Walter (m/s; QA08) | 25.40 | 8.41 |
| Low 0.6 m peak joint speed, Jesse (m/s; QA08) | 29.94 | 11.99 |
| Medium 1.2 m peak joint speed, Walter (m/s; QA08) | 20.25 | 12.52 |
| Medium 1.2 m peak joint speed, Jesse (m/s; QA08) | 27.65 | 12.61 |

QA09 maximum camera vertical speed in any successful measured route 3.405 m/s; high 2.4 m 1.45/1.58 m/s (Walter/Jesse), recovery peak 0.31/0.26 m/s. High 2.4m duration 3.677/3.214 s; narrow 1.8m now 3.616 s for each. Loaded palm aggregate P95 for high wall 2.5mm. Actual low/medium mesh sample penetration Walter 0.4–0.6 cm, Jesse 1.9–2.9 cm; remaining maximum 4.19cm Jesse H12 sleeve. Exact high fall/approach hand velocities and skin tolerances still have residual imperfections; no claim of flawless fingers, sleeves or certified GTA V quality. QA05 comparison used active-frame observation only; QA09 includes recovery, so its accepted camera maximum remains a conservative comparison. Joint peak magnitude can correspond to different joints or phases in different iterations.

Raw evidence: local `QA/TraversalQA05-Full`, `QA/TraversalQA06-CameraH09`, `QA/TraversalQA07-CameraH09`, `QA/TraversalQA07-H12`, `QA/TraversalQA08-Full` and `QA/TraversalQA09-Full` logs and per-frame/kinematics CSVs. The exact final QA09 matrix is included as `Tools/TraversalPolishResults.csv`. Real non-interpolated Unity HDRP film capture, ordinary retail path and unrelated interaction regression evidence are local QA/Builds outputs, not implied by the numeric pass counts.

## QA09 visual evidence

All four actual final-player film runs completed: ordinary camera 14 takes, city 4, side 2, angle 2 (22 total), direct Unity HDRP and explicit 0.70s recovery, no generated or interpolated video frames. Reviewed normal comparison contact sheets for both protagonists, side high-climb, angle extended climb and actual city frames. Lead-foot/rear-foot stagger, transfer silhouette and smoother camera track visibly improve over QA05. A very close wall can still pull the camera into its existing character-fade/near-first-person behavior after landing; this is collision protection, not an assurance of uninterrupted third-person framing. The ordinary shipping build completed with 0 errors and the same Assembly-CSharp SHA256 as QA09: DFC180E11600122D55A5740E51A300748C12E814D1EE26903CC4A09F0268AD2C.
