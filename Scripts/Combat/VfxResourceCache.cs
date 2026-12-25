using Godot;
using System.Collections.Generic;

namespace SuperheroSurvivors.Combat;

/// Ресурсы без Node/owner-ссылок могут переживать reload. Материалы ядра
/// дублируются только при построении нового pooled-узла, не при каждой вспышке.
public static class VfxResourceCache
{
    private const string TexDir = "res://Objects/Textures/Fx/";
    private static readonly Dictionary<string, Texture2D> Textures = new();
    private static readonly Dictionary<string, PackedScene> Scenes = new();
    private static readonly Dictionary<string, StandardMaterial3D> MaterialTemplates = new();
    private static QuadMesh _unitQuad;
    private static ParticleProcessMaterial _sparksProcess;
    private static ParticleProcessMaterial _dustProcess;
    private static ParticleProcessMaterial _fireProcess;
    private static ParticleProcessMaterial _smokeProcess;
    private static CurveTexture _smokeScale;

    public static QuadMesh UnitQuad => _unitQuad ??= new QuadMesh { Size = Vector2.One };

    public static Texture2D Texture(string name)
    {
        if (Textures.TryGetValue(name, out var texture)) return texture;
        texture = GD.Load<Texture2D>(TexDir + name + ".png");
        Textures[name] = texture;
        return texture;
    }

    public static PackedScene PackedScene(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (Scenes.TryGetValue(path, out var scene)) return scene;
        scene = GD.Load<PackedScene>(path);
        if (scene != null) Scenes[path] = scene;
        return scene;
    }

    public static StandardMaterial3D CreateSpriteMaterial(string textureName, Color color,
        bool additive, bool billboard = true)
    {
        string key = textureName + "|" + additive + "|" + billboard;
        if (!MaterialTemplates.TryGetValue(key, out var template))
        {
            template = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoTexture = Texture(textureName),
                EmissionEnabled = true,
                EmissionEnergyMultiplier = additive ? 2.1f : 0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
                BillboardMode = billboard
                    ? BaseMaterial3D.BillboardModeEnum.Enabled
                    : BaseMaterial3D.BillboardModeEnum.Disabled,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            MaterialTemplates[key] = template;
        }
        var material = (StandardMaterial3D)template.Duplicate();
        SetColor(material, color);
        return material;
    }

    public static void SetColor(StandardMaterial3D material, Color color)
    {
        if (material == null) return;
        material.AlbedoColor = color;
        material.Emission = color;
    }

    public static ParticleProcessMaterial SparksProcess => _sparksProcess ??=
        new ParticleProcessMaterial
        {
            Direction = Vector3.Up, Spread = 180f,
            InitialVelocityMin = 11f * 0.45f, InitialVelocityMax = 11f,
            Gravity = new Vector3(0, -13f, 0), ScaleMin = 0.08f, ScaleMax = 0.18f,
        };

    public static ParticleProcessMaterial DustProcess => _dustProcess ??=
        new ParticleProcessMaterial
        {
            Direction = Vector3.Up, Spread = 180f,
            InitialVelocityMin = 5f * 0.45f, InitialVelocityMax = 5f,
            Gravity = new Vector3(0, -13f, 0), ScaleMin = 0.25f, ScaleMax = 0.6f,
        };

    public static ParticleProcessMaterial FireProcess => _fireProcess ??=
        new ParticleProcessMaterial
        {
            Direction = Vector3.Up, Spread = 55f,
            InitialVelocityMin = 2.5f, InitialVelocityMax = 5f,
            Gravity = new Vector3(0, 2f, 0), ScaleMin = 0.35f, ScaleMax = 0.7f,
        };

    public static ParticleProcessMaterial SmokeProcess
    {
        get
        {
            if (_smokeProcess != null) return _smokeProcess;
            _smokeProcess = new ParticleProcessMaterial
            {
                Direction = Vector3.Up, Spread = 35f,
                InitialVelocityMin = 0.8f, InitialVelocityMax = 1.6f,
                Gravity = new Vector3(0, 1.2f, 0), ScaleCurve = SmokeScale,
            };
            return _smokeProcess;
        }
    }

    private static CurveTexture SmokeScale
    {
        get
        {
            if (_smokeScale != null) return _smokeScale;
            var curve = new Curve();
            curve.AddPoint(new Vector2(0, 0.4f));
            curve.AddPoint(new Vector2(1, 1.5f));
            _smokeScale = new CurveTexture { Curve = curve };
            return _smokeScale;
        }
    }
}
