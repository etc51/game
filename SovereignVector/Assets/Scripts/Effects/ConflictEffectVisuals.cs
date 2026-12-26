using UnityEngine;

/// <summary>A pooled route and one moving marker. The container itself is never scaled.</summary>
internal sealed class ConflictUnitVisual
{
    static readonly Vector3[] OutlinePoints =
    {
        new Vector3(-0.82f, 0f, -0.62f),
        new Vector3(0.72f, 0f, 0f),
        new Vector3(-0.82f, 0f, 0.62f),
        new Vector3(-0.48f, 0f, 0f),
        new Vector3(-0.82f, 0f, -0.62f)
    };

    readonly GameObject container;
    readonly Transform mover;
    readonly SpriteRenderer sprite;
    readonly LineRenderer route;
    readonly LineRenderer outline;
    readonly LineRenderer countRing;
    readonly bool hasLineMaterial;
    int count = 1;
    bool global;
    float unitPixels;

    public ConflictUnitVisual(Transform parent, int index, Material lineMaterial, int sortingOrder)
    {
        container = new GameObject("SV_Operation_" + index.ToString("00"));
        container.transform.SetParent(parent, false);

        var routeObject = new GameObject("Route");
        routeObject.transform.SetParent(container.transform, false);
        route = CreateLine(routeObject, lineMaterial, sortingOrder, true);
        route.numCornerVertices = 2;
        route.numCapVertices = 2;

        var moverObject = new GameObject("Marker");
        moverObject.transform.SetParent(container.transform, false);
        mover = moverObject.transform;

        var spriteObject = new GameObject("Sprite");
        spriteObject.transform.SetParent(mover, false);
        spriteObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        sprite = spriteObject.AddComponent<SpriteRenderer>();
        sprite.sortingOrder = sortingOrder + 2;

        var outlineObject = new GameObject("VectorOutline");
        outlineObject.transform.SetParent(mover, false);
        outline = CreateLine(outlineObject, lineMaterial, sortingOrder + 3, false);
        outline.positionCount = OutlinePoints.Length;
        outline.SetPositions(OutlinePoints);
        outline.loop = false;

        var ringObject = new GameObject("AggregateRing");
        ringObject.transform.SetParent(mover, false);
        countRing = CreateLine(ringObject, lineMaterial, sortingOrder + 3, false);
        const int ringSegments = 24;
        countRing.positionCount = ringSegments;
        for (var i = 0; i < ringSegments; i++)
        {
            var angle = i * Mathf.PI * 2f / ringSegments;
            countRing.SetPosition(i, new Vector3(Mathf.Cos(angle) * 0.82f, 0f, Mathf.Sin(angle) * 0.82f));
        }
        countRing.loop = true;

        // Reuse Unity's SpriteRenderer default material: no runtime shader lookup or missing pink material.
        if (lineMaterial == null)
            lineMaterial = sprite.sharedMaterial;
        route.sharedMaterial = lineMaterial;
        outline.sharedMaterial = lineMaterial;
        countRing.sharedMaterial = lineMaterial;
        hasLineMaterial = lineMaterial != null;
        route.enabled = hasLineMaterial;
        outline.enabled = hasLineMaterial;
        countRing.enabled = hasLineMaterial;
        container.SetActive(false);
    }

    public bool Active
    {
        get { return container.activeSelf; }
    }

    public void Activate(ConflictUnitKind kind, Vector3[] routePoints, int aggregateCount,
        bool isGlobal, ConflictEffectAssets assets, float pixels, float routeWidthPixels,
        Color routeColor, Color fallbackColor, float spriteForwardOffset)
    {
        global = isGlobal;
        count = Mathf.Max(1, aggregateCount);
        unitPixels = pixels;

        var art = global ? null : assets.Unit(kind);
        sprite.sprite = art != null ? art : assets.FallbackUnit(global ? ConflictUnitKind.Generic : kind);
        sprite.color = art != null ? Color.white : fallbackColor;
        sprite.enabled = sprite.sprite != null;

        if (hasLineMaterial)
        {
            route.enabled = true;
            route.positionCount = routePoints.Length;
            route.SetPositions(routePoints);
            route.startColor = new Color(routeColor.r, routeColor.g, routeColor.b, 0.10f);
            route.endColor = new Color(routeColor.r, routeColor.g, routeColor.b, global ? 0.28f : 0.46f);
            route.widthMultiplier = routeWidthPixels;

            outline.enabled = !global && art == null;
            outline.startColor = fallbackColor;
            outline.endColor = fallbackColor;
            countRing.startColor = fallbackColor;
            countRing.endColor = fallbackColor;
        }
        else
        {
            route.enabled = false;
            outline.enabled = false;
            countRing.enabled = false;
        }

        mover.localRotation = Quaternion.Euler(0f, spriteForwardOffset, 0f);
        container.SetActive(true);
        UpdateAggregateRing();
    }

