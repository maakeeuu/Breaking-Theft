# Saul Goodman office exterior period reconstruction

## Scope and evidence
The existing user-corrected playable office architecture, interior, 39 independent pane markers, entry orientation, roof identity, door rigs and F6 anchor are preserved. This pass replaces only the forecourt/environment props. The playable location is the existing abbreviated three-bay strip-mall slice, not a survey of the entire real shopping center. The image-derived object positions below are meter-scale approximations relative to that shell, not measured geographic coordinates.

| Evidence | Date/context | Confirmed features |
|---|---|---|
| [Production designer tour](https://www.gq.com/story/before-better-call-saul-take-a-guided-tour-through-goodmans-breaking-bad-law-offices) and [actual exterior still](https://media.gq.com/photos/558288fa1177d66d68d51df9/master/w_1600,c_limit/blogs-the-feed-exterior%2520day.jpg) | Show production; article 2015 | Modest obscured strip, Liberty inflatable, actual courthouse-law-office branding. |
| [S2E08 exterior screenshot](https://www.breakingbad-locations.com/wp-content/uploads/2014/09/E08-Better-Call-Saul.mkv_001394657.jpg) | 2009 episode | Asymmetrical foreground island, small round desert shrub, straw clumps, reddish curbs, rocks, vacant bay signage, May Hong sign, dark right shrub bed, worn sparse markings, long commercial facade. |
| [Raised parking screenshot PDF p15](https://www.egumeny.com/wp-content/uploads/2014/01/breaking-bad-tour2.pdf#page=15) | Episode reference compilation | Parallel worn bay paint, dark cracked asphalt network, modest low curb and lot edge. |
| [Location tour with show still](https://takemytrip.com/2015/11/brba-tour-better-call-sauls-office/) | Actual still and documentary context | Neighbor May Hong, railing, storefront signs and shared forecourt. |
| [Rear S4E01 Box Cutter screen](https://www.breakingbad-locations.com/wp-content/uploads/2014/09/E01-Box-Cutter.mkv_002425174.jpg) | 2011 episode | Granular unstriped rear utility/service area, dark horizontal conduit, white/pale utility panels, blue bin, dark refuse receptacle, low fence and railed raised platform. The truck is a narrative mobile prop, not static environment. |
| [2013 eyewitness](https://www.robohara.com/?p=6141), [2014 dated photo](https://www.flickr.com/photos/loop_oh/15820401087), [later aerial](https://globalfilmlocations.net/2017/10/26/better-call-saul-filming-locations/) | Later context only | Longer strip and service yard geometry; neighbor names/rail corroboration. Modern Hooligans signs, later ADA and lamp inventory not copied. |

## Local map
Coordinates are Blender local X across facade, Y positive rear, Z up. Unity local X/Z correspond to X/Y at world origin (420,0,344). Existing facade spans x=-18..18, front y=-5.50, back y=9.50.

| Object | X interval/position | Y interval/position | Implementation / evidence |
|---|---:|---:|---|
| Road connection | -20.9..20.9 | -18.90 | Existing street shoulder connection maintained, no broad asphalt overlap. |
| Front paved apron | -20.9..20.9 | -18.90..-5.50 | Single strip, worn yellow lines and branching crack patches, actual scale relative to parked cars. |
| Front walk/curb | -18..18 | -7.88..-5.50 | Separate slabs and subdued curb, red left return; ramp aligned at x=-5.63..-4.13 to active Saul entry. |
| Front island from S2E08 | -10.14..1.26 | -18.68..-16.72 | Unique irregular chamfer/notch polygon, red far edge, dry round shrub and gravel/rocks. |
| Vacant bay gravel pocket | -17.05..-11.05 | -8.91..-7.881 | Low asymmetric red return/rough gravel; actual scene shape approximation. |
| Restaurant shrub island | 12.15..15.82 | -9.55..-8.15 | Broad dark green spreading bush clusters, not duplicate mirrored planters. |
| Wheel stops | Eight separated positions | around -8.59 | Weathered real ground stops, no stop in office entry lane. |
| Neighbor signboards | -16.85, -12.31, -7.31, 12.15, 17.02 | -5.60 | Unique physical signboards; two vacant cream panels, FOR LEASE, May Hong Vietnamese Restaurant, 71 TATTOO. Text clean vector geometry based on visible labels, not copied raster. |
| Neighbor rail | x=-16.85..-10.37, -8.94..-6.42, 9.24..13.42, 14.92..17.82 | -6.93 | Separate steel spans leave entry walk clear. |
| Side service lanes | ±18..20.9 | -5.5..9.5 | Clear 2.9m strips. |
| Rear granular service apron | -20.9..20.9 | 9.5..18.5 | Expanded usable service strip, no modern striped parking. Existing wall utilities unchanged. |
| Blue wall receptacle | 7.13 | 10.15 | Unique grounded bin model, wheels/lid. |
| Dark refuse bin | 17.36 | 13.76 | Distinct grounded model at alley edge. |
| Low timber fence | 20.58 | 12.02..18.45 | Weathered horizontal support rails and vertical boards; rear-only, side lane clear. |
| Rear platform/stairs | -16.28..-13.29 | 9.5..10.65 | Concrete support, actual step sections and rails, not across existing neighboring door. |

No unsupported coin-op equipment, barrel, trucks, speculative modern facade signage or modern lot fixtures. Preserve user-approved left entrance even though earlier series views show a different orientation. Building shell's broader L-shaped wing is beyond this environment-only pass; no invented tenant structures.

## Acceptance and integration
Blender 5.3.1 native reimport: 35 visible groups, 83 exact 8-corner box proxies, 191,728 environment tris. All visible groups have UVs; all triangle areas nonzero and finite; 9 support and 9 obstacle-clearance rays pass. Building/interior/branding checksums preserved byte-for-byte. Final Environment.fbx SHA256 D5DE1677B8CB537A1C12DD990883E4ACDA4494E5F291A43FC682D3CAD09A12F6. The first native preview revealed text and shrub density undersized versus S2E08; both were revised and final geometry passed the same native test again. Existing F6 landing at (-4.88,-7.55), pedestrian approach from (-4.88,-14.5) via correctly aligned curb cut. Vehicle straight approach at local x=3.5 from road y=-24 through y=-18.9 apron to y=-11.5; median x max 1.26 and wheel stops around y=-8.59 avoid route. Rear walking path x19.4, y8..13.4 then safe lane at y14. Real Unity build/actual camera checks are delegated to integration.

The detailed authoring module is author_period_exterior.py, included from author_props.py and exported Environment.fbx only with SG_ENV_ONLY=1. Materials are appended to SaulMaterialCatalog.json; no changes to original material entries. Native audit lives in QA/audit_period_exterior.py; visual preview harness QA/preview_period_exterior.py.
