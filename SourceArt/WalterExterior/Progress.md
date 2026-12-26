# Walter White — exterior progress

## Audit and evidence

- Compared baseline House-Front.png, House-Pool.png, actual archived source recipes and
  screen evidence listed in References.md. Kept confirmed pool and occupied-house
  composition. Explicitly rejected modern tourist/late-season fence.
- Corrected confirmed front gravel/hedge/mailbox/wall hose/tree and rear timber/gravel/
  under-window shrub details. New art is Walter-specific. No reused garden furniture
  from other landmark models.
- Legacy archive removal was proven via exact 10µm triangle signatures on the old
  Blender recipes. Independent QA reconfirmed all 373 records, 360 full packets truly
  byte-identical; 13 allowed partial exterior changes contained only exact removed
  triangles; retained vertex positions, normals, UVs and orientations unchanged.
- Authored unique native Blender mesh plus original PBR maps. Verified actual FBX
  native import, 149 meshes, 11 box proxies, 4 anchors, zero invalid geometry/missing
  UVs, no driveway/F6 obstruction. Closed rigid shell/hose/sleeper checks pass.
- Initial native comparison preview exposed a too-sparse front tree and dark narrow
  garage column. Root authorized only those two foliage mesh densifications; preserved
  old trunk, position, collider, all other meshes and archive. Final FBX SHA
  74C42407110D9059644F7125A21419575F0C798F583419572C2487D91D871505.
- Existing pool, architecture and city mechanisms were not rebuilt; source art
  production frozen, Unity/full game route tests owned by integration/QA.
- Native proof: six visually reviewed contextual Blender renders in Previews (front street,
  entry, mailbox, pool, rear shrubs, raised weathered retaining bed). Final front foliage
  improved visually, exact nine changed mesh groups only; 144 other objects native-identical.
- Added SitePlan.svg, coordinate-based plan of retained house/roads/pool and confirmed new objects.
