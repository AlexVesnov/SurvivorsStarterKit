using Godot;

/// Иконки дебафов героя под полосой HP (калибровка врагов 20.12):
/// замедление от Скачка/Дубинки — снежинка + остаток секунд.
/// Поллинг каждый кадр — дёшево (одна проверка времени), события не нужны.
public partial class PlayerStatusHud : HBoxContainer
{
    private TextureRect _slowIcon;
    private Label _slowTimer;

    public override void _Ready()
    {
        _slowIcon = GetNode<TextureRect>("SlowIcon");
        _slowTimer = GetNode<Label>("SlowTimer");
    }

    public override void _Process(double delta)
    {
        var gm = GameManager.Instance;
        var player = gm != null ? gm.Player : null;
        bool slowed = player != null && GodotObject.IsInstanceValid(player) && player.IsSlowed;
        Visible = slowed;
        if (slowed)
            _slowTimer.Text = Mathf.CeilToInt(player.SlowTimeLeft).ToString();
    }
}
