using System;
using System.Collections.Generic;

namespace SovereignVector.Orbital
{
    public sealed partial class OrbitalEngine
    {
        private bool ValidateCommand(OrbitalCommand command, bool resolution, out double cost, out string reason)
        {
            cost = 0;
            reason = string.Empty;
            OrbitalActionDefinition definition = OrbitalRules.GetDefinition(command.ActionId);
            OrbitalFactionState faction = State.GetFaction(command.FactionId);
            if (definition == null) return Invalid(out reason, "Неизвестное действие: " + command.ActionId + ".");
            if (faction == null) return Invalid(out reason, "Неизвестная сторона.");
            if (definition.RequiresTarget && string.IsNullOrEmpty(command.TargetId)) return Invalid(out reason, "Действие требует TargetId.");
            cost = OrbitalRules.ActionCost(faction, command.ActionId, command.Option);
            if (faction.TreasuryCu + 0.000001 < cost) return Invalid(out reason, "Недостаточно CU.");

            if (!resolution)
            {
                if (PendingDirectiveCost(faction.Id) + definition.DirectiveCost > 3) return Invalid(out reason, "Превышен лимит трёх директив.");
                if (faction.TreasuryCu + 0.000001 < PendingCuCost(faction.Id) + cost) return Invalid(out reason, "Недостаточно CU с учётом резерва плана.");
            }

            switch (command.ActionId)
            {
                case "pass": return true;
                case "develop_program":
                    if (!string.IsNullOrEmpty(command.TargetId) && command.TargetId != "moon") return Invalid(out reason, "В slice доступна только moon.");
                    if (faction.Moon.DevelopmentRp + 0.000001 >= faction.Moon.DevelopmentRequiredRp) return Invalid(out reason, "Разработка уже завершена.");
                    return true;
                case "research_track":
                    if (faction.GetResearch(command.TargetId) == null) return Invalid(out reason, "Неизвестное направление исследования.");
                    return true;
                case "independent_test":
                    if (!DevelopmentComplete(faction)) return Invalid(out reason, "Сначала завершите разработку.");
                    if (faction.Moon.Tests + (resolution ? 0 : PendingCount(faction.Id, command.ActionId, string.Empty)) >= 3) return Invalid(out reason, "Не более трёх испытаний.");
                    return true;
                case "produce_launch_vehicle":
                    if (!DevelopmentComplete(faction)) return Invalid(out reason, "Сначала завершите разработку.");
                    if (faction.Moon.LaunchVehicleInventory >= 2) return Invalid(out reason, "Резерв носителей уже равен двум.");
                    if (!resolution && ProjectedVehicleCount(faction) > 2) return Invalid(out reason, "План превысит резерв из двух носителей.");
                    return true;
                case "launch_mission":
                    return ValidateMoonLaunch(faction, resolution, out reason);
                case "intelligence_analysis":
                    if (faction.Intelligence >= 0.85) return Invalid(out reason, "Разведка уже достигла 0,85.");
                    return true;
                case "diplomatic_channel": return true;
                case "emergency_funding":
                    if (faction.EmergencyFundingActsUsed.Contains(State.Act) || (!resolution && PendingCount(faction.Id, command.ActionId, string.Empty) > 0))
                        return Invalid(out reason, "Чрезвычайное финансирование уже использовано или запланировано в этом акте.");
                    return true;
                case "survey_layer":
                    return RequireDebrisLayer(command.TargetId, out reason);
                case "uav_reconnaissance":
                    if (string.IsNullOrEmpty(command.TargetId)) return Invalid(out reason, "Укажите абстрактный театр.");
                    if (AvailableUavCount(faction.Id, resolution) <= 0) return Invalid(out reason, "Нет свободной группы БПЛА.");
                    return true;
                case "build_space_asset":
                    if (!OrbitalRules.IsAllowedBuild(command.TargetId, command.Option)) return Invalid(out reason, "Недопустимое сочетание гражданского класса и слоя.");
                    return true;
                case "launch_space_asset":
                    return ValidateSpaceAssetLaunch(faction, command, resolution, out reason);
                case "maintain_asset":
                {
                    OrbitalAssetState asset = State.GetAsset(command.TargetId);
                    if (asset == null || asset.OwnerId != faction.Id) return Invalid(out reason, "Обслуживается только собственный актив.");
                    if (asset.Status == "retired" || asset.ClassId == "counterspace_capability") return Invalid(out reason, "Этот актив нельзя обслужить данной командой.");
                    if (!GroundNetworkAvailable(faction.Id)) return Invalid(out reason, "Нужна работающая наземная сеть.");
                    return true;
                }
                case "dispose_asset":
                {
                    OrbitalAssetState asset = State.GetAsset(command.TargetId);
                    if (asset == null || asset.OwnerId != faction.Id || asset.OwnerId == "international")
                        return Invalid(out reason, "Утилизируется только собственный национальный актив.");
                    if (asset.Status == "retired" || asset.ClassId == "counterspace_capability")
                        return Invalid(out reason, "Актив уже утилизирован или не имеет утилизируемого слота.");
                    if (!resolution && HasPendingTarget(faction.Id, "dispose_asset", asset.Id)) return Invalid(out reason, "Утилизация уже запланирована.");
                    return true;
                }
                case "debris_remediation":
                {
                    OrbitalLayerState layer;
                    if (!TryGetDebrisLayer(command.TargetId, out layer, out reason)) return false;
                    if (layer.Tracking < 0.45) return Invalid(out reason, "Для очистки нужен tracking не ниже 0,45.");
                    if (!CooldownReady(faction, "remediate:" + layer.Id, resolution)) return Invalid(out reason, "Очистка слоя ещё на cooldown.");
                    return true;
                }
                case "coordinate_catalog":
                    if (!CooldownReady(faction, "coordinate", resolution)) return Invalid(out reason, "Координация каталога ещё на cooldown.");
                    return true;
                case "open_catalog":
                    if (faction.Agency.OpenCatalogActsUsed.Contains(State.Act) || (!resolution && PendingCount(faction.Id, command.ActionId, string.Empty) > 0))
                        return Invalid(out reason, "Открытый каталог уже использован или запланирован в этом акте.");
                    return true;
                case "set_agency_mandate":
                    if (command.TargetId != "science" && command.TargetId != "safety" && command.TargetId != "operations") return Invalid(out reason, "Мандат: science, safety или operations.");
                    return true;
                case "request_observatory_time":
                    return ValidateObservatory(faction, command, resolution, out reason);
                case "build_ground_observatory":
                    if (command.Option != "tracking" && command.Option != "astronomy") return Invalid(out reason, "Option должен быть tracking или astronomy.");
                    if (UsedSlots(faction.Id, "ground", resolution) >= 4) return Invalid(out reason, "Нет свободного наземного слота.");
                    return true;
                case "plan_rover_task":
                {
                    OrbitalRoverState rover = faction.GetRover(command.TargetId);
                    if (rover == null || rover.Status == "not_deployed") return Invalid(out reason, "Ровер ещё не развёрнут.");
                    if (!string.IsNullOrEmpty(rover.CurrentTask) || (!resolution && HasPendingAction(faction.Id, command.ActionId))) return Invalid(out reason, "Прежняя задача ровера ещё не завершена.");
                    if (rover.Energy < 0.20) return Invalid(out reason, "Роверу нужен безопасный отдых до energy 0,20.");
                    if (!IsRoverTask(command.Option)) return Invalid(out reason, "Неизвестная задача ровера.");
                    return true;
                }
                case "survey_asteroids":
                {
                    OrbitalAsteroidState asteroid = ResolveAsteroid(command.TargetId);
                    if (asteroid == null || asteroid.Status != "detection") return Invalid(out reason, "SV-26A сейчас не находится на этапе detection.");
                    return true;
                }
                case "characterize_asteroid":
                {
                    OrbitalAsteroidState asteroid = ResolveAsteroid(command.TargetId);
                    if (asteroid == null || asteroid.Status != "tracking") return Invalid(out reason, "Сначала завершите detection; текущий этап должен быть tracking.");
                    return true;
                }
                case "decide_asteroid":
                {
                    OrbitalAsteroidState asteroid = ResolveAsteroid(command.TargetId);
                    if (asteroid == null || asteroid.Status != "decision") return Invalid(out reason, "Решение доступно только после detection и tracking.");
                    if (command.Option != "coordinate" && command.Option != "decline") return Invalid(out reason, "Option должен быть coordinate или безопасный decline.");
                    return true;
                }
                case "counterspace_posture":
                    if (State.Tension < 20 || State.Tension > 59) return Invalid(out reason, "Неразрушающая демонстрация доступна при напряжении 20–59.");
                    return true;
                case "destructive_counterspace":
                    return ValidateCounterspace(faction, command, resolution, out reason);
                default:
                    return Invalid(out reason, "Действие не реализовано.");
            }
        }

