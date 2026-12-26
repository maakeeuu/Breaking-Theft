# NPC appearance preview

F5 opens a four-card developer character menu. Use 1–4, left/right, Enter, or click a card. F5 or Escape closes the menu. Escape outside the menu while previewing an NPC returns the underlying story hero to their previous exact session checkpoint and orbit.

Walter/Jesse use the existing story ownership and session system. Their regular Left Alt cinematic remains unchanged. The two generic NPCs are a **separate visual sandbox**: each uses its own authored rig and actual collision/movement, quiet walk, jumping, camera and blink morphs. Story phone, vehicles, weapon, inventory, wallet, map progression, health and clock actions are not enabled during preview. No third or fourth story account, home, checkpoint or save slot is created.

## Authoring handoff

The two final packets must contain the rigged LOD0 FBX, unique scoped material catalog, referenced PNG base/normal/mask maps, an editable Blender project and independent raw FBX morph-default audit for the exact FBX SHA-256. A real rendered portrait is optional. Separate LODs are kept as source files, not simultaneously loaded into the playable character.

Run `Tools/stage_npc_appearances.py --help` for the scoped staging interface. The final stage rejects stale or non-neutral morph audits and incomplete packets. Technical-single staging writes only isolated preflight assets outside Resources; never publish them.

Unity Editor batch method `NpcAppearanceBake.BakeAll` checks the actual imported semantic rig, unit scales, bind matrices, normalized weights, neutral baked bounds, visible garment coverage, heel/toe contact and HDRP materials. It writes the two new Resources character prefabs and their own material directories; it does not rebuild the residence or alter existing shared materials.

Existing hero motion is never rebound to the NPC bones. Underlying owner posture and controller dimensions are restored upon leaving. Prefab-covered skin modules remain available to a later garment system but are disabled under their default apparel.

## Verification

Run the offline `Tools/test_*.py` suite and the standalone GPU test with `-abqTest -abqNpcAppearances`; use the existing QA runner to record the real F5 entry path, day/night and quality/upscaler cases, four viewpoints, movement and jump deformation, shoe grounding, blink close/open, controller/camera restoration, owner/clock isolation, and story integration regressions. Use the existing cinematic and vehicle probes to guard Walter/Jesse.

A Blender render, editor-only bake, or menu-only player is not a verified final player. Keep all work uncommitted until the project owner explicitly approves integration.
