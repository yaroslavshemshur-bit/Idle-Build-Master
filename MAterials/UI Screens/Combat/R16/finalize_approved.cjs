// Records explicit owner approval and copies the tested PNG without modifying pixels.
const fs=require('fs'),path=require('path'),crypto=require('crypto');
const dir=__dirname,repo=path.resolve(dir,'../../../..'),sha=b=>crypto.createHash('sha256').update(b).digest('hex');
const source=path.join(dir,'Candidate/GreenFields_B_master_2560.png'),bytes=fs.readFileSync(source),e=JSON.parse(fs.readFileSync(path.join(dir,'Checks/B_Asset_Evidence.json')));
if(sha(bytes)!==e.assetSha256)throw Error('Candidate differs from tested asset.');
const final=path.join(dir,'Final');fs.mkdirSync(final,{recursive:true});
const name='location_01_green_fields_master_2560.png';fs.writeFileSync(path.join(final,name),bytes);
fs.writeFileSync(path.join(final,'Manifest.json'),JSON.stringify({file:name,sha256:sha(bytes),width:2560,height:2560,format:'PNG RGB',colorSpace:'sRGB with ICC',alpha:false,source:'../Variants/B_Meadow_Edge_source.png',sourceResolution:[1254,1254],preparation:'Uniform Lanczos3 resize; no crop or repaint; upscale, not native 2560 detail.',approval:{date:'2026-10-31',ownerMessage:'Принимаю фон Б',direction:'Б — луг у рощи'},sameBytesAsTestedCandidate:true,importFileIsMaster:true,secondCropRequired:false,crop:'cover, centered horizontally, bottom aligned; exact formulas in R15',evidence:'../Checks/B_Asset_Evidence.json',scope:'R16-assets only; no Unity integration.'},null,2)+'\n');
function edit(file,replacements){const p=path.join(repo,file);let s=fs.readFileSync(p,'utf8');for(const [a,b] of replacements){if(!s.includes(a))throw Error('Missing text in '+file+': '+a);s=s.replace(a,b);}fs.writeFileSync(p,s);}
edit('Docs/UI/R16_Background_Assets.md',[
 ['**направление Б выбрано владельцем; кандидат мастера проверен и ожидает окончательной визуальной приёмки**','**фон Б «луг у рощи» явно принят владельцем 2026-10-31 («Принимаю фон Б»); R16-assets — на проверке управляющего чата**'],
 ['## Подготовленный кандидат','## Принятый финальный ассет'],
 ['[GreenFields_B_master_2560.png](../../MAterials/UI%20Screens/Combat/R16/Candidate/GreenFields_B_master_2560.png)','[location_01_green_fields_master_2560.png](../../MAterials/UI%20Screens/Combat/R16/Final/location_01_green_fields_master_2560.png)'],
 ['## Проверка кандидата','## Проверка принятого фона'],
 ['Пока окончательная визуальная приёмка владельца не получена, файл остаётся в Candidate. После приёмки будет назначен однозначный путь Final; промежуточные материалы не импортировать.','Финальный PNG побайтно совпадает с проверенным кандидатом. Единственный файл для импорта — `Final/location_01_green_fields_master_2560.png`; он одновременно является мастером. [Manifest с приёмкой и SHA-256](../../MAterials/UI%20Screens/Combat/R16/Final/Manifest.json), [README финальных файлов](../../MAterials/UI%20Screens/Combat/R16/Final/README.md). Candidate/Variants сохраняют происхождение; они не являются альтернативными файлами для интеграции. Отдельный второй crop не создан.']
]);
edit('Docs/Правки/Reports/R16-assets.md',[
 ['Предлагаемый статус: кандидат фона Б проверен, ожидает финальной визуальной приёмки владельцем; вся R16 не завершена.','Предлагаемый статус: **R16-assets — на проверке управляющего чата**; вся R16 не завершена.'],
 ['Владелец явно выбрал направление Б — луг у рощи. Окончательная приёмка подготовленного мастера ещё ожидается.','Владелец явно принял готовый фон Б — луг у рощи: «Принимаю фон Б», 2026-10-31.'],
 ['Подготовлен кандидат 2560×2560','Принят мастер 2560×2560'],
 ['Коммитов задачи пока нет; новые материалы и документы не закоммичены. Коммит — после визуального согласования и проверки по заданию.','Материалы подготовлены к scoped-коммиту; хеш сдачи будет записан после фиксации.'],
 ['Проверочные листы и evidence перечислены в контракте. R15-материалы не перезаписывались.','Финальный файл: `MAterials/UI Screens/Combat/R16/Final/location_01_green_fields_master_2560.png`; мастер и PNG для импорта совпадают. SHA-256 совпадает с проверенным кандидатом. Проверочные листы/evidence перечислены в контракте; R15 не перезаписывалась.']
]);
edit('MAterials/UI Screens/Combat/R16/README.md',[
 ['Статус: владелец выбрал Б; подготовленный мастер **ожидает окончательной визуальной приёмки**.','Статус: **фон Б принят владельцем 2026-10-31**. Для интеграции использовать только `Final/location_01_green_fields_master_2560.png`; [Final/README.md](Final/README.md) содержит краткую передачу.'],
 ['`Checks/` — предварительные проверки; не кадры Unity и не разрешение на импорт.','`Checks/` — проверочные листы принятого фона; не кадры Unity.'],
 ['После окончательной приёмки путь финального ассета будет явно выделен отдельно.','Финальный PNG побайтно совпадает с проверенным кандидатом; Manifest в Final фиксирует приёмку и хеш.']
]);
edit('MAterials/UI Screens/Combat/R16/Candidate/README.md',[
 ['Направление выбрано владельцем. Подготовленный мастер ожидает окончательной визуальной приёмки. До неё этот каталог не является финальным заданием на импорт.','Фон принят владельцем 2026-10-31. Этот каталог сохраняет проверенный кандидат для воспроизведения; итоговый файл для импорта находится в `../Final/` и побайтно совпадает с ним.']
]);
edit('MAterials/UI Screens/Combat/R16/Checks/Visual_Review.md',[
 ['окончательная приёмка владельца ожидается.','окончательная приёмка владельца получена 2026-10-31: «Принимаю фон Б».']
]);
console.log(JSON.stringify({final:name,sha256:sha(bytes),sameAsEvidence:true}));
