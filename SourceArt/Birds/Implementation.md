# ABQ Wildlife
A standalone ambient-fauna layer for the authored Albuquerque world. The model assets are original game-distance meshes, not photogrammetric animal scans; see the native screenshots and attribution file.

## Integration
`BirdManager` installs after scene load and owns a fixed pool of twelve birds (default ten active during daytime; fewer at night). Existing actor movement, vehicles, doors, collisions and authored scene assets are left unchanged. Only two existing code files have single-line hooks: the QA route and the loud-sound notification.

New districts: add a `BirdHabitat` to an exterior parcel and set sample spacing/species, and/or create `BirdPerch` markers at the actual feet contact. Existing landmark perches are sampled against collider surfaces; the dated Course utility lines use the exact source curve in aztek.py. New ambient templates share `AmericanCrow.asset` and `RockPigeon.asset` configuration. New large streamed districts should register their perches as their geometry loads; dynamic surface surveys maintain a reusable cache of up to 128 transient points, evicting unused distant points without disturbing authored perches. The existing city does not presently supply a dynamic weather service; `stormIntensity` in the manager is a hook for future weather integration.

Bird pose system: body/neck/head/bill/tail, articulated thigh and ankle, shoulder/elbow/wrist on each side, and folded-wing corrective mesh shapes. Two mesh LODs, spatial audio sources and bounded activation. Natural calls are separate from synthesized original flap foley. The 32 WAVs contain four variations of each species' call, flight, launch and landing, with no paid generation. Pigeon-derived sound assets remain CC BY-SA 4.0; see Attribution.md (copy of attribution is included alongside the delivered executable).

## QA
`Tools/test_birds.py` validates saved mesh streams (finite positions/normals, bounds, UVs and bone weights), required module and sound asset inventory, and each PCM file's format, edge fades and peak headroom.
Run native isolated QA with `-abqTest -abqBirds -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -abqOutput <empty dir>`. The route captures actual world actors, reports source dispatch counts, independent launch/landing state, continuous trajectories, district population and CPU update timing. `-abqNoBirds` disables the ambient service for diagnostics.


