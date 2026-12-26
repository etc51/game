using System;

namespace SovereignVector.Core
{
    public sealed partial class CampaignEngine
    {
        /// <summary>
        /// Узкий checked adapter для уже рассчитанных эффектов дополнительных модулей.
        /// Идемпотентность commandId обеспечивает CampaignExtensionSaveData.AppliedModuleActionIds.
        /// </summary>
        public bool ApplyModuleDelta(string moduleId, string commandId, string target, int delta, out string reason)
        {
            reason = string.Empty;
            if (!EnsureActive(out reason)) return false;
            if (string.IsNullOrWhiteSpace(moduleId) || moduleId.Length > 64 ||
                string.IsNullOrWhiteSpace(commandId) || commandId.Length > 96)
            {
                reason = "Модульное изменение должно иметь стабильные moduleId и commandId.";
                return false;
            }
            if (delta < -20 || delta > 20)
            {
                reason = "Один модульный эффект ограничен диапазоном −20…+20.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(target))
            {
                reason = "Модульное изменение должно иметь индекс назначения.";
                return false;
            }

            CountryState player = State.GetPlayer();
            int current;
            switch (target)
            {
                case "country.treasury":
                case "country.cohesion":
                case "country.legitimacy":
                case "country.research":
                case "country.influence":
                case "country.defense":
                case "country.industry":
                case "country.energy":
                    current = GetStat(player, target.Substring(8));
                    SetStat(player, target.Substring(8), current + delta);
                    break;
                case "run.lunar_readiness":
                case "run.global_tension":
                case "run.ai_race":
                    current = GetRunStat(target.Substring(4));
                    SetRunStat(target.Substring(4), current + delta);
                    break;
                default:
                    if (target.StartsWith("relations.", StringComparison.Ordinal))
                    {
                        string otherIso3 = target.Substring(10);
                        CountryState other = State.GetCountry(otherIso3);
                        if (other == null || other.Iso3 == player.Iso3)
                        {
                            reason = "Неизвестный партнёр для международного отношения.";
                            return false;
                        }
                        int relation = Clamp(player.GetRelation(otherIso3) + delta, -100, 100);
                        player.SetRelation(otherIso3, relation);
                        other.SetRelation(player.Iso3, relation);
                        break;
                    }
                    reason = "Этот индекс не разрешён для внешнего модульного изменения.";
                    return false;
            }

            State.ClampIndices();
            AddLog("Модуль " + moduleId, player.Iso3, GetTargetLabel(target) + " " + FormatSigned(delta) + " · " + commandId);
            CheckImmediateFailure();
            NotifyStateChanged();
            return true;
        }
    }
}
