"""Fit the selected ducting-kit parts to the game and map the original duct atlas."""

from argparse import ArgumentParser
from math import atan2, hypot, sqrt
from pathlib import Path
import struct


MODELS = {
    "Duct": ("Object6344",),
    "DuctBend": ("Shape724",),
    "DuctSlopeElbowSquare": ("Shape763",),
    "DuctSlopeElbowRectangular": ("Shape764",),
    "DuctTee": ("Shape726",),
    "DuctCross": ("Shape727",),
    "DuctEnd": ("Object6344",),
    "Grille": ("Object6557", "Object6558", "Box188590"),
    "DuctGate": ("Box188379", "Box188380", "Box188382", "Box188383", "Box188384",
                 "Box188387", "Box188388", "Box188389", "Box188390", "Box188391",
                 "Box188392", "Box188393", "Box188394"),
    "Fan": ("Line1765",),
    "FanRotor": ("Line1766", "Line1767", "Line1768", "Line1769", "Line1770", "Line1771", "Object6357"),
}
PLATES = {"DuctEnd", "Grille", "DuctGate"}
OUTPUT = Path(__file__).resolve().parents[1] / "Assets/TheVent/Resources/Vent"
PORT = 0.4
SLOPE_ELBOWS = {"DuctSlopeElbowSquare", "DuctSlopeElbowRectangular"}
SLOPE_RADIUS = .3658


def read_parts(path):
    wanted = {part for group in MODELS.values() for part in group}
    return dict(iter_parts(path, wanted))


def iter_parts(path, wanted):
    positions_seen = normals_seen = 0
    part = None
    found = set()
    with path.open("rb") as source:
        for row in source:
            if row.startswith(b"# object "):
                if part is not None:
                    yield name, part
                if found == wanted:
                    return
                name = row[9:].strip().decode("ascii")
                part = ([], [], []) if name in wanted else None
                if part is not None:
                    found.add(name)
                    position_offset, normal_offset = positions_seen, normals_seen
            elif row.startswith(b"v "):
                positions_seen += 1
                if part is not None:
                    part[0].append(tuple(map(float, row.split()[1:4])))
            elif row.startswith(b"vn "):
                normals_seen += 1
                if part is not None:
                    part[1].append(tuple(map(float, row.split()[1:4])))
            elif part is not None and row.startswith(b"f "):
                face = []
                for corner in row.split()[1:]:
                    vertex, _, normal = corner.split(b"/")
                    face.append((int(vertex) - position_offset - 1, int(normal) - normal_offset - 1))
                for i in range(1, len(face) - 1):
                    part[2].append((face[0], face[i], face[i + 1]))
    if part is not None:
        yield name, part
    if found != wanted:
        raise ValueError("Missing OBJ groups: " + ", ".join(sorted(wanted - found)))


def bounds(positions):
    low = tuple(map(min, zip(*positions)))
    high = tuple(map(max, zip(*positions)))
    return low, high


def fitting_transform(name, points, fan_origin):
    low, high = bounds(points)
    center = tuple((a + b) / 2 for a, b in zip(low, high))
    span = tuple(b - a for a, b in zip(low, high))
    if name in {"Fan", "FanRotor"}:
        return fan_origin, (.001, .001, .001)
    if name in {"Duct", "DuctEnd"}:
        return (center[0], center[1], low[2]), (.001, .45 / 400, 1.8 / span[2])
    if name in SLOPE_ELBOWS:
        entry = [x for x, _, z in points if z < low[2] + .05]
        return ((min(entry) + max(entry)) / 2, center[1], low[2]), (-.001, .001, .001)
    if name == "DuctBend":
        entry_x = [x for x, _, z in points if z > high[2] - .05]
        exit_z = [z for x, _, z in points if x > high[0] - .05]
        x = (min(entry_x) + max(entry_x)) / 2
        z = (min(exit_z) + max(exit_z)) / 2
        return (x, center[1], high[2]), (-PORT / (high[0] - x), .45 / span[1], -PORT / (high[2] - z))
    if name == "DuctTee":
        through = [z for x, _, z in points if x < low[0] + .05]
        z = (min(through) + max(through)) / 2
        return (center[0], center[1], z), (2 * PORT / span[0], .45 / span[1], PORT / (high[2] - z))
    if name == "DuctCross":
        return center, (2 * PORT / span[0], .45 / span[1], 2 * PORT / span[2])
    return center, (.62 / span[0], .46 / span[1], .001)


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def normalize(direction):
    length = sqrt(dot(direction, direction))
    return tuple(value / length for value in direction) if length > 1e-9 else (0, 0, 0)


def face_normal(a, b, c):
    x, y, z = (bv - av for av, bv in zip(a, b))
    u, v, w = (cv - av for av, cv in zip(a, c))
    return normalize((y * w - z * v, z * u - x * w, x * v - y * u))


