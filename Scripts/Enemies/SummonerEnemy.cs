using Godot;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Enemies;

/// Дальнобойный призыватель: сохраняет обычную стрельбу RangedEnemy и
/// периодически создаёт заданный состав через общий EnemyManager. Все лимиты
/// живых призывов и общей орды остаются централизованными в менеджере.
public partial class SummonerEnemy : RangedEnemy
{
    [Export] public float FirstSummonDelaySec { get; set; } = 3f;
    [Export] public float SummonIntervalSec { get; set; } = 10f;
    [Export] public int SummonedMinions { get; set; } = 2;
    [Export] public int SummonedWarriors { get; set; } = 0;
    [Export] public int SummonedGunners { get; set; } = 0;

    private double _nextSummonAt = double.MaxValue;
    private EnemyClass[] _composition = System.Array.Empty<EnemyClass>();

    public override void _Ready()
    {
        base._Ready();
        int count = Mathf.Max(0, SummonedMinions) + Mathf.Max(0, SummonedWarriors)
            + Mathf.Max(0, SummonedGunners);
        _composition = new EnemyClass[count];
        int index = 0;
        AddClasses(EnemyClass.Minion, SummonedMinions, ref index);
        AddClasses(EnemyClass.Warrior, SummonedWarriors, ref index);
        AddClasses(EnemyClass.Gunner, SummonedGunners, ref index);
        _nextSummonAt = _gameManager.GameTime + Mathf.Max(0f, FirstSummonDelaySec);
    }

    private void AddClasses(EnemyClass enemyClass, int count, ref int index)
    {
        for (int i = 0; i < Mathf.Max(0, count); i++) _composition[index++] = enemyClass;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead || _composition.Length == 0 || _gameManager.GameTime < _nextSummonAt) return;

        _gameManager.EnemyManagerRef.Summon(this, GlobalPosition, _composition,
            _gameManager.GameTime, _gameManager.DebugPlayerLevel, _gameManager.EnrageStage);
        // Пауза/лаг не должны вызывать серию призывов подряд за один кадр.
        _nextSummonAt = _gameManager.GameTime + Mathf.Max(0.1f, SummonIntervalSec);
    }

    protected override void CancelPendingActions()
    {
        base.CancelPendingActions();
        _nextSummonAt = double.MaxValue;
    }
}
