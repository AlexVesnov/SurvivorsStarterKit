using System;

namespace SuperheroSurvivors.Core;

/// M7: чистая математика game feel — юнит-тесты без Godot-рантайма.
public static class GameFeelMath
{
    /// Hit-stop только на заметных попаданиях: способности/криты с уроном
    /// не ниже порога. Авто-оружие бьёт часто — стоп на каждую пулю дёргал
    /// бы картинку (плейтест-ориентир: стоп должен «подчёркивать», а не мешать).
    public static bool ShouldHitStop(float amount, bool isAbility, bool isCrit, float minDamage)
        => (isAbility || isCrit) && amount >= minDamage;

    /// Слияние запросов таймскейла: действует сильнейший (меньший масштаб);
    /// слабый запрос во время более сильного игнорируется; равный — продлевает.
    public static (float Scale, float Duration) MergeRequest(
        float activeScale, float activeLeftSec, float newScale, float newDurationSec)
    {
        if (activeLeftSec <= 0f) return (newScale, newDurationSec);
        if (newScale < activeScale) return (newScale, newDurationSec);
        if (Math.Abs(newScale - activeScale) < 0.001f)
            return (activeScale, Math.Max(activeLeftSec, newDurationSec));
        return (activeScale, activeLeftSec);
    }

    /// Затухание тряски: линейное к нулю.
    public static float Decay(float strength, float decayPerSec, float deltaSec)
        => Math.Max(0f, strength - decayPerSec * deltaSec);

    /// Смещение камеры: три синусоиды на несоизмеримых частотах — дешёвый
    /// «шум» без ресурсов NoiseTexture. Y занижен (тряска вверх-вниз режет глаз).
    public static (float X, float Y, float Z) ShakeOffset(float amplitude, double t)
        => (amplitude * (float)Math.Sin(t * 1.0),
            amplitude * 0.6f * (float)Math.Sin(t * 1.7 + 1.3),
            amplitude * (float)Math.Sin(t * 1.3 + 2.1));
}
