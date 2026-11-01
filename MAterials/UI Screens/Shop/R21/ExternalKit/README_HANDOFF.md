# R21_Result.zip — approved A / asset kit and paper assembly

**R21 — на проверке управляющего чата.** Владелец согласовал **основной вариант A**. Это продолжение первого R21 handoff: произведены PNG-ассеты, метаданные Unity, спецификация, независимые бумажные проверки. **Реального Unity-интерфейса/префаба в этом пакете нет.**

## Где смотреть результат

- `Previews/R21_Asset_ContactSheet.png` — единый лист 21 новых игровых спрайтов (превью, не исходник импорта).
- `Previews/R21_A_Paper_RU_1206x2622_Top.png` и `...Bottom.png` — эмуляция верхней/нижней прокрутки на первом разрешении.
- `Previews/R21_A_Paper_EN_1080x1920_Top.png` и `...Bottom.png` — 1080×1920 EN.
- `Previews/R21_A_Paper_RU_1206x2622_Modal.png` — подтверждение.
- `Previews/R21_A_Paper_RU_1206x2622_AdUnavailable.png` и `R21_A_Paper_EN_1080x1920_AdPending.png` — offline/ad состояния.
- `Previews/R21_A_Paper_1080x1920_Guides.png` — safe-area/window/scroll/nav направляющие.
- `Previews/Approved_Concept_A/` — ранее согласованный вариант A для сравнения с данной бумажной сборкой.

Скриншоты над бойцовским фоном используют **исторический R17 paper контекст** из входного проекта; ничего из них не выдаётся за настоящий Unity screenshot.

## Для переноса в Repository

1. `ChangedFiles/` — **только новые** `Assets/Project/Art/UI/R21_Shop/` (21 PNG + `.meta`, один `R21_Shop.meta`) и два новых актуальных Markdown файла `Docs/.../R21.md` и `Docs/.../R21_Shop_Visuals.md`. Существующие исходники/префабы/каталоги не менялись.
2. `DeletedFiles.txt`: нет.
3. `BASE_COMMIT.txt`: снимок проекта `2dd962ebe177e6d14bbd4577e66c898c133a7517`.
4. `Docs/` — byte-for-byte copy `ChangedFiles/Docs/` для прямого чтения.
5. `Sources/build_asset_kit.py`, `asset_manifest.json`, `layout_spec.json`, `Prompts_Used.txt` — производитель ресурсов, точные границы, происхождение и схема.
6. `Evidence/Paper_QA.json` — **110/111 уникальных** бумажных проверок. Один открытый крайний случай: длиннейший Int64 баланс в header wallet не читается ≥26 px без fallback; измерено 24 px. `Evidence/Artifact_SHA256.json` — hashes содержимого.

**Не запускались:** Unity 6000.6.5f1/CLI/компиляция/EditMode, runtime/Play/device/callback рекламного провайдера и визуальная приемка в настоящей игре. Нельзя считать магазины или игру реализованными, пока управляющий чат отдельно не интегрирует дочерние UI элементы магазина и не проведет профильные проверки. Ни merge, ни push не выполнялись.

**Дальше:** проверить картинки и Markdown, добавить новые PNG+meta в Unity, использовать `Sources/layout_spec.json` и действующий `ShopPanel`/`ShopScreenBuilder` для фактической верстки, не переписывать экономику или HUD, затем целевой Unity/EditMode и визуальная приемка владельца.
