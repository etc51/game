using System;
using System.Collections.Generic;

namespace SovereignVector.Orbital
{
    public sealed partial class OrbitalEngine
    {
        private OrbitalActionResult ResolveCommand(OrbitalCommand command)
        {
            double cost;
            string reason;
            if (!ValidateCommand(command, true, out cost, out reason))
                return new OrbitalActionResult { Accepted = false, CommandId = command.CommandId, ActionId = command.ActionId, Reason = reason, Revision = State.Revision };

            OrbitalFactionState faction = State.GetFaction(command.FactionId);
            faction.TreasuryCu -= cost;
            string detail = string.Empty;

            switch (command.ActionId)
            {
                case "pass":
                    detail = "Тик без обязательных назначений.";
                    break;
                case "develop_program":
                {
                    double gain = 12 * (State.Tension >= 80 ? 0.75 : 1.0);
                    faction.Moon.DevelopmentRp = Math.Min(faction.Moon.DevelopmentRequiredRp, faction.Moon.DevelopmentRp + gain);
                    faction.Moon.Phase = DevelopmentComplete(faction) ? "testing" : "development";
                    detail = "Разработка moon +" + OrbitalKeyedRoll.Number(gain) + " RP.";
                    break;
                }
                case "research_track":
                {
                    OrbitalResearchState track = faction.GetResearch(command.TargetId);
                    double gain = 12 * (State.Tension >= 80 ? 0.75 : 1.0);
                    if (track.Id == "science_instruments" && faction.Agency.ActiveMandate == "science" && faction.Agency.MandateTicksRemaining > 0) gain *= 1.10;
                    track.Rp += gain;
                    detail = track.Id + " +" + OrbitalKeyedRoll.Number(gain) + " RP.";
                    break;
                }
                case "independent_test":
                    faction.Moon.Tests++;
                    detail = "Независимое испытание " + faction.Moon.Tests + "/3.";
                    break;
                case "produce_launch_vehicle":
                    faction.Moon.VehicleBuildFraction += 0.5;
                    if (faction.Moon.VehicleBuildFraction + 0.000001 >= 1)
                    {
                        faction.Moon.VehicleBuildFraction = 0;
                        faction.Moon.LaunchVehicleInventory++;
                        faction.Moon.Phase = "vehicle_ready";
                    }
                    detail = "Носители: " + faction.Moon.LaunchVehicleInventory + ", прогресс " + OrbitalKeyedRoll.Number(faction.Moon.VehicleBuildFraction) + ".";
                    break;
                case "launch_mission":
                    ResolveMoonLaunch(faction);
                    _resolvedLaunchesThisMonth++;
                    detail = "Лунный запуск разрешён до визуализации; см. RNG journal.";
                    break;
                case "intelligence_analysis":
                    faction.Intelligence = Math.Min(0.85, faction.Intelligence + 0.15);
                    detail = "Базовая разведка повышена.";
                    break;
                case "diplomatic_channel":
                {
                    double relief = 12 * (0.5 + 0.5 * faction.Legitimacy);
                    State.Tension = OrbitalRules.ClampInt((int)Math.Round(State.Tension - relief), 0, 100);
                    detail = "Напряжение снижено на " + OrbitalKeyedRoll.Number(relief) + ".";
                    break;
                }
                case "emergency_funding":
                    faction.TreasuryCu += 12;
                    faction.Stability = OrbitalRules.Clamp(faction.Stability - 0.04, 0, 1);
                    faction.Legitimacy = OrbitalRules.Clamp(faction.Legitimacy - 0.02, 0, 1);
                    faction.EmergencyFundingActsUsed.Add(State.Act);
                    detail = "+12 CU; политическая цена применена.";
                    break;
                case "survey_layer":
                {
                    OrbitalLayerState layer = State.GetLayer(command.TargetId);
                    layer.SurveyBonusPending = 0.18;
                    detail = "Survey bonus +0,18 для " + layer.Id + ".";
                    break;
                }
                case "uav_reconnaissance":
                    detail = ResolveUav(faction, command.TargetId);
                    break;
                case "build_space_asset":
                {
                    string id = faction.Id.ToLowerInvariant() + "_built_" + (++State.NextAssetSequence);
                    State.Assets.Add(OrbitalRules.CreateBuiltAsset(id, faction.Id, command.TargetId, command.Option, State.Month + 1));
                    detail = id + " будет ready с месяца " + (State.Month + 1) + ".";
                    break;
                }
                case "launch_space_asset":
                {
                    OrbitalAssetState asset = State.GetAsset(command.TargetId);
                    faction.Moon.LaunchVehicleInventory--;
                    asset.Status = "active";
                    asset.SlotId = NextFreeSlot(faction.Id, asset.LayerId);
                    asset.CurrentTask = "passive_support";
                    AddDebris("leo", 0.5);
                    _resolvedLaunchesThisMonth++;
                    detail = asset.Id + " активен в " + asset.LayerId + "; слот " + asset.SlotId + ".";
                    break;
                }
                case "maintain_asset":
                {
                    OrbitalAssetState asset = State.GetAsset(command.TargetId);
                    asset.Readiness = OrbitalRules.Clamp(asset.Readiness + 0.15, 0, 1);
                    asset.Integrity = OrbitalRules.Clamp(asset.Integrity + 0.25, 0, 1);
                    if (asset.Status == "derelict" && asset.Integrity > 0) asset.Status = "degraded";
                    detail = asset.Id + " обслужен без требования стартового окна.";
                    break;
                }
                case "dispose_asset":
                {
                    OrbitalAssetState asset = State.GetAsset(command.TargetId);
                    asset.Status = "retired";
                    asset.SlotId = string.Empty;
                    asset.CurrentTask = string.Empty;
                    asset.TaskTicksRemaining = 0;
                    if (!string.IsNullOrEmpty(asset.LayerId)) AddDebris(asset.LayerId, -1);
                    detail = asset.Id + " утилизирован; слот освобождён.";
                    break;
                }
                case "debris_remediation":
                {
                    OrbitalLayerState layer = State.GetLayer(command.TargetId);
                    double amount = faction.Agency.ActiveMandate == "safety" && faction.Agency.MandateTicksRemaining > 0 ? -12 : -8;
                    AddDebris(layer.Id, amount);
                    SetCooldown(faction, "remediate:" + layer.Id, State.Month + 3);
                    detail = layer.Id + " debris " + OrbitalKeyedRoll.Number(amount) + "; предпостроенный servicer не требуется.";
                    break;
                }
                case "coordinate_catalog":
                    ApplyEarthCatalogGain(0.08, 0.15);
                    SetCooldown(faction, "coordinate", State.Month + 2);
                    detail = "Координация и слежение повышены без удаления мусора.";
                    break;
                case "open_catalog":
                    ApplyEarthCatalogGain(0.10, 0.10);
                    faction.Agency.OpenCatalogActsUsed.Add(State.Act);
                    detail = "Открытый каталог использован один раз в акте.";
                    break;
                case "set_agency_mandate":
                    faction.Agency.ActiveMandate = command.TargetId;
                    faction.Agency.MandateTicksRemaining = 4;
                    detail = "Мандат " + command.TargetId + " на четыре тика; замена без возврата CU.";
                    break;
                case "request_observatory_time":
                    detail = ResolveObservatory(faction, command.TargetId);
                    break;
                case "build_ground_observatory":
                {
                    string id = faction.Id.ToLowerInvariant() + "_ground_site_" + (++State.NextAssetSequence);
                    OrbitalAssetState site = new OrbitalAssetState
                    {
                        Id = id, OwnerId = faction.Id, ClassId = "ground_observatory", LayerId = "ground",
                        SlotId = NextFreeSlot(faction.Id, "ground"), Status = "active", Readiness = 1, Integrity = 1,
                        Autonomy = 0.2, ServiceOutput = 0.25, ProtectedScienceAsset = true,
                        TrackingCoverageGain = command.Option == "tracking" ? 0.15 : 0,
                        AsteroidProgressMultiplier = command.Option == "astronomy" ? 1.2 : 1
                    };
                    State.Assets.Add(site);
                    detail = id + ": наземная площадка " + command.Option + ".";
                    break;
                }
                case "plan_rover_task":
                {
                    OrbitalRoverState rover = faction.GetRover(command.TargetId);
                    rover.CurrentTask = command.Option;
                    rover.TaskTicksRemaining = 2;
                    rover.Status = "active";
                    detail = rover.Id + ": задача " + command.Option + " на два тика.";
                    break;
                }
                case "survey_asteroids":
                {
                    OrbitalAsteroidState asteroid = ResolveAsteroid(command.TargetId);
                    double gain = (40 + 20 * faction.ObservationQuality) * AsteroidSiteMultiplier(faction.Id);
                    asteroid.DetectionProgress = Math.Min(100, asteroid.DetectionProgress + gain);
                    if (asteroid.DetectionProgress >= 100) asteroid.Status = "tracking";
                    detail = "SV-26A detection " + OrbitalKeyedRoll.Number(asteroid.DetectionProgress) + "/100; прогресс не сгорает.";
                    break;
                }
                case "characterize_asteroid":
                {
                    OrbitalAsteroidState asteroid = ResolveAsteroid(command.TargetId);
                    asteroid.TrackingProgress = Math.Min(100, asteroid.TrackingProgress + 50 * AsteroidSiteMultiplier(faction.Id));
                    if (asteroid.TrackingProgress >= 100)
                    {
                        asteroid.Status = "decision";
                        asteroid.HazardRevealed = true;
                        faction.Science += asteroid.ScienceValue;
                    }
                    detail = "SV-26A tracking " + OrbitalKeyedRoll.Number(asteroid.TrackingProgress) + "/100.";
                    break;
                }
                case "decide_asteroid":
                {
                    OrbitalAsteroidState asteroid = ResolveAsteroid(command.TargetId);
                    asteroid.Status = "resolved";
                    asteroid.Resolution = command.Option == "decline" ? "safely_declined" : "international_coordination";
                    asteroid.ResolvedTick = State.Month;
                    if (command.Option == "coordinate")
                    {
                        faction.Science += 3;
                        faction.Legitimacy = OrbitalRules.Clamp(faction.Legitimacy + 0.02, 0, 1);
                    }
                    detail = command.Option == "decline"
                        ? "SV-26A: безопасный отказ; нет штрафа, столкновения или скрытого поражения."
                        : "SV-26A: координируемое разрешение; нет столкновения или ресурсной добычи в slice.";
                    break;
                }
                case "counterspace_posture":
                {
                    OrbitalAssetState capability = FindCapability(faction.Id);
                    capability.Readiness = OrbitalRules.Clamp(capability.Readiness - 0.03, 0, 1);
                    State.Tension = OrbitalRules.ClampInt(State.Tension + 4, 0, 100);
                    detail = "Абстрактный сигнал без конкретной цели и без мусора.";
                    break;
                }
                case "destructive_counterspace":
                    detail = ResolveCounterspace(faction, command.TargetId);
                    break;
            }

            AddLog("action", faction.Id, command.ActionId + ": " + detail + " Списано " + OrbitalKeyedRoll.Number(cost) + " CU.");
            return new OrbitalActionResult { Accepted = true, CommandId = command.CommandId, ActionId = command.ActionId, Reason = detail, CuCharged = cost, Revision = State.Revision };
        }