        private bool ValidateMoonLaunch(OrbitalFactionState faction, bool resolution, out string reason)
        {
            reason = string.Empty;
            if (!DevelopmentComplete(faction)) return Invalid(out reason, "Разработка лунной программы не завершена.");
            if (faction.Moon.ScienceComplete) return Invalid(out reason, "Лунная наука уже завершена; повторная победа не требуется.");
            if (!string.IsNullOrEmpty(faction.Moon.ActiveMissionId)) return Invalid(out reason, "Другая лунная миссия уже находится в перелёте.");
            if (!resolution && PendingCount(faction.Id, "launch_mission", string.Empty) > 0) return Invalid(out reason, "Одна сторона может планировать не более одной лунной миссии на окно.");
            if (!OrbitalRules.IsMoonWindow(State.Month)) return Invalid(out reason, "Лунные окна: 6, 10, 14, 18 и 22.");
            int availableVehicles = faction.Moon.LaunchVehicleInventory - (resolution ? 0 : PendingLaunchCount(faction.Id));
            if (availableVehicles < 1) return Invalid(out reason, "Нет свободного носителя.");
            if (!RangeSlotAvailable(faction.Id, true, resolution)) return Invalid(out reason, "Общий стартовый слот уже занят.");
            if (UsedTransitSlots(faction.Id, resolution) >= 2) return Invalid(out reason, "Нет свободного cislunar transit-слота.");
            if (State.Month != 22 && (LaunchBlocked("leo") || LaunchBlocked("cislunar"))) return Invalid(out reason, "Необходимый коридор LEO/cislunar закрыт.");
            return true;
        }

