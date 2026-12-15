# Где остановились (для продолжения после перезагрузки)

План: `docs/PLAN.md`. Источник требований: `Last Light морской хоррор.pptx`.
Графика — вариант А: сгенерированные фоны + процедурные силуэты судов. Требование: «максимально качественно».
Git: коммиты только локальные, **push не делать** без явного разрешения.

## Готово
- Задача 1 (ядро: ресурсы и контакт) — 18 тестов проходят (`dotnet test` в `Tests/LastLight.Core.Tests`).
  - `Assets/Scripts/Core/Rules.cs`, `Types.cs`, `Content/CampaignData.cs`
  - `Assets/Scripts/Core/Model/Resources.cs` (`ResourceState`), `VesselRecord.cs` (`VesselRecord`, `RadioLine`),
    `ContactSession.cs`
- Картинки в `Assets/Art/Generated/` (1344x768): `title.png` (титул), `sea_night_b.png` (основной вид из окна),
  `sea_night.png` (финал «Слишком мало света»), `dawn.png` (рассветы, «Эвакуация»).
  Генератор картинок нестабилен: вызывать строго по одному, не квадратный размер.
- Шрифты PT Serif / PT Mono (OFL) в `Assets/Resources/Fonts/`.

## В работе — Задача 2 (проводка лучом)
- Тесты уже написаны: `Tests/LastLight.Core.Tests/BeamGuideTests.cs` — **сейчас не компилируются**,
  нужно создать `Assets/Scripts/Core/Model/BeamGuide.cs`:
  - `BeamGuide(ResourceState r)`; `Tick(float dt, bool lightHeld, bool shipInBeam)`; свойства `Result` (GuideResult),
    `LightTime`, `DarkTime`, `Elapsed`, `BeamOn`; событие `Finished(GuideResult)` — ровно один раз.
  - Правила: свет 2 топлива/с (и мимо судна тоже); при 0 топлива луч гаснет; прогресс только когда луч горит и судно в луче;
    10 с → Arrived; 5 с непрерывной «темноты» (судно не освещено) → LostInDarkness; 30 с → TimedOut; dt ≤ 0 игнорировать.
  - `static class BeamGeometry`: `AngleDelta(a, b)` (с переходом через 360), `IsLit(ox, oy, dirDeg, halfWidthDeg, range, x, y)`.

## Дальше
Задачи 3–7 из `docs/PLAN.md`: NightManager/Journal/SaveData → контент 9 судов + валидаторы →
Unity-сцена/ассеты (TMP Essentials, TMP-шрифты с кириллицей, CampaignAsset) → экраны → сборка Windows,
автотур `-lltour`, README, список ассетов, шаблон отчёта по 5 тестам.
Старые файлы прототипа (`Assets/Scripts/HarborGame.cs`, `Vessel.cs`, `Visuals.cs`, `Assets/Editor/PrototypeSetup.cs`,
`Assets/Scenes/Harbor.unity`) ещё лежат — удалить при создании новой сцены (они есть в первом коммите).
