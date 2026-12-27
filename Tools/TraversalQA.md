# Contextual Traversal QA — VEX

## Opt-in actual player tests

Use a fresh output directory; never run into the user's save/profile directory. The player harness creates its own additive physical course only for `-abqTest -abqTraversal`. It creates sixteen-meter-separated airspace above Albuquerque's normal terrain and a real floor; the fifteen 0.20–3.00 m obstacles alternate narrow/wide and have measured markings. Their static collider and visible mesh coincide. No fixture is included in the shipped city. The same real Walk update consumes the jump edge, movement, camera and gait commands; the probe does not set traversal flags or move the player while a route is in progress. Stage setup teleports only between trials through the existing Probe.Place method.

- Smoke / faster iteration: `-abqTest -abqTraversal -abqTraversalQuick -abqTraversalHero Walter -abqOutput <fresh dir>`
- Standard matrix: `-abqTest -abqTraversal -abqOutput <fresh dir>`
- Single hero: add `-abqTraversalHero Walter` or `-abqTraversalHero Jesse`.
- Actual film: `-abqTest -abqTraversal -abqTraversalFilm -abqOutput <fresh dir>`. Add `-abqTraversalFilmSide` for witness side-camera footage. Each hero performs four representative takes at 0.6/1.2/1.8/2.0 m. The footage is a direct HDRP player camera render, not a reconstruction; game time advances 1/30 s per rendered frame in film mode, so film is not performance evidence. Use the actual game's graphics defaults. No DLSS/FSR changes.

The matrix tests both stories, low and high obstacles, target cap restoration, 30/60/120 FPS requested limits (actual measured values in CSV), movement before/after, normal jump without an obstacle, no activation by walking alone, re-press and camera input during traversal, blocked far landing, restricted angle, ceiling, and loss of a static support. 2.2–2.6 m obstacles represent physiological range boundaries, not guaranteed success; valid traversals must complete or be cleanly refused. 2.8 and 3.0 m must refuse. At least one real existing obstacle near Walter's home for each actor is required in non-film runs. The production geometry survey is used only to discover candidate authored colliders for the real-world section; the actual trial uses gameplay input.

## Evidence

- `traversal-matrix.csv`: classification, active/complete/abort counters, refusal reason, measured FPS, elapsed duration, physical target error, maximum root speed, sampled skeletal joint/skin solid penetration, loaded-palm P95 and restored capsule.
- `*-frames.csv`: frame-indexed real pelvis-root/camera positions, normalized phases, loaded palm target errors and measured penetration; these are sampled observations, not authored animation inputs.
- `*.png`: direct game-world HDRP images in film mode at 960 x 540. The engine film marker logs identify each take. Encode each take, e.g. with Blender's Video Sequence Editor or a locally available ffmpeg:
  `ffmpeg -framerate 30 -i "Walter_H09-%05d.png" -c:v libx264 -pix_fmt yuv420p Walter-H09.mp4`
  No fabricated frames or camera edits to the animation. Validate sequence frame count, nonblank images, and review clips side/normal at normal and slowed playback. This encoder invocation is an example, not a claim that videos are already produced.
- Actual installed world collider names and bounds are logged as TRAVERSAL WORLD.

The harness emits ABQ TEST PASS/FAIL and terminates with ABQ TRAVERSAL COMPLETE. Runtime logs and recordings must be observed before any passing or AAA-fidelity claim. There is deliberately no assertion that a numerical metric alone proves animation quality. Actual repeated camera runs and visual review remain essential.