def atlas_uv(name, position, projection):
    """Use the floor, ceiling and wall islands in Poly Haven's parts02 atlas."""
    x, y, z = position
    if name in SLOPE_ELBOWS:
        angle = atan2(z, x + SLOPE_RADIUS)
        along = SLOPE_RADIUS * (angle - .392699)
        if projection < 2:
            across = hypot(x + SLOPE_RADIUS, z) - SLOPE_RADIUS
            return .3315 + across * .202, .203 + along * .29
        island = .2103 if hypot(x + SLOPE_RADIUS, z) > SLOPE_RADIUS else .0725
        return island - y * .147, .203 + along * .29
    if name == "Duct":
        z -= .9
    if name in PLATES or name in {"Fan", "FanRotor"}:
        return .2103 - x * .18, .203 + y * .37
    if projection == 0:
        return .2103 - x * .147, .203 + z * .22
    if projection == 1:
        return .0725 - x * .147, .203 - z * .22
    along = z if projection == 2 else x
    if name == "DuctBend":
        along = PORT * (atan2(z, x + PORT) - .785398)
    return .3315 + y * .202, .203 + along * .22


def interior(name, center):
    x, y, z = center
    if name == "Duct":
        return -x, -y, 0
    if name == "DuctBend":
        rx, _, rz = normalize((x + PORT, 0, z))
        return PORT * rx - PORT - x, -y, PORT * rz - z
    if name in SLOPE_ELBOWS:
        rx, _, rz = normalize((x + SLOPE_RADIUS, 0, z))
        return SLOPE_RADIUS * rx - SLOPE_RADIUS - x, -y, SLOPE_RADIUS * rz - z
    if name == "Fan":
        return -x, -y, 0
    if name == "DuctEnd":
        return 0, 0, -1
    if name not in {"DuctTee", "DuctCross"}:
        return 0, 0, 0
    through = (0, -y, -z)
    branch = (-x, -y, max(0, -z) if name == "DuctTee" else 0)
    return min(through, branch, key=lambda candidate: dot(candidate, candidate))


def add_part(name, part, origin, scale, vertices, indices):
    points, normals, faces = part
    positions = [tuple((value - pivot) * factor for value, pivot, factor in zip(p, origin, scale)) for p in points]
    normals = [normalize(tuple(value / factor for value, factor in zip(n, scale))) for n in normals]
    mapped = {}
    for face in faces:
        if name == "DuctEnd":
            floor = [positions[i] for i, _ in face]
            if max(point[1] for point in floor) > -.219 or abs(face_normal(*floor)[1]) < .95:
                continue
            positions_for_face = [(x, (z / 1.8 - .5) * .45, 0) for x, _, z in floor]
        else:
            positions_for_face = [positions[i] for i, _ in face]
        normal = face_normal(*positions_for_face)
        if normal == (0, 0, 0):
            continue
        center = tuple(sum(axis) / 3 for axis in zip(*positions_for_face))
        y = center[1]
        flip = dot(normal, interior(name, center)) < -1e-5
        projection = (0 if y < 0 else 1) if abs(normal[1]) >= .65 else (2 if abs(normal[0]) > abs(normal[2]) else 3)
        for index in (0, 2, 1) if flip else (0, 1, 2):
            vertex, direction = face[index]
            key = vertex, direction, flip, projection
            if key not in mapped:
                point = positions_for_face[index]
                surface_normal = normal if name == "DuctEnd" else normals[direction]
                if dot(surface_normal, normal) < 0:
                    surface_normal = tuple(-value for value in surface_normal)
                if flip:
                    surface_normal = tuple(-value for value in surface_normal)
                mapped[key] = len(vertices)
                vertices.append((*point, *surface_normal, *atlas_uv(name, point, projection)))
            indices.append(mapped[key])


def write_model(name, parts, fan_origin):
    selected = [parts[group] for group in MODELS[name]]
    origin, scale = fitting_transform(name, [p for part in selected for p in part[0]], fan_origin)
    vertices, indices = [], []
    for part in selected:
        add_part(name, part, origin, scale, vertices, indices)
    if not indices:
        raise ValueError("No usable surfaces for " + name)
    path = OUTPUT / f"{name}.bytes"
    with path.open("wb") as output:
        output.write(struct.pack("<iii", 1, len(vertices), len(indices)))
        for vertex in vertices:
            output.write(struct.pack("<8f", *vertex))
        output.write(struct.pack(f"<{len(indices)}i", *indices))
    print(f"{path.name} | {len(vertices)} vertices | {len(indices) // 3} triangles")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("obj", type=Path)
    request = parser.parse_args()
    parts = read_parts(request.obj)
    housing_min, housing_max = bounds(parts["Line1765"][0])
    rotor_min, rotor_max = bounds(parts["Line1766"][0])
    fan_origin = ((housing_min[0] + housing_max[0]) / 2, (housing_min[1] + housing_max[1]) / 2,
                  (rotor_min[2] + rotor_max[2]) / 2)
    for name in MODELS:
        write_model(name, parts, fan_origin)
