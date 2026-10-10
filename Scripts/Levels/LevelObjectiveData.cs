using Godot;

namespace SuperheroSurvivors.Levels;

/// База данных задачи этажа (M4). Гейт выхода с уровня (DRG:S-стиль,
/// решение владельца): пока задача не выполнена — портал закрыт.
/// Типы задач — наследники (данные, не свитчи в коде), как оружия на AutoWeapon.
/// Фабрика-метод: данные сами создают свой исполнитель.
[GlobalClass]
public partial class LevelObjectiveData : Resource
{
    /// Для телеметрии и UI: короткое имя типа («Точки», «Цель»).
    [Export] public string DisplayName { get; set; } = "Задача";

    /// Создать исполнителя задачи. Реализуют наследники данных.
    /// Virtual, не abstract: генератор Godot не принимает абстрактные
    /// члены в GlobalClass-ресурсах.
    public virtual LevelObjective Create(GameManager gameManager) => null;
}
