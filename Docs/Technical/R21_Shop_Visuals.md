# R21 — текущий контракт магазина

Статус 2026-11-01: принята управляющим чатом, интегрирована в `dev` merge `63400ee`.
Повторены 63/63 адресных EditMode, компиляция 0/0; [отчет](../Правки/Reports/R21.md).
Визуальная/device-приемка не подменяется автоматическими проверками.
Игровые правила: [R11 §4–6/9](../GameDesign/R11_Crystals_And_Shop_Contract.md),
покупки/реклама/сохранения: [R13](R13_Implementation_Baseline.md),
перенос: [R14](R14_Implementation_Baseline.md). Экономика и версии не изменены.

## Представление и редактирование

Все Unity-пути ниже относительно `Unity Project [Idle build master]/IdleRPGBuildMaster/`.
- `Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab`: редактируемые ShopPanel,
  ShopHeader/Wallet, Viewport/Content, шесть карточек и отдельные модальные слои.
- `Scripts/Presentation/UI/ShopPanel.cs` и `ShopPanel.Visuals.cs` под `Assets/Project/`:
  существующий controller и общий конструктор/рендер представления R21.
- `Assets/Project/Editor/UI/ShopScreenBuilder.cs`, меню `IBM/UI/Apply R21 Shop`:
  заполняет `shop.*` в HeroScreenCatalog и пересобирает authored-элементы.
- `Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset` содержит
  явные ссылки на все 21 спрайт из `Assets/Project/Art/UI/R21_Shop/`.
  GUID, PNG и spriteBorder поставки сохранены. Карточки/чипы/кнопки Sliced;
  иконки Simple/PreserveAspect, переиспользованы атлас характеристик и InfoPopup.
- Runtime `ShopPanel.Ensure` переиспользует serialized R21; при отсутствии окна
  или старой версии строит ту же структуру с тем же каталогом. Новые PNG вне
  Resources; несуществующих Resources-путей к ним нет. Повторный Ensure снимает
  и назначает listeners, не добавляя повторных обработчиков.

Сетка STR/VIT/AGI/DEX 2×2; ниже отдельные широкие offline/carry, офлайн-награда
и недоступные денежные пакеты. Шапка и баланс вне ScrollRect. Viewport имеет
RectMask2D, вертикальный Clamped ScrollRect; Content имеет высоту 1540×W/1146,
карточки сохраняют пропорции по ширине. Короткий экран увеличивает прокрутку.
Применяются текущие LowerWindowLayout, SafeArea и общий скин нижнего окна.
Shop расположен перед AutoPush в sibling-порядке; HUD/бой/навигация/CanvasScaler
не перекраивались. Исторические фоны ExternalKit не использованы как новый HUD.
Модальные scrim перехватывают raycast; карточки/тексты не блокируют прокрутку.

## Данные и состояния

- Единственный источник цен/уровней/эффектов/прав — IShopScreenPort.QuoteShop.
  ShopQuote.Cap теперь передает предел из существующего каталога; UI не хранит
  вторую таблицу экономики. Статистики именуются через общие `stat.0..3`.
- Шапка использует существующий `UiNumber.Format` / Compact, включая K/M/B/T/e.
  Это уточнено владельцем в рабочем чате: использовать имеющуюся систему сокращений.
  Нажатие баланса открывает точный Int64. Подтверждение содержит точные цену,
  текущий баланс, остаток либо нехватку, уровень и эффект до/после; без сокращений.
- Locked/max/нехватка различаются словами; закрытая/max кнопка недоступна.
  При нехватке можно открыть подробности и ссылку на пакеты, купить нельзя.
  Условие carry использует `GameLocalization.Text("C002")`: RU «Страж лагеря»,
  EN Hobgoblin Guard; отдельного Camp Guard и технического C002/3 в UI нет.
- Пакеты честно недоступны; пояснение игроку о ежедневных наградах/достижениях,
  без SDK-терминов. Production ad provider остается Unavailable.
- Обе точки входа (Shop и кристаллы героя), BuyShop, stale/requote/receipt-защита,
  атомарное сохранение и `ResetCarryControls → OpenPurchase("carry")` сохранены.
  Окно покупки закрывается только после подтвержденного результата команды;
  ошибка сохранения оставляет его открытым. Бой не приостанавливается.
- Реальные offline/ad pending/check/abandon/unavailable сохранены. Общий pending
  блокирует Reset по R13/R14; R21 не создает наград, рекламных прав или SDK.

## Проверки и оставшаяся приемка

[Отчет](../Правки/Reports/R21.md), [evidence](Evidence/R21/),
[адресный runner](../../Tools/Codex/Run-R21Checks.ps1).
Unity 6000.6.5f1 / Unity Pipeline EditMode: 51/51 (R21 UI 9, R13 shop 22,
R13 advertisements 18, R14 carry UI 2); компиляция 0 ошибок/0 предупреждений.
R21 проверяет authored/runtime references, RU/EN, обе пропорции, mask/raycast,
слои AUTO, Int64/Compact, locked/max/нехватку, stale, повторные подписки,
save failure/retry и настоящие pending/check/abandon состояния без выдачи.
Это структурные EditMode-проверки, не визуальная или игровая приемка.
Владелец проверяет 1206×2622 и 1080×1920 с Safe Area: читаемость RU/EN,
прокрутку до пакетов, слои/нажатия, покупки/возврат из Reset/reload и непрерывный бой.
Полный suite, Play/native UI/device, performance и боты не запускались; R10.6 открыта.
Исходная поставка `MAterials/UI Screens/Shop/R21/ExternalKit/` сохранена неизменно;
ее paper 110/111 не включены в результаты Unity-проверок.

## Уточнения владельца после визуального просмотра

Владелец одобрил общий вид и запросил две локальные правки (2026-11-01).
Карточка называется «Перенос экипировки» / Equipment carryover; эффект явно
указывает «Вещей после ресета: 0 → 1» / Items kept after Reset: 0 → 1.
Это число выбранных предметов экипировки, сохраняемых при ресете, а не инвентарь.
В HeaderRewardView полученные обе награды показываются кристаллом с наложенным
округлой ярко-зеленой галочкой `RewardCompletionCheck` с мягкой зеленой обводкой
и бликом, нарисованной UI-mesh без зависимости от шрифта или текстуры.
CompletionCheck — отдельный serialized MaskableGraphic без raycast;
создается также runtime при отсутствии и поддержан обоими authoring-путями.
Смена дня скрывает галочку и возвращает обычные состояния таймера/награды.
Это явное поручение владельца на изменение одной иконки HUD, без смены его геометрии.
Повторная компиляция: 0 ошибок/предупреждений; R21 UI 9/9 и R17 unified header 12/12.
[Evidence уточнений](Evidence/R21/OwnerCorrectionSummary.json). Визуальная проверка
этих двух правок остается владельцу; Play/device/performance/боты не запускались.

Дополнительное уточнение владельца: на всех шести кнопках цены и подтверждении
покупки используется отдельный Image кристалла из общего атласа вместо символа ♦.
`EnsurePriceIcons` поддерживает уже сохраненные R21-prefab без полной пересборки;
при Max/Locked иконка цены скрывается, а подпись занимает полную ширину кнопки.
Галочка наград выполнена в округлом casual-стиле; обе authoring-точки и runtime
используют RewardCompletionCheck. 21/21 повторных адресных проверок, compile 0/0:
[текущие evidence](Evidence/R21/CrystalCheckSummary.json).