        private bool ValidateSpaceAssetLaunch(OrbitalFactionState faction, OrbitalCommand command, bool resolution, out string reason)
        {
            reason = string.Empty;
            OrbitalAssetState asset = State.GetAsset(command.TargetId);
            if (asset == null || asset.OwnerId != faction.Id || asset.Status != "ready") return Invalid(out reason, "Нужен собственный ready-аппарат.");
            if (asset.AvailableTick > State.Month) return Invalid(out reason, "Аппарат будет ready только со следующего тика.");
            if (!resolution && HasPendingTarget(faction.Id, command.ActionId, asset.Id)) return Invalid(out reason, "Этот аппарат уже запланирован к выводу.");
            if (State.Month < 2 || State.Month > 22 || State.Month % 2 != 0) return Invalid(out reason, "Вывод спутника возможен в чётные месяцы 2–22.");
            int vehicles = faction.Moon.LaunchVehicleInventory - (resolution ? 0 : PendingLaunchCount(faction.Id));
            if (vehicles < 1) return Invalid(out reason, "Нет свободного носителя.");
            if (!RangeSlotAvailable(faction.Id, false, resolution)) return Invalid(out reason, "Общий стартовый слот уже занят.");
            OrbitalLayerState target = State.GetLayer(asset.LayerId);
            if (target == null || target.CapacityPerFaction <= 0) return Invalid(out reason, "Целевой слой недоступен в lunar slice.");
            if (UsedSlots(faction.Id, target.Id, resolution) >= target.CapacityPerFaction) return Invalid(out reason, "Целевой слой заполнен.");
            if (LaunchBlocked("leo") || (target.Id != "leo" && LaunchBlocked(target.Id))) return Invalid(out reason, "LEO или целевой коридор закрыт.");
            return true;
        }

        private bool ValidateObservatory(OrbitalFactionState faction, OrbitalCommand command, bool resolution, out string reason)
        {
            reason = string.Empty;
            OrbitalAssetState asset = State.GetAsset(command.TargetId);
            if (asset == null) return Invalid(out reason, "Обсерватория не найдена.");
            bool neutral = asset.Id == "hubble" || asset.Id == "jwst";
            if (!neutral && (asset.OwnerId != faction.Id || asset.ClassId != "ground_observatory")) return Invalid(out reason, "Доступны Hubble, JWST или собственная наземная обсерватория.");
            if (asset.Status == "retired" || asset.Status == "derelict" || asset.Status == "degraded") return Invalid(out reason, "Обсерватория временно недоступна; данные и слот не потеряны.");
            if (asset.CooldownUntilTick > State.Month) return Invalid(out reason, "Время обсерватории ещё на cooldown.");
            if (HasObservatoryUse(faction, asset.Id, resolution)) return Invalid(out reason, "Этот актив уже использован стороной в текущем акте.");
            if (neutral && !resolution && PendingNeutralObservatoryCount() >= 1) return Invalid(out reason, "Международная очередь на этот тик занята.");
            if (neutral && resolution && State.PendingDownlinks.Exists(p => p.CreatedTick == State.Month && (p.SourceId == "hubble" || p.SourceId == "jwst"))) return Invalid(out reason, "Международная очередь уже обслужена в этом тике.");
            return true;
        }

