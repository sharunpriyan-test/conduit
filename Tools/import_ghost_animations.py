"""Convert the ClassicFemaleGhost UE5.2 Sequencer tracks to Ada's joint samples.

The archive contains the same named takes for two rigs. This uses the UE4
mannequin variant and exports animation samples only. No mesh is read.
"""

import argparse
from pathlib import Path, PurePosixPath
import struct
from zipfile import ZipFile

import numpy as np


PREFIX = "ClassicFemaleGhost_"
RIG_PATH = "/AnimSequence/UE4/"
TICKS_PER_METER = 4096
BODY_SCALE = .0068
PARENTS = {
    "root": None, "pelvis": "root", "spine_01": "pelvis",
    "spine_02": "spine_01", "spine_03": "spine_02", "neck_01": "spine_03", "head": "neck_01",
}
for side in ("l", "r"):
    parent = "spine_03"
    for joint in ("clavicle", "upperarm", "lowerarm", "hand", "middle_01"):
        child = f"{joint}_{side}"
        PARENTS[child] = parent
        parent = child
    parent = "pelvis"
    for joint in ("thigh", "calf", "foot", "ball"):
        child = f"{joint}_{side}"
        PARENTS[child] = parent
        parent = child

CENTER = ("pelvis", "spine_02", "spine_03", "neck_01", "head")
LIMBS = tuple(f"{bone}_{side}" for chain in (("upperarm", "lowerarm", "hand", "middle_01"),
                                            ("thigh", "calf", "foot", "ball"))
              for side in ("l", "r") for bone in chain)


def uint(data, offset):
    return struct.unpack_from("<I", data, offset)[0]


def name_table(data):
    if data[:4] != b"\xc1\x83\x2a\x9e" or b"++UE5+Release-5.2" not in data[:560]:
        raise ValueError("Expected the bundle's little-endian Unreal 5.2 assets")
    package_name_length = uint(data, 212)
    count, offset = struct.unpack_from("<II", data, 220 + package_name_length)
    names = []
    for _ in range(count):
        length = uint(data, offset)
        if not 0 < length < 2048:
            raise ValueError("Unsupported name entry")
        names.append(data[offset + 4:offset + 3 + length].decode("ascii"))
        offset += 8 + length
    return names


def channel(data, at, end):
    width, count = struct.unpack_from("<II", data, at + 2)
    if width != 4 or count > 12000:
        raise ValueError("Invalid animation time array")
    values_at = at + 10 + width * count
    stride, values = struct.unpack_from("<II", data, values_at)
    if stride != 28 or count != values or values_at + 8 + values * stride + 20 != end:
        raise ValueError("Invalid animation key array")
    tick_at = values_at + 8 + values * stride
    default, _, numerator, denominator = struct.unpack_from("<fIII", data, tick_at)
    if not 0 < numerator <= 120000 or not 0 < denominator <= 1001:
        raise ValueError("Invalid animation tick rate")
    times = np.frombuffer(data, dtype="<i4", count=count, offset=at + 10).copy()
    keys = np.ndarray((count,), dtype="<f4", buffer=data, offset=values_at + 8, strides=(stride,)).copy()
    if not np.all(np.isfinite(keys)) or not np.isfinite(default) or np.any(np.diff(times) <= 0):
        raise ValueError("Invalid transform channel values")
    return times * (denominator / numerator), keys, default


def read_tracks(data):
    names = name_table(data)
    index = {name: i for i, name in enumerate(names)}
    tag = struct.pack("<4I", index["TransformParameterNamesAndCurves"], 0, index["ArrayProperty"], 0)
    at = data.index(tag, uint(data, 208))
    array_at = at + 33
    count = uint(data, array_at)
    inner = array_at + 4
    if names[uint(data, inner + 8)] != "StructProperty" or names[uint(data, inner + 24)] != "TransformParameterNameAndCurves":
        raise ValueError("Missing transform curve array")
    at = inner + 49
    end = at + uint(data, inner + 16)
    tracks = {}
    for _ in range(count):
        if names[uint(data, at)] != "ParameterName" or names[uint(data, at + 8)] != "NameProperty":
            raise ValueError("Expected a named control")
        name = names[uint(data, at + 25)].removesuffix("_CONTROL")
        at += 33
        axes = {}
        while names[uint(data, at)] != "None":
            key = names[uint(data, at)]
            axis = uint(data, at + 20)
            data_at = at + 49
            next_at = data_at + uint(data, at + 16)
            if next_at > end or key not in ("Translation", "Rotation", "Scale") or axis > 2:
                raise ValueError("Unexpected nested transform property")
            if name in PARENTS:
                if names[uint(data, at + 24)] != "MovieSceneFloatChannel":
                    raise ValueError("Unsupported transform curve type")
                axes[key, axis] = channel(data, data_at, next_at)
            at = next_at
        at += 8
        if name in PARENTS:
            tracks[name] = axes
    if at != end or tracks.keys() != PARENTS.keys() or any(len(axes) != 9 for axes in tracks.values()):
        raise ValueError(f"Incomplete mannequin tracks: {PARENTS.keys() - tracks.keys()}")
    duration_tag = struct.pack("<4I", index["SequenceLength"], 0, index["FloatProperty"], 0)
    duration_at = data.index(duration_tag, uint(data, 208))
    duration = struct.unpack_from("<f", data, duration_at + 25)[0]
    if not 0 < duration < 120:
        raise ValueError("Invalid clip length")
    return duration, tracks


