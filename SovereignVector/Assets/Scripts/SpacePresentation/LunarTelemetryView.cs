using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace SovereignVector.SpacePresentation
{
    /// <summary>
    /// Private overlay owned by the presentation. It does not reference, replace or
    /// drive the existing game UI, and it installs no raycaster or input handler.
    /// </summary>
    internal sealed class LunarTelemetryView
    {
        private static readonly Color VoidPanel = new Color(0.063f, 0.11f, 0.15f, 0.96f);
        private static readonly Color Primary = new Color(0.906f, 0.933f, 0.949f, 1f);
        private static readonly Color Secondary = new Color(0.557f, 0.651f, 0.702f, 1f);
        private static readonly Color Cyan = new Color(0.384f, 0.839f, 0.910f, 1f);
        private static readonly Color Success = new Color(0.447f, 0.788f, 0.604f, 1f);
        private static readonly Color Failure = new Color(0.937f, 0.416f, 0.384f, 1f);

        private readonly GameObject canvasRoot;
        private readonly GameObject phaseRoot;
        private readonly GameObject telemetryRoot;
        private readonly Text phaseTitle;
        private readonly Text phaseDetail;
        private readonly Text telemetryKicker;
        private readonly Text telemetryTitle;
        private readonly Text telemetryOutcome;
        private readonly Text telemetryDescription;
        private readonly Text telemetryFacts;
        private readonly Text telemetryReasons;

        internal LunarTelemetryView(Transform parent, int layer)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                throw new InvalidOperationException("Lunar presentation requires Unity LegacyRuntime.ttf.");

            canvasRoot = CreateRectObject("LunarPresentation_Overlay", parent);
            canvasRoot.layer = layer;
            Canvas canvas = canvasRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 140;
            canvas.pixelPerfect = false;
            CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            phaseRoot = CreateRectObject("PhaseCaption", canvasRoot.transform);
            SetRect(phaseRoot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -30f), new Vector2(620f, 86f));
            Image phaseBackground = phaseRoot.AddComponent<Image>();
            phaseBackground.color = new Color(0.025f, 0.045f, 0.065f, 0.78f);
            phaseBackground.raycastTarget = false;
            AddAccent(phaseRoot.transform, Cyan, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f));
            phaseTitle = AddText(phaseRoot.transform, "PhaseTitle", font, 23, FontStyle.Bold, Primary,
                new Vector2(18f, -9f), new Vector2(580f, 34f), new Vector2(0f, 1f));
            phaseDetail = AddText(phaseRoot.transform, "PhaseDetail", font, 16, FontStyle.Normal, Secondary,
                new Vector2(18f, -45f), new Vector2(580f, 30f), new Vector2(0f, 1f));

            telemetryRoot = CreateRectObject("TelemetryCard", canvasRoot.transform);
            SetRect(telemetryRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(710f, 520f));
            Image panel = telemetryRoot.AddComponent<Image>();
            panel.color = VoidPanel;
            panel.raycastTarget = false;
            AddAccent(telemetryRoot.transform, Cyan, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), new Vector2(0f, 4f));

            telemetryKicker = AddText(telemetryRoot.transform, "Kicker", font, 16, FontStyle.Bold, Cyan,
                new Vector2(34f, -28f), new Vector2(640f, 30f), new Vector2(0f, 1f));
            telemetryTitle = AddText(telemetryRoot.transform, "Title", font, 32, FontStyle.Bold, Primary,
                new Vector2(34f, -64f), new Vector2(640f, 54f), new Vector2(0f, 1f));
            telemetryOutcome = AddText(telemetryRoot.transform, "Outcome", font, 20, FontStyle.Bold, Success,
                new Vector2(34f, -124f), new Vector2(640f, 38f), new Vector2(0f, 1f));
            telemetryDescription = AddText(telemetryRoot.transform, "Description", font, 18, FontStyle.Normal, Secondary,
                new Vector2(34f, -170f), new Vector2(640f, 82f), new Vector2(0f, 1f));
            telemetryFacts = AddText(telemetryRoot.transform, "Facts", font, 17, FontStyle.Normal, Primary,
                new Vector2(34f, -260f), new Vector2(640f, 96f), new Vector2(0f, 1f));
            telemetryReasons = AddText(telemetryRoot.transform, "Reasons", font, 16, FontStyle.Normal, Secondary,
                new Vector2(34f, -366f), new Vector2(640f, 92f), new Vector2(0f, 1f));
            AddText(telemetryRoot.transform, "ReturnHint", font, 14, FontStyle.Italic, Secondary,
                new Vector2(34f, -480f), new Vector2(640f, 25f), new Vector2(0f, 1f)).text =
                "Телеметрия остаётся открытой до внешней команды возврата на карту.";
            HideAll();
        }

        internal void ShowPhase(LunarPresentationPhase phase, MissionPresentationData data)
        {
            phaseRoot.SetActive(true);
            telemetryRoot.SetActive(false);
            phaseTitle.text = PhaseTitle(phase);
            string transit = phase == LunarPresentationPhase.Transfer
                ? " · оставшиеся тики: " + data.RemainingTicks
                : string.Empty;
            phaseDetail.text = data.Architecture + transit + " · исход уже рассчитан";
        }

        internal void ShowTelemetry(MissionPresentationData data, bool skipped)
        {
            phaseRoot.SetActive(false);
            telemetryRoot.SetActive(true);
            telemetryKicker.text = "LUNAR TELEMETRY · МИССИЯ " + data.MissionId.ToUpperInvariant();
            telemetryTitle.text = data.Title;
            telemetryOutcome.text = data.Success ? "◆ ПРИБЫТИЕ ПОДТВЕРЖДЕНО" : "◇ СИГНАЛ ЗАВЕРШЁН · ИСХОД ЗАФИКСИРОВАН";
            telemetryOutcome.color = data.Success ? Success : Failure;
            telemetryDescription.text = data.Description;

            var facts = new StringBuilder(256);
            facts.Append("Архитектура: ").AppendLine(data.Architecture);
            facts.Append("Научная зона: ").AppendLine(data.ScienceZone);
            facts.Append("Надёжность: ").Append(data.Reliability).Append('%');
            if (data.Roll >= 0)
                facts.Append(" · зафиксированный бросок: ").Append(data.Roll);
            facts.Append(" · месяц: ").AppendLine(data.LaunchMonth.ToString());
            facts.Append("Наука: ").Append(Signed(data.Science))
                .Append(" · престиж: ").Append(Signed(data.Prestige))
                .Append(" · наследие: ").Append(Signed(data.Legacy));
            if (skipped)
                facts.Append(" · показ сокращён");
            telemetryFacts.text = facts.ToString();

            var reasons = new StringBuilder("ПРИЧИНЫ И РЕЗУЛЬТАТ");
            int available = data.Reasons == null ? 0 : Math.Min(3, data.Reasons.Length);
            int appended = 0;
            for (int i = 0; i < available; i++)
            {
                if (string.IsNullOrWhiteSpace(data.Reasons[i]))
                    continue;
                reasons.Append("\n· ").Append(data.Reasons[i].Trim());
                appended++;
            }
            if (appended == 0)
                reasons.Append(data.Success
                    ? "\n· Посадка и научный результат подтверждены зафиксированным исходом."
                    : "\n· Неудача отображена без повторного расчёта или нового броска.");
            telemetryReasons.text = reasons.ToString();
        }

        internal void HideAll()
        {
            phaseRoot.SetActive(false);
            telemetryRoot.SetActive(false);
        }

        private static string PhaseTitle(LunarPresentationPhase phase)
        {
            switch (phase)
            {
                case LunarPresentationPhase.Departure: return "01 · ЗЕМНОЙ УХОД";
                case LunarPresentationPhase.Transfer: return "02 · ПЕРЕЛЁТ";
                case LunarPresentationPhase.LunarOrbit: return "03 · ЛУННАЯ ОРБИТА";
                case LunarPresentationPhase.Landing: return "04 · ПОСАДКА";
                default: return "05 · ТЕЛЕМЕТРИЯ";
            }
        }

        private static string Signed(int value)
        {
            return value > 0 ? "+" + value : value.ToString();
        }

        private static Text AddText(Transform parent, string name, Font font, int size, FontStyle style,
            Color color, Vector2 position, Vector2 dimensions, Vector2 anchor)
        {
            GameObject item = CreateRectObject(name, parent);
            SetRect(item, anchor, anchor, position, dimensions);
            Text text = item.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor.y == 1f ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        private static void AddAccent(Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 position, Vector2 size)
        {
            GameObject accent = CreateRectObject("Accent", parent);
            RectTransform rect = accent.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = accent.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static GameObject CreateRectObject(string name, Transform parent)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            return item;
        }

        private static void SetRect(GameObject item, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 position, Vector2 size)
        {
            RectTransform rect = item.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = anchorMax;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
