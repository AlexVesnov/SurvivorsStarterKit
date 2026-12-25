"""Universal enemy GLB builder (Mixamo pipeline 26.10).
Usage: blender.exe -b -P build_enemy_glb.py -- <recipe.json>
Recipe:
{
  "carrier_fbx": "abs path to with-skin FBX (mesh+armature)",
  "carrier_clip_name": "run_5m",          // optional, null = drop carrier clips
  "out": "abs output .glb path",
  "clips": [ {"name": "rifle_run_6m", "file": "Rifle Run 6m.fbx", "loop": true} ],
           // "trim": [f_start, f_end] — обрезка по кадрам исходника (30fps)
  "attach": "rifle_run_6m"                // optional: clip for grip ATTACH print
}
Перенос клипов: если рест-поза скелета носителя совпадает со скелетом
клипа (та же Mixamo-риг) — action переносится напрямую. Если костные
фреймы отличаются (Tripo-риг с повёрнутыми осями костей) — клип
ПЕРЕПЕКАЕТСЯ через constraints (COPY_ROTATION/COPY_LOCATION в world-
пространстве + nla.bake visual keying): корректно для любых конвенций
осей при визуально одинаковых T-позах. Дрейф корня циклов снимается.
"""
import bpy
import json
import math
import os
import sys
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
recipe = json.load(open(argv[0], encoding="utf-8"))
ANIM_DIR = recipe.get("anim_dir", os.path.dirname(recipe["carrier_fbx"]))


def hips_name(arm):
    return "mixamorig:Hips" if "mixamorig:Hips" in arm.data.bones else "mixamorig_Hips"


def iter_fcurves(act):
    """Blender 5.x slotted actions: fcurves live in channelbags."""
    if hasattr(act, "fcurves"):
        yield from act.fcurves
        return
    for slot in act.slots:
        for layer in act.layers:
            for strip in layer.strips:
                cb = strip.channelbag(slot)
                if cb:
                    yield from cb.fcurves


def clean_scene_extras():
    for o in list(bpy.data.objects):
        if o.type in ('LIGHT', 'CAMERA'):
            bpy.data.objects.remove(o)


def same_rest_pose(arm_a, arm_b, hips):
    """Совпадают ли костные фреймы реста (допуск по углу и масштабу)."""
    ba = arm_a.data.bones[hips].matrix_local
    bb = arm_b.data.bones[hips].matrix_local
    ra = (arm_a.matrix_world.to_3x3() @ ba.to_3x3()).normalized()
    rb = (arm_b.matrix_world.to_3x3() @ bb.to_3x3()).normalized()
    diff = (ra.inverted() @ rb).to_euler()
    if max(abs(diff.x), abs(diff.y), abs(diff.z)) > 0.02:
        return False
    sa = arm_a.matrix_world.to_scale().x
    sb = arm_b.matrix_world.to_scale().x
    return abs(sa / sb - 1.0) < 0.02


def world_hips_pos(arm, pb_name, frame):
    bpy.context.scene.frame_set(frame)
    dg = bpy.context.evaluated_depsgraph_get()
    ae = arm.evaluated_get(dg)
    return (ae.matrix_world @ ae.pose.bones[pb_name].matrix).translation.copy()


def reverse_action(act):
    """Зеркалить ключи action во времени (f0+f1-t). Сильный клип бега
    вперёд, развёрнутый, читается как динамичный бег назад — штатные
    Mixamo «Run Backward» для pistol/rifle бэкпедалят и выглядят
    застывшими в игре (баг 26.10). Левый/правый хендлы меняются местами."""
    f0, f1 = float(act.frame_range[0]), float(act.frame_range[1])
    T = f0 + f1
    for fc in iter_fcurves(act):
        data = []
        for kp in fc.keyframe_points:
            data.append((T - kp.co.x, kp.co.y,
                         T - kp.handle_right.x, kp.handle_right.y,
                         T - kp.handle_left.x, kp.handle_left.y,
                         kp.interpolation))
        data.sort(key=lambda d: d[0])
        for i in range(len(fc.keyframe_points) - 1, -1, -1):
            fc.keyframe_points.remove(fc.keyframe_points[i])
        for d in data:
            kp = fc.keyframe_points.insert(d[0], d[1])
            kp.handle_left_type = 'FREE'
            kp.handle_right_type = 'FREE'
            kp.handle_left = (d[2], d[3])
            kp.handle_right = (d[4], d[5])
            kp.interpolation = d[6]
        fc.update()


