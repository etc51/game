using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SovereignVector.Map
{
    /// <summary>
    /// Equirectangular XZ world map. Longitude maps to X, latitude to Z and
    /// height to Unity Y. All generated objects remain children of this component.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldMapController : MonoBehaviour
    {
        public event Action<string> CountryClicked;

        private static readonly HashSet<string> PlayableCountries = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN"
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");

        [Header("Projection")]
        [SerializeField, Min(0.001f)] private float worldUnitsPerDegree = 0.1f;
        [SerializeField] private float countryHeight = 0.025f;
        [SerializeField] private float borderHeight = 0.055f;
        [SerializeField, Min(0.001f)] private float borderWidth = 0.025f;

        [Header("Orthographic navigation")]
        [SerializeField] private Vector2 zoomLimits = new Vector2(1.25f, 11f);
        [SerializeField, Min(0.01f)] private float wheelZoomSensitivity = 0.12f;
        [SerializeField, Min(1f)] private float cameraDistance = 50f;
        [SerializeField, Min(1f)] private float clickDragThresholdPixels = 6f;

        private readonly List<CountryView> countryViews = new List<CountryView>();
        private readonly Dictionary<string, CountryView> countriesByIso =
            new Dictionary<string, CountryView>(StringComparer.OrdinalIgnoreCase);

        private Camera mapCamera;
        private Texture2D dayTexture;
        private Texture2D nightTexture;
        private Transform generatedRoot;
        private MeshRenderer baseRenderer;
        private Material baseMaterial;
        private Material countryMaterial;
        private Material borderMaterial;
        private Material selectionMaterial;
        private MaterialPropertyBlock propertyBlock;
        private Vector2 cameraCenter;
        private string selectedCountryIso3;
        private bool nightMode;
        private bool operationalMode = true;
        private bool initialized;

        private bool pointerActive;
        private bool clickPending;
        private bool pointerDragged;
        private Vector2 pointerPressScreen;
        private Vector3 pointerAnchorMap;

        public string SelectedCountryIso3 => selectedCountryIso3;
        public bool IsNightMode => nightMode;
        public bool IsOperationalMode => operationalMode;
        public float MapWidth => 360f * worldUnitsPerDegree;
        public float MapHeight => 180f * worldUnitsPerDegree;

        /// <summary>
        /// Builds the map once. Textures are assigned to MapBase through a
        /// MaterialPropertyBlock; the four materials are loaded from Resources.
        /// </summary>
        public void Initialize(Camera camera, TextAsset mapJson, Texture2D day, Texture2D night)
        {
            if (initialized)
                throw new InvalidOperationException("WorldMapController is already initialized.");
            if (camera == null)
                throw new ArgumentNullException(nameof(camera));
            if (mapJson == null)
                throw new ArgumentNullException(nameof(mapJson));
            if (day == null)
                throw new ArgumentNullException(nameof(day));
            if (worldUnitsPerDegree <= 0f)
                throw new InvalidOperationException("worldUnitsPerDegree must be positive.");

            mapCamera = camera;
            mapCamera.orthographic = true;
            dayTexture = day;
            nightTexture = night != null ? night : day;
            propertyBlock = new MaterialPropertyBlock();

            WorldMapData document = JsonUtility.FromJson<WorldMapData>(mapJson.text);
            if (document == null || document.countries == null || document.countries.Length == 0)
                throw new InvalidOperationException("world-map.json contains no countries.");

            baseMaterial = LoadMaterial("MapBase");
            countryMaterial = LoadMaterial("MapCountry");
            borderMaterial = LoadMaterial("MapBorder");
            selectionMaterial = LoadMaterial("MapSelection");

            GameObject root = new GameObject("WorldMap_Generated");
            generatedRoot = root.transform;
            generatedRoot.SetParent(transform, false);

            CreateBase();
            for (int i = 0; i < document.countries.Length; i++)
                BuildCountry(document.countries[i]);

            initialized = true;
            cameraCenter = Vector2.zero;
            mapCamera.orthographicSize = Mathf.Clamp(zoomLimits.y, zoomLimits.x, zoomLimits.y);
            ApplyBaseVisual();
            ApplyCountryVisuals();
            ClampCameraCenter();
            ApplyCamera();
        }

        public void SetSelectedCountry(string iso3)
        {
            selectedCountryIso3 = NormalizeIso(iso3);
            if (initialized)
                ApplyCountryVisuals();
        }

        public void SetNightMode(bool enabled)
        {
            nightMode = enabled;
            if (!initialized)
                return;
            ApplyBaseVisual();
            ApplyCountryVisuals();
        }

        public void FocusCountry(string iso3)
        {
            if (!initialized)
                return;
            string key = NormalizeIso(iso3);
            if (string.IsNullOrEmpty(key) || !countriesByIso.TryGetValue(key, out CountryView country))
                return;

            Ring largest = null;
            foreach (Ring ring in country.Rings)
            {
                if (ring.IsHole || ring.HasUnsafeAntimeridianSegment)
                    continue;
                if (largest == null || Mathf.Abs(ring.SignedArea) > Mathf.Abs(largest.SignedArea))
                    largest = ring;
            }

            if (largest == null)
            {
                cameraCenter = new Vector2(
                    country.Data.labelLongitude * worldUnitsPerDegree,
                    country.Data.labelLatitude * worldUnitsPerDegree);
            }
            else
            {
                Vector2 centerDegrees = (largest.Minimum + largest.Maximum) * 0.5f;
                Vector2 extentDegrees = largest.Maximum - largest.Minimum;
                cameraCenter = centerDegrees * worldUnitsPerDegree;
                float aspect = Mathf.Max(0.01f, mapCamera.aspect);
                float vertical = extentDegrees.y * worldUnitsPerDegree * 0.65f + 0.5f;
                float horizontal = extentDegrees.x * worldUnitsPerDegree * 0.65f + 0.5f;
                mapCamera.orthographicSize = Mathf.Clamp(
                    Mathf.Max(vertical, horizontal / aspect), zoomLimits.x, zoomLimits.y);
            }
            ClampCameraCenter();
            ApplyCamera();
        }

        public Vector3 GeoToWorld(float longitude, float latitude, float height = 0f)
        {
            Vector3 local = new Vector3(
                Mathf.Clamp(longitude, -180f, 180f) * worldUnitsPerDegree,
                height,
                Mathf.Clamp(latitude, -90f, 90f) * worldUnitsPerDegree);
            return transform.TransformPoint(local);
        }

        /// <summary>Enables or disables mouse selection, pan and wheel zoom.</summary>
        public void SetOperationalMode(bool enabled)
        {
            operationalMode = enabled;
            if (!enabled)
                ResetPointer();
        }

        private void Update()
        {
            if (!initialized || mapCamera == null)
                return;
            if (operationalMode)
                ReadMouse();
            ClampCameraCenter();
            ApplyCamera();
        }

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                ResetPointer();
                return;
            }

            Vector2 screen = mouse.position.ReadValue();
            bool leftPressed = mouse.leftButton.wasPressedThisFrame;
            bool panPressed = mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
            bool leftHeld = mouse.leftButton.isPressed;
            bool panHeld = mouse.rightButton.isPressed || mouse.middleButton.isPressed;

            if (!pointerActive && (leftPressed || panPressed) && TryScreenToMap(screen, out Vector3 anchor))
            {
                pointerActive = true;
                clickPending = leftPressed && !panPressed;
                pointerDragged = false;
                pointerPressScreen = screen;
                pointerAnchorMap = anchor;
            }

            if (pointerActive)
            {
                bool relevantHeld = clickPending ? leftHeld : panHeld;
                if (relevantHeld)
                {
                    if (!clickPending || (screen - pointerPressScreen).magnitude > clickDragThresholdPixels)
                    {
                        if (TryScreenToMap(screen, out Vector3 current))
                        {
                            Vector3 delta = current - pointerAnchorMap;
                            cameraCenter -= new Vector2(delta.x, delta.z);
                            pointerDragged = true;
                        }
                    }
                }

                bool released = clickPending ? mouse.leftButton.wasReleasedThisFrame : !panHeld;
                if (released)
                {
                    if (clickPending && !pointerDragged)
                        SelectAt(screen);
                    ResetPointer();
                }
            }

            if (!pointerActive)
            {
                float wheel = mouse.scroll.ReadValue().y / 120f;
                if (Mathf.Abs(wheel) > 0.001f)
                    ZoomAt(screen, wheel);
            }
        }

        private void ZoomAt(Vector2 screen, float wheel)
        {
            bool hasAnchor = TryScreenToMap(screen, out Vector3 before);
            float factor = Mathf.Exp(-wheel * wheelZoomSensitivity);
            mapCamera.orthographicSize = Mathf.Clamp(
                mapCamera.orthographicSize * factor, zoomLimits.x, zoomLimits.y);
            if (hasAnchor && TryScreenToMap(screen, out Vector3 after))
            {
                Vector3 delta = after - before;
                cameraCenter -= new Vector2(delta.x, delta.z);
            }
        }

        private void SelectAt(Vector2 screen)
        {
            if (!TryScreenToMap(screen, out Vector3 mapPoint))
                return;
            Vector2 geographic = new Vector2(mapPoint.x, mapPoint.z) / worldUnitsPerDegree;
            if (Mathf.Abs(geographic.x) > 180f || Mathf.Abs(geographic.y) > 90f)
                return;

            for (int i = 0; i < countryViews.Count; i++)
            {
                CountryView country = countryViews[i];
                if (!country.HitTest(geographic))
                    continue;
                SetSelectedCountry(country.Data.iso3);
                CountryClicked?.Invoke(country.Data.iso3);
                return;
            }
        }

        private bool TryScreenToMap(Vector2 screen, out Vector3 mapPoint)
        {
            mapPoint = default;
            if (mapCamera == null)
                return false;
            Ray ray = mapCamera.ScreenPointToRay(screen);
            Plane plane = new Plane(transform.up, transform.position);
            if (!plane.Raycast(ray, out float enter))
                return false;
            mapPoint = transform.InverseTransformPoint(ray.GetPoint(enter));
            return true;
        }

        private void ClampCameraCenter()
        {
            if (mapCamera == null)
                return;
            float halfHeight = mapCamera.orthographicSize;
            float halfWidth = halfHeight * Mathf.Max(0.01f, mapCamera.aspect);
            float mapHalfWidth = MapWidth * 0.5f;
            float mapHalfHeight = MapHeight * 0.5f;
            cameraCenter.x = halfWidth >= mapHalfWidth
                ? 0f
                : Mathf.Clamp(cameraCenter.x, -mapHalfWidth + halfWidth, mapHalfWidth - halfWidth);
            cameraCenter.y = halfHeight >= mapHalfHeight
                ? 0f
                : Mathf.Clamp(cameraCenter.y, -mapHalfHeight + halfHeight, mapHalfHeight - halfHeight);
        }

        private void ApplyCamera()
        {
            if (mapCamera == null)
                return;
            mapCamera.transform.rotation = Quaternion.LookRotation(-transform.up, transform.forward);
            Vector3 center = transform.TransformPoint(new Vector3(cameraCenter.x, 0f, cameraCenter.y));
            mapCamera.transform.position = center + transform.up * cameraDistance;
        }

        private void CreateBase()
        {
            float halfWidth = MapWidth * 0.5f;
            float halfHeight = MapHeight * 0.5f;
            var mesh = new Mesh { name = "WorldMap_Base" };
            mesh.vertices = new[]
            {
                new Vector3(-halfWidth, 0f, -halfHeight),
                new Vector3(-halfWidth, 0f, halfHeight),
                new Vector3(halfWidth, 0f, halfHeight),
                new Vector3(halfWidth, 0f, -halfHeight)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject surface = CreateChild("MapBase");
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            baseRenderer = surface.AddComponent<MeshRenderer>();
            ConfigureRenderer(baseRenderer);
            baseRenderer.sharedMaterial = baseMaterial;
        }

        private void BuildCountry(WorldMapCountryData data)
        {
            if (data == null || string.IsNullOrWhiteSpace(data.iso3) || data.polygons == null)
                return;
            string iso3 = NormalizeIso(data.iso3);
            if (countriesByIso.ContainsKey(iso3))
                throw new InvalidOperationException("Duplicate ISO3 in world-map.json: " + iso3);

            var country = new CountryView(data);
            foreach (WorldMapPolygonData polygon in data.polygons)
            {
                Ring ring = Ring.Create(polygon);
                if (ring != null)
                    country.Rings.Add(ring);
            }

            foreach (Ring hole in country.Rings)
            {
                if (!hole.IsHole)
                    continue;
                Ring containingOuter = null;
                foreach (Ring outer in country.Rings)
                {
                    if (outer.IsHole || !outer.BoundsContain(hole.Points[0]) ||
                        !WorldMapTriangulator.Contains(outer.Points, hole.Points[0]))
                        continue;
                    if (containingOuter == null || Mathf.Abs(outer.SignedArea) < Mathf.Abs(containingOuter.SignedArea))
                        containingOuter = outer;
                }
                hole.AssignedOuter = containingOuter;
            }

            foreach (Ring outer in country.Rings)
            {
                if (outer.IsHole)
                    continue;
                if (outer.HasUnsafeAntimeridianSegment)
                {
                    Debug.LogWarning($"Map fill skipped for {iso3}: a non-polar segment crosses the antimeridian.", this);
                    continue;
                }

                var holes = new List<List<Vector2>>();
                foreach (Ring ring in country.Rings)
                    if (ring.IsHole && ReferenceEquals(ring.AssignedOuter, outer))
                        holes.Add(ring.Points);

                bool success = WorldMapTriangulator.TryTriangulate(
                    outer.Points, holes, out List<Vector2> vertices, out List<int> triangles, out bool holesApplied);
                if (success)
                    CreateCountrySurface(country, vertices, triangles);
                else
                    Debug.LogWarning($"Map fill triangulation failed for {iso3}; its source boundary is retained.", this);
                if (holes.Count > 0 && !holesApplied)
                    Debug.LogWarning($"Hole bridge fallback used for {iso3}; holes stay excluded from hit testing.", this);
            }

            foreach (Ring ring in country.Rings)
                CreateBoundaries(country, ring);

            countryViews.Add(country);
            countriesByIso.Add(iso3, country);
        }

        private void CreateCountrySurface(CountryView country, IList<Vector2> vertices, IList<int> triangles)
        {
            var mesh = new Mesh { name = "WorldMap_" + country.Data.iso3 };
            var positions = new Vector3[vertices.Count];
            var uv = new Vector2[vertices.Count];
            for (int i = 0; i < vertices.Count; i++)
            {
                positions[i] = new Vector3(
                    vertices[i].x * worldUnitsPerDegree, countryHeight, vertices[i].y * worldUnitsPerDegree);
                uv[i] = new Vector2((vertices[i].x + 180f) / 360f, (vertices[i].y + 90f) / 180f);
            }
            mesh.vertices = positions;
            mesh.uv = uv;
            var upwardTriangles = new int[triangles.Count];
            for (int i = 0; i < triangles.Count; i += 3)
            {
                upwardTriangles[i] = triangles[i];
                upwardTriangles[i + 1] = triangles[i + 2];
                upwardTriangles[i + 2] = triangles[i + 1];
            }
            mesh.triangles = upwardTriangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject surface = CreateChild("Country_" + country.Data.iso3);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            ConfigureRenderer(renderer);
            renderer.sharedMaterial = countryMaterial;
            country.FillRenderers.Add(renderer);
        }

        private void CreateBoundaries(CountryView country, Ring ring)
        {
            if (!ring.HasUnsafeAntimeridianSegment)
            {
                CreateBoundaryLine(country, ring.Points, true);
                return;
            }

            // Never draw a false line across the whole map. Split the source
            // ring at unsafe jumps and leave its fill disabled.
            var segment = new List<Vector2> { ring.Points[0] };
            for (int i = 1; i < ring.Points.Count; i++)
            {
                Vector2 previous = ring.Points[i - 1];
                Vector2 current = ring.Points[i];
                if (IsUnsafeAntimeridianSegment(previous, current))
                {
                    CreateBoundaryLine(country, segment, false);
                    segment = new List<Vector2> { current };
                }
                else
                {
                    segment.Add(current);
                }
            }
            if (!IsUnsafeAntimeridianSegment(ring.Points[ring.Points.Count - 1], ring.Points[0]))
                segment.Add(ring.Points[0]);
            CreateBoundaryLine(country, segment, false);
        }

        private void CreateBoundaryLine(CountryView country, IList<Vector2> points, bool loop)
        {
            if (points.Count < 2)
                return;
            GameObject border = CreateChild("Border_" + country.Data.iso3);
            LineRenderer line = border.AddComponent<LineRenderer>();
            line.sharedMaterial = borderMaterial;
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = points.Count;
            line.startWidth = borderWidth;
            line.endWidth = borderWidth;
            line.numCapVertices = 0;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            for (int i = 0; i < points.Count; i++)
                line.SetPosition(i, new Vector3(
                    points[i].x * worldUnitsPerDegree, borderHeight, points[i].y * worldUnitsPerDegree));
            country.Borders.Add(line);
        }

        private GameObject CreateChild(string name)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(generatedRoot, false);
            return child;
        }

        private static void ConfigureRenderer(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void ApplyBaseVisual()
        {
            if (baseRenderer == null)
                return;
            propertyBlock.Clear();
            Texture2D texture = nightMode ? nightTexture : dayTexture;
            propertyBlock.SetTexture(BaseMapId, texture);
            propertyBlock.SetTexture(MainTextureId, texture);
            propertyBlock.SetColor(BaseColorId, Color.white);
            propertyBlock.SetColor(ColorId, Color.white);
            baseRenderer.SetPropertyBlock(propertyBlock);
        }

        private void ApplyCountryVisuals()
        {
            foreach (CountryView country in countryViews)
            {
                bool playable = PlayableCountries.Contains(country.Data.iso3);
                bool selected = string.Equals(country.Data.iso3, selectedCountryIso3, StringComparison.OrdinalIgnoreCase);
                Color fill = nightMode
                    ? playable ? new Color(0.16f, 0.39f, 0.35f) : new Color(0.07f, 0.12f, 0.17f)
                    : playable ? new Color(0.25f, 0.46f, 0.40f) : new Color(0.12f, 0.20f, 0.23f);
                Color border = nightMode
                    ? playable ? new Color(0.56f, 0.79f, 0.68f) : new Color(0.29f, 0.42f, 0.47f)
                    : playable ? new Color(0.72f, 0.84f, 0.68f) : new Color(0.38f, 0.50f, 0.52f);
                if (selected)
                {
                    fill = nightMode ? new Color(1f, 0.62f, 0.18f) : new Color(0.94f, 0.52f, 0.13f);
                    border = new Color(1f, 0.82f, 0.43f);
                }
                fill.a = selected ? 0.70f : playable ? 0.48f : 0.38f;

                foreach (MeshRenderer renderer in country.FillRenderers)
                {
                    renderer.sharedMaterial = selected ? selectionMaterial : countryMaterial;
                    propertyBlock.Clear();
                    propertyBlock.SetColor(BaseColorId, fill);
                    propertyBlock.SetColor(ColorId, fill);
                    renderer.SetPropertyBlock(propertyBlock);
                }
                foreach (LineRenderer line in country.Borders)
                {
                    line.startColor = border;
                    line.endColor = border;
                }
            }
        }

        private static Material LoadMaterial(string name)
        {
            Material material = Resources.Load<Material>("Materials/" + name);
            if (material == null)
                throw new InvalidOperationException("Missing runtime material: Resources/Materials/" + name);
            return material;
        }

        private static string NormalizeIso(string iso3)
        {
            return string.IsNullOrWhiteSpace(iso3) ? null : iso3.Trim().ToUpperInvariant();
        }

        private void ResetPointer()
        {
            pointerActive = false;
            clickPending = false;
            pointerDragged = false;
        }

        private static bool IsUnsafeAntimeridianSegment(Vector2 start, Vector2 end)
        {
            if (Mathf.Abs(start.x - end.x) <= 180f)
                return false;
            bool polarClosure = Mathf.Abs(Mathf.Abs(start.x) - 180f) < 0.0001f &&
                                Mathf.Abs(Mathf.Abs(end.x) - 180f) < 0.0001f &&
                                Mathf.Abs(start.y - end.y) < 0.0001f &&
                                Mathf.Abs(start.y) >= 89f;
            return !polarClosure;
        }

        private sealed class CountryView
        {
            internal readonly WorldMapCountryData Data;
            internal readonly List<Ring> Rings = new List<Ring>();
            internal readonly List<MeshRenderer> FillRenderers = new List<MeshRenderer>();
            internal readonly List<LineRenderer> Borders = new List<LineRenderer>();

            internal CountryView(WorldMapCountryData data)
            {
                Data = data;
            }

            internal bool HitTest(Vector2 point)
            {
                bool insideOuter = false;
                foreach (Ring ring in Rings)
                {
                    if (!ring.IsHole && !ring.HasUnsafeAntimeridianSegment &&
                        ring.BoundsContain(point) && WorldMapTriangulator.Contains(ring.Points, point))
                    {
                        insideOuter = true;
                        break;
                    }
                }
                if (!insideOuter)
                    return false;
                foreach (Ring hole in Rings)
                    if (hole.IsHole && hole.BoundsContain(point) && WorldMapTriangulator.Contains(hole.Points, point))
                        return false;
                return true;
            }
        }

        private sealed class Ring
        {
            internal List<Vector2> Points;
            internal Vector2 Minimum;
            internal Vector2 Maximum;
            internal float SignedArea;
            internal bool IsHole;
            internal bool HasUnsafeAntimeridianSegment;
            internal Ring AssignedOuter;

            internal static Ring Create(WorldMapPolygonData polygon)
            {
                if (polygon == null || polygon.points == null)
                    return null;
                var points = new List<Vector2>(polygon.points.Length);
                var seen = new HashSet<Vector2>();
                foreach (WorldMapPointData source in polygon.points)
                {
                    Vector2 point = new Vector2(source.x, source.y);
                    if (!float.IsNaN(point.x) && !float.IsInfinity(point.x) &&
                        !float.IsNaN(point.y) && !float.IsInfinity(point.y) && seen.Add(point))
                        points.Add(point);
                }
                if (points.Count < 3)
                    return null;

                Vector2 minimum = points[0];
                Vector2 maximum = points[0];
                float area = 0f;
                bool unsafeAntimeridian = false;
                for (int i = 0; i < points.Count; i++)
                {
                    Vector2 point = points[i];
                    Vector2 next = points[(i + 1) % points.Count];
                    minimum = Vector2.Min(minimum, point);
                    maximum = Vector2.Max(maximum, point);
                    area += point.x * next.y - next.x * point.y;
                    unsafeAntimeridian |= IsUnsafeAntimeridianSegment(point, next);
                }
                if (Mathf.Abs(area) < 0.00000001f)
                    return null;
                return new Ring
                {
                    Points = points,
                    Minimum = minimum,
                    Maximum = maximum,
                    SignedArea = area * 0.5f,
                    IsHole = area < 0f,
                    HasUnsafeAntimeridianSegment = unsafeAntimeridian
                };
            }

            internal bool BoundsContain(Vector2 point)
            {
                return point.x >= Minimum.x && point.x <= Maximum.x &&
                       point.y >= Minimum.y && point.y <= Maximum.y;
            }
        }
    }
}
