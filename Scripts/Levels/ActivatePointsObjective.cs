using Godot;
using System.Collections.Generic;
using SuperheroSurvivors.Core;

namespace SuperheroSurvivors.Levels;

/// Задача «активировать N точек» (M4): точки разбросаны по арене неизвестно
/// где — их надо найти (DRG-стиль) и удержать канал в каждой. Каждая точка —
/// независимый ChannelZone. Все активированы → задача выполнена, гейт открыт.
public class ActivatePointsObjective : LevelObjective
{
    private readonly ActivatePointsData _data;
    private readonly GameManager _gameManager;
    private readonly List<ChannelZone> _points = new();
    private int _activated;

    public override string Name => _data.DisplayName;

    public ActivatePointsObjective(ActivatePointsData data, GameManager gameManager)
    {
        _data = data;
        _gameManager = gameManager;
        SpawnPoints();
    }

    private void SpawnPoints()
    {
        var main = _gameManager.GetNode("/root/MainScene");
        var playerPos = _gameManager.Player != null ? _gameManager.Player.GlobalPosition : Vector3.Zero;
        var color = new Color(0.3f, 0.75f, 1f); // голубые маяки

        for (int i = 0; i < _data.PointCount; i++)
        {
            var point = new ChannelZone();
            point.Setup(_data.PointRadius, _data.ChannelSec, _data.DecayFractionPerSec, color, isBeacon: true);
            point.Completed += () => OnPointActivated(point);
            main.AddChild(point);
            // Позицию ставим ПОСЛЕ AddChild: GlobalPosition до входа в дерево
            // падает с "!is_inside_tree()" (спавн из ResolveHud → LevelFlow).
            point.GlobalPosition = FindScatterPosition(playerPos);
            _points.Add(point);
        }
    }

    /// Случайная точка в кольце [MinDistanceFromStart, ScatterRadius] вокруг
    /// центра арены, но не вплотную к герою на старте: найти ≠ упасть на неё.
    /// Кольцо зажато границами арены (плейтест 14.10: ScatterRadius 90 м
    /// отправлял зоны на тёмную область за краем — «зоны не заспавнились»,
    /// уровень не проходился).
    private Vector3 FindScatterPosition(Vector3 playerStart)
    {
        float maxScatter = Mathf.Min(_data.ScatterRadius, GameManager.ArenaHalfExtent - _data.PointRadius - 3f);
        float minDistance = Mathf.Min(_data.MinDistanceFromStart, maxScatter * 0.5f);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            var direction = new Vector3((float)GD.RandRange(-1f, 1f), 0, (float)GD.RandRange(-1f, 1f));
            if (direction.LengthSquared() < 0.0001f) direction = Vector3.Right;
            float distance = (float)GD.RandRange(minDistance, maxScatter);
            var pos = direction.Normalized() * distance;
            if (pos.DistanceSquaredTo(playerStart) >= minDistance * minDistance)
                return pos;
        }
        return new Vector3(minDistance, 0, 0);
    }

    private void OnPointActivated(ChannelZone point)
    {
        _activated++;
        if (_activated >= _data.PointCount && !IsDone)
            IsDone = true; // LevelFlow поднимет событие и откроет портал
    }

    public override void Tick(double levelTimeSec) { }

    public override void Dispose()
    {
        foreach (var point in _points)
            if (GodotObject.IsInstanceValid(point))
                point.QueueFree();
        _points.Clear();
    }
}