        private bool ValidateCounterspace(OrbitalFactionState faction, OrbitalCommand command, bool resolution, out string reason)
        {
            reason = string.Empty;
            if (State.Tension < 60 || State.Tension >= 80) return Invalid(out reason, "Абстрактное противодействие доступно только при напряжении 60–79.");
            if (!faction.HasCounterspaceMandate && !faction.HasSelfDefenseAuthorization) return Invalid(out reason, "Нужен политический мандат или сценарная самооборона.");
            if (!CooldownReady(faction, "counterspace", resolution)) return Invalid(out reason, "Counterspace-возможность на cooldown.");
            OrbitalLayerState layer = State.GetLayer(command.TargetId);
            if (layer == null || !layer.DebrisModel) return Invalid(out reason, "TargetId должен быть только абстрактным земным/cislunar слоем, не активом.");
            string opponent = OtherFactionId(faction.Id);
            if (!HasEligibleMilitarySupport(opponent, layer.Id)) return Invalid(out reason, "В слое нет абстрактной военной поддержки противника; гражданские и научные активы не цели.");
            return true;
        }

        private bool ValidateLoadedState(OrbitalState loaded, out string reason)
        {
            reason = string.Empty;
            if (loaded == null) return Invalid(out reason, "Состояние пусто.");
            if (loaded.SaveVersion != OrbitalState.CurrentSaveVersion || loaded.SchemaVersion != "1.0.0" || loaded.RulesetVersion != OrbitalRules.RulesetVersion)
                return Invalid(out reason, "Несовместимая версия сохранения или ruleset.");
            if (NormalizeIso3(loaded.PlayerIso3) != loaded.PlayerIso3 || loaded.OpponentId != "AI") return Invalid(out reason, "Некорректные идентификаторы сторон.");
            if (loaded.Month < 1 || loaded.Month > 24 || loaded.Act != ((loaded.Month - 1) / 6) + 1) return Invalid(out reason, "Нарушены месяц или акт.");
            if ((loaded.Phase != "planning" && loaded.Phase != "completed") || (loaded.Phase == "completed") != loaded.IsFinished)
                return Invalid(out reason, "Допустимы только согласованные сохранения planning/completed.");
            if (loaded.Layers == null || loaded.Layers.Count != OrbitalRules.LayerIds.Length || loaded.Factions == null || loaded.Factions.Count != 2 ||
                loaded.Assets == null || loaded.Asteroids == null)
                return Invalid(out reason, "Сохранение не содержит полный orbital snapshot.");
            if (loaded.PendingCommands == null || loaded.LockedCommands == null || loaded.CommandHistory == null || loaded.RngJournal == null ||
                loaded.Log == null || loaded.Reports == null || loaded.PendingDownlinks == null || loaded.DeliveredPackets == null)
                return Invalid(out reason, "Сохранение не содержит очереди, журналы или буферы.");

            // Сначала исключаем null-элементы: методы поиска и нормализация ниже не должны
            // выбрасывать исключение для данных, пришедших из внешнего десериализатора.
            for (int i = 0; i < loaded.Factions.Count; i++) if (loaded.Factions[i] == null) return Invalid(out reason, "Повреждены данные стороны.");
            for (int i = 0; i < loaded.Assets.Count; i++) if (loaded.Assets[i] == null) return Invalid(out reason, "Повреждён актив сохранения.");
            for (int i = 0; i < loaded.Asteroids.Count; i++) if (loaded.Asteroids[i] == null) return Invalid(out reason, "Повреждён астероид сохранения.");
            for (int i = 0; i < loaded.PendingCommands.Count; i++) if (loaded.PendingCommands[i] == null) return Invalid(out reason, "Повреждена pending-команда.");
            for (int i = 0; i < loaded.LockedCommands.Count; i++) if (loaded.LockedCommands[i] == null) return Invalid(out reason, "Повреждена locked-команда.");
            for (int i = 0; i < loaded.CommandHistory.Count; i++) if (loaded.CommandHistory[i] == null) return Invalid(out reason, "Повреждена история команд.");
            for (int i = 0; i < loaded.RngJournal.Count; i++) if (loaded.RngJournal[i] == null) return Invalid(out reason, "Повреждён RNG-журнал.");
            for (int i = 0; i < loaded.Log.Count; i++) if (loaded.Log[i] == null) return Invalid(out reason, "Повреждён журнал событий.");
            for (int i = 0; i < loaded.Reports.Count; i++) if (loaded.Reports[i] == null) return Invalid(out reason, "Повреждён месячный отчёт.");
            for (int i = 0; i < loaded.PendingDownlinks.Count; i++) if (!ValidPacket(loaded.PendingDownlinks[i])) return Invalid(out reason, "Повреждён pending-пакет.");
            for (int i = 0; i < loaded.DeliveredPackets.Count; i++) if (!ValidPacket(loaded.DeliveredPackets[i])) return Invalid(out reason, "Повреждён доставленный пакет.");

            if (loaded.GetFaction(loaded.PlayerIso3) == null || loaded.GetFaction(loaded.OpponentId) == null || loaded.GetAsteroid(OrbitalRules.AsteroidId) == null ||
                loaded.GetAsset("hubble") == null || loaded.GetAsset("jwst") == null)
                return Invalid(out reason, "Сохранение не содержит игрока, оппонента, Hubble/JWST или SV-26A.");

            bool[] seenLayers = new bool[OrbitalRules.LayerIds.Length];
            for (int i = 0; i < loaded.Layers.Count; i++)
            {
                OrbitalLayerState layer = loaded.Layers[i];
                int layerIndex = layer == null ? -1 : Array.IndexOf(OrbitalRules.LayerIds, layer.Id);
                if (layerIndex < 0 || seenLayers[layerIndex] || !Finite(layer.DebrisLoad) || !Finite(layer.Congestion) ||
                    !Finite(layer.Tracking) || !Finite(layer.Coordination) || !Finite(layer.KesslerRisk) || !Finite(layer.Access) ||
                    !Finite(layer.NaturalDebrisDecay) || !Finite(layer.SurveyBonusPending))
                    return Invalid(out reason, "Повреждён или продублирован слой сохранения.");
                seenLayers[layerIndex] = true;
                if (layer.TransitReservationIds != null)
                    for (int j = 0; j < layer.TransitReservationIds.Count; j++)
                        if (string.IsNullOrEmpty(layer.TransitReservationIds[j])) return Invalid(out reason, "Повреждена transit-резервация.");
            }

            for (int i = 0; i < loaded.Factions.Count; i++)
            {
                OrbitalFactionState faction = loaded.Factions[i];
                if (string.IsNullOrEmpty(faction.Id) || faction.Moon == null || faction.Agency == null || faction.ResearchTracks == null || faction.Rovers == null ||
                    !Finite(faction.TreasuryCu) || !Finite(faction.Stability) || !Finite(faction.Legitimacy) || !Finite(faction.Sovereignty) ||
                    !Finite(faction.Intelligence) || !Finite(faction.Science) || !Finite(faction.Prestige) || !Finite(faction.LegacyScore) ||
                    !Finite(faction.CommunicationQuality) || !Finite(faction.NavigationQuality) || !Finite(faction.ObservationQuality) ||
                    !Finite(faction.EffectiveIntelligence) || !Finite(faction.BaseLogisticsCapacity) || !Finite(faction.EffectiveLogisticsCapacity) ||
                    !Finite(faction.Moon.DevelopmentRp) || !Finite(faction.Moon.DevelopmentRequiredRp) || faction.Moon.DevelopmentRequiredRp <= 0 ||
                    !Finite(faction.Moon.VehicleBuildFraction) || !Finite(faction.Moon.ScienceAwarded) || !Finite(faction.Agency.Reputation))
                    return Invalid(out reason, "Повреждены данные стороны.");
                for (int j = 0; j < faction.ResearchTracks.Count; j++)
                    if (faction.ResearchTracks[j] == null || !Finite(faction.ResearchTracks[j].Rp)) return Invalid(out reason, "Повреждено направление исследования.");
                for (int j = 0; j < OrbitalRules.ResearchIds.Length; j++)
                    if (faction.GetResearch(OrbitalRules.ResearchIds[j]) == null) return Invalid(out reason, "Отсутствует обязательное направление исследования.");
                if (faction.Rovers.Count == 0) return Invalid(out reason, "У стороны отсутствует обязательный лунный ровер.");
                bool hasCapability = false;
                for (int j = 0; j < loaded.Assets.Count; j++)
                    if (loaded.Assets[j].OwnerId == faction.Id && loaded.Assets[j].ClassId == "counterspace_capability") { hasCapability = true; break; }
                if (!hasCapability) return Invalid(out reason, "У стороны отсутствует counterspace-capability.");
                for (int j = 0; j < faction.Rovers.Count; j++)
                {
                    OrbitalRoverState rover = faction.Rovers[j];
                    if (rover == null || !Finite(rover.Energy) || !Finite(rover.InstrumentIntegrity)) return Invalid(out reason, "Повреждён ровер сохранения.");
                    if (rover.DataBuffer != null)
                        for (int k = 0; k < rover.DataBuffer.Count; k++) if (!ValidPacket(rover.DataBuffer[k])) return Invalid(out reason, "Повреждён буфер ровера.");
                }
                if (faction.UavBonuses != null)
                    for (int j = 0; j < faction.UavBonuses.Count; j++)
                        if (faction.UavBonuses[j] == null || !Finite(faction.UavBonuses[j].ObservationBonus) || !Finite(faction.UavBonuses[j].IntelligenceBonus))
                            return Invalid(out reason, "Повреждён бонус БПЛА.");
                if (faction.Cooldowns != null)
                    for (int j = 0; j < faction.Cooldowns.Count; j++) if (faction.Cooldowns[j] == null) return Invalid(out reason, "Повреждён cooldown.");
                if (faction.ObservatoryUses != null)
                    for (int j = 0; j < faction.ObservatoryUses.Count; j++) if (faction.ObservatoryUses[j] == null) return Invalid(out reason, "Повреждена история обсерватории.");
            }

            for (int i = 0; i < loaded.Assets.Count; i++)
            {
                OrbitalAssetState asset = loaded.Assets[i];
                if (string.IsNullOrEmpty(asset.Id) || asset.OwnerId == null || asset.ClassId == null || asset.Status == null ||
                    !Finite(asset.Readiness) || !Finite(asset.Integrity) || !Finite(asset.Autonomy) || !Finite(asset.ServiceOutput) ||
                    !Finite(asset.TrackingCoverageGain) || !Finite(asset.AsteroidProgressMultiplier)) return Invalid(out reason, "Повреждён актив сохранения.");
            }
            for (int i = 0; i < loaded.Asteroids.Count; i++)
            {
                OrbitalAsteroidState asteroid = loaded.Asteroids[i];
                if (string.IsNullOrEmpty(asteroid.Id) || !Finite(asteroid.DetectionProgress) || !Finite(asteroid.TrackingProgress) ||
                    !Finite(asteroid.HazardScore) || !Finite(asteroid.ResourceScore) || !Finite(asteroid.ScienceValue)) return Invalid(out reason, "Повреждён астероид сохранения.");
            }
            if (!ValidCommandList(loaded, loaded.PendingCommands) || !ValidCommandList(loaded, loaded.LockedCommands))
                return Invalid(out reason, "Повреждены параметры команды сохранения.");
            return true;
        }

