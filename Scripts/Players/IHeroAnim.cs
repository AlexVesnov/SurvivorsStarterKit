using Godot;

namespace SuperheroSurvivors.Players;

/// Общий контракт анимационных контроллеров героя (HeroAnimationController
/// для OMA, RicochetAnimationController для Рикошета). Player держит ссылку
/// через интерфейс — не важно, какой герой выбран.
public interface IHeroAnimController
{
    bool HasAnimations { get; }
    void PlayDash();
    void PlayHit();
    void PlayDeath();
    float DeathClipLength { get; }
}

/// Хуки боевой анимации, которые авто-оружие может дергать у визуала
/// героя: рикошетный рубящий взмах при атаке мили-оружия. Реализует
/// RicochetAnimationController; у OMA ноды с интерфейсом нет — вызов
/// просто пропускается.
public interface IHeroCombatFx
{
    /// Рикошет: одноразовый верхний взмах (кинжал/меч) по стороне руки.
    void PlayMeleeSwing(string weaponId, int slotInstance);

    /// Тарантул: одноразовый полнотелый клип «Паучий прыжок» (спина).
    /// У Рикошета нет такого клипа — вызов пропускается (пустая реализация).
    void PlayJump();

    /// Тарантул: верхняя часть тела — одноразовый бросок (паутинная бомба,
    /// спина). У Рикошета — пустая реализация.
    void PlayThrow();

    /// Элементалист: двуручный каст стихии («fire» / «air») — клипы
    /// Standing_2H_Magic_Attack_*. У остальных героев — пустая реализация.
    void PlayTwoHand(string element);
}