def trim_action(act, f_start, f_end):
    """Обрезать action до [f_start, f_end] (кадры исходника) и сдвинуть к 1.
    Для длинных «реакций» Mixamo (2+ с): берём только окно удара —
    иначе враг «заморожен» в флинче на всю длину клипа (баг 26.10)."""
    for fc in iter_fcurves(act):
        kps = fc.keyframe_points
        for i in range(len(kps) - 1, -1, -1):
            if kps[i].co.x < f_start or kps[i].co.x > f_end:
                kps.remove(kps[i])
        for kp in kps:
            kp.co.x -= (f_start - 1)
        fc.update()


def gather_quat_curves(act, bone):
    """4 fcurve кватерниона вращения кости (array_index -> fcurve)."""
    path = 'pose.bones["%s"].rotation_quaternion' % bone
    return {fc.array_index: fc for fc in iter_fcurves(act)
            if fc.data_path == path and fc.array_index in (0, 1, 2, 3)}


def steady_bone_in_action(act, bone, q_ref, factor):
    """Гасим размах кости к референс-позе: каждый ключ заменяем
    slerp(ref, key, 1-factor). Ключи 4 каналов должны совпадать по
    времени (Mixamo/bake так и ключат); иначе кость пропускаем."""
    from mathutils import Quaternion
    curves = gather_quat_curves(act, bone)
    if len(curves) != 4:
        print("  STEADY skip %s (curves=%d)" % (bone, len(curves)))
        return False
    k = [curves[0].keyframe_points, curves[1].keyframe_points,
         curves[2].keyframe_points, curves[3].keyframe_points]
    if not (len(k[0]) == len(k[1]) == len(k[2]) == len(k[3])):
        print("  STEADY skip %s (разное число ключей)" % bone)
        return False
    # fcurve-компоненты кватерниона: array_index 0..3 = w,x,y,z
    # (проверено пробником 28.10: pb.rotation_quaternion == idx0..3).
    for i in range(len(k[0])):
        q = Quaternion((k[0][i].co.y, k[1][i].co.y, k[2][i].co.y, k[3][i].co.y))
        qn = q_ref.slerp(q, 1.0 - factor)
        qn.normalize()
        k[0][i].co.y, k[1][i].co.y, k[2][i].co.y, k[3][i].co.y = qn.w, qn.x, qn.y, qn.z
    for fc in curves.values():
        fc.update()
    return True


def apply_steady_arm(recipe, arm):
    """Пост-обработка клипов: левая рука (щит) не размахивает при ходьбе.
    Референс-поза — первый кадр клипа-эталона (ram_idle). Без этого щит,
    прибитый BoneFollower3D к левой кисти, дёргался на ходу (баг 28.10)."""
    spec = recipe.get("steady_arm")
    if not spec:
        return
    from mathutils import Quaternion
    ref_act = bpy.data.actions[spec["ref"]]
    f0 = float(ref_act.frame_range[0])
    factor = float(spec.get("factor", 0.9))
    ref_quats = {}
    for b in spec["bones"]:
        bn = b if b in arm.data.bones else b.replace(":", "_")
        if bn not in arm.data.bones:
            print("  STEADY bone missing: %s" % b)
            continue
        curves = gather_quat_curves(ref_act, bn)
        if len(curves) != 4:
            print("  STEADY ref skip %s (curves=%d)" % (bn, len(curves)))
            continue
        ref_quats[bn] = Quaternion((curves[0].evaluate(f0), curves[1].evaluate(f0),
                                    curves[2].evaluate(f0), curves[3].evaluate(f0)))
    for clip in spec.get("clips", []):
        act = bpy.data.actions.get(clip)
        if act is None:
            continue
        done = sum(1 for bn, qref in ref_quats.items()
                   if steady_bone_in_action(act, bn, qref, factor))
        print("STEADY %s factor=%.2f bones=%d/%d" % (clip, factor, done, len(ref_quats)))


