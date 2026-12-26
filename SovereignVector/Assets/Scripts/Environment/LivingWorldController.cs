using System;
using System.Collections.Generic;
using SovereignVector.Map;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SovereignVector.Environment
{
    /// <summary>
    /// Presentation-only living layer for the existing equirectangular XZ map.
    /// Initialize after WorldMapController.Initialize. No gameplay state is read or written.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LivingWorldController : MonoBehaviour, IDisposable
    {
        private const int CurrentSortingOrder = -60;
        private const int CloudSortingOrder = -50;
        private const int StormSortingOrder = -40;
        private const float CurrentHeight = 0.036f;
        private const float CloudHeight = 0.045f;
        private const float StormHeight = 0.050f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int StrokeColorId = Shader.PropertyToID("_StrokeColor");
        private static readonly int RiskColorId = Shader.PropertyToID("_RiskColor");
        private static readonly int DayColorId = Shader.PropertyToID("_DayColor");
        private static readonly int NightColorId = Shader.PropertyToID("_NightColor");
        private static readonly int CloudTexId = Shader.PropertyToID("_CloudTex");
        private static readonly int CoverageId = Shader.PropertyToID("_Coverage");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int DriftVectorId = Shader.PropertyToID("_DriftVector");
        private static readonly int ElapsedId = Shader.PropertyToID("_Elapsed");
        private static readonly int MotionTimeId = Shader.PropertyToID("_MotionTime");
        private static readonly int MotionEnabledId = Shader.PropertyToID("_MotionEnabled");
        private static readonly int SpeedId = Shader.PropertyToID("_Speed");
        private static readonly int NightFactorId = Shader.PropertyToID("_NightFactor");
        private static readonly int SeverityId = Shader.PropertyToID("_Severity");
        private static readonly int ConfidenceId = Shader.PropertyToID("_Confidence");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly int DashEnabledId = Shader.PropertyToID("_DashEnabled");
        private static readonly int DashScaleId = Shader.PropertyToID("_DashScale");

        private readonly List<CurrentView> currentViews = new List<CurrentView>(6);
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();

        private WorldMapController map;
        private Transform generatedRoot;
        private MaterialPropertyBlock propertyBlock;
        private Material currentMaterial;
        private Material cloudMaterial;
        private Material stormMaterial;
        private Material lineMaterial;
        private Texture2D cloudTexture;
        private MeshRenderer cloudRenderer;
        private MeshRenderer stormRenderer;
        private Transform stormTransform;
        private LineRenderer stormRing;
        private LineRenderer forecastLine;
        private int month = 1;
        private float elapsed;
        private bool nightMode;
        private bool reducedMotion;
        private bool visible = true;
        private bool initialized;
        private bool disposed;

        public int CurrentMonth => month;
        public bool IsNightMode => nightMode;
        public bool IsReducedMotion => reducedMotion;
        public bool IsVisible => visible;
        public LivingWorldFrame CurrentFrame => LivingWorldScenario.GetFrame(month);

        public void Initialize(WorldMapController worldMap)
        {
            if (worldMap == null)
                throw new ArgumentNullException(nameof(worldMap));
            if (disposed)
                throw new ObjectDisposedException(nameof(LivingWorldController));
            if (initialized)
                throw new InvalidOperationException("LivingWorldController is already initialized.");

            map = worldMap;
            propertyBlock = new MaterialPropertyBlock();
            try
            {
                var root = new GameObject("LivingWorld_Generated");
                root.hideFlags = HideFlags.DontSave;
                generatedRoot = root.transform;
                generatedRoot.SetParent(map.transform, false);

                currentMaterial = CreateMaterial("SovereignVector/Environment/Current");
                cloudMaterial = CreateMaterial("SovereignVector/Environment/Cloud");
                stormMaterial = CreateMaterial("SovereignVector/Environment/Storm");
                lineMaterial = CreateMaterial("SovereignVector/Environment/Line");

                BuildCurrents();
                BuildCloud();
                BuildStorm();
                initialized = true;
                ApplyFrame();
                ApplyVisibility();
            }
            catch
            {
                CleanupGeneratedContent();
                map = null;
                throw;
            }
        }

        /// <summary>Clamps to the authored 1..24 range and applies the selected keyframe.</summary>
        public void SetMonth(int value)
        {
            month = Mathf.Clamp(value, 1, LivingWorldScenario.MonthCount);
            elapsed = 0f;
            if (initialized)
                ApplyFrame();
        }

        /// <summary>Changes only environment colors. The base map remains owned by its integrator.</summary>
        public void SetNightMode(bool enabled)
        {
            nightMode = enabled;
            if (initialized)
                ApplyFrame();
        }

        /// <summary>Stops drift/spin immediately; static arrows, contours and phases remain visible.</summary>
        public void SetReducedMotion(bool enabled)
        {
            reducedMotion = enabled;
            if (enabled)
                elapsed = 0f;
            if (initialized)
                ApplyFrame();
        }

        public void SetVisible(bool enabled)
        {
            visible = enabled;
            ApplyVisibility();
        }

        private void Update()
        {
            if (!initialized || disposed || !visible || reducedMotion)
                return;
            elapsed += Mathf.Min(Time.deltaTime, 0.1f);
            ApplyCurrentProperties();
            ApplyCloudProperties(CurrentFrame.Cloud);
            ApplyStormProperties(CurrentFrame.Storm);
        }

        private void BuildCurrents()
        {
            if (currentMaterial == null)
                return;

            IReadOnlyList<LivingCurrentState> currents = LivingWorldScenario.MajorCurrents;
            for (int i = 0; i < currents.Count && i < LivingWorldScenario.MajorCurrentCap; i++)
            {
                LivingCurrentState current = currents[i];
                GameObject child = CreateChild("Current_" + current.Id);
                MeshFilter filter = child.AddComponent<MeshFilter>();
                Mesh mesh = LivingWorldMeshFactory.CreateCurrentMesh(current, GeoToLocal, CurrentHeight);
                ownedMeshes.Add(mesh);
                filter.sharedMesh = mesh;
                MeshRenderer renderer = child.AddComponent<MeshRenderer>();
                ConfigureRenderer(renderer, CurrentSortingOrder);
                renderer.sharedMaterial = currentMaterial;
                currentViews.Add(new CurrentView(renderer, current.VisualSpeed));
            }
        }

        private void BuildCloud()
        {
            if (cloudMaterial == null)
                return;

            cloudTexture = CreateCloudTexture();
            GameObject child = CreateChild("CloudDeck");
            MeshFilter filter = child.AddComponent<MeshFilter>();
            Mesh mesh = LivingWorldMeshFactory.CreateQuad("LivingWorld_CloudQuad");
            ownedMeshes.Add(mesh);
            filter.sharedMesh = mesh;
            cloudRenderer = child.AddComponent<MeshRenderer>();
            ConfigureRenderer(cloudRenderer, CloudSortingOrder);
            cloudRenderer.sharedMaterial = cloudMaterial;
            child.transform.localPosition = GeoToLocal(new LivingGeoPoint(0f, 0f), CloudHeight);
            child.transform.localScale = new Vector3(map.MapWidth, 1f, map.MapHeight);
        }

        private void BuildStorm()
        {
            if (stormMaterial != null)
            {
                GameObject child = CreateChild("Storm_SV_NA04");
                MeshFilter filter = child.AddComponent<MeshFilter>();
                Mesh mesh = LivingWorldMeshFactory.CreateQuad("LivingWorld_StormQuad");
                ownedMeshes.Add(mesh);
                filter.sharedMesh = mesh;
                stormRenderer = child.AddComponent<MeshRenderer>();
                ConfigureRenderer(stormRenderer, StormSortingOrder);
                stormRenderer.sharedMaterial = stormMaterial;
                stormTransform = child.transform;
            }

            if (lineMaterial != null)
            {
                stormRing = CreateLine("Storm_DangerContour", 0.035f, true);
                forecastLine = CreateLine("Storm_ForecastCorridor", 0.045f, false);
            }
        }

        private LineRenderer CreateLine(string name, float width, bool loop)
        {
            GameObject child = CreateChild(name);
            LineRenderer line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = false;
            line.loop = loop;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 0;
            line.numCornerVertices = 2;
            line.textureMode = LineTextureMode.Stretch;
            line.alignment = LineAlignment.View;
            line.startColor = Color.white;
            line.endColor = Color.white;
            ConfigureRenderer(line, StormSortingOrder);
            return line;
        }

        private void ApplyFrame()
        {
            if (!initialized)
                return;
            LivingWorldFrame frame = CurrentFrame;
            ApplyCurrentProperties();
            ApplyCloudProperties(frame.Cloud);
            ApplyStormGeometry(frame.Storm);
            ApplyStormProperties(frame.Storm);
        }

        private void ApplyCurrentProperties()
        {
            float night = nightMode ? 1f : 0f;
            for (int i = 0; i < currentViews.Count; i++)
            {
                CurrentView view = currentViews[i];
                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, Color.white);
                propertyBlock.SetColor(StrokeColorId, new Color(0.45f, 0.90f, 0.86f, 1f));
                propertyBlock.SetFloat(MotionTimeId, reducedMotion ? 0f : elapsed);
                propertyBlock.SetFloat(MotionEnabledId, reducedMotion ? 0f : 1f);
                propertyBlock.SetFloat(SpeedId, view.Speed);
                propertyBlock.SetFloat(NightFactorId, night);
                view.Renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private void ApplyCloudProperties(LivingCloudState cloud)
        {
            if (cloudRenderer == null)
                return;
            cloudRenderer.enabled = cloud.Opacity > 0f;
            propertyBlock.Clear();
            propertyBlock.SetTexture(CloudTexId, cloudTexture);
            propertyBlock.SetColor(DayColorId, new Color(0.85f, 0.89f, 0.90f, 1f));
            propertyBlock.SetColor(NightColorId, new Color(0.33f, 0.40f, 0.46f, 1f));
            propertyBlock.SetFloat(CoverageId, cloud.Coverage);
            propertyBlock.SetFloat(OpacityId, cloud.Opacity);
            propertyBlock.SetVector(DriftVectorId, reducedMotion
                ? Vector4.zero
                : new Vector4(cloud.Drift.U, cloud.Drift.V, 0f, 0f));
            propertyBlock.SetFloat(ElapsedId, reducedMotion ? 0f : elapsed);
            propertyBlock.SetFloat(NightFactorId, nightMode ? 1f : 0f);
            cloudRenderer.SetPropertyBlock(propertyBlock);
        }

        private void ApplyStormGeometry(LivingStormState storm)
        {
            if (stormTransform != null)
            {
                stormTransform.localPosition = GeoToLocal(storm.Center, StormHeight);
                float diameter = storm.RadiusDegrees * 2f;
                stormTransform.localScale = new Vector3(
                    diameter * map.MapWidth / 360f,
                    1f,
                    diameter * map.MapHeight / 180f);
            }

            if (stormRing != null)
            {
                const int segments = 48;
                stormRing.positionCount = segments;
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    var point = new LivingGeoPoint(
                        storm.Center.Longitude + Mathf.Cos(angle) * storm.RadiusDegrees,
                        storm.Center.Latitude + Mathf.Sin(angle) * storm.RadiusDegrees);
                    stormRing.SetPosition(i, GeoToLocal(point, StormHeight + 0.001f));
                }
            }

            if (forecastLine != null)
            {
                int count = storm.Phase == LivingStormPhase.Forecast ? storm.ForecastTrack.Count : 0;
                forecastLine.positionCount = count;
                for (int i = 0; i < count; i++)
                    forecastLine.SetPosition(i, GeoToLocal(storm.ForecastTrack[i], StormHeight + 0.002f));
            }
        }

        private void ApplyStormProperties(LivingStormState storm)
        {
            float night = nightMode ? 1f : 0f;
            Color phaseColor;
            float opacity;
            switch (storm.Phase)
            {
                case LivingStormPhase.Forecast:
                    phaseColor = new Color(0.94f, 0.64f, 0.29f, 1f);
                    opacity = 0.58f;
                    break;
                case LivingStormPhase.Active:
                    phaseColor = new Color(0.94f, 0.52f, 0.25f, 1f);
                    opacity = 0.88f;
                    break;
                case LivingStormPhase.Decaying:
                    phaseColor = new Color(0.62f, 0.55f, 0.40f, 1f);
                    opacity = 0.66f;
                    break;
                default:
                    phaseColor = new Color(0.45f, 0.79f, 0.60f, 1f);
                    opacity = 0.56f;
                    break;
            }

            if (stormRenderer != null)
            {
                stormRenderer.enabled = storm.IsVisible;
                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, phaseColor);
                propertyBlock.SetColor(RiskColorId, new Color(0.94f, 0.42f, 0.38f, 1f));
                propertyBlock.SetFloat(SeverityId, storm.Severity);
                propertyBlock.SetFloat(ConfidenceId, storm.Confidence);
                propertyBlock.SetFloat(PhaseId, (float)storm.Phase);
                propertyBlock.SetFloat(OpacityId, opacity);
                propertyBlock.SetFloat(ElapsedId, reducedMotion ? 0f : elapsed);
                propertyBlock.SetFloat(MotionEnabledId, reducedMotion ? 0f : 1f);
                propertyBlock.SetFloat(NightFactorId, night);
                stormRenderer.SetPropertyBlock(propertyBlock);
            }

            if (stormRing != null)
            {
                stormRing.enabled = storm.IsVisible;
                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, phaseColor);
                propertyBlock.SetFloat(DashEnabledId, storm.Phase == LivingStormPhase.Forecast ? 1f : 0f);
                propertyBlock.SetFloat(DashScaleId, 10f);
                propertyBlock.SetFloat(NightFactorId, night);
                stormRing.SetPropertyBlock(propertyBlock);
            }

            if (forecastLine != null)
            {
                forecastLine.enabled = storm.IsVisible && storm.Phase == LivingStormPhase.Forecast;
                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, new Color(0.94f, 0.64f, 0.29f, 0.86f));
                propertyBlock.SetFloat(DashEnabledId, 1f);
                propertyBlock.SetFloat(DashScaleId, 12f);
                propertyBlock.SetFloat(NightFactorId, night);
                forecastLine.SetPropertyBlock(propertyBlock);
            }
        }

        private Vector3 GeoToLocal(LivingGeoPoint point, float height)
        {
            Vector3 world = map.GeoToWorld(point.Longitude, point.Latitude, height);
            return generatedRoot.InverseTransformPoint(world);
        }

        private GameObject CreateChild(string name)
        {
            var child = new GameObject(name);
            child.hideFlags = HideFlags.DontSave;
            child.transform.SetParent(generatedRoot, false);
            return child;
        }

        private Material CreateMaterial(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Living World layer disabled; URP shader unavailable: " + shaderName, this);
                return null;
            }
            var material = new Material(shader)
            {
                name = "LivingWorld_" + shaderName.Substring(shaderName.LastIndexOf('/') + 1),
                hideFlags = HideFlags.DontSave
            };
            ownedMaterials.Add(material);
            return material;
        }

        private static Texture2D CreateCloudTexture()
        {
            const int width = 512;
            const int height = 256;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);
                    float value = 0.50f
                        + 0.16f * Mathf.Sin(Mathf.PI * 2f * (3f * u + 1.5f * v))
                        + 0.12f * Mathf.Sin(Mathf.PI * 2f * (7f * u - 2f * v) + 0.7f)
                        + 0.08f * Mathf.Cos(Mathf.PI * 2f * (11f * u + 4f * v) - 0.4f)
                        + 0.06f * Mathf.Sin(Mathf.PI * 2f * (17f * u - 5f * v) + 1.3f);
                    byte mask = (byte)(Mathf.Clamp01(value) * 255f);
                    pixels[y * width + x] = new Color32(mask, mask, mask, 255);
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
            {
                name = "LivingWorld_AuthoredCloudMask",
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static void ConfigureRenderer(Renderer renderer, int sortingOrder)
        {
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void ApplyVisibility()
        {
            if (generatedRoot != null)
                generatedRoot.gameObject.SetActive(visible);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            CleanupGeneratedContent();
            map = null;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void CleanupGeneratedContent()
        {
            initialized = false;
            currentViews.Clear();
            cloudRenderer = null;
            stormRenderer = null;
            stormTransform = null;
            stormRing = null;
            forecastLine = null;

            if (generatedRoot != null)
                DestroyOwned(generatedRoot.gameObject);
            generatedRoot = null;

            for (int i = 0; i < ownedMeshes.Count; i++)
                DestroyOwned(ownedMeshes[i]);
            ownedMeshes.Clear();
            for (int i = 0; i < ownedMaterials.Count; i++)
                DestroyOwned(ownedMaterials[i]);
            ownedMaterials.Clear();
            currentMaterial = null;
            cloudMaterial = null;
            stormMaterial = null;
            lineMaterial = null;
            if (cloudTexture != null)
                DestroyOwned(cloudTexture);
            cloudTexture = null;
        }

        private static void DestroyOwned(Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(value);
            else
                Object.DestroyImmediate(value);
        }

        private sealed class CurrentView
        {
            internal CurrentView(MeshRenderer renderer, float speed)
            {
                Renderer = renderer;
                Speed = speed;
            }

            internal MeshRenderer Renderer { get; private set; }
            internal float Speed { get; private set; }
        }
    }
}
