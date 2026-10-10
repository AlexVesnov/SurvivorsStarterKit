using Godot;

namespace SuperheroSurvivors.Enemies;

/// Аффикс элиты (M3) — один пример по решению владельца (день 6):
/// усиленная версия обычного врага с модификатором. Аффиксы — данные,
/// новый аффикс = новый ресурс в ScalingModel.EliteAffixes, без кода.
[GlobalClass]
public partial class EliteAffix : Resource
{
    [Export] public string DisplayName = "";

    /// Множитель HP поверх базового (1 = без изменения).
    [Export] public float HpMultiplier { get; set; } = 1.5f;

    /// Множитель урона (1 = без изменения).
    [Export] public float DamageMultiplier { get; set; } = 1.25f;

    /// Резист к стану 0..1: длительность Stunned × (1 − резист)
    /// (решение дня 6: элиты резистят стан).
    [Export] public float StunResist { get; set; } = 0.5f;

    /// Оттенок элиты — читаемость в орде (читаемость ≠ красота,
    /// остаётся по чек-листу плейтеста).
    [Export] public Color Tint { get; set; } = new Color(1f, 0.6f, 0.1f);

    /// Масштаб модели относительно обычного врага.
    [Export] public float Scale { get; set; } = 1.5f;
}
