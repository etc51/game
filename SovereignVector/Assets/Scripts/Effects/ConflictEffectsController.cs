using System;
using System.Collections.Generic;
using SovereignVector.Map;
using UnityEngine;

/// <summary>
/// Event-driven, pooled conflict visualisation for the 2.5D map.
/// This component never creates simulation events and never starts background effects.
/// </summary>
[DisallowMultipleComponent]
public sealed class ConflictEffectsController : MonoBehaviour
{
    public const int MaxOperationalObjects = 12;
    public const int MaxGlobalMarkers = 12;
    public const int MaxConcurrentBursts = 8;

    const double GlobalCellDegrees = 12.0;

    static readonly Color JetColor = new Color(0.38f, 0.84f, 0.91f, 1f);
    static readonly Color TankColor = new Color(0.45f, 0.79f, 0.60f, 1f);
    static readonly Color ShipColor = new Color(0.45f, 0.65f, 0.91f, 1f);
    static readonly Color MissileColor = new Color(0.94f, 0.64f, 0.29f, 1f);
    static readonly Color GenericColor = new Color(0.94f, 0.64f, 0.29f, 1f);

    [Header("Integration")]
    [SerializeField] Camera viewCamera;
    [SerializeField] bool followCameraScale = true;
    [SerializeField] bool forcedOperationalMode;
    [SerializeField, Min(0.05f)] float operationalOrthographicSize = 3f;

    [Header("Motion")]
    [SerializeField, Min(0.1f)] float defaultDuration = 2.4f;
    [SerializeField, Range(8, 48)] int routeSegments = 24;
    [SerializeField, Min(0f)] float routeHeight = 0.12f;
    [SerializeField, Min(0f)] float missileArcHeight = 1.2f;
    [SerializeField] float spriteForwardOffset = 90f;

    [Header("Screen-space readability")]
    [SerializeField, Min(8f)] float operationalMarkerPixels = 30f;
    [SerializeField, Min(8f)] float globalMarkerPixels = 20f;
    [SerializeField, Min(0.25f)] float routeWidthPixels = 1.25f;
    [SerializeField] int sortingOrder = 40;

    readonly List<ConflictUnitVisual> unitPool = new List<ConflictUnitVisual>(MaxOperationalObjects);
    readonly List<ConflictBurstVisual> burstPool = new List<ConflictBurstVisual>(MaxConcurrentBursts);
    readonly List<Operation> activeOperations = new List<Operation>(MaxOperationalObjects);
    readonly HashSet<string> activeOperationIds = new HashSet<string>(StringComparer.Ordinal);
    readonly ConflictEffectAssets assets = new ConflictEffectAssets();

    WorldMapController map;
    Material lineMaterial;

    public int ActiveOperationCount
    {
        get { return activeOperations.Count; }
    }

