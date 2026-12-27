# Los Pollos Hermanos: public dining room / cashier

## What the sources establish

This is an original, editable 3D reconstruction of the **show-era restaurant**, not a photograph pasted onto a replacement shop. The external envelope is shared with the exterior artist. No programme imagery, net-downloaded PBR maps, or audio are shipped in this module.

| Evidence | What informed the model | Limit |
|---|---|---|
| [Gus / Walter still, page 3 below the same-location comparison](https://www.egumeny.com/wp-content/uploads/2014/01/breaking-bad-tour2.pdf#page=3) | Warm honey table and cut-edge thickness, curved open Windsor hoop and spindle chair backs, salt/pepper/cup, blue partition and thin red cap, pendant/fluorescent/fan mixture. | Single camera, no surveyed dimensions. |
| [Overhead restaurant frame](https://miro.medium.com/v2/resize:fit:1400/1*vkohPnxVQf8NavXa_Df54w.png) | Paired front tables; angular low privacy screens; darker blue diamond inserts at a wider interval than the pale ceramic floor tiles; loose timber dining chairs, high chair, vending cabinet. | Lens/perspective not a floor survey or furniture count. |
| [Mandala booth still, Walter and Jesse](https://m.media-amazon.com/images/M/MV5BMTc5OTMxMjIzN15BMl5BanBnXkFtZTcwOTc1NDY1Mg%40%40._V1_.jpg) | Red/blue/red padded back rolls, blue seat surfaces, curved veneer end plates, cream base/legs. | Same asset family is reused in both directions, with real sitting and facing markers. |
| [Walter at the counter](https://i.insider.com/5543dd09ecad04e544c74837?format=jpeg&width=1200) | Two legacy beige tills and customer-facing displays, framed menu array, pass opening, diamond backsplash band, serving tray/cup and counter display. | Counter length, queue spacing, till controls, small-print text inferred. |
| [Production / promotional counter view](https://statics.forbesargentina.com/2023/09/65174340bf07e.jpg) | Contrast, trim, section divisions and readable category/item labels used for original typesetting. | Secondary corroboration, not represented as a time-coded episode frame. Prices and unverified tiny copy deliberately omitted. |
| [2013 Twisters interior on Isleta](https://upload.wikimedia.org/wikipedia/commons/1/14/Inside_Twisters%2C_Isleta_Blvd%2C_South_Valley_NM.jpg) | Period physical construction: shaped timber ends, tubular cream bench/table bases, red inner window treatment, pale upper wall, timber grain. | Real restaurant; current menu, advertisers, souvenir displays and contemporary changes are not substituted for the fictional set. |

**Confidence.** The fixture, material and furniture *families* above are evidenced. Individual table spacing and IDs, queue lane, staff door hinge, cashier/back-of-house division, flush floor datum, and exact fixture distribution are architectural estimates fitted to the physical envelope and gameplay. A positively identified period public restroom layout was not available. No invented labelled restroom, fake inaccessible restroom door, NPC or unseen episode signage is presented as fact. The rear office and commercial kitchen are separate assets.

## Layout and use

- Authored in metric coordinates; source Blender +X is Unity local +X, Blender +Y is Unity local +Z, Blender +Z is up. See LP_ORIGIN_DIN / LP_RIGHT_DIN / LP_IN_DIN.
- FFL 0.115 m; dining ceiling 2.935 m. The existing external slab supplies the sole continuous walk collider. The visual ceramic floor and rubber entrance mats do not add a competing walk surface.
- Public entrances are recessed into both front sides. The production walk enters on the right, reverses around the return, crosses the dining aisle, visits the counter and approaches the right-hand staff door. QA_WALK_11..18 cover these sections; QA_CAM / QA_LOOK pairs include upper dining view, booth, counter and menu.
- Staff divider Y=9.35 m. Door X=4.50..5.65, pass X=−4.30..−1.30 and vertical opening 1.09..1.94. One moving door has a local hinge, endpoint and child collider; no static collider spans either opening.
- Ten individual Windsor chairs and ten bench positions each have one SEAT, FACE, and COL_SEAT target. Benches are modeled at dining scale; a bench does not claim multiple simultaneous seats. Passage/furniture/counter obstacles are simple boxes. Full movement, sit/stand, projectile, door and camera behavior are verified by the shared Unity integration, not by the Blender sweep alone.
- Explicit original details include material-separated seat bolsters, wood edge profiles, curved hoop/spindles, joined tables, salt/pepper glass/fluted caps, hanging metal shades, dark ceiling-fan blades, basic cashier keys/displays, warmer rack, soda dispenser nozzles, paper cup and tray, prismatic ceiling lamps, return grilles, wall plates and entry medallion. Public desk area remains a food-service counter and not a contemporary bar.
- Thirty tiled PBR maps comprise ten original procedural surface families with color / tangent normal / Unity metallic-occlusion-smoothness mask. The 7-panel menu atlas is original vector-like typesetting; the small printed cup/mural badge is a separate original exterior-team illustration. No photos are mapped to geometry.

## Source and verification

1. Run `menu_art.ps1` with Windows PowerShell, and `surfaces.py` with Blender's bundled Python (NumPy). This generates only the original local art under `Albuquerque/Assets/Art/LosPollos/Textures/LPD_*`. An exterior-supplied `LP_EXT_Badge.png` must already exist.
2. Run `blender -b --factory-startup -t 2 --python-exit-code 17 -P build_interior.py`. Optional `-- --preview` renders four source-only cameras. `CustomerDining.blend` remains separated by furniture bay / architectural purpose and has its original textures packed. Production export: `Interior.fbx`, `Interior.materials.json`.
3. Run `blender -b --factory-startup -t 2 --python-exit-code 17 -P verify_interior.py -- --composite`. Opens the final FBX again, builds a coordinate system from real imported anchors, validates every original integration marker, verifies genuine convex box corner bounds, leaf parenting, mesh area and UV validity, checks all named material images, measures walk clearances through the actual proxy shapes every ~1.5 cm, and generates independent mixed-model control renders **only under the source preview folder**. No Unity or moving game session is launched.
4. `NativeAudit.json` is authoring-side inventory; `RoundTripAudit.json` is a separate reimported-FBX audit with hashes and minimum segment clearances. Distinguish Blender control renders from the real HDRP player frames and playtest issued separately by the integration / QA owner.


