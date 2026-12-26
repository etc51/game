using System;
using System.Collections.Generic;
using UnityEngine;

internal enum ConflictUnitKind
{
    Generic,
    Jet,
    Tank,
    Ship,
    Missile
}

/// <summary>
/// Loads optional art once and owns only the runtime assets created by this effects module.
/// Missing unit art is represented by simple light-coloured markers, never by a missing material.
/// </summary>
internal sealed class ConflictEffectAssets : IDisposable
{
    const int MarkerSize = 64;

    readonly List<Texture2D> ownedTextures = new List<Texture2D>();
    readonly List<Sprite> ownedSprites = new List<Sprite>();
    readonly Dictionary<ConflictUnitKind, Sprite> unitSprites = new Dictionary<ConflictUnitKind, Sprite>();
    readonly Dictionary<ConflictUnitKind, Sprite> fallbackUnits = new Dictionary<ConflictUnitKind, Sprite>();

    public Sprite[] ExplosionFrames { get; private set; } = Array.Empty<Sprite>();
    public Sprite FallbackExplosion { get; private set; }
    public Sprite Smoke { get; private set; }
    public bool Loaded { get; private set; }

    public void Load()
    {
        if (Loaded)
            return;

        Loaded = true;
        LoadUnit(ConflictUnitKind.Jet, "jet");
        LoadUnit(ConflictUnitKind.Tank, "tank");
        LoadUnit(ConflictUnitKind.Ship, "ship");
        LoadUnit(ConflictUnitKind.Missile, "missile");

        var frames = new List<Sprite>();
        for (var i = 0; i < 64; i++)
        {
            var frame = Resources.Load<Sprite>("Effects/explosion_" + i.ToString("00"));
            if (frame == null)
                break;
            frames.Add(frame);
        }
        ExplosionFrames = frames.ToArray();

        foreach (ConflictUnitKind kind in Enum.GetValues(typeof(ConflictUnitKind)))
            fallbackUnits[kind] = CreateMarkerSprite(kind);

        FallbackExplosion = CreateExplosionSprite();
        Smoke = CreateSmokeSprite();
    }

    public Sprite Unit(ConflictUnitKind kind)
    {
        return unitSprites.TryGetValue(kind, out var sprite) ? sprite : null;
    }

    public Sprite FallbackUnit(ConflictUnitKind kind)
    {
        return fallbackUnits.TryGetValue(kind, out var sprite) ? sprite : fallbackUnits[ConflictUnitKind.Generic];
    }

    void LoadUnit(ConflictUnitKind kind, string resourceName)
    {
        var sprite = Resources.Load<Sprite>("Units/" + resourceName);
        if (sprite != null)
            unitSprites[kind] = sprite;
    }

