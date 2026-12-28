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
    model.update(streetLight=light, casing=casing, garageLeaf=leaf, band=band)


def bay_sizes(span, model, front, upper, wall):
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
                     slider=2.92, paired=2.82)[scheme]
    else:
        pitch = 3.18 if scheme in ('picture','grille','vertical') else 2.84
    count = max(1, int((span+.8)/pitch))
    hero = front and not upper and scheme in ('picture','grille','vertical','posts')
    if hero and span > 8.6:
        count = max(3, count)
    widths = [1.] * count
    main = (count-1)//2
    if hero and count > 1:
        widths[main] = 1.46
    total = sum(widths)
    cursor = 0.
    for i, weight in enumerate(widths):
        pitch = span*weight/total
        centre = cursor+pitch*.5
        cursor += pitch
        if upper:
            sill = max(.36,min(.86,wall-1.52))
            yield centre, 'paired' if front else None, False, min(1.16,(pitch-.52)/1.7,pitch/2.95), sill, 1.
            continue
        if front:
            style = scheme if i == main or not hero else 'paired'
            tall = (pitch < 2.6 and not hero) or (style=='posts' and pitch < 3.15)
            sill = .58 if style=='posts' else .65 if tall else .71 if hero and i==main else .86
            scale = 1.14 if hero and i==main and not tall else 1.
            limit = 1.84 if hero and i==main else 1.16
        else:
            # Narrow returns and service elevations get high hopper lights.
            style = 'awning' if span < 4.2 and scheme not in ('slider','posts') else None
            tall = style is None and pitch < 2.6
            sill = 1.22 if style else .68 if tall else .91
            scale = .68 if style else 1.
            limit = .88 if style else 1.16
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

    def box(self, mat, x, y, w, h, back, front, closed=False):
        # Ordering: lower left, upper left, upper right, lower right.
        l, r, a, b = x-w*.5, x+w*.5, y-h*.5, y+h*.5
        def ring(d):
            return self.pt(l,a,d), self.pt(l,b,d), self.pt(r,b,d), self.pt(r,a,d)
        near, far = ring(front), ring(back)
        self.quad(self.band, mat, *near)
        if closed:
            self.quad(self.band, mat, *reversed(far))
        for i in range(4):
            self.quad(self.band, mat, far[i-1], far[i], near[i], near[i-1])

    def slats(self, w, h, vertical, colour):
        # Narrow folded blades behind the glazing bars. Two surfaces per
        # blade retain their changing highlights without solid-box overdraw.
        if vertical:
            count = max(4, round(w/.103))
            for i in range(count):
                x = (i+.5-count*.5)*w/count
                a, b = x-.43*w/count, x+.43*w/count
                self.quad(self.band, colour, self.pt(a,.065,-.101), self.pt(a,h-.065,-.101),
                          self.pt(b,h-.065,-.084), self.pt(b,.065,-.084))
        else:
            for i in range(max(2, round(.46*h/.055))):
                y = h-.103-i*.055
                self.quad(self.band, colour, self.pt(-w*.5,y,-.083), self.pt(-w*.5,y+.041,-.10),
                          self.pt(w*.5,y+.041,-.10), self.pt(w*.5,y,-.083))

    def window(self, style, frame, w, h, apron=False):
        # One closed glass insert in each aperture at both distances. The
        # far quad and four reveals are generated by Elevation.insert().
        close = self.band == 'near'
        self.box('glass', 0, h*.5, w+.012, h+.012, -.127, -.110, True)
        for sign in (-1, 1):
            self.box(frame, sign*(w*.5-.024), h*.5, .062, h+.012, -.119, -.027)
            self.box(frame, 0, h*.5+sign*(h*.5-.024), w-.11, .062, -.118, -.026)
        self.box('concrete', 0, .011, w+.025, .049, -.103, .052)
        if style == 'awning':
            self.box('metal', 0, h*.55, w-.108, .029, -.117, -.030)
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
        if not close:
            return
        if style in ('paired', 'vertical', 'grille'):
            self.slats(w-.118, h, style != 'paired', 'joint' if style=='grille' else 'trim')
        elif style == 'picture':
            self.box('joint', 0, h-.122, w-.114, .121, -.109, -.072)
        if style == 'grille':
            count = max(3, round(w/.18))
            for i in range(1, count):
                self.box('bronze', w*(i/count-.5), h*.5, .019, h-.055, -.008, .016, True)
            for y in (.16*h, .84*h):
                self.box('bronze', 0, y, w+.04, .023, -.002, .033, True)

    def garage(self, finish, casing):
        # Four flush horizontal sections, an inset weather channel and handle.
        self.box('shadow', 0, 1.075, 4.888, 2.135, -.163, -.149)
        for i in range(4):
            self.box(finish, 0, .3025+i*.504, 4.737, .497, -.152, -.104)
        for s in (-1, 1):
            self.box(casing, s*2.412, 1.075, .082, 2.15, -.159, -.028)
        self.box(casing, 0, 2.11, 4.744, .084, -.153, -.027)
        if self.band == 'near':
            self.box('bronze', 0, .531, .211, .059, -.109, -.064)
            self.box('metal', 0, .535, .165, .023, -.068, -.043)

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
