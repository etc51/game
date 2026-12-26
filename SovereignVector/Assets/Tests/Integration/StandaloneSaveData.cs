#if INTEGRATION_SELF_TEST_MAIN
using System;
using System.Collections.Generic;

namespace SovereignVector
{
    // Точная используемая часть CampaignExtensionSaveData для старого standalone csc.
    // Production CampaignExtensionSave.cs остаётся источником в Unity; здесь нет save service или Unity API.
    [Serializable]
    public sealed class CampaignExtensionSaveData
    {
        public const int CurrentSchemaVersion = 1;
        public int SchemaVersion = CurrentSchemaVersion;
        public string PlayerIso3 = string.Empty;
        public string DifficultyId = "Normal";
        public int SharedActionPointsRemaining = 3;
        public string CoreJson = string.Empty;
        public string InternationalJson = string.Empty;
        public string IntelligenceJson = string.Empty;
        public string HonorsJson = string.Empty;
        public string OrbitalJson = string.Empty;
        public List<string> AppliedModuleActionIds = new List<string>();
    }
}
#endif
