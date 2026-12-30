# Contextual Traversal Implementation Plan
> For agentic workers: use task-specific verification before integration.
**Goal:** Contextual Space-to-traversal for the authored Walter and Jesse rigs, low steps to prolonged climbs.
**Architecture:** one Walk-owned state; pure one-shot survey; verified and continuously swept CharacterController path; phase-aware skeletal solver and actual contact sound. Preserve standard gait, jumps, window vault, story, NPC sandbox, camera and user settings.
**Spec:** QA/Parkour-TZ-20261227.txt (67,499 bytes, 42 sections); user brief library file.
**Constraints:** VEX only (baseline a0f5766; local checkpoint/parkour-20261227). No merges, no graphics/FSR/DLSS changes, no copyrighted GTA asset extraction, no unrequested city geometry changes, no LocalPlayer or ordinary save modification while QA, no user local files staged.
**Interfaces:** TraversalSurvey.TryFind(feet,desired,facing,speed,body,maxReach,mask,out candidate,out reason), TraversalCandidate geometry fields; WalterMotion.AdaptiveTraversalPose(kind,p,start,end,lip,forward,leftPalm,rightPalm,hasLeft,hasRight,footSupport,hasFootSupport,mount,leadLeft,dt,depth,entrySpeed). Walk owns state/collision/path. TraversalAudio.Contact(cue,surface,pos,intensity). Probe.TraversalOnly() via -abqTraversal.
**Review focus:** invalid grab/edge and far landing, obstruction entering route after start, step vs normal jump, active sibling interactions (story/window/vehicle/ragdoll), abort/recovery, F7 visual diagnostics, 30/60/high FPS, both heroes.
1. Geometry worker: multi-height primary cast, top/far-depth sampling, both hands and landing, reach/material/ceiling; independent tests.
2. Motion worker: original distinct low/mid/high sequence, fixed-length limbs, IK contact gating, spine/weight, per-hero/gait tuning; exact skin contact evidence. Reference worker: original editable Blender keyframe study and source-backed comparisons.
3. Root: Path phase profiles, preflight and incremental collider sweeps, scoped stepOffset restoration, one input edge + gather opportunity, active state prioritization, camera/held input, abort/land, no combat/game changes. Point/phase debug via F7.
4. Audio worker: existing lawful SFX + bounded distinct contact samples; only contact-phase event, actual collider.
5. QA worker: isolated additive course and actual city, both heroes, rejection/interrupts/regular movement, frame-rate variants, real recorded native camera frames. Root builds QA, tests, visually inspects and tunes; no final claim before proof.
6. Versioned ordinary Windows build after fixed candidate, verify actual binary/output and preserve 3 recent builds when explicitly allowed. Push only VEX. Progress/Handoff and evidence/limits before path delivery.