    public int ActiveBurstCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < burstPool.Count; i++)
            {
                if (burstPool[i].Active)
                    count++;
            }
            return count;
        }
    }

    /// <summary>Connects the map and loads optional Resources art. Safe to call again after ClearAll.</summary>
    public void Initialize(WorldMapController map)
    {
        ClearAll();
        this.map = map;
        if (this.map == null)
        {
            Debug.LogError("ConflictEffectsController.Initialize requires a WorldMapController.", this);
            return;
        }

        assets.Load();
        lineMaterial = Resources.Load<Material>("Materials/EffectsLine");
        ResolveCamera();
    }

    /// <summary>
    /// Visualises one already-resolved simulation event. A non-empty operationId is deduplicated
    /// only while its (possibly aggregated) visual is active.
    /// </summary>
    public void PlayOperation(string operationId, string kind,
        double fromLon, double fromLat, double toLon, double toLat, float duration)
    {
        if (map == null)
        {
            Debug.LogWarning("ConflictEffectsController.PlayOperation ignored: Initialize(map) was not completed.", this);
            return;
        }
        if (!IsFinite(fromLon) || !IsFinite(fromLat) || !IsFinite(toLon) || !IsFinite(toLat))
        {
            Debug.LogWarning("ConflictEffectsController.PlayOperation ignored non-finite coordinates.", this);
            return;
        }

        var id = string.IsNullOrEmpty(operationId) ? null : operationId;
        if (id != null && !activeOperationIds.Add(id))
            return;

        var unitKind = ParseKind(kind);
        var global = !IsOperational();
        fromLon = NormalizeLongitude(fromLon);
        toLon = NormalizeLongitude(toLon);
        fromLat = ClampLatitude(fromLat);
        toLat = ClampLatitude(toLat);
        var visualDuration = SanitizeDuration(duration);

        if (global)
        {
            var key = GlobalKey.Create(unitKind, fromLon, fromLat, toLon, toLat);
            var existing = FindExactGlobal(key);
            if (existing != null)
            {
                Merge(existing, id, visualDuration);
                return;
            }
        }

        if (activeOperations.Count >= MaxOperationalObjects)
        {
            var aggregate = FindNearest(unitKind, fromLon, fromLat, toLon, toLat, global);
            if (aggregate != null)
            {
                Merge(aggregate, id, visualDuration);
                return;
            }
        }

        Vector3[] route;
        try
        {
            route = BuildRoute(unitKind, fromLon, fromLat, toLon, toLat);
        }
        catch (Exception exception)
        {
            if (id != null)
                activeOperationIds.Remove(id);
            Debug.LogWarning("ConflictEffectsController could not build an operation route: " + exception.Message, this);
            return;
        }

        var view = RentUnit();
        if (view == null)
        {
            var aggregate = FindNearest(unitKind, fromLon, fromLat, toLon, toLat, global);
            if (aggregate != null)
            {
                Merge(aggregate, id, visualDuration);
                return;
            }

            if (id != null)
                activeOperationIds.Remove(id);
            return;
        }

        var operation = new Operation
        {
            Kind = unitKind,
            FromLon = fromLon,
            FromLat = fromLat,
            ToLon = toLon,
            ToLat = toLat,
            Duration = visualDuration,
            Global = global,
            Route = route,
            View = view,
            Count = 1,
            Key = GlobalKey.Create(unitKind, fromLon, fromLat, toLon, toLat)
        };
        if (id != null)
            operation.EventIds.Add(id);
        activeOperations.Add(operation);

        var color = KindColor(unitKind);
        view.Activate(unitKind, route, 1, global, assets,
            global ? globalMarkerPixels : operationalMarkerPixels,
            routeWidthPixels, color, color, spriteForwardOffset);
        SampleRoute(route, 0f, out var position, out var tangent);
        view.SetPose(position, tangent, 0f, WorldUnitsPerPixel(), routeWidthPixels, color, spriteForwardOffset);
    }

    /// <summary>Immediately returns every route, marker, flash and smoke sprite to its pool.</summary>
    public void ClearAll()
    {
        for (var i = 0; i < activeOperations.Count; i++)
            activeOperations[i].View.Release();
        activeOperations.Clear();
        activeOperationIds.Clear();

        for (var i = 0; i < burstPool.Count; i++)
            burstPool[i].Release();
    }

    /// <summary>Optional UI bridge. Overrides camera-based scale detection until UseAutomaticScaleMode.</summary>
    public void SetOperationalMode(bool operational)
    {
        forcedOperationalMode = operational;
        followCameraScale = false;
    }

    /// <summary>Restores automatic mode selection using the orthographic camera zoom.</summary>
    public void UseAutomaticScaleMode()
    {
        followCameraScale = true;
    }

    void Update()
    {
        if (map == null)
            return;

        ResolveCamera();
        var deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        var worldPerPixel = WorldUnitsPerPixel();
        for (var i = activeOperations.Count - 1; i >= 0; i--)
        {
            var operation = activeOperations[i];
            operation.Elapsed += deltaTime;
            var progress = Mathf.Clamp01(operation.Elapsed / operation.Duration);
            SampleRoute(operation.Route, progress, out var position, out var tangent);
            var color = KindColor(operation.Kind);
            operation.View.SetPose(position, tangent, progress, worldPerPixel,
                routeWidthPixels, color, spriteForwardOffset);

            if (progress < 1f)
                continue;

            SpawnBurst(operation.Route[operation.Route.Length - 1], operation.Count, operation.Global, worldPerPixel);
            ReleaseOperationAt(i);
        }

        for (var i = 0; i < burstPool.Count; i++)
        {
            if (burstPool[i].Active)
                burstPool[i].Tick(deltaTime, worldPerPixel);
        }
    }

    void Merge(Operation target, string id, float newDuration)
    {
        if (id != null)
            target.EventIds.Add(id);
        target.Count++;
        target.Duration = Mathf.Max(target.Duration, target.Elapsed + newDuration);
    }

    Operation FindExactGlobal(GlobalKey key)
    {
        for (var i = 0; i < activeOperations.Count; i++)
        {
            var operation = activeOperations[i];
            if (operation.Global && operation.Key.Equals(key))
                return operation;
        }
        return null;
    }

    Operation FindNearest(ConflictUnitKind kind, double fromLon, double fromLat,
        double toLon, double toLat, bool global)
    {
        Operation best = null;
        var bestScore = double.MaxValue;
        for (var i = 0; i < activeOperations.Count; i++)
        {
            var candidate = activeOperations[i];
            var fromLonDelta = LongitudeDelta(fromLon, candidate.FromLon);
            var toLonDelta = LongitudeDelta(toLon, candidate.ToLon);
            var fromLatDelta = fromLat - candidate.FromLat;
            var toLatDelta = toLat - candidate.ToLat;
            var score = fromLonDelta * fromLonDelta + toLonDelta * toLonDelta
                        + fromLatDelta * fromLatDelta + toLatDelta * toLatDelta;
            if (candidate.Global != global)
                score += 1000000.0;
            if (candidate.Kind != kind)
                score += 100000.0;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        return best;
    }

    ConflictUnitVisual RentUnit()
    {
        for (var i = 0; i < unitPool.Count; i++)
        {
            if (!unitPool[i].Active)
                return unitPool[i];
        }
        if (unitPool.Count >= MaxOperationalObjects)
            return null;

        var view = new ConflictUnitVisual(transform, unitPool.Count, lineMaterial, sortingOrder);
        unitPool.Add(view);
        return view;
    }

    void ReleaseOperationAt(int index)
    {
        var operation = activeOperations[index];
        foreach (var id in operation.EventIds)
            activeOperationIds.Remove(id);
        operation.View.Release();
        activeOperations.RemoveAt(index);
    }

    void SpawnBurst(Vector3 position, int count, bool global, float worldPerPixel)
    {
        ConflictBurstVisual selected = null;
        for (var i = 0; i < burstPool.Count; i++)
        {
            if (!burstPool[i].Active)
            {
                selected = burstPool[i];
                break;
            }
        }

        if (selected == null && burstPool.Count < MaxConcurrentBursts)
        {
            selected = new ConflictBurstVisual(transform, burstPool.Count, sortingOrder + 20);
            burstPool.Add(selected);
        }

        if (selected == null)
        {
            for (var i = 0; i < burstPool.Count; i++)
            {
                if (selected == null || burstPool[i].NormalizedAge > selected.NormalizedAge)
                    selected = burstPool[i];
            }
        }

        selected.Activate(position, count, global, assets, worldPerPixel);
    }

    Vector3[] BuildRoute(ConflictUnitKind kind, double fromLon, double fromLat, double toLon, double toLat)
    {
        var points = new Vector3[routeSegments + 1];
        var start = GeoToWorld(fromLon, fromLat, routeHeight);
        var end = GeoToWorld(toLon, toLat, routeHeight);
        var flatDelta = new Vector2(end.x - start.x, end.z - start.z);
        var normal = flatDelta.sqrMagnitude > 0.000001f
            ? new Vector3(-flatDelta.y, 0f, flatDelta.x).normalized
            : Vector3.zero;
        var bend = RouteBend(kind) * flatDelta.magnitude;
        var longitudeDelta = LongitudeDelta(fromLon, toLon);

        for (var i = 0; i <= routeSegments; i++)
        {
            var t = (float)i / routeSegments;
            var lon = NormalizeLongitude(fromLon + longitudeDelta * t);
            var lat = Mathf.Lerp((float)fromLat, (float)toLat, t);
            var height = routeHeight;
            if (kind == ConflictUnitKind.Missile)
                height += missileArcHeight * Mathf.Sin(t * Mathf.PI);
            var point = GeoToWorld(lon, lat, height);
            point += normal * (bend * Mathf.Sin(t * Mathf.PI));
            points[i] = point;
        }

        points[0] = start;
        points[points.Length - 1] = end;
        return points;
    }

    Vector3 GeoToWorld(double longitude, double latitude, float height)
    {
        return map.GeoToWorld((float)longitude, (float)latitude, height);
    }

    static void SampleRoute(Vector3[] route, float progress, out Vector3 position, out Vector3 tangent)
    {
        progress = Mathf.Clamp01(progress);
        var scaled = progress * (route.Length - 1);
        var index = Mathf.Min(route.Length - 2, Mathf.FloorToInt(scaled));
        var local = scaled - index;
        position = Vector3.LerpUnclamped(route[index], route[index + 1], local);

        var previous = Mathf.Max(0, index - 1);
        var next = Mathf.Min(route.Length - 1, index + 2);
        tangent = route[next] - route[previous];
        if (tangent.sqrMagnitude < 0.000001f)
            tangent = route[index + 1] - route[index];
        if (tangent.sqrMagnitude < 0.000001f)
            tangent = Vector3.right;
    }

    bool IsOperational()
    {
        if (!followCameraScale)
            return forcedOperationalMode;
        ResolveCamera();
        return viewCamera != null && viewCamera.orthographic
               && viewCamera.orthographicSize <= operationalOrthographicSize;
    }

    void ResolveCamera()
    {
        if (viewCamera == null)
            viewCamera = Camera.main;
    }

    float WorldUnitsPerPixel()
    {
        ResolveCamera();
        if (viewCamera == null || !viewCamera.orthographic)
            return 0.01f;
        var screenHeight = Screen.height > 0 ? Screen.height : 1080;
        return Mathf.Max(0.000001f, viewCamera.orthographicSize * 2f / screenHeight);
    }

    static ConflictUnitKind ParseKind(string kind)
    {
        if (string.IsNullOrWhiteSpace(kind))
            return ConflictUnitKind.Generic;

        switch (kind.Trim().ToLowerInvariant())
        {
            case "jet":
            case "air":
            case "aircraft":
            case "airstrike":
                return ConflictUnitKind.Jet;
            case "tank":
            case "ground":
            case "land":
                return ConflictUnitKind.Tank;
            case "ship":
            case "naval":
            case "fleet":
                return ConflictUnitKind.Ship;
            case "missile":
            case "rocket":
                return ConflictUnitKind.Missile;
            default:
                return ConflictUnitKind.Generic;
        }
    }

    static Color KindColor(ConflictUnitKind kind)
    {
        switch (kind)
        {
            case ConflictUnitKind.Jet: return JetColor;
            case ConflictUnitKind.Tank: return TankColor;
            case ConflictUnitKind.Ship: return ShipColor;
            case ConflictUnitKind.Missile: return MissileColor;
            default: return GenericColor;
        }
    }

    static float RouteBend(ConflictUnitKind kind)
    {
        switch (kind)
        {
            case ConflictUnitKind.Jet: return 0.12f;
            case ConflictUnitKind.Tank: return 0.055f;
            case ConflictUnitKind.Ship: return 0.085f;
            case ConflictUnitKind.Missile: return 0.18f;
            default: return 0.10f;
        }
    }

    float SanitizeDuration(float duration)
    {
        return duration > 0f && !float.IsNaN(duration) && !float.IsInfinity(duration)
            ? Mathf.Max(0.15f, duration)
            : Mathf.Max(0.15f, defaultDuration);
    }

    static bool IsFinite(double value)
    {
        return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    static double ClampLatitude(double latitude)
    {
        return Math.Max(-89.9, Math.Min(89.9, latitude));
    }

    static double NormalizeLongitude(double longitude)
    {
        while (longitude > 180.0)
            longitude -= 360.0;
        while (longitude < -180.0)
            longitude += 360.0;
        return longitude;
    }

    static double LongitudeDelta(double fromLon, double toLon)
    {
        var delta = toLon - fromLon;
        while (delta > 180.0)
            delta -= 360.0;
        while (delta < -180.0)
            delta += 360.0;
        return delta;
    }

    void OnDestroy()
    {
        ClearAll();
        assets.Dispose();
    }

    sealed class Operation
    {
        public ConflictUnitKind Kind;
        public double FromLon;
        public double FromLat;
        public double ToLon;
        public double ToLat;
        public float Elapsed;
        public float Duration;
        public bool Global;
        public int Count;
        public Vector3[] Route;
        public ConflictUnitVisual View;
        public GlobalKey Key;
        public readonly HashSet<string> EventIds = new HashSet<string>(StringComparer.Ordinal);
    }

    struct GlobalKey
    {
        public ConflictUnitKind Kind;
        public int FromLon;
        public int FromLat;
        public int ToLon;
        public int ToLat;

        public static GlobalKey Create(ConflictUnitKind kind, double fromLon, double fromLat, double toLon, double toLat)
        {
            return new GlobalKey
            {
                Kind = kind,
                FromLon = Cell(fromLon),
                FromLat = Cell(fromLat),
                ToLon = Cell(toLon),
                ToLat = Cell(toLat)
            };
        }

        static int Cell(double value)
        {
            return (int)Math.Floor(value / GlobalCellDegrees);
        }

        public bool Equals(GlobalKey other)
        {
            return Kind == other.Kind && FromLon == other.FromLon && FromLat == other.FromLat
                   && ToLon == other.ToLon && ToLat == other.ToLat;
        }

        public override bool Equals(object obj)
        {
            return obj is GlobalKey && Equals((GlobalKey)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = (int)Kind;
                hash = (hash * 397) ^ FromLon;
                hash = (hash * 397) ^ FromLat;
                hash = (hash * 397) ^ ToLon;
                hash = (hash * 397) ^ ToLat;
                return hash;
            }
        }
    }
}
