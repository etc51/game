# Источники и лицензии

## Natural Earth — политическая карта

- Данные: Natural Earth, Admin 0 Countries, 1:110m.
- Официальный сайт: https://www.naturalearthdata.com/
- Описание: https://www.naturalearthdata.com/downloads/110m-cultural-vectors/110m-admin-0-countries/
- GeoJSON: https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_110m_admin_0_countries.geojson
- Лицензия: public domain.
- Использование: реальные полигоны стран, границы и русские/английские названия в игровой карте.
- Важно: Natural Earth использует de facto подход к спорным границам; игра не заявляет юридическое признание границ.

## NASA — текстуры Земли

- Blue Marble Next Generation, December 2004, Reto Stöckli / NASA Earth Observatory.
- Официальная страница: https://visibleearth.nasa.gov/images/73909
- Black Marble 2016, Joshua Stevens / NASA Earth Observatory, данные Suomi NPP/VIIRS.
- Официальная страница: https://visibleearth.nasa.gov/images/144898/earth-at-night-black-marble-2016-color-maps/144898f
- Использованные файлы получены через документированный набор `pjcigan/skyplothelper`: https://github.com/pjcigan/skyplothelper/tree/main/examples/data
- Лицензия исходных изображений: public domain (NASA); NASA не поддерживает и не одобряет игру.
- Ночная текстура — исторический визуальный слой 2016 года, не текущая телеметрия.

## Manrope — шрифт интерфейса

- Авторы: The Manrope Project Authors.
- Источник: https://github.com/google/fonts/tree/main/ofl/manrope
- Лицензия: SIL Open Font License 1.1; полный текст в `SovereignVector/Assets/Fonts/Manrope/OFL.txt`.
- Использование: русский и английский интерфейс.

## Визуальные референсы, не входящие в игру

Скриншоты Hearts of Iron IV, Victoria 3, Terra Invicta и Supreme Ruler Ultimate хранятся только в `Reference/` для анализа. Они не импортируются в Assets, не включаются в сборку и остаются материалами соответствующих правообладателей. Точные URL перечислены в `Reference/REFERENCE_NOTES.md`.

## Военные и эффектные спрайты

- `jet.png`, `tank.png`, `ship.png`, `missile.png` и 10 кадров `explosion_00.png`…`explosion_09.png` созданы процедурно специально для SOVEREIGN VECTOR в рамках этого проекта.
- Это оригинальные обобщённые маркеры классов, а не модели конкретной реальной техники. В финальных PNG нет пикселей сторонних наборов (`third_party_pixels_in_final = false` в манифестах).
- Референсные превью Kenney/OpenGameArt хранятся только во вложенных `_research` и не входят в Unity Assets или сборку.
- Контактные листы визуально проверены; исходные размеры, прозрачность и SHA-256 указаны в `SourceAssets/Units/asset_manifest.json` и `SourceAssets/Effects/asset_manifest.json`.

## NASA — текстура Луны

- `SovereignVector/Assets/Resources/Space/moon-lroc-color-2k.jpg`: NASA CGI Moon Kit, 2019 LROC color map, визуализация NASA/Goddard/Scientific Visualization Studio; визуализатор Ernie Wright (USRA), научный консультант Noah Petro (NASA/GSFC).
- Официальная страница: https://science.nasa.gov/svs/cgi-moon-kit/ ; условия использования: https://www.nasa.gov/nasa-brand-center/images-and-media/ .
- Файл получен из официального NASA-домена без изменения байтов. Размеры, источник и SHA-256 зафиксированы в `SovereignVector/Assets/Resources/Space/SOURCES.md`.
- NASA указана как источник; одобрение игры NASA не заявляется и не подразумевается.
