using System.Collections.Generic;

namespace SovereignVector.International
{
    public sealed partial class InternationalEngine
    {
        private void AddMandatoryActions(List<AvailableActionDto> actions)
        {
            for (int i = 0; i < State.mandatoryResponses.Count; i++)
            {
                MandatoryResponseState response = State.mandatoryResponses[i];
                if (response == null || response.resolved || response.dueMonth > State.month) continue;
                if (response.kind == "SUMMIT")
                {
                    Add(actions, InternationalActions.AcceptInvitation, response.targetId, "Принять приглашение", "Обязательный ответ без AP; гость не получает права голоса.", 0, true);
                    Add(actions, InternationalActions.RefuseInvitation, response.targetId, "Отклонить приглашение", "Отказ без AP; последствия зависят от зафиксированного повода.", 0, true);
                    Add(actions, InternationalActions.PostponeInvitation, response.targetId, "Отложить саммит", "Безопасная отсрочка без AP.", 0, true);
                }
                else if (response.kind == "VISIT")
                {
                    Add(actions, InternationalActions.AcceptVisit, response.targetId, "Принять визит", "Политическое согласие не отменяет правовые проверки.", 0, true);
                    Add(actions, InternationalActions.RefuseVisit, response.targetId, "Отказать во въезде", "Поездка отменяется без AP; обратный маршрут сохраняется.", 0, true);
                    Add(actions, InternationalActions.PostponeVisit, response.targetId, "Отложить визит", "Безопасный ответ по умолчанию; не является сдачей или окончательным отказом.", 0, true);
                }
                else if (response.kind == "LEGAL")
                {
                    Add(actions, InternationalActions.AuthorizeSurrender, response.targetId, "Разрешить сдачу после контроля", "Решение применимо только при юрисдикции, внутреннем основании и отсутствии процессуальных барьеров.", 0, true);
                    Add(actions, InternationalActions.RefuseSurrender, response.targetId, "Отказать в сдаче", "Отказ без AP; при существующей обязанности фиксируются отдельные последствия.", 0, true);
                    Add(actions, InternationalActions.DeferSurrender, response.targetId, "Отложить правовое решение", "Безопасная отсрочка без AP; не означает арест или сдачу.", 0, true);
                }
                else if (response.kind == "ICJ")
                {
                    Add(actions, InternationalActions.ComplyIcj, response.targetId, "Исполнить решение МС", "Завершить межгосударственный процесс без ордера на арест.", 0, true);
                    Add(actions, InternationalActions.ClarifyIcj, response.targetId, "Запросить разъяснение МС", "Безопасный процессуальный ответ без AP.", 0, true);
                    Add(actions, InternationalActions.NoncomplyIcj, response.targetId, "Не исполнять решение МС", "Зафиксировать неисполнение и репутационные последствия.", 0, true);
                    Add(actions, InternationalActions.ReferIcjUnsc, response.targetId, "Передать в политический процесс СБ ООН", "Не гарантирует резолюцию или исполнение.", 0, true);
                }
            }
        }

        private void AddResolutionActions(List<AvailableActionDto> actions, CountryState player)
        {
            string[] ids = { "UNGA", "UNSC", "G7", "G20", "BRICS", "EU", "NATO" };
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (!InternationalCatalog.IsMember(player, id)) continue;
                OrgState org = InternationalCatalog.FindOrg(State, id);
                if (!OrgAvailable(org)) continue;
                if (id == "UNSC")
                {
                    Add(actions, InternationalActions.ProposeResolution, "UNSC:EMBARGO", "Предложить точное эмбарго СБ ООН", "Обязательная GAME-оговорка с адресатом, территорией и сроком.", 1, false);
                    if (CrisisActive("KERA_MINISTER_CASE"))
                        Add(actions, InternationalActions.ProposeResolution, "UNSC:ICC_REFERRAL", "Предложить передачу ситуации в МУС", "Только принятая точная оговорка создаёт связь; ордер не создаётся автоматически.", 1, false);
                }
                else
                {
                    Add(actions, InternationalActions.ProposeResolution, id, "Предложить резолюцию: " + InternationalCatalog.OrgTitle(id),
                        id == "UNGA" ? "Рекомендация без обязательных санкций и юрисдикции МУС." : "Сценарная коалиционная резолюция участников.", 1, false);
                }
            }
        }

