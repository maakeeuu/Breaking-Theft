# Saul office street shell

**Runtime:** `Albuquerque/Assets/Art/SaulOffice/Architecture.fbx`. **Editable:** `SourceArt/SaulOffice/SaulArchitecture.blend`. The latter contains modular named meshes, shared shader swatches, editable bevel/weighted-normal modifiers and three inspection cameras. The Blender source script is `ArchitectureBuild.py`; nothing is downloaded at build time.

From the game repository root, reproduce with Blender 5.3 (background, factory defaults):

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b --factory-startup -t 3 --python-exit-code 7 --python SourceArt/SaulOffice/ArchitectureBuild.py -- --preview
```

The optional preview argument writes three stills into `ArchitecturePreviews/`. Preview cameras, light and sweep are **not exported**. These plates intentionally show the architectural shell alone; branding, reception, study, Liberty and parking form separate integrated assets.

## Scale and origin

* Blender metres: X across the shopfront, Y into the building, Z up. Glazing faces -Y, at Y=-5.50. Tenant width 12m; the three-shop slice is 36m wide. These are game dimensions, not a survey of the filming address.
* Hero entry center X=0, floor Z=.06, opening width 1.26m; first-person route is open. The leaf is hinged at X=-.63 and stands 83° inward. Red kick glass apron on the left rises to .74m. The right pane is free for the blue BAIL/BONDS panel on the branding layer.
* Membrane Z=4.51; front parapet Z=4.95; canopy face slopes from Z=4.04 to Z=3.30 at Y=-7.65. Actual evaluated render bounds (overhang/service hood included): X[-18.047,18.047], Y[-7.713,10.014], Z[-.150,5.478].
* The FBX contains `SAUL_FrontMarker` (0,-5.5,.1), `SAUL_RightMarker` (4,0,.1) and `SAUL_UpMarker` (0,0,3) for Unity alignment. `COL_*` objects are twenty hidden-render **box proxies**, not visual geometry or MeshCollider sources.

## Art / import checks

The reference register identifies the period. Ribbed metal canopy, low sage parapet, glass bays, bronze mullions and red kick panels reproduce the visual structure of the period frontage; cream classical columns belong inside the private studio, not outside. Service lane, party walls, rooftop plant and detailing are a plausible reconstruction where photographs do not provide measured drawings.

41 visible mesh assemblies; 53,936 triangles at LOD0, with 20 proxy boxes in addition. All visual assemblies have UVs. Reimport of the final binary FBX in Blender confirmed 0 degenerate triangles at face area ≤1e−10 m², the three expected marker positions, the bounds above, and all 41 UV sets present. The canopy comprises individually folded panels, eave, roll seams and brackets. Service entries, rainheads/downspouts, registers, meter bank, roof membrane and condenser guards have authored geometry. The latter is a separately named cheap-to-cull detail, not a multi-million-face grille.

Read `References.md` and the separate location QA report for the **joined** building. Existing Unity graphics/lighting and final collision traversal must be checked in the game; isolated Blender renders are not evidence of in-game frame rate or accessibility.
