using Godot;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Этап 0: изолированная загрузка всех конфигов ОМА без боевой сцены.
public partial class WeaponConfigSmoke : Node
{
    private static readonly string[] WeaponIds =
    {
        "grom", "electro_sabres", "myasorubka", "plazma_igly", "repulsory", "titan_blades",
        "chain_blades", "dalnoboy", "krio_blaster", "kuvarda", "plasmatron", "relsotron",
        "aegis", "cyclon", "emi_morta", "plazmagan", "tolchok", "zalp", "oma_mine",
        "oma_gun_drone", "oma_support_drone", "oma_tesla", "oma_turret", "oma_siege_drone",
    };

    private int _failures;

    public override void _Ready()
    {
        foreach (string id in WeaponIds)
        {
            string path = $"res://Resources/Weapons/{id}.tres";
            WeaponConfig config = null;
            try
            {
                config = ResourceLoader.Load<WeaponConfig>(path);
                Check(config != null, $"{id}: ресурс загружен");
                if (config == null) continue;

                Check(config.SchemaVersion == WeaponProgressionSchema.CurrentVersion,
                    $"{id}: схема {WeaponProgressionSchema.CurrentVersion}");
                Check(config.WeaponId == id, $"{id}: WeaponId совпадает с именем ресурса");
                Check(config.BaseLevel != null && config.Levels.Count == 10
                    && config.Grade1Levels.Count == 6 && config.Grade2Level != null,
                    $"{id}: коллекции 1/10/6/1 заполнены");
                Check(config.Grade1Price > 0 && config.Grade2Price > 0,
                    $"{id}: заданы индивидуальные цены грейдов");
                Check(config.GradeEffect == WeaponGradeEffect.None,
                    $"{id}: legacy-эффект не экспортируется в схему 3");

                Check(ReferenceEquals(config.GetLevel(0), config.BaseLevel),
                    $"{id}: база выбирается независимо от грейда");
                for (int level = 1; level <= 10; level++)
                {
                    Check(ReferenceEquals(config.GetLevel(level), config.Levels[level - 1]),
                        $"{id}: обычный уровень {level} не содержит бонусов грейда");
                    WeaponLevelData expected = level == 10 ? config.Grade2Level
                        : level >= 5 ? config.Grade1Levels[level - 5]
                        : config.Levels[level - 1];
                    Check(ReferenceEquals(config.GetLevel(level, 3), expected),
                        $"{id}: с учётом купленных грейдов уровень {level} выбирает верный снапшот");
                    foreach (string flag in new[] { "ShieldSlowEnabled", "ShieldBurstEnabled", "EmpZoneEnabled",
                        "PlasmaArmorEnabled", "PlasmaStripEnabled", "StunEnabled", "ShrapnelEnabled",
                        "DischargeEnabled", "TeslaNetworkEnabled", "RocketEnabled", "BurningZoneEnabled" })
                    {
                        Check(!(bool)config.Levels[level - 1].Get(flag),
                            $"{id}: обычный уровень {level}, {flag} выключен");
                    }
                }
                for (int level = 5; level <= 10; level++)
                {
                    Check(ReferenceEquals(config.GetLevel(level, 2), config.Grade1Levels[level - 5]),
                        $"{id}: купленный первый грейд применён к уровню {level}");
                }
                Check(ReferenceEquals(config.GetLevel(10, 3), config.Grade2Level),
                    $"{id}: второй грейд применён только после покупки");
                Check(ReferenceEquals(config.GetLevel(10, 1), config.Levels[9]),
                    $"{id}: уровень 10 доступен без первого грейда");
                GD.Print($"config ok {id}");
            }
            catch (System.Exception exception)
            {
                _failures++;
                GD.PushError($"{id}: исключение smoke: {exception.Message}");
            }
        }

        Check(WeaponIds.Length == 24, "проверены все 24 оружия ОМА");
        GD.Print($"WEAPON_CONFIG_SMOKE: {(_failures == 0 ? "OK" : $"FAIL {_failures}")}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void Check(bool condition, string message)
    {
        if (condition) return;
        _failures++;
        GD.PushError(message);
    }
}
