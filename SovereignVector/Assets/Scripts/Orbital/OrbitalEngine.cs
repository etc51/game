using System;
using System.Collections.Generic;

namespace SovereignVector.Orbital
{
    // Синхронный pure-C# движок. Не ссылается на UnityEngine, Core, GameApp, UI или файловую систему.
    public sealed partial class OrbitalEngine
    {
        public OrbitalState State { get; private set; }

        public OrbitalState StartNew(string playerIso3, int seed)
        {
            string normalized = NormalizeIso3(playerIso3);
            if (normalized == null)
                throw new ArgumentException("playerIso3 должен содержать ровно три латинские буквы.", "playerIso3");

            OrbitalState state = new OrbitalState
            {
                PlayerIso3 = normalized,
                OpponentId = "AI",
                Seed = seed,
                RulesetHash = OrbitalKeyedRoll.RulesetHash(OrbitalRules.RulesetVersion),
                Phase = "planning",
                Month = 1,
                Act = 1,
                Tension = 25
            };
            state.Layers.AddRange(OrbitalRules.CreateLayers());
            state.Factions.Add(OrbitalRules.CreateFaction(normalized));
            state.Factions.Add(OrbitalRules.CreateFaction(state.OpponentId));
            OrbitalRules.AddStartingAssets(state, normalized);
            OrbitalRules.AddStartingAssets(state, state.OpponentId);
            OrbitalRules.AddNeutralScience(state);
            state.Asteroids.Add(new OrbitalAsteroidState
            {
                Id = OrbitalRules.AsteroidId,
                IsFictional = true,
                Status = "detection",
                HazardScore = 0.65 + 0.30 * OrbitalKeyedRoll.Roll(state.RulesetVersion, seed, 0, "setup", string.Empty, OrbitalRules.AsteroidId, "hazard", 0),
                ResourceScore = OrbitalKeyedRoll.Roll(state.RulesetVersion, seed, 0, "setup", string.Empty, OrbitalRules.AsteroidId, "resource", 0)
            });

            State = state;
            RebuildOccupants();
            RecalculateServices();
            UpdateLegacyScores();
            AddLog("system", normalized, "GAME: стартовые наборы являются условными игровыми параметрами до нормализации исследования; SV-26A вымышлен.");
            return State;
        }

        public bool Load(OrbitalState loaded, out string reason)
        {
            if (!ValidateLoadedState(loaded, out reason)) return false;
            NormalizeLoadedCollections(loaded);
            State = loaded;
            RebuildOccupants();
            UpdateDirectiveCounts();
            reason = string.Empty;
            return true;
        }

        public IReadOnlyList<OrbitalActionDefinition> GetActions()
        {
            return GetActions(State == null ? null : State.PlayerIso3);
        }

        public IReadOnlyList<OrbitalActionDefinition> GetActions(string factionId)
        {
            List<OrbitalActionDefinition> result = OrbitalRules.CopyCatalog();
            OrbitalFactionState faction = State == null ? null : State.GetFaction(string.IsNullOrEmpty(factionId) ? State.PlayerIso3 : factionId);
            for (int i = 0; i < result.Count; i++)
            {
                OrbitalActionDefinition action = result[i];
                action.CuCost = OrbitalRules.ActionCost(faction, action.ActionId, string.Empty);
                action.IsAvailable = true;
                action.BlockingReason = GetGeneralActionBlock(faction, action);
                if (!string.IsNullOrEmpty(action.BlockingReason)) action.IsAvailable = false;
            }
            return result;
        }

        public OrbitalActionResult ExecuteAction(string actionId, string targetId = null, string option = null)
        {
            if (State == null) return Rejected(string.Empty, actionId, "Сначала вызовите StartNew или Load.");
            return ExecuteAction(new OrbitalActionRequest
            {
                Month = State.Month,
                FactionId = State.PlayerIso3,
                ActionId = actionId,
                TargetId = targetId,
                Option = option,
                ExpectedRevision = State.Revision
            });
        }

