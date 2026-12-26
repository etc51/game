using System;
using System.Collections.Generic;

namespace SovereignVector.Orbital
{
    public sealed partial class OrbitalEngine
    {
        public OrbitalLaunchPreview LaunchPreview()
        {
            return LaunchPreview(State == null ? null : State.PlayerIso3);
        }

        public OrbitalLaunchPreview LaunchPreview(string factionId)
        {
            OrbitalLaunchPreview preview = new OrbitalLaunchPreview();
            if (State == null)
            {
                preview.BlockingReasons.Add("Сначала вызовите StartNew или Load.");
                return preview;
            }
            string id = string.IsNullOrEmpty(factionId) ? State.PlayerIso3 : factionId;
            OrbitalFactionState faction = State.GetFaction(id);
            preview.FactionId = id;
            preview.Month = State.Month;
            preview.ProtectedLastWindow = State.Month == 22;
            preview.NextAlternativeWindow = OrbitalRules.NextMoonWindow(State.Month);
            if (faction == null)
            {
                preview.BlockingReasons.Add("Неизвестная сторона.");
                return preview;
            }

            preview.LaunchProbability = OrbitalRules.LaunchProbability(faction);
            preview.TransitProbability = OrbitalRules.TransitProbability(faction);
            preview.ArrivalProbability = OrbitalRules.ArrivalProbability(faction);
            preview.MissionProbability = preview.LaunchProbability * preview.TransitProbability * preview.ArrivalProbability;
            CollectLaunchBlockers(faction, preview.BlockingReasons);
            AddLayerForecast(preview, "leo");
            AddLayerForecast(preview, "cislunar");
            preview.LayerRisks.Sort(delegate(OrbitalLayerForecast a, OrbitalLayerForecast b)
            {
                int risk = b.Risk.CompareTo(a.Risk);
                return risk != 0 ? risk : string.CompareOrdinal(a.LayerId, b.LayerId);
            });
            for (int i = 0; i < preview.LayerRisks.Count && preview.PrimaryRisks.Count < 3; i++)
            {
                OrbitalLayerForecast layer = preview.LayerRisks[i];
                preview.PrimaryRisks.Add(layer.LayerId + ": " + layer.Status + ", risk " + OrbitalKeyedRoll.Number(layer.Risk));
            }
            if (faction.CommunicationQuality < 0.25 && preview.PrimaryRisks.Count < 3) preview.PrimaryRisks.Add("Связь <0,25: научные пакеты останутся в буфере.");
            preview.CanLaunch = preview.BlockingReasons.Count == 0;
            return preview;
        }

        private void CollectLaunchBlockers(OrbitalFactionState faction, List<string> reasons)
        {
            if (State.IsFinished || State.Phase != "planning") reasons.Add("Запуск планируется только в активной фазе planning.");
            if (!DevelopmentComplete(faction)) reasons.Add("Разработка: " + OrbitalKeyedRoll.Number(faction.Moon.DevelopmentRp) + "/48 RP.");
            if (faction.Moon.ScienceComplete) reasons.Add("Лунная наука уже завершена.");
            if (!string.IsNullOrEmpty(faction.Moon.ActiveMissionId)) reasons.Add("Лунная миссия уже в перелёте.");
            if (!OrbitalRules.IsMoonWindow(State.Month)) reasons.Add("Текущий месяц не является лунным окном.");
            if (faction.Moon.LaunchVehicleInventory - PendingLaunchCount(faction.Id) < 1) reasons.Add("Нет свободного носителя.");
            if (!RangeSlotAvailable(faction.Id, true, false)) reasons.Add("Общий стартовый слот занят.");
            if (UsedTransitSlots(faction.Id, false) >= 2) reasons.Add("Cislunar transit-слоты заполнены.");
            if (State.Month != 22 && LaunchBlocked("leo")) reasons.Add("LEO закрыт для нового запуска.");
            if (State.Month != 22 && LaunchBlocked("cislunar")) reasons.Add("Cislunar закрыт для нового запуска.");
            double reserved = PendingCuCost(faction.Id);
            if (faction.TreasuryCu + 0.000001 < reserved + 12) reasons.Add("Нужно 12 CU сверх уже запланированных расходов.");
            if (PendingDirectiveCost(faction.Id) >= 3) reasons.Add("Не осталось директив.");
        }

        private void AddLayerForecast(OrbitalLaunchPreview preview, string layerId)
        {
            OrbitalLayerState layer = State.GetLayer(layerId);
            bool blocked = LaunchBlocked(layerId) && State.Month != 22;
            preview.LayerRisks.Add(new OrbitalLayerForecast
            {
                LayerId = layerId, Risk = layer.KesslerRisk, Access = layer.Access,
                Status = layer.Status, LaunchBlocked = blocked
            });
        }

        private void RecalculateServices()
        {
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                double communication = 0.35;
                double navigation = 0.20;
                double observation = 0.15;
                double uavIntelligence = 0;
                for (int j = 0; j < State.Assets.Count; j++)
                {
                    OrbitalAssetState asset = State.Assets[j];
                    if (asset.OwnerId != faction.Id) continue;
                    double output = EffectiveAssetOutput(asset);
                    switch (asset.ClassId)
                    {
                        case "communications":
                        case "communications_station": communication += output; break;
                        case "navigation": navigation += output; break;
                        case "earth_observation":
                        case "weather_economic":
                        case "ground_observatory": observation += output; break;
                    }
                }
                for (int j = 0; j < faction.UavBonuses.Count; j++)
                {
                    observation += faction.UavBonuses[j].ObservationBonus;
                    uavIntelligence += faction.UavBonuses[j].IntelligenceBonus;
                }
                faction.CommunicationQuality = OrbitalRules.Clamp(communication, 0, 1);
                faction.NavigationQuality = OrbitalRules.Clamp(navigation, 0, 1);
                faction.ObservationQuality = OrbitalRules.Clamp(observation, 0, 1);
                double baseIntelligence = OrbitalRules.Clamp(faction.Intelligence + uavIntelligence, 0, 1);
                double spaceIntelligence = OrbitalRules.Clamp(baseIntelligence * (0.75 + 0.25 * faction.ObservationQuality), 0.20, 0.85);
                faction.EffectiveIntelligence = OrbitalRules.Clamp(spaceIntelligence * (0.85 + 0.15 * faction.CommunicationQuality), 0.20, 0.85);
                double service = OrbitalRules.Clamp(Math.Min(faction.CommunicationQuality, faction.NavigationQuality) / 0.70, 0, 1);
                faction.EffectiveLogisticsCapacity = faction.BaseLogisticsCapacity * (0.80 + 0.20 * service);
            }
        }

        private double EffectiveAssetOutput(OrbitalAssetState asset)
        {
            if (asset.Status != "active" && asset.Status != "degraded") return 0;
            OrbitalLayerState layer = State.GetLayer(asset.LayerId);
            double access = layer == null ? 1 : Math.Max(0.15, layer.Access);
            return Math.Max(0, asset.ServiceOutput) * OrbitalRules.Clamp(asset.Readiness, 0, 1) *
                OrbitalRules.Clamp(asset.Integrity, 0, 1) * (0.5 + 0.5 * access);
        }

        private void UpdateLegacyScores()
        {
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                faction.LegacyScore = 100 * (0.30 * faction.Sovereignty + 0.20 * faction.Stability + 0.20 * faction.Legitimacy + 0.30 * faction.Prestige) - 0.15 * State.Tension;
            }
        }
    }
}