def apply_pin_bones(recipe, arm):
    """Полная фиксация позы костей: все quat-ключи кости заменяем
    константой [w,x,y,z] во ВСЕХ клипах (для Crime King: руки сжаты
    в кулаки в заданной позе во всех анимациях)."""
    from mathutils import Quaternion
    spec = recipe.get("pin_bones")
    if not spec:
        return
    for b, q in spec.items():
        bn = b if b in arm.data.bones else b.replace(":", "_")
        if bn not in arm.data.bones:
            print("  PIN bone missing: %s" % b)
            continue
        qpin = Quaternion((q[0], q[1], q[2], q[3]))
        qpin.normalize()
        n = 0
        for act in bpy.data.actions:
            curves = gather_quat_curves(act, bn)
            if len(curves) != 4:
                continue
            for idx in (0, 1, 2, 3):
                fc = curves[idx]
                for kp in fc.keyframe_points:
                    kp.co.y = qpin[idx]
                fc.update()
            n += 1
        print("PIN %s quat=(%.4f, %.4f, %.4f, %.4f) clips=%d" %
              (bn, qpin.w, qpin.x, qpin.y, qpin.z, n))


def apply_pin_from_clip(recipe, arm):
    """Полная фиксация позы костей ПО КЛИПУ-ЭТАЛОНУ (18.12, щитоносцы):
    кватернионы заданных костей сэмплируются из указанного action
    (по умолчанию — средний кадр диапазона) и заменяют все quat-ключи
    этих костей во ВСЕХ клипах. Левая рука держит щит одинаково во всех
    анимациях (ходьба/бег/idle/смерть) — калибровка щита не «плывёт»."""
    from mathutils import Quaternion
    spec = recipe.get("pin_from_clip")
    if not spec:
        return
    ref_act = bpy.data.actions.get(spec["ref"])
    if ref_act is None:
        print("  PIN_FROM_CLIP ref '%s' не найден" % spec["ref"])
        return
    f0, f1 = float(ref_act.frame_range[0]), float(ref_act.frame_range[1])
    f_sample = float(spec.get("frame") or (f0 + f1) / 2.0)
    for b in spec["bones"]:
        bn = b if b in arm.data.bones else b.replace(":", "_")
        if bn not in arm.data.bones:
            print("  PIN_FROM_CLIP bone missing: %s" % b)
            continue
        curves = gather_quat_curves(ref_act, bn)
        if len(curves) != 4:
            print("  PIN_FROM_CLIP ref skip %s (curves=%d)" % (bn, len(curves)))
            continue
        q = Quaternion((curves[0].evaluate(f_sample), curves[1].evaluate(f_sample),
                        curves[2].evaluate(f_sample), curves[3].evaluate(f_sample)))
        q.normalize()
        n = 0
        for act in bpy.data.actions:
            cs = gather_quat_curves(act, bn)
            if len(cs) != 4:
                continue
            for idx in (0, 1, 2, 3):
                fc = cs[idx]
                for kp in fc.keyframe_points:
                    kp.co.y = q[idx]
                fc.update()
            n += 1
        print("PIN_FROM_CLIP %s frame=%.0f quat=(%.5f, %.5f, %.5f, %.5f) clips=%d"
              % (bn, f_sample, q.w, q.x, q.y, q.z, n))