        private static bool ValidPacket(OrbitalDataPacket packet)
        {
            return packet != null && packet.SourceId != null && Finite(packet.Science) && Finite(packet.ResearchRp);
        }

        private static bool ValidCommandList(OrbitalState loaded, List<OrbitalCommand> commands)
        {
            for (int i = 0; i < commands.Count; i++)
            {
                OrbitalCommand command = commands[i];
                if (string.IsNullOrEmpty(command.CommandId) || OrbitalRules.GetDefinition(command.ActionId) == null || loaded.GetFaction(command.FactionId) == null) return false;
            }
            return true;
        }

        private static void NormalizeLoadedCollections(OrbitalState state)
        {
            for (int i = 0; i < state.Layers.Count; i++)
            {
                if (state.Layers[i].OccupantAssetIds == null) state.Layers[i].OccupantAssetIds = new List<string>();
                if (state.Layers[i].TransitReservationIds == null) state.Layers[i].TransitReservationIds = new List<string>();
            }
            for (int i = 0; i < state.Factions.Count; i++)
            {
                OrbitalFactionState faction = state.Factions[i];
                if (faction.UavBonuses == null) faction.UavBonuses = new List<OrbitalUavBonusState>();
                if (faction.Cooldowns == null) faction.Cooldowns = new List<OrbitalCooldownState>();
                if (faction.ObservatoryUses == null) faction.ObservatoryUses = new List<OrbitalObservatoryUseState>();
                if (faction.EmergencyFundingActsUsed == null) faction.EmergencyFundingActsUsed = new List<int>();
                if (faction.Agency.OpenCatalogActsUsed == null) faction.Agency.OpenCatalogActsUsed = new List<int>();
                for (int j = 0; j < faction.Rovers.Count; j++)
                {
                    if (faction.Rovers[j].CompletedTaskIds == null) faction.Rovers[j].CompletedTaskIds = new List<string>();
                    if (faction.Rovers[j].DataBuffer == null) faction.Rovers[j].DataBuffer = new List<OrbitalDataPacket>();
                }
            }
        }

