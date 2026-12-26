using System;

namespace SovereignVector.SpacePresentation
{
    /// <summary>Presentation phases never represent simulation phases or unresolved gameplay.</summary>
    public enum LunarPresentationPhase
    {
        Inactive = 0,
        Departure = 1,
        Transfer = 2,
        LunarOrbit = 3,
        Landing = 4,
        Telemetry = 5
    }

    /// <summary>The externally resolved phase at which a failed mission ends its visual sequence.</summary>
    public enum LunarFailurePhase
    {
        None = 0,
        Departure = 1,
        Transfer = 2,
        LunarOrbit = 3,
        Landing = 4
    }

    /// <summary>
    /// Immutable-by-convention input to the lunar presentation. Play takes a defensive copy.
    /// This DTO has no dependency on campaign state and contains no unresolved decision.
    /// </summary>
    [Serializable]
    public sealed class MissionPresentationData
    {
        public string MissionId = "lunar-resolved";
        public bool Success;
        public LunarFailurePhase FailurePhase = LunarFailurePhase.Landing;
        public string Title;
        public string Description;
        public string Architecture;
        public string ScienceZone;
        public int LaunchMonth;
        public int RemainingTicks;
        public int Reliability;
        public int Roll = -1;
        public int Science;
        public int Prestige;
        public int Legacy;
        public string[] Reasons = Array.Empty<string>();

        public MissionPresentationData Clone()
        {
            return new MissionPresentationData
            {
                MissionId = MissionId,
                Success = Success,
                FailurePhase = FailurePhase,
                Title = Title,
                Description = Description,
                Architecture = Architecture,
                ScienceZone = ScienceZone,
                LaunchMonth = LaunchMonth,
                RemainingTicks = RemainingTicks,
                Reliability = Reliability,
                Roll = Roll,
                Science = Science,
                Prestige = Prestige,
                Legacy = Legacy,
                Reasons = Reasons == null ? Array.Empty<string>() : (string[])Reasons.Clone()
            };
        }

        internal void NormalizeForDisplay()
        {
            MissionId = NonEmpty(MissionId, "lunar-resolved");
            Title = NonEmpty(Title, Success ? "Лунная миссия успешна" : "Лунная миссия не удалась");
            Description = NonEmpty(Description, Success
                ? "Прибытие подтверждено. Научный результат зафиксирован внешним расчётом миссии."
                : "Связь завершена. Причина и последствия зафиксированы внешним расчётом миссии.");
            Architecture = NonEmpty(Architecture, "Лунная экспедиция");
            ScienceZone = NonEmpty(ScienceZone, "Научная зона задана сценарием");
            Reliability = Clamp(Reliability, 0, 100);
            LaunchMonth = Math.Max(0, LaunchMonth);
            RemainingTicks = Math.Max(0, RemainingTicks);
            if (Success)
                FailurePhase = LunarFailurePhase.None;
            else if (FailurePhase == LunarFailurePhase.None)
                FailurePhase = LunarFailurePhase.Landing;
        }

        private static string NonEmpty(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }
    }
}