    public void SetPose(Vector3 position, Vector3 tangent, float progress, float worldPerPixel,
        float routeWidthPixels, Color routeColor, float spriteForwardOffset)
    {
        mover.position = position;
        var flatTangent = new Vector2(tangent.x, tangent.z);
        var heading = flatTangent.sqrMagnitude > 0.000001f
            ? Mathf.Atan2(flatTangent.y, flatTangent.x) * Mathf.Rad2Deg
            : 0f;
        mover.rotation = Quaternion.Euler(0f, spriteForwardOffset - heading, 0f);

        var nativeSize = 1f;
        if (sprite.sprite != null)
        {
            var bounds = sprite.sprite.bounds.size;
            nativeSize = Mathf.Max(0.0001f, Mathf.Max(bounds.x, bounds.y));
        }
        var aggregateScale = 1f + Mathf.Min(0.30f, Mathf.Log(count + 1f, 2f) * 0.07f);
        var desiredPixels = unitPixels * (global ? aggregateScale : 1f);
        var scale = desiredPixels * worldPerPixel / nativeSize;
        mover.localScale = Vector3.one * scale;

        if (!hasLineMaterial)
            return;

        route.widthMultiplier = Mathf.Max(0.00001f, routeWidthPixels * worldPerPixel);
        var routeAlpha = Mathf.Lerp(0.46f, 0.18f, Mathf.Clamp01(progress));
        route.startColor = new Color(routeColor.r, routeColor.g, routeColor.b, routeAlpha * 0.25f);
        route.endColor = new Color(routeColor.r, routeColor.g, routeColor.b, routeAlpha);

        var localLineWidth = Mathf.Max(0.00001f, 1.35f * worldPerPixel / Mathf.Max(0.00001f, scale));
        outline.widthMultiplier = localLineWidth;
        countRing.widthMultiplier = localLineWidth;
        UpdateAggregateRing();
    }

    void UpdateAggregateRing()
    {
        if (hasLineMaterial)
            countRing.enabled = count > 1;
    }

    public void Release()
    {
        container.SetActive(false);
        sprite.sprite = null;
        if (hasLineMaterial)
            route.positionCount = 0;
        count = 1;
    }

    static LineRenderer CreateLine(GameObject target, Material material, int sortingOrder, bool worldSpace)
    {
        var line = target.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = worldSpace;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.sortingOrder = sortingOrder;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        line.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        line.enabled = material != null;
        return line;
    }
}

/// <summary>A pooled flipbook flash with three flat, softly fading smoke sprites.</summary>
internal sealed class ConflictBurstVisual
{
    static readonly Vector2[] SmokeOffsets =
    {
        new Vector2(-0.8f, 0.1f),
        new Vector2(0.65f, 0.45f),
        new Vector2(0.05f, -0.55f)
    };

    readonly GameObject container;
    readonly SpriteRenderer flash;
    readonly SpriteRenderer[] smoke = new SpriteRenderer[3];
    Vector3 origin;
    int count;
    bool global;
    float age;
    float duration;
    ConflictEffectAssets assets;

    public ConflictBurstVisual(Transform parent, int index, int sortingOrder)
    {
        container = new GameObject("SV_Burst_" + index.ToString("00"));
        container.transform.SetParent(parent, false);

        var flashObject = new GameObject("Flipbook");
        flashObject.transform.SetParent(container.transform, false);
        flashObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        flash = flashObject.AddComponent<SpriteRenderer>();
        flash.sortingOrder = sortingOrder + 1;

        for (var i = 0; i < smoke.Length; i++)
        {
            var smokeObject = new GameObject("Smoke_" + i);
            smokeObject.transform.SetParent(container.transform, false);
            smokeObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            smoke[i] = smokeObject.AddComponent<SpriteRenderer>();
            smoke[i].sortingOrder = sortingOrder;
        }

        container.SetActive(false);
    }

