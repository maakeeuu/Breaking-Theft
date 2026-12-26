# Saul office street shell

**Runtime:** `Albuquerque/Assets/Art/SaulOffice/Architecture.fbx`. **Editable:** `SourceArt/SaulOffice/SaulArchitecture.blend`. The latter contains modular named meshes, shared shader swatches, editable bevel/weighted-normal modifiers and four inspection cameras. The Blender source script is `ArchitectureBuild.py`; nothing is downloaded at build time.

From the game repository root, reproduce with Blender 5.3 (background, factory defaults):

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b --factory-startup -t 3 --python-exit-code 7 --python SourceArt/SaulOffice/ArchitectureBuild.py -- --preview
```

The optional preview argument writes four stills into `ArchitecturePreviews/`. Preview cameras, light and sweep are **not exported**. These plates intentionally show the architectural shell alone; branding, reception, study, Liberty and parking form separate integrated assets.

## Scale and origin

* Blender metres: X across the shopfront, Y into the building, Z up. Glazing faces -Y, at Y=-5.50. Tenant width 12m; the three-shop slice is 36m wide. These are game dimensions, not a survey of the filming address.
* Hero entry centre X=-4.88, floor Z=.06, opening width 1.26m. Leaf is authored closed, with hinge at (-5.51,-5.50,.085) and signed +90 degree inward swing marker. The approved reference shifts entry left, followed by six windows (one narrow blue sidelight and five full-height main windows), with red kick panels to .74m, silver frames, and sage masonry piers. Roof, canopy outline, site bounds and other tenants remain unchanged.
* Membrane Z=4.51; front parapet Z=4.95; canopy face slopes from Z=4.04 to Z=3.30 at Y=-7.65. Actual evaluated render bounds (overhang/service hood included): X[-18.047,18.047], Y[-7.713,10.014], Z[-.150,5.478].
* The FBX contains `SAUL_FrontMarker` (0,-5.5,.1), `SAUL_RightMarker` (4,0,.1) and `SAUL_UpMarker` (0,0,3) for Unity alignment. `COL_*` objects are 158 hidden-render **box proxies**, not visual geometry or MeshCollider sources.

The new photo reference also depicts four round canopy lights. LIGHT_SAUL_DOWN_01..04 empty markers (Blender X -4.8,-1.7,1.4,4.5; Y=-6.18; Z=3.63) mount local light fixtures without changing city-wide lighting. Four new shell finishes and denser blue sidelight glass are local materials; neighboring finishes and materials stay untouched.

## Interactive glazing and swing-door authoring contract

* PANE_<tenant>_<bay>_<row> and COL_PANE_<tenant>_<bay>_<row> are one independent render and physics box per opening, including LOW/TOP rows and ENTRY_TOP/ENTRY_LEAF for WEST/EAST, and only the real six uninterrupted LOW panes R01..R06 plus ENTRY_TOP/ENTRY_LEAF for SAUL. Hero X boundaries: -4.184,-3.584,-1.9152,-.2464,1.4224,3.0912,4.76 with .035 per-edge inset; all six fixed panes cover z=.786..2.883. L/R numbers increment along +X within each bank. Frame and mullion collisions use COL_FRAME_ names, not broad solid boxes behind the glass.
* DOOR_SAUL_ENTRY is the moving mesh/root in its closed pose. HINGE_SAUL_ENTRY is its identity local marker; SWING_SAUL_ENTRY is its local +90 degree rotation about Blender Z. The leaf's PANE_SAUL_ENTRY_LEAF, matching COL_PANE_... four narrow COL_DOOR_SAUL_ENTRY_... frame colliders, and A17_Saul_Entry_Blinds are children, so glass, frames and slats rotate together. Door-mounted slats have no extra pane-blocking box. The side-shop entrance meshes are decorative closed doors but their glass is also split and individually destructible. Rear service entries remain decorative; the office's faceted Constitution wall is between its playable chamber and the exterior service facade.
* Reimported door centre at rest: (-4.891,-5.50,1.187); at 90 degrees: (-5.51,-4.881,1.187). The physics/interaction lifecycle (open/close, shatter, player traversal, save state) is implemented and tested in Unity separately from these Blender assets.

## Art / import checks

The reference register identifies the period. Ribbed metal canopy, low sage parapet, glass bays, silver mullions in the hero tenant and red kick panels reproduce the visual structure of the period frontage; cream classical columns belong inside the private studio, not outside. Service lane, party walls, rooftop plant and detailing are a plausible reconstruction where photographs do not provide measured drawings.

82 visible mesh assemblies; 55,520 triangles at LOD0, with 158 proxy boxes in addition. 36 independently named pane renders and 36 matching pane proxies. Native Blender 5.3 FBX reimport confirmed 0 degenerate triangles at face area <=1e-10 m2, no missing UVs, no opaque box blocking pane-centre rays, exact pane/proxy bounds, separate door frames/leaf glass, a signed 90 degree inward swing and the orientation markers. The canopy comprises individually folded panels, eave, roll seams and brackets. Service entries, rainheads/downspouts, registers, meter bank, roof membrane and condenser guards have authored geometry. The latter is a separately named cheap-to-cull detail, not a multi-million-face grille.

Read `References.md` and the separate location QA report for the **joined** building. Existing Unity graphics/lighting and final collision traversal must be checked in the game; isolated Blender renders are not evidence of in-game frame rate or accessibility.