        private void AddSanctionsAndCoalitionActions(List<AvailableActionDto> actions)
        {
            if (CrisisActive("SILVER_STRAIT"))
                Add(actions, InternationalActions.EnactSanctions, "NATIONAL:TARSIA", "Ввести национальный пакет мер", "Экспортный контроль против вымышленной Тарсии с гуманитарным исключением.", 1, false);
            for (int i = 0; i < State.resolutions.Count; i++)
            {
                ResolutionState r = State.resolutions[i];
                if (r != null && r.status == "ADOPTED" && r.organizationId == "UNSC" && HasClause(r, "SANCTIONS"))
                    Add(actions, InternationalActions.EnactSanctions, r.resolutionId, "Исполнить оговорку СБ ООН", "Отдельное национальное действие, а не автоматическое исполнение ООН.", 1, false);
            }
            for (int i = 0; i < State.coalitions.Count; i++)
            {
                CoalitionState c = State.coalitions[i];
                if (c != null && c.purpose == "SANCTIONS" && c.expiresMonth >= State.month)
                    Add(actions, InternationalActions.EnactSanctions, c.coalitionId, "Применить коалиционный пакет", "Пустая коалиция не создаёт мер и не расходует ресурсы.", 1, false);
            }
            for (int i = 0; i < State.sanctions.Count; i++)
            {
                SanctionsState s = State.sanctions[i];
                if (s != null && s.status == "ACTIVE" && s.reviewMonth <= State.month)
                    Add(actions, InternationalActions.ReviewSanctions, s.sanctionsId, "Пересмотреть и завершить меры", "Смягчение восстанавливает торговый канал без изменения прошлых решений.", 1, false);
            }
            string[] clubs = { "G7", "G20", "BRICS", "EU", "NATO" };
            for (int i = 0; i < clubs.Length; i++)
                if (InternationalCatalog.IsMember(Player, clubs[i]) && OrgAvailable(InternationalCatalog.FindOrg(State, clubs[i])))
                    Add(actions, InternationalActions.FormCoalition, clubs[i], "Сформировать коалицию: " + InternationalCatalog.OrgTitle(clubs[i]), "Фиксирует только явно подтверждённых участников и уступки.", 1, false);
        }

        private void AddEconomicActions(List<AvailableActionDto> actions, CountryState player)
        {
            if (CrisisActive("RESERVE_GAP"))
            {
                string[] providers = { "IMF", "WORLD_BANK", "G20", "BRICS" };
                for (int i = 0; i < providers.Length; i++)
                    if (InternationalCatalog.IsMember(player, providers[i]) && OrgAvailable(InternationalCatalog.FindOrg(State, providers[i])) && !HasOpenAssistance(providers[i]))
                        Add(actions, InternationalActions.RequestAssistance, providers[i], "Запросить помощь: " + InternationalCatalog.OrgTitle(providers[i]), "Запускает проверку условий; отказ не завершает игру.", 1, false);
            }
            for (int i = 0; i < State.assistance.Count; i++)
                if (State.assistance[i] != null && State.assistance[i].status == "NEGOTIATION")
                    Add(actions, InternationalActions.NegotiateAssistance, State.assistance[i].assistanceId, "Согласовать программу помощи", "Условия и уступки записываются явно; скрытой покупки голосов нет.", 1, false);

            if (CrisisActive("SILVER_STRAIT") && !HasTradeDispute("SILVER_STRAIT"))
                Add(actions, InternationalActions.InitiateTradeDispute, "SILVER_STRAIT", "Начать торговый спор ВТО", "Консультации по вымышленным пошлинам; санкции не приостанавливаются автоматически.", 1, false);
            for (int i = 0; i < State.tradeDisputes.Count; i++)
            {
                TradeDisputeState d = State.tradeDisputes[i];
                if (d != null && d.status != "COMPLIANCE" && d.status != "COMPENSATION" && d.status != "ESCALATION")
                    Add(actions, InternationalActions.AdvanceTradeDispute, d.disputeId, "Продвинуть торговый спор", "Следующий детерминированный этап: консультации, панель, отчёт, исполнение.", 1, false);
            }
        }

