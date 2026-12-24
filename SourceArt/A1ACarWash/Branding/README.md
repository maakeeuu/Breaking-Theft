# A1A Car Wash — authored signs and surface catalog

Time slice: 2011 Breaking Bad S4, verified on Salud S4E10, Bug S4E09, Cornered S4E06. Consult `../References.md` for direct image references. No downloaded photos, frames, scans, or complete models are included. Font output is newly rasterized artwork using system fonts only. Actual logo/fictional business names are franchise references; these original assets are not a license grant for commercial distribution.

## Files
- `../A1ABranding.blend`, edit-ready Blender 5.3.1 file, 62 shader materials from the shared catalog. A1ABranding.fbx exports 84 mesh objects (including four independent exact box collision proxies for pylon foundations and uprights).
- `Albuquerque/Assets/Art/A1ACarWash/A1AMaterialCatalog.json` — 16 CW architecture, 38 A1P props, 8 A1B branding entries. Every base/normal/mask path verified. 44 PNGs (~14.2 MB compressed): 39 procedural map files and 5 original print textures.
- `MaterialLibrary.py` / `build_maps.py` / `build_catalog.py` regenerate the surfaces and unified map catalog; `refine_cedar.py` is the narrow cedar-only rebake.
- `PrintShop.cs` generates original period print plates on the owner's Windows PC using System.Drawing via Windows PowerShell, not imported reference pixels.
- `author_signs.py` constructs and exports the final game signage, in real-world metres, X long axis, Y width, Z up.
- `preview_branding.py` imports the actual authored architecture and available props into a separate render scene without writing the game models. Use `-- --final` to update pylon/overall proof only.

## Material maps / UVs
Cedar shake: 1024², authored for a physical 2×2 m repeat (tile X/Y .5 since CW slope UVs equal metres); 11 irregular staggered courses, ten varied shake widths per course, vertical grain, overlapping bevel, seam relief, localized splits and modest weathering. 512² repeat maps for clay brick, concrete, asphalt, damp concrete, painted coating, brushed steel, plaster, rubber, fabric, wood and ceramic, roof membrane. Tangent normal maps, sRGB albedo, linear HDRP masks **R metallic, G occlusion, B detail (1), A smoothness**. PBR wet concrete sheen comes from authored roughness variation, not baked glare. No global shader changes. Prop artist's own palette is read as literal data from author_a1a_props.py. Apply map tiling uniformly across base/normal/data samplers.

## Signage/clearance
- 14 discrete white roof plaques, seven per long side, blue "CAR WASH" capitals. Reading order mirrored by positions but text always faces exterior. Y±5.60, top approximately Z10.35. No invented oversize short-end gable logo.
- Pylon at **X+37.0, Y−16.1**, double faces ±X, Y length 4.7m. S4E10 showed it beyond the eastern welcome canopy; integration and props verified ground footprint and vehicle egress. Two posts terminate below cabinet, with separate rectangular collision proxies; price cross strap lies recessed behind the separate $7.99 disk so letters do not get blocked.
- Welcome fascia x28/y−14.110/z3.63, 5.55m × .36m, blue panel with original round badges and exactly "WELCOME TO A1A CARWASH" in period white lettering. No additional post or invisible wall.
- Period circular cashier emblem x−12.160/y−2.95/z2.11, Ø1.40m. Tunnel wall badge x24.235/y.40/z2.15, Ø.86m; measured clear of vehicle opening and ahead of interior wall.

## Checks
Initial Blender build verified all object bounds inside ±38.1 X / ±19.1 Y and every pylon collider has exactly 8 distinct corners. True roof material proof reviewed by the material author and QA independently; aged cedar grain and overlapping staggered courses are visible, replacing the architecture artist's temporary mosaic look. Initial pylon render identified posts/crosspiece hiding text; corrected mesh height/depth before final baking, retained footprint. Final proof uses actual architecture and props. The earlier reference overview exposed the 0.05m fascia overlap; the corrected welcome-plane close-up proves its independent visible front placement. Preview PNGs use actual architecture and props as available; they are visual review only, not Unity/game physics or performance evidence. Root/integration own those checks.

## Rebuild
Run Windows PowerShell `Add-Type -Path PrintShop.cs -ReferencedAssemblies System.Drawing`; `[A1APrintShop]::Generate((Resolve-Path ../../../Albuquerque/Assets/Art/A1ACarWash/Textures).Path)` from this folder. Blender background `-b -t 2 -P build_maps.py`, then build_catalog.py after props palette exists, then author_signs.py. Render separately with preview_branding.py. Only VEX A1A assets are changed; no Git merges/fetches, no edits to Saul's office, no Unity project/global settings.



## A1A reception revision (VEX supplied interior stills)
Only the cashier badge changed position. Its new centre is Blender (-12.147, -2.12, 2.11), diameter 1.40 m. The cylinder back is X -12.132, just in front of the gray slatwall forward surface X -12.130; the face is X -12.164. The staff door is opaque, adjacent on the south side. All 82 other authored mesh geometry/UV/material assignments were compared exactly unchanged by `rebuild_reception_badge.py`.

`ReceptionPrintShop.cs` creates `A1S_MerchAtlas.png`, 16 entirely original air-freshener and auto-accessory card designs arranged in a 4×4 atlas, 1024×2048 pixels (256×512 cells). Prop geometry provides the independent visible package front planes and assigns each to a cell, allowing 0.016 relative-cell margins. No real product brand or photograph copied. `ReceptionSurfaces.py` and `build_reception_materials.py` add only A1P_MerchPrint, A1P_LobbyTile, A1P_LobbySlate and A1P_BlueCounter. WetPatch alone now has dedicated `A1T_PuddleSoft_Mask.png`, smoothness about .58, and a subtly dimmer tint. Shared WetConcrete, exterior materials and all earlier graphic textures unchanged. All 66 catalog records and paths checked. The original clean full catalog/map rebuild scripts incorporate these new local records and maps. All A1A branding is opaque independent geometry and has no print on any window glass, so pane destruction must not remove these signs. `preview_reception_materials.py` renders the actual new prop meshes and reads the measured slatwall clearance without modifying saved assets.
