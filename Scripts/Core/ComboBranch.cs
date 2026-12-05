namespace SuperheroSurvivors.Core;

/// Ветки авто-оружий One-Man-Army (дизайн-документ, раздел 5).
/// Комбо-ряд строится из ударов оружия разных веток; «мостики» между
/// соседними ударами определяются парой веток (ComboMath.ClassifyBridge).
public enum ComboBranch
{
    Arsenal = 0,    // Оружейная: grom, myasorubka, dalnoboy, kuvarda, zalp, cyclon
    Melee = 1,      // Мили: titan_blades, electro_sabres, plasmatron, chain_blades, aegis, tolchok
    Tech = 2,       // Технологичная (M6.3)
    Robo = 3,       // Роботизированная (M6.3)
}
