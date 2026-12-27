# Breaking Theft — original traversal movement studies

**Authoring evidence, not the player animation asset or a GTA V extract.** These studies provide editable original motion design for a generic adult proxy. Runtime animation on Walter and Jesse is separately authored in the existing procedural skeleton/IK controller by the integration team. No commercial animation, mocap, models, audio, code, or extracted GTA asset is contained here.

## Reference observations and provenance

1. [Rockstar Games GTA V owner's manual, p. 4 (public mirror)](https://manuals.plus/rockstar-games/gta-5-game-manual.pdf#page=4) documents a shared jump/climb/vault control. This supports a **single contextual jump edge**, not an automatic approach trigger. The official [Rockstar PC customization tips](https://www.rockstargames.com/newswire/article/51974aa3a724o2/rockstar-game-tips-tailoring-your-settings-and-controls-in?hl=en-US) also confirm keyboard and controller support; the exact climb animation timings are not published there.
2. [James Adams, 2020, Common Parkour Vault Techniques, Landing Styles, and Their Effects on Landing Forces](https://jmablog.com/research/pkvs/) and [literature review](https://jmablog.com/research/pkvs/read/literature-review): step vaults use a supported transition; the author's measurements distinguish landing styles and show greater peak vertical ground reaction force in running-style than two-foot precision-style landings. This is a small undergraduate study (10 experienced traceurs; poster abstract peer-reviewed, full dissertation not extensively peer-reviewed), not a direct motion dataset for the two characters. Inferences for our motion: don’t use one stiff landing for every traversal; retain momentum for a low obstacle, absorb it with staggered or two-foot support as appropriate.
3. [Croft, Schroeder, Bertram, J Exp Biol 2019, doi:10.1242/jeb.190983](https://pubmed.ncbi.nlm.nih.gov/30446542/): force-plate measurements and an optimization model show that horizontal-to-vertical transition involves a tradeoff between leg work and an intermediate approach speed. Inference: fast approach changes preparation; vertical gain is not a magic lift, and preserving all sprint momentum is not generally desirable for a high grab.
4. [Australian Parkour Association technique notes, climb-up, pp. 18–21 (public PDF)](https://motricidadehumana.org/wp-content/uploads/2015/08/parkour-techniques-and-movements.pdf#page=18): contact sequence description and example photographs show hands anchored, feet braced against a vertical surface, chest passing over the lip and arms becoming support. Inference: preserve grip until sufficient support is obtained, stage knees/feet over edge after chest, and do not force a foot into a face which cannot genuinely support it.
5. [Coordination of highly dynamic human movements, precision jump, Sci Rep 2018](https://www.nature.com/articles/s41598-018-30681-6): the authors describe lower-limb flexion, centered knee planes and arm counterbalance in precision landing. Inference: land with flexion and time-varying trunk/arm motion, not rigid knees.

Public descriptions and indexed metadata for GTA V climbing videos were searched, for example [Evolution of Climbing Animation in GTA Games](https://www.youtube.com/watch?v=C5YnvtDUeNw). The available research interface did **not** provide decoded game video frames. No frame-by-frame GTA V observations, timings, extracted game curves, or visual equivalence claims are made. Timing and proportions below are independent design values adapted to the user's non-acrobatic movement target.

## Files and editing

- `TraversalMovementStudies.blend`: open with Blender 5.3.1 or compatible Blender. Four scenes and four original named Action datablocks: `Walter_LowVault`, `Jesse_LowVault`, `Walter_HighMount`, `Jesse_HighMount`. Each has a real armature, bone-weighted articulated geometry, local quaternion/location F-curves, named timeline landmarks, camera, environment, lights and visible grip landmarks. The deliberately simplified proxy has original generic limb proportions, not the game hero FBX. Nothing is imported into runtime automatically.
- `GenerateTraversalStudies.py`: reproducible editable authoring source; arrays LOW/HIGH provide key control poses in metres, torso lean, wrist and ankle targets. It solves both joints against fixed bone lengths using original analytical two-bone projection, clamps unreachable targets, supports hand grip and wall brace, keys local FK transforms, corrects quaternion antipodes. It authors separate hero timings and slightly different proportions/roll. For broader variant changes edit these arrays and re-run.
- `VerifyTraversalStudies.py`: loads the actual saved `.blend` in a fresh Blender process and independently measures evaluated world bone heads against CSV, segment lengths, pinned wrist targets, quaternion continuity, and interior AABB intersections of selected bone **centrelines**.
- Four CSVs: per-30 Hz keyed frame with actual design joint landmarks, requested-target residuals and contact phase flags.
- `StudyMetrics.json`: generator-level numerical motion results; `SavedStudyValidation.json`: independent reloaded armature metrics.
- `Previews/*.png`: authentic Blender frames of the study rig at selected phase markers, not screenshots of Unity or GTA. Deliberately neutral schematic rendering for animation review rather than final character art.

Run locally in this directory:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b -t 4 --python GenerateTraversalStudies.py
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b -t 4 TraversalMovementStudies.blend --python VerifyTraversalStudies.py
```

Coordinate system of authoring study: +Y forward, Z up, X lateral. Low barrier: height .72 m and depth .24 m; high platform: top 2.05 m, depth 1.42 m. Runtime may choose other dimensions from geometry and actor reach.

## Authored timing and transfer guidance (not GTA timings)

| Key normalized phase | Low vault profile | High mount profile |
|---|---|---|
| 0–.12 | approach and compress | approach and lower hips |
| .18–.30 | lift leading leg, torso folds into hand support; left palm fixed | push from ground, raise both wrists onto lip |
| .30–.44 | one palm pinned, contralateral leg crosses | supported hang, knees bend with wall-facing feet, elbow flex |
| .44–.60 | hips remain low enough to preserve grip, free arm balances, trailing leg lifts | continuous pull; chest reaches lip, shoulders rotate into support |
| .60–.74 | release palm as weight shifts forward | lead leg first rises clear of height then crosses; hands transfer/eliminate support after valid reach |
| .74–.82 | descending lead foot then controlled knee bend | first foot load, hip advances; trailing leg clears |
| .82–1 | staggered landing and walk | second foot support, straighten, recover |

Nominal duration: Walter low 0.98 s, Jesse low 0.82 s, Walter high 2.88 s, Jesse high 2.45 s. Exact sampled duration is (frames-1)/30. These demonstrate difference in tempo without recasting either person as a competitive athlete. Support/geometry validation is required before each runtime motion; these fixed-height Blender studies are not an authorization to play a high animation regardless of reach or collision.

### Iterations and integration lessons

- Initial low-vault trajectory pulled the planted hand out by over 0.20 m. Lower body height/forward progression and torso fold were revised until grip targets remained reachable without changing limb lengths.
- Wall-braced foot should turn to the surface and its knee move rearward/laterally; using the ordinary forward knee pole pushed the leg through the front face.
- High grip wrist stays just outside the wall's near face, with the hand extending over the top. Backward elbow pole precedes the upward weight-transfer pole. This avoids an anatomically plausible wrist point producing an impossible forearm segment inside the wall.
- Animate the leading ankle *up* before it moves across the face. Runtime needs the same contextual collision and limb checks; the final visual rig must still be inspected for surface thickness/cloth contact (which cannot be established by centreline alone).

## Acceptance limitation

This folder is an original design aid and Blender-editable pose-source deliverable. It is not a motion-capture performance, independent biomechanical certification, full collision proof, final rendered clothing/skin, or proof of GTA V visual parity. Source studies use only two representative obstacles with four hero-tempo variants; the runtime's complete height/category matrix, input arbitration, geometry traversal, contacts, gameplay tests, camera and user delivery are the integration team's separate responsibility.

## Final authoring verification (actual Blender 5.3.1 reload)

| Study | Keyed frames | Sampled interior centreline intersections | Max pinned-wrist error in saved evaluated armature |
|---|---:|---:|---:|
| Walter low | 30 | 0 | 0.00074 mm |
| Jesse low | 26 | 0 | 0.00028 mm |
| Walter high | 87 | 0 | 0.00144 mm |
| Jesse high | 75 | 0 | 0.00096 mm |

Across 218 authored frames, max saved pose-head discrepancy to source CSV < 0.00172 mm, max bone length error < 0.00052 mm, no antipodal quaternion transitions. Five original authoring iterations progressively removed hand reach shortfalls and screened forearm/shin crossings (selected bone centrelines only; not full volume collision). Fifteen genuine EEVEE stills, plus `StudyContactSheet.png`, were created from final original Blender scenes. `SavedStudyValidation.json` is the authoritative per-study reload report. The clamp may shorten requested **unattached** endpoint trajectories (up to ~0.145m), but never stretches a bone. Further contact and root-path checks on real rig/mesh are essential to runtime acceptance.