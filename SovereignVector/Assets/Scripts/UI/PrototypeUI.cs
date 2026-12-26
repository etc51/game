using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace SovereignVector.UI
{
    /// <summary>
    /// Программный uGUI-прототип. Компонент не знает о симуляции и сообщает наружу только события.
    /// </summary>
    public sealed class PrototypeUI : MonoBehaviour
    {
        private static readonly Color Background = Hex("071018");
        private static readonly Color Panel = Hex("101C26E8");
        private static readonly Color PanelSolid = Hex("101C26");
        private static readonly Color Secondary = Hex("152733");
        private static readonly Color TextPrimary = Hex("E7EEF2");
        private static readonly Color TextSecondary = Hex("8EA6B3");
        private static readonly Color Cold = Hex("62D6E8");
        private static readonly Color Ember = Hex("F0A44B");
        private static readonly Color Risk = Hex("EF6A62");
        private static readonly Color Success = Hex("72C99A");

        private readonly List<InputAction> ownedInputActions = new List<InputAction>();

        private bool initialized;
        private bool nightMode;
        private TMP_FontAsset uiFont;
        private HudData lastHud;

        private RectTransform canvasRoot;
        private RectTransform titleRoot;
        private RectTransform countryRoot;
        private RectTransform gameplayRoot;
        private RectTransform eventRoot;
        private RectTransform pauseRoot;
        private RectTransform resultsRoot;

        private RectTransform countryGrid;
        private TMP_Text hudCountryText;
        private TMP_Text hudResourcesText;
        private TMP_Text hudMonthText;
        private TMP_Text inspectorTitleText;
        private TMP_Text inspectorBodyText;
        private TMP_Text inspectorStatusText;
        private TMP_Text logText;
        private TMP_Text nightButtonLabel;

        private TMP_Text eventKindText;
        private TMP_Text eventTitleText;
        private TMP_Text eventBodyText;
        private TMP_Text eventContextText;
        private RectTransform choiceContainer;
        private UnityEngine.UI.Button eventCloseButton;

        private TMP_Text resultTitleText;
        private TMP_Text resultOutcomeText;
        private TMP_Text resultSummaryText;
        private TMP_Text resultReasonText;
        private TMP_Text resultDecisionsText;

        public event Action<string> CountryChosen;
        public event Action<string> ActionChosen;
        public event Action<string> ChoiceChosen;
        public event Action NextMonthRequested;
        public event Action PauseRequested;
        public event Action ResumeRequested;
        public event Action<bool> NightModeChanged;
        public event Action SaveRequested;
        public event Action LoadRequested;
        public event Action RestartRequested;
        public event Action QuitRequested;

        private void Awake()
        {
            Initialize();
        }

        /// <summary>Идемпотентно создаёт Canvas, экраны и единственный активный EventSystem.</summary>
        public void Initialize()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            uiFont = Resources.Load<TMP_FontAsset>("Fonts/Manrope");
            if (uiFont == null)
            {
                uiFont = TMP_Settings.defaultFontAsset;
            }

            BuildCanvas();
            EnsureEventSystem();
            BuildTitle();
            BuildCountrySelect();
            BuildGameplay();
            BuildEventPanel();
            BuildPause();
            BuildResults();
            ShowTitle();
        }

        public void ShowTitle()
        {
            EnsureInitialized();
            SetActive(titleRoot, true);
            SetActive(countryRoot, false);
            SetActive(gameplayRoot, false);
            SetActive(eventRoot, false);
            SetActive(pauseRoot, false);
            SetActive(resultsRoot, false);
        }

        public void ShowCountrySelect(CountryCardData[] countries)
        {
            EnsureInitialized();
            SetActive(titleRoot, false);
            SetActive(countryRoot, true);
            SetActive(gameplayRoot, false);
            SetActive(eventRoot, false);
            SetActive(pauseRoot, false);
            SetActive(resultsRoot, false);
            RebuildCountryCards(countries);
        }

        public void ShowHud(HudData data)
        {
            EnsureInitialized();
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            lastHud = data;
            nightMode = data.NightMode;
            SetActive(titleRoot, false);
            SetActive(countryRoot, false);
            SetActive(gameplayRoot, true);
            SetActive(resultsRoot, false);

            hudCountryText.text = Value(data.CountryName, "НЕ ВЫБРАНА");
            hudResourcesText.text =
                "КАЗНА  " + Value(data.TreasuryText, "—") +
                "     ПОЛИТ. КАПИТАЛ  " + Value(data.PoliticalCapitalText, "—") +
                "     ЭНЕРГИЯ  " + Value(data.EnergyText, "—") +
                "\nУСТОЙЧИВОСТЬ  " + Value(data.StabilityText, "—") +
                "     ИССЛЕДОВАНИЯ  " + Value(data.ResearchText, "—") +
                "     НАПРЯЖЁННОСТЬ  " + Value(data.TensionText, "—") +
                "     ТЕМП  " + Value(data.SpeedText, "—");
            hudMonthText.text = Value(data.MonthLabel, "МЕСЯЦ —");
            inspectorTitleText.text = Value(data.InspectorTitle, "ОБЗОР ГОСУДАРСТВА");
            inspectorBodyText.text = Value(data.InspectorText, "Выберите страну или событие на карте.");
            inspectorStatusText.text = Value(data.StatusText, "Система готова к приказу.");
            logText.text = Value(data.LogText, "Журнал событий пуст.");
            UpdateNightLabel();
        }

        public void ShowEvent(EventViewData data)
        {
            EnsureInitialized();
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            SetActive(titleRoot, false);
            SetActive(countryRoot, false);
            SetActive(gameplayRoot, true);
            SetActive(resultsRoot, false);
            SetActive(pauseRoot, false);
            SetActive(eventRoot, true);

            eventKindText.text = GetEventKindLabel(data.Kind);
            eventTitleText.text = Value(data.Title, GetDefaultEventTitle(data.Kind));
            eventBodyText.text = Value(data.Body, "Дополнительные сведения не переданы.");
            eventContextText.text = Value(data.Context, "Оцените цену решения и отложенные последствия.");
            eventCloseButton.gameObject.SetActive(data.AllowDismiss);
            RebuildChoices(data.Choices);
        }

        public void HideEvent()
        {
            EnsureInitialized();
            SetActive(eventRoot, false);
        }

        public void ShowPause()
        {
            EnsureInitialized();
            SetActive(eventRoot, false);
            SetActive(pauseRoot, true);
        }

        public void HidePause()
        {
            EnsureInitialized();
            SetActive(pauseRoot, false);
        }

        public void ShowResults(ResultViewData data)
        {
            EnsureInitialized();
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            SetActive(titleRoot, false);
            SetActive(countryRoot, false);
            SetActive(gameplayRoot, false);
            SetActive(eventRoot, false);
            SetActive(pauseRoot, false);
            SetActive(resultsRoot, true);

            resultTitleText.text = Value(data.Title, "ИТОГ КАМПАНИИ");
            resultOutcomeText.text = Value(data.Outcome, data.IsVictory ? "ЛУНА ОСВОЕНА" : "КАМПАНИЯ ЗАВЕРШЕНА");
            resultOutcomeText.color = data.IsVictory ? Success : Risk;
            resultSummaryText.text = Value(data.Summary, "Симуляция завершена.");
            resultReasonText.text = Value(data.Reason, "Причина результата не передана.");
            resultDecisionsText.text = FormatDecisions(data.KeyDecisions);
        }

        public void ShowLog(string message)
        {
            EnsureInitialized();
            string value = Value(message, "Журнал событий пуст.");
            logText.text = value;
            if (lastHud != null)
            {
                lastHud.LogText = value;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedInputActions.Count; i++)
            {
                if (ownedInputActions[i] != null)
                {
                    ownedInputActions[i].Dispose();
                }
            }

            ownedInputActions.Clear();
        }

        private void EnsureInitialized()
        {
            if (!initialized)
            {
                Initialize();
            }
        }

        private void BuildCanvas()
        {
            canvasRoot = CreateRect("SovereignVectorCanvas", transform);
            Stretch(canvasRoot, Vector2.zero, Vector2.zero);

            Canvas canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            canvas.sortingOrder = 100;

            UnityEngine.UI.CanvasScaler scaler = canvasRoot.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            UnityEngine.UI.GraphicRaycaster raycaster = canvasRoot.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            raycaster.ignoreReversedGraphics = true;
        }

        private void EnsureEventSystem()
        {
            EventSystem selected = EventSystem.current;
            if (selected == null)
            {
                selected = FindFirstObjectByType<EventSystem>();
            }

            if (selected == null)
            {
                GameObject eventSystemObject = new GameObject("EventSystem", typeof(RectTransform));
                eventSystemObject.transform.SetParent(transform, false);
                selected = eventSystemObject.AddComponent<EventSystem>();
            }

            EventSystem[] allSystems = FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
            for (int i = 0; i < allSystems.Length; i++)
            {
                if (allSystems[i] != selected)
                {
                    allSystems[i].enabled = false;
                    BaseInputModule[] duplicateModules = allSystems[i].GetComponents<BaseInputModule>();
                    for (int j = 0; j < duplicateModules.Length; j++)
                    {
                        duplicateModules[j].enabled = false;
                    }
                }
            }

            InputSystemUIInputModule inputModule = selected.GetComponent<InputSystemUIInputModule>();
            if (inputModule == null)
            {
                inputModule = selected.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            BaseInputModule[] selectedModules = selected.GetComponents<BaseInputModule>();
            for (int i = 0; i < selectedModules.Length; i++)
            {
                selectedModules[i].enabled = selectedModules[i] == inputModule;
            }

            selected.enabled = true;
            EventSystem.current = selected;
            ConfigureInputActions(inputModule);
        }

        private void ConfigureInputActions(InputSystemUIInputModule module)
        {
            if (module.point != null && module.leftClick != null && module.scrollWheel != null &&
                module.move != null && module.submit != null && module.cancel != null)
            {
                module.enabled = true;
                return;
            }

            InputAction point = CreateInputAction("UI Point", InputActionType.PassThrough, "<Mouse>/position");
            point.AddBinding("<Touchscreen>/primaryTouch/position");
            InputAction leftClick = CreateInputAction("UI Left Click", InputActionType.Button, "<Mouse>/leftButton");
            leftClick.AddBinding("<Touchscreen>/primaryTouch/press");
            InputAction scroll = CreateInputAction("UI Scroll", InputActionType.PassThrough, "<Mouse>/scroll");
            InputAction move = CreateInputAction("UI Move", InputActionType.Value, "<Gamepad>/leftStick");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            InputAction submit = CreateInputAction("UI Submit", InputActionType.Button, "<Keyboard>/enter");
            submit.AddBinding("<Gamepad>/buttonSouth");
            InputAction cancel = CreateInputAction("UI Cancel", InputActionType.Button, "<Keyboard>/escape");
            cancel.AddBinding("<Gamepad>/buttonEast");

            module.point = InputActionReference.Create(point);
            module.leftClick = InputActionReference.Create(leftClick);
            module.scrollWheel = InputActionReference.Create(scroll);
            module.move = InputActionReference.Create(move);
            module.submit = InputActionReference.Create(submit);
            module.cancel = InputActionReference.Create(cancel);
            module.enabled = true;
        }

        private InputAction CreateInputAction(string name, InputActionType type, string binding)
        {
            InputAction action = new InputAction(name, type);
            action.AddBinding(binding);
            ownedInputActions.Add(action);
            return action;
        }

        private static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString("#" + hex, out Color color))
            {
                return color;
            }

            return Color.magenta;
        }

        private static string Value(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        private static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active)
            {
                component.gameObject.SetActive(active);
            }
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void Center(RectTransform rect, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        private static void TopEdge(RectTransform rect, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(0f, -height);
            rect.offsetMax = Vector2.zero;
        }

        private static void BottomEdge(RectTransform rect, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, height);
        }

        private static void LeftColumn(RectTransform rect, float width, float top, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = new Vector2(0f, bottom);
            rect.offsetMax = new Vector2(width, -top);
        }

        private static void RightColumn(RectTransform rect, float width, float top, float bottom)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(1f, 0.5f);
            rect.offsetMin = new Vector2(-width, bottom);
            rect.offsetMax = new Vector2(0f, -top);
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private UnityEngine.UI.Image AddImage(RectTransform rect, Color color, bool raycastTarget = false)
        {
            UnityEngine.UI.Image image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        private TMP_Text AddText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft,
            FontStyles fontStyle = FontStyles.Normal)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (uiFont != null)
            {
                label.font = uiFont;
            }

            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = fontStyle;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private UnityEngine.UI.Button AddButtonBase(string name, Transform parent, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            UnityEngine.UI.Image image = AddImage(rect, color, true);
            UnityEngine.UI.Button button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;

            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.45f, 0.50f, 0.54f, 0.65f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        private UnityEngine.UI.Button AddButton(
            string name,
            Transform parent,
            string text,
            Action callback,
            bool ember = false,
            float fontSize = 18f)
        {
            UnityEngine.UI.Button button = AddButtonBase(name, parent, ember ? Ember : Secondary);
            TMP_Text label = AddText(
                name + "Label",
                button.transform,
                text,
                fontSize,
                ember ? Background : TextPrimary,
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            Stretch(label.rectTransform, new Vector2(12f, 6f), new Vector2(-12f, -6f));
            button.onClick.AddListener(() => callback?.Invoke());
            return button;
        }

        private static UnityEngine.UI.LayoutElement SetLayout(
            Component component,
            float? preferredWidth = null,
            float? preferredHeight = null,
            float? flexibleHeight = null,
            float? minHeight = null)
        {
            UnityEngine.UI.LayoutElement element = component.GetComponent<UnityEngine.UI.LayoutElement>();
            if (element == null)
            {
                element = component.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            }

            if (preferredWidth.HasValue)
            {
                element.preferredWidth = preferredWidth.Value;
            }

            if (preferredHeight.HasValue)
            {
                element.preferredHeight = preferredHeight.Value;
            }

            if (flexibleHeight.HasValue)
            {
                element.flexibleHeight = flexibleHeight.Value;
            }

            if (minHeight.HasValue)
            {
                element.minHeight = minHeight.Value;
            }

            return element;
        }

        private static UnityEngine.UI.VerticalLayoutGroup AddVerticalLayout(
            RectTransform rect,
            RectOffset padding,
            float spacing)
        {
            UnityEngine.UI.VerticalLayoutGroup layout = rect.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        private static RectTransform AddSpacer(Transform parent, float height)
        {
            RectTransform spacer = CreateRect("Spacer", parent);
            SetLayout(spacer, preferredHeight: height);
            return spacer;
        }

        private static string FormatDecisions(string[] decisions)
        {
            if (decisions == null || decisions.Length == 0)
            {
                return "Ключевые решения не переданы.";
            }

            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < decisions.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(decisions[i]))
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                builder.Append("• ").Append(decisions[i]);
            }

            return builder.Length == 0 ? "Ключевые решения не переданы." : builder.ToString();
        }

        private void BuildTitle()
        {
            titleRoot = CreateRect("TitleScreen", canvasRoot);
            Stretch(titleRoot, Vector2.zero, Vector2.zero);
            AddImage(titleRoot, Background);

            RectTransform content = CreateRect("TitleContent", titleRoot);
            Center(content, new Vector2(1100f, 820f));
            AddVerticalLayout(content, new RectOffset(32, 32, 28, 28), 12f);

            TMP_Text overline = AddText(
                "TitleOverline",
                content,
                "ГЛОБАЛЬНАЯ СТРАТЕГИЯ  /  ЗЕМЛЯ 2026",
                20f,
                Ember,
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            SetLayout(overline, preferredHeight: 42f);
            AddSpacer(content, 24f);

            TMP_Text title = AddText(
                "GameTitle",
                content,
                "SOVEREIGN VECTOR",
                64f,
                TextPrimary,
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            SetLayout(title, preferredHeight: 92f);

            TMP_Text subtitle = AddText(
                "GameSubtitle",
                content,
                "EARTH 2026",
                28f,
                Cold,
                TextAlignmentOptions.Center);
            SetLayout(subtitle, preferredHeight: 48f);
            AddSpacer(content, 22f);

            TMP_Text description = AddText(
                "TitleDescription",
                content,
                "Восемь государств. Двадцать четыре месяца. Одна лунная программа.\n" +
                "Управляйте ресурсами, сдерживайте кризисы и измените траекторию истории.",
                22f,
                TextSecondary,
                TextAlignmentOptions.Center);
            SetLayout(description, preferredHeight: 100f);
            AddSpacer(content, 30f);

            UnityEngine.UI.Button startButton = AddButton(
                "StartButton",
                content,
                "НАЧАТЬ КАМПАНИЮ",
                () => ActionChosen?.Invoke("start"),
                true,
                21f);
            SetLayout(startButton, preferredWidth: 420f, preferredHeight: 64f);

            UnityEngine.UI.Button quitButton = AddButton(
                "QuitButton",
                content,
                "ВЫЙТИ",
                () => QuitRequested?.Invoke(),
                false,
                19f);
            SetLayout(quitButton, preferredWidth: 420f, preferredHeight: 54f);
            AddSpacer(content, 18f);

            TMP_Text footer = AddText(
                "TitleFooter",
                content,
                "КАРТА ПРЕЖДЕ ВСЕГО  •  КАЖДОЕ РЕШЕНИЕ ИМЕЕТ ЦЕНУ",
                15f,
                TextSecondary,
                TextAlignmentOptions.Center);
            SetLayout(footer, preferredHeight: 30f);
        }

        private void BuildCountrySelect()
        {
            countryRoot = CreateRect("CountrySelectScreen", canvasRoot);
            Stretch(countryRoot, Vector2.zero, Vector2.zero);
            AddImage(countryRoot, Background);

            TMP_Text heading = AddText(
                "CountrySelectTitle",
                countryRoot,
                "ВЫБЕРИТЕ ГОСУДАРСТВО",
                36f,
                TextPrimary,
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            Anchor(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 58f));

            TMP_Text subtitle = AddText(
                "CountrySelectSubtitle",
                countryRoot,
                "У каждой страны свои ресурсы, ограничения и первая кризисная цепочка.",
                19f,
                TextSecondary,
                TextAlignmentOptions.Center);
            Anchor(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1000f, 38f));

            UnityEngine.UI.Button backButton = AddButton(
                "CountryBackButton",
                countryRoot,
                "НАЗАД",
                () => ActionChosen?.Invoke("title"),
                false,
                16f);
            Anchor(backButton.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(150f, 48f));

            countryGrid = CreateRect("CountryGrid", countryRoot);
            Center(countryGrid, new Vector2(1460f, 590f));
            countryGrid.anchoredPosition = new Vector2(0f, -48f);
            UnityEngine.UI.GridLayoutGroup grid = countryGrid.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.padding = new RectOffset(0, 0, 0, 0);
            grid.cellSize = new Vector2(340f, 266f);
            grid.spacing = new Vector2(20f, 20f);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.MiddleCenter;
            grid.startCorner = UnityEngine.UI.GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = UnityEngine.UI.GridLayoutGroup.Axis.Horizontal;
        }

        private void RebuildCountryCards(CountryCardData[] countries)
        {
            for (int i = countryGrid.childCount - 1; i >= 0; i--)
            {
                GameObject child = countryGrid.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            if (countries == null || countries.Length == 0)
            {
                TMP_Text empty = AddText(
                    "NoCountries",
                    countryGrid,
                    "Профили стран не переданы.",
                    22f,
                    TextSecondary,
                    TextAlignmentOptions.Center);
                SetLayout(empty, preferredWidth: 700f, preferredHeight: 80f);
                return;
            }

            int count = Mathf.Min(8, countries.Length);
            for (int i = 0; i < count; i++)
            {
                CountryCardData data = countries[i] ?? new CountryCardData();
                string iso3 = Value(data.Iso3, "XXX").Trim().ToUpperInvariant();
                string selectedIso3 = data.Iso3 ?? string.Empty;
                UnityEngine.UI.Button card = AddButtonBase("Country_" + iso3, countryGrid, Secondary);
                card.interactable = !string.IsNullOrWhiteSpace(selectedIso3);
                string capturedIso3 = selectedIso3;
                card.onClick.AddListener(() => CountryChosen?.Invoke(capturedIso3));

                RectTransform stripe = CreateRect("SelectionStripe", card.transform);
                AddImage(stripe, Ember);
                stripe.anchorMin = new Vector2(0f, 1f);
                stripe.anchorMax = new Vector2(1f, 1f);
                stripe.pivot = new Vector2(0.5f, 1f);
                stripe.offsetMin = new Vector2(0f, -4f);
                stripe.offsetMax = Vector2.zero;

                AddCountryCardText(card.transform, "Iso", iso3, 15f, Cold, 18f, 240f, 52f, 22f, TextAlignmentOptions.TopRight);
                AddCountryCardText(card.transform, "Name", Value(data.Name, "Без названия"), 27f, TextPrimary, 18f, 24f, 208f, 42f, TextAlignmentOptions.TopLeft, true);
                AddCountryCardText(card.transform, "Government", Value(data.Government, "Политический строй не указан"), 15f, TextSecondary, 68f, 24f, 292f, 26f, TextAlignmentOptions.TopLeft);
                AddCountryCardText(card.transform, "Objective", Value(data.Objective, "Цель кампании не указана"), 17f, Ember, 106f, 24f, 292f, 50f, TextAlignmentOptions.TopLeft, true);
                AddCountryCardText(card.transform, "Summary", Value(data.Summary, "Описание отсутствует"), 15f, TextSecondary, 163f, 24f, 292f, 54f, TextAlignmentOptions.TopLeft);
                AddCountryCardText(
                    card.transform,
                    "Stats",
                    "КАЗНА  " + Value(data.TreasuryText, "—") + "    УСТОЙЧИВОСТЬ  " + Value(data.StabilityText, "—"),
                    14f,
                    TextPrimary,
                    222f,
                    18f,
                    292f,
                    26f,
                    TextAlignmentOptions.TopLeft);
            }
        }

        private TMP_Text AddCountryCardText(
            Transform parent,
            string name,
            string text,
            float size,
            Color color,
            float top,
            float left,
            float width,
            float height,
            TextAlignmentOptions alignment,
            bool bold = false)
        {
            TMP_Text label = AddText(name, parent, text, size, color, alignment, bold ? FontStyles.Bold : FontStyles.Normal);
            Anchor(
                label.rectTransform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(left, -top),
                new Vector2(width, height));
            return label;
        }

        private void BuildGameplay()
        {
            gameplayRoot = CreateRect("GameplayHUD", canvasRoot);
            Stretch(gameplayRoot, Vector2.zero, Vector2.zero);
            // На корневом объекте намеренно нет Image: центральная карта видна и получает raycast.

            BuildTopBar();
            BuildLeftNavigation();
            BuildInspector();
            BuildBottomBar();
        }

        private void BuildTopBar()
        {
            RectTransform top = CreateRect("TopBar_64", gameplayRoot);
            TopEdge(top, 64f);
            AddImage(top, Panel);

            RectTransform line = CreateRect("TopBarColdLine", top);
            AddImage(line, Cold);
            line.anchorMin = Vector2.zero;
            line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(0.5f, 0f);
            line.offsetMin = Vector2.zero;
            line.offsetMax = new Vector2(0f, 2f);

            hudCountryText = AddText("HudCountry", top, "НЕ ВЫБРАНА", 20f, Cold, TextAlignmentOptions.Left, FontStyles.Bold);
            Anchor(hudCountryText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(230f, 52f));

            hudResourcesText = AddText("HudResources", top, string.Empty, 15f, TextPrimary, TextAlignmentOptions.Left);
            Anchor(hudResourcesText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(270f, 0f), new Vector2(1250f, 58f));

            hudMonthText = AddText("HudMonth", top, "МЕСЯЦ —", 18f, TextPrimary, TextAlignmentOptions.Right, FontStyles.Bold);
            Anchor(hudMonthText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-142f, 0f), new Vector2(210f, 48f));

            UnityEngine.UI.Button pauseButton = AddButton(
                "PauseButton",
                top,
                "ПАУЗА",
                () =>
                {
                    PauseRequested?.Invoke();
                    ShowPause();
                },
                false,
                15f);
            Anchor(pauseButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(106f, 42f));
        }

        private void BuildLeftNavigation()
        {
            RectTransform left = CreateRect("LeftNavigation_72", gameplayRoot);
            LeftColumn(left, 72f, 64f, 120f);
            AddImage(left, Panel);
            AddVerticalLayout(left, new RectOffset(8, 8, 12, 12), 8f);

            AddNavigationButton(left, "MapButton", "КАРТА", "map");
            AddNavigationButton(left, "EconomyButton", "ЭКОН", "economy");
            AddNavigationButton(left, "DiplomacyButton", "ДИПЛ", "diplomacy");
            AddNavigationButton(left, "InternationalButton", "ООН", "international");
            AddNavigationButton(left, "IntelligenceButton", "РАЗВ", "intelligence");
            AddNavigationButton(left, "MilitaryButton", "СИЛЫ", "military");
            AddNavigationButton(left, "ResearchButton", "ИИ", "research");
            AddNavigationButton(left, "HonorsButton", "ГЕРОИ", "honors");
            AddNavigationButton(left, "SpaceButton", "КОСМ", "space");
            AddNavigationButton(left, "OrbitalButton", "ОРБ", "orbital");
        }

        private void AddNavigationButton(Transform parent, string name, string text, string actionId)
        {
            UnityEngine.UI.Button button = AddButton(
                name,
                parent,
                text,
                () => ActionChosen?.Invoke(actionId),
                false,
                13f);
            SetLayout(button, preferredHeight: 58f);
        }

        private void BuildInspector()
        {
            RectTransform right = CreateRect("RightInspector_480", gameplayRoot);
            RightColumn(right, 480f, 64f, 120f);
            AddImage(right, Panel);
            AddVerticalLayout(right, new RectOffset(24, 24, 22, 20), 12f);

            TMP_Text eyebrow = AddText("InspectorEyebrow", right, "КОНТЕКСТНЫЙ ИНСПЕКТОР", 14f, Ember, TextAlignmentOptions.Left, FontStyles.Bold);
            SetLayout(eyebrow, preferredHeight: 28f);

            inspectorTitleText = AddText("InspectorTitle", right, "ОБЗОР ГОСУДАРСТВА", 27f, TextPrimary, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            SetLayout(inspectorTitleText, preferredHeight: 76f);

            inspectorBodyText = AddText("InspectorBody", right, "Выберите страну или событие на карте.", 18f, TextSecondary);
            SetLayout(inspectorBodyText, preferredHeight: 140f, flexibleHeight: 1f, minHeight: 90f);

            inspectorStatusText = AddText("InspectorStatus", right, "Система готова к приказу.", 16f, Cold);
            SetLayout(inspectorStatusText, preferredHeight: 62f);

            TMP_Text actionsTitle = AddText("InspectorActionsTitle", right, "ДОСТУПНЫЕ РЕЖИМЫ", 14f, TextSecondary, TextAlignmentOptions.Left, FontStyles.Bold);
            SetLayout(actionsTitle, preferredHeight: 28f);

            AddInspectorButton(right, "InspectorEconomyButton", "Экономика и бюджет", "economy");
            AddInspectorButton(right, "InspectorDiplomacyButton", "Дипломатический канал", "diplomacy");
            AddInspectorButton(right, "InspectorMilitaryButton", "Ограниченный инцидент", "military");
            AddInspectorButton(right, "InspectorResearchButton", "ИИ и исследования", "research");
            AddInspectorButton(right, "InspectorSpaceButton", "Лунная программа", "space", true);
        }

        private void AddInspectorButton(Transform parent, string name, string text, string actionId, bool ember = false)
        {
            UnityEngine.UI.Button button = AddButton(
                name,
                parent,
                text,
                () => ActionChosen?.Invoke(actionId),
                ember,
                17f);
            SetLayout(button, preferredHeight: 48f);
        }

        private void BuildBottomBar()
        {
            RectTransform bottom = CreateRect("BottomBar_120", gameplayRoot);
            BottomEdge(bottom, 120f);
            AddImage(bottom, Panel);

            logText = AddText("EventLog", bottom, "Журнал событий пуст.", 17f, TextSecondary, TextAlignmentOptions.TopLeft);
            Stretch(logText.rectTransform, new Vector2(22f, 12f), new Vector2(-760f, -12f));

            TMP_Text speedCaption = AddText("SpeedCaption", bottom, "ТЕМП", 13f, TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);
            Anchor(speedCaption.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-628f, -12f), new Vector2(66f, 40f));

            AddBottomButton(bottom, "Speed1Button", "1", "speed_1", -556f, -10f, 58f, 42f, false);
            AddBottomButton(bottom, "Speed2Button", "2", "speed_2", -488f, -10f, 58f, 42f, false);
            AddBottomButton(bottom, "Speed3Button", "3", "speed_3", -420f, -10f, 58f, 42f, false);
            AddBottomButton(bottom, "SaveButton", "СОХРАНИТЬ", null, -310f, -10f, 100f, 42f, false).onClick.AddListener(() => SaveRequested?.Invoke());
            AddBottomButton(bottom, "LoadButton", "ЗАГРУЗИТЬ", null, -200f, -10f, 100f, 42f, false).onClick.AddListener(() => LoadRequested?.Invoke());

            UnityEngine.UI.Button nightButton = AddBottomButton(bottom, "NightModeButton", "НОЧНОЙ РЕЖИМ", null, -20f, -10f, 170f, 42f, false);
            nightButtonLabel = nightButton.GetComponentInChildren<TMP_Text>();
            nightButton.onClick.AddListener(() =>
            {
                nightMode = !nightMode;
                UpdateNightLabel();
                NightModeChanged?.Invoke(nightMode);
            });

            UnityEngine.UI.Button nextMonth = AddButton(
                "NextMonthButton",
                bottom,
                "СЛЕДУЮЩИЙ МЕСЯЦ",
                () => NextMonthRequested?.Invoke(),
                true,
                18f);
            Anchor(nextMonth.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -64f), new Vector2(250f, 44f));
        }

        private UnityEngine.UI.Button AddBottomButton(
            Transform parent,
            string name,
            string text,
            string actionId,
            float right,
            float top,
            float width,
            float height,
            bool ember)
        {
            UnityEngine.UI.Button button = AddButton(
                name,
                parent,
                text,
                string.IsNullOrEmpty(actionId) ? (Action)null : () => ActionChosen?.Invoke(actionId),
                ember,
                width < 80f ? 18f : 13f);
            Anchor(button.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(right, top), new Vector2(width, height));
            return button;
        }

        private void UpdateNightLabel()
        {
            if (nightButtonLabel != null)
            {
                nightButtonLabel.text = nightMode ? "НОЧЬ: ВКЛ" : "НОЧЬ: ВЫКЛ";
            }
        }

        private void BuildEventPanel()
        {
            eventRoot = CreateRect("EventModal", canvasRoot);
            Stretch(eventRoot, Vector2.zero, Vector2.zero);
            // Функциональный blocker останавливает клики по карте, но остаётся визуально полупрозрачным.
            AddImage(eventRoot, new Color(0.015f, 0.025f, 0.04f, 0.58f), true);

            RectTransform panel = CreateRect("EventPanel", eventRoot);
            Center(panel, new Vector2(900f, 900f));
            AddImage(panel, PanelSolid);
            AddVerticalLayout(panel, new RectOffset(28, 28, 26, 26), 12f);

            RectTransform accent = CreateRect("EventEmberLine", panel);
            AddImage(accent, Ember);
            SetLayout(accent, preferredHeight: 3f);

            eventKindText = AddText("EventKind", panel, "СОБЫТИЕ", 14f, Ember, TextAlignmentOptions.Left, FontStyles.Bold);
            SetLayout(eventKindText, preferredHeight: 24f);

            eventTitleText = AddText("EventTitle", panel, "СОБЫТИЕ", 31f, TextPrimary, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            SetLayout(eventTitleText, preferredHeight: 72f);

            eventBodyText = AddText("EventBody", panel, string.Empty, 19f, TextPrimary);
            SetLayout(eventBodyText, preferredHeight: 120f, flexibleHeight: 1f, minHeight: 80f);

            eventContextText = AddText("EventContext", panel, string.Empty, 16f, Cold);
            SetLayout(eventContextText, preferredHeight: 64f);

            choiceContainer = CreateRect("EventChoices", panel);
            AddVerticalLayout(choiceContainer, new RectOffset(0, 0, 0, 0), 10f);
            SetLayout(choiceContainer, preferredHeight: 420f);

            eventCloseButton = AddButton(
                "CloseEventButton",
                panel,
                "ВЕРНУТЬСЯ К КАРТЕ",
                () =>
                {
                    HideEvent();
                    ActionChosen?.Invoke("event_closed");
                },
                false,
                16f);
            SetLayout(eventCloseButton, preferredHeight: 48f);
        }

        private void RebuildChoices(ChoiceViewData[] choices)
        {
            for (int i = choiceContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = choiceContainer.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            if (choices == null || choices.Length == 0)
            {
                TMP_Text empty = AddText(
                    "NoChoices",
                    choiceContainer,
                    "Нет доступных решений. Закройте панель и выберите другой режим.",
                    19f,
                    TextSecondary,
                    TextAlignmentOptions.Center);
                SetLayout(empty, preferredHeight: 120f);
                return;
            }

            int count = Mathf.Min(3, choices.Length);
            for (int i = 0; i < count; i++)
            {
                ChoiceViewData data = choices[i] ?? new ChoiceViewData();
                string choiceId = data.Id ?? string.Empty;
                UnityEngine.UI.Button button = AddButtonBase("Choice_" + Value(choiceId, i.ToString()), choiceContainer, Secondary);
                button.interactable = data.IsEnabled && !string.IsNullOrWhiteSpace(choiceId);
                SetLayout(button, preferredHeight: 130f);

                TMP_Text title = AddText(
                    "ChoiceTitle",
                    button.transform,
                    Value(data.Title, "Решение " + (i + 1)),
                    21f,
                    data.IsEnabled ? Ember : TextSecondary,
                    TextAlignmentOptions.TopLeft,
                    FontStyles.Bold);
                Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -10f), new Vector2(790f, 32f));

                TMP_Text description = AddText(
                    "ChoiceDescription",
                    button.transform,
                    Value(data.Description, "Описание решения не передано."),
                    16f,
                    TextPrimary,
                    TextAlignmentOptions.TopLeft);
                Anchor(description.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -46f), new Vector2(790f, 38f));

                TMP_Text effects = AddText(
                    "ChoiceEffects",
                    button.transform,
                    Value(data.Effects, "Последствия не указаны"),
                    16f,
                    data.IsEnabled ? Cold : TextSecondary,
                    TextAlignmentOptions.TopLeft);
                Anchor(effects.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 10f), new Vector2(790f, 38f));

                string capturedId = choiceId;
                button.onClick.AddListener(() =>
                {
                    // Close the old view first: handlers may synchronously open the next page or difficulty panel.
                    HideEvent();
                    ChoiceChosen?.Invoke(capturedId);
                });
            }
        }

        private static string GetEventKindLabel(EventViewKind kind)
        {
            switch (kind)
            {
                case EventViewKind.Crisis:
                    return "ВНУТРЕННИЙ КРИЗИС  /  ТРИ РЕШЕНИЯ";
                case EventViewKind.Diplomacy:
                    return "МЕЖДУНАРОДНЫЕ ОТНОШЕНИЯ";
                case EventViewKind.Military:
                    return "ОПЕРАТИВНЫЙ ШТАБ  /  ОГРАНИЧЕННЫЙ ИНЦИДЕНТ";
                case EventViewKind.Research:
                    return "НАУКА  /  ИСКУССТВЕННЫЙ ИНТЕЛЛЕКТ";
                case EventViewKind.Space:
                    return "КОСМИЧЕСКАЯ ПРОГРАММА  /  ЛУНА";
                default:
                    return "СОБЫТИЕ  /  ТРЕБУЕТСЯ РЕШЕНИЕ";
            }
        }

        private static string GetDefaultEventTitle(EventViewKind kind)
        {
            switch (kind)
            {
                case EventViewKind.Crisis:
                    return "ВНУТРЕННИЙ КРИЗИС";
                case EventViewKind.Diplomacy:
                    return "ДИПЛОМАТИЧЕСКИЙ КАНАЛ";
                case EventViewKind.Military:
                    return "ВОЕННЫЙ ИНЦИДЕНТ";
                case EventViewKind.Research:
                    return "ИИ И ИССЛЕДОВАНИЯ";
                case EventViewKind.Space:
                    return "ЛУННАЯ ПРОГРАММА";
                default:
                    return "СОБЫТИЕ";
            }
        }

        private void BuildPause()
        {
            pauseRoot = CreateRect("PauseScreen", canvasRoot);
            Stretch(pauseRoot, Vector2.zero, Vector2.zero);
            AddImage(pauseRoot, new Color(0.015f, 0.025f, 0.04f, 0.76f), true);

            RectTransform panel = CreateRect("PausePanel", pauseRoot);
            Center(panel, new Vector2(580f, 680f));
            AddImage(panel, PanelSolid);
            AddVerticalLayout(panel, new RectOffset(36, 36, 34, 34), 14f);

            TMP_Text overline = AddText("PauseOverline", panel, "КОМАНДНЫЙ ЦЕНТР", 15f, Ember, TextAlignmentOptions.Center, FontStyles.Bold);
            SetLayout(overline, preferredHeight: 30f);
            TMP_Text title = AddText("PauseTitle", panel, "ПАУЗА", 42f, TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            SetLayout(title, preferredHeight: 68f);
            TMP_Text hint = AddText("PauseHint", panel, "Симуляция ожидает решения игрока.", 18f, TextSecondary, TextAlignmentOptions.Center);
            SetLayout(hint, preferredHeight: 58f);
            AddSpacer(panel, 12f);

            UnityEngine.UI.Button resume = AddButton(
                "ResumeButton",
                panel,
                "ПРОДОЛЖИТЬ",
                () =>
                {
                    SetActive(pauseRoot, false);
                    ResumeRequested?.Invoke();
                },
                true,
                20f);
            SetLayout(resume, preferredHeight: 58f);

            UnityEngine.UI.Button save = AddButton("PauseSaveButton", panel, "СОХРАНИТЬ", () => SaveRequested?.Invoke(), false, 18f);
            SetLayout(save, preferredHeight: 52f);
            UnityEngine.UI.Button load = AddButton("PauseLoadButton", panel, "ЗАГРУЗИТЬ", () => LoadRequested?.Invoke(), false, 18f);
            SetLayout(load, preferredHeight: 52f);
            UnityEngine.UI.Button restart = AddButton("PauseRestartButton", panel, "НАЧАТЬ ЗАНОВО", () => RestartRequested?.Invoke(), false, 18f);
            SetLayout(restart, preferredHeight: 52f);
            UnityEngine.UI.Button quit = AddButton("PauseQuitButton", panel, "ВЫЙТИ ИЗ ИГРЫ", () => QuitRequested?.Invoke(), false, 18f);
            SetLayout(quit, preferredHeight: 52f);
        }

        private void BuildResults()
        {
            resultsRoot = CreateRect("ResultsScreen", canvasRoot);
            Stretch(resultsRoot, Vector2.zero, Vector2.zero);
            AddImage(resultsRoot, Background);

            RectTransform content = CreateRect("ResultsContent", resultsRoot);
            Center(content, new Vector2(1180f, 920f));
            AddVerticalLayout(content, new RectOffset(44, 44, 34, 34), 14f);

            resultTitleText = AddText("ResultsTitle", content, "ИТОГ КАМПАНИИ", 19f, Ember, TextAlignmentOptions.Center, FontStyles.Bold);
            SetLayout(resultTitleText, preferredHeight: 36f);
            resultOutcomeText = AddText("ResultsOutcome", content, "КАМПАНИЯ ЗАВЕРШЕНА", 46f, TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            SetLayout(resultOutcomeText, preferredHeight: 76f);
            resultSummaryText = AddText("ResultsSummary", content, string.Empty, 21f, TextPrimary, TextAlignmentOptions.Center);
            SetLayout(resultSummaryText, preferredHeight: 100f);
            resultReasonText = AddText("ResultsReason", content, string.Empty, 18f, Cold, TextAlignmentOptions.Center);
            SetLayout(resultReasonText, preferredHeight: 74f);

            TMP_Text decisionsHeading = AddText("DecisionsHeading", content, "КЛЮЧЕВЫЕ РЕШЕНИЯ", 15f, TextSecondary, TextAlignmentOptions.Left, FontStyles.Bold);
            SetLayout(decisionsHeading, preferredHeight: 30f);
            resultDecisionsText = AddText("ResultsDecisions", content, string.Empty, 18f, TextSecondary);
            SetLayout(resultDecisionsText, preferredHeight: 180f, flexibleHeight: 1f, minHeight: 100f);
            AddSpacer(content, 10f);

            RectTransform actions = CreateRect("ResultsActions", content);
            UnityEngine.UI.HorizontalLayoutGroup row = actions.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = 14f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = false;
            SetLayout(actions, preferredHeight: 60f);

            UnityEngine.UI.Button restart = AddButton("RestartButton", actions, "НАЧАТЬ ЗАНОВО", () => RestartRequested?.Invoke(), true, 18f);
            SetLayout(restart, preferredHeight: 58f, flexibleHeight: 0f);
            UnityEngine.UI.Button title = AddButton("ResultsTitleButton", actions, "В ГЛАВНОЕ МЕНЮ", () => ActionChosen?.Invoke("title"), false, 17f);
            SetLayout(title, preferredHeight: 58f, flexibleHeight: 0f);
            UnityEngine.UI.Button quit = AddButton("ResultsQuitButton", actions, "ВЫЙТИ", () => QuitRequested?.Invoke(), false, 17f);
            SetLayout(quit, preferredHeight: 58f, flexibleHeight: 0f);
        }
    }
}
