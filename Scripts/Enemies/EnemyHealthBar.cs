using Godot;
using SuperheroSurvivors.Core;

/// Полоска HP над боссом/мини-боссом (M3): красная, билборд, рисуется через SubViewport.
/// Переиспользуемый компонент — вешается ребёнком в префаб любого «большого» врага.
/// Обычная орда без полосок: это маркер элитной цели, а не общий индикатор урона.
public partial class EnemyHealthBar : Node3D
{
    private Enemy _enemy;
    private ProgressBar _bar;

    public override void _Ready()
    {
        _enemy = GetParentOrNull<Enemy>();
        if (_enemy == null) return;

        // Текстуру назначаем ИЗ КОДА, а не в .tscn: ViewportTexture в сцене —
        // ресурс, общий между инстансами, и при рантайм-спавне боссов ломается
        // (полоска то есть, то нет — ловили на плейтесте). GetTexture() привязывает
        // спрайт к вьюпорту КОНКРЕТНОГО экземпляра. UpdateMode.Always снимает
        // зависимость от непредсказуемого WHEN_VISIBLE у вложенного SubViewport.
        var viewport = GetNode<SubViewport>("SubViewport");
        viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        GetNode<Sprite3D>("Sprite3D").Texture = viewport.GetTexture();

        _bar = GetNode<ProgressBar>("SubViewport/ProgressBar");
        float maxHp = Mathf.Max(1f, _enemy.Lifepoints); // к спавну HP уже домножен (время/манекен)
        _bar.MaxValue = maxHp;
        _bar.Value = maxHp;

        GameEvents.EnemyDamaged += OnEnemyDamaged;
        GameEvents.EnemyDied += OnEnemyDied;
    }

    private void OnEnemyDamaged(Enemy enemy, DamageResult _)
    {
        if (enemy != _enemy) return;
        _bar.Value = Mathf.Max(0, _enemy.Lifepoints);
    }

    private void OnEnemyDied(Enemy enemy, DamageResult info)
    {
        if (enemy != _enemy) return;
        Unsubscribe();
        QueueFree(); // вместе с врагом сцена всё равно уйдёт, но явно — надёжнее при рестарте
    }

    public override void _ExitTree() => Unsubscribe();

    private void Unsubscribe()
    {
        GameEvents.EnemyDamaged -= OnEnemyDamaged;
        GameEvents.EnemyDied -= OnEnemyDied;
    }
}
