# Birds: implementation and gate

1. Original anatomical meshes, feather detail, two species, articulated skeleton and HDRP atlas; independently sourced calls and synthesized feather/air foley with license manifest.
2. Isolated Wildlife runtime: pooled actors, profiles, perch surface validation, conservative collision sweeps, distinct flight cadence, perching/step/preen, proximity/noise response, positional audio and bounded distances.
3. Build and verify actual route in the shipping world, including both species, takeoff/landing, proximity, audio phase, no visible spawn/despawn and bounded cost. Commit only wildlife files and tiny integration hooks after verification; publish VEX only.
No modifications to existing cars, locomotion or scene assets. No merges.
