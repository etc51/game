using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SovereignVector.SpacePresentation
{
    /// <summary>
    /// Lightweight, presentation-only lunar act. The resolved mission is copied on Play;
    /// this component never reads campaign state, mutates gameplay or advances an RNG.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LunarPresentationController : MonoBehaviour
    {
        private const float DepartureDuration = 2.4f;
        private const float TransferDuration = 1.9f;
        private const float OrbitDuration = 1.9f;
        private const float LandingDuration = 2.4f;
        private const int StarLayerCount = 4;
        private static readonly int[] StarCounts = { 96, 128, 160, 192 };

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int NightMapId = Shader.PropertyToID("_NightMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int NightBlendId = Shader.PropertyToID("_NightBlend");
        private static readonly int HasNightId = Shader.PropertyToID("_HasNight");
        private static readonly int LightDirectionId = Shader.PropertyToID("_LightDirection");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int DashEnabledId = Shader.PropertyToID("_DashEnabled");
        private static readonly int DashScaleId = Shader.PropertyToID("_DashScale");
        private static readonly int FadeTailId = Shader.PropertyToID("_FadeTail");

        private static readonly Color Void = new Color(0.012f, 0.024f, 0.051f, 1f);
        private static readonly Color Cyan = new Color(0.384f, 0.839f, 0.910f, 1f);
        private static readonly Color Ember = new Color(0.941f, 0.643f, 0.294f, 1f);
        private static readonly Color Coral = new Color(0.937f, 0.416f, 0.384f, 1f);
        private static readonly Color Steel = new Color(0.44f, 0.54f, 0.60f, 1f);

        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly Transform[] starLayers = new Transform[StarLayerCount];
        private readonly GameObject[] phaseRoots = new GameObject[4];

        private Camera sourceCamera;
        private Camera presentationCamera;
        private bool sourceCameraWasEnabled;
        private Transform generatedRoot;
        private LunarTelemetryView telemetryView;
        private MaterialPropertyBlock propertyBlock;
        private Material bodyMaterial;
        private Material trailMaterial;
        private Material starMaterial;
        private Material surfaceMaterial;
        private Texture2D earthDay;
        private Texture2D earthNight;
        private Texture2D moonTexture;
        private Mesh quadXY;
        private Mesh vehicleMesh;
        private int spaceLayer;
        private bool initialized;
        private bool reducedMotion;
        private bool skipped;
        private float phaseElapsed;
        private LunarPresentationPhase phase;
        private MissionPresentationData data;

        private Transform departureVehicle;
        private Transform transferVehicle;
        private Transform orbitVehicle;
        private Transform landingVehicle;
        private MeshRenderer departureVehicleRenderer;
        private MeshRenderer transferVehicleRenderer;
        private MeshRenderer orbitVehicleRenderer;
        private MeshRenderer landingVehicleRenderer;
        private LineRenderer departureTrail;
        private LineRenderer transferGuide;
        private LineRenderer transferTrail;
        private LineRenderer orbitTrail;
        private LineRenderer scienceZoneMarker;
        private LineRenderer landingEllipse;
        private LineRenderer landingTrail;
        private MeshRenderer landingShadow;

        public event Action<LunarPresentationPhase> PhaseChanged;
        public event Action<MissionPresentationData> TelemetryReady;
        public event Action ReturnedToMap;

        public LunarPresentationPhase CurrentPhase => phase;
        public bool IsPlaying => initialized && phase != LunarPresentationPhase.Inactive && phase != LunarPresentationPhase.Telemetry;
        public bool IsTelemetryVisible => initialized && phase == LunarPresentationPhase.Telemetry;
        public bool ReducedMotion => reducedMotion;
        public bool WasLastPresentationSkipped => skipped;

        /// <summary>Loads shared resources and builds every renderer once, while inactive.</summary>
        public void Initialize(Camera camera)
        {
            if (initialized)
                throw new InvalidOperationException("LunarPresentationController is already initialized.");
            if (camera == null)
                throw new ArgumentNullException(nameof(camera));

            earthDay = RequireResource<Texture2D>("World/earth-day");
            earthNight = Resources.Load<Texture2D>("World/earth-night");
            if (earthNight == null) earthNight = earthDay;
            moonTexture = RequireResource<Texture2D>("Space/moon-lroc-color-2k");
            bodyMaterial = RequireMaterial("Space/SpaceBody");
            trailMaterial = RequireMaterial("Space/SpaceTrail");
            starMaterial = RequireMaterial("Space/SpaceStarfield");
            surfaceMaterial = RequireMaterial("Space/SpaceSurface");

            sourceCamera = camera;
            sourceCameraWasEnabled = camera.enabled;
            propertyBlock = new MaterialPropertyBlock();
            spaceLayer = FindUnusedLayer();

            var root = new GameObject("LunarPresentation_Generated");
            root.transform.SetParent(transform, false);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            root.layer = spaceLayer;
            generatedRoot = root.transform;

            try
            {
                CreatePresentationCamera(camera);
                quadXY = OwnMesh(LunarMeshFactory.CreateQuadXY("SpaceBody_TextureCarrier"));
                vehicleMesh = OwnMesh(LunarMeshFactory.CreateVehicle());
                CreateStarfield();
                CreateDeparture();
                CreateTransfer();
                CreateOrbit();
                CreateLanding();
                telemetryView = new LunarTelemetryView(generatedRoot, spaceLayer);

                initialized = true;
                phase = LunarPresentationPhase.Inactive;
                generatedRoot.gameObject.SetActive(false);
            }
            catch
            {
                if (presentationCamera != null)
                    presentationCamera.enabled = false;
                if (generatedRoot != null)
                {
                    generatedRoot.gameObject.SetActive(false);
                    Destroy(generatedRoot.gameObject);
                    generatedRoot = null;
                }
                for (int i = 0; i < ownedMeshes.Count; i++)
                    if (ownedMeshes[i] != null)
                        Destroy(ownedMeshes[i]);
                ownedMeshes.Clear();
                throw;
            }
        }

        /// <summary>Plays only the supplied resolved outcome. The caller retains ownership of its DTO.</summary>
        public void Play(MissionPresentationData resolvedOutcome)
        {
            if (!initialized)
                throw new InvalidOperationException("Initialize must complete before Play.");
            if (resolvedOutcome == null)
                throw new ArgumentNullException(nameof(resolvedOutcome));
            if (phase != LunarPresentationPhase.Inactive)
                ReturnToMap();

            data = resolvedOutcome.Clone();
            data.NormalizeForDisplay();
            skipped = false;
            phaseElapsed = 0f;
            generatedRoot.gameObject.SetActive(true);
            if (sourceCamera != null)
                sourceCamera.enabled = false;
            presentationCamera.enabled = true;
            EnterPhase(LunarPresentationPhase.Departure);
        }

        /// <summary>Safe and idempotent from every active phase. Telemetry is never skipped.</summary>
        public void Skip()
        {
            if (!initialized || phase == LunarPresentationPhase.Inactive || phase == LunarPresentationPhase.Telemetry)
                return;
            skipped = true;
            EnterTelemetry();
        }

        /// <summary>Snaps the current phase to its static composition; no parallax or travel is applied.</summary>
        public void SetReducedMotion(bool enabled)
        {
            reducedMotion = enabled;
            if (!initialized)
                return;
            if (IsPlaying)
                ApplyPhaseVisual(phase, enabled ? 1f : PhaseProgress());
            if (enabled)
            {
                for (int i = 0; i < starLayers.Length; i++)
                    if (starLayers[i] != null)
                        starLayers[i].localPosition = new Vector3(0f, 0f, 10f + i * 2f);
            }
        }

        /// <summary>Hides the reusable root and restores exactly the source camera enabled state.</summary>
        public void ReturnToMap()
        {
            if (!initialized || phase == LunarPresentationPhase.Inactive)
                return;
            telemetryView.HideAll();
            if (presentationCamera != null)
                presentationCamera.enabled = false;
            if (sourceCamera != null)
                sourceCamera.enabled = sourceCameraWasEnabled;
            generatedRoot.gameObject.SetActive(false);
            data = null;
            phaseElapsed = 0f;
            phase = LunarPresentationPhase.Inactive;
            PhaseChanged?.Invoke(phase);
            ReturnedToMap?.Invoke();
        }

        private void Update()
        {
            if (!IsPlaying)
                return;
            float delta = Time.unscaledDeltaTime;
            if (float.IsNaN(delta) || float.IsInfinity(delta) || delta < 0f)
                delta = 0f;
            phaseElapsed += delta;
            if (!reducedMotion)
                ApplyPhaseVisual(phase, PhaseProgress());
            if (phaseElapsed < PhaseDuration(phase))
                return;

            LunarPresentationPhase next = NextPhase(phase);
            if (next == LunarPresentationPhase.Telemetry)
                EnterTelemetry();
            else
                EnterPhase(next);
        }

        private void EnterPhase(LunarPresentationPhase next)
        {
            phase = next;
            phaseElapsed = 0f;
            ActivatePhaseRoot(next);
            ApplyPhaseVisual(next, reducedMotion ? 1f : 0f);
            telemetryView.ShowPhase(next, data);
            PhaseChanged?.Invoke(next);
        }

        private void EnterTelemetry()
        {
            LunarPresentationPhase finalVisual = data.Success
                ? LunarPresentationPhase.Landing
                : FailureVisualPhase(data.FailurePhase);
            ActivatePhaseRoot(finalVisual);
            ApplyPhaseVisual(finalVisual, 1f);
            phase = LunarPresentationPhase.Telemetry;
            telemetryView.ShowTelemetry(data, skipped);
            PhaseChanged?.Invoke(phase);
            TelemetryReady?.Invoke(data.Clone());
        }

        private LunarPresentationPhase NextPhase(LunarPresentationPhase current)
        {
            if (!data.Success && current == FailureVisualPhase(data.FailurePhase))
                return LunarPresentationPhase.Telemetry;
            switch (current)
            {
                case LunarPresentationPhase.Departure: return LunarPresentationPhase.Transfer;
                case LunarPresentationPhase.Transfer: return LunarPresentationPhase.LunarOrbit;
                case LunarPresentationPhase.LunarOrbit: return LunarPresentationPhase.Landing;
                default: return LunarPresentationPhase.Telemetry;
            }
        }

        private static float PhaseDuration(LunarPresentationPhase value)
        {
            switch (value)
            {
                case LunarPresentationPhase.Departure: return DepartureDuration;
                case LunarPresentationPhase.Transfer: return TransferDuration;
                case LunarPresentationPhase.LunarOrbit: return OrbitDuration;
                default: return LandingDuration;
            }
        }

        private float PhaseProgress()
        {
            return Mathf.Clamp01(phaseElapsed / PhaseDuration(phase));
        }

        private void ApplyPhaseVisual(LunarPresentationPhase current, float progress)
        {
            bool failure = !data.Success && current == FailureVisualPhase(data.FailurePhase);
            switch (current)
            {
                case LunarPresentationPhase.Departure: ApplyDeparture(progress, failure); break;
                case LunarPresentationPhase.Transfer: ApplyTransfer(progress, failure); break;
                case LunarPresentationPhase.LunarOrbit: ApplyOrbit(progress, failure); break;
                case LunarPresentationPhase.Landing: ApplyLanding(progress, failure); break;
            }
            UpdateStarParallax(progress);
        }

        private void ApplyDeparture(float progress, bool failure)
        {
            float t = reducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, progress);
            Vector3 previous = departureVehicle.localPosition;
            Vector3 position = Bezier(new Vector2(-2.6f, -1.35f), new Vector2(-2.45f, 0.2f), new Vector2(-0.65f, 2.2f), t);
            departureVehicle.localPosition = new Vector3(position.x, position.y, -0.5f);
            Vector3 tangent = position - new Vector3(previous.x, previous.y, 0f);
            if (t < 0.001f || tangent.sqrMagnitude < 0.00001f)
                tangent = Vector3.up;
            departureVehicle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f);
            departureTrail.positionCount = 48;
            for (int i = 0; i < 48; i++)
            {
                float u = i / 47f * t;
                Vector2 point = Bezier(new Vector2(-2.6f, -1.35f), new Vector2(-2.45f, 0.2f), new Vector2(-0.65f, 2.2f), u);
                departureTrail.SetPosition(i, new Vector3(point.x, point.y, 0f));
            }
            StyleLine(departureTrail, failure ? Coral : Ember, failure ? 0.75f : 0.95f, failure, 9f, true);
            StyleVehicle(departureVehicleRenderer, failure);
        }

        private void ApplyTransfer(float progress, bool failure)
        {
            float t = reducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, progress);
            Vector2 point = Bezier(new Vector2(-2.75f, -1.25f), new Vector2(-0.15f, 3.1f), new Vector2(2.35f, 0.75f), t);
            Vector2 ahead = Bezier(new Vector2(-2.75f, -1.25f), new Vector2(-0.15f, 3.1f), new Vector2(2.35f, 0.75f), Mathf.Min(1f, t + 0.015f));
            Vector2 tangent = ahead - point;
            if (tangent.sqrMagnitude < 0.00001f) tangent = Vector2.right;
            transferVehicle.localPosition = new Vector3(point.x, point.y, -0.5f);
            transferVehicle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f);
            transferTrail.positionCount = 64;
            for (int i = 0; i < 64; i++)
            {
                float u = i / 63f * t;
                Vector2 p = Bezier(new Vector2(-2.75f, -1.25f), new Vector2(-0.15f, 3.1f), new Vector2(2.35f, 0.75f), u);
                transferTrail.SetPosition(i, new Vector3(p.x, p.y, -0.1f));
            }
            StyleLine(transferGuide, failure ? Coral : Cyan, 0.20f, true, 18f, false);
            StyleLine(transferTrail, failure ? Coral : Cyan, 0.90f, failure, 9f, true);
            StyleVehicle(transferVehicleRenderer, failure);
        }

        private void ApplyOrbit(float progress, bool failure)
        {
            float t = reducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, progress);
            float angle = Mathf.Lerp(-2.35f, 0.45f, t);
            Vector3 position = new Vector3(Mathf.Cos(angle) * 3.45f, -0.55f + Mathf.Sin(angle) * 2.10f, -0.5f);
            orbitVehicle.localPosition = position;
            Vector3 tangent = new Vector3(-Mathf.Sin(angle) * 3.45f, Mathf.Cos(angle) * 2.10f, 0f);
            orbitVehicle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f);
            StyleLine(orbitTrail, failure ? Coral : Cyan, failure ? 0.85f : 0.66f, failure, 14f, false);
            StyleLine(scienceZoneMarker, failure ? Coral : Cyan, 0.90f, true, 5f, false);
            StyleVehicle(orbitVehicleRenderer, failure);
        }

        private void ApplyLanding(float progress, bool failure)
        {
            float t = reducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, progress);
            float finalHeight = failure ? 0.55f : -0.32f;
            landingVehicle.localPosition = new Vector3(Mathf.Lerp(-0.25f, 1.2f, t), Mathf.Lerp(2.35f, finalHeight, t), -0.6f);
            landingVehicle.localRotation = Quaternion.identity;
            landingVehicle.localScale = Vector3.one * Mathf.Lerp(0.88f, 1.18f, t);
            landingTrail.positionCount = 48;
            for (int i = 0; i < 48; i++)
            {
                float sample = i / 47f * t;
                landingTrail.SetPosition(i, new Vector3(
                    Mathf.Lerp(-0.25f, 1.2f, sample), Mathf.Lerp(2.35f, finalHeight, sample), -0.2f));
            }
            StyleLine(landingTrail, failure ? Coral : Ember, 0.82f, failure, 8f, true);
            StyleLine(landingEllipse, failure ? Coral : Cyan, 0.76f, true, 12f, false);
            StyleVehicle(landingVehicleRenderer, failure);
            if (landingShadow != null)
            {
                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, new Color(0.005f, 0.008f, 0.012f, 1f));
                propertyBlock.SetFloat(OpacityId, failure ? 0.12f : Mathf.Lerp(0.12f, 0.72f, t));
                propertyBlock.SetFloat(FadeTailId, 0f);
                landingShadow.SetPropertyBlock(propertyBlock);
            }
        }

        private void UpdateStarParallax(float progress)
        {
            if (reducedMotion)
                return;
            float centered = progress - 0.5f;
            for (int i = 0; i < starLayers.Length; i++)
            {
                float depth = (i + 1) / (float)StarLayerCount;
                starLayers[i].localPosition = new Vector3(centered * 0.22f * depth, centered * 0.08f * depth, 10f + i * 2f);
            }
        }

        private void CreatePresentationCamera(Camera source)
        {
            var cameraObject = new GameObject("LunarPresentationCamera");
            cameraObject.transform.SetParent(generatedRoot, false);
            cameraObject.layer = spaceLayer;
            presentationCamera = cameraObject.AddComponent<Camera>();
            presentationCamera.transform.position = new Vector3(0f, 0f, -24f);
            presentationCamera.transform.rotation = Quaternion.identity;
            presentationCamera.orthographic = true;
            presentationCamera.orthographicSize = 5.6f;
            presentationCamera.nearClipPlane = 0.1f;
            presentationCamera.farClipPlane = 80f;
            presentationCamera.clearFlags = CameraClearFlags.SolidColor;
            presentationCamera.backgroundColor = Void;
            presentationCamera.cullingMask = 1 << spaceLayer;
            presentationCamera.depth = source.depth + 10f;
            presentationCamera.allowHDR = false;
            presentationCamera.allowMSAA = false;
            presentationCamera.useOcclusionCulling = false;
            presentationCamera.enabled = false;
        }

        private void CreateStarfield()
        {
            Transform starRoot = CreateChild("Starfield", generatedRoot).transform;
            for (int i = 0; i < StarLayerCount; i++)
            {
                GameObject layer = CreateChild("StaticPlane_" + i, starRoot);
                layer.transform.localPosition = new Vector3(0f, 0f, 10f + i * 2f);
                starLayers[i] = layer.transform;
                MeshRenderer renderer = AddMeshRenderer(layer, OwnMesh(LunarMeshFactory.CreateStarfield(i, StarCounts[i])), starMaterial);
                propertyBlock.Clear();
                propertyBlock.SetFloat(OpacityId, Mathf.Lerp(0.42f, 0.90f, i / 3f));
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private void CreateDeparture()
        {
            GameObject root = CreatePhaseRoot(0, "Departure");
            AddBody(root.transform, "Earth_Horizon", new Vector3(-3.8f, -3.0f, 3f), 7.6f, earthDay, earthNight, 0.64f,
                new Vector3(-0.45f, 0.65f, -0.8f));
            departureVehicle = AddVehicle(root.transform, "CrewVehicle", new Vector3(-2.6f, -1.35f, -0.5f), 0.90f, out departureVehicleRenderer);
            departureTrail = AddLine(root.transform, "DepartureVector", 48, 0.042f, Ember, 0.9f, false, true);
        }

        private void CreateTransfer()
        {
            GameObject root = CreatePhaseRoot(1, "Transfer");
            AddBody(root.transform, "Earth_DepthLayer", new Vector3(-4.1f, -2.0f, 3f), 3.0f, earthDay, earthNight, 0.48f,
                new Vector3(-0.55f, 0.55f, -0.9f));
            AddBody(root.transform, "Moon_DepthLayer", new Vector3(3.4f, 1.25f, 2f), 2.15f, moonTexture, null, 0f,
                new Vector3(-0.55f, 0.45f, -0.8f));
            transferGuide = AddLine(root.transform, "TransferGuide", 64, 0.025f, Cyan, 0.2f, true, false);
            SetPath(transferGuide, 64, delegate(float u)
            {
                Vector2 p = Bezier(new Vector2(-2.75f, -1.25f), new Vector2(-0.15f, 3.1f), new Vector2(2.35f, 0.75f), u);
                return new Vector3(p.x, p.y, 0f);
            });
            transferTrail = AddLine(root.transform, "TransferActive", 64, 0.038f, Cyan, 0.9f, false, true);
            transferVehicle = AddVehicle(root.transform, "TransferVehicle", Vector3.zero, 0.76f, out transferVehicleRenderer);
        }

        private void CreateOrbit()
        {
            GameObject root = CreatePhaseRoot(2, "LunarOrbit");
            AddBody(root.transform, "Moon_LROC", new Vector3(0f, -0.55f, 2f), 5.8f, moonTexture, null, 0f,
                new Vector3(-0.62f, 0.35f, -0.85f));
            AddBody(root.transform, "Earthrise", new Vector3(4.1f, 2.35f, 3f), 0.78f, earthDay, earthNight, 0.30f,
                new Vector3(-0.4f, 0.55f, -0.9f));
            orbitTrail = AddLine(root.transform, "CyanOrbit", 97, 0.027f, Cyan, 0.66f, false, false);
            SetPath(orbitTrail, 97, delegate(float u)
            {
                float angle = u * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(angle) * 3.45f, -0.55f + Mathf.Sin(angle) * 2.10f, 0f);
            });
            scienceZoneMarker = AddLine(root.transform, "ScienceZone", 49, 0.024f, Cyan, 0.9f, true, false);
            SetPath(scienceZoneMarker, 49, delegate(float u)
            {
                float angle = u * Mathf.PI * 2f;
                return new Vector3(1.12f + Mathf.Cos(angle) * 0.20f, -0.35f + Mathf.Sin(angle) * 0.12f, -0.2f);
            });
            orbitVehicle = AddVehicle(root.transform, "OrbitVehicle", Vector3.zero, 0.62f, out orbitVehicleRenderer);
        }

        private void CreateLanding()
        {
            GameObject root = CreatePhaseRoot(3, "Landing");
            Transform landingLandscape = CreateChild("XZ_Landscape", root.transform).transform;
            landingLandscape.localPosition = new Vector3(0f, -2.45f, 3f);
            landingLandscape.localRotation = Quaternion.Euler(58f, 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                GameObject ridge = CreateChild("ReliefLayer_" + i, landingLandscape);
                ridge.transform.localPosition = new Vector3(0f, i * 0.025f, -2.0f + i * 1.30f);
                MeshRenderer ridgeRenderer = AddMeshRenderer(ridge, OwnMesh(LunarMeshFactory.CreateRidge(i)), surfaceMaterial);
                propertyBlock.Clear();
                propertyBlock.SetTexture(BaseMapId, moonTexture);
                Color tint = i == 0 ? new Color(0.18f, 0.22f, 0.26f, 1f)
                    : i == 1 ? new Color(0.31f, 0.34f, 0.36f, 1f)
                    : new Color(0.47f, 0.48f, 0.48f, 1f);
                propertyBlock.SetColor(BaseColorId, tint);
                propertyBlock.SetFloat(OpacityId, 1f);
                ridgeRenderer.SetPropertyBlock(propertyBlock);
            }

            landingEllipse = AddLine(landingLandscape, "LandingEllipse", 73, 0.035f, Cyan, 0.76f, true, false);
            SetPath(landingEllipse, 73, delegate(float u)
            {
                float angle = u * Mathf.PI * 2f;
                return new Vector3(1.2f + Mathf.Cos(angle) * 1.10f, 0.14f, 0.55f + Mathf.Sin(angle) * 0.55f);
            });
            GameObject shadow = CreateChild("BlobShadow", landingLandscape);
            shadow.transform.localPosition = new Vector3(1.2f, 0.10f, 0.55f);
            shadow.transform.localScale = new Vector3(0.95f, 1f, 0.52f);
            landingShadow = AddMeshRenderer(shadow, OwnMesh(LunarMeshFactory.CreateSoftDiscXZ()), trailMaterial);

            landingTrail = AddLine(root.transform, "DescentVector", 48, 0.038f, Ember, 0.82f, false, true);
            landingVehicle = AddVehicle(root.transform, "LandingVehicle", Vector3.zero, 1f, out landingVehicleRenderer);
        }

        private MeshRenderer AddBody(Transform parent, string name, Vector3 position, float scale,
            Texture2D day, Texture2D night, float nightBlend, Vector3 lightDirection)
        {
            GameObject item = CreateChild(name, parent);
            item.transform.localPosition = position;
            item.transform.localScale = Vector3.one * scale;
            MeshRenderer renderer = AddMeshRenderer(item, quadXY, bodyMaterial);
            propertyBlock.Clear();
            propertyBlock.SetTexture(BaseMapId, day);
            propertyBlock.SetTexture(NightMapId, night != null ? night : day);
            propertyBlock.SetFloat(HasNightId, night != null ? 1f : 0f);
            propertyBlock.SetFloat(NightBlendId, nightBlend);
            propertyBlock.SetVector(LightDirectionId, lightDirection.normalized);
            propertyBlock.SetColor(BaseColorId, Color.white);
            propertyBlock.SetColor(RimColorId, new Color(0.30f, 0.61f, 0.76f, 1f));
            propertyBlock.SetFloat(RimStrengthId, 0.18f);
            propertyBlock.SetFloat(OpacityId, 1f);
            renderer.SetPropertyBlock(propertyBlock);
            return renderer;
        }

        private Transform AddVehicle(Transform parent, string name, Vector3 position, float scale, out MeshRenderer renderer)
        {
            GameObject item = CreateChild(name, parent);
            item.transform.localPosition = position;
            item.transform.localScale = Vector3.one * scale;
            renderer = AddMeshRenderer(item, vehicleMesh, trailMaterial);
            StyleVehicle(renderer, false);
            return item.transform;
        }

        private void StyleVehicle(Renderer renderer, bool failure)
        {
            propertyBlock.Clear();
            propertyBlock.SetColor(BaseColorId, failure ? Coral : Color.white);
            propertyBlock.SetFloat(OpacityId, 1f);
            propertyBlock.SetFloat(DashEnabledId, 0f);
            propertyBlock.SetFloat(FadeTailId, 0f);
            renderer.SetPropertyBlock(propertyBlock);
        }

        private LineRenderer AddLine(Transform parent, string name, int points, float width,
            Color color, float opacity, bool dashed, bool fadeTail)
        {
            GameObject item = CreateChild(name, parent);
            LineRenderer line = item.AddComponent<LineRenderer>();
            line.sharedMaterial = trailMaterial;
            line.useWorldSpace = false;
            line.positionCount = points;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.textureMode = LineTextureMode.Stretch;
            line.alignment = LineAlignment.View;
            line.generateLightingData = false;
            ConfigureRenderer(line);
            StyleLine(line, color, opacity, dashed, 10f, fadeTail);
            return line;
        }

        private void StyleLine(Renderer renderer, Color color, float opacity, bool dashed, float dashScale, bool fadeTail)
        {
            propertyBlock.Clear();
            propertyBlock.SetColor(BaseColorId, color);
            propertyBlock.SetFloat(OpacityId, opacity);
            propertyBlock.SetFloat(DashEnabledId, dashed ? 1f : 0f);
            propertyBlock.SetFloat(DashScaleId, dashScale);
            propertyBlock.SetFloat(FadeTailId, fadeTail ? 1f : 0f);
            renderer.SetPropertyBlock(propertyBlock);
        }

        private static void SetPath(LineRenderer line, int count, Func<float, Vector3> sample)
        {
            line.positionCount = count;
            for (int i = 0; i < count; i++)
                line.SetPosition(i, sample(i / (float)(count - 1)));
        }

        private MeshRenderer AddMeshRenderer(GameObject item, Mesh mesh, Material material)
        {
            MeshFilter filter = item.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureRenderer(renderer);
            return renderer;
        }

        private static void ConfigureRenderer(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private GameObject CreatePhaseRoot(int index, string name)
        {
            GameObject root = CreateChild(name, generatedRoot);
            phaseRoots[index] = root;
            root.SetActive(false);
            return root;
        }

        private GameObject CreateChild(string name, Transform parent)
        {
            var item = new GameObject(name);
            item.layer = spaceLayer;
            item.transform.SetParent(parent, false);
            return item;
        }

        private void ActivatePhaseRoot(LunarPresentationPhase value)
        {
            for (int i = 0; i < phaseRoots.Length; i++)
                phaseRoots[i].SetActive(i == PhaseIndex(value));
        }

        private static int PhaseIndex(LunarPresentationPhase value)
        {
            switch (value)
            {
                case LunarPresentationPhase.Departure: return 0;
                case LunarPresentationPhase.Transfer: return 1;
                case LunarPresentationPhase.LunarOrbit: return 2;
                default: return 3;
            }
        }

        private static LunarPresentationPhase FailureVisualPhase(LunarFailurePhase value)
        {
            switch (value)
            {
                case LunarFailurePhase.Departure: return LunarPresentationPhase.Departure;
                case LunarFailurePhase.Transfer: return LunarPresentationPhase.Transfer;
                case LunarFailurePhase.LunarOrbit: return LunarPresentationPhase.LunarOrbit;
                default: return LunarPresentationPhase.Landing;
            }
        }

        private Mesh OwnMesh(Mesh mesh)
        {
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private static Vector2 Bezier(Vector2 start, Vector2 control, Vector2 end, float t)
        {
            float inverse = 1f - t;
            return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
        }

        private static T RequireResource<T>(string path) where T : Object
        {
            T resource = Resources.Load<T>(path);
            if (resource == null)
                throw new InvalidOperationException("Missing lunar presentation resource: Resources/" + path);
            return resource;
        }

        private static Material RequireMaterial(string path)
        {
            Material material = RequireResource<Material>(path);
            if (material.shader == null || !material.shader.isSupported)
                throw new InvalidOperationException("Unsupported lunar presentation shader: Resources/" + path);
            return material;
        }

        private static int FindUnusedLayer()
        {
            for (int layer = 30; layer >= 8; layer--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
                    return layer;
            return 30;
        }

        private void OnDisable()
        {
            if (initialized && phase != LunarPresentationPhase.Inactive)
                ReturnToMap();
        }

        private void OnDestroy()
        {
            if (initialized && phase != LunarPresentationPhase.Inactive)
                ReturnToMap();
            for (int i = 0; i < ownedMeshes.Count; i++)
                if (ownedMeshes[i] != null)
                    Destroy(ownedMeshes[i]);
            ownedMeshes.Clear();
        }
    }
}
