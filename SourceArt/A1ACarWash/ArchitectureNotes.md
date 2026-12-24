# A1A Car Wash — architecture source and import contract

## Assets and procedure
- Editable original scene: `SourceArt/A1ACarWash/A1AArchitecture.blend`
- Deterministic Blender 5.3 source: `SourceArt/A1ACarWash/ArchitectureBuild.py`
- Export: `Albuquerque/Assets/Art/A1ACarWash/Architecture.fbx`
- Intermediate/final visual plates: `SourceArt/A1ACarWash/ArchitecturePreviews/` (front-west, long south side, rear-east oblique, S4E10-like oblique, interior wash-lane; same 1600×900)

Build from repository root with:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b --factory-startup -t 3 --python-exit-code 7 --python SourceArt/A1ACarWash/ArchitectureBuild.py -- --preview
```

Omit `-- --preview` for asset-only export. The script constructs all geometry from original mathematical profiles / mesh data, with Blender UV layers, controlled bevel and weighted-normal modifiers. Actual material artist-created PBR tiles from A1AMaterialCatalog.json preview in the .blend using relative texture paths (42 resolved texture image refs; no downloaded model, external texture scans or stills). Preview world, temporary lights and camera rig never enter FBX. The shell plates intentionally omit the separately authored surrounding lot, awnings, brand, wash equipment and customer furnishings.

## Agreed dimensions and architecture
- S4 era. Sources: [S4E10 "Salud" exterior](https://www.breakingbad-locations.com/wp-content/uploads/2014/09/E10-Salud.mkv_001177027.jpg), [S4E03 "Open House" opposing side](https://www.breakingbad-locations.com/wp-content/uploads/2014/09/E03-Open-House.mkv_001695888.jpg), [S4E06 "Cornered" tunnel interior](https://www.breakingbad-locations.com/wp-content/uploads/2014/09/E06-Cornered.mkv_000659307.jpg), [2013 structure photo](https://commons.wikimedia.org/wiki/File:Octopus_Car_Wash,_Albuquerque_NM.jpg), and References.md by research.
- The 49m length and 14m width are approximations, not a measured survey. Geometry follows the two steep long outward-flaring shingle faces with raised straight parapets, shorter glazed end header, flat depressed central roof, curved upper glazing corners, recessed window bays and slanted reddish fins. This is not a pointed A-frame or a standard peaked gable. Rear service positioning, exact internal partition, identical playable vehicle/tunnel lane and lobby floor levels are reconstructed.
- Basis X long length, Y across, Z vertical, metres. Shell X±24.5, max roof-side width Y±7, upper parapets at Y±5.60 and Z9.30; real body bounds including parapet caps, gutter, ladder, thresholds: X[-24.5985,24.644], Y[-7.1287,7.1287], Z[-.23,9.322]. Branding letter boxes and canopies separately supplied. Local public front side Y=-6.05, short west end X=-24.5.
- Site anchor agreed with integration Unity (118.1,0,-1772.9), lot local X±38,Y±19, exact west and south road shoulder connections; architecture doesn't edit roads.
- Tunnel clear opening y=[.9,5.7] width 4.8m; slab top -.04 so analytical vehicle road-height behavior preserved. Portal lower lintel at Z3.38 (3.42m clear vertical height); raised sectional door lower edge above opening. The initial tall tunnel followed the filmed interior; the later user-directed revision encloses it with a real lower panel ceiling (see revision below). Lobby floor top .055, public doorway X=-21.65 Y=-6.05, width1.30 and a separate real static leaf propped open. No new car-wash gameplay or dynamic door interaction added. The later revision authored destructible glass using the existing pane runtime contract.
- Markers: A1A_FrontMarker=(-24.5,0,.1), A1A_RightMarker=(4,0,.1), A1A_DepthMarker=(0,4,.1), A1A_UpMarker=(0,0,3), A1A_TunnelWest/East=(±24.5,3.3,-.04), A1A_LobbyEntry=(-21.65,-6.05,.055). All verified after native reimport. Actual light mount markers LIGHT_A1A_LOBBY_01..03 at x -22,-18,-14, y=-3,z=3.22 and LIGHT_A1A_TUNNEL_01..08 at x -21,-15,-9,-3,3,9,15,21, y=3.3,z=4.18.

## Visual iteration and native checks
First prototype: 60,920 render triangles, 401 proxy boxes; four plates compared against the photographed form. QA recognized forms, noted tiny black curved frame joins and patch-like preview shingle; corrected using an explicit continuous mitered ring, reduced layered eave rows and enabled actual PBR tiles instead of procedural roof swatches. Optimized unnecessary static physical pane-by-pane boxes to per-solid-bay proxies; retained independent exact public opening and portal collisions. Reinforced slanted supports with actual rotated box geometries. Corrected 64 degenerate micro bevel polygons on service cabinet via 2mm chamfer.

Final native Blender FBX reimport (not just exporter report): 86 visual mesh assemblies, 45,056 triangles; 129 hidden-render COL_ boxes, each with **8 distinct corners**. No degenerate face area <=1e-10 m², no nonfinite coordinates and no missing UVs. No axis-aligned box overlaps with continuous clear vehicle region X[-26,26], Y[.901,5.699], Z[-.02,3.23]; no blocker within the tested central public doorway approach X[-21.99,-21.31], Y[-7.2,-4.78], Z[.10,1.90]. This isolates shell collision, not final assembled props or in-game player/vehicle behavior; those require Unity probes and final QA.

The upper glass and lower panes are actual visible meshes/frost glazing, not alpha-only holes. The initial static pane-bay collision was replaced in the later revision below. No broad box fills either tunnel portal, the customer doorway, or any glass aperture. Trim microdetails are named Detail_* for distance culling, roof silhouettes/core never use detail groups.

Source/exports confined to A1ACarWash. No branch fetch/merge performed, no edits to Saul or other landmarks, no Unity launched by architecture author. VEX local baseline 516eccf per user override. 

## User correction: actual tunnel ceiling, isolated floor and independent glass
Baseline VEX 57a940b. No merge/fetch or changes outside A1A. The exterior shingle roof and all window positions are preserved. Added a physically enclosed tunnel ceiling with real panels, support trim, enclosed side upper liners and sealed stepped transitions. Main underside Z4.85 across X[-22.75,+22.75]; each terminal shutter alcove underside 5.75 across X[-24.46,-22.75] / [22.75,24.46], preserving raised shutter vision panels and hardware up to approximately 5.60. All span boxes COL_TunnelCeiling_Span0/1/2, step and liner proxies are physical. Existing light mounts at Z4.18 unchanged; short hangers connect to actual lower slab. Vehicle envelope and road-height slab top -.04 unchanged.

Floor diagnosis: the original lot asphalt top -.04 and tunnel concrete top -.04 were exactly coplanar. Architecture keeps the single original concrete tunnel floor and its collider. Props layer owns the lot and cuts out the corresponding X[-24.5,+24.5], Y[.55,6.14] region to prevent the duplicate asphalt from the environment layer; visual wet patches and rail equipment are separate overlays. North facade kick apron extends down to road floor -.04, removing the low visible gap.

160 actual distinct architectural glazing meshes / 160 corresponding movement proxies matching exact PANE_A1A_/COL_PANE_A1A_ IDs:
- 72 SIDE_N00..N11_01..03 and SIDE_S01..S11_01..03 plus SIDE_S00L_01/02 and SIDE_S00R_01.
- 60 UPPER_WEST/EAST_01..10_01..03, each curved upper pane retains its clipped real polygon with conservative tight rectangular proxy inside its framed cell.
- 10 GROUND_WEST/EAST_01..05.
- PUBLIC_ENTRY_LEAF and PUBLIC_ENTRY_TRANSOM, separate from the open door frame and independently replaceable.
- 16 SHUTTER_WEST/EAST_01..08 (the real raised sectional-door vision glass band).
No combined glass mesh or broad physical bay behind them; opaque side kick/header rails/frames and raised shutter solid rows have distinct collision only. PANE names pair individually with existing runtime glass component through Unity bake.

Final Blender native FBX reimport: 244 render mesh assemblies, 46,228 render triangles, 548 eight-corner collision boxes (178 fewer than the first split-glass revision). 160/160 named mesh/proxy pairs, exact physical centre alignment, each clipped polygon contains its own proxy centre, zero non-independent glass slots, zero degenerate triangles or missing UV. 320/320 near-centre two-sided physical rays hit the matching independent pane first, without another frame or hidden broad collision. Continuous tested vehicle-lane envelope X[-26,26] Y[.901,5.699] Z[-.02,3.23] and public door approach X[-21.99,-21.31] Y[-7.2,-4.78] Z[.10,1.90] both clear. These are native shell checks; final merged player/weapon behavior belongs to integration and independent QA.

Updated editable .blend and architecture FBX delivered on the user's Windows PC. The tunnel-only final render is available as 05_Tunnel_West.png (1600×900), retaining prior exterior views. Rebuild just the tunnel preview via `-- --tunnel-preview` instead of `-- --preview`.