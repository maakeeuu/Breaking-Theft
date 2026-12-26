# Native wildlife QA
RX 580, Direct3D 11, 1280x720, isolated Unity player builds.

* B07 actual world: 43 PASS, 0 FAIL. 118 initial verified/generated perch sites, 128 after district transition, pool 12, 10 active cap; both species spawn. Crow flight 32.9214 m, pigeon 30.09748 m, max per-sample translations 0.2356 m and 0.3299 m, both actual landings; 71 dispatched wing events, five landings, four calls over the route. Flight and resting screenshots captured with actual HDRP game camera.
* B07 measured manager CPU (not total game/GPU frame time): 3390 samples, mean 0.0492 ms, peak 3.6383 ms. No claim of whole-game FPS parity. B06 prior mean 0.0690 ms. Final LOD0 crow/pigeon 22,196/22,516 triangles, LOD1 4,184/4,304.
* B08 isolated actual proximity scenario: 6 PASS, 0 FAIL. The staged crow is supported by actual scene geometry and normal update/flight logic. Walter walked 3.519 m and the ground crow took off; real keys collected, Mesa entered and started; vehicle disturbed second roadside crow at measured speed 4.421 m/s and position (7.33,-0.10,-23.89). Both captures verified. B08 additionally limits concurrent audio source playback and reuses up to 128 unaffiliated transient perch slots.
* Offline persisted asset contract: 5 checks, valid bone weights/UVs/finite positions and normals; 32 clean mono PCM clips with fade endpoints and peak headroom. Head normals confirmed outward on both species after correcting initial inverted ellipsoid faces.
* Visual scope: original game-distance stylized birds with articulated feather geometry, not photogrammetric scans or a claim of GTA V assets/visual parity. Current map lacks fully integrated live weather; stormIntensity is a future-weather hook.
* Native game screenshots: QA/Birds/B07-Evidence and B08-Proximity in dedicated VEX QA storage.