        public OrbitalActionResult ExecuteAction(OrbitalActionRequest request)
        {
            if (State == null) return Rejected(request == null ? string.Empty : request.CommandId,
                request == null ? string.Empty : request.ActionId, "Сначала вызовите StartNew или Load.");
            if (request == null) return Rejected(string.Empty, string.Empty, "Запрос действия не задан.");

            string commandId = request.CommandId ?? string.Empty;
            OrbitalActionResult previous;
            if (!string.IsNullOrEmpty(commandId) && TryFindCommandResult(commandId, out previous))
            {
                previous.Duplicate = true;
                previous.Revision = State.Revision;
                previous.Reason = "Повтор command_id обработан идемпотентно; состояние не изменено.";
                return previous;
            }

            OrbitalCommand command = new OrbitalCommand
            {
                CommandId = commandId,
                Month = request.Month == 0 ? State.Month : request.Month,
                FactionId = string.IsNullOrEmpty(request.FactionId) ? State.PlayerIso3 : request.FactionId.ToUpperInvariant(),
                ActionId = (request.ActionId ?? string.Empty).Trim().ToLowerInvariant(),
                TargetId = (request.TargetId ?? string.Empty).Trim(),
                Option = (request.Option ?? string.Empty).Trim().ToLowerInvariant(),
                ExpectedRevision = request.ExpectedRevision < 0 ? State.Revision : request.ExpectedRevision
            };

            if (State.IsFinished || State.Phase != "planning") return Rejected(command.CommandId, command.ActionId, "Действия принимаются только в активной фазе planning.");
            if (command.Month != State.Month) return Rejected(command.CommandId, command.ActionId, "Просроченный или будущий месяц команды.");
            if (command.ExpectedRevision != State.Revision) return Rejected(command.CommandId, command.ActionId, "expected_revision не совпадает с текущим состоянием.");
            if (State.GetFaction(command.FactionId) == null) return Rejected(command.CommandId, command.ActionId, "Неизвестная сторона.");

            double cost;
            string reason;
            if (!ValidateCommand(command, false, out cost, out reason)) return Rejected(command.CommandId, command.ActionId, reason);

            if (string.IsNullOrEmpty(command.CommandId))
            {
                command.CommandId = "cmd_" + command.FactionId.ToLowerInvariant() + "_" +
                    State.Month + "_" + (State.NextCommandSequence + 1);
            }
            State.NextCommandSequence++;
            command.ExpectedRevision = State.Revision;
            State.PendingCommands.Add(command);
            State.Revision++;
            UpdateDirectiveCounts();
            AddLog("plan", command.FactionId, "Запланировано " + command.ActionId + " (" + command.CommandId + ").");
            return new OrbitalActionResult
            {
                Accepted = true, CommandId = command.CommandId, ActionId = command.ActionId,
                Revision = State.Revision, Reason = "Команда принята в план; CU будут списаны при AdvanceMonth."
            };
        }

        public bool CancelAction(string commandId, out string reason)
        {
            reason = string.Empty;
            if (State == null || State.Phase != "planning" || State.IsFinished)
            {
                reason = "Отмена доступна только в активной фазе planning.";
                return false;
            }
            for (int i = 0; i < State.PendingCommands.Count; i++)
            {
                if (State.PendingCommands[i].CommandId != commandId) continue;
                State.PendingCommands.RemoveAt(i);
                State.Revision++;
                UpdateDirectiveCounts();
                return true;
            }
            reason = "Неподтверждённая команда с таким command_id не найдена.";
            return false;
        }

        private string GetGeneralActionBlock(OrbitalFactionState faction, OrbitalActionDefinition action)
        {
            if (State == null || faction == null) return "Нет активного состояния или стороны.";
            if (State.IsFinished || State.Phase != "planning") return "Партия не находится в planning.";
            if (action.ActionId == "pass") return string.Empty;
            int pendingDirectives = PendingDirectiveCost(faction.Id);
            double pendingCu = PendingCuCost(faction.Id);
            if (pendingDirectives + action.DirectiveCost > 3) return "Превышен лимит трёх директив.";
            if (faction.TreasuryCu + 0.000001 < pendingCu + action.CuCost) return "Недостаточно CU с учётом уже запланированных команд.";
            if (action.ActionId == "open_catalog" && (faction.Agency.OpenCatalogActsUsed.Contains(State.Act) || PendingCount(faction.Id, action.ActionId, string.Empty) > 0))
                return "Открытый каталог уже использован или запланирован в этом акте.";
            if (action.ActionId == "emergency_funding" && (faction.EmergencyFundingActsUsed.Contains(State.Act) || PendingCount(faction.Id, action.ActionId, string.Empty) > 0))
                return "Чрезвычайное финансирование уже использовано или запланировано в этом акте.";
            return string.Empty;
        }

        private bool TryFindCommandResult(string commandId, out OrbitalActionResult result)
        {
            for (int i = 0; i < State.PendingCommands.Count; i++)
            {
                if (State.PendingCommands[i].CommandId != commandId) continue;
                result = new OrbitalActionResult
                {
                    Accepted = true, CommandId = commandId, ActionId = State.PendingCommands[i].ActionId,
                    Revision = State.Revision
                };
                return true;
            }
            for (int i = 0; i < State.LockedCommands.Count; i++)
            {
                if (State.LockedCommands[i].CommandId != commandId) continue;
                result = new OrbitalActionResult
                {
                    Accepted = true, CommandId = commandId, ActionId = State.LockedCommands[i].ActionId,
                    Revision = State.Revision
                };
                return true;
            }
            for (int i = State.CommandHistory.Count - 1; i >= 0; i--)
            {
                if (State.CommandHistory[i].CommandId != commandId) continue;
                OrbitalActionResult saved = State.CommandHistory[i];
                result = new OrbitalActionResult
                {
                    Accepted = saved.Accepted, CommandId = saved.CommandId, ActionId = saved.ActionId,
                    Reason = saved.Reason, CuCharged = saved.CuCharged, Revision = saved.Revision
                };
                return true;
            }
            result = null;
            return false;
        }

        private OrbitalActionResult Rejected(string commandId, string actionId, string reason)
        {
            return new OrbitalActionResult
            {
                Accepted = false, CommandId = commandId ?? string.Empty, ActionId = actionId ?? string.Empty,
                Reason = reason ?? string.Empty, Revision = State == null ? 0 : State.Revision
            };
        }

        private static string NormalizeIso3(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 3) return null;
            string result = value.ToUpperInvariant();
            for (int i = 0; i < result.Length; i++) if (result[i] < 'A' || result[i] > 'Z') return null;
            return result;
        }
    }
}