def euler_matrices(angles):
    # FRotator stores roll, pitch, yaw around X, Y, Z respectively.
    roll, pitch, yaw = (angles * np.deg2rad([-1, -1, 1])).T
    x, y, z = np.cos(roll), np.cos(pitch), np.cos(yaw)
    a, b, c = np.sin(roll), np.sin(pitch), np.sin(yaw)
    return np.stack((z*y, z*b*a-c*x, z*b*x+c*a,
                     c*y, c*b*a+z*x, c*b*x-z*a,
                     -b, y*a, y*x), axis=1).reshape(-1, 3, 3)


def sample_rig(tracks, times):
    positions, rotations = {}, {}
    for name, parent in PARENTS.items():
        def sample(kind):
            axes = []
            for axis in range(3):
                ticks, values, default = tracks[name][kind, axis]
                axes.append(np.interp(times, ticks, values) if len(ticks) else np.full(len(times), default))
            return np.stack(axes, axis=1)

        translation = sample("Translation")
        rotation = euler_matrices(sample("Rotation"))
        if parent is None:
            # Unity owns path and distance. The animated root still supplies orientation.
            positions[name] = np.zeros_like(translation)
            rotations[name] = rotation
        else:
            positions[name] = positions[parent] + np.einsum("fij,fj->fi", rotations[parent], translation)
            rotations[name] = rotations[parent] @ rotation
    return positions, rotations["head"]


def mine_archive(archive):
    sequences = {}
    with ZipFile(archive) as bundle:
        for member in bundle.infolist():
            name = PurePosixPath(member.filename).stem
            if RIG_PATH not in member.filename or not member.filename.endswith(".uasset") or not name.startswith(PREFIX):
                continue
            short_name = name[len(PREFIX):]
            if short_name in sequences:
                raise ValueError(f"Duplicate animation {short_name}")
            try:
                sequences[short_name] = read_tracks(bundle.read(member))
            except (ValueError, KeyError, IndexError, struct.error) as error:
                raise ValueError(f"{short_name}: {error}") from error
    if len(sequences) != 139:
        raise ValueError(f"Expected 139 unique sequences, got {len(sequences)}")
    return sequences


def save_library(archive, target):
    clips = mine_archive(archive)
    _, idle = clips["Idle"]
    _, reference_rotation = sample_rig(idle, np.array([0.0]))
    head_axes = reference_rotation[0].T @ np.array([[0., 0.], [1., 0.], [0., 1.]])
    target.parent.mkdir(parents=True, exist_ok=True)
    buffer = bytearray(struct.pack("<4sH", b"AGM1", len(clips)))
    for name, (duration, tracks) in sorted(clips.items()):
        frames = max(2, round(duration * 30) + 1)
        position, head_rotation = sample_rig(tracks, np.linspace(0, duration, frames))
        face, up = (head_rotation @ head_axes).transpose(2, 0, 1)
        ordered = [*(position[joint] * BODY_SCALE for joint in CENTER), face, up,
                   *(position[joint] * BODY_SCALE for joint in LIMBS)]
        # This mannequin faces +Y with -X to its right. Unity uses +Z and +X.
        pose = np.stack(ordered, axis=1)[:, :, (0, 2, 1)] * (-1, 1, 1)
        scaled = np.rint(pose * TICKS_PER_METER)
        if not np.all(np.isfinite(scaled)) or np.max(np.abs(scaled)) > 32767:
            raise ValueError(f"{name}: pose outside the library's coordinate range")
        tag = name.encode("ascii")
        buffer.extend(struct.pack("<B", len(tag)) + tag)
        buffer.extend(struct.pack("<fH", duration, frames))
        buffer.extend(scaled.astype("<i2").tobytes())
    target.write_bytes(buffer)
    print(f"Converted {len(clips)} animation sequences into {target} ({len(buffer):,} bytes)")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--output", type=Path, default=Path(__file__).resolve().parents[1]
                        / "Assets/TheVent/Resources/Vent/AdaMotion.bytes")
    arguments = parser.parse_args()
    save_library(arguments.archive, arguments.output)