    public bool Active
    {
        get { return container.activeSelf; }
    }

    public float NormalizedAge
    {
        get { return duration > 0f ? age / duration : 1f; }
    }

    public void Activate(Vector3 position, int aggregateCount, bool isGlobal,
        ConflictEffectAssets effectAssets, float worldPerPixel)
    {
        origin = position;
        count = Mathf.Max(1, aggregateCount);
        global = isGlobal;
        assets = effectAssets;
        age = 0f;
        duration = global ? 0.85f : 1.15f;

        flash.sprite = assets.ExplosionFrames.Length > 0 ? assets.ExplosionFrames[0] : assets.FallbackExplosion;
        flash.enabled = flash.sprite != null;
        flash.color = new Color(1f, 0.64f, 0.25f, 1f);
        flash.transform.position = origin;

        for (var i = 0; i < smoke.Length; i++)
        {
            smoke[i].sprite = assets.Smoke;
            smoke[i].enabled = assets.Smoke != null;
            smoke[i].color = new Color(0.36f, 0.40f, 0.42f, 0f);
            smoke[i].transform.position = origin;
        }

        container.SetActive(true);
        Tick(0f, worldPerPixel);
    }

    public bool Tick(float deltaTime, float worldPerPixel)
    {
        age += deltaTime;
        const float flashDuration = 0.55f;
        var flashT = Mathf.Clamp01(age / flashDuration);

        if (age >= flashDuration)
        {
            flash.enabled = false;
        }
        else
        {
            flash.enabled = true;
            if (assets.ExplosionFrames.Length > 0)
            {
                var frameIndex = Mathf.Min(assets.ExplosionFrames.Length - 1,
                    Mathf.FloorToInt(flashT * assets.ExplosionFrames.Length));
                flash.sprite = assets.ExplosionFrames[frameIndex];
            }
            else
            {
                flash.sprite = assets.FallbackExplosion;
            }

            var alpha = Mathf.Sin((1f - flashT) * Mathf.PI * 0.5f);
            flash.color = new Color(1f, Mathf.Lerp(0.42f, 0.72f, 1f - flashT), 0.22f, alpha);
            var countScale = 1f + Mathf.Min(0.30f, (count - 1) * 0.035f);
            var pixels = Mathf.Lerp(20f, global ? 34f : 46f, flashT) * countScale;
            SetSpriteScale(flash, pixels, worldPerPixel);
        }

        for (var i = 0; i < smoke.Length; i++)
        {
            var localAge = Mathf.Max(0f, age - i * 0.07f);
            var t = Mathf.Clamp01(localAge / duration);
            var drift = SmokeOffsets[i];
            var rise = (8f + i * 2f) * localAge;
            smoke[i].transform.position = origin + new Vector3(
                (drift.x * 9f * localAge) * worldPerPixel,
                0f,
                (rise + drift.y * 5f * localAge) * worldPerPixel);
            var alpha = localAge <= 0f ? 0f : Mathf.Sin(t * Mathf.PI) * 0.30f;
            smoke[i].color = new Color(0.38f, 0.42f, 0.44f, alpha);
            SetSpriteScale(smoke[i], Mathf.Lerp(15f, global ? 26f : 34f, t), worldPerPixel);
        }

        if (age < duration)
            return true;

        container.SetActive(false);
        return false;
    }

    public void Release()
    {
        age = 0f;
        container.SetActive(false);
        flash.sprite = null;
        for (var i = 0; i < smoke.Length; i++)
            smoke[i].sprite = null;
    }

    static void SetSpriteScale(SpriteRenderer renderer, float pixels, float worldPerPixel)
    {
        if (renderer.sprite == null)
            return;
        var size = renderer.sprite.bounds.size;
        var nativeSize = Mathf.Max(0.0001f, Mathf.Max(size.x, size.y));
        renderer.transform.localScale = Vector3.one * (pixels * worldPerPixel / nativeSize);
    }
}
