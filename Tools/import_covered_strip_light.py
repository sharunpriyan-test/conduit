"""Fit variant G of the supplied Mounted Fluorescent Lights ZIP to a 55 cm housing."""

from argparse import ArgumentParser
from io import BytesIO
from math import copysign, sqrt
from pathlib import Path
from zipfile import ZipFile
import json
import struct

from PIL import Image


OUTPUT = Path(__file__).resolve().parents[1] / "Assets/TheVent/Resources/Vent"
LENGTH = .55
END_CAP = .062
TYPES = {5123: "H", 5125: "I", 5126: "f"}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


def import_fixture(archive, output):
    document = json.loads(archive.read("mounted_fluorescent_lights_1k.gltf"))
    data = archive.read(document["buffers"][0]["uri"])
    node = next(node for node in document["nodes"] if node["name"] == "mounted_fluorescent_lights_g")
    parts = document["meshes"][node["mesh"]]["primitives"]

    def read(index):
        accessor = document["accessors"][index]
        view = document["bufferViews"][accessor["bufferView"]]
        item = struct.Struct("<" + TYPES[accessor["componentType"]] * WIDTHS[accessor["type"]])
        offset = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
        stride = view.get("byteStride", item.size)
        return [item.unpack_from(data, offset + stride * row) for row in range(accessor["count"])]

    points = [v for part in parts for v in read(part["attributes"]["POSITION"])]
    left = min(v[0] for v in points)
    right = max(v[0] for v in points)
    center = (left + right) * .5
    inner = (right - left) * .5 - END_CAP
    fitted_inner = LENGTH * .5 - END_CAP
    span_scale = fitted_inner / inner

    vertices, indices = [], []
    for part in parts:
        start = len(vertices)
        attributes = part["attributes"]
        for (x, y, z), (nx, ny, nz), (u, v) in zip(
            read(attributes["POSITION"]), read(attributes["NORMAL"]), read(attributes["TEXCOORD_0"]), strict=True
        ):
            distance = abs(x - center)
            if distance <= inner:
                fitted_x = distance * span_scale
                nx /= span_scale
            else:
                fitted_x = fitted_inner + distance - inner
            normal_length = sqrt(nx * nx + ny * ny + nz * nz)
            vertices.append((copysign(fitted_x, x - center), y, -z, nx / normal_length,
                             ny / normal_length, -nz / normal_length, u, 1 - v))
        triangles = read(part["indices"])
        for i in range(0, len(triangles), 3):
            indices.extend(start + triangles[corner][0] for corner in (i, i + 2, i + 1))

    with (output / "CoveredStripLight.bytes").open("wb") as stream:
        stream.write(struct.pack("<3i", 1, len(vertices), len(indices)))
        for vertex in vertices:
            stream.write(struct.pack("<8f", *vertex))
        stream.write(struct.pack(f"<{len(indices)}i", *indices))

    def texture(kind):
        member = f"textures/mounted_fluorescent_lights_{kind}_1k.png"
        return Image.open(BytesIO(archive.read(member)))

    atlas = texture("diff").convert("RGBA")
    atlas.putalpha(texture("emission").convert("L"))
    atlas.save(output / "CoveredStripLightAtlas.png", optimize=True)
    print(f"Covered strip G | {LENGTH:.2f} m | {len(indices) // 3} triangles")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    with ZipFile(args.archive) as archive:
        import_fixture(archive, args.output)
