"""The props' layout for the clip pipeline: a mirror of src/Smoker.Client/Props/PropLayout.cs (PropLayoutTests checks they agree).
Metres; the cigarette along its local +Z from the mouth end, the flame root in the held lighter's frame."""
import numpy as np

RADIUS = 0.0039
PAPER_START = 0.0282
PAPER_LENGTH = 0.049
PAPER_END = PAPER_START + PAPER_LENGTH
ASH_LENGTH = 0.0028
TIP_Z = PAPER_END + 0.0025 + ASH_LENGTH

# (name, start, length)
CIGARETTE_PARTS = [
    ("FilterStain", 0.0, 0.004),
    ("Filter", 0.004, 0.023),
    ("Band", 0.027, 0.0012),
    ("Paper", PAPER_START, PAPER_LENGTH),
    ("Scorch", PAPER_END, 0.0025),
    ("Ash", PAPER_END + 0.0025, ASH_LENGTH),
    ("Ember", TIP_Z, 0.0016),
]

LIGHTER_SCALE = 0.75
FLAME_POSITION = np.array([0.0075, 0.0, -0.0566]) * LIGHTER_SCALE
FLAME_SCALE = 1.4
# the flame cone the previews draw (FlameFx draws the real one): radius and height before FLAME_SCALE
FLAME_CONE = (0.00243, 0.019)


def cylinder(radius, length, segments=24):
    """A capped cylinder along +Z centred on 0: (verts, tris)."""
    a = np.linspace(0, 2 * np.pi, segments, endpoint=False)
    ring = np.stack([np.cos(a) * radius, np.sin(a) * radius], axis=1)
    lo = np.column_stack([ring, np.full(segments, -length / 2)])
    hi = np.column_stack([ring, np.full(segments, length / 2)])
    verts = np.vstack([lo, hi, [[0, 0, -length / 2], [0, 0, length / 2]]])
    tris = []
    for i in range(segments):
        j = (i + 1) % segments
        tris += [(i, j, segments + j), (i, segments + j, segments + i),
                 (2 * segments, j, i), (2 * segments + 1, segments + i, segments + j)]
    return verts, np.array(tris)


def cone(radius, height, segments=16):
    """A cone along +Z from its base at 0 to its point at height: (verts, tris)."""
    a = np.linspace(0, 2 * np.pi, segments, endpoint=False)
    verts = np.vstack([np.column_stack([np.cos(a) * radius, np.sin(a) * radius, np.zeros(segments)]), [[0, 0, height], [0, 0, 0]]])
    tris = [(i, (i + 1) % segments, segments) for i in range(segments)] + [((i + 1) % segments, i, segments + 1) for i in range(segments)]
    return verts, np.array(tris)
