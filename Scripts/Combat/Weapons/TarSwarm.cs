using Godot;
using System;
using System.Collections.Generic;
using SuperheroSurvivors.Combat;
using SuperheroSurvivors.Core;

/// Ветка «Рой» Тарантула (15.12) — мехопаучки как оружие-командование
/// (решение владельца: не отдельные юниты, а AutoWeapon с особой
/// механикой; паучки НЕ являются целями для врагов). Один класс на
/// четыре предмета, режим выбирается по WeaponId:
/// — tar_spider_poison (руки): до Amount ядовитых паучков ползают вокруг
///   героя на уровне ног, кусают ближайших (яд — из конфига уровня);
/// — tar_spider_bomb (руки): раз в кулдаун Amount взрывных паучков бегут
///   к ближайшим целям и взрываются (AoE);
/// — tar_back_spider_heavy (спина): один тяжёлый паук, стреляет по
///   дальним целям и усиливает остальных пауков (+50% урона, пока жив);
/// — tar_back_spider_atomic (спина): раз в кулдаун спавнит атомного паука:
///   3 с каждую секунду рождает взрывного, затем сам идёт к цели и
///   взрывается в большом радиусе.
///
/// Роевой модуль (wpn_tarantul_swarm_module.glb) — общий визуальный якорь
/// ветки (решение владельца 15.12): парит над героем, из его нижнего люка
/// «выпадают» паучки. Создаётся первым живым предметом роя, шарится
/// статически между экземплярами, удаляется с последним.
public partial class TarSwarm : AutoWeapon
{
    private const string ModelDir = "res://Objects/Models/Heroes/Tarantul/weapon/";
    private const string ModuleModel = ModelDir + "wpn_tarantul_swarm_module.glb";
    private const string PoisonModel = ModelDir + "wpn_tarantul_spider_poison.glb";
    private const string BombModel = ModelDir + "wpn_tarantul_spider_bomb.glb";
    private const string HeavyModel = ModelDir + "wpn_tarantul_spider_heavy.glb";
    private const string AtomicModel = ModelDir + "wpn_tarantul_spider_atomic.glb";

    /// Паучки держатся вокруг героя на этом радиусе (мир, метры).
    private const float OrbitRadius = 1.5f;
    /// Скорость догона взрывного паука, м/с.
    private const float BombRunSpeed = 7f;
    /// Дальность касания взрыва от цели.
    private const float BombTriggerDist = 0.9f;
    /// Время жизни взрывного паука без контакта (взрывается на месте).
    private const float BombFuseSec = 6f;
    /// Множитель урона пауков, пока жив тяжёлый паук.
    private const float HeavyBuffMult = 1.5f;
    /// Радиус взрыва взрывного паука (если в уровне не задан AreaRadius).
    private const float DefaultBombRadius = 2.2f;
    /// Радиус взрыва атомного паука.
    private const float AtomicRadius = 4.5f;
    /// Положение роевого модуля относительно героя — калибровка владельца
    /// 20.12 (Tools/calib_loadout_tarantul.tscn, узел Swarm/swarm_module:
    /// правее и выше головы). Из нижнего люка «выпадают» паучки.
    private static readonly Vector3 ModuleOffset = new(-1.929231f, 3.900369f, 1.809587f);
    private const float ModuleScale = 3.0f;
    /// Скорость падения паучка из люка на землю, м/с.
    private const float SpiderFallSpeed = 7f;
    /// Масштабы моделей пауков — калибровка владельца 20.12 (там же).
    private static readonly Dictionary<string, float> ModelScales = new()
    {
        [PoisonModel] = 1.0f,
        [BombModel] = 1.0f,
        [HeavyModel] = 2.5f,
        [AtomicModel] = 2.0f,
    };

    /// «Синхрон» (чутьё): следующий укус/выстрел каждого паука ×2 —
    /// взводится статически, съедается первым же ударом роя.
    private static float _syncMult = 1f;
    /// Владельцы живых тяжёлых пауков и пользователи модуля — реестры,
    /// а не перезаписываемый каждым тиком счётчик. Уход старой сцены не
    /// обнуляет регистрацию уже созданного нового экземпляра.
    private static readonly HashSet<TarSwarm> _heavyOwners = new();
    private static readonly HashSet<TarSwarm> _moduleOwners = new();
    private static Node3D _module;
    private static float _moduleTime;

