# Jesse House landscape source

`author_landscape.py` builds the original exterior lot in Blender, saves `../Landscape.blend`, and exports `Albuquerque/Assets/Art/JesseHouse/Environment.fbx`. The 162 authored objects have 48,855 visual polygon faces, 62 collision proxies (static surfaces and physical boxes), 74,980 total triangles before runtime cook. All world positions are validated against the declared lot extents at export.

Local Blender axes: X width, Y rear depth, Z up; front faces -Y. Lot X[-13.5,23.5], Y[-12,15]; root chosen by integration. House/porches/garage/basement footprints explicitly excluded from lawn/surface collision. Driveway extends from the road-edge y=-12 to the garage bays at y=-3.20. Both drive and garage top are near -0.04 m. Curved front approach meets the architecture porch step at x=-4.87. Physical footpaths are explicit `MCOL_` triangles and must be kept nonconvex and static; their curves must not be convex-hulled into the lawn/house. Each `COL_` mesh has eight distinct box corners.

Gate `DOOR_JESSE_YARDGATE` is a single independently movable leaf at pivot `(9.22,-3.58,.015)`, width 1.12 m. `HINGE_JESSE_YARDGATE` is identity; `SWING_JESSE_YARDGATE` rotates +90 degrees about local +Z, into the +Y courtyard. All narrow `COL_DOOR_JESSE_YARDGATE_*` boxes are children of the leaf and retain the gaps between bars. Gate jambs/arch and all other yard boundary walls are static.

The front and rear planted areas contain mesh branches/trunks, original alpha-tested cottonwood foliage clusters, individual leaf meshes, grass accents, irregular stone beds, climbing ivy and shrubs. Main trees, gates, curved paths, front approach and driveway are based on the supplied house reference dimensions; no third-party mesh or source image is embedded.

`preview_landscape.py` is a read-only offline visual QA script with the real author `.blend` assets and shared PBR material library. Its front, porch, and yard proof camera images show the lot composition; the architecture asset is loaded fresh on each run. These images are development proof, not game screenshots. Runtime baking and actual game QA are separate.
