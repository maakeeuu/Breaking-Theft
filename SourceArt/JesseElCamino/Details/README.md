# Jesse El Camino — interior and rolling assemblies

Original Blender mesh and PBR textures for the 1981 Chevrolet El Camino TV picture-car reconstruction. This component package is designed to be assembled with the separate body asset, not used as a standalone complete car.

## Visual evidence
The primary visual reference is the archived listing for the claimed **Breaking Bad TV picture car**, VIN `1GCCW80J2BD481142`: https://smclassiccars.com/chevrolet/41208-breaking-bad-1981-chevrolet-el-camino.html (parallel archive https://classiccardb.com/chevrolet/38048-breaking-bad-1981-chevrolet-el-camino.html). Gallery #4–6 show the three-spoke red/black steering wheel, black six-dial analog rectangular cluster, aftermarket silver tachometer with yellow cylindrical shift light, climate/radio controls, red console and silver T-bar; #8 shows red high-back sport buckets with a through-opening and side bolsters; #9 shows black five-spoke Z/28 wheels with polished narrow edges and rim lip. Seller provenance is not independently authenticated; these photos align with the user's screen references. No photos, extracted game meshes, stock textures, or generator images are embedded in the model. The less-visible underside, belt mechanisms, pedal/door/crank detail and exact seam geometry are authored reconstructions, not claimed unseen screen detail.

## Files
- `ElCaminoDetails.blend`: editable, packed original texture maps.
- `ElCaminoDetails.fbx`: single-material renderers and named articulation anchors.
- `Materials.json`: version 1 HDRP material mapping. PBR texture filenames are relative to this directory; Base maps are sRGB, Normal and Mask are linear data. Mask R metallic, G ambient occlusion, B detail mask, A smoothness. Textured Base maps are already colored, so white material tint is intentional.
- `Textures/`: original deterministic authored maps, physically plausible material response.
- `make_textures.py` / `build_details.py` / `export_unity_details.py`: reproducible creation scripts.
- `verify_roundtrip.py` / `Validation.json` / `roundtrip.log`: Blender FBX roundtrip and geometry proof.
- `Previews/`: Blender detail-only renders, preview-only X reflection for the intended Unity handedness. These are **not Unity gameplay screenshots**.

## Assembly
Blender semantic coordinates: meters, X+ right, -Y front, Z up; origin ground midpoint of axles. Unity logical mapping must be verified to be (Xb,Zb,-Yb) with correct facing and normals. Measured Unity import reverses longitudinal Z for the canonical source, so **only the FBX export packet** is reflected along Blender Y using proper transform conjugation, reversed mesh winding and explicitly reflected corner normals. Its Blender roundtrip therefore uses +Y front; the canonical .blend and Validation.json anchor coordinates remain -Y front. FBX -Z Forward, Y Up, unit scale; staging/Unity should see logical (Xb,Zb,-Yb) relative to canonical source. Preserve world pose when reparenting:
- `JEC_DriverDoorTrim` → `JEC_DriverDoor`
- `JEC_PassengerDoorTrim` → `JEC_PassengerDoor`
- `JEC_Wheel_FL/FR/RL/RR`: center pivots, spin around local X. Each contains tire, rim, machined lip/edge and brake disc meshes. Tire is one closed material mesh with original tread/sidewall texture. 0.670 m outside diameter, 0.215/0.235 m width, 2.974 m wheelbase, ground contact Z=0.
- `JEC_SteeringWheel`: pivot (-.392,-.338,.883), normal world Blender (0,-.9426415,-.3338069); grip anchors parented.
- `JEC_SpeedNeedle` and `JEC_TachNeedle`: rest needle graphic at zero, increasing value rotates -260° / -260° about local +Z normal, range 0–85 MPH and 0–10,000 RPM. Verify imported axis and sign.
- `JEC_IgnitionKey`: an independent visible mesh group under `JEC_Ignition`; runtime should hide it until inserted.
- Driver seat, eye, grips, pedals, threshold, door pull and ignition coordinates in Validation.json. No Unity gameplay script or user settings changed by this artist.

No claim of engine runtime acceptance is made until the assembler completes Unity import and verifies the composite player.


## Assembled cabin closure revision
The original details-only cockpit preview omitted the shell; full-body inspection also found real gaps at the front kick panels, sill carpet, rear parcel/header and roof trim. Revised geometry includes contoured roof headlining and header pads, stowed visor mounting, A/rear sail inner trim, shaped front kick panels/toe board, rear bulkhead/parcel shelf, carpet rocker returns, and door belt/jamb returns. It preserves the approved GT steering, analog gauges and TV-referenced seat apertures. These unseen trim surfaces are plausible authored reconstruction, not claims of exact unseen series detail. Final Validation.json records exact source packet SHA-256 and 8 nearest-surface checks performed on the actual assembled canonical meshes, plus a 15-ray rear header scan. Final FBX includes the measured Unity handedness correction and the needle winding fix. No new external textures or source captures were used.
