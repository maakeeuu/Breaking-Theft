"""Street elevation joinery in local metres. See Reports/FacadeDetails.md.

The four listing observations are keyed by footprint, not applied as textures.
Elsewhere use the measured bay width, height, wall and roof profile to fit a
local window family. Never pick a facade by random number or by street index.
"""
import numpy as np


# (window division, casing, garage leaf, fascia). Older observations of
# the door colour and render in ManualOverrides keep precedence in bake.py.
OBSERVED = {
    '589146196': ('picture', 'slateTrim', 'flush', 'slateTrim'),
    '785699937': ('grille', 'trim', 'flush', 'trim'),
    '683022168': ('vertical', 'wood', 'garage', 'wood'),
    '754732313': ('posts', 'wood', 'garage', 'wood'),
}


def schedule(rec, model, shape):
    """Assign the street-facing joinery before fitting the individual bays."""
    finish, accent = model['finish'], model['accent']
    if rec['id'] in OBSERVED:
        light, casing, leaf, band = OBSERVED[rec['id']]
        model['streetPhoto'] = rec['id']
        if rec['id'] == '589146196':
            model.update(accent='limebrick', trim=band, doorColour='trim')
        elif rec['id'] == '785699937':
            model.update(trim=band, doorColour='trim')
        elif rec['id'] == '683022168':
            # Keep the authored stucco. Light blockwork faces the street only.
            model['accent'] = 'limebrick'
    elif rec['profile'] != 'Ranch':
        light, casing, leaf, band = 'posts', 'wood', 'garage', model['trim']
    elif shape == 'flat':
        # Low eaves take a horizontal sash. The taller parapets leave
        # room for vertical lights or a full-width lintel over a picture bay.
        height = rec['roof'].get('eave',2.8)
        light = ('slider' if height < 2.85 or rec['area'] < 185 else
                 'picture' if rec['area'] > 285 else 'vertical')
        casing, leaf, band = 'bronze', 'garageRibbed', model['trim']
    elif accent == 'siding' or finish == 'siding':
        light, casing, leaf, band = 'paired', 'trim', 'garage', 'wood'
    elif accent in ('masonry', 'fieldstone') or finish == 'masonry':
        light = 'grille' if rec['area'] > 234 else 'paired'
        casing, leaf, band = 'trim', 'flush', model['trim']
    elif shape == 'hip':
        light, casing, leaf, band = 'picture', 'bronze', 'flush', model['trim']
    elif model.get('roofReturn') and model['roofReturn'] < 58:
        light, casing, leaf, band = 'posts', model['trim'], 'garage', 'wood'
    else:
        eave = rec['roof'].get('eave',2.8)
        light = ('paired' if rec['area'] <= 212 else 'picture' if eave < 2.62
                 else 'posts' if eave > 3.02 else 'vertical')
        casing = 'slateTrim' if finish == 'putty' else model['trim']
        leaf = 'flush' if light=='picture' else 'garage'
        band = model['trim']
    if rec['profile']=='Ranch' and rec['id'] not in OBSERVED:
        # Two additional leaf patterns fit the existing surveyed vehicle opening.
        if finish in ('masonry','siding') or accent=='siding':
            leaf='framed'
        elif rec['area']>270 and shape!='flat':
            leaf='twin'
    if rec['id']=='683022149':
        # 3805 Piermont. Outer storm sash in the same aperture.
        light, casing = 'storm', 'metal'
    if rec['id']=='683022071':
        # Insulating units at 3817 Piermont use a wider spacer and sash.
        light, casing = 'thermal', 'trim'
    model.update(streetLight=light, casing=casing, garageLeaf=leaf, band=band)


