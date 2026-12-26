# A1A Car Wash QA

This checklist is intentionally narrow. It covers the replacement of the A1A Car Wash landmark only.
It does not replace the project's normal regression suite and it must not be used to claim completion
until the location has been inspected in the real Unity player on the target PC.

## Baseline

- Target branch: `dev-optimization-alpha-test`
- QA worktree base: `9f0733be0dc94b894601fa8297c26ea63754dcb7`
- Landmark entry point: `Albuquerque/Assets/Game/CityBuildings.cs`, `CarWash`
- Site reference: approximately `(101, 0, -1800)`
- Road constraints: horizontal A1A road near `z=-1800`; vertical access near `x=75`
- Evidence file: `Tools/carwash_qa_evidence.json`

## Before visual QA

- [ ] `git status --short` contains only the intended location/docs changes.
- [ ] `git branch --show-current` is the target work branch or an explicitly named QA worktree.
- [ ] `main` and `dot-dev-optimization-vex` are not checked out or modified.
- [ ] `CityBuildings.CarWash` is the only constructor for this landmark; the old primitive block is removed,
      not hidden underneath the replacement.
- [ ] `Progress.md` and `Handoff.md` state the model/material paths, reference sources, assumptions and status.
- [ ] `Tools/carwash_qa_evidence.json` is updated with the build SHA and test timestamp.

## Required Unity visual captures

Use one fixed resolution and the same graphics quality for every capture. Save the screenshots under a
local QA folder and list exact paths in `carwash_qa_evidence.json`.

1. **Road front / distant**: silhouette, steep roof, rooftop A1A letters, facade proportions.
2. **Front 45-degree**: roof edges, upper/lower glazing, blue canopy, no duplicate placeholder.
3. **Side / canopy**: columns, service volume, parking/forecourt and material breakup.
4. **Tunnel entry**: visible depth and exterior equipment; entry is open, not blocked by a decorative collider.
5. **Tunnel exit / parking**: exit is open, no invisible wall, curb/marking alignment.
6. **Close end facade**: seams, frames, gutters, sign scale and texture repetition.

For every view record `pass`, `fail` or `blocked` and a short reason. A Blender preview does not count.

## Required interaction checks in the Unity player

- [ ] Walk the player around the exterior without falling through the site or snagging on decorative meshes.
- [ ] Drive to the entrance, enter the visible tunnel path and leave through the exit/parking side.
- [ ] Solid walls and columns block the player/car; windows and trim do not create accidental walls.
- [ ] Both tunnel openings remain traversable at the full vehicle width.
- [ ] The building does not overlap or block the A1A horizontal road or the vertical access near `x=75`.
- [ ] Existing CityBuildings lifetime/dispose path does not leave duplicate objects after reload/restart.

## Focused performance check

Record the same GPU, resolution, quality and camera distance for all captures.
Only three samples are required: distant road front, 45-degree front, and close tunnel.
Record average frame time/FPS and note any shader compilation hitch, pop-in or GC spike.
Do not lower quality or run the entire regression suite just to make this checklist green.

## Completion gate

The location is **not complete** if any of the following is true: a primitive placeholder remains,
there is no real Unity screenshot set, an entrance/exit was not driven through, a collider blocks a
required opening, sources/licences are undocumented, or the evidence file still says `pending`.
