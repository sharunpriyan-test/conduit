"""Import the selected Poly Haven glTF meshes and textures from the supplied ZIPs."""

import argparse
from collections import defaultdict
import json
import math
import struct
import zipfile
from pathlib import Path


def read_accessor(gltf, buffer, index):
    accessor = gltf["accessors"][index]
    view = gltf["bufferViews"][accessor["bufferView"]]
    count = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[accessor["type"]]
    code = {5126: "f", 5125: "I", 5123: "H"}[accessor["componentType"]]
    row = struct.Struct("<" + code * count)
    start = accessor.get("byteOffset", 0) + view.get("byteOffset", 0)
    stride = view.get("byteStride", row.size)
    return [row.unpack_from(buffer, start + i * stride) for i in range(accessor["count"])]


def mesh_components(keys, indices):
    """Find connected components across split UV and normal vertices."""
    links = defaultdict(set)
    for a, b, c in (indices[i : i + 3] for i in range(0, len(indices), 3)):
        points = (keys[a], keys[b], keys[c])
        for key in points:
            links[key].update(points)
    visited = set()
    for key in links:
        if key in visited:
            continue
        component = {key}
        stack = [key]
        while stack:
            point = stack.pop()
            for neighbor in links[point] - component:
                component.add(neighbor)
                stack.append(neighbor)
        visited.update(component)
        yield component


def fan_partition(positions, indices):
    """The blade assembly is the narrow component inside the fan ring."""
    keys = [tuple(round(value, 5) for value in position) for position in positions]
    for component in mesh_components(keys, indices):
        if min(z for x, y, z in component) > .03 and max(z for x, y, z in component) < .10:
            if max(math.hypot(x, y) for x, y, z in component) < .24:
                return {i for i, point in enumerate(keys) if point in component}
    raise ValueError("The fan rotor could not be identified")


def split_triangles(indices, selected):
    groups = ([], [])
    for i in range(0, len(indices), 3):
        triangle = indices[i : i + 3]
        groups[0 if triangle[0] in selected else 1].extend(triangle)
    return groups


def write_mesh(gltf, source, suffix, path, interior=False, fan_part=None, elbow=False):
    node = next(node for node in gltf["nodes"] if node["name"].endswith(suffix))
    primitives = gltf["meshes"][node["mesh"]]["primitives"]
    with path.open("wb") as stream:
        stream.write(struct.pack("<i", len(primitives) + elbow))
        for layer, primitive in enumerate(primitives):
            attributes = primitive["attributes"]
            positions = read_accessor(gltf, source, attributes["POSITION"])
            normals = read_accessor(gltf, source, attributes["NORMAL"])
            uvs = read_accessor(gltf, source, attributes["TEXCOORD_0"])
            indices = [row[0] for row in read_accessor(gltf, source, primitive["indices"])]
            if fan_part is not None:
                rotor = fan_partition(positions, indices)
                indices = split_triangles(indices, rotor)[0 if fan_part == "rotor" else 1]
            if elbow:
                keys = [tuple(round(value, 5) for value in position) for position in positions]
                shell = max(mesh_components(keys, indices), key=len)
                shell_indices, fittings = split_triangles(indices, {i for i, key in enumerate(keys) if key in shell})
                write_surface(stream, positions, normals, uvs, shell_indices, inward=True)
                write_surface(stream, positions, normals, uvs, fittings, inward=False)
            else:
                write_surface(stream, positions, normals, uvs, indices, inward=interior and layer == 0)


def write_surface(stream, positions, normals, uvs, indices, inward):
    used = sorted(set(indices))
    remap = {old: new for new, old in enumerate(used)}
    stream.write(struct.pack("<ii", len(used), len(indices)))
    for index in used:
        position, normal, uv = positions[index], normals[index], uvs[index]
        if inward:
            normal = tuple(-value for value in normal)
        stream.write(struct.pack("<8f", *position, *normal, uv[0], 1 - uv[1]))
    for i in range(0, len(indices), 3):
        a, b, c = (remap[index] for index in indices[i : i + 3])
        stream.write(struct.pack("<3i", a, c, b) if inward else struct.pack("<3i", a, b, c))


def import_pack(path, meshes, textures, output):
    with zipfile.ZipFile(path) as archive:
        gltf_path = next(name for name in archive.namelist() if name.endswith(".gltf"))
        gltf = json.loads(archive.read(gltf_path))
        source = archive.read(gltf["buffers"][0]["uri"])
        for suffix, name, settings in meshes:
            write_mesh(gltf, source, suffix, output / f"{name}.bytes", **settings)
        for suffix, name in textures.items():
            member = next(name for name in archive.namelist() if name.endswith(suffix))
            (output / f"{name}.png").write_bytes(archive.read(member))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("rectangular", type=Path)
    parser.add_argument("circular", type=Path)
    parser.add_argument("--textures-only", action="store_true",
                        help="Refresh Poly Haven textures without replacing the fitted kit meshes.")
    args = parser.parse_args()
    output = Path(__file__).resolve().parents[1] / "Assets/TheVent/Resources/Vent"
    output.mkdir(parents=True, exist_ok=True)
    rectangular_models = [] if args.textures_only else [
        ("tripple_01", "Duct", {"interior": True}),
        ("bend_02", "DuctBend", {"elbow": True}),
        ("vent_closed_01", "Grille", {}),
    ]
    circular_models = [] if args.textures_only else [
        ("circular_fan", "Fan", {"fan_part": "housing"}),
        ("circular_fan", "FanRotor", {"fan_part": "rotor"}),
    ]
    import_pack(args.rectangular, rectangular_models, {
        "parts02_diff_2k.png": "DuctWalls",
        "parts01_diff_2k.png": "DuctTrim",
    }, output)
    import_pack(args.circular, circular_models, {"01_diff_2k.png": "FanMetal"}, output)
