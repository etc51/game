using System;
using System.Collections.Generic;

namespace SovereignVector.Environment
{
    /// <summary>
    /// Dependency-free checks for the pure authored state model.
    /// Call RunAll explicitly from a test harness on a machine where Unity work is allowed.
    /// </summary>
    public static class LivingWorldSelfTests
    {
        public static void RunAll()
        {
            AllTwentyFourFramesAreValid();
            StormTimelineIsAuthoredAndTelegraphed();
            CurrentDataIsStableAndBounded();
            RepeatedReadsAreDeterministic();
            InvalidMonthsAreRejected();
        }

        public static void AllTwentyFourFramesAreValid()
        {
            for (int month = 1; month <= LivingWorldScenario.MonthCount; month++)
            {
                LivingWorldFrame frame = LivingWorldScenario.GetFrame(month);
                Assert(frame != null && frame.Month == month, "Living world: month keyframe mismatch.");
                Assert(frame.Currents != null && frame.Currents.Count == 6,
                    "Living world: exactly six major currents are required.");
                Assert(frame.Currents.Count <= LivingWorldScenario.MajorCurrentCap,
                    "Living world: current cap exceeded.");
                AssertNormalized(frame.Cloud.Coverage, "cloud coverage");
                AssertNormalized(frame.Cloud.Opacity, "cloud opacity");
                AssertFinite(frame.Cloud.Drift.U, "cloud drift U");
                AssertFinite(frame.Cloud.Drift.V, "cloud drift V");
                double driftSpeed = Math.Sqrt(
                    frame.Cloud.Drift.U * frame.Cloud.Drift.U +
                    frame.Cloud.Drift.V * frame.Cloud.Drift.V);
                Assert(driftSpeed <= 0.0030001, "Living world: cloud drift exceeds 0.003 UV/s.");

                LivingStormState storm = frame.Storm;
                Assert(storm.Id == LivingWorldScenario.StormId, "Living world: unstable storm id.");
                AssertFinite(storm.Center.Longitude, "storm longitude");
                AssertFinite(storm.Center.Latitude, "storm latitude");
                AssertGeo(storm.Center, "storm center");
                Assert(storm.RadiusDegrees > 0f && storm.RadiusDegrees <= 30f,
                    "Living world: invalid storm radius.");
                AssertNormalized(storm.Severity, "storm severity");
                AssertNormalized(storm.SeverityMin, "storm severity minimum");
                AssertNormalized(storm.SeverityMax, "storm severity maximum");
                AssertNormalized(storm.Confidence, "storm confidence");
                Assert(storm.SeverityMin <= storm.Severity && storm.Severity <= storm.SeverityMax,
                    "Living world: severity is outside its authored range.");
                Assert(storm.ForecastTicks >= 0, "Living world: negative forecast duration.");
                Assert(storm.AffectedRouteIds.Count == 1 &&
                       storm.AffectedRouteIds[0] == "route_north_atlantic",
                    "Living world: authored storm target changed.");
            }
        }

        public static void StormTimelineIsAuthoredAndTelegraphed()
        {
            Assert(!LivingWorldScenario.GetFrame(2).Storm.IsVisible,
                "Living world: storm appeared before its telegraph.");
            LivingStormState forecast = LivingWorldScenario.GetFrame(3).Storm;
            Assert(forecast.IsVisible && forecast.Phase == LivingStormPhase.Forecast,
                "Living world: month 3 must be forecast.");
            Assert(forecast.ForecastTicks >= 1 && forecast.ForecastTrack.Count >= 2,
                "Living world: forecast must have a track and at least one tick of telegraph.");
            Assert(LivingWorldScenario.GetFrame(4).Storm.Phase == LivingStormPhase.Active,
                "Living world: month 4 must be active.");
            Assert(LivingWorldScenario.GetFrame(5).Storm.Phase == LivingStormPhase.Decaying,
                "Living world: month 5 must be decaying.");
            Assert(LivingWorldScenario.GetFrame(6).Storm.Phase == LivingStormPhase.Resolved &&
                   LivingWorldScenario.GetFrame(6).Storm.IsVisible,
                "Living world: month 6 must show resolution.");
            for (int month = 7; month <= LivingWorldScenario.MonthCount; month++)
            {
                LivingStormState storm = LivingWorldScenario.GetFrame(month).Storm;
                Assert(storm.Phase == LivingStormPhase.Resolved && !storm.IsVisible,
                    "Living world: resolved storm must not restart later in the scenario.");
            }
        }

        public static void CurrentDataIsStableAndBounded()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            bool hasDatelineCrossing = false;
            IReadOnlyList<LivingCurrentState> currents = LivingWorldScenario.GetFrame(1).Currents;
            foreach (LivingCurrentState current in currents)
            {
                Assert(ids.Add(current.Id), "Living world: duplicate current id.");
                Assert(current.Polyline.Count >= 2, "Living world: current needs at least two points.");
                AssertFinite(current.VisualSpeed, "current visual speed");
                Assert(current.VisualSpeed >= 0f, "Living world: negative visual speed.");
                for (int i = 0; i < current.Polyline.Count; i++)
                {
                    AssertGeo(current.Polyline[i], "current point");
                    if (i > 0 && Math.Abs(
                            current.Polyline[i].Longitude - current.Polyline[i - 1].Longitude) > 180f)
                        hasDatelineCrossing = true;
                }
            }
            Assert(hasDatelineCrossing, "Living world: dateline fixture is missing.");
            var mutableCheck = currents as IList<LivingCurrentState>;
            Assert(mutableCheck != null && mutableCheck.IsReadOnly,
                "Living world: current collection must be read-only.");
        }

        public static void RepeatedReadsAreDeterministic()
        {
            LivingWorldFrame before = LivingWorldScenario.GetFrame(4);
            LivingWorldScenario.GetFrame(19);
            LivingWorldScenario.GetFrame(1);
            LivingWorldFrame after = LivingWorldScenario.GetFrame(4);
            Assert(ReferenceEquals(before, after), "Living world: frame allocation changed between reads.");
            Assert(before.Cloud.Coverage == after.Cloud.Coverage &&
                   before.Cloud.Opacity == after.Cloud.Opacity &&
                   before.Storm.Severity == after.Storm.Severity &&
                   before.Storm.Center.Longitude == after.Storm.Center.Longitude,
                "Living world: repeated read changed authored values.");
        }

        public static void InvalidMonthsAreRejected()
        {
            AssertThrows(0);
            AssertThrows(25);
        }

        private static void AssertThrows(int month)
        {
            bool rejected = false;
            try
            {
                LivingWorldScenario.GetFrame(month);
            }
            catch (ArgumentOutOfRangeException)
            {
                rejected = true;
            }
            Assert(rejected, "Living world: invalid month was not rejected.");
        }

        private static void AssertGeo(LivingGeoPoint point, string name)
        {
            AssertFinite(point.Longitude, name + " longitude");
            AssertFinite(point.Latitude, name + " latitude");
            Assert(point.Longitude >= -180f && point.Longitude <= 180f,
                "Living world: longitude outside -180..180 for " + name + ".");
            Assert(point.Latitude >= -90f && point.Latitude <= 90f,
                "Living world: latitude outside -90..90 for " + name + ".");
        }

        private static void AssertNormalized(float value, string name)
        {
            AssertFinite(value, name);
            Assert(value >= 0f && value <= 1f, "Living world: normalized value out of range: " + name + ".");
        }

        private static void AssertFinite(float value, string name)
        {
            Assert(!float.IsNaN(value) && !float.IsInfinity(value),
                "Living world: non-finite value: " + name + ".");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
