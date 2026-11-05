# Development-поставка — 5 ноября 2026

Работы объединены в локальную dev: merge 0558539, отдельный checkpoint исследований d2d595b. Исправление Android-сборки ba550e0. Результаты движка — [2276/2276 EditMode](ApprovedFinalEngineResults.json). [Манифест и SHA-256](DevelopmentBuilds.json).

| Платформа | Файл относительно репозитория | Результат |
|---|---|---|
| Windows x64 Development, Mono | Builds/Development-79Powers/IdleBuildMaster-Windows-Development.zip | Succeeded; 0 ошибок, 4 предупреждения; 88,6 с |
| Android ARM64 Development, IL2CPP | Builds/Development-79Powers/Android/IdleBuildMaster-Development.apk | Succeeded; 0 ошибок, 1 предупреждение; 138,1 с после исправления CMake |

Windows: распаковать ZIP целиком и запустить Launch-Development.cmd. Сохранения изолированы в Profile рядом с игрой, лог — Player.log. Также готова папка Builds/Development-79Powers/Windows. Плеер UnityPlayer.dll побайтно совпадает с установленным Windows x64 Development-вариантом Unity; PE — AMD64. В упакованных данных присутствуют N67.fury, N68.minimum и N69.minimum.

Android: package com.yagames.idlebuildmaster, version 1.0/code 1, minSdk 26, targetSdk 36. AAPT подтвердил debuggable и arm64-v8a. apksigner verify завершился с кодом 0; подпись APK Signature Scheme v2, Android Debug. В APK присутствует нативная IL2CPP-библиотека ARM64.

Первая Android-попытка упала в стандартных CMake-проектах GameActivity/FramePacing: квадратные скобки в абсолютном пути проекта интерпретируются как glob. Диагностика настоящим CMake показала 0 найденных исходников вместо 25 и 2. Editor-обработчик AndroidCMakePathFix заменяет стандартный glob явным списком существующих файлов для путей со скобками. Повторная полная упаковка APK прошла успешно. Игровой движок не менялся.

Предупреждения: Windows — отключён необязательный Pipeline Runtime, предупреждение о состоянии компиляции Editor и два предупреждения Unity о deprecated DEVELOPMENT_BUILD в ShopRuntime. Android — только отсутствие необязательной конфигурации Pipeline Runtime. Полные отчёты находятся рядом с артефактами в Windows-BuildReport.json и Android-BuildReport.json.

**Бинарники не коммитятся.** Существующее правило .gitignore **/[Bb]uilds/ исключает APK, ZIP, папки плеера, логи и полные BuildReport. В Git сохранены только исходное исправление, настройки и этот краткий отчёт. Генерируемые во время сборки изменения кешей шрифтов и URP возвращены к закоммиченным исходным данным.

На устройствах и в Player сборки агентом не запускались; проверены успешная компиляция/упаковка, формат и подпись. Публикации и push не выполнялись.