        private int PendingDirectiveCost(string factionId)
        {
            int total = 0;
            for (int i = 0; i < State.PendingCommands.Count; i++)
                if (State.PendingCommands[i].FactionId == factionId) total += OrbitalRules.GetDefinition(State.PendingCommands[i].ActionId).DirectiveCost;
            return total;
        }

        private double PendingCuCost(string factionId)
        {
            double total = 0;
            OrbitalFactionState faction = State.GetFaction(factionId);
            for (int i = 0; i < State.PendingCommands.Count; i++)
                if (State.PendingCommands[i].FactionId == factionId)
                    total += OrbitalRules.ActionCost(faction, State.PendingCommands[i].ActionId, State.PendingCommands[i].Option);
            return total;
        }

        private int PendingCount(string factionId, string actionId, string targetId)
        {
            int count = 0;
            for (int i = 0; i < State.PendingCommands.Count; i++)
            {
                OrbitalCommand c = State.PendingCommands[i];
                if (c.FactionId == factionId && c.ActionId == actionId && (string.IsNullOrEmpty(targetId) || c.TargetId == targetId)) count++;
            }
            return count;
        }

        private bool HasPendingAction(string factionId, string actionId) { return PendingCount(factionId, actionId, string.Empty) > 0; }
        private bool HasPendingTarget(string factionId, string actionId, string targetId) { return PendingCount(factionId, actionId, targetId) > 0; }

