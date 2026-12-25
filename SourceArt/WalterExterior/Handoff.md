# Walter White — exterior handoff

## Production art freeze

- Scope: local White residence only, occupied S1–3 period. Existing building, interiors,
  working doors, board, pool/water geometry, road network and F6 location untouched.
- Source: SourceArt/WalterExterior/Environment.blend (editable original meshes/materials);
  author_environment.py, replace_legacy.py, audit_environment.py, render_proof.py.
- Game model: Albuquerque/Assets/Art/WalterExterior/Environment.fbx.
  SHA256 74C42407110D9059644F7125A21419575F0C798F583419572C2487D91D871505.
- Archive: Albuquerque/Assets/Art/WhiteHouse.abq,
  SHA256 9953C5BFA98D21A6F6B5AC7528E6727F042FBBCB2C28ECE447324B206206B6E8.
  Thirteen partial exterior records filtered by exact canonical vertex-position triangle match.
  All other archive packets (including every indoor, pool, house and moving leaf/board)
  remain original bytes. Full FtTwig and FtRock0..4 rows retained for stable Unity asset identity
  and exact manifest disables matching render/query instances. No new archive keys.
- Manifest: Albuquerque/Assets/Art/WalterExterior/WalterLegacyReplacement.json.
  Exact five legacy collider bounding boxes identified; new FBX includes eleven COL_ solids:
  main trunk; low window greenery; entry pair; garage column; mailbox post/shell; four rear shrubs.
- Basis markers: ANCHOR_RIGHT=(4,0,.1), ANCHOR_DEPTH=(0,4,.1), ANCHOR_UP=(0,0,2),
  ANCHOR_FRONT=(0,-5,0) in Blender (X/Z world orientation correction by integration owner).
- Catalog: WalterMaterialCatalog.json; unique WHX_* materials; original gravel and timber
  base/normal/HDRP mask maps in Textures; no series photos used as game textures.
  Set WHX_Hedge* and WHX_TreeLeaf* double-sided on opaque actual leaf triangles.
- Performance: 312558 visible new triangles after the focused S1E1 canopy/column density polish, 149 meshes including 11 box proxies; detail stone
  fields batched by location/material, no collider per pebble/leaf. Removed legacy partial
  triangles and six disabled whole rows reduce net increase. Existing optimized foliage split
  remains viable: Street__FtLeaf2 65684 vertices/32842 triangles; exact cells
  [3936,14340,5996,8570], zero cross-cell triangle, every vertex referenced.
- Native FBX audit: all anchors exact, 149 meshes, 0 tiny/degenerate/nonfinite faces, 0
  missing UVs; mailbox shell, coiled hose and retaining sleepers manifold with positive signed
  volume; all 11 proxies eight vertices/twelve tris. No driveway/F6 proxy intrusion.
  NativeFBXAudit.json contains per-collider dimensions and evidence.

## Reproduction

Run author_environment.py using Blender 5.3 with --python-exit-code 1 to reproduce the new
FBX, materials and Blender file independently of the baseline house. replace_legacy.py originally
ran with --apply on local VEX baseline eb9d1dc only; it is now idempotent on the audited result.
Do not run the old full house recipe, which requires unrelated legacy furniture sources and would
rewrite interiors. Do not fetch or merge other branches. Runtime import/integration owned by
Agent 5; no Unity launch or player run by this art agent.

## Known evidence limits

References.md records episode stills, period corroboration, exact scope and approximate object
dimensions. The real species of greenery is unconfirmed; original appearance by shape only.
Unseen far rear side plant count/spacing is not asserted and existing geometry retained rather
than inventing replacement. No modern/flash-forward security fencing, event-specific birthday
string lights, new gates or other additions without evidence. The two rear pairs are inferred to
match the two corresponding existing rear window apertures; not a surveyed real lot. Garage facade,
existing doors, wall details, pool water and patio layout remain baseline. Full runtime visual,
navigation, car and performance checks are pending the owning integration agent.

## Reviewed native render evidence

All six preview frames are in Previews. 01_Front_Street, 02_Front_Entry, 03_Mailbox and
05_Back_Windows were rerendered from the final FBX-equivalent Blender source after both
foliage revisions and inclusion of the unchanged shell context. 04_Back_Pool and
06_Retaining_Bed are from the preceding source version (rear geometry proved identical by
FoliageRefineAudit.json). All six visually reviewed; front canopy/column dense after polish,
mailbox post and shell grounded, entrance hedges and path readable, gravel and weathered rail
materials coherent, rear shrub stems support leaves and retain gaps. Existing far background
foliage remains baseline and its exact period species/count is not asserted. Blender proof
uses approximate context materials, not the actual HDRP game; runtime photos still required.
SitePlan.svg provides a separate coordinate-based lot plan and object placement legend.
