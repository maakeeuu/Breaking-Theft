# Rio · male civilian base

This is an editable male base for Breaking Theft. It is not a reskin of Walter or Jesse. The neutral body, apparel and hair were fitted to the project's existing 17-joint animation contract so character switching can reuse locomotion.

## Files
- `NPCMale.blend` (next to Export in the staging tree): packed source. Open in Blender 5.3.1; select **NPCMale_Rig**, Object Properties → Custom Properties. The default outfit and studio lighting are already set; F12 renders the active camera. The complete uncovered body is preserved as editable modules.
- `NPCMale.fbx`: 12 skinned modules; 3 covered skin patches may be disabled in the default outfit. Do **not** disable by combining/merging them permanently into clothing.
- `Materials.json`, `Textures/`: authoritative Unity HDRP binding; use only file paths referenced by the material catalog. Base color in sRGB; tangent-space normal imported as Normal Map (positive Y); mask in linear RGBA = metal / occlusion / detail / smoothness. Scalp and separate hair-fibre material: alpha cutoff **0.28**, two sided. Skin/cloth/fingernail details use distinct physical responses. NPM_Details atlas is opaque, not a cutout material.
- `LODs/NPCMale_LOD1.fbx`, `LODs/NPCMale_LOD2.fbx`: independently exported game levels of detail. LOD1 retains expression and silhouette channels; LOD2 retains body dimensions, jaw and cheek but intentionally discards tiny expression targets. These files are provided separately for the integrator's LODGroup, not extra simultaneously visible armatures.
- `Portrait.png` is a crop of the actual Blender portrait render; its presence does not indicate a Unity screenshot.
- `ExportStats.json` contains per-module/per-LOD triangle, weight and morph counts; `DetailPalette.json` documents the UV swatch lookup for repacking clothing trim. See `SOURCES.md` for component provenance.

## Reuse for the next NPC
1. Duplicate the native source, rename the identity, keep the WW_* skeleton names and parent hierarchy. Change neutral coloration/face/hair, not the shared story meshes.
2. On the armature set **NPC_Waist, NPC_Shoulders, NPC_Jaw, NPC_Cheek, NPC_Nose** within -1..1. **NPC_Grip, NPC_Blink, NPC_Smile** run 0..1. Drivers apply linked deltas on body, expression surfaces and matching clothing. The FBX contains regular neutral shape keys, not live Blender drivers. Default all zero. Extreme simultaneous controls are authoring limits; inspect the outfit again when creating a new identity.
3. For wardrobe, duplicate the separately rigged Henley, Denim or Footwear components; design and bind the replacement with the same four-weight palette. Use **CoveredByShirt, CoveredByPants, CoveredByFootwear** only when their original garment is hidden/replaced. Removing a garment without exposing its body patch causes an intentional gap. For short sleeves/shorts, make an outfit-specific polygon mask or re-split the packed body's existing faces. Apply identical weights/morph deltas on shared split vertices. Working on a duplicate, the seam loops can be welded to reconstruct the complete body.
4. Actual feet sit at ground Z = 0 in Blender; project import is metres, Unity Y-up / Z-forward. Blender front is -Y. Armature has 17 semantic bones: WW_Hips, Spine, Chest, Neck, Head; bilateral Thigh/Knee/Foot and Arm/Elbow/Hand (all WW_* with L/R). Fingers are authored in rest and have a shared grip morph; this is not a five-joint-per-finger or full facial-mocap skeleton.
5. The native studio is in **99 | Studio - not exported**. No colliders, lights, animation clips or cameras are in the runtime FBX. Animations/audio/controller/behavior belong to the existing game.

## Geometry and checks
- Exported mesh LOD0 **83,319 triangles inclusive of the three hidden body sections**, LOD1 **37,115**, LOD2 **12,212**. These are geometry counts, not frame-rate promises.
- Independent FBX inspection: normalized <=4 influences after all decimation; raw FBX blend channels at rest 23/22/18, all 0%; four body seams (212 shared vertices) matched weights and morph deltas within validation tolerances. Hero-sized detail is concentrated in close-up skin, gaze and short hair.
- Stride/deep-seat mesh-strain audit of default jeans and skin beneath: no edges both >2x longer and >5mm change in those tested poses on any LOD; not a claim that arbitrary extreme animation/other clothes can never clip.
- Blender studio renders and pose studies are authored-model renders, not gameplay footage. Windows player testing of actual F5 and story character compatibility is a separate integration gate.


## Pose assets for fitting (Blender)
Select NPCMale_Rig in Pose Mode. In the Asset Browser choose **Current File / Actions** and use one of the four stored single-frame pose assets: **01 Neutral bind**, **02 Tailor A-pose**, **03 Walking step**, **04 Driving fit**. Default file opens in neutral with no active animation. The A-pose was re-opened and evaluated; wrist separation increased from 0.509m to 1.046m. To clear a preview, clear the assigned pose Action in the Action Editor, apply Neutral bind and reset NPC_Blink/NPC_Smile/NPC_Grip to 0 as necessary. Do not overwrite the common story-character animation asset.

**NPC-friendly handoff:** see the embedded Russian text block «НАЧАТЬ ЗДЕСЬ — одежда и пропорции» in the Blender Text Editor. The fallback low geometry reaches 98.8%+ geometric silhouette IoU against LOD0 on three orthographic views; this measures outfit silhouette only, not shading or gameplay FPS.
