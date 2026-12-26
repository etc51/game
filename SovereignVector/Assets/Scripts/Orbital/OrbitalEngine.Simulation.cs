using System;
using System.Collections.Generic;

namespace SovereignVector.Orbital
{
    public sealed partial class OrbitalEngine
    {
        private int _resolvedLaunchesThisMonth;

        public OrbitalMonthReport AdvanceMonth()
        {
            if (State == null) throw new InvalidOperationException("Сначала вызовите StartNew или Load.");
            if (State.IsFinished || State.Phase != "planning") throw new InvalidOperationException("AdvanceMonth доступен только в активной фазе planning.");

            OrbitalMonthReport report = new OrbitalMonthReport { Month = State.Month };
            _resolvedLaunchesThisMonth = 0;
            State.Phase = "locked";
            State.LockedCommands = new List<OrbitalCommand>(State.PendingCommands);
            State.PendingCommands.Clear();
            State.LockedCommands.Sort(CompareCommands);
            State.Phase = "resolution";

            ApplyEconomy();
            for (int i = 0; i < State.LockedCommands.Count; i++)
            {
                OrbitalActionResult result = ResolveCommand(State.LockedCommands[i]);
                State.CommandHistory.Add(result);
                report.ActionResults.Add(result);
            }

            ProcessMoonMissions();
            ProcessRovers();
            ProcessDownlinks();
            ProcessAssetsAndMandates();
            UpdateLayerRiskValues();
            UpdateTracking();
            ResolveSingleDebrisIncident(report);
            ApplyNaturalDebrisDecay();
            UpdateLayerRiskValues();
            UpdateClosures(report);
            ClampState();
            RebuildOccupants();
            RecalculateServices();
            ExpireUavBonuses();
            UpdateLegacyScores();
            AddOptionalBadges(report);
            EvaluateEnd(report);

            State.Reports.Add(report);
            State.LockedCommands.Clear();
            if (!State.IsFinished)
            {
                State.Month++;
                State.Act = ((State.Month - 1) / 6) + 1;
                State.Phase = "planning";
            }
            else
            {
                State.Phase = "completed";
            }
            State.Revision++;
            UpdateDirectiveCounts();
            report.IsFinished = State.IsFinished;
            report.IsVictory = State.IsVictory;
            report.EndingReason = State.EndingReason;
            return report;
        }

        private static int CompareCommands(OrbitalCommand a, OrbitalCommand b)
        {
            int result = a.Month.CompareTo(b.Month);
            if (result != 0) return result;
            result = string.CompareOrdinal(a.FactionId, b.FactionId);
            return result != 0 ? result : string.CompareOrdinal(a.CommandId, b.CommandId);
        }

        private void ApplyEconomy()
        {
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                double minimumService = Math.Min(faction.CommunicationQuality, Math.Min(faction.NavigationQuality, faction.ObservationQuality));
                double income = 10 - Math.Min(1.5, 6 * Math.Max(0, 0.75 - minimumService));
                faction.TreasuryCu += income - 7;
                if (faction.TreasuryCu < 0)
                {
                    faction.NegativeTreasuryStreak++;
                    faction.Stability = OrbitalRules.Clamp(faction.Stability - 0.03, 0, 1);
                }
                else faction.NegativeTreasuryStreak = 0;
                faction.Intelligence = Math.Max(0.20, faction.Intelligence - 0.03);
            }
        }

