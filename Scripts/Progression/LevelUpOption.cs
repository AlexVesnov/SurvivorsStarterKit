using System;

/// Один вариант на выбор при левел-апе («1 из 4», модель Brotato).
/// Rarity — ранг редкости (дизайн v2.1): цвет рамки карточки.
/// null — безранговая опция (апгрейды оружий: ранг получат в сундуках, 1е).
public class LevelUpOption
{
    public string Title { get; }
    public string Description { get; }
    public SuperheroSurvivors.Core.RarityRank? Rarity { get; }
    public Action<Player> Apply { get; }

    public LevelUpOption(string title, string description, Action<Player> apply,
        SuperheroSurvivors.Core.RarityRank? rarity = null)
    {
        Title = title;
        Description = description;
        Apply = apply;
        Rarity = rarity;
    }
}
