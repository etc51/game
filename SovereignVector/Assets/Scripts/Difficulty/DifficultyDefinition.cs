using System;

namespace SovereignVector.Difficulty
{
    public sealed class DifficultyDefinition
    {
        internal DifficultyDefinition(
            DifficultyId id,
            string displayName,
            string description,
            int campaignMonths,
            DifficultyModifiers modifiers)
        {
            int rawId = (int)id;
            if (rawId < (int)DifficultyId.Easy || rawId > (int)DifficultyId.Hard)
                throw new ArgumentOutOfRangeException("id");
            if (string.IsNullOrEmpty(displayName))
                throw new ArgumentException("Название сложности не задано.", "displayName");
            if (string.IsNullOrEmpty(description))
                throw new ArgumentException("Описание сложности не задано.", "description");
            if (campaignMonths != 24)
                throw new ArgumentOutOfRangeException("campaignMonths", "Кампания рассчитана ровно на 24 месяца.");
            if (modifiers == null)
                throw new ArgumentNullException("modifiers");

            Id = id;
            DisplayName = displayName;
            Description = description;
            CampaignMonths = campaignMonths;
            Modifiers = modifiers;
        }

        public DifficultyId Id { get; private set; }
        public string DisplayName { get; private set; }
        public string Description { get; private set; }
        public int CampaignMonths { get; private set; }
        public DifficultyModifiers Modifiers { get; private set; }
    }
}