    private class Spider
    {
        public Node3D Node;
        public float BiteCd;        // пер-кулдаун укуса/выстрела
        public float OrbitAngle;    // угол в орбите вокруг героя
        public bool Explosive;      // бегёт к цели и взрывается
        public bool Atomic;         // спавнит взрывных 3 с, потом сам взрывается
        public float Fuse;          // таймер жизни взрывного/атомного
        public int Spawned;         // атомный: сколько взрывных порождено
        public float SpawnCd;       // атомный: обратный отсчёт до порождения
        public Vector3 Target;      // атомный: точка финального взрыва
        public Enemy Chosen;        // взрывной: выбранная цель
        public float AnimT;         // фаза процедурной анимации
    }

    private readonly List<Spider> _spiders = new();

    public override void _Ready()
    {
        base._Ready();
        _moduleOwners.Add(this);
    }

    public override void _ExitTree()
    {
        foreach (var s in _spiders)
            s.Node?.QueueFree();
        _spiders.Clear();
        _lastPos.Clear();
        _heavyOwners.Remove(this);
        _moduleOwners.Remove(this);
        if (_moduleOwners.Count == 0)
        {
            if (_module != null && GodotObject.IsInstanceValid(_module))
                _module.QueueFree();
            _module = null;
        }
    }

    public static void ResetForNewRun()
    {
        _syncMult = 1f;
        _heavyOwners.Clear();
        _moduleOwners.Clear();
        _moduleTime = 0f;
        if (_module != null && GodotObject.IsInstanceValid(_module))
            _module.QueueFree();
        _module = null;
    }

    /// Запрос «Синхрона»: все пауки немедленно кусают, следующий удар ×2.
    public static void RequestSyncVolley() => _syncMult = 2f;

    protected override void OnAttackReady()
    {
        switch (WeaponId)
        {
            case "tar_spider_poison":
                MaintainPersistent((int)Current.Amount, PoisonModel, explosive: false);
                break;
            case "tar_back_spider_heavy":
                MaintainPersistent(1, HeavyModel, explosive: false);
                break;
            case "tar_spider_bomb":
                for (int i = 0; i < Current.Amount; i++)
                    SpawnExplosive(FindTarget(), BombModel, AtomicRadius: false);
                break;
            case "tar_back_spider_atomic":
                SpawnAtomic();
                break;
        }
    }

    /// Держит число постоянных пауков (ядовитые/тяжёлый) равным want.
    private void MaintainPersistent(int want, string model, bool explosive)
    {
        int alive = 0;
        foreach (var s in _spiders)
            if (!s.Explosive && !s.Atomic) alive++;
        for (int i = alive; i < want; i++)
        {
            var node = SpawnModel(model);
            if (node == null) return;
            _spiders.Add(new Spider
            {
                Node = node,
                BiteCd = GD.Randf() * 0.5f,
                OrbitAngle = GD.Randf() * Mathf.Tau,
            });
        }
    }

    private Spider SpawnExplosive(Enemy target, string model, bool AtomicRadius)
    {
        var node = SpawnModel(model);
        if (node == null) return null;
        var spider = new Spider
        {
            Node = node,
            Explosive = true,
            Fuse = BombFuseSec,
            Chosen = target,
        };
        _spiders.Add(spider);
        return spider;
    }

    /// Атомный паук: 3 с каждую секунду рождает взрывного, затем сам
    /// идёт к ближайшей цели и взрывается в большом радиусе.
    private void SpawnAtomic()
    {
        var node = SpawnModel(AtomicModel);
        if (node == null) return;
        var target = FindTarget();
        _spiders.Add(new Spider
        {
            Node = node,
            Atomic = true,
            Fuse = 12f, // общий фитиль: 3 с порождений + дорога к цели
            SpawnCd = 1f,
            Target = target != null ? target.GlobalPosition : GlobalPosition + GlobalTransform.Basis.Z * 4f,
        });
    }

    private Node3D SpawnModel(string path)
    {
        var scene = GD.Load<PackedScene>(path);
        if (scene == null)
        {
            GD.PushWarning($"TarSwarm: не загрузился {path}");
            return null;
        }
        var node = scene.Instantiate<Node3D>();
        GetTree()?.CurrentScene?.AddChild(node);
        node.Scale = Vector3.One * (ModelScales.TryGetValue(path, out var s) ? s : 1.0f);
        // Рождаются в нижнем люке роевого модуля и падают на землю.
        node.GlobalPosition = HatchPos();
        return node;
    }

