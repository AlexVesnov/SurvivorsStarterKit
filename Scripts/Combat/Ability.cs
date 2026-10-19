using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Combat;

/// Базовый класс активных способностей (M2). Как и авто-оружие, живёт
/// на физическом тике 60 Гц: кулдаун считается здесь, ввод опрашивается
/// здесь. Буферизация ввода — 5 тиков (дизайн-документ): нажатие чуть
/// до готовности кулдауна не теряется. Если OnCast вернул false (нечего
/// бить, рывку некуда), кулдаун не тратится — промах ничего не срывает.
/// Новые способности — наследники; числа — в AbilityConfig (.tres).
public abstract partial class Ability : Node3D
{
    [Export]
    public AbilityConfig Config { get; set; }

    /// Действие Input Map, на которое способность срабатывает.
    [Export]
    public string ActionName { get; set; } = "";

    public string AbilityId => Config != null && Config.AbilityId.Length > 0 ? Config.AbilityId : GetType().Name;

    /// Остаток кулдауна, сек (0 = готова). Читают UI квадратов кулдаунов
    /// (M6.6) и правило «спина занимает Пробел» (Dash уступает кнопку
    /// готовой спинной способности).
    public float CooldownLeft => _cooldownLeft;

    /// Принудительно потратить кулдаун (M6.2): рывок и удар спинного
    /// оружия делят ОДИН кулдаун — попавший удар спины кладёт тот же
    /// кулдаун на Dash, и наоборот.
    protected void ForceCooldown(float sec) => _cooldownLeft = Mathf.Max(sec, 1f / 60f);

    protected new Player Owner => GameManager.Instance.Player;

    private const int InputBufferTicks = 5; // 3–5 тиков по дизайн-документу
    private float _cooldownLeft;
    private int _bufferedTicks;
    private string _castId = "";
    private static int _castCounter;

    public override void _PhysicsProcess(double delta)
    {
        if (Owner == null || Config == null || Config.CooldownSec <= 0f) return;

        if (_cooldownLeft > 0f) _cooldownLeft -= (float)delta;

        // Пустое ActionName = способность не поллит ввод сама — её кастит
        // другой узел (M6.2: удар спинного оружия исполняет Dash).
        if (ActionName.Length > 0 && Input.IsActionJustPressed(ActionName)) _bufferedTicks = InputBufferTicks;
        else if (_bufferedTicks > 0) _bufferedTicks--;

        if (_bufferedTicks <= 0 || _cooldownLeft > 0f) return;

        _bufferedTicks = 0;
        // Один CastId на всё применение: попадания AoE по 20 врагам —
        // один «каст», лимиты комбо считаются на него целиком.
        _castId = $"{AbilityId}#{++_castCounter}";
        if (OnCast()) _cooldownLeft = Config.CooldownSec;
    }

    /// Способность срабатывает. true — кулдаун потрачен, false — каст
    /// не состоялся (нет целей/направления), кулдаун не тратим.
    protected abstract bool OnCast();

    /// Линейный проход O(n) по живым врагам в радиусе (сортировка кита
    /// не повторяется). Мусор из списка GameManager пропускаем.
    protected List<Enemy> EnemiesInRadius(Vector3 center, float radius)
    {
        var result = new List<Enemy>();
        float radiusSq = radius * radius;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            if (enemy.IsDead) continue; // труп в анимации смерти — не цель
            if (enemy.GlobalPosition.DistanceSquaredTo(center) <= radiusSq)
                result.Add(enemy);
        }
        return result;
    }

    /// Сортировка целей для комбо с лимитом: сначала высокоприоритетные
    /// (боссы, в M3 элиты/мини-боссы), внутри приоритета — ближние.
    /// Решение владельца: лимит комбо должен съедаться важными целями,
    /// а не ближайшими миньонами. Враг без статуса всё равно получает
    /// базовый урон — он просто занимает очередь после приоритетных.
    protected static void SortComboTargets(List<Enemy> targets, Vector3 center)
    {
        var keys = new List<(int Priority, float DistSq)>(targets.Count);
        foreach (var enemy in targets)
            keys.Add((enemy.ComboPriority, enemy.GlobalPosition.DistanceSquaredTo(center)));
        var order = TargetingMath.OrderComboTargets(keys);

        var sorted = new List<Enemy>(targets.Count);
        foreach (int index in order) sorted.Add(targets[index]);
        targets.Clear();
        targets.AddRange(sorted);
    }

    /// Полный путь урона способности: база × (1 + % урона героя, M8.2).
    /// Крита у способностей нет (криты — внутренняя механика авто-оружия
    /// и будущего статуса Marked). Статусы — по шансу из конфига,
    /// длительность масштабируется % продолжительности героя.
    protected void DealDamage(Enemy enemy, float baseAmount)
    {
        if (enemy == null || !GodotObject.IsInstanceValid(enemy) || Owner == null) return;

        float amount = baseAmount * (1f + Owner.Stats.Final(StatType.Damage));
        var info = DamageInfo.Ability(AbilityId, amount, Config.DamageType, _castId);

        if (Config.StatusApplications.Count > 0)
        {
            float durationPct = Owner.Stats.Final(StatType.DurationPercent);
            var applied = new List<StatusApplication>();
            foreach (var spec in Config.StatusApplications)
            {
                if (GD.Randf() < spec.Chance)
                    applied.Add(new StatusApplication(spec.Type,
                        HeroMath.StatusDuration(spec.DurationSec, durationPct), spec.Stacks));
            }
            if (applied.Count > 0) info = info.WithStatuses(applied);
        }

        float hpBefore = enemy.Lifepoints;
        enemy.TakeDamages(info);
        Owner.ApplyLifesteal(Mathf.Min(info.Amount, Mathf.Max(0f, hpBefore)));
    }
}
