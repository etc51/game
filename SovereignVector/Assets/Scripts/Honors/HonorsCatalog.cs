using System.Collections.Generic;

namespace SovereignVector.Honors
{
    // Названия вымышлены и принадлежат только альтернативной истории игры.
    // Каждый вызов возвращает новые объекты, чтобы потребитель не менял глобальный каталог.
    public static class HonorsCatalog
    {
        public static List<HonorsAwardDefinition> All
        {
            get { return CreateDefinitions(); }
        }

        public static HonorsAwardDefinition FindAward(string awardId)
        {
            List<HonorsAwardDefinition> definitions = All;
            for (int i = 0; i < definitions.Count; i++)
            {
                if (definitions[i].Id == awardId)
                    return definitions[i];
            }
            return null;
        }

        public static bool IsKnownCategory(string category)
        {
            return category == HonorsCategories.War ||
                category == HonorsCategories.Disaster ||
                category == HonorsCategories.Intelligence ||
                category == HonorsCategories.Moon;
        }

        public static bool IsKnownOutcome(string outcome)
        {
            return outcome == HonorsOutcomes.Rescue ||
                outcome == HonorsOutcomes.Protection ||
                outcome == HonorsOutcomes.CatastrophePrevention ||
                outcome == HonorsOutcomes.CrewPreservation ||
                outcome == HonorsOutcomes.SciencePreservation;
        }

        public static bool IsKnownRightsStatus(string status)
        {
            return status == HonorsRightsStatuses.NotReviewed ||
                status == HonorsRightsStatuses.AllegedUnresolved ||
                status == HonorsRightsStatuses.Cleared ||
                status == HonorsRightsStatuses.ConfirmedViolation;
        }

        private static List<HonorsAwardDefinition> CreateDefinitions()
        {
            List<string> allCategories = new List<string>
            {
                HonorsCategories.War,
                HonorsCategories.Disaster,
                HonorsCategories.Intelligence,
                HonorsCategories.Moon
            };
            List<string> allOutcomes = new List<string>
            {
                HonorsOutcomes.Rescue,
                HonorsOutcomes.Protection,
                HonorsOutcomes.CatastrophePrevention,
                HonorsOutcomes.CrewPreservation,
                HonorsOutcomes.SciencePreservation
            };

            return new List<HonorsAwardDefinition>
            {
                new HonorsAwardDefinition
                {
                    Id = "ribbon-of-care",
                    Title = "Лента заботы",
                    Rank = 1,
                    MaxPerCampaign = 0,
                    AllowedCategories = new List<string>(allCategories),
                    AllowedOutcomes = new List<string>(allOutcomes),
                    BaseEffects = new HonorsEffectDelta { PublicConsent = 1 }
                },
                new HonorsAwardDefinition
                {
                    Id = "order-of-shelter",
                    Title = "Орден укрытия",
                    Rank = 2,
                    MaxPerCampaign = 0,
                    AllowedCategories = new List<string>
                    {
                        HonorsCategories.War,
                        HonorsCategories.Disaster,
                        HonorsCategories.Intelligence
                    },
                    AllowedOutcomes = new List<string>(allOutcomes),
                    BaseEffects = new HonorsEffectDelta
                    {
                        PublicConsent = 2,
                        Legitimacy = 1,
                        InternationalTrust = 1
                    }
                },
                new HonorsAwardDefinition
                {
                    Id = "lunar-merit",
                    Title = "Знак лунного наследия",
                    Rank = 2,
                    MaxPerCampaign = 0,
                    AllowedCategories = new List<string> { HonorsCategories.Moon },
                    AllowedOutcomes = new List<string>
                    {
                        HonorsOutcomes.CrewPreservation,
                        HonorsOutcomes.SciencePreservation
                    },
                    BaseEffects = new HonorsEffectDelta
                    {
                        PublicConsent = 1,
                        Legitimacy = 1,
                        ResearchSpace = 2,
                        InternationalTrust = 1
                    }
                },
                new HonorsAwardDefinition
                {
                    Id = "star-of-protection",
                    Title = "Звезда защиты",
                    Rank = 3,
                    MaxPerCampaign = 0,
                    AllowedCategories = new List<string>(allCategories),
                    AllowedOutcomes = new List<string>(allOutcomes),
                    BaseEffects = new HonorsEffectDelta
                    {
                        PublicConsent = 3,
                        Legitimacy = 2,
                        ResearchSpace = 1,
                        InternationalTrust = 1
                    }
                },
                new HonorsAwardDefinition
                {
                    Id = "guardian-of-life",
                    Title = "Хранитель жизни",
                    Rank = 4,
                    MaxPerCampaign = 1,
                    AllowedCategories = new List<string>(allCategories),
                    AllowedOutcomes = new List<string>(allOutcomes),
                    BaseEffects = new HonorsEffectDelta
                    {
                        PublicConsent = 4,
                        Legitimacy = 3,
                        ResearchSpace = 2,
                        InternationalTrust = 2
                    }
                }
            };
        }
    }
}
