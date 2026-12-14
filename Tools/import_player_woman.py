"""Prepare the supplied Woman_01 OBJ as conduit’s headless first-person skin."""

import argparse
import io
import struct
from pathlib import Path
from zipfile import ZipFile

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


OUTPUT = Path(__file__).resolve().parents[1] / "Assets/TheVent/Resources/Vent/Player"
NECKLINE = .827
HEIGHT = 1.63
# Landmarks on the supplied mesh, from thumb to little finger. The last point lies on the pad.
DIGITS = np.array([
    [(.333, .715, .000), (.350, .708, .010), (.362, .698, .011)],
    [(.359, .725, -.005), (.384, .720, -.003), (.401, .713, -.002)],
    [(.367, .725, -.017), (.393, .719, -.016), (.409, .712, -.016)],
    [(.363, .723, -.027), (.388, .718, -.029), (.403, .712, -.030)],
    [(.357, .722, -.036), (.377, .717, -.042), (.392, .710, -.042)],
])


def read_obj(path):
    with path.open(encoding="ascii") as source:
        positions, texcoords, normals, triangles = [], [], [], []
        for line in source:
            if line.startswith("v "):
                positions.append(tuple(map(float, line.split()[1:])))
            elif line.startswith("vt "):
                texcoords.append(tuple(map(float, line.split()[1:3])))
            elif line.startswith("vn "):
                normals.append(tuple(map(float, line.split()[1:])))
            elif line.startswith("f "):
                face = [tuple(int(component) - 1 for component in corner.split("/")) for corner in line.split()[1:]]
                triangles.extend((face[0], face[i], face[i + 1]) for i in range(1, len(face) - 1))
    return tuple(np.asarray(item, dtype) for item, dtype in
                 ((positions, np.float32), (texcoords, np.float32), (normals, np.float32), (triangles, np.int32)))


def uv_islands(uv_count, triangles):
    parent = list(range(uv_count))

    def root(vertex):
        while parent[vertex] != vertex:
            parent[vertex] = parent[parent[vertex]]
            vertex = parent[vertex]
        return vertex

    for a, b, c in triangles.tolist():
        a, b, c = root(a), root(b), root(c)
        parent[b] = parent[c] = a
    return np.array([root(i) for i in range(uv_count)], dtype=np.int32)


def averages(values, indices, count):
    sizes = np.bincount(indices, minlength=count)
    return np.column_stack([np.bincount(indices, weights=axis, minlength=count) / sizes for axis in values.T])


def reduce_mesh(positions, texcoords, normals, triangles):
    # The OBJ faces +X. Turn it to Unity's +Z and reverse the reflected winding.
    assert np.allclose(positions.max(0), [.091721, 1, .413727], atol=.003), "Unexpected source pose"
    keep = (positions[triangles[..., 0], 1] <= NECKLINE).all(axis=1)
    triangles = triangles[keep][:, [0, 2, 1], :]
    coords = positions[:, [2, 1, 0]]
    directions = normals[:, [2, 1, 0]]
    position_ids = np.unique(triangles[..., 0])
    used = coords[position_ids]
    # Retain finer cells around fingers and merge body vertices into larger cells.
    hands = np.abs(used[:, 0]) > .308
    cell_width = np.where(hands, .00315, .0068)
    cells = np.column_stack((np.floor(used / cell_width[:, None]).astype(np.int32), hands))
    clusters, groups = np.unique(cells, axis=0, return_inverse=True)
    center = averages(used, groups, len(clusters))
    position_group = np.empty(len(positions), dtype=np.int32)
    position_group[position_ids] = groups

    corners, corner_ids = np.unique(triangles.reshape(-1, 3), axis=0, return_inverse=True)
    uv = corners[:, 1]
    chart = uv_islands(len(texcoords), triangles[..., 1])
    keys = np.column_stack((position_group[corners[:, 0]], chart[uv]))
    vertices, vertex_ids = np.unique(keys, axis=0, return_inverse=True)
    result_uv = averages(texcoords[uv], vertex_ids, len(vertices))
    result_normals = averages(directions[corners[:, 2]], vertex_ids, len(vertices))
    result_normals /= np.maximum(np.linalg.norm(result_normals, axis=1, keepdims=True), 1e-6)
    faces = vertex_ids[corner_ids].reshape(-1, 3)
    valid = (faces[:, 0] != faces[:, 1]) & (faces[:, 1] != faces[:, 2]) & (faces[:, 0] != faces[:, 2])
    faces = faces[valid]
    _, dedup = np.unique(np.sort(faces, axis=1), axis=0, return_index=True)
    faces = faces[np.sort(dedup)]
    used_verts, faces = np.unique(faces, return_inverse=True)
    retained = center[vertices[used_verts, 0]]
    return close_neckline(retained, result_normals[used_verts], result_uv[used_verts], faces.reshape(-1, 3))


