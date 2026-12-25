using System;
using System.Collections.Generic;

namespace SuperheroSurvivors.Core;

/// Итог корректной возрастающей последовательности парных способностей.
public sealed class ComboChainResolution
{
    public int Length;
    public IReadOnlyList<ComboBranch> Branches = Array.Empty<ComboBranch>();
    public string LastWeaponInstanceId = "";
    public char LastSymbol = '?';
    public int Green, Yellow, Red;
    public double Multiplier = 1.0;
}

public struct ComboTuningParams
{
    public double WindowSec;
    public int MaxHits; // максимум способностей: 4 при пяти оружиях
    public double GreenBonus;
    public double YellowBonus;
    public double RedBonus;
    public double SmallFactor; // legacy-поле ресурса; урон пары его не использует
    public double FinisherMult;
    public double SingleComp;  // legacy-поле; одиночный каст не финиширует

    public static ComboTuningParams Default => new()
    {
        WindowSec = 1.5, MaxHits = 4,
        GreenBonus = 0.075, YellowBonus = 0.0, RedBonus = -0.075,
        SmallFactor = 0.5, FinisherMult = 3.0, SingleComp = 0.5,
    };
}

/// Ряд принимает только следующую по индексу соседнюю способность:
/// 0 (A+B) → 1 (B+C) → 2 (C+D) → 3 (D+E). Первым можно начать с любой пары;
/// повтор/нарушение порядка молча сбрасывает старый ряд и открывает новый.
/// Финишер возможен только для корректной последовательности длины 2+.
public sealed class ComboRow
{
    private readonly ComboTuningParams _t;
    private readonly List<ComboBranch> _branches = new();
    private readonly List<string> _weaponInstanceIds = new();
    private readonly List<char> _symbols = new();
    private double _openedAt = -1;
    private int _green, _yellow, _red;
    private int _expectedPairIndex;

    public ComboRow(ComboTuningParams tuning) { _t = tuning; }

    public bool IsOpen => _openedAt >= 0;
    public int OpenLength => _branches.Count;
    public double OpenedAt => _openedAt;
    public double WindowSec => _t.WindowSec;
    public int ExpectedPairIndex => IsOpen ? _expectedPairIndex : 0;
    public IReadOnlyList<ComboBranch> OpenBranches => _branches;
    public IReadOnlyList<char> OpenSymbols => _symbols;
    public IReadOnlyList<string> OpenWeaponInstanceIds => _weaponInstanceIds;
    public (int g, int y, int r) OpenBridges => (_green, _yellow, _red);

    public double WindowFraction(double now)
    {
        if (!IsOpen || _t.WindowSec <= 0) return 1.0;
        double left = _t.WindowSec - (now - _openedAt);
        return left <= 0 ? 0.0 : left / _t.WindowSec;
    }

    public bool TryRegisterHit(int pairIndex, ComboBranch branch, string weaponInstanceId,
        char symbol, double now, out ComboChainResolution resolution)
    {
        resolution = null;
        if (pairIndex < 0 || pairIndex >= _t.MaxHits)
        {
            CloseSilent();
            return false;
        }

        if (IsOpen && IsExpired(now))
            resolution = Close(); // одиночный ряд вернёт null

        if (IsOpen && pairIndex != _expectedPairIndex)
        {
            // Ошибка порядка не превращает предыдущий префикс в финишер.
            CloseSilent();
            resolution = null;
        }

        if (IsOpen && _branches.Count > 0)
        {
            switch (ComboMath.ClassifyBridge(_branches[^1], branch))
            {
                case ComboMath.BridgeKind.SameBranch: _green++; break;
                case ComboMath.BridgeKind.Antipode: _red++; break;
                default: _yellow++; break;
            }
        }
        else _openedAt = now;

        _branches.Add(branch);
        _weaponInstanceIds.Add(weaponInstanceId ?? "");
        _symbols.Add(symbol);
        _expectedPairIndex = pairIndex + 1;

        // Последняя доступная способность закрывает корректный ряд сразу.
        if (pairIndex == _t.MaxHits - 1 && _branches.Count >= 2)
        {
            var completed = Close();
            if (resolution == null) resolution = completed;
        }
        return resolution != null;
    }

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
        if (_branches.Count < 2)
        {
            CloseSilent();
            return null;
        }
        var result = new ComboChainResolution
        {
            Length = _branches.Count,
            Branches = _branches.ToArray(),
            LastWeaponInstanceId = _weaponInstanceIds.Count > 0 ? _weaponInstanceIds[^1] : "",
            LastSymbol = _symbols.Count > 0 ? _symbols[^1] : '?',
            Green = _green, Yellow = _yellow, Red = _red,
            Multiplier = ComboMath.BridgeMultiplier(_green, _yellow, _red,
                _t.GreenBonus, _t.YellowBonus, _t.RedBonus),
        };
        CloseSilent();
        return result;
    }

    private void CloseSilent()
    {
        _branches.Clear();
        _weaponInstanceIds.Clear();
        _symbols.Clear();
        _green = _yellow = _red = 0;
        _openedAt = -1;
        _expectedPairIndex = 0;
    }
}
