using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace SovereignVector.Environment
{
    public enum LivingStormPhase
    {
        Forecast,
        Active,
        Decaying,
        Resolved
    }

    public enum LivingCurrentDirection
    {
        Forward,
        Reverse
    }

    public struct LivingGeoPoint
    {
        public LivingGeoPoint(float longitude, float latitude)
        {
            Longitude = longitude;
            Latitude = latitude;
        }

        public float Longitude { get; private set; }
        public float Latitude { get; private set; }
    }

    public struct LivingDriftVector
    {
        public LivingDriftVector(float u, float v)
        {
            U = u;
            V = v;
        }

        public float U { get; private set; }
        public float V { get; private set; }
    }

    /// <summary>Authored visual state. It contains no gameplay modifier or resolver.</summary>
    public sealed class LivingCloudState
    {
        internal LivingCloudState(float coverage, float opacity, LivingDriftVector drift)
        {
            Coverage = coverage;
            Opacity = opacity;
            Drift = drift;
        }

        public float Coverage { get; private set; }
        public float Opacity { get; private set; }
        public LivingDriftVector Drift { get; private set; }
    }

    /// <summary>One deterministic alternate-history storm episode.</summary>
    public sealed class LivingStormState
    {
        internal LivingStormState(
            LivingStormPhase phase,
            LivingGeoPoint center,
            float radiusDegrees,
            float severity,
            float severityMin,
            float severityMax,
            float confidence,
            int forecastTicks,
            bool isVisible,
            IReadOnlyList<LivingGeoPoint> forecastTrack)
        {
            Id = LivingWorldScenario.StormId;
            Phase = phase;
            Center = center;
            RadiusDegrees = radiusDegrees;
            Severity = severity;
            SeverityMin = severityMin;
            SeverityMax = severityMax;
            Confidence = confidence;
            ForecastTicks = forecastTicks;
            IsVisible = isVisible;
            ForecastTrack = forecastTrack;
            AffectedRouteIds = LivingWorldScenario.StormRoutes;
        }

        public string Id { get; private set; }
        public LivingStormPhase Phase { get; private set; }
        public LivingGeoPoint Center { get; private set; }
        public float RadiusDegrees { get; private set; }
        public float Severity { get; private set; }
        public float SeverityMin { get; private set; }
        public float SeverityMax { get; private set; }
        public float Confidence { get; private set; }
        public int ForecastTicks { get; private set; }
        public bool IsVisible { get; private set; }
        public IReadOnlyList<LivingGeoPoint> ForecastTrack { get; private set; }
        public IReadOnlyList<string> AffectedRouteIds { get; private set; }
    }

    public sealed class LivingCurrentState
    {
        internal LivingCurrentState(
            string id,
            LivingGeoPoint[] polyline,
            LivingCurrentDirection direction,
            float visualSpeed)
        {
            Id = id;
            Polyline = Array.AsReadOnly(polyline);
            Direction = direction;
            VisualSpeed = visualSpeed;
        }

        public string Id { get; private set; }
        public IReadOnlyList<LivingGeoPoint> Polyline { get; private set; }
        public LivingCurrentDirection Direction { get; private set; }
        public float VisualSpeed { get; private set; }
    }

    public sealed class LivingWorldFrame
    {
        internal LivingWorldFrame(int month, LivingCloudState cloud, LivingStormState storm)
        {
            Month = month;
            Cloud = cloud;
            Storm = storm;
            Currents = LivingWorldScenario.MajorCurrents;
        }

        public int Month { get; private set; }
        public LivingCloudState Cloud { get; private set; }
        public LivingStormState Storm { get; private set; }
        public IReadOnlyList<LivingCurrentState> Currents { get; private set; }
    }

    /// <summary>
    /// Pure, presentation-only scenario data. There is no random source, clock,
    /// simulation mutation, route multiplier or launch probability in this file.
    /// </summary>
    public static class LivingWorldScenario
    {
        public const int MonthCount = 24;
        public const int MajorCurrentCap = 6;
        public const string ScenarioId = "sv_living_world_01";
        public const string StormId = "storm_north_atlantic_04";

        internal static readonly IReadOnlyList<string> StormRoutes =
            Array.AsReadOnly(new[] { "route_north_atlantic" });

        private static readonly IReadOnlyList<LivingGeoPoint> EmptyTrack =
            Array.AsReadOnly(new LivingGeoPoint[0]);

        private static readonly IReadOnlyList<LivingGeoPoint> NorthAtlanticTrack =
            Array.AsReadOnly(new[]
            {
                new LivingGeoPoint(-48f, 48f),
                new LivingGeoPoint(-42f, 52f),
                new LivingGeoPoint(-34f, 56f),
                new LivingGeoPoint(-25f, 58f)
            });

        internal static readonly IReadOnlyList<LivingCurrentState> MajorCurrents =
            Array.AsReadOnly(new[]
            {
                new LivingCurrentState(
                    "current_north_atlantic_drift",
                    new[]
                    {
                        new LivingGeoPoint(-75f, 35f), new LivingGeoPoint(-60f, 40f),
                        new LivingGeoPoint(-45f, 48f), new LivingGeoPoint(-30f, 53f),
                        new LivingGeoPoint(-15f, 55f)
                    },
                    LivingCurrentDirection.Forward, 0.020f),
                new LivingCurrentState(
                    "current_north_pacific_drift",
                    new[]
                    {
                        new LivingGeoPoint(150f, 28f), new LivingGeoPoint(175f, 35f),
                        new LivingGeoPoint(-165f, 41f), new LivingGeoPoint(-135f, 43f)
                    },
                    LivingCurrentDirection.Forward, 0.017f),
                new LivingCurrentState(
                    "current_south_atlantic_gyre",
                    new[]
                    {
                        new LivingGeoPoint(10f, -12f), new LivingGeoPoint(-18f, -20f),
                        new LivingGeoPoint(-32f, -32f), new LivingGeoPoint(-12f, -43f),
                        new LivingGeoPoint(12f, -35f)
                    },
                    LivingCurrentDirection.Reverse, 0.014f),
                new LivingCurrentState(
                    "current_indian_ocean_gyre",
                    new[]
                    {
                        new LivingGeoPoint(55f, -12f), new LivingGeoPoint(78f, -20f),
                        new LivingGeoPoint(103f, -32f), new LivingGeoPoint(82f, -43f),
                        new LivingGeoPoint(58f, -34f)
                    },
                    LivingCurrentDirection.Forward, 0.016f),
                new LivingCurrentState(
                    "current_antarctic_circumpolar",
                    new[]
                    {
                        new LivingGeoPoint(-170f, -55f), new LivingGeoPoint(-110f, -58f),
                        new LivingGeoPoint(-50f, -55f), new LivingGeoPoint(10f, -58f),
                        new LivingGeoPoint(70f, -55f), new LivingGeoPoint(130f, -58f),
                        new LivingGeoPoint(170f, -55f)
                    },
                    LivingCurrentDirection.Forward, 0.012f),
                new LivingCurrentState(
                    "current_equatorial_pacific",
                    new[]
                    {
                        new LivingGeoPoint(-165f, 6f), new LivingGeoPoint(-135f, 4f),
                        new LivingGeoPoint(-110f, 2f), new LivingGeoPoint(-88f, 0f)
                    },
                    LivingCurrentDirection.Reverse, 0.018f)
            });

        private static readonly LivingCloudState[] Clouds =
        {
            new LivingCloudState(0.46f, 0.12f, new LivingDriftVector( 0.0008f,  0.0002f)),
            new LivingCloudState(0.48f, 0.13f, new LivingDriftVector( 0.0009f,  0.0002f)),
            new LivingCloudState(0.52f, 0.15f, new LivingDriftVector( 0.0010f,  0.0003f)),
            new LivingCloudState(0.58f, 0.18f, new LivingDriftVector( 0.0011f,  0.0003f)),
            new LivingCloudState(0.55f, 0.16f, new LivingDriftVector( 0.0010f,  0.0002f)),
            new LivingCloudState(0.50f, 0.14f, new LivingDriftVector( 0.0008f,  0.0001f)),
            new LivingCloudState(0.47f, 0.12f, new LivingDriftVector( 0.0007f, -0.0001f)),
            new LivingCloudState(0.45f, 0.11f, new LivingDriftVector( 0.0006f, -0.0002f)),
            new LivingCloudState(0.49f, 0.13f, new LivingDriftVector( 0.0007f, -0.0002f)),
            new LivingCloudState(0.53f, 0.15f, new LivingDriftVector( 0.0009f, -0.0001f)),
            new LivingCloudState(0.51f, 0.14f, new LivingDriftVector( 0.0010f,  0.0001f)),
            new LivingCloudState(0.48f, 0.12f, new LivingDriftVector( 0.0009f,  0.0002f)),
            new LivingCloudState(0.46f, 0.12f, new LivingDriftVector( 0.0008f,  0.0002f)),
            new LivingCloudState(0.50f, 0.14f, new LivingDriftVector( 0.0010f,  0.0001f)),
            new LivingCloudState(0.54f, 0.16f, new LivingDriftVector( 0.0011f,  0.0002f)),
            new LivingCloudState(0.57f, 0.17f, new LivingDriftVector( 0.0012f,  0.0003f)),
            new LivingCloudState(0.56f, 0.16f, new LivingDriftVector( 0.0011f,  0.0002f)),
            new LivingCloudState(0.52f, 0.14f, new LivingDriftVector( 0.0009f,  0.0001f)),
            new LivingCloudState(0.49f, 0.13f, new LivingDriftVector( 0.0007f, -0.0001f)),
            new LivingCloudState(0.47f, 0.12f, new LivingDriftVector( 0.0006f, -0.0002f)),
            new LivingCloudState(0.51f, 0.14f, new LivingDriftVector( 0.0008f, -0.0002f)),
            new LivingCloudState(0.55f, 0.16f, new LivingDriftVector( 0.0010f, -0.0001f)),
            new LivingCloudState(0.53f, 0.15f, new LivingDriftVector( 0.0011f,  0.0001f)),
            new LivingCloudState(0.50f, 0.13f, new LivingDriftVector( 0.0009f,  0.0002f))
        };

        private static readonly IReadOnlyList<LivingWorldFrame> Frames = BuildFrames();

        public static LivingWorldFrame GetFrame(int month)
        {
            if (month < 1 || month > MonthCount)
                throw new ArgumentOutOfRangeException(nameof(month), "Living world months are 1..24.");
            return Frames[month - 1];
        }

        private static IReadOnlyList<LivingWorldFrame> BuildFrames()
        {
            var frames = new LivingWorldFrame[MonthCount];
            for (int i = 0; i < frames.Length; i++)
            {
                int month = i + 1;
                frames[i] = new LivingWorldFrame(month, Clouds[i], StormForMonth(month));
            }
            return Array.AsReadOnly(frames);
        }

        private static LivingStormState StormForMonth(int month)
        {
            switch (month)
            {
                case 3:
                    return new LivingStormState(
                        LivingStormPhase.Forecast, new LivingGeoPoint(-48f, 48f),
                        10f, 0.70f, 0.60f, 0.80f, 0.80f, 1, true, NorthAtlanticTrack);
                case 4:
                    return new LivingStormState(
                        LivingStormPhase.Active, new LivingGeoPoint(-42f, 52f),
                        11f, 0.72f, 0.72f, 0.72f, 1.00f, 0, true, EmptyTrack);
                case 5:
                    return new LivingStormState(
                        LivingStormPhase.Decaying, new LivingGeoPoint(-34f, 56f),
                        12f, 0.42f, 0.35f, 0.50f, 0.90f, 0, true, EmptyTrack);
                case 6:
                    return new LivingStormState(
                        LivingStormPhase.Resolved, new LivingGeoPoint(-25f, 58f),
                        9f, 0f, 0f, 0f, 1.00f, 0, true, EmptyTrack);
                default:
                    return new LivingStormState(
                        LivingStormPhase.Resolved, new LivingGeoPoint(-25f, 58f),
                        9f, 0f, 0f, 0f, 1.00f, 0, false, EmptyTrack);
            }
        }
    }
}