def fix_drift(arm, act):
    """Снять линейный дрейф Hips по XZ у зацикленного клипа (мировой, см)."""
    pb_name = hips_name(arm)
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    if f1 <= f0:
        return 0.0
    bpy.context.scene.frame_start = f0
    bpy.context.scene.frame_end = f1
    arm.animation_data.action = act
    p0 = world_hips_pos(arm, pb_name, f0)
    p1 = world_hips_pos(arm, pb_name, f1)
    d = p1 - p0
    d.y = 0.0  # вертикаль не трогаем (естественный боб)
    if d.length < 0.05:
        return 0.0
    # мир -> basis hips: t_basis = (arm_world_rot_scale @ hips_rest_rot)^-1 @ D
    rest_rot = arm.data.bones[pb_name].matrix_local.to_3x3()
    m = (arm.matrix_world.to_3x3() @ rest_rot).inverted()
    off = m @ d
    path = 'pose.bones["%s"].location' % pb_name
    curves = [fc for fc in iter_fcurves(act) if fc.data_path == path]
    if not curves:
        return 0.0
    for fc in curves:
        axis = fc.array_index
        for kp in fc.keyframe_points:
            u = (kp.co.x - f0) / (f1 - f0)
            kp.co.y -= u * off[axis]
        fc.update()
    return round(d.length * 100, 1)


