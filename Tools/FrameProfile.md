# Opt-in frame profile (Windows, 4.1)

The diagnostic is available only in a player launched with **both** `-abqTest -abqPerfProfile`. It does not enable profiling in Project Settings or attach the Editor Profiler. Normal gameplay does not allocate recorders or sample frames. Do not run while another game, build, benchmark or capture tool is using the GPU. Run one command at a time; stop if the owner begins playing.

Set the same display resolution, graphics driver, window mode and backend for both builds. Set the log path to a fresh absolute filename before each individual run:

```powershell
$log = Join-Path $PWD 'base-warmup.log'
& '.\Breaking Theft.exe' -abqTest -abqPerfProfile -force-d3d12 -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile $log
```

By default the diagnostics request the game's middle quality preset, DXR off. Pass `-abqPerfDxr` to explicitly request hardware ray tracing; an unsupported request fails, rather than silently switching modes. Keep these separate from D3D11/non-DXR and other machines. A DXR run is not an RX 580 result. Game `PreviewQuality` / `PreviewTrace` are session-only. The normal player is not instrumented unless the flags are present.

The route uses the normal walking loop, three static viewpoints (living room, patio threshold, exterior facing the house), a midday clock, and the same camera setup in each build. It saves PNGs *before* timing and gives the rendering pipeline 60 warm frames; it then samples 240 wall-clock intervals with no logging, screenshots or collection allocations in the sampling loop. It records GC generation-0 collection deltas and, **when available from the release player**, CPU total/main/render and GPU timing, draw calls, shader pass changes, submitted triangles and managed bytes per frame. `wall_ms` is frame pacing, not GPU time. CPU total includes waits. Draw/pass/triangle counters describe rendering submissions, not necessarily visible pixels, hardware draws or scene triangle totals.

An absent counter, missing samples, or zero GPU timings are not evidence of zero cost. Each metric records its actual sample count; the comparator prints *unavailable* if any run has fewer than 90% of expected samples. Zero is valid for a populated allocation counter. The project keeps `enableFrameTimingStats: 0` for shipping. Do not turn it on globally just to produce numbers: if the backend omits counters, report the limitation. See Unity’s [frame timing API](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/frametiming) and [profiler counter reference](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/profiler/counters-reference).

For an **A/B claim**, both builds must contain this identical diagnostic. Keep release/development flags, GPU, actual driver version (record separately: `graphicsVersion` is the graphics API string), input, window state and quality equal. Warm each build once; exclude warmups. Run at least three independent launches per build in alternating order. Use the same hardware/power state and close background GPU workloads. Compare independently encoded files, not multiple copies of a log:

```powershell
py -3 Tools/compare_frame_profile.py --base base1.log base2.log base3.log --candidate opt1.log opt2.log opt3.log
```

Result rows are medians across the launches’ summary statistics; the p95 row is not a pooled percentile. The tool rejects mismatched hardware/configuration, camera positions, run IDs and build groups. Review corresponding PNGs as well as mean/p95 values and spread across runs. For a baseline that predates this probe, compare **only** the existing standard `-abqTest` outputs with `Tools/compare_probe.py`; a candidate-only frame profile is diagnostic, not proof of speedup.

Functional release gates are separate: `-abqTest -abqPlayerHits` (actual input/hits, displacement, pickup and vehicle window), `-abqTest -abqCar -abqTopSpeed`, `-abqTest -abqCar -abqGarageImpact`, `-abqTest -abqProps` (separate patio panes), plus the standard `-abqTest` smoke. Review indoor and outdoor house-window captures for intended visibility of sky/room, preserved frames and transparent panes, not just non-black frames. Never equate a parsed fixture or a written plan with a pass in Unity.
