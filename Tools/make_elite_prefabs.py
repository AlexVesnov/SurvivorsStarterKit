# -*- coding: utf-8 -*-
# Генератор префабов элит/мини-боссов (28.10). Статистика — из
# enemies_design_matrix_new.xlsx; хваты оружия — копии ближайших
# аналогов орды (владелец подгонит в редакторе).
import os

P = r"Prefabs\Enemies"
ENEMY_CS = 'uid://ct1gbjwefmypu'
RANGED_CS = 'uid://bsbvbsx183vga'
ANIM_CS = 'uid://d4ip4ocagi6ld'
PARTICLES = 'uid://dbch8185xjxrs'
PROJECTILE = 'uid://c4w8v2pqxk7m0'
BONE_F = 'uid://fbgnjo52c520'
GLB = "res://Objects/Models/Enemies/Bandits/"
PROPS = "res://Objects/Models/Enemies/Props/"
TECH = "res://Objects/Models/Enemies/Tech/"

COLLISION = '''[sub_resource type="SphereShape3D" id="SphereShape3D_%s"]
radius = 1.0
'''


def body(name, script_uid, extra_props, visual_glb, clips="", cooldown="1.5", weapon=None):
    ranged = script_uid == RANGED_CS
    s = '[gd_scene format=3]\n\n'
    s += '[ext_resource type="Script" uid="%s" path="res://Scripts/Enemies/%s" id="1"]\n' % (
        script_uid, "RangedEnemy.cs" if ranged else "Enemy.cs")
    s += '[ext_resource type="PackedScene" path="%s" id="2"]\n' % visual_glb
    s += '[ext_resource type="Script" uid="%s" path="res://Scripts/Enemies/EnemyAnimationController.cs" id="3"]\n' % ANIM_CS
    s += '[ext_resource type="PackedScene" uid="%s" path="res://Prefabs/damage_particles.tscn" id="4"]\n' % PARTICLES
    if ranged:
        s += '[ext_resource type="PackedScene" uid="%s" path="res://Prefabs/Enemies/enemy_projectile.tscn" id="5"]\n' % PROJECTILE
    if weapon:
        s += '[ext_resource type="Script" uid="%s" path="res://Scripts/Enemies/BoneFollower3D.gd" id="6"]\n' % BONE_F
        s += '[ext_resource type="PackedScene" path="%s" id="7"]\n' % weapon[0]
    s += "\n" + COLLISION % name.lower()
    s += '''
[node name="%s" type="CharacterBody3D"]
collision_layer = 2
collision_mask = 15
script = ExtResource("1")
%s
[node name="Visual" parent="." instance=ExtResource("2")]
transform = Transform3D(3, 0, 0, 0, 3, 0, 0, 0, 3, 0, 0, 0)
script = ExtResource("3")
%s
''' % (name, extra_props, clips)
    if weapon:
        s += '''
[node name="BoneFollower3D" type="Node3D" parent="Visual"]
transform = %s
script = ExtResource("6")
prop_path = NodePath("%s")

[node name="%s" parent="Visual/BoneFollower3D" instance=ExtResource("7")]
transform = %s
''' % (weapon[1], weapon[3], weapon[3], weapon[2])
    s += '''
[node name="CollisionShape3D" type="CollisionShape3D" parent="."]
transform = Transform3D(0.765, 0, 0, 0, 0.765, 0, 0, 0, 0.765, 0, 0.754766, 0)
shape = SubResource("SphereShape3D_%s")

[node name="DamageParticles" parent="." instance=ExtResource("4")]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0.57005, 0)

[node name="AttackCooldown" type="Timer" parent="."]
wait_time = %s
one_shot = true
autostart = true
''' % (name.lower(), cooldown)
    return s


# Хваты: (glb, трансформ фолловера, трансформ оружия, имя пропа)
GRIP_HAMMER = (PROPS + "wpn_exec_hammer.glb",
 "Transform3D(0.00391361, -0.009081157, 0.0014886961, -0.009150583, -0.004011708, -0.00041589473, 0.00097490137, -0.0011994777, -0.009879817, -0.34831095, -0.0037604475, 0.7837398)",
 "Transform3D(2.8239694, -13.231664, 32.279194, -22.332138, 24.193998, 11.871155, -26.801104, -21.553967, -6.4905314, -0.6213827, -5.8914223, -4.609062)",
 "ExecHammer")