        private void ResolveMoonLaunch(OrbitalFactionState faction)
        {
            OrbitalMoonProgramState moon = faction.Moon;
            moon.LaunchVehicleInventory--;
            moon.Attempts++;
            moon.LaunchTick = State.Month;
            moon.FailedPhase = string.Empty;
            string missionId = faction.Id.ToLowerInvariant() + ":moon:" + moon.Attempts;
            double probability = OrbitalRules.LaunchProbability(faction);
            double roll = Roll(faction.Id, missionId, "moon_launch", 0, probability, Named("probability", probability));
            if (roll >= probability)
            {
                moon.Phase = "vehicle_ready";
                moon.FailedPhase = "launch";
                moon.Heritage = Math.Min(3, moon.Heritage + 1);
                AddDebris("leo", 4);
                AddLog("moon", faction.Id, "Отказ запуска; носитель потерян, наследие +1, LEO debris +4.");
                return;
            }

            moon.Phase = "transit";
            moon.ActiveMissionId = missionId;
            moon.ArrivalTick = State.Month + 2;
            State.GetLayer("cislunar").TransitReservationIds.Add(missionId);
            AddDebris("leo", 0.5);
            AddLog("moon", faction.Id, missionId + " запущен; arrival tick " + moon.ArrivalTick + ".");
        }

