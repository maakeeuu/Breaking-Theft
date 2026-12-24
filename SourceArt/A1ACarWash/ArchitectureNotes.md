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
- Tunnel clear opening y=[.9,5.7] width 4.8m; slab top -.04 so analytical vehicle road-height behavior preserved. Portal lower lintel at Z3.38 (3.42m clear vertical height); raised sectional door lower edge above opening. Tunnel remains tall to roof rather than artificial low dark ceiling. Lobby floor top .055, public doorway X=-21.65 Y=-6.05, width1.30 and a separate real static leaf propped open. No new car-wash, door interaction, or glass-breaking game mechanics added.
- Markers: A1A_FrontMarker=(-24.5,0,.1), A1A_RightMarker=(4,0,.1), A1A_DepthMarker=(0,4,.1), A1A_UpMarker=(0,0,3), A1A_TunnelWest/East=(±24.5,3.3,-.04), A1A_LobbyEntry=(-21.65,-6.05,.055). All verified after native reimport. Actual light mount markers LIGHT_A1A_LOBBY_01..03 at x -22,-18,-14, y=-3,z=3.22 and LIGHT_A1A_TUNNEL_01..08 at x -21,-15,-9,-3,3,9,15,21, y=3.3,z=4.18.

## Visual iteration and native checks
First prototype: 60,920 render triangles, 401 proxy boxes; four plates compared against the photographed form. QA recognized forms, noted tiny black curved frame joins and patch-like preview shingle; corrected using an explicit continuous mitered ring, reduced layered eave rows and enabled actual PBR tiles instead of procedural roof swatches. Optimized unnecessary static physical pane-by-pane boxes to per-solid-bay proxies; retained independent exact public opening and portal collisions. Reinforced slanted supports with actual rotated box geometries. Corrected 64 degenerate micro bevel polygons on service cabinet via 2mm chamfer.

Final native Blender FBX reimport (not just exporter report): 86 visual mesh assemblies, 45,056 triangles; 129 hidden-render COL_ boxes, each with **8 distinct corners**. No degenerate face area <=1e-10 m², no nonfinite coordinates and no missing UVs. No axis-aligned box overlaps with continuous clear vehicle region X[-26,26], Y[.901,5.699], Z[-.02,3.23]; no blocker within the tested central public doorway approach X[-21.99,-21.31], Y[-7.2,-4.78], Z[.10,1.90]. This isolates shell collision, not final assembled props or in-game player/vehicle behavior; those require Unity probes and final QA.

The upper glass and lower panes are actual visible meshes/frost glazing, not alpha-only holes. Their static collision is divided by bay, since gameplay destruction is out of this scope; no broad box fills either tunnel portal or the customer doorway. Trim microdetails are named Detail_* for distance culling, roof silhouettes/core never use detail groups.

Source/exports confined to A1ACarWash. No branch fetch/merge performed, no edits to Saul or other landmarks, no Unity launched by architecture author. VEX local baseline 516eccf per user override. 
