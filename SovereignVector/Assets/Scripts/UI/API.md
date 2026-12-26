# SOVEREIGN VECTOR — UI API

Программный runtime-интерфейс находится в `Assets/Scripts/UI`. Он использует только uGUI, TextMeshPro и Input System; игровая симуляция, карта, сохранения и эффекты остаются во внешнем коде.

## Файлы

- `UIDTOs.cs` — независимые DTO и `EventViewKind`; зависимостей от Core/Map нет.
- `PrototypeUI.cs` — построение Canvas, всех экранов и события взаимодействия.

## Подключение

Добавьте `SovereignVector.UI.PrototypeUI` на активный `GameObject`. `Awake()` вызывает `Initialize()` автоматически; повторный явный вызов безопасен. Можно также создать компонент во время выполнения:

```csharp
using SovereignVector.UI;
using UnityEngine;

public sealed class UiBootstrap : MonoBehaviour
{
    private PrototypeUI ui;

    private void Awake()
    {
        ui = gameObject.AddComponent<PrototypeUI>();
        ui.ActionChosen += RouteAction;
        ui.CountryChosen += iso3 => { /* выбрать страну, затем ShowHud */ };
        ui.ChoiceChosen += choiceId => { /* применить решение */ };
        ui.NextMonthRequested += () => { /* выполнить месячный tick */ };
        ui.PauseRequested += () => { /* остановить симуляцию */ };
        ui.ResumeRequested += () => { /* возобновить симуляцию */ };
        ui.NightModeChanged += enabled => { /* переключить картографический слой */ };
        ui.SaveRequested += () => { /* сохранить состояние */ };
        ui.LoadRequested += () => { /* загрузить состояние и обновить UI */ };
        ui.RestartRequested += () => { /* перезапустить кампанию */ };
        ui.QuitRequested += () => { /* корректно завершить приложение */ };
    }

    private void RouteAction(string actionId)
    {
        // start, title, map, economy, diplomacy, military, research, space,
        // speed_1, speed_2, speed_3, event_closed
    }
}
```

UI не выполняет эти операции сам. Подписчик должен изменить состояние игры и вызвать подходящий метод отображения.

## События

| Событие | Payload | Когда вызывается |
|---|---|---|
| `CountryChosen` | исходный `iso3` из DTO | Выбор активной карточки страны |
| `ActionChosen` | `actionId` | Start, навигация, режимы инспектора, темп, закрытие события, возврат в меню |
| `ChoiceChosen` | `choiceId` | Выбор активного решения; после события панель автоматически скрывается |
| `NextMonthRequested` | — | `NextMonthButton` |
| `PauseRequested` | — | `PauseButton`; UI сразу показывает Pause |
| `ResumeRequested` | — | `ResumeButton`; UI сразу скрывает Pause |
| `NightModeChanged` | новое `bool` | Переключение Night Watch; сама карта меняется снаружи |
| `SaveRequested` | — | Сохранение из HUD или Pause |
| `LoadRequested` | — | Загрузка из HUD или Pause |
| `RestartRequested` | — | Restart из Pause или Results |
| `QuitRequested` | — | Выход из Title, Pause или Results |

## Методы отображения

| Метод | Назначение |
|---|---|
| `Initialize()` | Идемпотентно создаёт Canvas, экраны и InputSystemUIInputModule |
| `ShowTitle()` | Полноэкранный Title с Play/Quit |
| `ShowCountrySelect(CountryCardData[])` | Сетка стартовых стран |
| `ShowHud(HudData)` | Обновляет ресурсы, месяц, темп, инспектор и журнал; не закрывает открытый Event/Pause |
| `ShowEvent(EventViewData)` | Открывает универсальную событийную панель поверх HUD |
| `HideEvent()` | Скрывает событийную панель |
| `ShowPause()` | Открывает Pause поверх HUD |
| `ShowResults(ResultViewData)` | Открывает отдельный экран результата |
| `ShowLog(string)` | Обновляет нижний журнал |

Минимальный поток:

```csharp
ui.ActionChosen += actionId =>
{
    if (actionId == "start")
    {
        ui.ShowCountrySelect(countryCards);
    }
    else if (actionId == "title")
    {
        ui.ShowTitle();
    }
    else if (actionId == "diplomacy")
    {
        ui.ShowEvent(diplomacyEvent);
    }
};
```

## DTO

Все текстовые числовые значения HUD заранее форматируются внешним кодом с нужной культурой и единицами. UI не преобразует игровые модели и не вычисляет эффекты.

### `CountryCardData`

- `Iso3` — обязательный стабильный ISO3; кнопка получает имя `Country_<ISO3>`.
- `Name`, `Government`, `Objective`, `Summary`.
- `TreasuryText`, `StabilityText`.

Прототип отображает не более восьми карточек. Пустой `Iso3` делает карточку неактивной.

### `HudData`

- `CountryName`, `MonthLabel`, `SpeedText`.
- `TreasuryText`, `PoliticalCapitalText`, `EnergyText`, `StabilityText`, `ResearchText`, `TensionText`.
- `InspectorTitle`, `InspectorText`, `StatusText`, `LogText`.
- `NightMode` синхронизирует подпись переключателя без генерации `NightModeChanged`.

### `EventViewData`

- `Kind`: `Generic`, `Crisis`, `Diplomacy`, `Military`, `Research`, `Space`.
- `Title`: если пусто, выбирается корректный русский заголовок режима.
- `Body`, `Context`.
- `Choices`: массив `ChoiceViewData`; прототип отображает не более трёх решений.
- `AllowDismiss`: показывает кнопку возврата к карте. Для обязательного кризиса установите `false`.

### `ChoiceViewData`

- `Id` — стабильный идентификатор для `ChoiceChosen`.
- `Title`, `Description`.
- `Effects` — цена, немедленные и отложенные последствия одной читаемой строкой.
- `IsEnabled` — по умолчанию `true`; пустой `Id` также блокирует кнопку.

### `ResultViewData`

- `Title`, `Outcome`, `Summary`, `Reason`.
- `KeyDecisions` — строки маркированного списка.
- `IsVictory` — выбирает Success/Risk-цвет результата и резервный заголовок.

## Canvas и ввод

- Screen Space Overlay, reference resolution `1920 × 1080`, `ScaleWithScreenSize`, `matchWidthOrHeight = 0.5`.
- Основные зоны HUD: top `64`, left `72`, right `480`, bottom `120`. Центральный игровой корень не имеет `Image` и не блокирует raycast карты.
- На Canvas есть `GraphicRaycaster`. Все декоративные `Image` и тексты имеют `RaycastTarget = false`; фоновые изображения кнопок и функциональные modal blockers остаются интерактивными.
- Создаётся или переиспользуется один активный `EventSystem` с `InputSystemUIInputModule`. Дополнительные обнаруженные EventSystem и старые input modules отключаются, не удаляются.
- Если ссылок на действия у модуля нет, мышь, touch, клавиатурная навигация, Enter/Escape и gamepad настраиваются программно. Игровые Space/1/2/3 и управление картой должен обрабатывать внешний контроллер, чтобы не дублировать команды.
- `ScrollRect` не используется.

## Шрифт и ограничения

- Сначала загружается `Resources/Fonts/Manrope` как `TMP_FontAsset`; при отсутствии используется `TMP_Settings.defaultFontAsset`.
- TMP-assets, пакеты и шрифты этим кодом не создаются и не импортируются. TMP Essential Resources и поддержка кириллицы выбранного font asset должны существовать в проекте.
- Это программный UI-слой, а не реализация симуляции, навигации камеры, сохранений, аудио или картографических эффектов.
- Панель события рассчитана максимум на три решения без прокрутки; длинный текст должен быть кратким. Для больших справочников потребуется отдельный экран.
- Внешний код отвечает за смену экранов после `CountryChosen`, `RestartRequested`, `LoadRequested` и Action `title`.