GRIP_PISTOL = (PROPS + "wpn_bandit_pistol.glb",
 "Transform3D(-8.458714e-06, -0.00999862, -0.00016603668, -0.0099808965, 1.869922e-05, -0.00061753363, 0.0006177588, 0.00016519736, -0.009979532, -0.38249075, 0.04066015, 0.7627013)",
 "Transform3D(-38.79075, 76.54443, 51.344162, -5.724929, 53.59748, -84.22904, -91.99187, -35.612488, -16.408796, -1.6313739, 5.724373, 1.8406601)",
 "Pistol")
GRIP_REVOLVER = (PROPS + "wpn_lord_revolver.glb",
 "Transform3D(-8.458714e-06, -0.00999862, -0.00016603668, -0.0099808965, 1.869922e-05, -0.00061753363, 0.0006177588, 0.00016519736, -0.009979532, -0.38249075, 0.04066015, 0.7627013)",
 "Transform3D(-38.79075, 76.54443, 51.344162, -5.724929, 53.59748, -84.22904, -91.99187, -35.612488, -16.408796, -1.6313739, 5.724373, 1.8406601)",
 "LordRevolver")
GRIP_LANCE = (PROPS + "wpn_blaze_lance.glb",
 "Transform3D(0.0007055825, -0.00997078, -0.0002927142, -0.009920077, -0.00067061716, -0.0010688104, 0.0010460583, 0.00036578692, -0.009938407, -0.35836214, 0.019405557, 0.7999853)",
 "Transform3D(-36.13336, 31.356272, 14.531518, 24.062834, 37.91685, -21.983936, -24.806469, -8.893677, -42.491676, -15.221849, 7.1017265, 12.679779)",
 "BlazeLance")

SERGEANT_RANGED = ('Class = 20\nKeepMinMeters = 8.0\nKeepMaxMeters = 12.0'
 '\nTargetDistanceMeters = 10.0\nProjectileSpeedMps = 12.0'
 '\nProjectilePrefab = ExtResource("5")\nProjectileColor = Color(1, 0.9, 0.2, 1)'
 '\nLifepoints = 12\nHpPerPlayerLevel = 6.0\nDamages = 8\nMovementSpeed = 6.0'
 '\nExperience = 6\nGoldCoins = 3\nChestChance = 0.05')
LORD_RANGED = ('Class = 50\nKeepMinMeters = 8.0\nKeepMaxMeters = 14.0'
 '\nTargetDistanceMeters = 12.0\nProjectileSpeedMps = 12.0'
 '\nProjectilePrefab = ExtResource("5")\nProjectileColor = Color(1, 0.85, 0.3, 1)'
 '\nLifepoints = 40\nHpPerPlayerLevel = 20.0\nDamages = 8\nMovementSpeed = 5.0'
 '\nExperience = 16\nGoldCoins = 8\nChestChance = 0.5')
SIEGE_RANGED = ('Class = 50\nKeepMinMeters = 8.0\nKeepMaxMeters = 18.0'
 '\nTargetDistanceMeters = 16.0\nProjectileSpeedMps = 9.0'
 '\nProjectilePrefab = ExtResource("5")\nProjectileColor = Color(1, 0.6, 0.15, 1)'
 '\nLifepoints = 45\nHpPerPlayerLevel = 23.0\nDamages = 7\nMovementSpeed = 4.5'
 '\nExperience = 16\nGoldCoins = 8\nChestChance = 0.5')
BLAZE_RANGED = ('Class = 50\nKeepMinMeters = 6.0\nKeepMaxMeters = 12.0'
 '\nTargetDistanceMeters = 9.0\nProjectileSpeedMps = 10.0'
 '\nProjectilePrefab = ExtResource("5")\nProjectileColor = Color(1, 0.55, 0.1, 1)'
 '\nLifepoints = 30\nHpPerPlayerLevel = 30.0\nDamages = 8\nMovementSpeed = 4.0'
 '\nExperience = 16\nGoldCoins = 8\nChestChance = 0.5')