def transfer_clip(arm, fbx_path, clip_name):
    """Импорт FBX-клипа и перенос action на скелет носителя."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    new_objs = [o for o in bpy.data.objects if o not in before]
    new_arm = next(o for o in new_objs if o.type == 'ARMATURE')
    act_c = new_arm.animation_data.action
    f0, f1 = int(act_c.frame_range[0]), int(act_c.frame_range[1])
    hips = hips_name(arm)

    if same_rest_pose(arm, new_arm, hips):
        # Та же конвенция рига — action ложится напрямую.
        act = act_c
        act.name = clip_name
        act.use_fake_user = True
        for o in new_objs:
            bpy.data.objects.remove(o)
        print("CLIP %s DIRECT" % clip_name)
        return act

    # Разная конвенция осей — ретаргет через constraints + bake.
    for pb in arm.pose.bones:
        if pb.name not in new_arm.pose.bones:
            continue
        cr = pb.constraints.new('COPY_ROTATION')
        cr.target = new_arm
        cr.subtarget = pb.name
        cr.target_space = 'WORLD'
        cr.owner_space = 'WORLD'
    cl = arm.pose.bones[hips].constraints.new('COPY_LOCATION')
    cl.target = new_arm
    cl.subtarget = hips
    cl.target_space = 'WORLD'
    cl.owner_space = 'WORLD'

    bpy.context.scene.frame_start = f0
    bpy.context.scene.frame_end = f1
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.nla.bake(frame_start=f0, frame_end=f1, step=1,
                     only_selected=True, visual_keying=True,
                     clear_constraints=True, use_current_action=False,
                     bake_types={'POSE'})
    bpy.ops.object.mode_set(mode='OBJECT')

    act = arm.animation_data.action
    act.name = clip_name
    act.use_fake_user = True
    arm.animation_data.action = None
    for o in new_objs:
        bpy.data.objects.remove(o)
    print("CLIP %s RETARGET" % clip_name)
    return act


def godot_transform(basis3, origin):
    b = basis3
    return "Transform3D(%.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f, %.4f)" % (
        b[0][0], b[1][0], b[2][0], b[0][1], b[1][1], b[2][1], b[0][2], b[1][2], b[2][2],
        origin.x, origin.y, origin.z)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=recipe["carrier_fbx"])
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
mesh = next(o for o in bpy.data.objects if o.type == 'MESH')
clean_scene_extras()

# Mixamo-носители FBX тащат +90°X (и/или 0.01) на объекте арматуры: в Godot
# (Y-up) модель ложится. apply_transform запекает объектный трансформ в данные
# — клипы переносятся в world-пространстве ПОСЛЕ, так что не ломается.
if recipe.get("apply_transform"):
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    print("APPLIED carrier transform")

# Чистим ВСЕ action носителя: FBX из Tripo тащит стешированные тейки
# (run/walk/fall «призрачной» эпохи) — в ACTIONS-экспорт уходят все.
carrier_act = arm.animation_data.action if arm.animation_data else None
keep_carrier = recipe.get("carrier_clip_name") and carrier_act is not None
for a in list(bpy.data.actions):
    if keep_carrier and a is carrier_act:
        a.name = recipe["carrier_clip_name"]
        a.use_fake_user = True
    else:
        bpy.data.actions.remove(a)
if arm.animation_data:
    for tr in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(tr)
    if not keep_carrier:
        arm.animation_data.action = None

for spec in recipe["clips"]:
    act = transfer_clip(arm, os.path.join(ANIM_DIR, spec["file"]), spec["name"])
    if "trim" in spec:
        trim_action(act, spec["trim"][0], spec["trim"][1])
        print("  trimmed to frames %s" % spec["trim"])
    if spec.get("reverse"):
        reverse_action(act)
        print("  reversed in time")
    drift = fix_drift(arm, act) if spec.get("loop") else 0.0
    if drift:
        print("  drift fixed: %.1f cm" % drift)

apply_steady_arm(recipe, arm)
apply_pin_bones(recipe, arm)
apply_pin_from_clip(recipe, arm)

# Экспорт утаскивает даже осиротевшие action (источники клипов, дубли
# bake) — оставляем только свои.
keep_names = {s["name"] for s in recipe["clips"]}
if keep_carrier:
    keep_names.add(recipe["carrier_clip_name"])
for a in list(bpy.data.actions):
    if a.name not in keep_names:
        bpy.data.actions.remove(a)

arm.animation_data.action = None

# Материалы Mixamo FBX приходят с metallic=1.0 — в Godot без окружения
# модель рендерится чёрной. metallic_zero принудительно сбрасывает.
if recipe.get("metallic_zero"):
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type == 'BSDF_PRINCIPLED':
                node.inputs['Metallic'].default_value = 0.0
    print("METALLIC zeroed: %d materials" % len(bpy.data.materials))

# Даунскейл текстур (опционально): Tripo-носители тащат 4K PNG.
max_tex = recipe.get("max_tex_size")
if max_tex:
    for img in bpy.data.images:
        if max(img.size) > max_tex:
            k = max_tex / max(img.size)
            img.scale(int(img.size[0] * k), int(img.size[1] * k))
            print("TEX %s -> %dx%d" % (img.name, img.size[0], img.size[1]))

bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True)
mesh.select_set(True)
bpy.ops.export_scene.gltf(filepath=recipe["out"], use_selection=True,
                          export_animation_mode='ACTIONS',
                          export_animations=True,
                          export_skins=True,
                          export_yup=True)
print("EXPORTED %s" % recipe["out"])

# attach transform (optional): hand world at frame 1 of given clip.
# attach_bone — для левых предметов (щит Тарана): "mixamorig:LeftHand".
if recipe.get("attach"):
    act = bpy.data.actions[recipe["attach"]]
    arm.animation_data.action = act
    bpy.context.scene.frame_start = int(act.frame_range[0])
    bpy.context.scene.frame_end = int(act.frame_range[1])
    bpy.context.scene.frame_set(int(act.frame_range[0]))
    dg = bpy.context.evaluated_depsgraph_get()
    ae = arm.evaluated_get(dg)
    bone_name = recipe.get("attach_bone", "mixamorig:RightHand")
    if bone_name not in ae.pose.bones:
        bone_name = bone_name.replace(":", "_")
    Hb = ae.matrix_world @ ae.pose.bones[bone_name].matrix
    palm = Hb @ Vector((0, 0.06, 0))
    L = Hb.inverted() @ Matrix.Translation(palm)
    loc, rot, scl = L.decompose()
    C = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))  # blender -> godot axes
    lg = C @ loc
    Rg = (C @ rot.to_matrix() @ C.inverted()).to_quaternion()
    print("ATTACH origin=(%.4f, %.4f, %.4f)" % (lg.x, lg.y, lg.z))
    print("ATTACH basis_x100=%s" % godot_transform(Rg.to_matrix() * 100, lg))
    print("ATTACH quat=(%.5f, %.5f, %.5f, %.5f) bone_scale=%.4f" %
          (Rg.x, Rg.y, Rg.z, Rg.w, Hb.to_scale().x))

# round-trip verify
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=recipe["out"])
names = sorted(a.name for a in bpy.data.actions)
print("GLB clips(%d): %s" % (len(names), names))
print("BUILD DONE")
