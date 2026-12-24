# Mesa: tire and front impact checks

The intact car uses its existing meshes, controls, handling and rear exhaust. Only the rubber/tread that the reticle and barrel actually reach can leak. The renderer follows the same live triangle query after deflation, including door/solid occlusion. A pierced tire takes 3.2 seconds to deflate even when parked; its metal wheel stays round. Low-profile deformation, rolling drag, reduced corner grip and a small directional pull/vibration are bounded. The car remains controllable, including with four flats.

A frontal hit must exceed 13.5 m/s normal closing speed and leave the car at or below 78% condition before it produces lasting, low alignment pull and a temporary wisp of light steam from the affected front hood seam. Ordinary taps, side swipes, rear contacts and tire hits do not trigger either. The rear exhaust and road dust remain independent. Progress freezes while paused. No new UI, repair/garage, fire or sound synthesis; there is no suitable hiss recording in the project.

Verify in a **fresh process for each switch**:
* `-abqTest -abqTires`: real shoulder-aim and trigger against a front rim (must not puncture) then each of the four individual tire sidewalls. Checks only the addressed tire loses pressure, partial and final deformation, the parked car’s body/glass unaffected.
* `-abqTest -abqCar -abqBreakaway`: actual small parking and substantial rear-garage impacts; neither may trigger alignment damage or hood steam.
* `-abqTest -abqCar -abqCrashEjection`: the existing severe frontal obstacle scenario must still eject the seated driver, and now also verifies the subtle alignment fault and short hood leak. In play, compare steering and look for the small wisp over the hood; neither should dominate driving or visibility.
* Check clean and damaged controls with both drivers on the same road. No new key bindings. Reload is the existing scene reset; no new repair system.

`python -B -m unittest discover -s Tools -p 'test_*.py' -v` checks the real shipped wheel/metal geometry, pressure and frame-rate bounds, front-only trigger conditions, mild handling effects and existing regressions. Offline math cannot confirm rendered appearance or controller feel.
