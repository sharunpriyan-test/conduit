"""Assemble the fitted pipe runs from the supplied Modular Pipes glTF and textures."""

from argparse import ArgumentParser
from io import BytesIO
from math import sqrt
from pathlib import Path
from zipfile import ZipFile
import json
import struct

from PIL import Image, ImageOps


OUTPUT = Path(__file__).resolve().parents[1] / "Assets/TheVent/Resources/Vent/Pipes"
TYPES = {5123: "H", 5125: "I", 5126: "f"}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


class PipeKit:
    def __init__(self, archive):
        self.gltf = json.loads(archive.read("modular_pipes_1k.gltf"))
        self.data = archive.read("modular_pipes.bin")
        self.parts = {node["name"]: node["mesh"] for node in self.gltf["nodes"] if "mesh" in node}

    def read(self, index):
        accessor = self.gltf["accessors"][index]
        view = self.gltf["bufferViews"][accessor["bufferView"]]
        item = struct.Struct("<" + TYPES[accessor["componentType"]] * WIDTHS[accessor["type"]])
        offset = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
        stride = view.get("byteStride", item.size)
        return [item.unpack_from(self.data, offset + stride * row) for row in range(accessor["count"])]

    def part(self, name, surface):
        mesh = self.gltf["meshes"][self.parts[f"pipe_{name}_{surface}"]]
        primitive, = mesh["primitives"]
        material = self.gltf["materials"][primitive["material"]]["name"]
        if material != f"modular_pipes_{surface}" or primitive.get("mode", 4) != 4:
            raise ValueError(f"Unexpected mesh format for {name}: {material}")
        attributes = primitive["attributes"]
        return (self.read(attributes["POSITION"]), self.read(attributes["NORMAL"]),
                self.read(attributes["TEXCOORD_0"]), self.read(primitive["indices"]))


class PipeAssembly:
    def __init__(self, kit, surface):
        self.kit = kit
        self.surface = surface
        self.vertices = []
        self.indices = []

    def add(self, name, axes, offset, scale=(1, 1, 1)):
        positions, normals, uv, indices = self.kit.part(name, self.surface)
        start = len(self.vertices)

        def orient(vector):
            # Reflect the glTF Z axis for Unity, then rotate the part into the run.
            unity = vector[0], vector[1], -vector[2]
            return tuple(unity[abs(axis) - 1] * (1 if axis > 0 else -1) for axis in axes)

        for point, normal, (u, v) in zip(positions, normals, uv, strict=True):
            world = tuple(value * factor + origin for value, factor, origin in zip(orient(point), scale, offset))
            transformed = tuple(value / factor for value, factor in zip(orient(normal), scale))
            length = sqrt(sum(value * value for value in transformed))
            self.vertices.append((*world, *(value / length for value in transformed), u, 1 - v))

        for i in range(0, len(indices), 3):
            for corner in (i, i + 2, i + 1):
                self.indices.append(start + indices[corner][0])

    def save(self, name, output):
        with (output / f"{name}.bytes").open("wb") as stream:
            stream.write(struct.pack("<3i", 1, len(self.vertices), len(self.indices)))
            for vertex in self.vertices:
                stream.write(struct.pack("<8f", *vertex))
            stream.write(struct.pack(f"<{len(self.indices)}i", *self.indices))
        print(f"{name} | {len(self.vertices):,} vertices | {len(self.indices) // 3:,} triangles")


def build_pipes(kit, output):
    conduit = PipeAssembly(kit, "metal")
    diameter_scale = .62
    elbow = .1 * diameter_scale
    for start in (0, 2, 4):
        conduit.add("thin_200cm", (2, 3, 1), (0, 0, start), (diameter_scale, diameter_scale, 1))
        conduit.add("thin_support", (-3, 2, 1), (-elbow, 0, start + 1), (diameter_scale,) * 3)
    conduit.save("DuctConduit", output)

    end = PipeAssembly(kit, "metal")
    end.add("thin_turn_short", (2, 3, 1), (-elbow, 0, 0), (diameter_scale,) * 3)
    end.save("DuctConduitEnd", output)

def build_surfaces(archive, output):
    for surface in ("metal",):
        def read_texture(name):
            member = f"textures/modular_pipes_{surface}_{name}_1k.png"
            return Image.open(BytesIO(archive.read(member))).convert("RGB")

        prefix = surface.capitalize()
        read_texture("diff").save(output / f"{prefix}Color.png", optimize=True)
        read_texture("nor_gl").save(output / f"{prefix}Normal.png", optimize=True)
        ao, roughness, metallic = read_texture("arm").split()
        smoothness = ImageOps.invert(roughness)
        Image.merge("RGBA", (metallic, ao, metallic, smoothness)).save(output / f"{prefix}Surface.png", optimize=True)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    with ZipFile(args.archive) as archive:
        build_pipes(PipeKit(archive), args.output)
        build_surfaces(archive, args.output)