    /// Нижний люк роевого модуля (мир).
    private Vector3 HatchPos() => GlobalPosition + ModuleOffset;

    protected override void OnTick(double delta)
    {
        float dt = (float)delta;
        UpdateModule(dt);
        // Любой владелец с живым тяжёлым пауком усиливает весь рой. Другой
        // heavy-экземпляр без паука больше не стирает чужую регистрацию.
        if (WeaponId == "tar_back_spider_heavy")
        {
            bool alive = false;
            foreach (var s in _spiders)
                if (!s.Explosive && !s.Atomic
                    && s.Node != null && GodotObject.IsInstanceValid(s.Node))
                {
                    alive = true;
                    break;
                }
            if (alive) _heavyOwners.Add(this);
            else _heavyOwners.Remove(this);
        }
        for (int i = _spiders.Count - 1; i >= 0; i--)
        {
            var s = _spiders[i];
            if (s.Node == null || !GodotObject.IsInstanceValid(s.Node))
            {
                _lastPos.Remove(s);
                _spiders.RemoveAt(i);
                continue;
            }
            if (s.Atomic) TickAtomic(s, dt);
            else if (s.Explosive) TickBomb(s, dt);
            else TickPersistent(s, dt);
            if (!_spiders.Contains(s)) continue; // взрыв уже удалил запись
            AnimateSpider(s, dt);
            // «Выпали из люка»: пока выше земли — оседаем (взрывные/атомные
            // сами по Y не двигаются, постоянные и так лерпятся к орбите).
            var gp = s.Node.GlobalPosition;
            if (gp.Y > 0.01f)
                s.Node.GlobalPosition = new Vector3(gp.X, Mathf.Max(0f, gp.Y - SpiderFallSpeed * dt), gp.Z);
        }
    }

    private void UpdateModule(float dt)
    {
        if (_module == null || !GodotObject.IsInstanceValid(_module))
        {
            var scene = GD.Load<PackedScene>(ModuleModel);
            if (scene == null) return;
            _module = scene.Instantiate<Node3D>();
            _module.Scale = Vector3.One * ModuleScale;
            GetTree()?.CurrentScene?.AddChild(_module);
        }
        _moduleTime += dt;
        Vector3 pos = GlobalPosition + ModuleOffset
            + Vector3.Up * (0.08f * Mathf.Sin(_moduleTime * 2.2f));
        _module.GlobalPosition = pos;
        _module.Rotation = new Vector3(0f, _moduleTime * 0.8f, 0f);
    }

    /// Процедурная «анимация ног»: модель паука — единый меш без скелета
    /// (Tripo), пошаговую анимацию лап не сделать. Вместо неё — суетливая
    /// раскачка корпуса в движении (быстрый крен + лёгкий кивок) и тихое
    /// покачивание на месте: на игровом масштабе читается как бег лапок.
    private void AnimateSpider(Spider s, float dt)
    {
        var node = s.Node;
        if (node == null || !GodotObject.IsInstanceValid(node)) return;
        s.AnimT += dt;
        bool running = s.Explosive || s.Atomic;
        float drive = running ? 1f : 0.55f; // бегущие раскачиваются сильнее
        float roll = Mathf.Sin(s.AnimT * (running ? 22f : 12f)) * 0.16f * drive;
        float pitch = Mathf.Sin(s.AnimT * (running ? 17f : 9f)) * 0.07f * drive;
        float yaw = node.Rotation.Y;
        // Бегущие поворачивают корпус по ходу движения (модель смотрит +Z).
        if (running)
        {
            if (!_lastPos.TryGetValue(s, out var prev))
            {
                _lastPos[s] = node.GlobalPosition; // первый кадр — без разворота
            }
            else
            {
                var v = node.GlobalPosition - prev;
                if (v.LengthSquared() > 0.0004f)
                    yaw = Mathf.Atan2(v.X, v.Z);
                _lastPos[s] = node.GlobalPosition;
            }
        }
        node.Rotation = new Vector3(pitch, yaw, roll);
    }

    private readonly Dictionary<Spider, Vector3> _lastPos = new();

