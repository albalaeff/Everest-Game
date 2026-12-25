"""A white cotton glove on a real hand: the climbers' scanned hand opened flat, knitted over and
rigged.

The scan's fingers are half shut and torn at the webs. They are opened first, so that a raised
palm, which is what everybody looks at, is the pose the skin was made for.
"""

import math

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

FINGERS = ("thumb", "index", "middle", "ring", "pinky")
# How far each joint of the scan is bent, in degrees, and how far the finger leans off the middle
# one.
OPEN = {
    "thumb": ((-4, 4, -4), 9),
    "index": ((-5, -28, -18), 4.5),
    "middle": ((-4, -32, -20), 0),
    "ring": ((-4, -34, -22), -4),
    "pinky": ((-6, -30, -18), -9),
}


def _only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def _apply(obj, kind, **options):
    _only(obj)
    mod = obj.modifiers.new(kind, kind)
    for key, value in options.items():
        setattr(mod, key, value)
    bpy.ops.object.modifier_apply(modifier=mod.name)


def load(path):
    """The scan as (points, triangles, weights by joint, joint heads), opened. Fingers along +z,
    palm to -y, thumb at +x.
    """
    bpy.ops.import_scene.gltf(filepath=path)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    skin = next(o for o in bpy.data.objects if o.type == "MESH" and len(o.data.vertices) > 1000)
    heads = {b.name: np.array(b.head_local) for b in arm.data.bones}
    # Open it joint by joint, from the knuckle out.
    moved = {name: Matrix.Identity(4) for name in heads}
    for finger in FINGERS:
        (bends, lean), so_far = OPEN[finger], Matrix.Identity(4)
        for k in range(3):
            here, there = heads[f"{finger}{k + 1}"], heads[f"{finger}{k + 2}"]
            along = Vector(there - here).normalized()
            hinge = _hinge(finger, along)
            turn = Quaternion(hinge, math.radians(bends[k]))
            if k == 0:
                turn = Quaternion(Vector((0, 1, 0)), math.radians(lean)) @ turn
            at = Vector(here)
            so_far = (
                so_far
                @ Matrix.Translation(at)
                @ turn.to_matrix().to_4x4()
                @ Matrix.Translation(-at)
            )
            moved[f"{finger}{k + 1}"] = so_far.copy()
        moved[f"{finger}4"] = so_far.copy()
    mesh = skin.data
    names = [g.name for g in skin.vertex_groups]
    p = np.array([v.co for v in mesh.vertices])
    w = np.zeros((len(p), len(names)))
    for v in mesh.vertices:
        for g in v.groups:
            w[v.index, g.group] = g.weight
    w /= w.sum(1, keepdims=True)
    q = np.zeros_like(p)
    one = np.concatenate([p, np.ones((len(p), 1))], 1)
    for j, name in enumerate(names):
        q += w[:, j : j + 1] * (one @ np.array(moved.get(name, Matrix.Identity(4))).T)[:, :3]
    joints = {}
    for name, head in heads.items():
        # A joint is carried by the one before it.
        finger, k = name[:-1], name[-1]
        before = (
            moved[finger + str(int(k) - 1)] if k.isdigit() and int(k) > 1 else Matrix.Identity(4)
        )
        joints[name] = np.array(before @ Vector(head))
    mesh.vertices.foreach_set("co", q.astype(np.float32).ravel())
    mesh.update()
    skin.parent = None
    skin.modifiers.clear()
    for name in ("Icosphere", arm.name):
        bpy.data.objects.remove(bpy.data.objects[name])
    return skin, joints, names


def _hinge(finger, along):
    """What a finger bends round, so that a positive turn shuts it: across the finger, in the plane
    of the palm.
    """
    if finger == "thumb":
        # The thumb shuts across the palm, towards the little finger.
        side = Vector((-0.45, -0.89, 0)).normalized()
        return along.cross(side).normalized()
    return Vector((1, 0, 0))


def glove(path, faces=4600, thick=0.0011):
    """Knit a glove over it: one closed skin, a little thicker than the hand, with the weights of
    the scan.
    """
    skin, joints, names = load(path)
    bare = skin.copy()
    bare.data = skin.data.copy()
    bpy.context.collection.objects.link(bare)
    _apply(skin, "WELD", merge_threshold=0.0004)
    _apply(skin, "SOLIDIFY", thickness=0.004, offset=-1)
    _apply(skin, "REMESH", mode="VOXEL", voxel_size=0.0011, adaptivity=0)
    _apply(skin, "SMOOTH", factor=0.5, iterations=7)
    _apply(skin, "DISPLACE", strength=thick, mid_level=0)
    # The inside of the shell is a skin of its own: only the outer one is kept.
    _only(skin)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.separate(type="LOOSE")
    bpy.ops.object.mode_set(mode="OBJECT")
    parts = sorted(bpy.context.selected_objects, key=lambda o: -max(o.dimensions))
    outer = parts[0]
    for o in parts[1:]:
        bpy.data.objects.remove(o)
    _apply(
        outer,
        "DECIMATE",
        ratio=min(1, faces / sum(len(f.vertices) - 2 for f in outer.data.polygons)),
    )
    _only(outer)
    return outer, bare, joints, names