        private void ProcessMoonMissions()
        {
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                OrbitalMoonProgramState moon = faction.Moon;
                if (string.IsNullOrEmpty(moon.ActiveMissionId)) continue;
                string missionId = moon.ActiveMissionId;

                if (State.Month == moon.ArrivalTick - 1)
                {
                    double probability = OrbitalRules.TransitProbability(faction);
                    double roll = Roll(faction.Id, missionId, "moon_transit", 0, probability, Named("probability", probability));
                    if (roll >= probability)
                    {
                        FailMoonMission(faction, "transit", 0.25);
                        continue;
                    }
                }

                if (State.Month != moon.ArrivalTick) continue;
                double arrivalProbability = OrbitalRules.ArrivalProbability(faction);
                double arrivalRoll = Roll(faction.Id, missionId, "moon_arrival", 0, arrivalProbability, Named("probability", arrivalProbability));
                if (arrivalRoll >= arrivalProbability)
                {
                    FailMoonMission(faction, "arrival", 0.40);
                    continue;
                }

                double science = 25 * (1 + 0.10 * OrbitalRules.ResearchLevel(faction, "science_instruments"));
                moon.ScienceAwarded += science;
                moon.ScienceComplete = true;
                moon.Phase = "science_complete";
                faction.Science += science;
                double prestigeMultiplier = State.Tension < 60 ? 1.0 : (State.Tension < 80 ? 0.6 : 0.25);
                faction.Prestige = OrbitalRules.Clamp(faction.Prestige + Math.Min(0.25, science / 100) * prestigeMultiplier, 0, 1);
                if (State.Tension < 80) faction.Legitimacy = OrbitalRules.Clamp(faction.Legitimacy + 0.03, 0, 1);
                ReleaseTransit(moon);
                DeployRover(faction);
                AddLog("moon", faction.Id, missionId + ": science_complete; ровер развёрнут до итогового подсчёта.");
            }
        }

        private void FailMoonMission(OrbitalFactionState faction, string phase, double scienceFraction)
        {
            OrbitalMoonProgramState moon = faction.Moon;
            string missionId = moon.ActiveMissionId;
            moon.Heritage = Math.Min(3, moon.Heritage + 1);
            moon.FailedPhase = phase;
            double science = 25 * (1 + 0.10 * OrbitalRules.ResearchLevel(faction, "science_instruments")) * scienceFraction;
            moon.ScienceAwarded += science;
            faction.Science += science;
            moon.Phase = "vehicle_ready";
            ReleaseTransit(moon);
            AddLog("moon", faction.Id, missionId + ": отказ фазы " + phase + "; наследие +1, наука " + OrbitalKeyedRoll.Number(science) + ". Повтор требует нового носителя.");
        }

        private void ReleaseTransit(OrbitalMoonProgramState moon)
        {
            if (!string.IsNullOrEmpty(moon.ActiveMissionId)) State.GetLayer("cislunar").TransitReservationIds.Remove(moon.ActiveMissionId);
            moon.ActiveMissionId = string.Empty;
            moon.LaunchTick = 0;
            moon.ArrivalTick = 0;
        }

        private void DeployRover(OrbitalFactionState faction)
        {
            OrbitalRoverState rover = faction.GetRover(null);
            rover.Status = "active";
            rover.Energy = 1;
            rover.InstrumentIntegrity = 1;
            rover.AutonomyLevel = OrbitalRules.ResearchLevel(faction, "autonomy");
            rover.TestsInherited = faction.Moon.Tests;
            rover.CurrentTask = string.Empty;
            rover.TaskTicksRemaining = 0;
        }

        private void ProcessRovers()
        {
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                for (int j = 0; j < faction.Rovers.Count; j++)
                {
                    OrbitalRoverState rover = faction.Rovers[j];
                    if (rover.Status == "not_deployed") continue;
                    if (rover.Status == "safe_recharge")
                    {
                        rover.Energy = OrbitalRules.Clamp(rover.Energy + 0.12, 0, 1);
                        if (rover.Energy >= 0.35) rover.Status = "active";
                        continue;
                    }
                    if (string.IsNullOrEmpty(rover.CurrentTask))
                    {
                        rover.Energy = OrbitalRules.Clamp(rover.Energy + 0.12, 0, 1);
                        rover.Status = "active";
                        continue;
                    }
                    if (rover.Energy < 0.20)
                    {
                        rover.Status = "safe_recharge";
                        rover.Energy = OrbitalRules.Clamp(rover.Energy + 0.12, 0, 1);
                        continue;
                    }

                    rover.Energy = OrbitalRules.Clamp(rover.Energy - 0.08, 0, 1);
                    rover.TaskTicksRemaining--;
                    if (rover.TaskTicksRemaining <= 0) CompleteRoverTask(faction, rover);
                    if (rover.Energy < 0.20) rover.Status = "safe_recharge";
                }
            }
        }

        private void CompleteRoverTask(OrbitalFactionState faction, OrbitalRoverState rover)
        {
            string task = rover.CurrentTask;
            double environment = task == "polar_environment" ? 1.2 : (task == "engineering_regolith" ? 0.8 : 1.0);
            double taskMultiplier = task == "polar_environment" ? 1.25 : (task == "engineering_regolith" ? 0.75 : 1.0);
            double probability = OrbitalRules.Clamp(0.80 + 0.03 * rover.AutonomyLevel + 0.04 * rover.TestsInherited - 0.10 * environment, 0.50, 0.97);
            double roll = Roll(faction.Id, rover.Id, "rover_" + task, rover.CompletedTaskIds.Count, probability,
                Named("autonomy", rover.AutonomyLevel), Named("tests", rover.TestsInherited), Named("environment", environment));
            bool success = roll < probability;
            double fraction = success ? 1 : 0.40;
            double science = 8 * taskMultiplier * (1 + 0.10 * OrbitalRules.ResearchLevel(faction, "science_instruments")) * fraction;
            OrbitalDataPacket packet = CreatePacket(faction.Id, rover.Id, science, 0);
            rover.DataBuffer.Add(packet);
            rover.CompletedTaskIds.Add(task + ":" + State.Month + ":" + rover.CompletedTaskIds.Count);
            if (!success) rover.ProfileHeritage++;
            if (task == "engineering_regolith") faction.PlanetaryHeritage++;
            rover.CurrentTask = string.Empty;
            rover.TaskTicksRemaining = 0;
            AddLog("rover", faction.Id, task + ": " + (success ? "полный" : "частичный") + " результат в локальном буфере.");
        }

        private void ProcessDownlinks()
        {
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                if (faction.CommunicationQuality < 0.25) continue;
                OrbitalDataPacket selected = null;
                for (int j = 0; j < State.PendingDownlinks.Count; j++)
                {
                    OrbitalDataPacket packet = State.PendingDownlinks[j];
                    if (packet.OwnerId != faction.Id || packet.Awarded) continue;
                    if (selected == null || packet.CreatedTick < selected.CreatedTick ||
                        (packet.CreatedTick == selected.CreatedTick && string.CompareOrdinal(packet.Id, selected.Id) < 0)) selected = packet;
                }
                if (selected != null)
                {
                    State.PendingDownlinks.Remove(selected);
                    AwardPacket(faction, selected);
                    continue;
                }
                for (int j = 0; j < faction.Rovers.Count && selected == null; j++)
                {
                    OrbitalRoverState rover = faction.Rovers[j];
                    for (int k = 0; k < rover.DataBuffer.Count; k++)
                        if (!rover.DataBuffer[k].Awarded) { selected = rover.DataBuffer[k]; break; }
                    if (selected != null)
                    {
                        rover.DataBuffer.Remove(selected);
                        AwardPacket(faction, selected);
                    }
                }
            }
        }

        private void AwardPacket(OrbitalFactionState faction, OrbitalDataPacket packet)
        {
            if (packet.Awarded) return;
            packet.Awarded = true;
            packet.AwardedTick = State.Month;
            faction.Science += packet.Science;
            OrbitalResearchState instruments = faction.GetResearch("science_instruments");
            instruments.Rp += packet.ResearchRp;
            State.DeliveredPackets.Add(packet);
            AddLog("downlink", faction.Id, packet.Id + ": наука +" + OrbitalKeyedRoll.Number(packet.Science) + ", RP приборов +" + OrbitalKeyedRoll.Number(packet.ResearchRp) + ".");
        }

        private void ProcessAssetsAndMandates()
        {
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.TaskTicksRemaining > 0)
                {
                    asset.TaskTicksRemaining--;
                    if (asset.TaskTicksRemaining == 0)
                    {
                        if (asset.ClassId == "uav_wing") asset.CurrentTask = string.Empty;
                        if (asset.Status == "degraded" && asset.ProtectedScienceAsset) asset.Status = "active";
                    }
                }
                if ((asset.Status == "active" || asset.Status == "degraded") && string.IsNullOrEmpty(asset.CurrentTask) && asset.Readiness < 0.90)
                    asset.Readiness = Math.Min(0.90, asset.Readiness + 0.02);
            }
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalAgencyState agency = State.Factions[i].Agency;
                if (agency.MandateTicksRemaining > 0) agency.MandateTicksRemaining--;
                if (agency.MandateTicksRemaining == 0) agency.ActiveMandate = string.Empty;
            }
        }

        private void UpdateTracking()
        {
            for (int i = 0; i < State.Layers.Count; i++)
            {
                OrbitalLayerState layer = State.Layers[i];
                if (!layer.DebrisModel) continue;
                double groundSensor = 0;
                double sensors = 0;
                for (int j = 0; j < State.Assets.Count; j++)
                {
                    OrbitalAssetState asset = State.Assets[j];
                    if (asset.OwnerId == "international" || (asset.Status != "active" && asset.Status != "degraded")) continue;
                    if (asset.LayerId == "ground" && (asset.ClassId == "tracking_station" || asset.ClassId == "ground_observatory"))
                        groundSensor += asset.ServiceOutput * asset.Readiness * asset.Integrity + asset.TrackingCoverageGain;
                    if (asset.LayerId == layer.Id && asset.ClassId == "tracking")
                        sensors += asset.ServiceOutput * asset.Readiness * asset.Integrity;
                }
                double coverage = OrbitalRules.Clamp((groundSensor + sensors) / 1.0, 0, 1);
                layer.Tracking = OrbitalRules.Clamp(0.65 * layer.Tracking + 0.35 * coverage + layer.SurveyBonusPending - 0.02 - 0.10 * layer.KesslerRisk, 0.15, 0.95);
                layer.SurveyBonusPending = 0;
            }
        }

        private void ResolveSingleDebrisIncident(OrbitalMonthReport report)
        {
            List<OrbitalLayerState> candidates = new List<OrbitalLayerState>();
            for (int i = 0; i < State.Layers.Count; i++)
                if (State.Layers[i].DebrisModel && HasIncidentAssets(State.Layers[i].Id)) candidates.Add(State.Layers[i]);
            candidates.Sort(delegate(OrbitalLayerState a, OrbitalLayerState b)
            {
                int risk = b.KesslerRisk.CompareTo(a.KesslerRisk);
                return risk != 0 ? risk : string.CompareOrdinal(a.Id, b.Id);
            });

            for (int i = 0; i < candidates.Count; i++)
            {
                OrbitalLayerState layer = candidates[i];
                double cascade = OrbitalRules.Clamp((layer.KesslerRisk - 0.75) / 0.20, 0, 1);
                double probability = OrbitalRules.Clamp(0.02 * layer.KesslerRisk * layer.KesslerRisk + 0.03 * cascade, 0, 0.05);
                double eventRoll = Roll(string.Empty, layer.Id, "debris_event", 0, probability,
                    Named("risk", layer.KesslerRisk), Named("cascade_pressure", cascade));
                if (eventRoll >= probability) continue;

                List<OrbitalAssetState> assets = new List<OrbitalAssetState>();
                for (int j = 0; j < State.Assets.Count; j++)
                {
                    OrbitalAssetState asset = State.Assets[j];
                    if (asset.LayerId == layer.Id && asset.OwnerId != "international" && !asset.ProtectedScienceAsset &&
                        (asset.Status == "active" || asset.Status == "degraded") && asset.Integrity > 0) assets.Add(asset);
                }
                assets.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
                double targetRoll = Roll(string.Empty, layer.Id, "debris_target", 0, 1);
                OrbitalAssetState target = assets[Math.Min(assets.Count - 1, (int)Math.Floor(targetRoll * assets.Count))];
                double integrityLoss = 0.08 + 0.12 * Roll(string.Empty, target.Id, "debris_integrity", 0, 1);
                double debrisGain = 3 + 3 * Roll(string.Empty, layer.Id, "debris_amount", 0, 1);
                target.Integrity = OrbitalRules.Clamp(target.Integrity - integrityLoss, 0, 1);
                target.Status = target.Integrity <= 0 ? "derelict" : "degraded";
                if (target.Integrity <= 0) AddDebris(layer.Id, 3);
                AddDebris(layer.Id, debrisGain);
                if (layer.Id == "leo")
                {
                    OrbitalAssetState hubble = State.GetAsset("hubble");
                    hubble.Status = "degraded";
                    hubble.TaskTicksRemaining = 1;
                }
                report.DebrisEventCount = 1;
                AddLog("debris", target.OwnerId, "Единственное minor-событие тика: " + target.Id + " integrity −" + OrbitalKeyedRoll.Number(integrityLoss) + ", слой +" + OrbitalKeyedRoll.Number(debrisGain) + ".");
                break;
            }
        }

        private bool HasIncidentAssets(string layerId)
        {
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.LayerId == layerId && asset.OwnerId != "international" && !asset.ProtectedScienceAsset &&
                    (asset.Status == "active" || asset.Status == "degraded") && asset.Integrity > 0) return true;
            }
            return false;
        }

        private void ApplyNaturalDebrisDecay()
        {
            for (int i = 0; i < State.Layers.Count; i++)
                if (State.Layers[i].DebrisModel) AddDebris(State.Layers[i].Id, -State.Layers[i].NaturalDebrisDecay);
        }

        private void UpdateLayerRiskValues()
        {
            for (int i = 0; i < State.Layers.Count; i++)
            {
                OrbitalLayerState layer = State.Layers[i];
                layer.DebrisLoad = OrbitalRules.Clamp(layer.DebrisLoad, 0, 100);
                layer.Congestion = OrbitalRules.Clamp(layer.Congestion, 0, 100);
                layer.Tracking = OrbitalRules.Clamp(layer.Tracking, 0.15, 0.95);
                layer.Coordination = OrbitalRules.Clamp(layer.Coordination, 0, 1);
                layer.KesslerRisk = OrbitalRules.Risk(layer);
                layer.Access = layer.DebrisModel ? OrbitalRules.Access(layer.KesslerRisk) : 1;
                bool closed = layer.IsClosed && layer.EmergencyCorridorUntilTick < State.Month;
                layer.Status = OrbitalRules.RiskStatus(layer.KesslerRisk, closed);
            }
        }

        private void UpdateClosures(OrbitalMonthReport report)
        {
            for (int i = 0; i < State.Layers.Count; i++)
            {
                OrbitalLayerState layer = State.Layers[i];
                if (!layer.DebrisModel) continue;
                bool corridorActive = layer.EmergencyCorridorUntilTick >= State.Month && layer.EmergencyCorridorUntilTick > 0;
                if (layer.IsClosed)
                {
                    if (layer.KesslerRisk < 0.70 && State.Month > layer.ClosureStartedTick)
                    {
                        layer.IsClosed = false;
                        layer.ClosureTicksRemaining = 0;
                        report.Warnings.Add(layer.Id + ": коридор вновь открыт при risk < 0,70.");
                    }
                    else if (State.Month >= layer.ClosureMaximumEndTick)
                    {
                        layer.IsClosed = false;
                        layer.ClosureTicksRemaining = 0;
                        layer.EmergencyCorridorUntilTick = State.Month + 1;
                        layer.InternationalCorridorUsed = true;
                        report.Warnings.Add(layer.Id + ": после не более двух тиков открыт один международный стартовый коридор; мусор не удалён.");
                    }
                    else layer.ClosureTicksRemaining = Math.Max(0, layer.ClosureTicksRemaining - 1);
                }
                else if (!corridorActive && layer.KesslerRisk >= 0.85)
                {
                    layer.IsClosed = true;
                    layer.ClosureStartedTick = State.Month;
                    layer.ClosureMaximumEndTick = State.Month + 2;
                    layer.ClosureTicksRemaining = 2;
                    report.Warnings.Add(layer.Id + ": новые запуски закрыты; наземная наука, обслуживание и телеметрия сохранены.");
                }
                layer.Status = OrbitalRules.RiskStatus(layer.KesslerRisk, layer.IsClosed);
            }
        }

        private void ClampState()
        {
            State.Tension = OrbitalRules.ClampInt(State.Tension, 0, 100);
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                faction.Stability = OrbitalRules.Clamp(faction.Stability, 0, 1);
                faction.Legitimacy = OrbitalRules.Clamp(faction.Legitimacy, 0, 1);
                faction.Sovereignty = OrbitalRules.Clamp(faction.Sovereignty, 0, 1);
                faction.Intelligence = OrbitalRules.Clamp(faction.Intelligence, 0.20, 0.85);
                faction.Prestige = OrbitalRules.Clamp(faction.Prestige, 0, 1);
                faction.Moon.Tests = OrbitalRules.ClampInt(faction.Moon.Tests, 0, 3);
                faction.Moon.Heritage = OrbitalRules.ClampInt(faction.Moon.Heritage, 0, 3);
                faction.Moon.LaunchVehicleInventory = OrbitalRules.ClampInt(faction.Moon.LaunchVehicleInventory, 0, 2);
                faction.Moon.VehicleBuildFraction = OrbitalRules.Clamp(faction.Moon.VehicleBuildFraction, 0, 0.5);
            }
        }

        private void ExpireUavBonuses()
        {
            for (int i = 0; i < State.Factions.Count; i++)
            {
                List<OrbitalUavBonusState> bonuses = State.Factions[i].UavBonuses;
                for (int j = bonuses.Count - 1; j >= 0; j--)
                {
                    bonuses[j].TicksRemaining--;
                    if (bonuses[j].TicksRemaining <= 0) bonuses.RemoveAt(j);
                }
            }
        }

        private void EvaluateEnd(OrbitalMonthReport report)
        {
            State.CriticalEscalationStreak = State.Tension >= 95 ? State.CriticalEscalationStreak + 1 : 0;
            OrbitalFactionState player = State.GetFaction(State.PlayerIso3);
            string immediate = string.Empty;
            if (player.Sovereignty <= 0.05) immediate = "Суверенитет достиг нижнего порога.";
            else if (player.Stability <= 0.05) immediate = "Стабильность достигла нижнего порога.";
            else if (player.Legitimacy <= 0.05) immediate = "Легитимность достигла нижнего порога.";
            else if (State.CriticalEscalationStreak >= 2) immediate = "Напряжение 95+ сохранялось два тика.";
            else if (player.NegativeTreasuryStreak >= 3) immediate = "Отрицательная казна сохранялась три тика.";

            if (!string.IsNullOrEmpty(immediate))
            {
                State.IsFinished = true;
                State.IsVictory = false;
                State.EndingReason = immediate;
            }
            else if (State.Month == 24)
            {
                bool victory = player.Moon.ScienceComplete && player.Sovereignty >= 0.35 && player.Stability >= 0.30 &&
                    State.Tension < 80 && player.LegacyScore >= 50;
                State.IsFinished = true;
                State.IsVictory = victory;
                State.EndingReason = victory
                    ? "Базовая лунная наука и государственные пороги выполнены; орбитальные badges не были дополнительными условиями."
                    : "После arrival месяца 24 не выполнены базовые условия: лунная наука, суверенитет, стабильность, напряжение <80 и legacy >=50.";
            }
            if (State.IsFinished) AddLog("ending", player.Id, (State.IsVictory ? "Победа. " : "Поражение. ") + State.EndingReason);
        }

        private void AddOptionalBadges(OrbitalMonthReport report)
        {
            if (State.GetLayer("leo").DebrisLoad <= 24) report.OptionalBadges.Add("orbital_stewardship");
            for (int i = 0; i < State.DeliveredPackets.Count; i++)
                if (State.DeliveredPackets[i].SourceId.EndsWith("_lunar_rover", StringComparison.Ordinal)) { report.OptionalBadges.Add("rover_science"); break; }
            if (State.GetAsteroid(OrbitalRules.AsteroidId).Status == "resolved") report.OptionalBadges.Add("asteroid_catalog");
        }

        private void RebuildOccupants()
        {
            for (int i = 0; i < State.Layers.Count; i++) State.Layers[i].OccupantAssetIds.Clear();
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (string.IsNullOrEmpty(asset.LayerId) || string.IsNullOrEmpty(asset.SlotId) || asset.Status == "retired") continue;
                OrbitalLayerState layer = State.GetLayer(asset.LayerId);
                if (layer != null) layer.OccupantAssetIds.Add(asset.Id);
            }
        }

        private void UpdateDirectiveCounts()
        {
            if (State == null) return;
            for (int i = 0; i < State.Factions.Count; i++)
            {
                OrbitalFactionState faction = State.Factions[i];
                faction.DirectivesRemaining = State.IsFinished ? 0 : Math.Max(0, 3 - PendingDirectiveCost(faction.Id));
            }
        }

        private void AddLog(string category, string factionId, string text)
        {
            State.Log.Add(new OrbitalLogEntry { Month = State.Month, Category = category, FactionId = factionId ?? string.Empty, Text = text ?? string.Empty });
        }
    }
}