        private int ProjectedVehicleCount(OrbitalFactionState faction)
        {
            int production = PendingCount(faction.Id, "produce_launch_vehicle", string.Empty) + 1;
            double fraction = faction.Moon.VehicleBuildFraction + production * 0.5;
            return faction.Moon.LaunchVehicleInventory + (int)Math.Floor(fraction + 0.000001);
        }

        private int PendingLaunchCount(string factionId)
        {
            return PendingCount(factionId, "launch_mission", string.Empty) + PendingCount(factionId, "launch_space_asset", string.Empty);
        }

        private bool RangeSlotAvailable(string factionId, bool moon, bool resolution)
        {
            if (moon && State.Month == 22) return true; // Международный защищённый коридор последнего окна.
            if (resolution) return CountResolvedLaunchesThisMonth() < 1;
            int pending = 0;
            for (int i = 0; i < State.PendingCommands.Count; i++)
                if (State.PendingCommands[i].ActionId == "launch_mission" || State.PendingCommands[i].ActionId == "launch_space_asset") pending++;
            return pending < 1;
        }

        private int CountResolvedLaunchesThisMonth()
        {
            if (State.Reports.Count == 0) return 0;
            // Во время resolution текущий отчёт ещё не добавлен; используем временное поле движка.
            return _resolvedLaunchesThisMonth;
        }

