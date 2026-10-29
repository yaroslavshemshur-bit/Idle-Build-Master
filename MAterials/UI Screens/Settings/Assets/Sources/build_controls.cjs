// Editable geometric UI sources. Run with the bundled Node runtime; no Unity changes.
const fs = require('fs');
const path = require('path');
const sharp = require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const root = path.resolve(__dirname, '..');
const navy = '#11152c';
const defs = `<defs>
 <linearGradient id="red" x2="0" y2="1"><stop stop-color="#ff686d"/><stop offset=".48" stop-color="#ff293c"/><stop offset="1" stop-color="#d90824"/></linearGradient>
 <linearGradient id="blue" x2="0" y2="1"><stop stop-color="#01d9ff"/><stop offset=".5" stop-color="#06b9ff"/><stop offset="1" stop-color="#0086f5"/></linearGradient>
 <linearGradient id="track" x2="0" y2="1"><stop stop-color="#25314b"/><stop offset="1" stop-color="#45546d"/></linearGradient>
 <linearGradient id="green" x2="0" y2="1"><stop stop-color="#6aff54"/><stop offset=".5" stop-color="#13e92e"/><stop offset="1" stop-color="#00b925"/></linearGradient>
 <linearGradient id="off" x2="0" y2="1"><stop stop-color="#9c9cad"/><stop offset="1" stop-color="#767b8d"/></linearGradient>
 <linearGradient id="white" x2="0" y2="1"><stop stop-color="#ffffff"/><stop offset=".65" stop-color="#f4f5fb"/><stop offset="1" stop-color="#d0d4e0"/></linearGradient>
 <linearGradient id="beige" x2="0" y2="1"><stop stop-color="#f4e2ce"/><stop offset="1" stop-color="#ebd7c2"/></linearGradient>
 <linearGradient id="frame" x2="0" y2="1"><stop stop-color="#c6a176"/><stop offset="1" stop-color="#9f7652"/></linearGradient>
 <linearGradient id="tick" x2="0" y2="1"><stop stop-color="#63ff76"/><stop offset="1" stop-color="#00bf3d"/></linearGradient>
</defs>`;
const specs = {};
async function emit(name, w, h, body, use, border=[0,0,0,0], purpose='') {
 const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${defs}${body}</svg>`;
 fs.writeFileSync(path.join(__dirname, name+'.svg'), svg);
 // Render at 4x before resolving to 2x, preserving subpixel edge coverage.
 await sharp(Buffer.from(svg)).resize(w*4,h*4).png().toBuffer().then(b=>sharp(b).resize(w*2,h*2).extend({top:2,bottom:2,left:2,right:2,background:{r:0,g:0,b:0,alpha:0}}).png().toFile(path.join(root,name+'.png')));
 specs[name] = {size:[w*2+4,h*2+4],reference_use_px:use,border:border.some(v=>v)?border.map(v=>v+2):border,purpose,origin:'Sources/'+name+'.svg',kind:'vector',guard_px:2};
}
async function main(){
 await emit('settings_row_inset',256,64,`<rect x="2" y="2" width="252" height="60" rx="15" fill="url(#beige)" stroke="#ceb7a1" stroke-width="3"/><path d="M19 5H237" stroke="#fff0de" stroke-width="1.5" stroke-linecap="round"/>`,[732,88],[36,36,36,36],'Внутренняя подложка строки / карточки аккаунта');
 await emit('settings_close_red_base',84,84,`<rect x="2" y="2" width="80" height="80" rx="17" fill="#a00019" stroke="${navy}" stroke-width="3"/><rect x="6" y="5" width="72" height="72" rx="13" fill="url(#red)" stroke="#ff7580" stroke-width="2"/><path d="M12 29V19Q12 11 22 11H60" fill="none" stroke="#ffdce3" stroke-width="4" stroke-linecap="round"/><path d="M14 67Q14 72 22 72H62Q73 72 73 61" fill="none" stroke="#c40020" stroke-width="3"/>`,[82,80],[44,40,56,36],'Красная основа кнопки закрытия, символ отдельно');
 await emit('settings_close_cross',48,48,`<path d="M12 7L24 19L36 7Q38 5 41 8L42 9Q45 12 42 15L30 27L42 39Q44 41 41 44Q38 47 35 44L23 32L11 44Q8 47 5 44Q2 41 5 38L17 26L5 14Q2 11 5 8L6 7Q9 4 12 7Z" transform="translate(1 -2)" fill="#fffdf7" stroke="#762127" stroke-width="3" stroke-linejoin="round"/>`,[46,46],[0,0,0,0],'Отдельный белый крестик с тёмной обводкой');
 const account=`<circle cx="24" cy="15" r="11"/><path d="M5 44V39Q5 27 18 26H30Q43 27 43 39V44Q24 47 5 44Z"/>`;
 await emit('settings_icon_account',48,48,`<g fill="#38445f" stroke="#242e48" stroke-width="1.5">${account}</g>`,[36,38],[0,0,0,0],'Силуэт аккаунта, не логотип провайдера');
 await emit('settings_icon_language_header',52,52,`<g stroke="#151c4a" stroke-width="3.5" fill="none"><circle cx="26" cy="26" r="22"/><ellipse cx="26" cy="26" rx="10" ry="22"/><path d="M5 20H47M5 32H47M26 4V48"/></g>`,[46,46],[0,0,0,0],'Линейный глобус заголовка языка');
 await emit('settings_connected_check',52,48,`<path d="M5 23Q8 19 12 22L21 30L38 7Q42 2 47 7Q52 11 48 16L28 42Q24 47 19 43L4 30Q1 27 5 23Z" fill="url(#tick)" stroke="#082c1a" stroke-width="3" stroke-linejoin="round"/><path d="M8 24L20 35L41 9" fill="none" stroke="#b6ffc1" stroke-width="2.5" stroke-linecap="round"/>`,[48,42],[0,0,0,0],'Галочка статуса подключения');
 await emit('settings_arrow_right',24,40,`<path d="M6 6L19 20L6 34" stroke="#0755db" stroke-width="7" fill="none" stroke-linecap="round" stroke-linejoin="round"/><path d="M5 5L18 19" stroke="#4d95ff" stroke-width="1.3" fill="none" stroke-linecap="round"/>`,[22,34],[0,0,0,0],'Стрелка перехода языка');
 await emit('settings_avatar_frame',152,152,`<rect x="3" y="3" width="146" height="146" rx="16" fill="none" stroke="#3d281a" stroke-width="4"/><rect x="7" y="7" width="138" height="138" rx="12" fill="none" stroke="url(#frame)" stroke-width="5"/><path d="M17 9H135" stroke="#e1bc8c" stroke-width="2" stroke-linecap="round"/>`,[152,146],[44,44,44,44],'Рамка аватара: центр прозрачен, накладывается над маской');
 await emit('settings_avatar_placeholder',140,140,`<rect x="1" y="1" width="138" height="138" rx="12" fill="url(#beige)"/><g fill="#b5987f" stroke="#9c7d64" stroke-width="1.5"><circle cx="70" cy="48" r="23"/><path d="M28 119V108Q28 79 56 78H84Q112 79 112 108V119Q70 127 28 119Z"/></g>`,[138,132],[0,0,0,0],'Нейтральная непрозрачная заглушка; заменяется динамическим аватаром');
 await emit('settings_slider_track',160,30,`<rect x="2" y="2" width="156" height="26" rx="13" fill="url(#track)" stroke="${navy}" stroke-width="3"/><path d="M18 6H143" stroke="#64718d" stroke-width="1.5" stroke-linecap="round"/>`,[308,28],[32,26,32,26],'Неподвижная полная дорожка ползунка');
 await emit('settings_slider_fill',160,24,`<rect x="1" y="1" width="158" height="22" rx="11" fill="url(#blue)"/><path d="M12 4H149" stroke="#77f4ff" stroke-width="2" stroke-linecap="round"/><path d="M8 6L11 4" stroke="#eeffff" stroke-width="3" stroke-linecap="round"/>`,[300,22],[24,20,24,20],'Голубое заполнение, без чисел и бегунка');
 await emit('settings_slider_thumb',48,48,`<circle cx="24" cy="24" r="22" fill="url(#blue)" stroke="${navy}" stroke-width="3"/><circle cx="24" cy="24" r="17" fill="none" stroke="#23e6ff" stroke-width="2"/><path d="M11 16Q13 10 20 9" stroke="#edffff" stroke-width="5" fill="none" stroke-linecap="round"/>`,[46,46],[0,0,0,0],'Отдельный круглый бегунок звука');
 for(const state of ['on','off']){
  const fill=state==='on'?'green':'off',border=state==='on'?'#063919':'#323447',inner=state==='on'?'#92ff8a':'#bfc2d0';
  await emit('settings_toggle_'+state+'_base',104,60,`<rect x="2" y="2" width="100" height="56" rx="28" fill="url(#${fill})" stroke="${border}" stroke-width="3"/><rect x="7" y="7" width="90" height="46" rx="23" fill="none" stroke="${inner}" stroke-width="2"/><path d="M14 20L17 16M22 12L25 11" stroke="#f1ffeb" stroke-width="3.5" stroke-linecap="round"/>`,[104,58],[60,52,60,52],'Фон переключателя '+state+', без ручки и текста');
 }
 await emit('settings_toggle_thumb',48,48,`<circle cx="24" cy="24" r="22" fill="url(#white)" stroke="#637080" stroke-width="2.5"/><circle cx="24" cy="24" r="18" fill="none" stroke="#ffffff" stroke-width="1.5"/><path d="M11 17Q13 10 20 10" stroke="#ffffff" stroke-width="3" fill="none" stroke-linecap="round"/>`,[46,46],[0,0,0,0],'Общая ручка переключателей, позиция задаётся Unity');
 fs.writeFileSync(path.join(__dirname,'vector_specs.json'),JSON.stringify(specs,null,2));
}
main().catch(e=>{console.error(e);process.exit(1)});
