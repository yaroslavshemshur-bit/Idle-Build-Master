# Firebase Analytics и Crashlytics

Android-приложение `com.holysheep.rebornstronger` использует Firebase Unity SDK 14.1.0 на Spark. `google-services.json` соответствует пакету и ресурсам, которые Firebase Unity генерирует для Android. Внешний сбор запускается только в Android Player. Windows, Editor и боты используют локальную аналитику по отдельной настройке.

- Analytics передаёт типизированные события схемы v3 через `FirebaseAnalyticsProvider`. Инициализация включает сбор по выбранной владельцем политике. `env` помечает Development как `dev`, обычные Android-сборки как `prod`. Успешный вызов SDK означает передачу события SDK. Доставку подтверждает DebugView.
- Crashlytics включён в Android-манифесте и инициализируется вместе с Firebase. Необработанные исключения Unity помечаются как fatal. Для расшифровки нативных стеков нужен пакет символов конкретной сборки.
- Android Gradle использует основной шаблон с зависимостями Firebase и шаблон настроек с локальным Maven-репозиторием для Firebase Unity AAR. Остальные артефакты разрешаются через Google Maven и Maven Central.
- Android launcher применяет маску к центральной части adaptive icon. Исходный непрозрачный PNG остаётся в проекте. Android-ресурс помещает рисунок в центральную зону 66 dp и добавляет непрозрачный фон. Windows получает исходное изображение.

## Настройка свежей рабочей копии

В Git сохранены зависимости Firebase Unity 14.1.0 для Android и Windows, исходные `.srcaar` и External Dependency Manager. Остальные платформенные бинарники можно импортировать из официального пакета SDK при подключении соответствующей платформы. Для сборки Android положить клиентский файл из Firebase Console в `Assets/google-services.json` и выполнить `Assets → External Dependency Manager → Android Resolver → Force Resolve`. Unity сгенерирует ресурсы Firebase, а Resolver восстановит локальные AAR. Настройки конкретного Firebase-проекта, копии AAR и идентификатор сборки Crashlytics хранятся локально.

Для проверки доставки Analytics на Android включить DebugView командой `adb shell setprop debug.firebase.analytics.app com.holysheep.rebornstronger`, запустить игру и проверить `visit_start` со `schema_v=3` и `env=dev`. Вернуть обычный режим командой `adb shell setprop debug.firebase.analytics.app .none.`. Приёмка Crashlytics выполняется на тестовом устройстве с контролируемым исключением и повторным запуском приложения. Для загрузки символов авторизованный Firebase CLI использует `firebase crashlytics:symbols:upload --app=FIREBASE_APP_ID PATH_TO_SYMBOLS_ZIP`. Firebase App ID берётся из Android-клиента в `google-services.json`.

## Поставка 7 ноября 2026

Артефакты находятся в `Builds/Development-Firebase-Nov07/`. Unity 6000.6.5f1 собрала рабочую копию `dev` на базе `2692530` с локальными правками. Отчёты Unity и SHA256 лежат рядом с артефактами.

| Артефакт | Результат |
|---|---|
| `RebornStronger-Windows-Development.zip` | x64 Mono Development, 0 ошибок, 237 предупреждений, CRC 384 файлов. Иконка совпадает с предыдущей Windows-сборкой. Запуск через `Launch-Development.cmd` после полной распаковки. |
| `RebornStronger-Android-Development.apk` | ARM64 IL2CPP Development, minSdk 26, targetSdk 36, 0 ошибок, 157 предупреждений, CRC 959 файлов, подпись v2 прежним тестовым сертификатом, 16 KiB ZIP alignment. В APK проверены Firebase App ID, Crashlytics build ID, регистраторы и библиотеки обоих SDK, активный adaptive icon и закодированный отступ 19,45%. |
| `RebornStronger-Android-Development.symbols.zip` | CRC и соответствие ELF build ID для `libil2cpp.so` и `libunity.so` проверены. |

Проверки — 8/8 Unity EditMode для Firebase-адаптера и 45/45 локального стенда аналитики. Подключённого Android-устройства не было. Доставка событий и тестового сбоя в консоль, а также загрузка символов остаются отдельными проверками.

[Unity Crashlytics](https://firebase.google.com/docs/crashlytics/unity/get-started) · [DebugView](https://firebase.google.com/docs/analytics/debugview) · [Android adaptive icons](https://developer.android.com/develop/ui/compose/system/icon_design_adaptive)
