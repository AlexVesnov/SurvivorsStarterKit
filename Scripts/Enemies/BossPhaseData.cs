using Godot;

namespace SuperheroSurvivors.Enemies;

/// Фазовая мутация босса/мини-босса (M3) — данные, по образцу Brotato
/// (мутации при падении HP ниже порога или по таймеру боя, исследование 2.3).
/// Порог срабатывает, если ДОЛЯ HP <= HpFraction ИЛИ бой длится AfterSec.
/// Ноль = условие не действует (нужно хотя бы одно).
[GlobalClass]
public partial class BossPhaseData : Resource
{
    /// Доля макс. HP, ниже которой фаза включается (0.66 = 66%). 0 = не по HP.
    [Export] public float HpFraction { get; set; } = 0f;

    /// Секунд боя, после которых фаза включается по таймеру. 0 = не по таймеру.
    [Export] public float AfterSec { get; set; } = 0f;

    /// Множитель исходящего урона: HP-запись задаёт текущий HP-множитель;
    /// timer-only запись умножается поверх него и не снижает силу HP-фазы.
    [Export] public float DamageMultiplier { get; set; } = 1.5f;

    /// Сколько миньонов призвать при входе в фазу (0 = без призыва).
    [Export] public int SummonCount { get; set; } = 0;

    /// Имя для телеграфа (всплывашка/звук позже, сейчас — текст).
    [Export] public string DisplayName = "";
}
