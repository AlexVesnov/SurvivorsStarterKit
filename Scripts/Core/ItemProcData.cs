namespace SuperheroSurvivors.Core;

/// Триггеры и эффекты проков предметов (шаг 2-7, дизайн-предметы 7.5).
/// Core-файл без Godot — юнит-тестируется. Параметры эффектов живут
/// в полях ItemProc (Param1/Param2), здесь — только перечисления.
public enum ItemProcTrigger
{
    OnDodge,          // герой уклонился от удара
    OnKill,           // любое убийство врага
    OnCritKill,       // убийство критическим ударом
    OnCoinPickup,     // подбор золотой монеты
    OnLevelStart,     // старт уровня (индекс в цепочке)
    OnPlayerDamaged,  // фактический урон по герою (после брони/щита)
}

public enum ItemProcEffect
{
    HealSelf,   // Param1 — ОЗ исцеления (уважает «Железную волю»)
    Explosion,  // Param1 — урон, Param2 — радиус вокруг героя
}
