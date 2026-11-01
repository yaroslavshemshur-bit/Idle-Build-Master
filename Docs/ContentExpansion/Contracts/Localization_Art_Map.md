# CE01 — фактические localization и art bindings

## Локализация

Production: Scripts/Presentation/UI/PowerPresentationCatalog.cs: Project задаёт NameKey=power.Id, DescriptionKey=power.Id+".description", IconId=power.Id и PowerDescriptionData. PowerChoiceCardData.Description при Power!=null использует PowerDescriptionText.Format, а не sample description. PowerChoiceCardView вызывает GameLocalization.Text(NameKey). Editor/UI/PowersBrowserChecks.cs:48–49 выбирает powers.browser.sample.Pxxx.name/description для P011+. Эти тексты существуют, но не подключены к production и не доказывают актуальность полного эффекта.

EquipmentCardView.ItemTitle использует definition ID; эффекты — equipment.effect.<effectId>. CollectionCardView и CollectionsPanelPresenter используют Cxxx, Cxxx.source/rule/effect. Полные новые effect IDs ещё не утверждены реализацией; их ключи — gap CE14.

Фактическая проверка кандидатов в обеих локалях (present не означает production binding):

```text
LOCALIZATION | ID | existing RU/EN | absent RU/EN
P011 ru: present=powers.browser.sample.P011.name,powers.browser.sample.P011.description; absent=P011,P011.description | en: present=powers.browser.sample.P011.name,powers.browser.sample.P011.description; absent=P011,P011.description
P012 ru: present=powers.browser.sample.P012.name,powers.browser.sample.P012.description; absent=P012,P012.description | en: present=powers.browser.sample.P012.name,powers.browser.sample.P012.description; absent=P012,P012.description
P013 ru: present=powers.browser.sample.P013.name,powers.browser.sample.P013.description; absent=P013,P013.description | en: present=powers.browser.sample.P013.name,powers.browser.sample.P013.description; absent=P013,P013.description
P014 ru: present=powers.browser.sample.P014.name,powers.browser.sample.P014.description; absent=P014,P014.description | en: present=powers.browser.sample.P014.name,powers.browser.sample.P014.description; absent=P014,P014.description
P015 ru: present=powers.browser.sample.P015.name,powers.browser.sample.P015.description; absent=P015,P015.description | en: present=powers.browser.sample.P015.name,powers.browser.sample.P015.description; absent=P015,P015.description
P016 ru: present=powers.browser.sample.P016.name,powers.browser.sample.P016.description; absent=P016,P016.description | en: present=powers.browser.sample.P016.name,powers.browser.sample.P016.description; absent=P016,P016.description
P017 ru: present=powers.browser.sample.P017.name,powers.browser.sample.P017.description; absent=P017,P017.description | en: present=powers.browser.sample.P017.name,powers.browser.sample.P017.description; absent=P017,P017.description
P018 ru: present=powers.browser.sample.P018.name,powers.browser.sample.P018.description; absent=P018,P018.description | en: present=powers.browser.sample.P018.name,powers.browser.sample.P018.description; absent=P018,P018.description
P019 ru: present=powers.browser.sample.P019.name,powers.browser.sample.P019.description; absent=P019,P019.description | en: present=powers.browser.sample.P019.name,powers.browser.sample.P019.description; absent=P019,P019.description
P020 ru: present=powers.browser.sample.P020.name,powers.browser.sample.P020.description; absent=P020,P020.description | en: present=powers.browser.sample.P020.name,powers.browser.sample.P020.description; absent=P020,P020.description
P021 ru: present=powers.browser.sample.P021.name,powers.browser.sample.P021.description; absent=P021,P021.description | en: present=powers.browser.sample.P021.name,powers.browser.sample.P021.description; absent=P021,P021.description
P022 ru: present=powers.browser.sample.P022.name,powers.browser.sample.P022.description; absent=P022,P022.description | en: present=powers.browser.sample.P022.name,powers.browser.sample.P022.description; absent=P022,P022.description
P023 ru: present=powers.browser.sample.P023.name,powers.browser.sample.P023.description; absent=P023,P023.description | en: present=powers.browser.sample.P023.name,powers.browser.sample.P023.description; absent=P023,P023.description
P024 ru: present=powers.browser.sample.P024.name,powers.browser.sample.P024.description; absent=P024,P024.description | en: present=powers.browser.sample.P024.name,powers.browser.sample.P024.description; absent=P024,P024.description
P025 ru: present=powers.browser.sample.P025.name,powers.browser.sample.P025.description; absent=P025,P025.description | en: present=powers.browser.sample.P025.name,powers.browser.sample.P025.description; absent=P025,P025.description
quarry-sigil ru: present=; absent=quarry-sigil | en: present=; absent=quarry-sigil
scout-charm ru: present=; absent=scout-charm | en: present=; absent=scout-charm
warden-heart ru: present=; absent=warden-heart | en: present=; absent=warden-heart
C006 ru: present=C006,C006.source,C006.rule,C006.effect; absent= | en: present=C006,C006.source,C006.rule,C006.effect; absent=
C007 ru: present=C007,C007.source,C007.rule,C007.effect; absent= | en: present=C007,C007.source,C007.rule,C007.effect; absent=
C008 ru: present=C008,C008.source,C008.rule,C008.effect; absent= | en: present=C008,C008.source,C008.rule,C008.effect; absent=
location-02 ru: present=; absent=location-02 | en: present=; absent=location-02
location-03 ru: present=; absent=location-03 | en: present=; absent=location-03
location-04 ru: present=; absent=location-04 | en: present=; absent=location-04
```

