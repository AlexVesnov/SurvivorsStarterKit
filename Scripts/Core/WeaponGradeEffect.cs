namespace SuperheroSurvivors.Core;

/// Доп. эффект оружия с фиолетового грейда (дизайн v2.1, раздел 4в);
/// оранжевый грейд его усиливает. Параметры эффекта — GradeEffectParam1
/// (значение на фиолетовом) и GradeEffectParam2 (на оранжевом) в конфиге
/// оружия; интерпретация параметров — в классе оружия.
public enum WeaponGradeEffect
{
    None,              // эффекта нет
    ExplosiveRounds,   // Дальнобой: попадание — взрыв доли урона уровня в радиусе
    ExtraProjectile,   // Гром: +Amount снарядов (Param1 фиол, Param2 оранж)
    FireZone,          // Кувалда: огненная зона в точке взрыва (Param = длительность, с)
    PierceSlow,        // Мясорубка: +Pierce (Param1/Param2), попадания замедляют
    SlowVulnerability, // Нагината: замедление Param1, замедлённые получают +Param2 урона
    HeavyStrike,       // Титановые клинки: усиленный удар ×3 каждые Param с (фиол/оранж)
    ExtraShrapnel,     // Залп: осколки взрыва — Param ближайших целей, 50% урона
    RampagePierce,     // Циклон: на полном разгоне +Pierce и (оранж) +Param2 к урону
    ChainStun,         // Электросабли: +Param1 переход цепи; оранж: стан Param2 с
    ShieldNova,        // Эгида: при пробитии щита — волна отброса (Param1 радиус, Param2 импульс); оранж: +урон
    DiscReturn,        // Цепные диски: +Param1 диск назад; оранж: режим орбит
    SlamStun,          // Толчок: оглушение Param1 с; оранж: +Param2 импульс отброса
}