prefabs = {
    # --- Элиты (Class 20) ---
    "elite_executioner": body("EliteExecutioner", ENEMY_CS,
        "Class = 20\nLifepoints = 14\nHpPerPlayerLevel = 7.0\nDamages = 8"
        "\nMovementSpeed = 5.5\nExperience = 6\nGoldCoins = 3\nChestChance = 0.05",
        GLB + "elite_executioner.glb", 'RunForwardClip = "exec_run_6m"', "1.5", GRIP_HAMMER),
    "elite_heavy": body("EliteHeavy", ENEMY_CS,
        "Class = 20\nLifepoints = 16\nHpPerPlayerLevel = 8.0\nDamages = 10"
        "\nMovementSpeed = 4.5\nExperience = 6\nGoldCoins = 3\nChestChance = 0.05",
        GLB + "elite_heavy.glb", 'RunForwardClip = "heavy_walk_4m"', "2.5"),
    "elite_crusher": body("EliteCrusher", ENEMY_CS,
        "Class = 20\nLifepoints = 14\nHpPerPlayerLevel = 7.0\nDamages = 8"
        "\nMovementSpeed = 5.0\nExperience = 6\nGoldCoins = 3\nChestChance = 0.05",
        GLB + "elite_crusher.glb", 'RunForwardClip = "crusher_walk"', "2.0"),
    "elite_sergeant": body("EliteSergeant", RANGED_CS, SERGEANT_RANGED,
        GLB + "elite_sergeant.glb",
        'RunForwardClip = "sergeant_run_6m"\nRunBackwardClip = "sergeant_run_back"'
        '\nStrafeLeftClip = "sergeant_strafe_left"\nStrafeRightClip = "sergeant_strafe_right"'
        '\nIdleClip = "sergeant_idle"\nHitStayClip = "sergeant_hit_stay"',
        "1.5", GRIP_PISTOL),
    "elite_drone": body("EliteDrone", ENEMY_CS,
        "Class = 20\nLifepoints = 12\nHpPerPlayerLevel = 6.0\nDamages = 8"
        "\nMovementSpeed = 7.0\nExperience = 6\nGoldCoins = 3\nChestChance = 0.05",
        TECH + "elite_drone.glb", "", "1.0"),
    # --- Мини-боссы (Class 50) ---
    "mini_bastion": body("MiniBastion", ENEMY_CS,
        "Class = 50\nLifepoints = 55\nHpPerPlayerLevel = 28.0\nDamages = 10"
        "\nMovementSpeed = 4.5\nExperience = 16\nGoldCoins = 8\nChestChance = 0.5",
        GLB + "mini_bastion.glb",
        'RunForwardClip = "bastion_walk_fwd"\nRunBackwardClip = "bastion_walk_back"'
        '\nStrafeLeftClip = "bastion_walk_left"\nStrafeRightClip = "bastion_walk_right"'
        '\nIdleClip = "bastion_idle"', "1.5"),
    "mini_boss_lord": body("MiniBossLord", RANGED_CS, LORD_RANGED,
        GLB + "mini_boss_lord.glb",
        'RunForwardClip = "lord_run_5m"\nRunBackwardClip = "lord_run_back"'
        '\nStrafeLeftClip = "lord_strafe_left"\nStrafeRightClip = "lord_strafe_right"'
        '\nIdleClip = "lord_idle"\nHitStayClip = "lord_hit_stay"\nHitMoveClip = "lord_hit_run"',
        "2.0", GRIP_REVOLVER),
    "mini_siege": body("MiniSiege", RANGED_CS, SIEGE_RANGED,
        GLB + "mini_siege.glb",
        'RunForwardClip = "siege_walk_fwd"\nRunBackwardClip = "siege_walk_back"'
        '\nStrafeLeftClip = "siege_walk_left"\nStrafeRightClip = "siege_walk_right"'
        '\nIdleClip = "siege_idle"', "2.5"),
    "mini_twin_strike": body("MiniTwinStrike", ENEMY_CS,
        "Class = 50\nLifepoints = 30\nHpPerPlayerLevel = 30.0\nDamages = 12"
        "\nMovementSpeed = 5.0\nExperience = 16\nGoldCoins = 8\nChestChance = 0.5",
        GLB + "mini_twin_strike.glb", 'RunForwardClip = "strike_run_5m"', "1.2"),
    "mini_twin_blaze": body("MiniTwinBlaze", RANGED_CS, BLAZE_RANGED,
        GLB + "mini_twin_blaze.glb",
        'RunForwardClip = "blaze_walk_fwd"\nRunBackwardClip = "blaze_walk_back"'
        '\nStrafeLeftClip = "blaze_turn_left"\nStrafeRightClip = "blaze_turn_right"'
        '\nIdleClip = "blaze_idle"', "2.0", GRIP_LANCE),
}

for fn, content in prefabs.items():
    p = os.path.join(P, fn + ".tscn")
    with open(p, "w", encoding="utf-8") as f:
        f.write(content)
    print("ok", p)
