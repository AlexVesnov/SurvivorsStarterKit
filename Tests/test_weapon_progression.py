# -*- coding: utf-8 -*-
"""Unit-тесты parser/validator. Запуск: python -m unittest Tests.test_weapon_progression"""
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

from openpyxl import load_workbook

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "Tools"))

from weapon_progression import (
    Level, SPECIAL_BOOLS, WeaponProgression, apply_rule, read_workbook,
    render_weapon, validate_weapon,
)
from weapon_catalog import WEAPONS

BOOK = ROOT.parent / "документы" / "оружие-v2.xlsx"


class ProgressionParserTests(unittest.TestCase):
    def setUp(self):
        self.level = Level(dmg=8, cd=1, rng=10, amount=1)

    def test_speed_is_cooldown_division_not_linear_subtraction(self):
        for text in ("+ 25% к скорости", "+ 25% к скорости атаки", "+ 25% скорости атаки"):
            level = Level(dmg=8, cd=1, rng=10)
            apply_rule(level, text)
            self.assertAlmostEqual(level.cd, 0.8)

    def test_decimal_comma_and_compound_grade(self):
        apply_rule(self.level, "+10 сектор, +2 снаряда")
        apply_rule(self.level, "+ 1,5 м радиус поражения зоны")
        self.assertEqual(self.level.arc, 10)
        self.assertEqual(self.level.amount, 3)
        self.assertEqual(self.level.area, 1.5)

    def test_percentage_area_multiplies_current_value(self):
        self.level.area = 4
        apply_rule(self.level, "+ 15% радиус взрыва")
        apply_rule(self.level, "+ 5% радиус взрыва")
        self.assertAlmostEqual(self.level.area, 4 * 1.15 * 1.05)

    def test_percentage_sector_multiplies_instead_of_adding_degrees(self):
        self.level.arc = 120
        apply_rule(self.level, "+ 60% к сектору удара (базовый сектор 120°)")
        self.assertAlmostEqual(self.level.arc, 192)

    def test_slow_grade_replaces_stacks_without_losing_other_stats(self):
        apply_rule(self.level, "замедление 10%")
        self.assertEqual(self.level.status.stacks, 1)
        apply_rule(self.level, "замедление 20%")
        self.assertEqual(self.level.status.stacks, 2)
        self.assertEqual(self.level.dmg, 8)

    def test_unknown_rule_is_an_error(self):
        with self.assertRaisesRegex(ValueError, "неизвестное правило"):
            apply_rule(self.level, "+1 к несуществующей характеристике")

    def test_all_oma_weapons_have_separate_regular_and_grade_snapshots(self):
        data = read_workbook(BOOK, list(WEAPONS))
        self.assertEqual(len(data), 24)
        for weapon in data.values():
            with self.subTest(weapon=weapon.weapon_id):
                self.assertEqual(len(weapon.upgrades), 10)
                self.assertEqual(len(weapon.grade1), 6)
                self.assertIsNotNone(weapon.grade2)
                self.assertNotEqual(weapon.grade1_text, "")
                self.assertNotEqual(weapon.grade2_text, "")
                self.assertNotIn(weapon.grade1_text, [level.note for level in weapon.upgrades[:4]])

    def test_regular_level_five_and_ten_do_not_contain_grade_bonuses(self):
        grom = read_workbook(BOOK, ["grom"])["grom"]
        self.assertEqual(grom.upgrades[4].pierce, 0)
        self.assertEqual(grom.upgrades[9].pierce, 0)
        self.assertEqual(grom.grade1[0].pierce, 1)
        self.assertEqual(grom.grade2.pierce, 2)

    def test_level_six_exists_without_grade_and_first_grade_persists_to_ten(self):
        grom = read_workbook(BOOK, ["grom"])["grom"]
        self.assertEqual(grom.upgrades[5].pierce, 0)  # обычный уровень 6
        for level_number, graded in zip(range(5, 11), grom.grade1):
            with self.subTest(level=level_number):
                self.assertEqual(graded.pierce, 1)

    def test_kuvarda_regular_and_graded_area_are_independent(self):
        kuvarda = read_workbook(BOOK, ["kuvarda"])["kuvarda"]
        self.assertAlmostEqual(kuvarda.upgrades[8].area, 4 * 1.05)
        self.assertEqual(kuvarda.upgrades[8].dmg, 23)
        self.assertEqual(kuvarda.upgrades[9].dmg, 26)
        self.assertAlmostEqual(kuvarda.grade1[4].area, 4 * 1.15 * 1.05)
        self.assertEqual(kuvarda.grade2.special.get("BurningZoneEnabled"), 1)
        self.assertEqual(kuvarda.upgrades[9].special.get("BurningZoneEnabled", 0), 0)

    def test_second_krio_grade_replaces_slow_and_requires_first_snapshot(self):
        krio = read_workbook(BOOK, ["krio_blaster"])["krio_blaster"]
        self.assertTrue(all(level.status is None for level in krio.upgrades))
        self.assertEqual(krio.grade1[0].status.stacks, 1)
        self.assertEqual(krio.grade1[-1].status.stacks, 1)
        self.assertEqual(krio.grade2.status.stacks, 2)

    def test_individual_grade_prices(self):
        data = read_workbook(BOOK, ["grom", "chain_blades", "dalnoboy", "aegis", "cyclon"])
        self.assertEqual((data["grom"].grade1_price, data["grom"].grade2_price), (100, 350))
        self.assertEqual((data["chain_blades"].grade1_price, data["chain_blades"].grade2_price), (150, 500))
        self.assertEqual((data["dalnoboy"].grade1_price, data["dalnoboy"].grade2_price), (180, 550))
        self.assertEqual((data["aegis"].grade1_price, data["aegis"].grade2_price), (180, 600))
        self.assertEqual((data["cyclon"].grade1_price, data["cyclon"].grade2_price), (200, 650))

    def test_special_fields_are_not_duplicated_in_general_fields(self):
        data = read_workbook(BOOK, list(WEAPONS))
        aegis = data["aegis"]
        self.assertEqual((aegis.base.dmg, aegis.base.cd), (0, 0))
        self.assertEqual(aegis.base.special["ShieldCapacity"], 30)
        self.assertEqual(aegis.base.special["ShieldRecoverySec"], 10)
        self.assertEqual(aegis.upgrades[0].special["ShieldCapacity"], 35)
        self.assertAlmostEqual(aegis.upgrades[1].special["ShieldRecoverySec"], 10 / 1.05)
        self.assertEqual(aegis.upgrades[7].special["ShieldSlowPercent"], 0.05)
        self.assertEqual(aegis.upgrades[7].special.get("ShieldSlowEnabled", 0), 0)
        self.assertEqual(aegis.grade1[3].special["ShieldSlowEnabled"], 1)
        self.assertAlmostEqual(aegis.grade1[3].special["ShieldSlowPercent"], 0.15)

        support = data["oma_support_drone"]
        self.assertEqual((support.base.dmg, support.base.cd, support.base.rng), (0, 0, 0))
        self.assertEqual(support.base.special["HealingAmount"], 4)
        self.assertEqual(support.base.special["HealingIntervalSec"], 8)
        self.assertEqual(support.grade2.special["DischargeEnabled"], 1)

        mine = data["oma_mine"]
        self.assertEqual((mine.base.cd, mine.base.amount, mine.base.life), (0, 0, 0))
        self.assertEqual(mine.base.special["PlacementCooldownSec"], 10)
        self.assertEqual(mine.base.special["ActivationDelaySec"], 1.5)
        self.assertAlmostEqual(mine.upgrades[0].special["PlacementCooldownSec"], 10 / 1.05)
        self.assertEqual((mine.upgrades[-1].max_count, mine.grade1[-1].max_count, mine.grade2.max_count), (2, 3, 5))

        tesla = data["oma_tesla"]
        self.assertEqual((tesla.base.rng, tesla.base.amount), (0, 0))
        self.assertEqual(tesla.base.special["LeashRange"], 16)
        self.assertEqual(tesla.grade2.special["LinkRange"], 16)
        self.assertNotEqual(tesla.grade2.special["TeslaNetworkEnabled"], 0)

    def test_beam_width_and_orbit_are_gated(self):
        data = read_workbook(BOOK, ["repulsory", "relsotron", "chain_blades"])
        repulsory = data["repulsory"]
        self.assertEqual(repulsory.base.special["BeamWidth"], 0)
        self.assertEqual(repulsory.grade1[0].special["BeamWidth"], 1.5)
        self.assertEqual(repulsory.grade2.special["BeamWidth"], 4)
        self.assertTrue(all(level.area == 0 for level in [repulsory.base, *repulsory.upgrades, *repulsory.grade1, repulsory.grade2]))
        self.assertEqual(data["relsotron"].base.special["BeamWidth"], 1)
        self.assertEqual(data["relsotron"].grade2.special["BeamWidth"], 3)
        self.assertTrue(all(not level.orbit_mode for level in data["chain_blades"].upgrades))
        self.assertTrue(all(not level.orbit_mode for level in data["chain_blades"].grade1))
        self.assertTrue(data["chain_blades"].grade2.orbit_mode)

    def test_behavior_enabled_flags_are_absent_from_regular_levels(self):
        for weapon in read_workbook(BOOK, list(WEAPONS)).values():
            for level in [weapon.base, *weapon.upgrades]:
                for flag in SPECIAL_BOOLS:
                    with self.subTest(weapon=weapon.weapon_id, flag=flag):
                        self.assertEqual(level.special.get(flag, 0), 0)

    def test_render_places_all_schema_three_collections_in_resource_block(self):
        text = render_weapon(read_workbook(BOOK, ["grom"])["grom"], WEAPONS["grom"])
        resource = text.split("[resource]", 1)[1]
        self.assertIn("SchemaVersion = 3", resource)
        self.assertIn('BaseLevel = SubResource("base")', resource)
        self.assertIn("Grade1Price = 100", resource)
        self.assertIn("Grade2Price = 350", resource)
        self.assertEqual(resource.count('SubResource("lvl'), 10)
        self.assertEqual(resource.count('SubResource("grade1_lvl'), 6)
        self.assertEqual(resource.count('SubResource("grade2_lvl10")'), 1)
        self.assertNotIn("GradeEffect =", resource)
        for level_number in range(1, 11):
            self.assertLess(text.index(f'id="lvl{level_number}"'), text.index("[resource]"))
        self.assertLess(text.index('id="grade2_lvl10"'), text.index('Grade2Level = SubResource("grade2_lvl10")'))

    def test_weapon_symbols_do_not_use_non_bmp_characters(self):
        for weapon_id, metadata in WEAPONS.items():
            symbol = metadata.get("Symbol", "")
            self.assertTrue(all(ord(char) <= 0xFFFF for char in symbol), weapon_id)

    def test_validator_accepts_all_current_oma_configs(self):
        data = read_workbook(BOOK, list(WEAPONS))
        for weapon_id, metadata in WEAPONS.items():
            with self.subTest(weapon=weapon_id):
                self.assertEqual(validate_weapon(data[weapon_id], metadata, ROOT), [])

    def test_validator_rejects_duplicate_special_id(self):
        with tempfile.TemporaryDirectory() as directory:
            copy = Path(directory) / "weapons.xlsx"
            shutil.copy2(BOOK, copy)
            workbook = load_workbook(copy)
            sheet = workbook["Спецпараметры ОМА"]
            source_row = next(row for row in range(2, sheet.max_row + 1) if sheet.cell(row, 1).value == "aegis")
            duplicate = [sheet.cell(source_row, column).value for column in range(1, sheet.max_column + 1)]
            sheet.append(duplicate)
            workbook.save(copy)
            workbook.close()
            with self.assertRaisesRegex(ValueError, "повтор ID"):
                read_workbook(copy, ["aegis"])

    def test_validator_rejects_changed_field_ignored_by_runtime(self):
        data = WeaponProgression("bad", Level(1, 1, 1), [Level(1, 1, 1) for _ in range(10)], {}, 1)
        data.upgrades[0].amount = 2
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "weapon.tscn").write_text(
                '[gd_scene format=3]\n'
                '[ext_resource type="Script" path="res://Weapon.cs" id="1"]\n'
                '[node name="Weapon" type="Node3D"]\nscript = ExtResource("1")\n',
                encoding="utf-8")
            (root / "Weapon.cs").write_text(
                "public partial class Weapon : AutoWeapon { }", encoding="utf-8")
            metadata = {"WeaponId": "bad", "DisplayName": "bad", "Description": "bad",
                        "WeaponScenePath": "res://weapon.tscn", "Branch": 0}
            errors = validate_weapon(data, metadata, root)
        self.assertTrue(any("amount" in error and "не использует" in error for error in errors))

    def test_validator_rejects_missing_reference(self):
        data = WeaponProgression("bad", Level(1, 1, 1), [Level(1, 1, 1) for _ in range(10)], {}, 1)
        metadata = {"WeaponId": "bad", "DisplayName": "bad", "Description": "bad",
                    "WeaponScenePath": "res://missing.tscn", "Branch": 0}
        with tempfile.TemporaryDirectory() as directory:
            errors = validate_weapon(data, metadata, Path(directory))
        self.assertTrue(any("файл не найден" in error for error in errors))


if __name__ == "__main__":
    unittest.main()
