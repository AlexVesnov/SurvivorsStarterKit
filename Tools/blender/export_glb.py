"""Export bandit GLB (4 Mixamo clips) + pistol GLB, compute grip offset.
Also round-trip reimport to verify clips and hierarchy."""
import bpy
import math
import mathutils
from mathutils import Matrix, Vector

BASE = "C:/Users/Alex Vesnov/Documents/kimi/Workspaces/Superhero survivors/SurvivorsStarterKit/Objects/Models"
OUT_BANDIT = BASE + "/Enemies/Bandits/bandit_gunner.glb"
OUT_PISTOL = BASE + "/Enemies/Props/wpn_bandit_pistol.glb"

bpy.ops.wm.read_factory_settings(use_empty=True)

# --- bandit with skin ---
bpy.ops.import_scene.fbx(filepath=BASE + "/Enemies/Bandits/Pistol Run middle.fbx")
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
bandit = next(o for o in bpy.data.objects if o.type == 'MESH')
arm.animation_data.action.name = "pistol_run"
for o in list(bpy.data.objects):
    if o.type in ('LIGHT', 'CAMERA'):
        bpy.data.objects.remove(o)

for rel, name in [("Enemies/Bandits/Pistol Strafe left middle.fbx", "pistol_strafe_left"),
                  ("Enemies/Bandits/Pistol Strafe right middle.fbx", "pistol_strafe_right"),
                  ("Enemies/Bandits/Pistol Run Backward Arc middle.fbx", "pistol_run_backward")]:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=BASE + "/" + rel)
    new_objs = [o for o in bpy.data.objects if o not in before]
    new_arm = next(o for o in new_objs if o.type == 'ARMATURE')
    act = new_arm.animation_data.action
    act.name = name
    act.use_fake_user = True
    for o in new_objs:
        bpy.data.objects.remove(o)

# --- pistol: correct reorientation (barrel +Y blender, up +Z), scale, pivot ---
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=BASE + "/Weapons/Pistol/tripo_convert_77d5339b-ef09-4185-90f3-ba100070e611.fbx")
pistol = next(o for o in bpy.data.objects if o.type == 'MESH' and o not in before)
for o in list(bpy.data.objects):
    if o not in before and o != pistol:
        bpy.data.objects.remove(o)
mod = pistol.modifiers.new("dec", 'DECIMATE')
mod.ratio = 0.00035
bpy.context.view_layer.objects.active = pistol
bpy.ops.object.modifier_apply(modifier="dec")
bpy.ops.object.shade_smooth()
pistol.name = "Pistol"

S = 0.225
R2 = Matrix.Rotation(math.radians(-90), 4, 'Z')   # barrel -X -> +Y, up stays +Z
grip_orig = Vector((0.22, 0.0, 0.22))             # grip center in исходной ориентации
t = -(R2.to_3x3() @ (S * grip_orig))
M = Matrix.Translation(t) @ R2
M = M @ Matrix.Diagonal((S, S, S, 1.0))
pistol.data.transform(M)
pistol.matrix_world = Matrix.Identity(4)

# --- export pistol ---
bpy.ops.object.select_all(action='DESELECT')
pistol.select_set(True)
bpy.ops.export_scene.gltf(filepath=OUT_PISTOL, use_selection=True, export_animations=False)
print("pistol exported: tris=%d" % sum(len(p.vertices)-2 for p in pistol.data.polygons))

# --- export bandit (armature+mesh, all actions) ---
bpy.data.objects.remove(pistol)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True)
bandit.select_set(True)
bpy.ops.export_scene.gltf(filepath=OUT_BANDIT, use_selection=True,
                          export_animation_mode='ACTIONS',
                          export_animations=True,
                          export_skins=True,
                          export_yup=True)
print("bandit exported")

# --- grip offset: hand world @ frame1 of pistol_run ---
bpy.context.scene.frame_set(1)
dg = bpy.context.evaluated_depsgraph_get()
ae = arm.evaluated_get(dg)
Hb = ae.matrix_world @ ae.pose.bones["mixamorig:RightHand"].matrix
palm = Hb @ Vector((0, 0.06, 0))
P = Matrix.Translation(palm)
L = Hb.inverted() @ P
loc, rot, scl = L.decompose()
C = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))  # blender -> godot axes
lg = C @ loc
Rg = (C @ rot.to_matrix() @ C.inverted()).to_quaternion()
print("ATTACH godot: pos=(%.4f, %.4f, %.4f) quat=(%.4f, %.4f, %.4f, %.4f) bone_scale=%.4f arm_scale=%s" %
      (lg.x, lg.y, lg.z, Rg.x, Rg.y, Rg.z, Rg.w,
       Hb.to_scale().x, tuple(round(v, 4) for v in arm.scale)))

# --- round-trip: reimport bandit GLB, verify ---
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=OUT_BANDIT)
def walk(o, d=0):
    print("  " * d + "%s [%s]" % (o.name, o.type))
    for c in o.children:
        walk(c, d + 1)
for o in bpy.context.scene.objects:
    if o.parent is None:
        walk(o)
print("GLB animations: %s" % [a.name for a in bpy.data.actions])
print("DONE")
