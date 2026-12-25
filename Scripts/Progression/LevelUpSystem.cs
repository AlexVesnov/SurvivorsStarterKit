using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SuperheroSurvivors.Core;

/// Опыт и уровни героя внутри забега.
/// Левел-ап = пауза + выбор 1 из 4 (модель Brotato). Голосования кита удалены.
public class LevelUpSystem
{
    public int Level { get; private set; } = 1;

    /// Текущий прогресс опыта — RunState переносит между уровнями (M4).
    public float XpCurrent => _xp;

    private readonly GameManager _gameManager;
    private readonly UpgradeView _view;
    private float _xp;
    private float _needed;

    public LevelUpSystem(GameManager gameManager, UpgradeView view)
    {
        _gameManager = gameManager;
        _view = view;
        _needed = XpForLevel(Level);
        GameEvents.RaiseXpChanged(0, _needed);
    }

    /// Восстановить уровень/опыт из RunState (M4, переход между уровнями
    /// цепочки): свежий LevelUpSystem новой сцены продолжает с того же места.
    public void Restore(int level, float xp)
    {
        Level = Mathf.Max(level, 1);
        _xp = Mathf.Max(xp, 0f);
        _needed = XpForLevel(Level);
        GameEvents.RaiseLevelChanged(Level);
        GameEvents.RaiseXpChanged(_xp, _needed);
    }

    /// Баланс 15.10: кривая из кита (50·log10) давала уровень каждые ~40 секунд.
    /// Новая — квадратичная: 18 на 2-м, 110 на 5-м, 405 на 10-м, 740 на 15-м.
    /// Прокачка замедляется внутри уровня, плотность орды (ScalingModel)
    /// компенсирует темп — ровно как в VS/Brotato (исследование-скейлинга 3.2).
    public static float XpForLevel(int level) => XpMath.Threshold(level);

    public void AddXp(float value)
    {
        if (_gameManager.IsLevelUpActive) return;

        _xp += value;
        GameEvents.RaiseXpChanged(_xp, _needed);

        // Плейтест 15.10: триггер левел-апа только на свободной паузе.
        // Иначе смерть супербосса открывала витрину ПОВЕРХ магазина, а её
        // выбор снимал паузу — игра шла дальше под открытым магазином.
        // XP накапливается; витрина откроется на следующем убийстве.
        if (_xp >= _needed && !_gameManager.GetTree().Paused)
            _ = StartLevelUp();
    }

    /// M9.1ж: реролл витрины за золото (калибровка первичная): до 2 раз
    /// за левел-ап, цена растёт 15 → 25. Сброс на каждом новом левел-апе.
    private const int RerollMaxPerLevelUp = 2;
    private const int RerollBaseCost = 15;
    private const int RerollCostStep = 10;

    private async Task StartLevelUp()
    {
        _gameManager.IsLevelUpActive = true;
        _gameManager.GetTree().Paused = true;

        // Реролл (1ж): цикл «показать → выбрать/рероллнуть», списание золота.
        int rerollsLeft = RerollMaxPerLevelUp;
        int rerollCost = RerollBaseCost;
        LevelUpOption picked;
        List<LevelUpOption> options;
        while (true)
        {
            options = UpgradePool.Roll(_gameManager.Player, 4);
            var result = await _view.WaitChoiceAsync(options, rerollsLeft, rerollCost);
            if (!result.RerollRequested) { picked = result.Option; break; }
            if (rerollsLeft <= 0 || RunState.Gold < rerollCost) continue;
            RunState.Gold -= rerollCost;
            GameEvents.RaiseGoldChanged(RunState.Gold);
            rerollsLeft--;
            rerollCost += RerollCostStep;
        }

        // Телеметрия витрины (M4): что предложили, что взяли — калибровка пула.
        GameEvents.RaiseLevelUpChoice(
            System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(options, o => o.Title)),
            picked.Title);

        picked.Apply(_gameManager.Player);

        // Порог снимаем один раз, остаток не обнуляем. При большом пакете XP
        // следующий выбор использует уже новый уровень и новый порог.
        _xp = XpMath.ConsumeThreshold(_xp, Level);
        Level++;
        _needed = XpForLevel(Level);
        GameEvents.RaiseLevelChanged(Level);
        GameEvents.RaiseXpChanged(_xp, _needed);
        _gameManager.UpdateLifeBar();

        _view.ClearChoices();
        _gameManager.GetTree().Paused = false;
        _gameManager.IsLevelUpActive = false;

        // Если опыт с гемов превысил порог следующего уровня — цепочка продолжается
        if (_xp >= _needed)
            _ = StartLevelUp();
    }
}
