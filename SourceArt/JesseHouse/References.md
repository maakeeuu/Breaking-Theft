# Jesse Pinkman House — source and layout contract

Research checkpoint: 24 December 2026. Project VEX only. This is the aunt's house
that Jesse purchases in S3, not his and Jane's rental duplex. Architectural
reference footage and public property photographs are used to reconstruct original
geometry and author materials; they are not shipped as textures or copied models.

## Source hierarchy and confidence

- **Primary game design reference, supplied by VEX**: two 850×600 real-property diagrams
  (markup(1).png main floor+garage, markup(2).png upper floor+basement) and eight photos
  (image(20261224-191427), 191429, 191430, 191432, 191434, 191435, 191437, 191438).
  Listed areas: main 1,904 ft² (176.9 m²); upper 1,635–1,636 ft² (151.9–152.0 m²);
  heated total 3,539 ft² (328.8 m²); uncounted basement 461 ft² (42.8 m²); detached
  garage 472 ft² (43.9 m²). The photographs show specific architectural features
  rather than exact surveyed sections. The two interior photos of the furnished
  living room and the reverse landing view are **listing/staging**, not Jesse's
  personal furnishings.
- **Period identity:** [TheWrap 2015](https://www.thewrap.com/breaking-bad-house-belonging-to-jesse-pinkman-can-be-yours-for-1-6-million/)
  identifies the purchase in S3 E2, *Caballo Sin Nombre*. [LAist, 2015](https://laist.com/news/entertainment/jesse-breaking-bad-house)
  likewise distinguishes the original interior from the soundstage used for parties.
  Use the post-purchase S3 state as the base, before the chaotic S4 parties. Later
  clutter/party damage could be a separate story layer, not a baked architectural change.
- **Architectural cross-check:** [LA Times listing article, 2015](https://www.latimes.com/business/realestate/hot-property/la-fi-hotprop-jesse-pinkman-house-20150807-story.html)
  establishes a 1940 Leon Watson Spanish Colonial Revival residence, four bedrooms,
  corner site, arched openings, wood floor, fireplace and step-down vaulted living
  room. This resolves the most important difference from a conventional two-storey box.
  [Public 2015 listing photo gallery](https://abc13.com/PhotoGallery/895577/)
  provides alternative interior and exterior photographs; [public architectural
  listing](https://www.realtor.com/realestateandhomes-detail/322-16th-St-SW_Albuquerque_NM_87104_M24483-99342)
  also confirms four bedrooms, 2.5 baths, tile/wood floor, garage and basement.
  Area estimates vary with listing era; prioritise the supplied floor-plan annotations.
- **Screen production reference:** [Jesse's House: Inside Breaking Bad, AMC](https://www.youtube.com/watch?v=yDDTevIugbc)
  (cinematographer Michael Slovis discussing reconstructed Jesse-house set, intimacy
  and lighting); [S4E2 Thirty-Eight Snub party scene](https://www.youtube.com/watch?v=IntDfi9YoVU)
  and [episode still](https://www.imdb.com/title/tt1683089/mediaviewer/rm94128640/)
  distinguish the dark sofas with red accents, crowding and low-lit centre table from
  bright real-estate staging; use as spatial/furnishing evidence only, not a
  requirement to recreate the party. [S3 E6 shooting script](https://assets.scriptslug.com/live/pdf/scripts/breaking-bad-306-sunset-2010.pdf)
  and [S3 E7](https://assets.scriptslug.com/live/pdf/scripts/breaking-bad-307-one-minute-2010.pdf)
  corroborate the living-room set in the intended period. They do not prove exact wall
  measurements. [Independent location tour](https://www.egumeny.com/wp-content/uploads/2014/01/breaking-bad-tour2.pdf#page=5)
  illustrates the on-screen living-room furniture and identifies the earlier basement
  scenes. Use an ordinary utility basement in the chosen post-purchase period, not
  recreate criminal actions.
- **Historical outside view:** [Getty Sept 2013 exterior](https://www.gettyimages.co.uk/detail/news-photo/view-of-jesse-pinkmans-house-on-september-01-2013-in-news-photo/179541739)
  documents the series-end era and specifically describes the move from location
  interiors to a studio set after remodelling. [2010 exterior photo](https://www.flickr.com/photos/24869473%40N02/4474988369)
  caption reports a northern addition during S2 (secondary, not surveyed evidence).
  [Wikimedia Commons wide exterior](https://commons.wikimedia.org/wiki/File:322_16th_Street_SW,_Albuquerque,_New_Mexico_-_wide_view_-_May_2026.jpg)
  and [front detail](https://commons.wikimedia.org/wiki/File:322_16th_Street_SW,_Albuquerque,_New_Mexico_-_front_facade_-_May_2026.jpg)
  offer another public view of the location. The real residence and later TV set
  should not be assumed identical down to hidden rooms. Current photographs alone
  cannot establish the exact on-screen state.
- All source links used for game art research only; no personal resident information
  gathered, no access to the actual private property requested.

## Frozen common coordinates (agreed with exterior, interior and integration)

Building units metres. **Unrotated plan basis for Blender**: main-plan image pixel
coordinates map as X=(px−294)×0.0338, Y=(344−py)×0.0338, Z up.
X+ is plan right, Y+ toward plan top. Front primary game frontage is −Y;
western side-entry face is −X. Both faces visible on the real corner plot:
the broad triple-arch porch+dining-gable+garage views (photos 191434/35/37) face
the plan bottom; the higher two-storey volume, two arched openings, side picture
window and single entry arch view (191430) faces plan left. Do not rotate
one model independently of the others. If the game requires orientation
adjustments, transform the combined prefab as a unit.

For an independent area cross-check define U right/V up in main diagram from
pixel (91,342) at 29.7 px/m. Main heated polygon (U,V) in metres:
(0,10.84), (13.61,10.84), (13.61,6.40), (16.15,6.40), (16.15,0), (13.61,0),
(13.61,−3.69), (9.08,−3.69), (9.08,0), (.77,0), (.77,4.64), (0,4.64).
Area ≈177 m² matches the main plan. Conversion to frozen approximately
X=U−6.86, Y=V+.067. The upper plan image has a different scale (27.76 px/m):
pixel (34,85) maps to (U,V)=(-2.49,10.84).
Upper polygon:
(-2.49,10.84), (13.61,10.84), (13.61,4.50), (16.21,4.50), (16.21,3.63),
(16.78,3.63), (16.78,.97), (16.21,.97), (16.21,0), (13.61,0),
(13.61,−3.65), (9.07,−3.65), (9.07,4.50), (-2.49,4.50).
Area ≈152 m². Preserve central single-storey living volume in the L-shaped
negative-space of floor 2. Avoid a solid upper slab over this space.
Approximate wall thickness 0.22–0.28 m exterior, 0.12–0.18 m partitions;
photographs do not give exact construction measurements. Actual frame/slab heights,
roof pitch and floor elevations agreed by building lead take precedence; allow
visual and collision offsets for independent door and panel interfaces.

## Main level / room and opening anchors

All pixel marks approximate, dimensioned from plan. Exact operational geometry
uses the shared architectural contract. Coordinates given in frozen X,Y meters.

| Room/feature | Drawn interior rectangle / size | Approx frozen location |
|---|---|---|
| Living room | px 122–321, y211–338; label 22'2 × 14'3 | X −5.81..0.91, Y .20..4.50 |
| Family room | px100–314, y26–199; label 23'8 ×16' | X −6.56..0.68, Y4.90..10.75 |
| Dining | px368–485, y300–441; 13'2×15'9 | X2.50..6.46, Y−3.28..1.49 |
| Kitchen | px404–565, y159–294; 18'×14'9 | X3.72..9.16,Y1.69..6.25 |
| Nook | px490–563, y294–333 | X6.62..9.09,Y.37..1.69 |
| Laundry | px401–486, y26–103; 9'5×9' | X3.62..6.49,Y8.15..10.75 |
| Half bath | px402–486, y116–150; 9'5×4'2 | X3.65..6.49,Y6.56..7.71 |
| Main staircase envelope | px328–357, y114–219 | X1.15..2.13,Y4.23..7.77 |
| Front porch | px114–363, y342–442 | X−6.08..2.33,Y−3.31..0.07 |
| Family-side porch | px33–91,y20–207, small left projection | X−8.82..−6.86,Y4.63..10.95 |

Living photo specifics confirmed by photos 191427/32/38:
- west-facing high radial/fan-top picture window is above wood sill; approximate
  wall X−6.08, center Y≈2.22, broad rectilinear grid below the fan-shaped arch.
- Main entrance leaf on south wall, X≈−4.87, Y≈0; covered porch entry through
  side arch. Tall, plain timber door in photo, frame, lock/handle. Side porch entry
  arc and broad three-arch south porch are distinct. All exterior doors usable.
- Back-to-back chimney at X−2.30,Y4.66 dividing living and family rooms, brick
  fireplace under large timber surround in living; irregular masonry and dark
  grate. Do not turn fireplace opening into walkable void. Family doors on west
  porch and three rear windows; indicative, not a representation of all camera coverage.
- Living is set DOWN from main circulation: three wooden risers on its east edge
  (near X.03..1.08,Y.20..1.42), black ornamental wrought-iron landing railing,
  hardwood floor, timber ceiling rafters and dark transverse beams with corbels.
  Photo191438 shows stair flight to upper floor rising beside this landing.
  Do not fill the cathedral space with the upstairs floor.
- Kitchen island around X6.35,Y4.02; sink by right wall window, nook alongside.
  Keep actual 2000s plausible appliances; 2015 listing's gourmet remodel is
  architectural evidence, not proof of Jesse's appliances.
- Dining bay projects south of porch, rectangular divided window under small tiled
  brow/iron ornament, upper bedroom window + decorative small gable medallion.
- Detached garage footprint about 6.30×6.96 m; two bays/door width from plan.
  Locate to the photo's right with courtyard wall/gate in between, retaining
  separate walking entry; garage plan orientation may be independently rotated.

## Upper level and basement

Upper image fit relative to the main level: X≈−9.35+(px−34)/27.76, Y≈10.95−(py−85)/27.76.
Four bedrooms. The master bedroom is far left of upper rear wing (18'11×19'10),
with walk-in closet/bath (11'10×9'6) and multiple windows toward west porch/rear;
bedroom 10'1×14'2 occupies upper rear-right, shared hall bath 10'1×5'11 under
it; bedroom 16'10×13'5 is the right bay, with two closet niches and a rectilinear
bay projection; bedroom 13'9×11'1 projects south/front above the dining room.
The stair x322–354/y172–262 maps to X≈1.03..2.18,Y4.58..7.82; keep shaft open
through upper landing. All closets with credible usable doors and thick jambs;
secondary bedrooms are reconstruction rather than a shot-for-shot claim.

The basement inset is independently drawn but shares the horizontal stair orientation.
Anchor its stair top to the main shaft near X1.15..2.13,Y7.8, stair foot in the hall
region around Y4.3. Room area/size: 13'×22'11 (3.96×6.99 m).
Plausible alignment places actual room interior X2.52..6.44, Y−2.60..4.27 below
kitchen/dining (orientation inferred, not surveyed). Mark stairs/slab penetration
and terrain footprint explicitly so grade does not occlude the basement.
Utility tank and service equipment locations from inset; keep utility storage,
painted/concrete walls and period furniture restrained. Lower floor/walls are
intentionally reconstructed, not a literal production-set certificate.

## Exterior material and lighting notes

Light warm cream textured stucco, nonuniform rose-brown terracotta barrel tiles,
thick visible ridge, exposed pale rafter ends, simple cream chimneys with dark caps.
Broad horizontal back upper roof joins the right gabled dining/bedroom projection.
Left tall side porch: two lower brick-lined arches and solid upper tower with
small divided white-framed windows. Small arched niches in near base wall.
Real thickness to outside wall/arch surrounds; brick laid radial, stone irregular
rose+gray flagstones/grout rather than repetitive equal blocks. Main covered
south porch has three visible openings and overhead tiled roof. Western entry photo
191429: single brick arch, pink-brown stone pier, lantern casting warm light onto
amber floor tiles, recessed door, clear side arch glazing and ivy. Two steps with
brick noses, short painted trim, curved path. Photo191434/35/37: substantial shade
trees, irregular front grass, concrete curved approach, border shrubs; right cream
wall with brick gate surround, dark iron gate, detached garage with wood doors.
Keep vegetation separate; reconstruction should still read without the foliage.

## Interaction and performance requirements

Every *actual* clear, opaque or fan-shaped glass section is a separate pane
visual, corresponding movement collider and query-only layer30 collider of the
same shape. Arched radial panels must use their exact authored convex extruded
geometry, not one broad rectangle across the arch. No source photo applied as
mesh texture. Independent trim/frame remains after one pane shatters. All main,
internal and garage service leaf doors must move their own mesh and colliders,
with the frame fixed; door glass follows moving leaf. Keep clearances, access
between all floors, basement cutout and no hidden all-window blockers. Validate
scale with player, verify shot/door interactions and stable lighting in Unity
rather than equating a static render to game acceptance.