        private ActionResult ProposeResolution(string targetId)
        {
            string orgId = OrgFromTarget(targetId);
            OrgState org = InternationalCatalog.FindOrg(State, orgId);
            if (org == null || !OrgAvailable(org)) return Reject("ORG_UNAVAILABLE", "Орган недоступен; AP не списаны.", targetId);
            var resolution = new ResolutionState
            {
                resolutionId = NextId("resolution"),
                organizationId = orgId,
                sponsorIds = new List<string> { State.selectedCountry },
                votingMonth = State.month,
                apPaid = 1,
                status = "VOTING",
                title = orgId == "UNGA" ? "Переговоры по Серебряному проливу" : orgId == "UNSC" && targetId.EndsWith("ICC_REFERRAL") ? "Передача вымышленной ситуации Керы" : "Скоординированные меры GAME"
            };
            resolution.operativeClauses.Add(CreateClause(resolution, targetId));
            State.resolutions.Add(resolution);
            if (org.eligibleVoterIds.Count == 0)
            {
                resolution.status = "EXPIRED_NO_QUORUM";
                resolution.apPaid = 0;
                State.revision++;
                ActionResult empty = Reject("EXPIRED_NO_QUORUM", "Нет голосующих: черновик истёк, AP не списаны. Доступна дипломатическая нота.", resolution.resolutionId);
                empty.nextRevision = State.revision;
                AddEvent(empty, "RESOLUTION_EXPIRED_NO_QUORUM", State.selectedCountry, resolution.resolutionId, "NO_QUORUM", "AP_REFUNDED");
                empty.availableFallbacks.Add(InternationalActions.DiplomaticNote);
                empty.availableFallbacks.Add(InternationalActions.AdvanceMonth);
                return empty;
            }
            ActionResult result = Accept("RESOLUTION_PROPOSED", "Резолюция вынесена на голосование", "Позиции остальных участников зафиксированы; загрузка не перебрасывает голоса.", resolution.resolutionId);
            if (!SpendAp(result, 1)) return Reject("NO_ACTION_POINTS", "Недостаточно AP.", targetId);
            LockAiPositions(resolution);
            AddEvent(result, "RESOLUTION_VOTING_OPENED", State.selectedCountry, resolution.resolutionId, "POSITIONS_LOCKED");
            return result;
        }

        private OperativeClauseState CreateClause(ResolutionState resolution, string targetId)
        {
            var clause = new OperativeClauseState
            {
                clauseId = resolution.resolutionId + ":clause:1",
                kind = "RECOMMENDATION",
                legalEffect = "RECOMMENDATORY",
                textKey = "CONTROLLED_TEMPLATE_GAME"
            };
            if (resolution.organizationId == "UNSC" && targetId.EndsWith("ICC_REFERRAL"))
            {
                clause.kind = "ICC_REFERRAL";
                clause.legalEffect = "JURISDICTION_REFERRAL";
                clause.chapterVII = true;
                clause.addressees.Add("KERA_MINISTER_CASE");
                clause.territorialScope.Add("KERA");
                clause.durationMonths = 12;
            }
            else if (resolution.organizationId == "UNSC")
            {
                clause.kind = "SANCTIONS";
                clause.legalEffect = "BINDING_SCENARIO";
                clause.chapterVII = true;
                clause.addressees.Add("TARSIA");
                clause.territorialScope.Add("SILVER_STRAIT");
                clause.durationMonths = 3;
            }
            else if (resolution.organizationId == "G20" || resolution.organizationId == "BRICS")
            {
                clause.kind = "FINANCIAL_COMMITMENT";
                clause.legalEffect = "FINANCIAL_COMMITMENT";
                clause.addressees.Add(State.selectedCountry);
                clause.durationMonths = 3;
            }
            return clause;
        }

        private void LockAiPositions(ResolutionState resolution)
        {
            OrgState org = InternationalCatalog.FindOrg(State, resolution.organizationId);
            for (int i = 0; i < org.eligibleVoterIds.Count; i++)
            {
                string code = org.eligibleVoterIds[i];
                string position = "YES";
                if (code == State.selectedCountry) position = "UNSET";
                else if (resolution.organizationId == "UNSC" && (code == "RUS" || code == "CHN")) position = "ABSTAIN";
                int support = position == "YES" ? 60 : position == "NO" ? -60 : 0;
                if (code != State.selectedCountry)
                {
                    MetricState relation = EnsureMetric(Player.relations, code, 0);
                    support += relation.value / 5;
                    if (resolution.organizationId == "UNSC") support -= 5;
                }
                resolution.positions.Add(new VotePositionState { countryCode = code, position = position, support = support, locked = code != State.selectedCountry });
            }
        }

