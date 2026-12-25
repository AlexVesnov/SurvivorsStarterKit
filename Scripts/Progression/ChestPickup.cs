using Godot;
using SuperheroSurvivors.Core;

/// Сундук с картой усиления (M4, гемблинг enrage): подбор = пауза + выбор
/// 1 из 3 из пула сундуков (M9.1е, дизайн 4а): только оружие и механики
/// оружия, ранг не ниже синего. Визуал (15.12) — технологичный ящик из
/// двух моделей: основание pickup_stash_base.glb + крышка pickup_stash_lid.glb
/// (у крышки три части; звезда отделена — ей задано покачивание, идея
/// владельца при импорте модели).
public partial class ChestPickup : Node3D
{
    public string Rarity = "normal"; // normal/strong/super — телеметрия калибровки

    private const float CollectDistance = 1.0f;
    private const float Lifetime = 60f;
    /// Высота основания ящика — крышка садится сверху (из bounds GLB).
    private const float BaseHeight = 0.6f;
    /// Амплитуда покачивания звезды, градусы.
    private const float StarRockDeg = 8f;
    /// Период покачивания звезды, сек.
    private const float StarRockSec = 2.2f;

    private double _lifetime;
    private bool _opening;
    private Node3D _star;
    private double _starTime;

    public override void _Ready()
    {
        var baseScene = GD.Load<PackedScene>(
            "res://Objects/Models/Environment/Crate and token/pickup_stash_base.glb");
        if (baseScene != null)
            AddChild(baseScene.Instantiate<Node3D>());

        var lidScene = GD.Load<PackedScene>(
            "res://Objects/Models/Environment/Crate and token/pickup_stash_lid.glb");
        if (lidScene != null)
        {
            var lid = lidScene.Instantiate<Node3D>();
            lid.Position = new Vector3(0, BaseHeight, 0);
            AddChild(lid);
            // Звезда — отдельная часть крышки (tripo_part_1), ей качаем.
            _star = lid.FindChild("tripo_part_1", recursive: true, owned: false) as Node3D;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_star != null)
        {
            _starTime += delta;
            _star.RotationDegrees = new Vector3(0f, 0f,
                Mathf.Sin((float)_starTime * Mathf.Tau / StarRockSec) * StarRockDeg);
        }

        if (_opening) return;

        _lifetime += delta;
        if (_lifetime > Lifetime)
        {
            QueueFree();
            return;
        }

        var player = GameManager.Instance?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        if (GameManager.Instance.IsLevelUpActive) return; // витрина занята

        float dist = (player.GlobalPosition - GlobalPosition).Length();
        if (dist > CollectDistance) return;

        _opening = true;
        _ = OpenAsync();
    }

    private async System.Threading.Tasks.Task OpenAsync()
    {
        var gameManager = GameManager.Instance;
        gameManager.GetTree().Paused = true;

        var options = ChestPool.Roll(gameManager.Player, 3);
        if (options.Count == 0) // пул пуст (всё на максимуме) — пустой сундук
        {
            gameManager.GetTree().Paused = false;
            QueueFree();
            return;
        }

        var result = await gameManager.UpgradeView.WaitChoiceAsync(options, chestMode: true);
        var picked = result.Option;
        picked.Apply(gameManager.Player);
        gameManager.UpgradeView.ClearChoices();
        GameEvents.RaiseChestOpened(picked.Title);
        RunTelemetry.ChestOpened(Rarity, picked.Title);

        gameManager.GetTree().Paused = false;
        QueueFree();
    }
}
