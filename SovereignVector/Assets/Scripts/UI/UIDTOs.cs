using System;

namespace SovereignVector.UI
{
    /// <summary>Режим содержимого универсальной событийной панели.</summary>
    public enum EventViewKind
    {
        Generic = 0,
        Crisis = 1,
        Diplomacy = 2,
        Military = 3,
        Research = 4,
        Space = 5
    }

    /// <summary>Независимая от симуляции модель карточки стартовой страны.</summary>
    [Serializable]
    public sealed class CountryCardData
    {
        public string Iso3 { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Government { get; set; } = string.Empty;
        public string Objective { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string TreasuryText { get; set; } = string.Empty;
        public string StabilityText { get; set; } = string.Empty;
    }

    /// <summary>Все значения HUD передаются уже отформатированными для выбранной локали.</summary>
    [Serializable]
    public sealed class HudData
    {
        public string CountryName { get; set; } = string.Empty;
        public string MonthLabel { get; set; } = string.Empty;
        public string TreasuryText { get; set; } = string.Empty;
        public string PoliticalCapitalText { get; set; } = string.Empty;
        public string EnergyText { get; set; } = string.Empty;
        public string StabilityText { get; set; } = string.Empty;
        public string ResearchText { get; set; } = string.Empty;
        public string TensionText { get; set; } = string.Empty;
        public string SpeedText { get; set; } = string.Empty;
        public string InspectorTitle { get; set; } = string.Empty;
        public string InspectorText { get; set; } = string.Empty;
        public string StatusText { get; set; } = string.Empty;
        public string LogText { get; set; } = string.Empty;
        public bool NightMode { get; set; }
    }

    /// <summary>Одно решение события; Effects должно содержать цену и последствия.</summary>
    [Serializable]
    public sealed class ChoiceViewData
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Effects { get; set; } = string.Empty;
        public bool IsEnabled { get; set; } = true;
    }

    /// <summary>Событие, дипломатия, военный инцидент, исследования или космос.</summary>
    [Serializable]
    public sealed class EventViewData
    {
        public EventViewKind Kind { get; set; } = EventViewKind.Generic;
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Context { get; set; } = string.Empty;
        public ChoiceViewData[] Choices { get; set; } = Array.Empty<ChoiceViewData>();
        public bool AllowDismiss { get; set; } = true;
    }

    /// <summary>Итог кампании и объяснение ключевых причин результата.</summary>
    [Serializable]
    public sealed class ResultViewData
    {
        public string Title { get; set; } = string.Empty;
        public string Outcome { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string[] KeyDecisions { get; set; } = Array.Empty<string>();
        public bool IsVictory { get; set; }
    }
}