    Sprite CreateMarkerSprite(ConflictUnitKind kind)
    {
        var pixels = new Color[MarkerSize * MarkerSize];
        for (var y = 0; y < MarkerSize; y++)
        {
            for (var x = 0; x < MarkerSize; x++)
            {
                var px = ((x + 0.5f) / MarkerSize) * 2f - 1f;
                var py = ((y + 0.5f) / MarkerSize) * 2f - 1f;
                var alpha = MarkerMask(kind, px, py) ? 1f : 0f;
                pixels[y * MarkerSize + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        return CreateSprite("SV_VectorMarker_" + kind, pixels);
    }

    static bool MarkerMask(ConflictUnitKind kind, float x, float y)
    {
        switch (kind)
        {
            case ConflictUnitKind.Jet:
                return PointInTriangle(x, y, -0.62f, -0.42f, 0.72f, 0f, -0.62f, 0.42f)
                       || (Mathf.Abs(y) < 0.07f && x > -0.82f && x < -0.35f);
            case ConflictUnitKind.Tank:
                return (Mathf.Abs(x) < 0.56f && Mathf.Abs(y) < 0.34f)
                       || (x > 0.05f && x < 0.82f && Mathf.Abs(y) < 0.065f)
                       || (x * x + y * y < 0.20f * 0.20f);
            case ConflictUnitKind.Ship:
                return PointInTriangle(x, y, -0.68f, -0.35f, 0.78f, 0f, -0.68f, 0.35f)
                       || (x > -0.35f && x < 0.15f && Mathf.Abs(y) < 0.43f);
            case ConflictUnitKind.Missile:
                return (x > -0.70f && x < 0.30f && Mathf.Abs(y) < 0.13f)
                       || PointInTriangle(x, y, 0.18f, -0.22f, 0.78f, 0f, 0.18f, 0.22f)
                       || PointInTriangle(x, y, -0.72f, -0.30f, -0.35f, 0f, -0.72f, 0.30f);
            default:
                var diamond = Mathf.Abs(x) + Mathf.Abs(y);
                return (diamond < 0.74f && diamond > 0.50f) || (x * x + y * y < 0.10f * 0.10f);
        }
    }

    static bool PointInTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
    {
        var d1 = Sign(px, py, ax, ay, bx, by);
        var d2 = Sign(px, py, bx, by, cx, cy);
        var d3 = Sign(px, py, cx, cy, ax, ay);
        var hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
        var hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(hasNegative && hasPositive);
    }

    static float Sign(float px, float py, float ax, float ay, float bx, float by)
    {
        return (px - bx) * (ay - by) - (ax - bx) * (py - by);
    }

    Sprite CreateSmokeSprite()
    {
        var pixels = new Color[MarkerSize * MarkerSize];
        for (var y = 0; y < MarkerSize; y++)
        {
            for (var x = 0; x < MarkerSize; x++)
            {
                var px = ((x + 0.5f) / MarkerSize) * 2f - 1f;
                var py = ((y + 0.5f) / MarkerSize) * 2f - 1f;
                var radius = Mathf.Sqrt(px * px + py * py);
                var alpha = Mathf.Pow(Mathf.Clamp01(1f - radius), 1.7f) * 0.72f;
                pixels[y * MarkerSize + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        return CreateSprite("SV_SoftSmoke", pixels);
    }

    Sprite CreateExplosionSprite()
    {
        var pixels = new Color[MarkerSize * MarkerSize];
        for (var y = 0; y < MarkerSize; y++)
        {
            for (var x = 0; x < MarkerSize; x++)
            {
                var px = ((x + 0.5f) / MarkerSize) * 2f - 1f;
                var py = ((y + 0.5f) / MarkerSize) * 2f - 1f;
                var radius = Mathf.Sqrt(px * px + py * py);
                var angle = Mathf.Atan2(py, px);
                var starRadius = 0.56f + 0.22f * Mathf.Cos(angle * 8f);
                var alpha = Mathf.Clamp01((starRadius - radius) * 9f);
                alpha = Mathf.Max(alpha, Mathf.Clamp01((0.34f - radius) * 8f));
                pixels[y * MarkerSize + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        return CreateSprite("SV_VectorExplosion", pixels);
    }

    Sprite CreateSprite(string name, Color[] pixels)
    {
        var texture = new Texture2D(MarkerSize, MarkerSize, TextureFormat.RGBA32, false, false)
        {
            name = name + "_Texture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels(pixels);
        texture.Apply(false, false);

        var sprite = Sprite.Create(texture, new Rect(0f, 0f, MarkerSize, MarkerSize),
            new Vector2(0.5f, 0.5f), MarkerSize, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        ownedTextures.Add(texture);
        ownedSprites.Add(sprite);
        return sprite;
    }

    public void Dispose()
    {
        foreach (var sprite in ownedSprites)
        {
            if (sprite != null)
                UnityEngine.Object.Destroy(sprite);
        }
        foreach (var texture in ownedTextures)
        {
            if (texture != null)
                UnityEngine.Object.Destroy(texture);
        }
        ownedSprites.Clear();
        ownedTextures.Clear();
        unitSprites.Clear();
        fallbackUnits.Clear();
        ExplosionFrames = Array.Empty<Sprite>();
        Loaded = false;
    }
}
