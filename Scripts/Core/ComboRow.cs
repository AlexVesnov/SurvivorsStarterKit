using System;
using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Итог закрытой связки — входные данные для финишера (ComboFinisher).
/// Наполняется ComboRow при закрытии ряда.
public sealed class ComboChainResolution
{
    public int Length;                 // число ударов в связке (1..5)
    public IReadOnlyList<ComboBranch> Branches = Array.Empty<ComboBranch>();
    public string LastWeaponId = "";   // оружие последнего удара
    public char LastSymbol = '?';      // символ последнего удара (UI)
    public int Green, Yellow, Red;     // счётчики мостиков
    public double Multiplier = 1.0;    // итоговый множитель мостиков
}

/// Тюнинг комбо-ряда. Единый источник чисел для рантайма и тестов;
/// в Godot зеркалируется ресурсом ComboTuning (Resources/Combos).
public struct ComboTuningParams
{
    public double WindowSec;   // окно связки, сек — от ПЕРВОГО удара
    public int MaxHits;        // закрытие связки после N ударов
    public double GreenBonus;  // +7.5% за зелёный мостик
    public double YellowBonus; // 0 за жёлтый
    public double RedBonus;    // −7.5% за красный
    public double SmallFactor; // малый удар каждого каста (0.5×база)
    public double FinisherMult;// длинная связка: 1 удар 3×база×множитель
    public double SingleComp;  // компенсация одиночного каста (0.5×база)

    public static ComboTuningParams Default => new()
    {
        WindowSec = 1.5, MaxHits = 5,
        GreenBonus = 0.075, YellowBonus = 0.0, RedBonus = -0.075,
        SmallFactor = 0.5, FinisherMult = 3.0, SingleComp = 0.5,
    };
}

/// Стейт-машина комбо-ряда (M6.2). Чистая логика вне Godot.
///
/// Правила (согласованы с владельцем 14.10):
///  • Каждый каст способности — удар, регистрируется здесь.
///  • Связка открывается первым ударом и закрывается по истечении окна
///    от ПЕРВОГО удара либо при MaxHits ударах — что раньше.
///  • В момент закрытия возвращается resolution через out-параметр
///    TryRegisterHit / Tick; рантайм исполняет финишер.
public sealed class ComboRow
{
    private readonly ComboTuningParams _t;
    private readonly List<ComboBranch> _branches = new();
    private readonly List<string> _weaponIds = new();
    private readonly List<char> _symbols = new();
    private double _openedAt = -1; // < 0 — связки нет
    private int _green, _yellow, _red;

    public ComboRow(ComboTuningParams tuning) { _t = tuning; }

    public bool IsOpen => _openedAt >= 0;
    public int OpenLength => _branches.Count;
    public double OpenedAt => _openedAt;
    public double WindowSec => _t.WindowSec;
    public IReadOnlyList<ComboBranch> OpenBranches => _branches;
    public IReadOnlyList<char> OpenSymbols => _symbols;
    public IReadOnlyList<string> OpenWeaponIds => _weaponIds;
    public (int g, int y, int r) OpenBridges => (_green, _yellow, _red);

    /// Доля остатка окна (1 = только открылась, 0 = закроется сейчас).
    /// 1, когда связки нет.
    public double WindowFraction(double now)
    {
        if (!IsOpen || _t.WindowSec <= 0) return 1.0;
        double left = _t.WindowSec - (now - _openedAt);
        return left <= 0 ? 0.0 : left / _t.WindowSec;
    }

    /// Регистрация удара. Возвращает true, если этим ударом закрылась
    /// предыдущая связка — тогда resolution надо исполнить финишером.
    public bool TryRegisterHit(ComboBranch branch, string weaponId, char symbol, double now,
        out ComboChainResolution resolution)
    {
        resolution = null;
        if (IsOpen && IsExpired(now))
        {
            resolution = Close();
            // после закрытия старая связка ушла в resolution — открываем новую ниже
        }
        else if (IsOpen && _branches.Count >= _t.MaxHits)
        {
            resolution = Close();
        }

        // мостик между соседними ударами текущей (возможно, новой) связки
        if (IsOpen && _branches.Count > 0)
        {
            switch (ComboMath.ClassifyBridge(_branches[^1], branch))
            {
                case ComboMath.BridgeKind.SameBranch: _green++; break;
                case ComboMath.BridgeKind.Antipode: _red++; break;
                default: _yellow++; break;
            }
        }

        if (!IsOpen) _openedAt = now;
        _branches.Add(branch);
        _weaponIds.Add(weaponId ?? "");
        _symbols.Add(symbol);

        // закрытие по числу ударов прямо на этом ударе
        if (_branches.Count >= _t.MaxHits)
        {
            var r = Close();
            if (resolution == null) resolution = r;
            else throw new InvalidOperationException("два resolution за один удар — не бывает");
        }
        return resolution != null;
    }

    /// Тик от времени: закрытие по истечении окна без новых ударов.
    public bool Tick(double now, out ComboChainResolution resolution)
    {
        resolution = null;
        if (IsOpen && IsExpired(now)) resolution = Close();
        return resolution != null;
    }

    public void Reset() => CloseSilent();

    private bool IsExpired(double now) => (now - _openedAt) > _t.WindowSec;

    private ComboChainResolution Close()
    {
        var r = new ComboChainResolution
        {
            Length = _branches.Count,
            Branches = _branches.ToArray(),
            LastWeaponId = _weaponIds.Count > 0 ? _weaponIds[^1] : "",
            LastSymbol = _symbols.Count > 0 ? _symbols[^1] : '?',
            Green = _green, Yellow = _yellow, Red = _red,
            Multiplier = ComboMath.BridgeMultiplier(_green, _yellow, _red,
                _t.GreenBonus, _t.YellowBonus, _t.RedBonus),
        };
        CloseSilent();
        return r;
    }

    private void CloseSilent()
    {
        _branches.Clear();
        _weaponIds.Clear();
        _symbols.Clear();
        _green = _yellow = _red = 0;
        _openedAt = -1;
    }
}