        private ActionResult CastVote(string resolutionId, string position)
        {
            ResolutionState resolution = FindResolution(resolutionId);
            if (resolution == null || resolution.status != "VOTING") return Reject("VOTING_CLOSED", "Голосование закрыто.", resolutionId);
            VotePositionState vote = null;
            for (int i = 0; i < resolution.positions.Count; i++) if (resolution.positions[i].countryCode == State.selectedCountry) vote = resolution.positions[i];
            if (vote == null) return Reject("NOT_ELIGIBLE_VOTER", "Выбранная страна не входит в число голосующих.", resolutionId);
            if (vote.locked) return Reject("VOTE_ALREADY_LOCKED", "Позиция уже зафиксирована.", resolutionId);
            ActionResult result = Accept("VOTE_LOCKED", "Позиция зафиксирована", "Голос сохранён и не будет пересчитан случайно после загрузки.", resolutionId);
            vote.position = position;
            vote.locked = true;
            vote.support = position == "YES" ? 60 : position == "NO" ? -60 : 0;
            AddEvent(result, "VOTE_POSITION_LOCKED", State.selectedCountry, resolutionId + "=" + position, "DETERMINISTIC_VOTE");
            return result;
        }

        private ActionResult FormCoalition(string organizationId)
        {
            OrgState org = InternationalCatalog.FindOrg(State, organizationId);
            var coalition = new CoalitionState
            {
                coalitionId = NextId("coalition"),
                purpose = organizationId == "G20" || organizationId == "BRICS" ? "ASSISTANCE" : "SANCTIONS",
                minimumSize = 2,
                expiresMonth = System.Math.Min(24, State.month + 3)
            };
            if (org != null)
                for (int i = 0; i < org.eligibleVoterIds.Count; i++)
                {
                    string code = org.eligibleVoterIds[i];
                    if (code == State.selectedCountry || EnsureMetric(Player.relations, code, 0).value >= 0) coalition.memberIds.Add(code);
                }
            if (coalition.memberIds.Count < coalition.minimumSize)
                return Reject("EMPTY_COALITION", "Недостаточно подтверждённых участников; ресурсы не списаны.", organizationId);
            coalition.commitments.Add("EXPLICIT_PARTICIPATION_ONLY_GAME");
            State.coalitions.Add(coalition);
            ActionResult result = Accept("COALITION_FORMED", "Коалиция подтверждена", "Состав и обязательства сохранены; противоречивых скрытых уступок нет.", coalition.coalitionId);
            SpendAp(result, 1);
            AddEvent(result, "COALITION_FORMED", State.selectedCountry, coalition.coalitionId, "CONFIRMED_MEMBERS");
            for (int i = 0; i < coalition.memberIds.Count; i++) if (coalition.memberIds[i] != State.selectedCountry)
                ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = coalition.memberIds[i], DeltaRelations = 2, description = "Подтверждённая коалиционная работа." }, "COALITION_FORMED");
            return result;
        }

        private ActionResult EnactSanctions(string targetId)
        {
            CoalitionState requestedCoalition = FindCoalition(targetId);
            if (requestedCoalition != null && requestedCoalition.memberIds.Count == 0)
                return Reject("EMPTY_COALITION", "Пустой пакет не применён; AP и ресурсы не списаны.", targetId);
            var sanctions = new SanctionsState
            {
                sanctionsId = NextId("sanctions"),
                status = "ACTIVE",
                scope = "PRIMARY",
                reviewMonth = System.Math.Min(24, State.month + 3)
            };
            sanctions.measures.Add("EXPORT_CONTROL_GAME");
            sanctions.exemptions.Add("HUMANITARIAN");
            sanctions.targetIds.Add("TARSIA");
            if (targetId.StartsWith("NATIONAL:"))
            {
                sanctions.legalBasis = "NATIONAL";
                sanctions.confirmedParticipants.Add(State.selectedCountry);
            }
            else
            {
                ResolutionState resolution = FindResolution(targetId);
                CoalitionState coalition = FindCoalition(targetId);
                if (resolution != null)
                {
                    sanctions.legalBasis = "UNSC_BINDING_SCENARIO_CLAUSE";
                    sanctions.sourceResolutionId = resolution.resolutionId;
                    sanctions.confirmedParticipants.Add(State.selectedCountry);
                }
                else if (coalition != null)
                {
                    sanctions.legalBasis = "COALITION";
                    sanctions.confirmedParticipants.AddRange(coalition.memberIds);
                }
            }
            if (sanctions.confirmedParticipants.Count == 0 || sanctions.measures.Count == 0)
                return Reject("EMPTY_COALITION", "Пустой пакет не применён; AP и ресурсы не списаны.", targetId);
            State.sanctions.Add(sanctions);
            ActionResult result = Accept("SANCTIONS_ENACTED", "Пакет мер введён", "Торговый ущерб цели и инициатора рассчитан отдельно; юридическая обязанность не выводится из отношений.", sanctions.sanctionsId);
            SpendAp(result, 1);
            AddEvent(result, "SANCTIONS_ENACTED", State.selectedCountry, sanctions.sanctionsId, sanctions.legalBasis, "HUMANITARIAN_EXEMPTION");
            int basisModifier = sanctions.legalBasis == "NATIONAL" ? -1 : 2;
            ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "TARSIA", DeltaTrade = -5, DeltaRelations = -8, DeltaLegitimacyInternational = basisModifier, description = "Собственная экспозиция инициатора после исключений." }, "SANCTIONS_INITIATOR_COST");
            ApplyEffect(result, new GameplayEffect { recipientId = "TARSIA", targetId = State.selectedCountry, DeltaTrade = -9, description = "Ущерб вымышленной цели: severity 12, coverage 1, enforcement 1, exemptions 3." }, "SANCTIONS_TARGET_COST");
            return result;
        }

        private ActionResult ReviewSanctions(string sanctionsId)
        {
            SanctionsState sanctions = FindSanctions(sanctionsId);
            if (sanctions == null || sanctions.status != "ACTIVE") return Reject("SANCTIONS_NOT_ACTIVE", "Пакет уже не активен.", sanctionsId);
            sanctions.status = "ENDED";
            ActionResult result = Accept("SANCTIONS_REVIEWED", "Меры завершены", "Пересмотр прекратил пакет; новые правовые основания не созданы.", sanctionsId);
            SpendAp(result, 1);
            AddEvent(result, "SANCTIONS_ENDED", State.selectedCountry, sanctionsId, "REVIEW_COMPLETED");
            ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "TARSIA", DeltaTrade = 5, DeltaRelations = 3, description = "Частичное восстановление торговли после пересмотра." }, "SANCTIONS_REVIEW");
            return result;
        }

        private ActionResult RequestAssistance(string provider)
        {
            var assistance = new AssistanceState
            {
                assistanceId = NextId("assistance"),
                providerType = provider,
                recipientId = State.selectedCountry,
                status = "REQUESTED",
                totalTranches = 2,
                nextTrancheMonth = State.month + 1
            };
            assistance.providerIds.Add(provider);
            assistance.conditions.Add("RESERVE_AND_BUDGET_REVIEW_GAME");
            State.assistance.Add(assistance);
            ActionResult result = Accept("ASSISTANCE_REQUESTED", "Запрос помощи зарегистрирован", "Началась проверка права на программу; деньги ещё не выданы.", assistance.assistanceId);
            SpendAp(result, 1);
            AddEvent(result, "ASSISTANCE_REQUESTED", State.selectedCountry, assistance.assistanceId, provider);
            return result;
        }

        private ActionResult NegotiateAssistance(string assistanceId)
        {
            AssistanceState assistance = FindAssistance(assistanceId);
            if (assistance == null || assistance.status != "NEGOTIATION") return Reject("NEGOTIATION_CLOSED", "Переговоры сейчас недоступны.", assistanceId);
            assistance.status = "APPROVED";
            assistance.explicitConcessions.Add("PUBLIC_CONDITIONS_NO_VOTE_PURCHASE_GAME");
            assistance.nextTrancheMonth = State.month + 1;
            ActionResult result = Accept("ASSISTANCE_APPROVED", "Программа согласована", "Условия опубликованы; следующий транш зависит от проверки.", assistanceId);
            SpendAp(result, 1);
            AddEvent(result, "ASSISTANCE_APPROVED", State.selectedCountry, assistanceId, "EXPLICIT_CONDITIONS");
            return result;
        }

        private ActionResult InitiateTradeDispute(string measureId)
        {
            var dispute = new TradeDisputeState
            {
                disputeId = NextId("trade"),
                complainantId = State.selectedCountry,
                respondentId = "TARSIA",
                status = "CONSULTATION",
                consultationDeadlineMonth = State.month + 1
            };
            dispute.measureIds.Add(measureId);
            State.tradeDisputes.Add(dispute);
            ActionResult result = Accept("TRADE_DISPUTE_STARTED", "Консультации ВТО начаты", "Подача жалобы не приостанавливает санкции автоматически.", dispute.disputeId);
            SpendAp(result, 1);
            AddEvent(result, "TRADE_CONSULTATION_OPENED", State.selectedCountry, dispute.disputeId, "NO_AUTOMATIC_SUSPENSION");
            return result;
        }

        private ActionResult AdvanceTradeDispute(string disputeId)
        {
            TradeDisputeState dispute = FindTrade(disputeId);
            if (dispute == null) return Reject("DISPUTE_NOT_FOUND", "Торговый спор не найден.", disputeId);
            switch (dispute.status)
            {
                case "CONSULTATION": dispute.status = "PANEL_REQUEST"; break;
                case "PANEL_REQUEST": dispute.status = "PANEL_REVIEW"; break;
                case "PANEL_REVIEW": dispute.status = "REPORT"; dispute.reportReasonCodes.Add("GAME_PANEL_REPORT"); break;
                case "REPORT": dispute.status = "COMPLIANCE"; dispute.complianceActionIds.Add("COMPLY_" + dispute.disputeId); break;
                default: return Reject("TRADE_DISPUTE_TERMINAL", "Спор уже завершён.", disputeId);
            }
            ActionResult result = Accept("TRADE_DISPUTE_ADVANCED", "Торговый процесс продвинут", "Новый статус: " + dispute.status + ".", disputeId);
            SpendAp(result, 1);
            AddEvent(result, "TRADE_DISPUTE_STATUS", State.selectedCountry, disputeId, dispute.status);
            if (dispute.status == "COMPLIANCE")
                ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "TARSIA", DeltaTrade = 8, DeltaLegitimacyInternational = 2, description = "Исполнение отчёта восстанавливает торговый канал." }, "TRADE_COMPLIANCE");
            return result;
        }

        private ActionResult DiplomaticNote(string targetId)
        {
            ActionResult result = Accept("DIPLOMATIC_NOTE", "Дипломатическая нота направлена", "Переговорный канал сохранён без AP и без новых юридических обязательств.", targetId);
            AddEvent(result, "DIPLOMATIC_NOTE", State.selectedCountry, targetId, "ZERO_COST_FALLBACK");
            ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = targetId, DeltaDiplomaticRisk = -1, description = "Небольшое снижение политической неопределённости." }, "DIPLOMATIC_NOTE");
            return result;
        }

        private bool HasClause(ResolutionState resolution, string kind)
        {
            for (int i = 0; i < resolution.operativeClauses.Count; i++) if (resolution.operativeClauses[i].kind == kind) return true;
            return false;
        }

        private bool HasOpenAssistance(string provider)
        {
            for (int i = 0; i < State.assistance.Count; i++)
                if (State.assistance[i] != null && State.assistance[i].providerType == provider && State.assistance[i].status != "COMPLETED" && State.assistance[i].status != "DECLINED") return true;
            return false;
        }

        private bool HasTradeDispute(string measureId)
        {
            for (int i = 0; i < State.tradeDisputes.Count; i++) if (State.tradeDisputes[i].measureIds.Contains(measureId)) return true;
            return false;
        }

        private ResolutionState FindResolution(string id) { for (int i = 0; i < State.resolutions.Count; i++) if (State.resolutions[i].resolutionId == id) return State.resolutions[i]; return null; }
        private CoalitionState FindCoalition(string id) { for (int i = 0; i < State.coalitions.Count; i++) if (State.coalitions[i].coalitionId == id) return State.coalitions[i]; return null; }
        private SanctionsState FindSanctions(string id) { for (int i = 0; i < State.sanctions.Count; i++) if (State.sanctions[i].sanctionsId == id) return State.sanctions[i]; return null; }
        private AssistanceState FindAssistance(string id) { for (int i = 0; i < State.assistance.Count; i++) if (State.assistance[i].assistanceId == id) return State.assistance[i]; return null; }
        private TradeDisputeState FindTrade(string id) { for (int i = 0; i < State.tradeDisputes.Count; i++) if (State.tradeDisputes[i].disputeId == id) return State.tradeDisputes[i]; return null; }
        private CrisisState ActiveCrisis() { for (int i = 0; i < State.crises.Count; i++) if (State.crises[i].status == "ACTIVE") return State.crises[i]; return null; }
        private bool CrisisActive(string id) { for (int i = 0; i < State.crises.Count; i++) if (State.crises[i].crisisId == id && State.crises[i].status == "ACTIVE") return true; return false; }
        private bool OrgAvailable(OrgState org) { return org != null && org.status == "AVAILABLE" && !string.IsNullOrEmpty(org.chairId) && org.secretariatAvailable; }
        private bool Eligible(string organizationId, string country) { OrgState org = InternationalCatalog.FindOrg(State, organizationId); return org != null && org.eligibleVoterIds.Contains(country); }
    }
}