    /// Ядовитый/тяжёлый паук: орбита вокруг героя + укус/выстрел по цели.
    private void TickPersistent(Spider s, float dt)
    {
        s.OrbitAngle += dt * 0.9f;
        Vector3 want = GlobalPosition + new Vector3(
            Mathf.Cos(s.OrbitAngle), 0f, Mathf.Sin(s.OrbitAngle)) * OrbitRadius;
        var node = s.Node;
        node.GlobalPosition = node.GlobalPosition.Lerp(want, Mathf.Min(1f, dt * 5f));

        s.BiteCd -= dt;
        if (s.BiteCd > 0f) return;
        var target = NearestEnemyTo(node.GlobalPosition, AttackRangeOf());
        if (target == null) return;
        s.BiteCd = Mathf.Max(Current.CooldownSec * 0.5f, 0.4f);

        float mult = (_heavyOwners.Count > 0 ? HeavyBuffMult : 1f) * ConsumeSync();
        bool heavy = WeaponId == "tar_back_spider_heavy";
        DealDamage(target, Current.Damage * mult);
        if (heavy)
            Fx.MuzzleFlash(this, node.GlobalPosition + Vector3.Up * 0.4f, Config.Tint, 0.7f,
                (target.GlobalPosition - node.GlobalPosition).Normalized());
        else
            Fx.Flash(this, target.GlobalPosition, Config.Tint, 0.5f, 0.1f);
    }

    /// Взрывной паук: бежит к цели, при касании (или по фитилю) — взрыв.
    private void TickBomb(Spider s, float dt)
    {
        s.Fuse -= dt;
        var node = s.Node;
        Enemy target = s.Chosen != null && GodotObject.IsInstanceValid(s.Chosen) && !s.Chosen.IsDead
            ? s.Chosen
            : s.Chosen = NearestEnemyTo(node.GlobalPosition, EffectiveRange());
        if (target != null)
        {
            Vector3 to = target.GlobalPosition - node.GlobalPosition;
            to.Y = 0f;
            float dist = to.Length();
            if (dist > BombTriggerDist)
                node.GlobalPosition += to / dist * BombRunSpeed * dt;
            else
                s.Fuse = 0f; // касание — подрыв
        }
        if (s.Fuse <= 0f)
        {
            float radius = Current.AreaRadius > 0f ? Current.AreaRadius : DefaultBombRadius;
            Explode(node.GlobalPosition, radius, Current.Damage);
            node.QueueFree();
            _lastPos.Remove(s);
            _spiders.Remove(s);
        }
    }

    /// Атомный паук: первые 3 с каждую секунду рождает взрывного,
    /// затем идёт к цели и взрывается в большом радиусе.
    private void TickAtomic(Spider s, float dt)
    {
        s.Fuse -= dt;
        var node = s.Node;

        if (s.Spawned < 3)
        {
            s.SpawnCd -= dt;
            if (s.SpawnCd <= 0f)
            {
                s.Spawned++;
                s.SpawnCd = 1f;
                SpawnExplosive(NearestEnemyTo(node.GlobalPosition, EffectiveRange()), BombModel, false);
            }
            return; // пока порождает — стоит на месте
        }

        Vector3 to = s.Target - node.GlobalPosition;
        to.Y = 0f;
        float dist = to.Length();
        bool arrived = dist <= BombTriggerDist;
        if (!arrived && s.Fuse > 0f)
            node.GlobalPosition += to / Mathf.Max(dist, 0.01f) * BombRunSpeed * dt;

        if (arrived || s.Fuse <= 0f)
        {
            Explode(node.GlobalPosition, AtomicRadius, Current.Damage);
            node.QueueFree();
            _lastPos.Remove(s);
            _spiders.Remove(s);
        }
    }

    private float ConsumeSync()
    {
        float m = _syncMult;
        _syncMult = 1f;
        return m;
    }

    private void Explode(Vector3 pos, float radius, float damage)
    {
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy)) continue;
            Vector3 to = enemy.GlobalPosition - pos;
            to.Y = 0f;
            if (to.LengthSquared() > radius * radius) continue;
            DealDamage(enemy, damage);
        }
        Fx.Explosion(this, pos, radius, Config.Tint, life: 0.35f, withLight: false);
    }

    private Enemy NearestEnemyTo(Vector3 pos, float range)
    {
        Enemy best = null;
        float bestSq = range * range;
        foreach (var enemy in GameManager.Instance.Enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.IsDead) continue;
            float d = enemy.GlobalPosition.DistanceSquaredTo(pos);
            if (d <= bestSq) { bestSq = d; best = enemy; }
        }
        return best;
    }

    private float AttackRangeOf() => Mathf.Max(EffectiveRange(), 2.5f);
}