        private int UsedSlots(string factionId, string layerId, bool resolution)
        {
            int count = 0;
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.OwnerId == factionId && asset.LayerId == layerId && asset.UsesNationalSlot && asset.Status != "retired" && !string.IsNullOrEmpty(asset.SlotId)) count++;
            }
            if (!resolution)
            {
                for (int i = 0; i < State.PendingCommands.Count; i++)
                {
                    OrbitalCommand c = State.PendingCommands[i];
                    if (c.FactionId != factionId || c.ActionId != "launch_space_asset") continue;
                    OrbitalAssetState ready = State.GetAsset(c.TargetId);
                    if (ready != null && ready.LayerId == layerId) count++;
                }
            }
            return count;
        }

        private int UsedTransitSlots(string factionId, bool resolution)
        {
            int count = 0;
            OrbitalLayerState layer = State.GetLayer("cislunar");
            for (int i = 0; i < layer.TransitReservationIds.Count; i++)
                if (layer.TransitReservationIds[i].StartsWith(factionId.ToLowerInvariant() + ":", StringComparison.Ordinal)) count++;
            if (!resolution) count += PendingCount(factionId, "launch_mission", string.Empty);
            return count;
        }

        private bool LaunchBlocked(string layerId)
        {
            OrbitalLayerState layer = State.GetLayer(layerId);
            if (layer == null || !layer.DebrisModel) return false;
            if (layer.EmergencyCorridorUntilTick >= State.Month) return false;
            return layer.IsClosed || layer.KesslerRisk >= 0.85;
        }

        private int AvailableUavCount(string factionId, bool resolution)
        {
            int count = 0;
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.OwnerId == factionId && asset.ClassId == "uav_wing" && (asset.Status == "active" || asset.Status == "degraded") && string.IsNullOrEmpty(asset.CurrentTask)) count++;
            }
            if (!resolution) count -= PendingCount(factionId, "uav_reconnaissance", string.Empty);
            return count;
        }

        private bool GroundNetworkAvailable(string factionId)
        {
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.OwnerId == factionId && asset.LayerId == "ground" && asset.Integrity > 0 && asset.Status != "retired" && asset.Status != "derelict") return true;
            }
            return false;
        }

        private bool CooldownReady(OrbitalFactionState faction, string key, bool resolution)
        {
            for (int i = 0; i < faction.Cooldowns.Count; i++)
                if (faction.Cooldowns[i].Key == key && faction.Cooldowns[i].ReadyTick > State.Month) return false;
            return resolution || !HasPendingCooldown(faction.Id, key);
        }

        private bool HasPendingCooldown(string factionId, string key)
        {
            string action = key == "coordinate" ? "coordinate_catalog" : (key == "counterspace" ? "destructive_counterspace" : "debris_remediation");
            for (int i = 0; i < State.PendingCommands.Count; i++)
            {
                OrbitalCommand c = State.PendingCommands[i];
                if (c.FactionId != factionId || c.ActionId != action) continue;
                if (action != "debris_remediation" || key == "remediate:" + c.TargetId) return true;
            }
            return false;
        }

        private bool HasObservatoryUse(OrbitalFactionState faction, string assetId, bool resolution)
        {
            for (int i = 0; i < faction.ObservatoryUses.Count; i++)
                if (faction.ObservatoryUses[i].AssetId == assetId && faction.ObservatoryUses[i].Act == State.Act) return true;
            if (!resolution)
                for (int i = 0; i < State.PendingCommands.Count; i++)
                    if (State.PendingCommands[i].FactionId == faction.Id && State.PendingCommands[i].ActionId == "request_observatory_time" && State.PendingCommands[i].TargetId == assetId) return true;
            return false;
        }

        private int PendingNeutralObservatoryCount()
        {
            int count = 0;
            for (int i = 0; i < State.PendingCommands.Count; i++)
                if (State.PendingCommands[i].ActionId == "request_observatory_time" &&
                    (State.PendingCommands[i].TargetId == "hubble" || State.PendingCommands[i].TargetId == "jwst")) count++;
            return count;
        }

        private OrbitalAsteroidState ResolveAsteroid(string id)
        {
            return State.GetAsteroid(string.IsNullOrEmpty(id) ? OrbitalRules.AsteroidId : id);
        }

        private bool RequireDebrisLayer(string id, out string reason)
        {
            OrbitalLayerState layer;
            return TryGetDebrisLayer(id, out layer, out reason);
        }

        private bool TryGetDebrisLayer(string id, out OrbitalLayerState layer, out string reason)
        {
            layer = State.GetLayer(id);
            reason = string.Empty;
            if (layer == null || !layer.DebrisModel) return Invalid(out reason, "Нужен слой с моделью мусора: leo, meo, heo, geo или cislunar.");
            return true;
        }

        private static bool IsRoverTask(string option)
        {
            return option == "polar_environment" || option == "geological_profile" || option == "engineering_regolith";
        }

        private bool HasEligibleMilitarySupport(string ownerId, string layerId)
        {
            for (int i = 0; i < State.Assets.Count; i++)
            {
                OrbitalAssetState asset = State.Assets[i];
                if (asset.OwnerId == ownerId && asset.LayerId == layerId && asset.IsMilitarySupport && !asset.ProtectedScienceAsset &&
                    asset.Status != "retired" && asset.Status != "derelict" && asset.Integrity > 0) return true;
            }
            return false;
        }

        private bool DevelopmentComplete(OrbitalFactionState faction)
        {
            return faction.Moon.DevelopmentRp + 0.000001 >= faction.Moon.DevelopmentRequiredRp;
        }

        private string OtherFactionId(string id) { return id == State.PlayerIso3 ? State.OpponentId : State.PlayerIso3; }
        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
        private static bool Invalid(out string reason, string text) { reason = text; return false; }
    }
}