def approach(points, start, right, normal, low, high, default):
    """Find a possible walkway on a broad elevation, away from apron and corners.

    Two or more independent 2 m ground samples must be brighter than the
    surroundings and follow the same normal away from the wall. This is a
    position hypothesis, not a length or width measurement of a door.
    """
    along = (points[:,:2]-start)@right
    out = (points[:,:2]-start)@normal
    valid = (along>low) & (along<high) & (out>.38) & (out<6.45)
    if valid.sum()<6:
        return None
    u,v,intensity = along[valid],out[valid],points[valid,2]
    best = None
    for candidate in u[(u>low+2.55)&(u<high-2.55)]:
        strip = np.abs(u-candidate)<.86
        if strip.sum()<2 or min(v[strip])>2.65 or np.ptp(v[strip])<1.7:
            continue
        position = float(np.mean(u[strip]))
        if min(position-low,high-position)<2.5:
            continue
        inside = float(np.median(intensity[strip]))
        contrast = inside-float(np.median(intensity[~strip]))
        if inside<134 or contrast<25 or min(intensity[strip])<90:
            continue
        score = contrast + 11*strip.sum() - 3*abs(default-position)
        if best is None or score>best[0]:
            best = score, position, dict(samples=int(strip.sum()), contrast=round(contrast,1))
    return best and best[1:]


def bay_sizes(span, model, front, upper, wall, aspect=0.):
    """Local centre, style, tall, width factor, sill, height factor.

    The clear span already excludes doors, garage bays and return corners.
    A picture window and smaller flanking lights share this span unequally.
    Keep the landing, roof and box casings within their previous clearances.
    """
    scheme = model['streetLight']
    if upper:
        pitch = 3.04
    elif front:
        pitch = dict(picture=3.41, posts=3.08, grille=3.32, vertical=3.48,
                     slider=2.92, paired=2.82, storm=3.2, thermal=3.35)[scheme]
    else:
        pitch = 3.18 if scheme in ('picture','grille','vertical') else 2.84
    count = max(1, int((span+.8)/pitch))
    hero = front and not upper and scheme in ('picture','grille','vertical','posts','thermal')
    if hero and span>8.6:
        count=max(3,count)
    widths = [1.] * count
    main = (count-1)//2
    if hero and count > 1:
        if scheme in ('posts','vertical'):
            main = count-1
        elif scheme=='picture' and count>2:
            main = 0
        widths[main] = 1.38 if scheme=='grille' else 1.55
    elif count>1:
        # Group one pair towards the back of a service elevation. Use
        # the direction of the return to mirror the grouping on each side.
        outer = 0 if aspect<0 else count-1
        widths[outer] = .76 if upper else .85
        widths[count-1-outer] = 1.17
    # Do not lay out the long returns like a fence. Keep one broad light
    # facing the patio, flank the projected living bay with narrower lights
    # and keep a pair close together on the bedroom side of a long wall.
    # Leave the documented street elevations in their original positions.
    documented = front and (model.get('streetPhoto') or scheme in ('thermal','storm')
                            or model.get('profile','Ranch')!='Ranch')
    rear = not front and abs(aspect)<.6
    pair = ()
    if not documented and count>=3:
        if not hero:
            main = (count-1)//2 if aspect<0 else count//2
            widths[main] = 1.32 if rear and not upper else 1.15
        # A living room and two adjacent narrow sashes use one continuous
        # head line. Mirror the pair on opposing walls.
        if count>=4 or hero and main in (0,count-1):
            left = main>=count//2 if hero else aspect>=0
            start = 0 if left else count-2
            pair = (start,start+1)
            widths[start]=widths[start+1]=.83
    total = sum(widths)
    cursor = 0.
    for i, weight in enumerate(widths):
        pitch = span*weight/total
        centre = cursor+pitch*.5
        cursor += pitch
        if i in pair:
            # Pair two narrower openings in the available double bay.
            # The central masonry pier is at least 0.52 m, even on a
            # short return. The displaced space becomes an outer pier.
            # Narrow sash proportions under deep eaves. Broader lights
            # under a tall parapet still retain a common level head.
            target = 1.24 if upper else 1.37
            if scheme in ('posts','vertical','grille'):
                target -= .21
            actual = min(target,pitch-.52)
            centre += (1 if i==pair[0] else -1)*(pitch-actual-.52)*.5
            sill=max(.36,min(.86,wall-1.52)) if upper else .83
            yield centre, 'sash', False, actual/1.7, sill, 1.
            continue
        if upper:
            sill = max(.36,min(.86,wall-1.52))
            if count>1 and i==outer:
                # Privacy glazing has a higher sill but a common head.
                style='awning' if not front else 'casement'
                yield centre, style, False, min(.82,(pitch-.52)/1.7), sill+.26, .76
            else:
                style='thermal' if scheme in ('picture','thermal') else 'casement' if front else 'paired'
                if not documented and i!=main:
                    style = 'sash' if i<main else 'casement'
                limit = .88 if style=='sash' else 1.2
                yield centre, style, False, min(limit,(pitch-.52)/1.7,pitch/2.75), sill, 1.
            continue
        if front:
            style = scheme if i == main or not hero else 'casement' if i < main else 'paired'
            if not documented and not hero and count>1 and i!=main:
                style = 'casement' if i<main else 'sash'
            tall = (pitch < 2.6 and not hero) or (style=='posts' and pitch < 3.15)
            sill = .58 if style=='posts' else .65 if tall else .71 if hero and i==main else .86
            scale = 1.14 if hero and i==main and not tall else 1.
            limit = 1.84 if hero and i==main else .86 if style=='sash' else 1.16
        else:
            if span<4.2 or count>1 and i==outer and not rear:
                style, tall, sill, scale, limit = 'awning',False,1.22,.68,.88
            elif rear and i==main:
                style, tall, sill, scale, limit = 'thermal',False,.71,1.13,1.57
            elif count>3 and i==outer and rear:
                style, tall, sill, scale, limit = 'awning',False,1.08,.82,.96
            elif pair and abs(i-main)>=2 and i>main:
                # Extra-long elevations have a second high utility opening.
                style, tall, sill, scale, limit = 'awning',False,1.18,.74,.92
            else:
                # Use compact inserts on the returns. The more expensive
                # bevelled Blender sliders are retained on the street.
                style = 'casement' if i==main else 'paired' if i<main else 'sash'
                tall = pitch<2.6 or (style=='casement' and wall>2.9)
                limit = .86 if style=='sash' else 1.27 if i==main else 1.14
                sill, scale = .63 if tall else .91, 1.
        width = min(limit,(pitch-.52)/(1.22 if tall else 1.7))
        yield centre, None if style=='slider' else style, tall, width, sill, scale


