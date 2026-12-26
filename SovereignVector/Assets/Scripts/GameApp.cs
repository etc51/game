using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using SovereignVector.Core;
using SovereignVector.Difficulty;
using SovereignVector.Environment;
using SovereignVector.Honors;
using SovereignVector.Intelligence;
using SovereignVector.Integration;
using SovereignVector.International;
using SovereignVector.Map;
using InternationalActionResult = SovereignVector.International.ActionResult;
using IntelligenceActionResult = SovereignVector.Intelligence.ActionResult;
using CountryState = SovereignVector.Core.CountryState;
using SovereignVector.Orbital;
using SovereignVector.SpacePresentation;
using SovereignVector.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SovereignVector
{
    /// <summary>Connects the deterministic campaign to map, UI and event-driven effects.</summary>
    [DisallowMultipleComponent]
    public sealed class GameApp : MonoBehaviour
    {
        private const string SaveSlot = "campaign";
        private static readonly Dictionary<string, Vector2> Capitals = new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase)
        {
            { "RUS", new Vector2(37.6176f, 55.7558f) },
            { "USA", new Vector2(-77.0369f, 38.9072f) },
            { "CHN", new Vector2(116.4074f, 39.9042f) },
            { "IND", new Vector2(77.2090f, 28.6139f) },
            { "DEU", new Vector2(13.4050f, 52.5200f) },
            { "FRA", new Vector2(2.3522f, 48.8566f) },
            { "BRA", new Vector2(-47.8825f, -15.7942f) },
            { "JPN", new Vector2(139.6917f, 35.6895f) }
        };

        private CampaignEngine engine;
        private HonorsEngine honors;
        private InternationalEngine international;
        private IntelligenceCampaignAdapter intelligence;
        private OrbitalEngine orbital;
        private CampaignExtensionSaveData extensionSave = new CampaignExtensionSaveData();
        private WorldMapController worldMap;
        private LivingWorldController livingWorld;
        private ConflictEffectsController effects;
        private LunarPresentationController lunarPresentation;
        private PrototypeUI ui;
        private Camera mapCamera;
        private string selectedMapCountry;
        private string inspectorText = "Выберите страну на карте или откройте один из контуров управления.";
        private string statusText = "Альтернативная история. Все индексы являются игровыми параметрами.";
        private string panelMode = string.Empty;
        private string panelFilter = string.Empty;
        private int panelOffset;
        private bool nightMode = true;
        private bool paused;
        private bool campaignMode;
        private bool panelOpen;
        private float speed = 1f;
        private float resumeSpeed = 1f;
        private int lastAutosaveAct;
        private string pendingCountryIso3;
        private string selectedHonorCaseId;
        private DifficultyDefinition selectedDifficulty = DifficultyCatalog.Default;
        private string intelligenceDomain = "ECONOMY";
        private string intelligenceIncidentId = string.Empty;
        private string intelligenceVisitId = string.Empty;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            engine = new CampaignEngine { AutoSaveSlot = "autosave" };
            honors = new HonorsEngine();
            international = new InternationalEngine();
            intelligence = new IntelligenceCampaignAdapter(engine, international);
            orbital = new OrbitalEngine();
            engine.StateChanged += OnStateChanged;
            engine.OperationStarted += OnOperationStarted;
            engine.MissionResolved += OnMissionResolved;

            mapCamera = Camera.main;
            if (mapCamera == null)
            {
                var cameraObject = new GameObject("MainCamera");
                cameraObject.tag = "MainCamera";
                cameraObject.transform.position = new Vector3(0f, 50f, 0f);
                cameraObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                mapCamera = cameraObject.AddComponent<Camera>();
            }
            mapCamera.orthographic = true;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color(0.018f, 0.031f, 0.047f, 1f);
            mapCamera.nearClipPlane = 0.05f;
            mapCamera.farClipPlane = 200f;

            worldMap = GetComponent<WorldMapController>();
            if (worldMap == null) worldMap = gameObject.AddComponent<WorldMapController>();
            livingWorld = GetComponent<LivingWorldController>();
            if (livingWorld == null) livingWorld = gameObject.AddComponent<LivingWorldController>();
            effects = GetComponent<ConflictEffectsController>();
            if (effects == null) effects = gameObject.AddComponent<ConflictEffectsController>();
            ui = GetComponent<PrototypeUI>();
            if (ui == null) ui = gameObject.AddComponent<PrototypeUI>();
            ui.Initialize();

            try
            {
                TextAsset mapJson = Resources.Load<TextAsset>("Data/world-map");
                Texture2D day = Resources.Load<Texture2D>("World/earth-day");
                Texture2D night = Resources.Load<Texture2D>("World/earth-night");
                worldMap.Initialize(mapCamera, mapJson, day, night);
                livingWorld.Initialize(worldMap);
                livingWorld.SetMonth(1);
                livingWorld.SetNightMode(nightMode);
                livingWorld.SetReducedMotion(false);
                livingWorld.SetVisible(false);
                effects.Initialize(worldMap);
                effects.SetOperationalMode(true);
                worldMap.SetNightMode(nightMode);
                worldMap.CountryClicked += OnCountryClicked;
                worldMap.SetOperationalMode(false);
            }
            catch (Exception exception)
            {
                statusText = "Карта не инициализирована: " + exception.Message;
                Debug.LogException(exception, this);
            }

            try
            {
                lunarPresentation = GetComponent<LunarPresentationController>();
                if (lunarPresentation == null) lunarPresentation = gameObject.AddComponent<LunarPresentationController>();
                lunarPresentation.Initialize(mapCamera);
                lunarPresentation.ReturnedToMap += OnLunarReturned;
            }
            catch (Exception exception)
            {
                statusText = "Лунная презентация отключена: " + exception.Message;
                Debug.LogException(exception, this);
            }

            ui.CountryChosen += StartCountry;
            ui.ActionChosen += RouteAction;
            ui.ChoiceChosen += OnChoice;
            ui.NextMonthRequested += NextMonth;
            ui.PauseRequested += Pause;
            ui.ResumeRequested += Resume;
            ui.NightModeChanged += SetNightMode;
            ui.SaveRequested += Save;
            ui.LoadRequested += Load;
            ui.RestartRequested += Restart;
            ui.QuitRequested += Quit;
            ui.ShowTitle();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (lunarPresentation != null && lunarPresentation.CurrentPhase != LunarPresentationPhase.Inactive)
            {
                if (keyboard.spaceKey.wasPressedThisFrame && lunarPresentation.IsPlaying) lunarPresentation.Skip();
                else if ((keyboard.escapeKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame) && !lunarPresentation.IsPlaying)
                    lunarPresentation.ReturnToMap();
                return;
            }
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (paused) Resume(); else if (campaignMode && engine.State != null && !engine.State.IsFinished) Pause();
            }
            if (paused || engine.State == null || engine.State.IsFinished) return;
            if (keyboard.digit1Key.wasPressedThisFrame) SetSpeed(1f);
            if (keyboard.digit2Key.wasPressedThisFrame) SetSpeed(1.5f);
            if (keyboard.digit3Key.wasPressedThisFrame) SetSpeed(2f);
            bool focusedButton = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null;
            if (!panelOpen && !focusedButton && keyboard.spaceKey.wasPressedThisFrame) NextMonth();
        }

        private void RouteAction(string actionId)
        {
            switch (actionId)
            {
                case "start":
                    campaignMode = false;
                    ui.ShowCountrySelect(BuildCountryCards());
                    panelOpen = false;
                    return;
                case "title":
                    effects.ClearAll();
                    campaignMode = false;
                    panelOpen = false;
                    paused = false;
                    Time.timeScale = 1f;
                    worldMap.SetOperationalMode(false);
                    livingWorld.SetVisible(false);
                    ui.ShowTitle();
                    return;
                case "map":
                    panelOpen = false;
                    panelMode = string.Empty;
                    ui.HideEvent();
                    RefreshHud();
                    return;
                case "economy":
                    panelOffset = 0;
                    ShowEconomy(string.Empty);
                    return;
                case "diplomacy":
                    panelOffset = 0;
                    ShowDiplomacy();
                    return;
                case "international":
                    panelOffset = 0;
                    ShowInternational();
                    return;
                case "intelligence":
                    panelOffset = 0;
                    ShowIntelligence();
                    return;
                case "military":
                    panelOffset = 0;
                    ShowMilitary();
                    return;
                case "research":
                    panelOffset = 0;
                    ShowEconomy("research");
                    return;
                case "space":
                    panelOffset = 0;
                    ShowSpace();
                    return;
                case "orbital":
                    panelOffset = 0;
                    ShowOrbital();
                    return;
                case "honors":
                    panelOffset = 0;
                    ShowHonors();
                    return;
                case "event_closed":
                    panelOpen = false;
                    if (panelMode == "difficulty" && !string.IsNullOrEmpty(pendingCountryIso3))
                    {
                        panelMode = string.Empty;
                        ui.ShowCountrySelect(BuildCountryCards());
                        return;
                    }
                    panelMode = string.Empty;
                    return;
                case "speed_1": SetSpeed(1f); return;
                case "speed_2": SetSpeed(1.5f); return;
                case "speed_3": SetSpeed(2f); return;
            }
        }

        private void StartCountry(string iso3)
        {
            if (!CountryCatalog.IsSupported(iso3)) return;
            pendingCountryIso3 = iso3;
            selectedHonorCaseId = string.Empty;
            panelOffset = 0;
            panelMode = "difficulty";
            campaignMode = false;
            var choices = new List<ChoiceViewData>();
            foreach (DifficultyDefinition definition in DifficultyCatalog.All)
            {
                DifficultyModifiers modifiers = definition.Modifiers;
                choices.Add(new ChoiceViewData
                {
                    Id = "difficulty_" + definition.Id,
                    Title = definition.DisplayName,
                    Description = definition.Description,
                    Effects = "Казна " + FormatDelta(modifiers.StartingTreasuryDelta) + " · доход " + FormatDelta(modifiers.MonthlyIncomeDelta) +
                        " · надёжность " + FormatDelta(modifiers.LunarReliabilityDelta) + "% · резерв " + modifiers.EmergencyReserveAmount + ".",
                    IsEnabled = true
                });
            }
            ui.ShowEvent(new EventViewData
            {
                Kind = EventViewKind.Generic,
                Title = "Сложность: " + CountryCatalog.Get(iso3).DisplayName,
                Body = "Уровень меняет ресурсы, кризисные штрафы, темп стран ИИ и лунные пороги. Он не меняет юрисдикцию, ордера, доказательства или правовые исходы.",
                Context = "Выбор фиксируется для этой кампании. Длительность среза — 24 месяца на всех уровнях.",
                Choices = choices.ToArray(), AllowDismiss = true
            });
        }

        private void StartCampaign(string iso3, DifficultyDefinition difficulty)
        {
            if (!CountryCatalog.IsSupported(iso3) || difficulty == null) return;
            selectedDifficulty = difficulty;
            pendingCountryIso3 = string.Empty;
            Time.timeScale = 1f;
            paused = false;
            speed = 1f;
            resumeSpeed = 1f;
            selectedMapCountry = iso3;
            panelOffset = 0;
            panelMode = string.Empty;
            panelFilter = string.Empty;
            panelOpen = false;
            inspectorText = "Выберите страну на карте или откройте один из контуров управления.";
            int seed = 20261226 + StableSeed(iso3);
            engine.StartNew(iso3, seed, difficulty.Id);
            honors.StartNew(iso3, 1);
            international.StartNew(iso3, seed);
            // Do not call adapter.StartNew here: it intentionally restarts its Core with Normal.
            // Attach a fresh Intelligence state to the already authoritative difficulty-aware Core instead.
            intelligence = new IntelligenceCampaignAdapter(engine, international);
            intelligence.Engine.StartNew(iso3, seed);
            orbital.StartNew(iso3, seed);
            intelligenceDomain = "ECONOMY";
            intelligenceIncidentId = string.Empty;
            intelligenceVisitId = string.Empty;
            extensionSave = CampaignExtensionSaveService.NewDefaults(iso3);
            extensionSave.DifficultyId = difficulty.Id.ToString();
            lastAutosaveAct = 1;
            campaignMode = true;
            worldMap.SetSelectedCountry(iso3);
            worldMap.SetOperationalMode(true);
            livingWorld.SetMonth(1);
            livingWorld.SetVisible(true);
            statusText = "Вектор выбран: " + CountryCatalog.Get(iso3).DisplayName + ". Уровень: " + difficulty.DisplayName + ". Первый акт начался.";
            PresentCampaign();
        }

        private void Restart()
        {
            string iso3 = engine.State != null ? engine.State.PlayerIso3 : "RUS";
            DifficultyDefinition difficulty;
            string difficultyId = engine.State != null ? engine.State.DifficultyId : extensionSave.DifficultyId;
            if (!DifficultyCatalog.TryGet(difficultyId, out difficulty)) difficulty = selectedDifficulty ?? DifficultyCatalog.Default;
            effects.ClearAll();
            StartCampaign(iso3, difficulty);
        }

        private static string FormatDelta(int value)
        {
            return value > 0 ? "+" + value : value.ToString();
        }

        private void NextMonth()
        {
            if (engine.State == null || paused || engine.State.IsFinished) return;
            if (engine.State.PendingEventIds.Count > 0)
            {
                statusText = "Сначала завершите текущее событие.";
                PresentCampaign();
                return;
            }
            int previousAct = engine.State.Act;
            // Close optional modules in a fixed order: Intelligence → International → Orbital → Core.
            // The stable month command lets a failed Core-delta application retry without advancing Intelligence twice.
            if (intelligence != null && intelligence.State != null && !intelligence.State.isCompleted)
            {
                string intelligenceCommandId = "intel-month:" + engine.State.PlayerIso3 + ":" + engine.State.Month;
                IntelligenceActionResult intelligenceMonth = intelligence.AdvanceMonth(intelligenceCommandId, extensionSave, international);
                if (intelligenceMonth == null || !intelligenceMonth.accepted)
                {
                    statusText = "Разведка не завершила месяц: " + JoinIntelligenceReasons(intelligenceMonth, intelligence.LastError);
                    RefreshHud();
                    return;
                }
                if (HasIntelligenceIntegrationError(intelligenceMonth))
                {
                    statusText = "Месяц разведки рассчитан, но проверенные эффекты Core не завершены. Повторите переход или загрузите согласованный снимок: " +
                        JoinIntelligenceReasons(intelligenceMonth, intelligence.LastError);
                    RefreshHud();
                    return;
                }
            }
            else extensionSave.SharedActionPointsRemaining = 3;

            // AdvanceMonth performs safe free responses inside International, so zero AP cannot soft-lock it.
            if (international != null && international.State != null && !international.State.isCompleted)
            {
                InternationalActionResult internationalMonth = international.AdvanceMonth();
                ApplyInternationalEffects(internationalMonth);
            }
            if (international != null && international.State != null)
            {
                extensionSave.SharedActionPointsRemaining = Math.Max(0, Math.Min(extensionSave.SharedActionPointsRemaining, international.State.actionPointsRemaining));
                international.State.actionPointsRemaining = extensionSave.SharedActionPointsRemaining;
            }
            if (orbital != null && orbital.State != null && !orbital.State.IsFinished)
            {
                OrbitalFactionState before = orbital.State.GetFaction(orbital.State.PlayerIso3);
                double scienceBefore = before.Science;
                double prestigeBefore = before.Prestige;
                double developmentBefore = before.Moon.DevelopmentRp;
                double stabilityBefore = before.Stability;
                double legitimacyBefore = before.Legitimacy;
                int testsBefore = before.Moon.Tests;
                int tensionBefore = orbital.State.Tension;
                OrbitalMonthReport orbitalMonth = orbital.AdvanceMonth();
                ApplyOrbitalCoreEffects(orbitalMonth.Month, scienceBefore, prestigeBefore, developmentBefore,
                    stabilityBefore, legitimacyBefore, testsBefore, tensionBefore);
            }
            if (engine.AdvanceMonth(out string reason))
            {
                if (honors.State != null) honors.SetCurrentMonth(engine.State.Month, out _);
                GenerateMonthNominations(engine.State.Month);
                if (engine.State.Act != previousAct && !string.IsNullOrEmpty(engine.AutoSaveSlot))
                {
                    CaptureExtensionSave();
                    if (!CampaignExtensionSaveService.Save(engine.AutoSaveSlot, extensionSave, out string autosaveReason))
                        statusText = "Акт продолжается, но единый автосейв не записан: " + autosaveReason;
                }
            }
            else statusText = reason;
            StartCoroutine(PresentNextFrame());
        }

        private void OnChoice(string choiceId)
        {
            if (paused) return;
            if (panelMode == "difficulty" && choiceId.StartsWith("difficulty_", StringComparison.Ordinal))
            {
                DifficultyDefinition difficulty;
                if (DifficultyCatalog.TryGet(choiceId.Substring(11), out difficulty))
                    StartCampaign(pendingCountryIso3, difficulty);
                return;
            }
            if (choiceId == "__more")
            {
                panelOffset += 2;
                ReopenCurrentPanel();
                return;
            }
            string reason = string.Empty;
            bool success = false;
            switch (panelMode)
            {
                case "core":
                    success = engine.ApplyChoice(choiceId, out reason);
                    if (success) GenerateIncidentNomination();
                    break;
                case "economy":
                    success = choiceId == "emergency_reserve"
                        ? engine.UseEmergencyReserve(out reason)
                        : engine.PerformEconomicAction(choiceId, out reason);
                    break;
                case "honors":
                    HandleHonorChoice(choiceId);
                    return;
                case "diplomacy":
                    if (choiceId == "negotiate") success = engine.Negotiate(selectedMapCountry, out reason);
                    else if (choiceId == "trade_on") success = engine.SetTradeRestriction(selectedMapCountry, true, out reason);
                    else if (choiceId == "trade_off") success = engine.SetTradeRestriction(selectedMapCountry, false, out reason);
                    break;
                case "international":
                    HandleInternationalChoice(choiceId);
                    return;
                case "intelligence":
                    HandleIntelligenceChoice(choiceId);
                    return;
                case "space":
                    if (choiceId == "launch") success = engine.LaunchLunarMission(out reason);
                    else if (choiceId == "space") success = engine.PerformEconomicAction("space", out reason);
                    break;
                case "orbital":
                    HandleOrbitalChoice(choiceId);
                    return;
            }
            statusText = success && !string.IsNullOrEmpty(reason) ? reason : success ? "Решение принято." : string.IsNullOrEmpty(reason) ? engine.LastError : reason;
            panelOffset = 0;
            StartCoroutine(PresentNextFrame());
        }

        private IEnumerator PresentNextFrame()
        {
            yield return null;
            PresentCampaign();
        }

        private void PresentCampaign()
        {
            if (engine.State == null) return;
            if (engine.State.IsFinished)
            {
                campaignMode = false;
                panelOpen = false;
                panelMode = string.Empty;
                effects.ClearAll();
                worldMap.SetOperationalMode(false);
                livingWorld.SetVisible(false);
                ui.ShowResults(BuildResults(engine.State));
                return;
            }
            RefreshHud();
            if (engine.TryGetCurrentEvent(out EventDefinition current))
            {
                ShowCoreEvent(current);
                return;
            }
            panelOpen = false;
            panelMode = string.Empty;
            ui.HideEvent();
        }

        private void ShowCoreEvent(EventDefinition definition)
        {
            panelMode = "core";
            var choices = new List<ChoiceViewData>();
            foreach (ChoiceDefinition choice in definition.Choices)
            {
                string reason = engine.GetChoiceUnavailableReason(choice.Id);
                choices.Add(new ChoiceViewData
                {
                    Id = choice.Id,
                    Title = choice.Text,
                    Description = engine.GetChoicePreview(choice),
                    Effects = string.IsNullOrEmpty(reason) ? "Решение изменит ход альтернативной истории." : reason,
                    IsEnabled = string.IsNullOrEmpty(reason)
                });
            }
            ShowPaged(new EventViewData
            {
                Kind = EventKind(definition.Id), Title = definition.Title, Body = definition.Body,
                Context = "Акт " + definition.Act + " · решение сохраняется в истории кампании.",
                Choices = choices.ToArray(), AllowDismiss = false
            }, choices);
        }

        private void ShowEconomy(string filter)
        {
            if (!CanOpenPanel()) return;
            panelMode = "economy";
            panelFilter = filter;
            var choices = new List<ChoiceViewData>();
            if (string.IsNullOrEmpty(filter))
            {
                int reserve = engine.State.EmergencyReserveRemaining;
                bool reserveAvailable = reserve > 0 && engine.State.GetPlayer().Treasury < 100;
                choices.Add(new ChoiceViewData
                {
                    Id = "emergency_reserve", Title = "Использовать аварийный резерв",
                    Description = "Однократно пополнить казну на " + Math.Min(reserve, 100 - engine.State.GetPlayer().Treasury) + ". Остаток после использования: 0.",
                    Effects = reserveAvailable ? "Не расходует экономическое действие месяца и не восстанавливается." : reserve <= 0 ? "Резерв уже израсходован." : "Казна уже заполнена; резерв сохранён.",
                    IsEnabled = reserveAvailable
                });
            }
            foreach (ActionDefinition action in engine.GetEconomicActions())
            {
                if (filter == "research" && action.Id != "research" && action.Id != "space") continue;
                bool available = engine.CanAfford(action.Id, out string reason);
                choices.Add(new ChoiceViewData
                {
                    Id = action.Id, Title = action.Title, Description = action.Description,
                    Effects = available ? "Одно экономическое действие в текущем месяце." : reason, IsEnabled = available
                });
            }
            ShowPaged(new EventViewData
            {
                Kind = filter == "research" ? EventViewKind.Research : EventViewKind.Generic,
                Title = filter == "research" ? "Научно-технический контур" : "Экономические решения",
                Body = "Решения расходуют игровой бюджет и изменяют взаимосвязанные индексы. Доход начисляется при смене месяца.",
                Context = "Можно открыть все варианты кнопкой «Далее», если их больше двух.",
                Choices = choices.ToArray(), AllowDismiss = true
            }, choices);
        }

        private void ShowDiplomacy()
        {
            if (!CanOpenPanel()) return;
            EnsureForeignTarget();
            CountryState target = engine.State.GetCountry(selectedMapCountry);
            if (target == null)
            {
                statusText = "Выберите на карте одну из семи других исследованных стран.";
                RefreshHud();
                return;
            }
            CountryState player = engine.State.GetPlayer();
            bool restricted = player.HasTradeRestriction(target.Iso3);
            panelMode = "diplomacy";
            var choices = new List<ChoiceViewData>
            {
                new ChoiceViewData { Id = "negotiate", Title = "Технологические переговоры: " + target.DisplayName,
                    Description = "Бюджет −4, отношения +12, влияние +3, исследования +2.", Effects = "Договор учитывается в страновых целях.", IsEnabled = true },
                new ChoiceViewData { Id = restricted ? "trade_off" : "trade_on", Title = restricted ? "Снять торговое ограничение" : "Ввести торговое ограничение",
                    Description = restricted ? "Отношения +6, напряжение −3." : "Бюджет −3 сейчас и −3 позже, отношения −18, напряжение +6.",
                    Effects = "Экономическая война имеет отложенную цену.", IsEnabled = true }
            };
            panelOpen = true;
            ui.ShowEvent(new EventViewData
            {
                Kind = EventViewKind.Diplomacy, Title = "Дипломатия: " + target.DisplayName,
                Body = "Отношения: " + player.GetRelation(target.Iso3) + ". Выберите конкретное действие или вернитесь на карту.",
                Context = "Международные организации, саммиты и визиты подключаются отдельным правовым слоем.",
                Choices = choices.ToArray(), AllowDismiss = true
            });
        }

        private void ShowMilitary()
        {
            if (!CanOpenPanel()) return;
            if (engine.TryGetCurrentEvent(out EventDefinition current) &&
                (current.Id == "evt_act06_incident" || current.Id == "evt_act06_resolution"))
            {
                ShowCoreEvent(current);
                return;
            }
            panelMode = "military";
            panelOpen = true;
            ui.ShowEvent(new EventViewData
            {
                Kind = EventViewKind.Military, Title = "Стратегическое сдерживание",
                Body = "Сдерживание: " + engine.State.GetPlayer().Defense + ". Военные решения появляются как последствия сценария; свободное уничтожение стран не является целью среза.",
                Context = "Ограниченный инцидент акта 6 визуализируется самолётами, наземной техникой, ракетами и взрывами.",
                Choices = Array.Empty<ChoiceViewData>(), AllowDismiss = true
            });
        }

        private void ShowSpace()
        {
            if (!CanOpenPanel()) return;
            MissionResult preview = engine.GetLunarMissionPreview();
            bool canLaunch = engine.CanLaunchLunarMission(out string launchReason);
            bool canInvest = engine.CanAfford("space", out string investReason);
            panelMode = "space";
            var choices = new List<ChoiceViewData>
            {
                new ChoiceViewData { Id = "space", Title = "Инвестировать в лунную программу",
                    Description = "Готовность +9, национальная программа +9, исследования +2, бюджет −10.",
                    Effects = canInvest ? "Экономическое действие текущего месяца." : investReason, IsEnabled = canInvest },
                new ChoiceViewData { Id = "launch", Title = "Запустить «Точку Рассвета»",
                    Description = "Архитектура: " + preview.Architecture + ". Прогнозируемая надёжность: " + preview.Reliability + "%.",
                    Effects = canLaunch ? "Запуск завершит лунный срез победой или поражением." : launchReason, IsEnabled = canLaunch }
            };
            panelOpen = true;
            ui.ShowEvent(new EventViewData
            {
                Kind = EventViewKind.Space, Title = "Космический контур: Луна",
                Body = "Готовность " + engine.State.LunarReadiness + "/100. Лунный акт открывается с месяца 22; далее в полной кампании — Марс, Титан и Европа.",
                Context = "ИИ, промышленность, торговля и глобальная напряжение влияют на надёжность запуска.",
                Choices = choices.ToArray(), AllowDismiss = true
            });
        }

        private void ShowOrbital()
        {
            if (!CanOpenPanel()) return;
            panelMode = "orbital";
            OrbitalFactionState faction = orbital.State.GetFaction(orbital.State.PlayerIso3);
            OrbitalAsteroidState asteroid = orbital.State.GetAsteroid(OrbitalRules.AsteroidId);
            IReadOnlyList<OrbitalActionDefinition> actions = orbital.GetActions();
            var choices = new List<ChoiceViewData>();
            AddOrbitalChoice(choices, actions, "develop_program", "moon", null, "Развить национальную программу");
            AddOrbitalChoice(choices, actions, "research_track", "reliability", null, "Исследование: надёжность");
            AddOrbitalChoice(choices, actions, "research_track", "science_instruments", null, "Исследование: научные приборы");
            AddOrbitalChoice(choices, actions, "independent_test", null, null, "Независимое испытание");
            AddOrbitalChoice(choices, actions, "produce_launch_vehicle", null, null, "Произвести носитель");
            AddOrbitalChoice(choices, actions, "build_space_asset", "earth_observation", "leo", "Построить спутник наблюдения Земли");
            AddOrbitalChoice(choices, actions, "build_space_asset", "tracking", "geo", "Построить геостационарный трекинговый актив");
            for (int i = 0; i < orbital.State.Assets.Count; i++)
            {
                OrbitalAssetState asset = orbital.State.Assets[i];
                if (asset.OwnerId == orbital.State.PlayerIso3 && asset.Status == "ready")
                    AddOrbitalChoice(choices, actions, "launch_space_asset", asset.Id, null, "Вывести актив: " + asset.ClassId);
            }
            AddOrbitalChoice(choices, actions, "request_observatory_time", "hubble", null, "Запросить время Hubble");
            AddOrbitalChoice(choices, actions, "request_observatory_time", "jwst", null, "Запросить время JWST");
            AddOrbitalChoice(choices, actions, "build_ground_observatory", null, "tracking", "Построить наземную обсерваторию");
            AddOrbitalChoice(choices, actions, "survey_asteroids", OrbitalRules.AsteroidId, null, "Поиск и обзор астероидов");
            AddOrbitalChoice(choices, actions, "characterize_asteroid", OrbitalRules.AsteroidId, null, "Уточнить характеристики SV-26A");
            AddOrbitalChoice(choices, actions, "decide_asteroid", OrbitalRules.AsteroidId, "coordinate", "Международная координация по SV-26A");
            AddOrbitalChoice(choices, actions, "decide_asteroid", OrbitalRules.AsteroidId, "decline", "Безопасно отложить решение по SV-26A");
            AddOrbitalChoice(choices, actions, "debris_remediation", "leo", null, "Очистка орбитального мусора LEO");
            AddOrbitalChoice(choices, actions, "coordinate_catalog", null, null, "Скоординировать каталог орбитальных объектов");
            AddOrbitalChoice(choices, actions, "open_catalog", null, null, "Открыть национальный каталог");
            AddOrbitalChoice(choices, actions, "counterspace_posture", null, null, "Недеструктивная противоспутниковая готовность");
            AddOrbitalChoice(choices, actions, "destructive_counterspace", "leo", null, "Абстрактное ASAT-воздействие в LEO");
            AddOrbitalChoice(choices, actions, "pass", null, null, "Пропустить орбитальные директивы");
            ShowPaged(new EventViewData
            {
                Kind = EventViewKind.Space,
                Title = "Orbital Frontier · месяц " + orbital.State.Month,
                Body = "CU " + faction.TreasuryCu.ToString("0.#") + " · директивы " + faction.DirectivesRemaining +
                    "/3 · разработка " + faction.Moon.DevelopmentRp.ToString("0.#") + "/" + faction.Moon.DevelopmentRequiredRp.ToString("0.#") +
                    " · носители " + faction.Moon.LaunchVehicleInventory + ".",
                Context = "SV-26A: " + (asteroid == null ? "нет данных" : asteroid.Status) +
                    ". Слои и мусор — игровые группы, не эфемериды. Основной лунный запуск остаётся в панели «КОСМ»; здесь формируется его инфраструктурная поддержка.",
                Choices = choices.ToArray(), AllowDismiss = true
            }, choices);
        }

        private static void AddOrbitalChoice(List<ChoiceViewData> choices, IReadOnlyList<OrbitalActionDefinition> actions,
            string actionId, string targetId, string option, string title)
        {
            for (int i = 0; i < actions.Count; i++)
            {
                OrbitalActionDefinition action = actions[i];
                if (action.ActionId != actionId) continue;
                choices.Add(new ChoiceViewData
                {
                    Id = "orbital:" + actionId + ":" + (targetId ?? string.Empty) + ":" + (option ?? string.Empty),
                    Title = title,
                    Description = action.Description,
                    Effects = action.IsAvailable ? "Директивы −" + action.DirectiveCost + " · резерв CU " + action.CuCost.ToString("0.#") + "." : action.BlockingReason,
                    IsEnabled = action.IsAvailable
                });
                return;
            }
        }

        private void HandleOrbitalChoice(string choiceId)
        {
            string[] parts = choiceId.Split(':');
            if (parts.Length != 4 || parts[0] != "orbital") return;
            OrbitalActionResult result = orbital.ExecuteAction(parts[1],
                string.IsNullOrEmpty(parts[2]) ? null : parts[2], string.IsNullOrEmpty(parts[3]) ? null : parts[3]);
            statusText = result.Accepted ? "Орбитальная команда принята и будет разрешена при смене месяца. " + result.Reason : result.Reason;
            panelOffset = 0;
            ShowOrbital();
        }

        private void ApplyOrbitalCoreEffects(int month, double scienceBefore, double prestigeBefore, double developmentBefore,
            double stabilityBefore, double legitimacyBefore, int testsBefore, int tensionBefore)
        {
            OrbitalFactionState after = orbital.State.GetFaction(orbital.State.PlayerIso3);
            string key = "orbital:month:" + month;
            ApplyOrbitalDelta(key, "country.research", (int)Math.Floor(after.Science - scienceBefore));
            ApplyOrbitalDelta(key, "country.influence", (int)Math.Floor(after.Prestige - prestigeBefore));
            ApplyOrbitalDelta(key, "run.lunar_readiness", (int)Math.Floor((after.Moon.DevelopmentRp - developmentBefore) / 12.0) +
                Math.Max(0, after.Moon.Tests - testsBefore));
            ApplyOrbitalDelta(key, "country.cohesion", (int)Math.Round((after.Stability - stabilityBefore) * 100.0));
            ApplyOrbitalDelta(key, "country.legitimacy", (int)Math.Round((after.Legitimacy - legitimacyBefore) * 100.0));
            ApplyOrbitalDelta(key, "run.global_tension", orbital.State.Tension - tensionBefore);
        }

        private void ApplyOrbitalDelta(string key, string target, int value)
        {
            value = Math.Max(-20, Math.Min(20, value));
            if (value == 0) return;
            string actionKey = key + ":" + target;
            if (extensionSave.AppliedModuleActionIds.Contains(actionKey)) return;
            string reason;
            if (engine.ApplyModuleDelta("orbital", key, target, value, out reason))
                extensionSave.AppliedModuleActionIds.Add(actionKey);
            else statusText = reason;
        }

        private void ShowIntelligence()
        {
            if (!CanOpenPanel()) return;
            if (intelligence == null || intelligence.State == null || international == null || international.State == null)
            {
                statusText = "Контур разведки ещё не инициализирован.";
                RefreshHud();
                return;
            }
            panelMode = "intelligence";
            EnsureForeignTarget();
            EnsureIntelligenceContext();
            List<AvailableIntelligenceAction> actions = intelligence.GetAvailableActions(extensionSave, international);
            var choices = new List<ChoiceViewData>
            {
                new ChoiceViewData
                {
                    Id = "intel_target", Title = "Объект: " + selectedMapCountry,
                    Description = "Переключить исследованную иностранную цель. Точные чужие показатели не раскрываются.",
                    Effects = "Выбор цели не тратит AP и не запускает операцию.", IsEnabled = true
                },
                new ChoiceViewData
                {
                    Id = "intel_domain", Title = "Домен: " + IntelligenceDomainTitle(intelligenceDomain),
                    Description = "Экономика, армия, ИИ, космос или дипломатия; для защиты доступны только разрешённые домены.",
                    Effects = "Переключение не меняет состояние и не делает бросков.", IsEnabled = true
                }
            };
            if (intelligence.State.incidents.Count > 1)
                choices.Add(new ChoiceViewData { Id = "intel_incident", Title = "Выбрать инцидент", Description = "Текущий ID: " + (string.IsNullOrEmpty(intelligenceIncidentId) ? "не выбран" : intelligenceIncidentId), Effects = "Все инциденты и атрибуция — вымышленная альтернативная история.", IsEnabled = true });
            if (CountOwnVisits() > 1)
                choices.Add(new ChoiceViewData { Id = "intel_visit", Title = "Выбрать визит", Description = "Текущий ID: " + (string.IsNullOrEmpty(intelligenceVisitId) ? "не выбран" : intelligenceVisitId), Effects = "Оценка охраны не заменяет юридическое решение International.", IsEnabled = true });

            for (int i = 0; i < actions.Count; i++)
            {
                AvailableIntelligenceAction action = actions[i];
                IntelligenceActionSelection selection = BuildIntelligenceSelection(action, null);
                bool contextReady = IntelligenceContextReady(action.actionId, selection);
                string reasons = action.reasonCodes == null ? string.Empty : string.Join(", ", action.reasonCodes.ToArray());
                string risk = action.riskPreview == null ? string.Empty : " Риск раскрытия " + action.riskPreview.exposureLow + "–" + action.riskPreview.exposureHigh + "%.";
                choices.Add(new ChoiceViewData
                {
                    Id = "intel:" + i,
                    Title = IntelligenceActionTitle(action.actionId),
                    Description = "AP " + action.costAP + " · бюджет " + action.costTreasury + " · срок " + action.durationMonths + " мес." + risk,
                    Effects = contextReady ? (string.IsNullOrEmpty(reasons) ? "Команда будет проверена с текущими целью, доменом и общим бюджетом." : reasons) : "Сначала выберите существующий визит, инцидент или допустимый контекст.",
                    IsEnabled = action.available && contextReady && action.costAP <= extensionSave.SharedActionPointsRemaining && action.costTreasury <= engine.State.GetPlayer().Treasury
                });
            }

            string ownActor = "actor:" + engine.State.PlayerIso3;
            for (int i = 0; i < intelligence.State.operations.Count; i++)
            {
                IntelOperation operation = intelligence.State.operations[i];
                if (operation == null || operation.actorId != ownActor || operation.IsTerminal() || operation.state == OperationStates.Resolving) continue;
                choices.Add(new ChoiceViewData
                {
                    Id = "intel_cancel:" + operation.operationId,
                    Title = "Отменить " + operation.operationId,
                    Description = operation.type + " · " + operation.domain + " · состояние " + operation.state + ".",
                    Effects = operation.state == OperationStates.Queued ? "Полный возврат зарезервированных AP и бюджета." : "Активная операция отменяется без возврата.",
                    IsEnabled = true
                });
            }

            CountrySecurityState security = null;
            for (int i = 0; i < intelligence.State.countries.Count; i++)
                if (intelligence.State.countries[i].iso3 == engine.State.PlayerIso3) security = intelligence.State.countries[i];
            string securityText = security == null ? "Профиль безопасности недоступен." :
                "Контрразведка " + security.counterintelligence + " · охрана " + security.protectiveSecurity + " · координация " + security.interagencyCoordination +
                " · правовой надзор " + security.legalOversight + ".";
            ShowPaged(new EventViewData
            {
                Kind = EventViewKind.Research,
                Title = "Разведка, контрразведка и охрана · месяц " + intelligence.State.month,
                Body = securityText + " Общие AP: " + extensionSave.SharedActionPointsRemaining + "/3. Операций в работе: " + intelligence.State.operations.Count + ".",
                Context = "Все рейтинги — GAME, не оценка реальных служб. Результаты содержат диапазоны и неопределённость; юридический мандат проверяется до авторизованного сбора. Публичный аудит отключён до checked Core flag API.",
                Choices = choices.ToArray(), AllowDismiss = true
            }, choices);
        }

        private void HandleIntelligenceChoice(string choiceId)
        {
            if (choiceId == "intel_target")
            {
                int index = 0;
                for (int i = 0; i < CountryCatalog.All.Count; i++) if (CountryCatalog.All[i].Iso3 == selectedMapCountry) index = i;
                for (int step = 1; step <= CountryCatalog.All.Count; step++)
                {
                    string candidate = CountryCatalog.All[(index + step) % CountryCatalog.All.Count].Iso3;
                    if (candidate == engine.State.PlayerIso3) continue;
                    selectedMapCountry = candidate;
                    break;
                }
                ShowIntelligence();
                return;
            }
            if (choiceId == "intel_domain")
            {
                int index = Array.IndexOf(IntelligenceIds.Domains, intelligenceDomain);
                intelligenceDomain = IntelligenceIds.Domains[(index + 1 + IntelligenceIds.Domains.Length) % IntelligenceIds.Domains.Length];
                ShowIntelligence();
                return;
            }
            if (choiceId == "intel_incident")
            {
                CycleIntelligenceIncident();
                ShowIntelligence();
                return;
            }
            if (choiceId == "intel_visit")
            {
                CycleIntelligenceVisit();
                ShowIntelligence();
                return;
            }

            IntelligenceActionSelection selection = null;
            if (choiceId.StartsWith("intel_cancel:", StringComparison.Ordinal))
            {
                string operationId = choiceId.Substring(13);
                var cancel = new AvailableIntelligenceAction { actionId = IntelligenceActions.CancelOperation, available = true };
                selection = BuildIntelligenceSelection(cancel, operationId);
            }
            else if (choiceId.StartsWith("intel:", StringComparison.Ordinal))
            {
                int actionIndex;
                if (!int.TryParse(choiceId.Substring(6), out actionIndex)) return;
                List<AvailableIntelligenceAction> actions = intelligence.GetAvailableActions(extensionSave, international);
                if (actionIndex < 0 || actionIndex >= actions.Count) return;
                if (!actions[actionIndex].available)
                {
                    List<string> unavailableReasons = actions[actionIndex].reasonCodes;
                    statusText = "Действие недоступно: " + (unavailableReasons == null || unavailableReasons.Count == 0
                        ? "причина не указана" : string.Join(", ", unavailableReasons.ToArray()));
                    ShowIntelligence();
                    return;
                }
                selection = BuildIntelligenceSelection(actions[actionIndex], null);
            }
            if (selection == null || !IntelligenceContextReady(selection.action.actionId, selection))
            {
                statusText = "Не выбран допустимый контекст операции.";
                ShowIntelligence();
                return;
            }

            IntelligenceActionResult result = intelligence.Execute(selection, extensionSave, international);
            statusText = result == null
                ? "Команда разведки отклонена: " + intelligence.LastError
                : (result.accepted ? "Команда принята: " : "Команда отклонена: ") + JoinIntelligenceReasons(result, intelligence.LastError);
            panelOffset = 0;
            StartCoroutine(PresentNextFrame());
        }

        private IntelligenceActionSelection BuildIntelligenceSelection(AvailableIntelligenceAction action, string cancelOperationId)
        {
            var selection = new IntelligenceActionSelection { action = action };
            if (action == null) return selection;
            string actionId = action.actionId;
            if (action.domains != null && action.domains.Count > 0 && !action.domains.Contains(intelligenceDomain))
                selection.domain = action.domains[0];
            else selection.domain = intelligenceDomain;
            if (actionId == IntelligenceActions.OsintReview || actionId == IntelligenceActions.LiaisonRequest ||
                actionId == IntelligenceActions.AuthorizedCollection || actionId == IntelligenceActions.VerifySource ||
                actionId == IntelligenceActions.ContinuePublicChannel)
                selection.targetId = "actor:" + selectedMapCountry;
            if (actionId == IntelligenceActions.SecurityAudit || actionId == IntelligenceActions.ProtectProgram)
                selection.targetId = "actor:" + engine.State.PlayerIso3;
            if (actionId == IntelligenceActions.ContainCompromise || actionId == IntelligenceActions.DiscloseIncident ||
                actionId == IntelligenceActions.AttributionCorrection || actionId == IntelligenceActions.VerifySource)
                selection.incidentId = intelligenceIncidentId;
            if (actionId == IntelligenceActions.AssessVisit || actionId == IntelligenceActions.CoordinateProtection || actionId == IntelligenceActions.Reassess)
            {
                selection.visitId = intelligenceVisitId;
                selection.domain = "DIPLOMACY";
            }
            if (actionId == IntelligenceActions.CancelOperation) selection.operationId = cancelOperationId;
            if (actionId == IntelligenceActions.DiscloseIncident) selection.explicitDecision = true;
            return selection;
        }

        private bool IntelligenceContextReady(string actionId, IntelligenceActionSelection selection)
        {
            if (selection == null) return false;
            if ((actionId == IntelligenceActions.ContainCompromise || actionId == IntelligenceActions.DiscloseIncident ||
                actionId == IntelligenceActions.AttributionCorrection) && string.IsNullOrEmpty(selection.incidentId)) return false;
            if ((actionId == IntelligenceActions.AssessVisit || actionId == IntelligenceActions.CoordinateProtection ||
                actionId == IntelligenceActions.Reassess) && string.IsNullOrEmpty(selection.visitId)) return false;
            if (actionId == IntelligenceActions.CancelOperation && string.IsNullOrEmpty(selection.operationId)) return false;
            return true;
        }

        private void EnsureIntelligenceContext()
        {
            if (Array.IndexOf(IntelligenceIds.Domains, intelligenceDomain) < 0) intelligenceDomain = "ECONOMY";
            string own = "actor:" + engine.State.PlayerIso3;
            bool incidentFound = false;
            string firstIncident = string.Empty;
            for (int i = 0; i < intelligence.State.incidents.Count; i++)
            {
                Incident incident = intelligence.State.incidents[i];
                if (incident == null || incident.ownerId != own) continue;
                if (string.IsNullOrEmpty(firstIncident)) firstIncident = incident.incidentId;
                if (incident.incidentId == intelligenceIncidentId) incidentFound = true;
            }
            if (!incidentFound) intelligenceIncidentId = firstIncident;

            bool visitFound = false;
            string firstVisit = string.Empty;
            for (int i = 0; i < international.State.visits.Count; i++)
            {
                VisitPlanState visit = international.State.visits[i];
                if (visit == null || visit.travelerId != "leader:" + engine.State.PlayerIso3) continue;
                if (string.IsNullOrEmpty(firstVisit)) firstVisit = visit.visitId;
                if (visit.visitId == intelligenceVisitId) visitFound = true;
            }
            if (!visitFound) intelligenceVisitId = firstVisit;
        }

        private int CountOwnVisits()
        {
            int count = 0;
            string leader = "leader:" + engine.State.PlayerIso3;
            for (int i = 0; i < international.State.visits.Count; i++)
                if (international.State.visits[i] != null && international.State.visits[i].travelerId == leader) count++;
            return count;
        }

        private void CycleIntelligenceIncident()
        {
            string own = "actor:" + engine.State.PlayerIso3;
            bool selectNext = string.IsNullOrEmpty(intelligenceIncidentId);
            string first = string.Empty;
            for (int i = 0; i < intelligence.State.incidents.Count; i++)
            {
                Incident incident = intelligence.State.incidents[i];
                if (incident == null || incident.ownerId != own) continue;
                if (string.IsNullOrEmpty(first)) first = incident.incidentId;
                if (selectNext)
                {
                    intelligenceIncidentId = incident.incidentId;
                    return;
                }
                if (incident.incidentId == intelligenceIncidentId) selectNext = true;
            }
            intelligenceIncidentId = first;
        }

        private void CycleIntelligenceVisit()
        {
            string leader = "leader:" + engine.State.PlayerIso3;
            bool selectNext = string.IsNullOrEmpty(intelligenceVisitId);
            string first = string.Empty;
            for (int i = 0; i < international.State.visits.Count; i++)
            {
                VisitPlanState visit = international.State.visits[i];
                if (visit == null || visit.travelerId != leader) continue;
                if (string.IsNullOrEmpty(first)) first = visit.visitId;
                if (selectNext)
                {
                    intelligenceVisitId = visit.visitId;
                    return;
                }
                if (visit.visitId == intelligenceVisitId) selectNext = true;
            }
            intelligenceVisitId = first;
        }

        private static bool HasIntelligenceIntegrationError(IntelligenceActionResult result)
        {
            return result != null && result.reasonCodes != null &&
                (result.reasonCodes.Contains("CORE_EFFECT_APPLICATION_FAILED") || result.reasonCodes.Contains("TREASURY_SYNC_FAILED"));
        }

        private static string JoinIntelligenceReasons(IntelligenceActionResult result, string fallback)
        {
            if (result != null && result.reasonCodes != null && result.reasonCodes.Count > 0)
                return string.Join(", ", result.reasonCodes.ToArray());
            return string.IsNullOrEmpty(fallback) ? "Причина не указана." : fallback;
        }

        private static string IntelligenceDomainTitle(string domain)
        {
            switch (domain)
            {
                case "ECONOMY": return "экономика";
                case "MILITARY": return "армия";
                case "AI": return "ИИ";
                case "SPACE": return "космос";
                case "DIPLOMACY": return "дипломатия";
                default: return "не выбран";
            }
        }

        private static string IntelligenceActionTitle(string actionId)
        {
            switch (actionId)
            {
                case IntelligenceActions.OsintReview: return "Открытый аналитический обзор";
                case IntelligenceActions.LiaisonRequest: return "Запрос через официальный канал";
                case IntelligenceActions.AuthorizedCollection: return "Авторизованный сбор сведений";
                case IntelligenceActions.VerifySource: return "Проверить источник";
                case IntelligenceActions.SecurityAudit: return "Аудит контрразведки";
                case IntelligenceActions.ProtectProgram: return "Усилить охрану программы";
                case IntelligenceActions.ContainCompromise: return "Сдержать компрометацию";
                case IntelligenceActions.AssessVisit: return "Оценить безопасность визита";
                case IntelligenceActions.CoordinateProtection: return "Скоординировать охрану визита";
                case IntelligenceActions.Reassess: return "Повторно оценить визит";
                case IntelligenceActions.ContinuePublicChannel: return "Продолжить публичный канал";
                case IntelligenceActions.DiscloseIncident: return "Раскрыть подтверждённый инцидент";
                case IntelligenceActions.AttributionCorrection: return "Исправить ошибочную атрибуцию";
                default: return actionId;
            }
        }

        private void ShowInternational()
        {
            if (!CanOpenPanel()) return;
            panelMode = "international";
            List<AvailableActionDto> actions = international.GetAvailableActions();
            List<OrganizationDto> organizations = international.GetOrganizations();
            int memberships = 0;
            int voting = 0;
            for (int i = 0; i < organizations.Count; i++)
            {
                if (organizations[i].isMember) memberships++;
                if (organizations[i].canVote) voting++;
            }
            var choices = new List<ChoiceViewData>();
            for (int i = 0; i < actions.Count; i++)
            {
                AvailableActionDto action = actions[i];
                choices.Add(new ChoiceViewData
                {
                    Id = "intl:" + action.actionId + ":" + action.targetId,
                    Title = action.Title,
                    Description = action.Description,
                    Effects = (action.mandatory ? "Обязательный безопасный ответ. " : string.Empty) +
                        (action.costAp == 0 ? "Без AP." : "Общий запас: −" + action.costAp + " AP.") +
                        (action.costAp <= extensionSave.SharedActionPointsRemaining ? string.Empty : " Недостаточно общих AP."),
                    IsEnabled = action.costAp <= extensionSave.SharedActionPointsRemaining
                });
            }
            ShowPaged(new EventViewData
            {
                Kind = EventViewKind.Diplomacy,
                Title = "Международные институты · месяц " + international.State.month,
                Body = "Организаций: " + organizations.Count + "; членств: " + memberships + "; с правом голоса: " + voting +
                    ". Общие AP на месяц: " + extensionSave.SharedActionPointsRemaining + "/3.",
                Context = "ООН не является мировым правительством. МУС и МС разделены. Юрисдикция, ордер и сдача зависят от правовых условий, а не от случайного броска.",
                Choices = choices.ToArray(), AllowDismiss = true
            }, choices);
        }

        private void HandleInternationalChoice(string choiceId)
        {
            if (!choiceId.StartsWith("intl:", StringComparison.Ordinal)) return;
            string payload = choiceId.Substring(5);
            int separator = payload.IndexOf(':');
            if (separator <= 0 || separator >= payload.Length - 1) return;
            string actionId = payload.Substring(0, separator);
            string targetId = payload.Substring(separator + 1);
            int cost = 0;
            List<AvailableActionDto> actions = international.GetAvailableActions();
            bool found = false;
            for (int i = 0; i < actions.Count; i++)
            {
                if (actions[i].actionId != actionId || actions[i].targetId != targetId) continue;
                cost = actions[i].costAp;
                found = true;
                break;
            }
            if (!found)
            {
                statusText = "Это международное действие больше недоступно.";
                ShowInternational();
                return;
            }
            if (cost > extensionSave.SharedActionPointsRemaining)
            {
                statusText = "Недостаточно общих AP.";
                ShowInternational();
                return;
            }

            string reason;
            InternationalActionResult result = international.ExecuteAction(actionId, targetId, out reason);
            if (result != null && result.accepted)
            {
                extensionSave.SharedActionPointsRemaining = Math.Max(0, extensionSave.SharedActionPointsRemaining - cost);
                ApplyInternationalEffects(result);
            }
            statusText = result == null ? reason : result.title + ". " + result.description;
            panelOffset = 0;
            StartCoroutine(PresentNextFrame());
        }

        private void ApplyInternationalEffects(InternationalActionResult result)
        {
            if (result == null || result.effects == null || engine.State == null) return;
            for (int i = 0; i < result.effects.Count; i++)
            {
                GameplayEffect effect = result.effects[i];
                if (effect == null || (!string.IsNullOrEmpty(effect.recipientId) &&
                    !string.Equals(effect.recipientId, engine.State.PlayerIso3, StringComparison.OrdinalIgnoreCase))) continue;
                string key = "international:" + result.nextRevision + ":" + i + ":" + effect.targetId;
                ApplyInternationalDelta(key, "country.treasury", effect.DeltaTreasury);
                ApplyInternationalDelta(key, "country.legitimacy", effect.DeltaLegitimacyDomestic);
                ApplyInternationalDelta(key, "country.legitimacy", effect.DeltaPoliticalCapital);
                ApplyInternationalDelta(key, "country.influence", effect.DeltaLegitimacyInternational);
                ApplyInternationalDelta(key, "country.energy", -effect.DeltaReserveStress);
                ApplyInternationalDelta(key, "run.global_tension", effect.DeltaDiplomaticRisk);
                if (effect.DeltaRelations != 0)
                {
                    string target = CountryCatalog.IsSupported(effect.targetId) && effect.targetId != engine.State.PlayerIso3
                        ? "relations." + effect.targetId : "country.influence";
                    ApplyInternationalDelta(key, target, effect.DeltaRelations);
                }
            }
        }

        private void ApplyInternationalDelta(string key, string target, int value)
        {
            if (value == 0) return;
            string actionKey = key + ":" + target;
            if (extensionSave.AppliedModuleActionIds.Contains(actionKey)) return;
            string reason;
            if (engine.ApplyModuleDelta("international", key, target, value, out reason))
                extensionSave.AppliedModuleActionIds.Add(actionKey);
            else statusText = reason;
        }

        private void ShowHonors()
        {
            if (!CanOpenPanel()) return;
            panelMode = "honors";
            if (honors.State != null) honors.SetCurrentMonth(engine.State.Month, out _);
            List<HeroicActCase> open = honors.GetOpenCases();
            if (open.Count == 0)
            {
                panelOpen = true;
                ui.ShowEvent(new EventViewData
                {
                    Kind = EventViewKind.Generic,
                    Title = "Героические поступки и награды",
                    Body = "Открытых дел нет. Номинации появляются после подтверждённых защитных поступков в кризисах, инцидентах и лунной программе.",
                    Context = "Все люди и события вымышлены. Награда требует добровольного риска, защиты, измеримого результата, соблюдения права и независимых свидетельств.",
                    Choices = Array.Empty<ChoiceViewData>(), AllowDismiss = true
                });
                return;
            }

            HeroicActCase selected = null;
            for (int i = 0; i < open.Count; i++)
                if (open[i].CaseId == selectedHonorCaseId) selected = open[i];
            if (selected == null) selected = open[0];
            selectedHonorCaseId = selected.CaseId;
            HonorsEvaluation evaluation = honors.Evaluate(selected.CaseId);
            var criteria = new StringBuilder();
            for (int i = 0; i < evaluation.Criteria.Count; i++)
            {
                CriterionAssessment criterion = evaluation.Criteria[i];
                criteria.Append(criterion.Status == HonorsCriterionStatuses.Met ? "✓ " : criterion.Status == HonorsCriterionStatuses.Unmet ? "✕ " : "… ")
                    .Append(criterion.Explanation).AppendLine();
            }

            var choices = new List<ChoiceViewData>();
            foreach (HonorsAwardDefinition award in HonorsCatalog.All)
            {
                bool compatible = award.AllowedCategories.Contains(selected.Nomination.Category) && award.AllowedOutcomes.Contains(selected.Nomination.OutcomeKind);
                bool enabled = evaluation.IsEligible && compatible;
                choices.Add(new ChoiceViewData
                {
                    Id = "honor_award:" + award.Id,
                    Title = "Наградить: " + award.Title,
                    Description = "Вымышленная награда уровня " + award.Rank + ". Решение фиксируется с обоснованием и не может быть использовано повторно.",
                    Effects = enabled ? "Все критерии подтверждены; антиабуз-лимиты применяются к фактическому эффекту." : compatible ? "Награждение заблокировано до подтверждения всех критериев." : "Награда не соответствует категории или результату поступка.",
                    IsEnabled = enabled
                });
            }
            choices.Add(new ChoiceViewData { Id = "honor_verify", Title = "Отправить на повторную проверку", Description = "Не создаёт ресурсов и не закрывает дело.", Effects = "Повторная проверка не заменяет независимые доказательства.", IsEnabled = true });
            choices.Add(new ChoiceViewData { Id = "honor_defer", Title = "Отложить решение", Description = "Безопасный вариант всегда доступен и не блокирует кампанию.", Effects = "Нулевой эффект; дело останется открытым.", IsEnabled = true });
            choices.Add(new ChoiceViewData { Id = "honor_reject", Title = "Отклонить номинацию", Description = "Закрывает дело без награды.", Effects = "Нулевой эффект; решение необратимо для этого дела.", IsEnabled = true });
            if (open.Count > 1)
                choices.Add(new ChoiceViewData { Id = "honor_next", Title = "Следующее дело", Description = "Открытых дел: " + open.Count + ".", Effects = "Переключение дела не меняет состояние.", IsEnabled = true });

            ShowPaged(new EventViewData
            {
                Kind = EventViewKind.Generic,
                Title = selected.Nomination.Title + " · " + selected.Nomination.PersonDisplayName,
                Body = selected.Nomination.Summary + "\n\n" + selected.Nomination.ResultSummary,
                Context = criteria.ToString(),
                Choices = choices.ToArray(), AllowDismiss = true
            }, choices);
        }

        private void HandleHonorChoice(string choiceId)
        {
            HeroicActCase item = honors.GetCase(selectedHonorCaseId);
            if (item == null)
            {
                statusText = "Дело о награждении не найдено.";
                ShowHonors();
                return;
            }
            if (choiceId == "honor_next")
            {
                List<HeroicActCase> open = honors.GetOpenCases();
                int index = open.FindIndex(x => x.CaseId == selectedHonorCaseId);
                selectedHonorCaseId = open[(index + 1 + open.Count) % open.Count].CaseId;
                panelOffset = 0;
                ShowHonors();
                return;
            }

            string decision = HonorsDecisions.Defer;
            string awardId = string.Empty;
            if (choiceId.StartsWith("honor_award:", StringComparison.Ordinal))
            {
                decision = HonorsDecisions.Award;
                awardId = choiceId.Substring(12);
            }
            else if (choiceId == "honor_verify") decision = HonorsDecisions.Verify;
            else if (choiceId == "honor_reject") decision = HonorsDecisions.Reject;

            HonorsDecisionRecord record;
            string reason;
            if (!honors.Decide(item.CaseId, decision, awardId, "Решение главы государства после проверки представленных критериев.", out record, out reason))
            {
                statusText = reason;
                ShowHonors();
                return;
            }
            if (decision == HonorsDecisions.Award) ApplyHonorEffects(record);
            statusText = decision == HonorsDecisions.Award ? item.AwardCitation : "Решение по делу " + item.CaseId + " зафиксировано без бонусов.";
            panelOffset = 0;
            StartCoroutine(PresentNextFrame());
        }

        private void ApplyHonorEffects(HonorsDecisionRecord record)
        {
            extensionSave.Normalize();
            ApplyHonorDelta(record.ActionId, "country.cohesion", record.Effects.PublicConsent);
            ApplyHonorDelta(record.ActionId, "country.legitimacy", record.Effects.Legitimacy);
            ApplyHonorDelta(record.ActionId, "country.research", record.Effects.ResearchSpace);
            ApplyHonorDelta(record.ActionId, "country.influence", record.Effects.InternationalTrust);
        }

        private void ApplyHonorDelta(string actionId, string target, int value)
        {
            if (value == 0) return;
            string actionKey = "honors:" + actionId + ":" + target;
            if (extensionSave.AppliedModuleActionIds.Contains(actionKey)) return;
            string reason;
            if (engine.ApplyModuleDelta("honors", actionId, target, value, out reason))
                extensionSave.AppliedModuleActionIds.Add(actionKey);
            else statusText = reason;
        }

        private void GenerateIncidentNomination()
        {
            if (engine.State.CompletedEventIds.Contains("evt_act06_resolution"))
                SubmitNominationOnce(HeroicActContent.ForIncident(engine.State.PlayerIso3, engine.State.Month));
        }

        private void GenerateMonthNominations(int month)
        {
            if (month >= 4) SubmitNominationOnce(HeroicActContent.ForStorm(engine.State.PlayerIso3, month));
            if (month >= 22) SubmitNominationOnce(HeroicActContent.ForLunarPrecursor(engine.State.PlayerIso3, month));
        }

        private void SubmitNominationOnce(HeroicActNomination nomination)
        {
            for (int i = 0; i < honors.State.Cases.Count; i++)
                if (honors.State.Cases[i].Nomination.ActId == nomination.ActId) return;
            string caseId;
            string reason;
            honors.SubmitNomination(nomination, out caseId, out reason);
        }

        private void ShowPaged(EventViewData view, List<ChoiceViewData> all)
        {
            panelOpen = true;
            if (all.Count <= 3)
            {
                view.Choices = all.ToArray();
                ui.ShowEvent(view);
                return;
            }
            if (panelOffset >= all.Count) panelOffset = 0;
            int count = Math.Min(2, all.Count - panelOffset);
            var page = new List<ChoiceViewData>(all.GetRange(panelOffset, count));
            page.Add(new ChoiceViewData
            {
                Id = "__more", Title = "Далее: другие варианты",
                Description = "Показаны варианты " + (panelOffset + 1) + "–" + (panelOffset + count) + " из " + all.Count + ".",
                Effects = "Ни один вариант не удалён из события.", IsEnabled = true
            });
            view.Choices = page.ToArray();
            ui.ShowEvent(view);
        }

        private void ReopenCurrentPanel()
        {
            if (panelMode == "core" && engine.TryGetCurrentEvent(out EventDefinition current)) ShowCoreEvent(current);
            else if (panelMode == "economy") ShowEconomy(panelFilter);
            else if (panelMode == "international") ShowInternational();
            else if (panelMode == "intelligence") ShowIntelligence();
            else if (panelMode == "orbital") ShowOrbital();
            else if (panelMode == "honors") ShowHonors();
        }

        private bool CanOpenPanel()
        {
            if (engine.State == null || paused || engine.State.IsFinished) return false;
            if (engine.State.PendingEventIds.Count > 0)
            {
                PresentCampaign();
                return false;
            }
            return true;
        }

        private void OnCountryClicked(string iso3)
        {
            if (!campaignMode || engine.State == null) return;
            selectedMapCountry = iso3;
            CountryState country = engine.State.GetCountry(iso3);
            if (country == null)
            {
                inspectorText = iso3 + " показана на реальной карте Natural Earth, но полное досье и игровые решения для этой страны ещё не включены в срез.";
            }
            else
            {
                inspectorText = country.DisplayName + "\nПроизводство " + country.Industry + " · Исследования " + country.Research +
                    "\nСдерживание " + country.Defense + " · Влияние " + country.Influence +
                    "\nОтношения с игроком " + country.GetRelation(engine.State.PlayerIso3) + ".";
            }
            RefreshHud();
        }

        private void EnsureForeignTarget()
        {
            CountryState selected = engine.State.GetCountry(selectedMapCountry);
            if (selected != null && selected.Iso3 != engine.State.PlayerIso3) return;
            foreach (CountryState country in engine.State.Countries)
            {
                if (country.Iso3 == engine.State.PlayerIso3) continue;
                selectedMapCountry = country.Iso3;
                return;
            }
        }

        private CountryCardData[] BuildCountryCards()
        {
            var cards = new List<CountryCardData>();
            foreach (CountryDefinition definition in CountryCatalog.All)
            {
                cards.Add(new CountryCardData
                {
                    Iso3 = definition.Iso3, Name = definition.DisplayName,
                    Government = "Исследованная стартовая страна · " + definition.Iso3,
                    Objective = definition.Goals[0].Title, Summary = definition.Introduction,
                    TreasuryText = definition.Treasury + " игрового бюджета", StabilityText = "Согласие " + definition.Cohesion + "/100"
                });
            }
            return cards.ToArray();
        }

        private void RefreshHud()
        {
            if (engine.State == null) return;
            CampaignState state = engine.State;
            CountryState player = state.GetPlayer();
            ui.ShowHud(new HudData
            {
                CountryName = player.DisplayName + " · " + selectedDifficulty.DisplayName.ToUpperInvariant() + " · АКТ " + state.Act + "/8",
                MonthLabel = "МЕСЯЦ " + state.Month + "/24",
                TreasuryText = player.Treasury.ToString(), PoliticalCapitalText = player.Legitimacy.ToString(),
                EnergyText = player.Energy.ToString(), StabilityText = player.Cohesion.ToString(),
                ResearchText = player.Research.ToString(), TensionText = state.GlobalTension.ToString(),
                SpeedText = paused ? "ПАУЗА" : "×" + speed.ToString("0.#"),
                InspectorTitle = "ОБЗОР ГОСУДАРСТВА", InspectorText = inspectorText + GoalsText(state),
                StatusText = statusText, LogText = BuildLog(state), NightMode = nightMode
            });
        }

        private static string GoalsText(CampaignState state)
        {
            var text = new StringBuilder("\n\nЦЕЛИ СТРАНЫ");
            foreach (GoalResult goal in state.GoalResults)
                text.Append("\n· ").Append(goal.Description).Append(goal.Evaluated ? goal.Completed ? " — выполнено" : " — не выполнено" : " — в процессе");
            return text.ToString();
        }

        private static string BuildLog(CampaignState state)
        {
            int start = Math.Max(0, state.Log.Count - 7);
            var text = new StringBuilder();
            for (int i = start; i < state.Log.Count; i++)
            {
                LogEntry entry = state.Log[i];
                text.Append('M').Append(entry.Month).Append(" · ").Append(entry.Category).Append(" — ").AppendLine(entry.Text);
            }
            return text.ToString();
        }

        private static ResultViewData BuildResults(CampaignState state)
        {
            var decisions = new List<string>();
            int start = Math.Max(0, state.ChoiceHistory.Count - 5);
            for (int i = start; i < state.ChoiceHistory.Count; i++)
                decisions.Add("Месяц " + state.ChoiceHistory[i].Month + ": " + state.ChoiceHistory[i].ResultText);
            return new ResultViewData
            {
                Title = state.EndingTitle, Outcome = state.IsVictory ? "ЛУННЫЙ ВЕКТОР ДОСТИГНУТ" : "КАМПАНИЯ ЗАВЕРШЕНА",
                Summary = "Выполнено целей: " + state.CompletedGoalCount() + " из 3. Принято решений: " + state.ChoiceHistory.Count + ".",
                Reason = state.EndingReason, KeyDecisions = decisions.ToArray(), IsVictory = state.IsVictory
            };
        }

        private void OnStateChanged(CampaignState state)
        {
            // Extension autosave is committed once in NextMonth after every module has synchronized.
            // Never capture the previous campaign's Honors/International state from StartNew or Load callbacks.
            if (state != null)
            {
                lastAutosaveAct = state.Act;
                if (livingWorld != null && livingWorld.CurrentMonth != state.Month) livingWorld.SetMonth(state.Month);
            }
            RefreshHud();
        }

        private void OnOperationStarted(OperationState operation)
        {
            statusText = operation.Title + ". " + operation.Summary;
            if (operation.Kind != "military") return;
            Vector2 from = Capitals[operation.CountryIso3];
            Vector2 to = new Vector2(32f, 30f);
            effects.PlayOperation(operation.Id + "_air", "jet", from.x, from.y, to.x, to.y, 2.2f);
            effects.PlayOperation(operation.Id + "_land", "tank", from.x, from.y, to.x - 2f, to.y - 2f, 2.8f);
            effects.PlayOperation(operation.Id + "_missile", "missile", from.x, from.y, to.x + 2f, to.y + 1f, 3.2f);
        }

        private void OnMissionResolved(MissionResult mission)
        {
            if (mission == null || lunarPresentation == null) return;
            try
            {
                lunarPresentation.Play(new MissionPresentationData
                {
                    MissionId = "sv-lunar-" + engine.State.PlayerIso3.ToLowerInvariant() + "-" + mission.Month,
                    Success = mission.Success,
                    FailurePhase = mission.Success ? LunarFailurePhase.None : LunarFailurePhase.Landing,
                    Title = mission.Title,
                    Description = mission.Description,
                    Architecture = mission.Architecture,
                    ScienceZone = "Авторская зона лунной миссии",
                    LaunchMonth = mission.Month,
                    RemainingTicks = 0,
                    Reliability = mission.Reliability,
                    Roll = mission.Roll,
                    Science = engine.State.GetPlayer().Research,
                    Prestige = engine.State.GetPlayer().Influence,
                    Legacy = engine.State.CompletedGoalCount(),
                    Reasons = new[] { mission.Description, engine.State.EndingReason }
                });
                statusText = "Лунный исход уже рассчитан. Space — пропустить анимацию; Enter/Esc после телеметрии — итог кампании.";
            }
            catch (Exception exception)
            {
                statusText = "Исход миссии сохранён, но презентация не запущена: " + exception.Message;
                Debug.LogException(exception, this);
            }
        }

        private void OnLunarReturned()
        {
            PresentCampaign();
        }

        private void Save()
        {
            if (engine.State == null) return;
            CaptureExtensionSave();
            // The unified envelope is authoritative and atomic. Never write a newer Core beside older module state.
            if (!CampaignExtensionSaveService.Save(SaveSlot, extensionSave, out string extensionReason))
            {
                statusText = "Кампания не сохранена: " + extensionReason;
                RefreshHud();
                return;
            }
            statusText = engine.Save(SaveSlot, out string legacyReason)
                ? "Кампания и все дополнительные системы сохранены атомарным снимком."
                : "Атомарный снимок сохранён. Совместимая Core-копия не обновлена: " + legacyReason;
            RefreshHud();
        }

        private void Load()
        {
            string reason;
            CampaignExtensionSaveData loadedExtensions;
            bool extensionsLoaded = CampaignExtensionSaveService.TryLoad(SaveSlot, string.Empty, out loadedExtensions, out reason);
            bool envelopeExists = CampaignExtensionSaveService.Exists(SaveSlot);
            if (envelopeExists && (!extensionsLoaded || loadedExtensions == null || string.IsNullOrWhiteSpace(loadedExtensions.CoreJson)))
            {
                statusText = "Несогласованное сохранение не загружено. " + (string.IsNullOrEmpty(reason) ? "Отсутствует единый Core-снимок." : reason);
                RefreshHud();
                return;
            }

            if (extensionsLoaded && loadedExtensions != null && !string.IsNullOrWhiteSpace(loadedExtensions.CoreJson))
            {
                try
                {
                    CampaignState restoredCore = JsonUtility.FromJson<CampaignState>(loadedExtensions.CoreJson);
                    if (restoredCore == null) throw new System.IO.InvalidDataException("Core-снимок пуст.");
                    if (!string.IsNullOrEmpty(loadedExtensions.PlayerIso3) &&
                        !string.Equals(loadedExtensions.PlayerIso3, restoredCore.PlayerIso3, StringComparison.OrdinalIgnoreCase))
                        throw new System.IO.InvalidDataException("Core и дополнительные системы принадлежат разным странам.");
                    if (!engine.Load(restoredCore, out reason))
                    {
                        statusText = "Сохранение не загружено: " + reason;
                        RefreshHud();
                        return;
                    }
                    extensionSave = loadedExtensions;
                    CompleteLoad("Единый снимок кампании загружен без повторного применения эффектов.");
                    return;
                }
                catch (Exception exception)
                {
                    statusText = "Повреждённый единый снимок не загружен: " + exception.Message;
                    RefreshHud();
                    return;
                }
            }

            // Compatibility is allowed only when no extension file exists: the original Core-only snapshot has no module bonuses.
            if (engine.Load(SaveSlot, out reason))
            {
                extensionSave = CampaignExtensionSaveService.NewDefaults(engine.State.PlayerIso3);
                CompleteLoad("Загружено старое Core-only сохранение; новые системы инициализированы безопасными значениями.");
            }
            else
            {
                statusText = reason;
                RefreshHud();
            }
        }

        private void CompleteLoad(string message)
        {
            statusText = message;
            RestoreExtensionSave();
            lastAutosaveAct = engine.State.Act;
            campaignMode = true;
            selectedMapCountry = engine.State.PlayerIso3;
            panelOffset = 0;
            panelMode = string.Empty;
            panelFilter = string.Empty;
            panelOpen = false;
            effects.ClearAll();
            worldMap.SetSelectedCountry(selectedMapCountry);
            worldMap.SetOperationalMode(true);
            livingWorld.SetMonth(engine.State.Month);
            livingWorld.SetVisible(true);
            intelligenceDomain = "ECONOMY";
            intelligenceIncidentId = string.Empty;
            intelligenceVisitId = string.Empty;
            Resume();
        }

        private void CaptureExtensionSave()
        {
            if (extensionSave == null) extensionSave = CampaignExtensionSaveService.NewDefaults(engine.State.PlayerIso3);
            extensionSave.Normalize();
            extensionSave.PlayerIso3 = engine.State.PlayerIso3;
            DifficultyDefinition coreDifficulty;
            if (DifficultyCatalog.TryGet(engine.State.DifficultyId, out coreDifficulty)) selectedDifficulty = coreDifficulty;
            extensionSave.DifficultyId = selectedDifficulty.Id.ToString();
            extensionSave.CoreJson = JsonUtility.ToJson(engine.State, false);
            extensionSave.HonorsJson = honors != null && honors.State != null ? JsonUtility.ToJson(honors.State, false) : string.Empty;
            extensionSave.InternationalJson = international != null && international.State != null ? JsonUtility.ToJson(international.State, false) : string.Empty;
            extensionSave.IntelligenceJson = intelligence != null && intelligence.State != null ? JsonUtility.ToJson(intelligence.State, false) : string.Empty;
            extensionSave.OrbitalJson = orbital != null && orbital.State != null ? JsonUtility.ToJson(orbital.State, false) : string.Empty;
        }

        private void RestoreExtensionSave()
        {
            extensionSave.Normalize();
            // Core is authoritative; the sidecar cannot silently change Easy/Hard after load or restart.
            if (!DifficultyCatalog.TryGet(engine.State.DifficultyId, out selectedDifficulty)) selectedDifficulty = DifficultyCatalog.Default;
            extensionSave.DifficultyId = selectedDifficulty.Id.ToString();
            RestoreHonorsSave();
            RestoreInternationalSave();
            RestoreIntelligenceSave();
            RestoreOrbitalSave();
            if (international != null && international.State != null)
                extensionSave.SharedActionPointsRemaining = Math.Min(extensionSave.SharedActionPointsRemaining, international.State.actionPointsRemaining);
        }

        private void RestoreHonorsSave()
        {
            if (honors == null) honors = new HonorsEngine();
            if (string.IsNullOrWhiteSpace(extensionSave.HonorsJson))
            {
                honors.StartNew(engine.State.PlayerIso3, engine.State.Month);
                return;
            }

            try
            {
                HonorsState restored = JsonUtility.FromJson<HonorsState>(extensionSave.HonorsJson);
                string reason = "Снимок не соответствует текущей кампании.";
                if (restored == null || restored.CountryIso3 != engine.State.PlayerIso3 || restored.CurrentMonth > engine.State.Month ||
                    !honors.Load(restored, out reason) || !honors.SetCurrentMonth(engine.State.Month, out reason))
                {
                    honors.StartNew(engine.State.PlayerIso3, engine.State.Month);
                    statusText += " Состояние наград повреждено и восстановлено безопасными значениями: " + reason;
                }
            }
            catch (Exception exception)
            {
                honors.StartNew(engine.State.PlayerIso3, engine.State.Month);
                statusText += " Не удалось прочитать состояние наград: " + exception.Message;
            }
        }

        private void RestoreInternationalSave()
        {
            if (international == null) international = new InternationalEngine();
            if (string.IsNullOrWhiteSpace(extensionSave.InternationalJson))
            {
                RecoverInternationalSave(" Международный контур восстановлен безопасными ответами; прежние необязательные решения этого слоя недоступны.");
                return;
            }

            try
            {
                InternationalState restored = JsonUtility.FromJson<InternationalState>(extensionSave.InternationalJson);
                string reason = "Снимок не соответствует текущей кампании.";
                if (restored == null || !string.Equals(restored.selectedCountry, engine.State.PlayerIso3, StringComparison.OrdinalIgnoreCase) ||
                    restored.month > engine.State.Month || !international.TryLoad(restored, out reason))
                {
                    RecoverInternationalSave(" Состояние международного контура повреждено: " + reason);
                    return;
                }
                int restoredMonth = international.State.month;
                while (international.State.month < engine.State.Month && !international.State.isCompleted)
                    international.AdvanceMonth(); // Re-synchronize only this module; never reapply deltas to Core.
                if (restoredMonth != engine.State.Month)
                    statusText += " Международный контур синхронизирован безопасными ответами без повторного применения эффектов.";
            }
            catch (Exception exception)
            {
                RecoverInternationalSave(" Не удалось прочитать международный контур: " + exception.Message);
            }
        }

        private void RecoverInternationalSave(string warning)
        {
            international = new InternationalEngine();
            international.StartNew(engine.State.PlayerIso3, 20261226 + StableSeed(engine.State.PlayerIso3));
            while (international.State.month < engine.State.Month && !international.State.isCompleted)
                international.AdvanceMonth(); // Recovery must not emit Core deltas, votes or rewards a second time.
            statusText += warning;
        }

        private void RestoreIntelligenceSave()
        {
            if (string.IsNullOrWhiteSpace(extensionSave.IntelligenceJson))
            {
                RecoverIntelligenceSave(" Разведка восстановлена локально без повторного применения Core-эффектов.");
                return;
            }
            try
            {
                IntelligenceState restored = JsonUtility.FromJson<IntelligenceState>(extensionSave.IntelligenceJson);
                if (restored == null || restored.playerIso3 != engine.State.PlayerIso3 || restored.month > engine.State.Month)
                {
                    RecoverIntelligenceSave(" Снимок разведки не соответствует кампании и восстановлен безопасно.");
                    return;
                }
                if (restored.month < engine.State.Month)
                {
                    RecoverIntelligenceSave(" Разведка синхронизирована до месяца Core; прошлые операции и эффекты не переигрываются в основной кампании.");
                    return;
                }
                intelligence = new IntelligenceCampaignAdapter(engine, international);
                string reason;
                if (!intelligence.Load(restored, engine.State.Seed, international, out reason))
                    RecoverIntelligenceSave(" Состояние разведки повреждено: " + reason);
            }
            catch (Exception exception)
            {
                RecoverIntelligenceSave(" Не удалось прочитать состояние разведки: " + exception.Message);
            }
        }

        private void RecoverIntelligenceSave(string warning)
        {
            int seed = engine.State.Seed;
            var recovery = new IntelligenceCampaignAdapter(engine, international);
            IntelligenceState recovered = recovery.Recover(engine.State.PlayerIso3, seed, engine.State.Month, international);
            if (recovered == null)
            {
                // Month one remains a non-random safe fallback if deterministic recovery itself rejects the snapshot.
                intelligence = new IntelligenceCampaignAdapter(engine, international);
                intelligence.Engine.StartNew(engine.State.PlayerIso3, seed);
                statusText += warning + " Локальное восстановление отклонено: " + recovery.LastError + "; использован безопасный стартовый контур без прошлых эффектов.";
                return;
            }
            intelligence = new IntelligenceCampaignAdapter(engine, international);
            string reason;
            if (!intelligence.Load(recovered, seed, international, out reason))
            {
                intelligence = new IntelligenceCampaignAdapter(engine, international);
                intelligence.Engine.StartNew(engine.State.PlayerIso3, seed);
                statusText += warning + " Восстановленный снимок не принят: " + reason + "; использован безопасный стартовый контур.";
                return;
            }
            statusText += warning;
        }

        private void RestoreOrbitalSave()
        {
            if (orbital == null) orbital = new OrbitalEngine();
            if (string.IsNullOrWhiteSpace(extensionSave.OrbitalJson))
            {
                RecoverOrbitalSave(" Орбитальный контур восстановлен без повторного разрешения миссий и начисления эффектов.");
                return;
            }
            try
            {
                OrbitalState restored = JsonUtility.FromJson<OrbitalState>(extensionSave.OrbitalJson);
                string reason = "Снимок не соответствует текущей кампании.";
                if (restored == null || !string.Equals(restored.PlayerIso3, engine.State.PlayerIso3, StringComparison.OrdinalIgnoreCase) ||
                    restored.Month > engine.State.Month || !orbital.Load(restored, out reason))
                {
                    RecoverOrbitalSave(" Состояние орбиты повреждено: " + reason);
                    return;
                }
                int restoredMonth = orbital.State.Month;
                while (orbital.State.Month < engine.State.Month && !orbital.State.IsFinished)
                    orbital.AdvanceMonth(); // Synchronize this module only; Core deltas remain in the unified applied-ID ledger.
                if (restoredMonth != engine.State.Month)
                    statusText += " Орбита синхронизирована без повторного применения эффектов к Core.";
            }
            catch (Exception exception)
            {
                RecoverOrbitalSave(" Не удалось прочитать состояние орбиты: " + exception.Message);
            }
        }

        private void RecoverOrbitalSave(string warning)
        {
            orbital = new OrbitalEngine();
            orbital.StartNew(engine.State.PlayerIso3, 20261226 + StableSeed(engine.State.PlayerIso3));
            while (orbital.State.Month < engine.State.Month && !orbital.State.IsFinished)
                orbital.AdvanceMonth();
            statusText += warning;
        }

        private void Pause()
        {
            if (paused) return;
            paused = true;
            resumeSpeed = speed;
            Time.timeScale = 0f;
            ui.ShowPause();
        }

        private void Resume()
        {
            paused = false;
            Time.timeScale = resumeSpeed;
            ui.HidePause();
            if (engine.State != null) PresentCampaign();
        }

        private void SetSpeed(float value)
        {
            speed = value;
            resumeSpeed = value;
            if (!paused) Time.timeScale = value;
            RefreshHud();
        }

        private void SetNightMode(bool enabled)
        {
            nightMode = enabled;
            worldMap.SetNightMode(enabled);
            if (livingWorld != null) livingWorld.SetNightMode(enabled);
        }

        private static EventViewKind EventKind(string id)
        {
            if (id.Contains("internal") || id.Contains("mandate") || id.Contains("cohesion")) return EventViewKind.Crisis;
            if (id.Contains("diplomacy") || id.Contains("trade") || id.Contains("coalition")) return EventViewKind.Diplomacy;
            if (id.Contains("incident")) return EventViewKind.Military;
            if (id.Contains("ai")) return EventViewKind.Research;
            if (id.Contains("act08") || id.Contains("scientific")) return EventViewKind.Space;
            return EventViewKind.Generic;
        }

        private static int StableSeed(string value)
        {
            unchecked
            {
                int hash = 17;
                foreach (char c in value) hash = hash * 31 + c;
                return Math.Abs(hash);
            }
        }

        private void Quit()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public string QaTel()
        {
            if (engine.State == null) return "phase=title";
            CountryState player = engine.State.GetPlayer();
            return "phase=" + (engine.State.IsFinished ? "results" : panelOpen ? panelMode : "map") +
                " country=" + stateSafe(engine.State.PlayerIso3) + " month=" + engine.State.Month + " act=" + engine.State.Act +
                " treasury=" + player.Treasury + " cohesion=" + player.Cohesion + " research=" + player.Research +
                " tension=" + engine.State.GlobalTension + " pending=" + engine.State.PendingEventIds.Count +
                " effects=" + effects.ActiveOperationCount;
        }

        private static string stateSafe(string value) => string.IsNullOrEmpty(value) ? "none" : value;

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (engine != null)
            {
                engine.StateChanged -= OnStateChanged;
                engine.OperationStarted -= OnOperationStarted;
                engine.MissionResolved -= OnMissionResolved;
            }
            if (lunarPresentation != null) lunarPresentation.ReturnedToMap -= OnLunarReturned;
            if (worldMap != null) worldMap.CountryClicked -= OnCountryClicked;
            if (ui != null)
            {
                ui.CountryChosen -= StartCountry;
                ui.ActionChosen -= RouteAction;
                ui.ChoiceChosen -= OnChoice;
                ui.NextMonthRequested -= NextMonth;
                ui.PauseRequested -= Pause;
                ui.ResumeRequested -= Resume;
                ui.NightModeChanged -= SetNightMode;
                ui.SaveRequested -= Save;
                ui.LoadRequested -= Load;
                ui.RestartRequested -= Restart;
                ui.QuitRequested -= Quit;
            }
        }
    }
}
