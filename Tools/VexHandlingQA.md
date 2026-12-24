# Mesa road handling (VEX)

Only moving-car steering was tuned. Playtest feedback after the first tuning pass was that a normal corner still felt too wide, especially at 60–90 km/h. This second pass prioritizes more enjoyable direct GTA V-like road handling while preserving the player's control and a smooth weight transfer.

Road steering assist is zero up to 8 m/s (28.8 km/h), reaches its full value around 15.2 m/s (55 km/h), and remains disabled for handbrake and unattended coasting. Keyboard engagement, countersteering and recentring are more responsive, with full-lock lateral authority increased substantially (17.6 m/s² at highway speed; a deliberately game-like rather than literal real-life grip limit). The car still follows its bicycle path and bounded, damped yaw through normal physics substeps. No direct heading snap, new drift mode, acceleration boost or artificial cruise target. Short taps remain gradual.

The established suspension, steering/damage offsets, braking, traction loss from flats, propulsion, gear changes and collision response are untouched. No changes to player motion, ejection, camera, house, glass, audio samples, meshes or UI.

Run a fresh Windows player with `-abqTest -abqCar -abqHandling`. After the normal table-key pickup, boarding, start and driveway turn, the car stages on open desert. It drives a low-speed parking turn, then two real approximate quarters:
* 60 km/h approach, normal right input with accelerator released but no braking: broad right turn and gradual release.
* 90 km/h approach, normal left input with W held: wider continuous turn and return to a stable straight heading.

Check `ABQ HANDLING` lines for measured radius, time, yaw rate, speed and settled heading. Timing/radius are permissive envelopes, not exact scripted targets. Analytic constant-speed model gives 60 km/h steady radius about 16 m and 90 km/h about 36 m; actual coasting/acceleration in-game changes those radii. A coasting model suggests ~1.5 s to turn most of the quarter at 60, and a powered model ~2.4 s at 90, followed by smooth release. These numbers are references, not verified live results.

Only the handling test suite was rerun for this feedback pass, as requested: `python -B -m unittest discover -s Tools -p 'test_vex_handling.py' -v` 7/7 passed, covering response, full quarter turns, recentering, speed-scaled bounds and unchanged low-speed/handbrake/coast formulas. Windows probe and feel require the build operator's live verification.
