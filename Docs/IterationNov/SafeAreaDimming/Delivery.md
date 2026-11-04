# Safe Area: границы затемнения

База — локальная `dev` / `4749389`. Ветка — `feature/safe-area-dimming`. Владелец согласовал [эскиз](ApprovalSketch.png) и явно разрешил реализацию; слияние оставлено управляющему чату.

`CanvasDimmer.Fit` переводит углы корневого Canvas в координаты родителя подложки. Карта и коллекции расширяют отдельный `BattleShade` до верхнего и боковых краёв, сохраняя низ на границе окна над навигацией. Цвет/альфа `.04/.055/.085/.57` не менялись.

У `ShopPanel` (подтверждение, офлайн-награда, сокровищница), `InformationPopup` и `RewardsPanel` подложка одновременно была родителем содержимого. Её RectTransform сохранён в Safe Area; исходный Image заменён в отрисовке одним первым дочерним Image, занимающим Canvas. Повторного наложения нет. Родитель и прежние обработчики остаются на месте: клики с дочернего фона поступают прежнему обработчику закрытия/блокировки. В `InformationPopup.Show` дочерняя подложка сохраняет активность при показе содержимого. Для отдельного затемнения выбора языка в настройках применяется тот же расчёт; панель языка не перемещается.

Проверка — Unity Editor 6000.6.5f1, обычная игра из меню ноябрьской итерации, отдельный временный профиль. Safe Area симулируется штатным `SafeAreaRoot.previewInsets` / `normalizedPreview=(.05,.025,.90,.91)` на полном кадре **1206 × 2622**, как на эскизе. Это Editor-проверка, физическое устройство не заявляется.

[Финальный кадр](Final.png) снят `ScreenCapture.CaptureScreenshot` без обрезки и временных эскизных объектов. Граница подложки: x=0..1206, y=284.2219..2622. Навигация ниже y=284.2219 остаётся вне затемнения. [Измерения окна и подложки](FinalBounds.json), [исходные параметры](ApprovalParameters.json), [исходный дефект](Before.png).

Компиляция: **0 ошибок / 0 предупреждений**, [отчёт](Compilation.json). EditMode: **106/106**, failures/skipped/inconclusive — 0:

- [SafeAreaDimmingTests](Tests/SafeAreaDimmingTests.json): 7/7.
- [LowerWindowLayoutTests](Tests/LowerWindowLayoutTests.json): 21/21.
- [InformationPopupTests](Tests/InformationPopupTests.json): 10/10.
- [R21ShopUiTests](Tests/R21ShopUiTests.json): 29/29.
- [R12RewardsUiTests](Tests/R12RewardsUiTests.json): 4/4.
- [SettingsIntegrationTests](Tests/SettingsIntegrationTests.json): 35/35.

В Play выполнены [14 проверок](LiveChecks.json): реальный UI-raycast в Safe Area полосах магазина/наград/информации; закрытие магазина и наград кнопками; закрытие информации касанием фона в бывшей полосе; язык/настройки; граница и касание навигации под картой; крестик коллекций; повторное открытие без смещения; совпадение границ с эскизом. Для raycast использовался уже отрисованный кадр, для кликов — `ExecuteEvents.pointerClickHandler`. Симуляция Safe Area выключена и Play остановлен после проверки.

Воспроизведение EditMode: `Tools/IterationNov/Test-SafeAreaDimming.ps1`. Экономика, игровые команды, положение содержимого, кнопки и локализация не изменены.