## Content → art

Каталоги находятся в Assets/Project/Content/Authoring/Presentation. Поля ниже — реальные serialized bindings, не оценка качества изображения. PowerPresentationCatalog.IconFor использует entries[powerId].icon либо fallbackIcon; PowerChoiceCatalog.IconFor(..., production=true) выбирает presentation, иначе preview icons. CollectionsCatalog entries[id].icon — production; EquipmentScreenCatalog itemIcons[id].sprite — production. HeroScreenCatalog locationBackdrops/locationId и WorldScreenCatalog location.thumbnail/location.stage — production.

| Каталог | Раздел | Content ID / ключ | Поле | GUID + fileID |
|---|---|---|---|---|
| CollectionsCatalog.asset | entries | C001 | icon | {fileID: 21300000, guid: f098b41601c12d648bc7c34d11a2a30b, type: 3} |
| CollectionsCatalog.asset | entries | C002 | icon | {fileID: 21300000, guid: 479faf226ad2f1641bc8e8762054dd54, type: 3} |
| CollectionsCatalog.asset | entries | C003 | icon | {fileID: 21300000, guid: ad399a3ac66e0a3408e9b1f4ef4f23fe, type: 3} |
| CollectionsCatalog.asset | entries | C004 | icon | {fileID: 21300000, guid: fb2758f2781436c4dbcf324f2f1f66f8, type: 3} |
| CollectionsCatalog.asset | entries | C005 | icon | {fileID: 21300000, guid: 3f20c402e2cc2a04f951016c3463710f, type: 3} |
| CollectionsCatalog.asset | entries | C006 | icon | {fileID: -5747993312841894129, guid: ce79fde9dde262246a00113a9954b2a9, type: 3} |
| CollectionsCatalog.asset | entries | C007 | icon | {fileID: -7897601467819091056, guid: ce79fde9dde262246a00113a9954b2a9, type: 3} |
| CollectionsCatalog.asset | entries | C008 | icon | {fileID: -3291377056357040535, guid: ce79fde9dde262246a00113a9954b2a9, type: 3} |
| EquipmentScreenCatalog.asset | itemIcons | procedural-weapon | sprite | {fileID: 21300000, guid: 723af7865bd4b5542a415b0212e79d79, type: 3} |
| EquipmentScreenCatalog.asset | itemIcons | procedural-head | sprite | {fileID: 21300000, guid: 229c71d86c1f2bf4391bf8d690421a97, type: 3} |
| EquipmentScreenCatalog.asset | itemIcons | procedural-chest | sprite | {fileID: 21300000, guid: 6537641d6c9285b49b77a22b62976c1f, type: 3} |
| EquipmentScreenCatalog.asset | itemIcons | procedural-gloves | sprite | {fileID: 21300000, guid: b35fef6eebab99b4993bd22d4a6632b2, type: 3} |
| EquipmentScreenCatalog.asset | itemIcons | procedural-boots | sprite | {fileID: 21300000, guid: 811dd6e48f85d3c409dbb9b8154f3a1f, type: 3} |
| EquipmentScreenCatalog.asset | itemIcons | procedural-accessory | sprite | {fileID: 21300000, guid: 1aae79cde60f5494ba062e70ac41cf5a, type: 3} |
| EquipmentScreenCatalog.asset | itemIcons | hobgoblin-bulwark | sprite | {fileID: 21300000, guid: 3f20c402e2cc2a04f951016c3463710f, type: 3} |
| EquipmentScreenCatalog.asset | effectIcons | item.hobgoblin-bulwark | sprite | {fileID: 21300000, guid: eaa5d93ecca17b347a478fb34db4fc8e, type: 3} |
| HeroScreenCatalog.asset | locationBackdrops | location-01 | sprite | {fileID: 21300000, guid: 3f6c23fee1c10214a809bf117f17cfa6, type: 3} |
| HeroScreenCatalog.asset | fallback | * | backdrop | {fileID: 21300000, guid: 3f6c23fee1c10214a809bf117f17cfa6, type: 3} |
| PowerChoicePresentation.asset | fallback | * | fallbackIcon | {fileID: 21300000, guid: a77d8e58a2fd7674289710b2c526cd08, type: 3} |
| PowerChoicePresentation.asset | entries | P001 | icon | {fileID: 21300000, guid: ecc275f76de3e2241b5d9e8531348668, type: 3} |
| PowerChoicePresentation.asset | entries | P002 | icon | {fileID: 21300000, guid: 318636e5c4133534a82eccab7df3e26a, type: 3} |
| PowerChoicePresentation.asset | entries | P003 | icon | {fileID: 21300000, guid: b999d8226fdfa1e4cb793e8e93a30458, type: 3} |
| PowerChoicePresentation.asset | entries | P004 | icon | {fileID: 21300000, guid: f1f37f07da8254f49b03b124df66c2d6, type: 3} |
| PowerChoicePresentation.asset | entries | P005 | icon | {fileID: 21300000, guid: 4ddf9229dc3313d42a1b993a108abe31, type: 3} |
| PowerChoicePresentation.asset | entries | P006 | icon | {fileID: 21300000, guid: b040a9f2c5e37354a8266f906fdbb4d3, type: 3} |
| PowerChoicePresentation.asset | entries | P007 | icon | {fileID: 21300000, guid: 60c6b1f31f232014fa93ff8fd70cdbec, type: 3} |
| PowerChoicePresentation.asset | entries | P008 | icon | {fileID: 21300000, guid: be3a548f6d9c2e54babccba31822f932, type: 3} |
| PowerChoicePresentation.asset | entries | P009 | icon | {fileID: 21300000, guid: 2edf20a0a5423b849925825dc9aa2b1e, type: 3} |
| PowerChoicePresentation.asset | entries | P010 | icon | {fileID: 21300000, guid: f31c6e9e31467b042b981f29ea016ac0, type: 3} |
| PowersBrowserPresentation.asset | fallback | * | fallbackIcon | {fileID: 21300000, guid: a77d8e58a2fd7674289710b2c526cd08, type: 3} |
| PowersBrowserPresentation.asset | entries | P001 | icon | {fileID: 21300000, guid: ecc275f76de3e2241b5d9e8531348668, type: 3} |
| PowersBrowserPresentation.asset | entries | P002 | icon | {fileID: 21300000, guid: 318636e5c4133534a82eccab7df3e26a, type: 3} |
| PowersBrowserPresentation.asset | entries | P003 | icon | {fileID: 21300000, guid: b999d8226fdfa1e4cb793e8e93a30458, type: 3} |
| PowersBrowserPresentation.asset | entries | P004 | icon | {fileID: 21300000, guid: f1f37f07da8254f49b03b124df66c2d6, type: 3} |
| PowersBrowserPresentation.asset | entries | P005 | icon | {fileID: 21300000, guid: 4ddf9229dc3313d42a1b993a108abe31, type: 3} |
| PowersBrowserPresentation.asset | entries | P006 | icon | {fileID: 21300000, guid: b040a9f2c5e37354a8266f906fdbb4d3, type: 3} |
| PowersBrowserPresentation.asset | entries | P007 | icon | {fileID: 21300000, guid: 60c6b1f31f232014fa93ff8fd70cdbec, type: 3} |
| PowersBrowserPresentation.asset | entries | P008 | icon | {fileID: 21300000, guid: be3a548f6d9c2e54babccba31822f932, type: 3} |
| PowersBrowserPresentation.asset | entries | P009 | icon | {fileID: 21300000, guid: 2edf20a0a5423b849925825dc9aa2b1e, type: 3} |
| PowersBrowserPresentation.asset | entries | P010 | icon | {fileID: 21300000, guid: f31c6e9e31467b042b981f29ea016ac0, type: 3} |
| WorldScreenCatalog.asset | art | location.thumbnail.location-01 | sprite | {fileID: 21300000, guid: aff0770a22e7d0c47910648c9a632992, type: 3} |
| WorldScreenCatalog.asset | art | location.stage.location-01 | sprite | {fileID: 21300000, guid: 434e6a8813c0b854b968437bef9c6709, type: 3} |

| Добавляемый контент | Production binding |
|---|---|
| P011–P025 | entries отсутствуют в обоих Power presentation; будет fallbackIcon, не отдельная иконка |
| quarry-sigil / scout-charm / warden-heart | itemIcons отсутствуют; будущие effectIcons также не назначены |
| location-02..04 | locationBackdrops, location.thumbnail и location.stage отсутствуют; общий backdrop не означает утверждённое назначение |

C006–C008 имеют serialized иконки в CollectionsCatalog (см. таблицу), хотя источники предметов ещё недоступны. Их наличие не доказывает готовность предметного арта. Preview PowerChoiceCatalog.icons не является production mapping; все эти записи сохранены в CE01_Binding_Evidence.txt отдельно от presentation. Art_Bindings.txt — старое сырое приложение, не карта.
