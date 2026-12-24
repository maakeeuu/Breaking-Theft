# Saul Goodman office: acceptance and visual comparison

## Scope and evidence

This is a landmark-only check for the VEX branch of Breaking Theft in Unity HDRP. It does not test or change any earlier car, ragdoll, graphics/upscaling or house mechanics. All Unity runs for this task are coordinated through a single editor/player owner. A build report proves compilation, not a physical route, a recognizable silhouette or an accessible interior. Numerical tests and frame inspection are therefore reported separately.

### Reference anchors (no reference pixels are shipped as textures)

- [GQ: 2013 guided tour with the show's original production designer, Robb Wilson King](https://www.gq.com/story/before-better-call-saul-take-a-guided-tour-through-goodmans-breaking-bad-law-offices). The exterior still shows a **low retail strip**, dark recessed glazing, long silver ribbed canopy with subdued green/gray upper fascia, a red rectangular script sign with dark blue accent, and Liberty offset left above the sign on a red/white striped base. The office is not a monumental yellow courthouse.
- King's interview and interior stills show a cramped faux-wood reception with horizontal blinds vs. a theatrical private room with columns, warm parchment around a canted rear wall, blue carpeting and high glowing portholes. Wide reference: [filming location guide, page 15](https://www.egumeny.com/wp-content/uploads/2014/01/breaking-bad-tour2.pdf#page=15). Research identifies five portholes in the wide frame, versus four visible in the cropped GQ frame.
- [Marc Valdez: period location photographs; section Saul Goodman's Office](https://marcvaldez.blogspot.com/2012/01/breaking-bad-filming-locations-season-2.html). Compare the retail frontage and red lower window panels, not the current occupant's decor.
- The intended reference is the operating law office in **Breaking Bad**, not a subsequent tenant or the evolving office in Better Call Saul. Rear services, parking fit and the connection between exterior filming location and interior set must be identified as reconstructions rather than surveyed dimensions.

### Targeted checks

| ID | Evidence needed | Inspect |
|---|---|---|
| A1 | Editable Blender scenes and actual FBX import | Human-scale units, correct facing, normals/UVs and visible silhouettes from road, side, rear and roof. |
| A2 | Frontal eye-height and oblique parking frames | Low strip profile; canopy ribbing; sign, Liberty and glazing relationship; readable lettering (not reversed); no stretched texture, visor clipping or hovering base. |
| A3 | Close/frame and interior views | Identity survives at walking distance. Glass is readable, not a pink fallback. Waiting room and private room read differently. Interior columns, portholes, desk and backdrop have depth. |
| A4 | Normal Unity-built player scene | A single Saul landmark and no old LAW/OFFICE box; original A1A, Jesse and Los Pollos unaffected at their distinct positions. Road/parking entrance clear; door scale and dimensions reported. |
| A5 | Collision and movement checks | Road-to-parking path, walkable threshold and passage to the private office, solid shell, glazing, supports and furnishings. Distinguish controller movement, casts and simple visual judgment; do not describe casts as actual driving. |
| A6 | Day/night exterior if supported; roof, rear and signage closeups | Screen captures desired at a common 1920x1080. Log camera conditions and any missing/underexposed views. No change to global graphics settings. |
| A7 | Asset/scene measurements | Paths to editable sources, prefab, materials and exports. Triangle/render/LOD/collider counts as measured; avoid claiming frame rate without a runtime measurement. |

**Status as of preproduction**: reference anchors inspected; historical context and test criteria established. Original placeholder identified at (420, 0, 320); frontage road runs east-west at z=320 with 8 m driving width. Proposed replacement anchor (420, 0, 344), south-facing, aims to free that road and join the north shoulder. Actual build, import, route, appearance and performance are not yet verified.

### Blender and source-art inspection (first iteration)

- Viewed the genuine architectural source renders `ArchitecturePreviews/Facade_Daylight.png`, `Shopfront_Detail.png` and `Rear_Service_Lane.png`. On the south facade the broad ribbed canopy, green fascia, inset glazing and very low retail silhouette match the exterior reference. On the north side the three service doors, utility lines, roof units and coping give the plain service elevation a distinct scale. The reference does not establish this exact rear layout.
- **Correction returned:** the first shell's hero kick panel measured about 0.17 m from sill base to cap and read as a thin red skirting line, unlike the period frontage. Artist asked to raise only the left-hand red panels to roughly 0.6-0.7 m, leaving the door/BAIL area clear. Check the revised frame, not just the generator.
- Viewed the authored print sheets `SG_BetterCall_Enamel.png`, `SG_BailBonds.png`, `SG_WindowLettering.png` and their genuine Blender sign/surface proof `Branding/SignageProof.png`. The cream script, blue wedge, red field and contrasting storefront lettering are distinct at source resolution. This test cannot establish opacity or readability through the HDRP camera; those depend on the imported materials and actual lighting.

### Reimport and corrected source review

Fresh read-only import of all four **exported** FBX files into Blender 5.3.1 on the owner's Windows PC. Test script: `QA/audit_fbx.py`; local machine-readable output: `../SaulOfficeQA/blender-audit.json` relative to the repository root. Coordinates below are in metres (Blender Z-up); counts are source triangles, **not** per-frame visible tris or draw calls.

| FBX (SHA-256 prefix) | Visual meshes | Source visible tris | Box proxies | Notes |
|---|---:|---:|---:|---|
| Architecture (`20166c09`) | 41 | 53,936 | 20 | Extents include canopy/coping: x ±18.047, y -7.713 to 10.014, z -0.150 to 5.479. |
| Environment (`d4125062`) | 14 | 30,098 | 15 | Parking and roof balloon: x ±20.9, y -18.9 to 11.8; torch reaches z=9.362. |
| Interior (`50d3899d`) | 19 | 63,282 | 14 | Visible set spans 11.886 m wide / 14.755 m deep. Three faces on the executive desk at area <1e-12; not collision geometry. |
| SaulBranding (`d00dd612`) | 8 | 288 | 0 | Separate signs, window graphics and paperwork; no sign colliders. |
| **Total** | **82** | **147,604** | **49** | All 82 visual meshes have UVs; no nonfinite vertex, active UV coordinate or polygon normal in the imports. |

The initial architectural FBX had 688 near-zero-area faces on roof caps, service entries and HVAC. The artist corrected the thin bevels; reimport of the final architectural FBX reported **zero** at <1e-12, without loss of visual triangles or proxies. The corrected shell render shows a broad hero kick panel, still clear of the doorway. The three remaining near-zero-area faces on the desk are not evidence of visible corruption; inspect the desk in the game camera.

Inspected original Blender renders of the inflatable, executive office, reception and forecourt (`../QA/SaulProps/{liberty,study,waiting,forecourt}.png`, outside the repository). The torch rises on the viewer's left over a soft striped base; seams/drapes, crown, tablet and hands read clearly. The blue-carpeted office is distinct from the wood-paneled public reception; an angled rear arrangement, bright round portholes, columns, practical desk lighting and desk fixtures supply the private-room silhouette. The five portholes exist in the source; a close crop need not show all five. Asphalt has patches, stripes, wheel stops and parking/access clearance. **Props-only reviews intentionally omit the shell, printed mural and the assembled game lighting.**

### First player attempt: evidence rejected, movement verified separately

- `../SaulOfficeQA/build01.log` records `PLAYER BUILD: Succeeded errors: 0` and an office bake of 147,604 source triangles, 83 static renderer/material batches and 49 box proxies. These are counts, not a measured frame-time improvement. Range culling uses existing Unity LODGroup screen fractions (small details .06, interior .07, main exterior .008), not separate low-resolution impostors.
- In `../SaulOfficeQA/player01.log`, the office replaced the old strip proxy, all 83 assigned render materials used HDRP/Lit and the 49 colliders were solid boxes. The front opening and car-sized parking passage were clear; window/rear shell blocked; waiting-room floors and both tire tracks on the lot were supported. This is a geometric vehicle-envelope check, not an actual drive. The real player controller moved from the parking walk-up through reception (420.00, 339.88), into the private office (422.10, 346.97), and back through the door. Street layout/neighbor generation remained in place in the source.
- **Player01 failed visual acceptance:** all 10 backbuffer PNGs were identical (SHA-256 `9ff2a7e5...`); opening 01_Road_Day showed pure black. The probe itself rejected every frame. No first-run screenshot is published or used for art comparison. Retry with genuine captures of the actual game camera.

### Player02 (intermediate): why an automated pass was not final art approval

`player02.log`: Radeon RX 580, D3D11, 1920x1080 output, physical route passed, 10 distinct captures rendered by the actual game camera, `Passed = True`. Independently opened the road, frontal facade, parking oblique, threshold, roof, rear/side, sign close-up, reception, private office and active nighttime angle.

- Compared to the original exterior, fascia/canopy proportions, red/cream/blue sign, left-side Liberty torch and red kick panels are recognisable. Window letters face the viewer, have transparent surroundings, and the reception can be seen through them. Night uses the game's own moonlit sky, not a different authored backdrop.
- Roof access units, service doors, downpipes, painted parking markings and wheel stops are genuinely modeled. Neighboring storefronts are abbreviated; the surrounding world remains the existing sparse city slice rather than the complete modern Albuquerque shopping center.
- **Rejected details:** (1) the authentic striped balloon base was visible only in the roof shot, hidden by the parapet from the street; (2) five portholes, Ionic details, chairs, blue carpet and desk were visible, but the wall behind the desk appeared blank. The period office has a readable parchment motif. These were sent back for local asset corrections. The first ten real frames stay local as iteration evidence, not the final set.

## Final acceptance | Player03 | 2026-12-24

**Compiled source:** `e5f63b29823bdede54eaef7a967fd2c3478f0534` on `dot-dev-optimization-vex`, following original asset checkpoint `74a7762b4b4ca588810eac88d940984eff2040a6` and merged baseline `e1b4539d32c2bd16211b47dc3621b5cdd40c72bb`. [Inventory of the 418 changed paths between baseline and compiled source](QA/CompiledFiles.txt); verification-only images and these documents are separate from compiled player assets.

- **Build/route:** `../SaulOfficeQA/build03.log`: `PLAYER BUILD: Succeeded errors: 0`; `../SaulOfficeQA/player03.log`: Radeon RX 580 / D3D11 / 1920x1080, `SAUL OFFICE PLAYER complete. Passed = True`. The real player walked the outer entrance, crossed the reception partition into the private office, and returned. The existing frontage remained free, both wheel tracks had ground support and the car-sized box cleared the approach. This checks vehicle dimensions against actual colliders; it is not a recorded driving session.
- **Rendering:** opened all ten distinct output frames from the real game camera in `C:\Users\Walter\Breaking-Theft-Vex\SaulOfficeQA\Player03`. The sunlit wide and parking angles now show the red/white base and the torch left of the sign. The roof shot shows the new physical support. Sign lettering reads in the correct direction and the glass gives a view through to the reception; the non-enterable adjacent bays are intentionally simplified. The private-room shot shows all five portholes, six columns, blue carpet, flags, desk and **We the People** print between columns. The print is an original layout and normal partial occlusion by columns remains. The night frame shows real sky, readable signage and warm local light at the entrance. It is not a literal recreation of the show's lighting, crowds, or full shopping center.
- **Final asset audit:** `../SaulOfficeQA/blender-audit-final.json`. Environment is now 31,218 visual tris/15 meshes (SHA-256 prefix `9ceb6630`; torch Z 10.1723 m); branding remains 288 tris/8 meshes (`bc9d43c5`; mural moved in front of panel). Architecture and interior exports retain the hashes listed above. The final package totals **148,724 visible source triangles, 83 source visual meshes, 83 baked renderer/material batches, 49 non-mesh box colliders**. Every visible source mesh has UVs; no numerical corruption was detected. No FPS/VRAM claim.
- **Final evidence:** [contact sheet](QA/Evidence/SaulOffice_Review.jpg); unaltered [day facade](QA/Evidence/02_Facade.png), [office](QA/Evidence/09_Office.png) and [night](QA/Evidence/10_Frontage_Night.png). The sheet assembles existing game-camera pixels at reduced scale with captions outside the frames; the 3 separate PNGs are byte-identical to their source captures. Neither period photographs nor Blender-only renders are substituted for game output.
- **Scope/limits:** the single, original Blender-built office replaces only its old city proxy; no external storefront scan was imported. Game-local layout, technical roof/rear and abbreviated adjacent tenants are reconstructions. The audience-facing hero interior is accessible; no additional functional premises or NPC systems were tested or added. The office uses the city's existing sparse surroundings. No DLSS/FSR configuration or unrelated gameplay probe was included. There are three submillimetre/tiny faces on the desk mesh, not on collision proxies; the visible desk is intact in the inspected frame.
