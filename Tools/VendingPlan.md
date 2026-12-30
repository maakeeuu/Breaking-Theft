# Single functional Sol Mesa vending machine

- VEX only, baseline 7c01afe. Reuse the right storefront cabinet at first station near Walter, centre local x=10.854, z=6.745; all seven other cabinets remain decorative.
- Retrofit real lower recessed delivery tray, payment slot and button on original model without duplicated cabinet. Original rounded aluminum soda can with colored label and tab; one available product, bounded physical discarded can pool.
- Existing cash Ledger (whole dollars), E pay $1, insertion at contact, machine delivers to tray, E pickup, E drink, G discard. No purchases in menus/occupied car or during other prop interactions; no second inventory/wallet; no new health/energy buff. Item stays on tray if interrupted after payment and before pickup. Holding permits normal walking; disallow new conflicting hand interactions until discard. Preserve existing other mechanics.
- Existing character IK for payment, pickup and grip; hand follows actual can rather than floating. Use a short drinking tilt then lower, open tab; discarded can rolls with rigidbody, not a blocking tripping hazard. Existing local legal latch sound only; new sounds can be replaced later by Astra.
- Pure lifecycle regression, opt-in player probe with both heroes and real E/G path, check cash debit once, no duplicate dispensing, no interaction at other cabinet, visual contact/prop state and real drop. Build via isolated Production.BuildQA then ordinary standard Windows and release smoke. Commit/push VEX only, keep three archived builds.
## QA02 acceptance

Pure lifecycle regression passed; 28 existing targeted Python regressions passed. First candidate exposed inverted price and insufficient carry-walk distance; corrected sign, framing and real clear-sidewalk walk. QA02 standalone actual player 48 PASS / 0 FAIL, exit 0. Both heroes walked while holding the issued can (0.880 and 0.876 m, grounded, zero vertical spikes), lip and palm contact within measured precision, one cash debit and physical discarded can per cycle. Four actual HDRP frames include correctly oriented price and tray. No other cabinet activated.

## Revision: complete automatic interaction at all existing cabinets

Approved: existing cabinets only (8 Sol Mesa + 1 A1A lobby), one E starts cash insertion, delivery, pickup, open tab, drink and release. Keep a per-machine paid-order state, only one actor interaction active at a time; a paid uncollected product remains on its own tray after interruption. Check real capsule stance at all locations, native arm/can contact and automatic throw for both actors, no repeated charge, real build and push VEX only.

QA03 accepted: 137 PASS / 0 FAIL; 11 complete one-key cycles at nine original cabinets, plus both actors at the near station and A1A. No action vertical spike >3.2mm, full-sip target residual <=2.9mm, grip residual <=1.0mm. QA02 exposed missed pickup at fourth cabinet; fix contact-gates lift and smoothly adapts crouch. Corrected mouth alignment against real screenshot. 12 native HDRP frames. Existing 28 targeted regressions and lifecycle contract passed.