def recorded_wings(rec, coords):
    """Two low front-facing peaks on the same roof, flanking the entry."""
    if rec['id'] not in ('589146196', '785699937', '683022168'):
        return []
    if rec['id'] == '589146196':
        return [(coords[i], coords[i+1]) for i in (0, 4)]
    i = 0 if rec['id'] == '785699937' else 3
    a, b = coords[i:i+2]
    return [(a, .58*a+.42*b), (.42*a+.58*b, b)]


def wing_planes(rec, coords, planes, base):
    """Add the two caps to the same roof envelope used by rendering and collision."""
    for a, b in recorded_wings(rec, coords):
        apex = .5*(a+b)
        length = np.linalg.norm(b-a)
        side = (b-a)/length
        normal = np.array([side[1], -side[0]])
        existing = min(p[2] + p[:2]@apex for p in planes)
        peak = max(existing, base+2.55) + .74
        yield [np.r_[s*.30*side, peak-s*.30*(side@apex)] for s in (-1, 1)] + [
            np.r_[normal*.50, peak+.50*(3.25-normal@apex)]]


class Joinery:
    """A right-handed wall edge in XZ. Height is Y, depth projects outwards."""
    def __init__(self, quad, centre, side, normal, base, band):
        self.quad = quad
        self.centre, self.side, self.normal = centre, side, normal
        self.base, self.band = base, band

    def pt(self, x, y, d):
        a = self.centre[0] + x*self.side[0] + d*self.normal[0]
        b = self.centre[1] + x*self.side[1] + d*self.normal[1]
        return a, self.base+y, b

    def box(self, mat, x, y, w, h, back, front, closed=False, sides=range(4)):
        # Ordering: lower left, upper left, upper right, lower right.
        l, r, a, b = x-w*.5, x+w*.5, y-h*.5, y+h*.5
        def ring(d):
            return self.pt(l,a,d), self.pt(l,b,d), self.pt(r,b,d), self.pt(r,a,d)
        near, far = ring(front), ring(back)
        self.quad(self.band, mat, *near)
        if closed:
            self.quad(self.band, mat, *reversed(far))
        for i in sides:
            self.quad(self.band, mat, far[i-1], far[i], near[i], near[i-1])

    def slats(self, w, h, colour):
        # Fold broad leaves towards the frame with a clear centre. Thin
        # alternating gaps across the entire pane produced a moire pattern.
        for sign in (-1,1):
            length = w*(.22 if sign<0 else .30)
            count = max(2,round(length/.12))
            lo = -w*.5 if sign<0 else w*.5-length
            for i in range(count):
                a,b = lo+length*i/count,lo+length*(i+1)/count
                u,v = (-.102,-.075) if i%2 else (-.075,-.102)
                self.quad(self.band, colour, self.pt(a,.065,u), self.pt(a,h-.065,u),
                          self.pt(b,h-.065,v), self.pt(b,.065,v))

    def shade(self, w, h, drop, tone):
        # A fabric shade and weighted hem in front of the opaque glass
        # and behind the sash. Keep the hem on the middle detail level.
        l, r, bottom = -.5*w+.052, .5*w-.052, h*(1-drop)
        p = self.pt
        self.quad(self.band,tone,p(l,bottom,-.092),p(l,h-.051,-.103),
                  p(r,h-.051,-.103),p(r,bottom,-.092))
        self.quad(self.band,'bronze',p(l,bottom-.016,-.087),p(l,bottom,-.092),
                  p(r,bottom,-.092),p(r,bottom-.016,-.087))

    def window(self, style, frame, w, h, apron=False):
        # One closed glass insert in each aperture at both distances. The
        # far quad and four reveals are generated by Elevation.insert().
        close = self.band == 'near'
        self.box('glass', 0, h*.5, w+.012, h+.012, -.127, -.110, True)
        # Only the return facing the glass is visible inside a recessed
        # perimeter frame. Ends are buried in the adjoining jamb or wall.
        for sign in (-1, 1):
            self.box(frame, sign*(w*.5-.024), h*.5, .062, h+.012, -.119, -.027,
                     sides=(3,) if sign<0 else (1,))
            self.box(frame, 0, h*.5+sign*(h*.5-.024), w-.11, .062, -.118, -.026,
                     sides=(2,) if sign<0 else (0,))
        self.box('concrete', 0, .011, w+.025, .049, -.103, .052)
        # In district coordinates +X points south, -Z west. Lower shades on
        # south and west exposures. These are estimates, not measured shades.
        warm = self.normal[0]>.6 or self.normal[1]<-.6
        cloth = 'trim' if frame in ('wood','bronze','slateTrim') else 'joint'
        if style=='sash':
            self.box(frame, 0, h*.47, w-.108, .05, -.117, -.030, sides=(0,2))
            self.shade(w,h,.57 if warm else .28,cloth)
            return
        if style == 'awning':
            self.box('metal', 0, h*.55, w-.108, .029, -.117, -.030)
            self.shade(w,h,.78 if warm else .41,'joint')
            return
        if style=='casement':
            self.box(frame, -.124*w, h*.5, .052, h-.109, -.114, -.032)
            self.box(frame, .19*w, h*.68, .626*w-.10, .032, -.112, -.035)
            if warm or h>w:
                self.shade(w,h,.42 if h>w else .24,cloth)
            return
        if style in ('thermal','storm'):
            split = h*(.5 if style=='storm' else .78)
            self.box(frame,0,split,w-.108,.058,-.116,-.032)
            if style=='storm':
                for sign in (-1,1):
                    self.box(frame,sign*(w*.5-.037),h*.5,.043,h-.01,-.046,.028)
                    self.box(frame,0,h*.5+sign*(h*.5-.037),w-.105,.043,-.043,.029)
            else:
                self.box(frame,.17*w,split*.5,.054,split-.072,-.115,-.042)
                if w>1.82:
                    self.slats(w-.118,h,cloth)
            return
        if style in ('picture', 'posts', 'vertical'):
            for s in (-1, 1):
                self.box(frame, s*w*(.175 if style=='vertical' else .212),
                         h*.5, .041, h-.109, -.114, -.032)
        else:
            self.box(frame, 0, h*.5, .056, h-.109, -.116, -.03)
        if apron:
            # Solid spandrel and vertical timber rails, extending the opening
            # down to just above grade. Keep all faces off the wall plane.
            self.box(frame, 0, -.206, w+.12, .39, -.015, .034)
            for s in (-1, 1):
                self.box(frame, s*(w*.5+.054), (h-.39)*.5, .106, h+.49, -.016, .072)
            self.box(frame, 0, h+.046, w+.11, .105, -.017, .069)
        if style in ('picture','posts') and w>1.85:
            self.slats(w-.118,h,cloth)
        if style=='paired':
            self.shade(w,h,.46 if warm else .19,cloth)
        if not close:
            return
        if style in ('vertical', 'grille'):
            self.slats(w-.118, h, 'joint' if style=='grille' else 'trim')
        elif style == 'picture':
            self.box('joint', 0, h-.122, w-.114, .121, -.109, -.072)
        if style == 'grille':
            count = max(3, round(w/.18))
            for i in range(1, count):
                self.box('bronze', w*(i/count-.5), h*.5, .019, h-.055, -.008, .016, True)
            for y in (.16*h, .84*h):
                self.box('bronze', 0, y, w+.04, .023, -.002, .033, True)

    def garage(self, finish, casing, style):
        # Four flush horizontal sections, an inset weather channel and handle.
        self.box('shadow', 0, 1.075, 4.888, 2.135, -.163, -.149)
        twin=style=='twin'
        if twin:
            self.box(casing,0,1.066,.133,2.1,-.152,-.012)
        for centre in (-1.218,1.218) if twin else (0.,):
            width=2.302 if twin else 4.737
            for i in range(4):
                self.box(finish, centre, .3025+i*.504, width, .497, -.152, -.104)
            if self.band=='near':
                self.box('bronze', centre, .531, .211, .059, -.109, -.064)
                self.box('metal', centre, .535, .165, .023, -.068, -.043)
        if style=='framed':
            for sign in (-1,1):
                self.box(casing,sign*2.503,1.1,.145,2.23,-.032,.065)
            self.box(casing,0,2.225,5.17,.155,-.028,.105)
            for x in (-1.74,-.58,.58,1.74):
                self.box(casing,x,1.82,.978,.31,-.119,-.07)
                self.box('shadow',x,1.82,.899,.225,-.073,-.064)
        for s in (-1, 1):
            self.box(casing, s*2.412, 1.075, .082, 2.15, -.159, -.028)
        self.box(casing, 0, 2.11, 4.744, .084, -.153, -.027)

    def entry(self, style, trim, lamp_side, hood):
        """In-recess iron storm door and unlit fixture. No light sources."""
        if style in ('grille', 'posts', 'vertical'):
            for x in (-.464, 0., .464):
                self.box('bronze', x, 1.09, .04, 2.02, -.056, .012)
            for y in (.097, .49, 1.07, 2.089):
                self.box('bronze', 0, y, .938, .036, -.021, .014)
            if self.band == 'near':
                for x in (-.312, -.204, -.096, .096, .204, .312):
                    self.box('bronze', x, 1.292, .012, 1.571, -.015, .001)
        if lamp_side:
            x = lamp_side*.707
            self.box('bronze', x, 1.86, .105, .202, -.008, .055)
            self.box('cream', x, 1.85, .109, .147, .043, .172, True)
            self.box('bronze', x, 1.946, .161, .045, .023, .192, True)
            self.box('bronze', x, 1.765, .142, .032, .027, .184, True)
        if hood:
            self.box(trim, 0, 2.267, 1.504, .103, -.025, .775)
            self.box('metal', 0, 2.331, 1.54, .033, -.018, .794)
            for s in (-1, 1):
                self.box(trim, s*.6, 2.16, .066, .12, -.024, .67)
