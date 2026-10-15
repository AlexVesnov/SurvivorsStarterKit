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
    public static float XpForLevel(int level)
    {
        float l = Mathf.Max(level, 1);
        return 5f + 10f * l + 3f * l * l;
    }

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

    private async Task StartLevelUp()
    {
        _gameManager.IsLevelUpActive = true;
        _gameManager.GetTree().Paused = true;

        var options = UpgradePool.Roll(_gameManager.Player, 4);
        var picked = await _view.WaitChoiceAsync(options);

        // Телеметрия витрины (M4): что предложили, что взяли — калибровка пула.
        GameEvents.RaiseLevelUpChoice(
            System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(options, o => o.Title)),
            picked.Title);

        picked.Apply(_gameManager.Player);

        Level++;
        _xp = 0;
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
