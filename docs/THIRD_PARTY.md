# Сторонние ресурсы

| Ресурс | Где в проекте | Источник | Лицензия |
|---|---|---|---|
| PT Serif (Regular, Bold, Italic) | `Assets/Resources/Fonts/PTSerif-*.ttf` | ParaType, репозиторий google/fonts | SIL Open Font License 1.1 (`OFL-PTSerif.txt`) |
| PT Mono | `Assets/Resources/Fonts/PTMono-Regular.ttf` | ParaType, репозиторий google/fonts | SIL Open Font License 1.1 (`OFL-PTMono.txt`) |
| TextMesh Pro Essential Resources | `Assets/TextMesh Pro/` | Unity, пакет `com.unity.ugui` 2.6.0 | Unity Companion License |
| Пакеты Unity (Input System 1.20.0, uGUI 2.6.0, Test Framework) | `Packages/manifest.json` | Unity Package Manager | Unity Companion License |
| Фоны `title.png`, `sea_night.png`, `sea_night_b.png`, `dawn.png` | `Assets/Resources/Art/` | Сгенерированы локально: Stable Diffusion XL (чекпойнт RealVisXL) в ComfyUI | Сгенерированы для проекта; перед публикацией проверить условия лицензии чекпойнта RealVisXL |

## Сделано в проекте, без сторонних ресурсов

- Силуэты судов, огни, флаги, отражения — `ShipPainter.cs` (рисуются кодом при запуске).
- Туман, зерно, виньетка, бумага, конус луча, схема гавани, панели — `ProcTex.cs`, `HarborMap.cs`.
- Все звуки (море, ветер, радиошум, сигналы, гудок, стингеры) — синтез в `SoundBank.cs`.
- Сценарий и тексты — `Assets/Scripts/Core/Content/DefaultCampaign.cs`.

## Для тестов (не входят в сборку)

NUnit 3.14.0, NUnit3TestAdapter 4.6.0, Microsoft.NET.Test.Sdk 17.11.1 — MIT / Apache 2.0, через NuGet.