def close_neckline(positions, normals, uv, faces):
    edge = positions[(positions[:, 1] > NECKLINE - .010) & (abs(positions[:, 0]) < .067)]
    center = edge.mean(0)
    center[1] = NECKLINE - .001
    offset = edge - center
    direction = np.arctan2(offset[:, 2], offset[:, 0])
    radius = np.hypot(offset[:, 0], offset[:, 2])
    ring = []
    for angle in np.linspace(-np.pi, np.pi, 20, endpoint=False):
        difference = abs(np.angle(np.exp(1j * (direction - angle))))
        candidate = radius[difference < .28]
        extent = np.percentile(candidate, 73) if len(candidate) else np.median(radius)
        ring.append(center + [np.cos(angle) * extent, 0, np.sin(angle) * extent])
    first = len(positions)
    cap = [(first, first + 1 + (i + 1) % len(ring), first + 1 + i) for i in range(len(ring))]
    return (np.vstack((positions, center, ring)), np.vstack((normals, np.tile([0, 1, 0], (len(ring) + 1, 1)))),
            np.vstack((uv, np.tile([.30, .61], (len(ring) + 1, 1)))), np.vstack((faces, cap)))


def smooth(v, low, high):
    t = np.clip((v - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def bind(positions):
    joints = [(0, .508, -.012), (0, .749, -.008)]
    for side in (-1, 1):
        joints.extend([(side * .103, .778, -.012), (side * .211, .737, -.021),
                       (side * .323, .723, -.022)])
    for side in (-1, 1):
        joints.extend([(side * .053, .485, -.014), (side * .065, .276, -.013),
                       (side * .062, .059, -.045)])
    for side in (-1, 1):
        joints.extend((DIGITS[:, :2] * [side, 1, 1]).reshape(-1, 3))
    x, y, z = positions.T
    extent = np.abs(x)
    mirrored = np.column_stack((extent, y, z))
    offset_along = []
    distances = []
    for base, hinge, tip in DIGITS:
        upper = hinge - base
        lower = tip - hinge
        first = (mirrored - base) @ upper / (upper @ upper)
        second = (mirrored - hinge) @ lower / (lower @ lower)
        near_upper = base + np.clip(first, 0, 1)[:, None] * upper
        near_lower = hinge + np.clip(second, 0, 1)[:, None] * lower
        to_upper = np.linalg.norm(mirrored - near_upper, axis=1)
        to_lower = np.linalg.norm(mirrored - near_lower, axis=1)
        offset_along.append(np.where(to_upper < to_lower, first, 1 + second))
        distances.append(np.minimum(to_upper, to_lower))
    digit_owner = np.argmin(distances, axis=0)
    weights = np.zeros((len(positions), len(joints)))
    arm = smooth(extent, .083, .158) * smooth(y, .604, .665)
    legs = (1 - smooth(y, .453, .535)) * (1 - arm)
    chest = smooth(y, .555, .710) * (1 - arm - legs)
    weights[:, 0] = 1 - arm - legs - chest
    weights[:, 1] = chest
    elbow = smooth(extent, .178, .245)
    wrist = smooth(extent, .301, .340)
    knee = 1 - smooth(y, .238, .312)
    sole = 1 - smooth(y, .045, .093)
    for side, i in ((-1, 0), (1, 1)):
        region = x * side >= 0 if side > 0 else x < 0
        owned_arm = arm * region
        owned_leg = legs * region
        arm_start = 2 + i * 3
        leg_start = 8 + i * 3
        digit_start = 14 + i * 10
        weights[:, arm_start:arm_start + 3] = np.column_stack(
            (owned_arm * (1 - elbow), owned_arm * (elbow - wrist), owned_arm * wrist))
        for digit, along in enumerate(offset_along):
            influence = owned_arm * wrist * smooth(along, -.20, .34) * (digit_owner == digit)
            distal = influence * smooth(along, .68, 1.28)
            weights[:, arm_start + 2] -= influence
            weights[:, digit_start + digit * 2] = influence - distal
            weights[:, digit_start + digit * 2 + 1] = distal
        weights[:, leg_start:leg_start + 3] = np.column_stack(
            (owned_leg * (1 - knee), owned_leg * (knee - sole), owned_leg * sole))
    order = np.argsort(-weights, axis=1)[:, :4]
    selected = np.take_along_axis(weights, order, axis=1)
    pads = []
    for side_index, side in enumerate((-1, 1)):
        for digit, tip in enumerate(DIGITS[:, 2]):
            distal = 15 + side_index * 10 + digit * 2
            candidates = np.flatnonzero(weights[:, distal] > .99)
            distances = np.linalg.norm(positions[candidates] - tip * [side, 1, 1], axis=1)
            pads.append(candidates[np.argmin(distances)])
    return np.asarray(joints) * HEIGHT, pads, order, selected / selected.sum(1, keepdims=True)


def write_skin(positions, normals, uv, faces):
    bones, pads, order, weights = bind(positions)
    records = np.empty(len(positions), dtype=[("surface", "<f4", 8), ("bones", "u1", 4), ("weights", "<f4", 4)])
    records["surface"] = np.column_stack((positions * HEIGHT, normals, uv))
    records["bones"] = order
    records["weights"] = weights
    with (OUTPUT / "WomanBody.bytes").open("wb") as export:
        export.write(struct.pack("<4sIII", b"POV2", len(bones), len(records), faces.size))
        export.write(np.asarray(bones, dtype="<f4").tobytes())
        export.write(np.asarray(pads, dtype="<i4").tobytes())
        export.write(records.tobytes())
        export.write(np.asarray(faces, dtype="<i4").tobytes())


def write_textures(bundle, uv, faces):
    size = 2048
    mask = Image.new("L", (size, size))
    draw = ImageDraw.Draw(mask)
    points = np.rint(np.column_stack((uv[:, 0], 1 - uv[:, 1])) * (size - 1)).tolist()
    for face in faces.tolist():
        draw.polygon([tuple(points[index]) for index in face], fill=255)
    mask = mask.filter(ImageFilter.MaxFilter(9))
    with ZipFile(bundle) as archive:
        for source, dest, fill in (("basecolor", "WomanColor", (35, 35, 35)),
                                   ("normal", "WomanNormal", (128, 128, 255))):
            raw = archive.read(f"Woman_01.fbm/Woman_01_{source}.jpg")
            with Image.open(io.BytesIO(raw)) as image:
                image = image.convert("RGB").resize((size, size), Image.Resampling.LANCZOS)
                clipped = Image.composite(image, Image.new("RGB", image.size, fill), mask)
                clipped.save(OUTPUT / (dest + ".jpg"), quality=91, optimize=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    args = parser.parse_args()
    OUTPUT.mkdir(parents=True, exist_ok=True)
    positions, normals, uv, faces = reduce_mesh(*read_obj(args.source / "Woman_01.obj"))
    if not (positions[:, 1].max() <= NECKLINE and 10_000 < len(faces) < 70_000):
        raise ValueError("Unexpected vertex reduction or untrimmed head")
    write_skin(positions, normals, uv, faces)
    write_textures(args.source / "Woman_01.fbm.zip", uv, faces)
    print(f"Headless player model  {len(positions):,} vertices  {len(faces):,} triangles")


if __name__ == "__main__":
    main()
