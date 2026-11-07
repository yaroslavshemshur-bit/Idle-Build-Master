# Попап «От разработчика»

Согласовано владельцем 7 ноября 2026. Полный текст из утверждённого макета, компактная награда, красное сердце в заголовке и на кнопке справа от «Аккаунт». Макеты сохранены в MAterials/UI Screens/DeveloperPopup.

## Поведение

- Награда 200 кристаллов доступна сразу и один раз на профиль. Покупки и Discord не являются условиями.
- Получение выполняет ClaimDeveloperGiftCommand через ExecutePersisted. Баланс и AccountRewards.DeveloperGiftClaimed сохраняются вместе. Повторный запрос отклоняется. Сброс героя сохраняет состояние Account.
- RewardsDto переносит отметку в обе стороны. У существующего совместимого профиля без нового поля значение false. Версия сейва и профиль не меняются.
- После получения текст кнопки становится «Получено», кнопка отключается, обе красные точки исчезают. Закрытие попапа само по себе точки не снимает.
- Поддержка открывает магазин сразу на вкладке пакетов. Discord использует SettingsScreenCatalog.discordInviteUrl. Сейчас поле пустое по согласованию с владельцем, нажатие показывает сообщение о будущем приглашении.
- Полный текст прокручивается, три кнопки закреплены снизу. Закрытие крестиком или Escape возвращает к настройкам. Бой продолжается.
- Строки добавлены во все девять таблиц локализации.

## Реализация и проверка

Ветка feature/developer-popup от dev 45b15c7, отдельный worktree Builds/Worktrees/DeveloperPopup. Основной worktree занят изменениями Firebase.

Выполнена внешняя компиляция всех Assets/Project/Scripts через .NET 9 с установленными Unity 6000.6.5f1 managed assemblies и текущими пакетными DLL TMP, uGUI, InputSystem. Ошибок 0, пять CS0649 в прежних сериализуемых полях GameRoot/PublicHttpsTime. Это проверка C# runtime, визуальная и игровая приёмка в Unity остаётся за владельцем/управляющим. Новые тесты и Play Mode не запускались согласно рабочему порядку мелких UI-правок в AGENTS.md. git diff --check чистый.

Ссылку Discord вписать в Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/Presentation/SettingsScreenCatalog.asset, поле discordInviteUrl.

## Арт

Красное сердце создано встроенным imagegen из существующего Effect_Heart.png. Промпт — изменить зелёное сердце на красное, сохранить силуэт, обводку, мультяшный блеск и прозрачность. Итоговый файл Assets/Project/Resources/DeveloperPopup/heart.png.

Discord взят из Simple Icons, https://cdn.simpleicons.org/discord/white. Исходный SVG в MAterials/UI Screens/DeveloperPopup/discord.svg, PNG 256×256 в Assets/Project/Resources/DeveloperPopup/discord.png. Сгенерированные варианты Discord не используются. Для подарка повторно используется существующий кошель CrystalStore/pouch.