        private string ResolveUav(OrbitalFactionState faction, string theater)
        {
            OrbitalAssetState wing = null;
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.OwnerId == faction.Id && asset.ClassId == "uav_wing" && string.IsNullOrEmpty(asset.CurrentTask) &&
                    (asset.Status == "active" || asset.Status == "degraded")) { wing = asset; break; }
            }
            double communicationMultiplier = faction.CommunicationQuality < 0.25 ? 0.5 : 1;
            double navigationMultiplier = 1 - 0.30 * (1 - OrbitalRules.Clamp(faction.NavigationQuality, 0, 1));
            double totalMultiplier = communicationMultiplier * navigationMultiplier;
            faction.UavBonuses.Add(new OrbitalUavBonusState
            {
                Theater = theater, ObservationBonus = 0.15 * totalMultiplier,
                IntelligenceBonus = 0.12 * totalMultiplier, TicksRemaining = 2
            });
            wing.CurrentTask = "uav_reconnaissance";
            wing.TaskTicksRemaining = 2;
            return theater + ": БПЛА без орбитального слота и оружейной нагрузки; множитель " + OrbitalKeyedRoll.Number(totalMultiplier) + ".";
        }

        private string ResolveObservatory(OrbitalFactionState faction, string assetId)
        {
            OrbitalAssetState asset = State.GetAsset(assetId);
            bool neutral = assetId == "hubble" || assetId == "jwst";
            asset.CooldownUntilTick = State.Month + 6;
            faction.ObservatoryUses.Add(new OrbitalObservatoryUseState { AssetId = assetId, Act = State.Act });
            double weather = 1;
            if (!neutral)
                weather = 0.75 + 0.25 * Roll(faction.Id, assetId, "ground_weather", 0, 1, Named("network_floor", 0.75));
            double rp = 6 * (faction.Agency.ActiveMandate == "science" && faction.Agency.MandateTicksRemaining > 0 ? 1.10 : 1.0);
            OrbitalDataPacket packet = CreatePacket(faction.Id, assetId, 4 * weather, rp * weather);
            State.PendingDownlinks.Add(packet);
            return assetId + ": научный пакет помещён в буфер; связь не может уничтожить награду.";
        }

        private string ResolveCounterspace(OrbitalFactionState faction, string layerId)
        {
            string opponentId = OtherFactionId(faction.Id);
            List<OrbitalAssetState> eligible = new List<OrbitalAssetState>();
            double resilience = 0;
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.OwnerId == opponentId && asset.LayerId == layerId && asset.IsMilitarySupport && !asset.ProtectedScienceAsset &&
                    asset.Status != "retired" && asset.Status != "derelict" && asset.Integrity > 0)
                {
                    eligible.Add(asset);
                    resilience += asset.Integrity;
                }
            }
            eligible.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            resilience /= Math.Max(1, eligible.Count);
            OrbitalAssetState capability = FindCapability(faction.Id);
            double probability = OrbitalRules.Clamp(0.45 + 0.25 * capability.Readiness + 0.15 * faction.EffectiveIntelligence - 0.10 * resilience, 0.15, 0.80);
            double roll = Roll(faction.Id, layerId, "abstract_counterspace", 0, probability,
                Named("readiness", capability.Readiness), Named("effective_intelligence", faction.EffectiveIntelligence), Named("opposing_resilience", resilience));
            bool success = roll < probability;
            double debris = 2;
            if (success)
            {
                double choice = Roll(faction.Id, layerId, "abstract_support_selection", 0, 1);
                int index = Math.Min(eligible.Count - 1, (int)Math.Floor(choice * eligible.Count));
                OrbitalAssetState target = eligible[index];
                target.Integrity = OrbitalRules.Clamp(target.Integrity - 0.60, 0, 1);
                target.Readiness = OrbitalRules.Clamp(target.Readiness - 0.25, 0, 1);
                if (target.Integrity <= 0) MarkDerelict(target);
                else target.Status = "degraded";
                debris = 16;
            }
            AddDebris(layerId, debris);
            capability.Readiness = OrbitalRules.Clamp(capability.Readiness - 0.15, 0, 1);
            State.Tension = OrbitalRules.ClampInt(State.Tension + 18, 0, 100);
            faction.Legitimacy = OrbitalRules.Clamp(faction.Legitimacy - 0.08, 0, 1);
            SetCooldown(faction, "counterspace", State.Month + 4);
            return "Абстрактное решение по слою " + layerId + ": " + (success ? "успех" : "неудача") +
                ", debris +" + OrbitalKeyedRoll.Number(debris) + ", tension +18; без баллистики, наведения и выбора платформы.";
        }

        private OrbitalAssetState FindCapability(string factionId)
        {
            for (int i = 0; i < State.Assets.Count; i++)
                if (State.Assets[i].OwnerId == factionId && State.Assets[i].ClassId == "counterspace_capability") return State.Assets[i];
            return null;
        }

        private string NextFreeSlot(string factionId, string layerId)
        {
            for (int slot = 0; slot < 1000; slot++)
            {
                string candidate = factionId.ToLowerInvariant() + ":" + layerId + ":" + slot;
                bool used = false;
                for (int i = 0; i < State.Assets.Count; i++)
                    if (State.Assets[i].SlotId == candidate && State.Assets[i].Status != "retired") { used = true; break; }
                if (!used) return candidate;
            }
            throw new InvalidOperationException("Не найден свободный условный слот.");
        }

        private void ApplyEarthCatalogGain(double tracking, double coordination)
        {
            for (int i = 0; i < State.Layers.Count; i++)
            {
                OrbitalLayerState layer = State.Layers[i];
                if (!layer.DebrisModel) continue;
                layer.Tracking = OrbitalRules.Clamp(layer.Tracking + tracking, 0.15, 0.95);
                layer.Coordination = OrbitalRules.Clamp(layer.Coordination + coordination, 0, 1);
            }
        }

        private void AddDebris(string layerId, double delta)
        {
            OrbitalLayerState layer = State.GetLayer(layerId);
            if (layer == null || !layer.DebrisModel) return;
            layer.DebrisLoad = OrbitalRules.Clamp(layer.DebrisLoad + delta, 0, 100);
        }

        private void MarkDerelict(OrbitalAssetState asset)
        {
            asset.Status = "derelict";
            asset.CurrentTask = string.Empty;
            asset.TaskTicksRemaining = 0;
            AddDebris(asset.LayerId, 3);
        }

        private void SetCooldown(OrbitalFactionState faction, string key, int readyTick)
        {
            for (int i = 0; i < faction.Cooldowns.Count; i++)
            {
                if (faction.Cooldowns[i].Key != key) continue;
                faction.Cooldowns[i].ReadyTick = readyTick;
                return;
            }
            faction.Cooldowns.Add(new OrbitalCooldownState { Key = key, ReadyTick = readyTick });
        }

        private double AsteroidSiteMultiplier(string factionId)
        {
            double multiplier = 1;
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.OwnerId == factionId && asset.ClassId == "ground_observatory" && asset.Status == "active")
                    multiplier = Math.Max(multiplier, asset.AsteroidProgressMultiplier);
            }
            return multiplier;
        }

        private OrbitalDataPacket CreatePacket(string ownerId, string sourceId, double science, double rp)
        {
            return new OrbitalDataPacket
            {
                Id = "packet_" + (++State.NextPacketSequence), OwnerId = ownerId, SourceId = sourceId,
                Science = Math.Max(0, science), ResearchRp = Math.Max(0, rp), CreatedTick = State.Month
            };
        }

        private double Roll(string factionId, string entityId, string kind, int index, double threshold, params OrbitalNamedValue[] inputs)
        {
            double value = OrbitalKeyedRoll.Roll(State.RulesetVersion, State.Seed, State.Month, State.Phase,
                factionId ?? string.Empty, entityId ?? string.Empty, kind, index);
            OrbitalRngRecord record = new OrbitalRngRecord
            {
                Key = OrbitalKeyedRoll.JournalKey(State.Month, State.Phase, factionId, entityId, kind, index),
                Month = State.Month, Phase = State.Phase, FactionId = factionId ?? string.Empty,
                EntityId = entityId ?? string.Empty, RollKind = kind, RollIndex = index,
                Value = value, Threshold = threshold, Succeeded = value < threshold
            };
            if (inputs != null) record.FormulaInputs.AddRange(inputs);
            State.RngJournal.Add(record);
            return value;
        }

        private static OrbitalNamedValue Named(string key, double value)
        {
            return new OrbitalNamedValue { Key = key, Value = OrbitalKeyedRoll.Number(value) };
        }
    }
}
