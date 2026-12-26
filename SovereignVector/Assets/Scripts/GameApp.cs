using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using SovereignVector.Core;
using SovereignVector.Map;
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
        private WorldMapController worldMap;
        private ConflictEffectsController effects;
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
        private bool panelOpen;
        private float speed = 1f;
        private float resumeSpeed = 1f;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            engine = new CampaignEngine { AutoSaveSlot = "autosave" };
            engine.StateChanged += OnStateChanged;
            engine.OperationStarted += OnOperationStarted;

            mapCamera = Camera.main;
            if (mapCamera == null)
            {
                var cameraObject = new GameObject("MainCamera");
                cameraObject.tag = "MainCamera";
                mapCamera = cameraObject.AddComponent<Camera>();
            }
            mapCamera.orthographic = true;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color(0.018f, 0.031f, 0.047f, 1f);
            mapCamera.nearClipPlane = 0.05f;
            mapCamera.farClipPlane = 200f;

            worldMap = GetComponent<WorldMapController>();
            if (worldMap == null) worldMap = gameObject.AddComponent<WorldMapController>();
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
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (paused) Resume(); else if (engine.State != null && !engine.State.IsFinished) Pause();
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
                    ui.ShowCountrySelect(BuildCountryCards());
                    panelOpen = false;
                    return;
                case "title":
                    effects.ClearAll();
                    panelOpen = false;
                    paused = false;
                    Time.timeScale = 1f;
                    worldMap.SetOperationalMode(false);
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
                case "event_closed":
                    panelOpen = false;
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
            engine.StartNew(iso3, seed);
            worldMap.SetSelectedCountry(iso3);
            worldMap.SetOperationalMode(true);
            statusText = "Вектор выбран: " + CountryCatalog.Get(iso3).DisplayName + ". Первый акт начался.";
            PresentCampaign();
        }

        private void Restart()
        {
            string iso3 = engine.State != null ? engine.State.PlayerIso3 : "RUS";
            effects.ClearAll();
            StartCountry(iso3);
        }

        private void NextMonth()
        {
            if (engine.State == null || paused) return;
            if (engine.State.PendingEventIds.Count > 0)
            {
                statusText = "Сначала завершите текущее событие.";
                PresentCampaign();
                return;
            }
            if (!engine.AdvanceMonth(out string reason)) statusText = reason;
            StartCoroutine(PresentNextFrame());
        }

        private void OnChoice(string choiceId)
        {
            if (paused) return;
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
                case "core": success = engine.ApplyChoice(choiceId, out reason); break;
                case "economy": success = engine.PerformEconomicAction(choiceId, out reason); break;
                case "diplomacy":
                    if (choiceId == "negotiate") success = engine.Negotiate(selectedMapCountry, out reason);
                    else if (choiceId == "trade_on") success = engine.SetTradeRestriction(selectedMapCountry, true, out reason);
                    else if (choiceId == "trade_off") success = engine.SetTradeRestriction(selectedMapCountry, false, out reason);
                    break;
                case "space":
                    if (choiceId == "launch") success = engine.LaunchLunarMission(out reason);
                    else if (choiceId == "space") success = engine.PerformEconomicAction("space", out reason);
                    break;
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
                panelOpen = false;
                panelMode = string.Empty;
                effects.ClearAll();
                worldMap.SetOperationalMode(false);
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
                    Description = choice.Preview,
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
            if (engine.State == null) return;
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
                CountryName = player.DisplayName + " · АКТ " + state.Act + "/8",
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

        private void Save()
        {
            if (engine.State == null) return;
            statusText = engine.Save(SaveSlot, out string reason) ? "Кампания сохранена." : reason;
            RefreshHud();
        }

        private void Load()
        {
            if (engine.Load(SaveSlot, out string reason))
            {
                statusText = "Сохранение загружено.";
                selectedMapCountry = engine.State.PlayerIso3;
                worldMap.SetSelectedCountry(selectedMapCountry);
                worldMap.SetOperationalMode(true);
                Resume();
                PresentCampaign();
            }
            else
            {
                statusText = reason;
                RefreshHud();
            }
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
            }
        }
    }
}
