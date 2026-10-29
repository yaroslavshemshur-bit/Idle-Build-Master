// Refine the editable geometric components; originals in Assets/Sources are retained.
const fs=require('fs'),path=require('path');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const out=path.resolve(__dirname,'..');
const defs=`<defs>
<linearGradient id="row" x2="1" y2="1"><stop stop-color="#f7e8d9"/><stop offset=".45" stop-color="#f1ddc9"/><stop offset="1" stop-color="#e9cdb3"/></linearGradient>
<linearGradient id="red" x2="0" y2="1"><stop stop-color="#ff747d"/><stop offset=".22" stop-color="#ff3347"/><stop offset=".7" stop-color="#f51b2e"/><stop offset="1" stop-color="#d10b23"/></linearGradient>
<linearGradient id="green" x2="0" y2="1"><stop stop-color="#62ff45"/><stop offset=".35" stop-color="#16ef2b"/><stop offset="1" stop-color="#00c92e"/></linearGradient>
<linearGradient id="off" x2="0" y2="1"><stop stop-color="#797e91"/><stop offset=".55" stop-color="#9697aa"/><stop offset="1" stop-color="#afb1be"/></linearGradient>
<linearGradient id="knob" x2="0" y2="1"><stop stop-color="#fff"/><stop offset=".7" stop-color="#f5f7fb"/><stop offset="1" stop-color="#d8dde5"/></linearGradient>
<linearGradient id="tick" x2="0" y2="1"><stop stop-color="#6dff72"/><stop offset=".5" stop-color="#20ef4f"/><stop offset="1" stop-color="#00c941"/></linearGradient>
<linearGradient id="segment" x2="0" y2="1"><stop stop-color="#dfcdbc"/><stop offset="1" stop-color="#cbb3a0"/></linearGradient>
</defs>`;
const specs={};
async function emit(n,w,h,body,border,purpose,use){
const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${defs}${body}</svg>`;
fs.writeFileSync(path.join(__dirname,n+'.svg'),svg);
const b=await sharp(Buffer.from(svg)).resize(w*4,h*4).png().toBuffer();
await sharp(b).resize(w*2,h*2).extend({top:2,bottom:2,left:2,right:2,background:{r:0,g:0,b:0,alpha:0}}).png().toFile(path.join(out,n+'.png'));
specs[n]={size:[w*2+4,h*2+4],border:border.some(x=>x)?border.map(x=>x+2):border,purpose,reference_use_px:use,kind:'vector',pixels_per_unit_multiplier:2,origin:'Sources/'+n+'.svg',guard_px:2};
}
async function main(){
await emit('settings_row_inset',256,64,`<rect x="2" y="2" width="252" height="60" rx="15" fill="url(#row)" stroke="#d0b69f" stroke-width="3.5"/><path d="M19 5H237" stroke="#fff1e3" stroke-width="1" stroke-linecap="round"/>`,[38,38,38,38],'Внутренняя подложка строки / аккаунта с тёплой глубиной',[732,88]);
await emit('settings_close_red_base',84,84,`<rect x="2" y="2" width="80" height="80" rx="17" fill="#b30721" stroke="#171326" stroke-width="3.6"/><rect x="6" y="5" width="72" height="72" rx="13" fill="url(#red)" stroke="#ff6576" stroke-width="1.7"/><path d="M11 31V19Q11 10 22 10H61" stroke="#ffe4e9" stroke-width="3.5" fill="none" stroke-linecap="round"/><path d="M16 71H63Q74 71 74 62" fill="none" stroke="#b90820" stroke-width="3" stroke-linecap="round"/>`,[44,40,58,38],'Объёмная красная основа без крестика',[82,80]);
await emit('settings_close_cross',48,48,`<path d="M11 11L37 37M37 11L11 37" fill="none" stroke="#671923" stroke-width="18" stroke-linecap="round"/><path d="M11 11L37 37M37 11L11 37" fill="none" stroke="#fffdf7" stroke-width="11" stroke-linecap="round"/>`,[0,0,0,0],'Утолщённый белый крестик с тёмным контуром',[46,46]);
await emit('settings_connected_check',52,48,`<path d="M5 24Q8 19 12 22L21 30L38 7Q42 3 47 7Q51 11 48 16L28 42Q24 47 19 43L4 30Q2 27 5 24Z" fill="url(#tick)" stroke="#102c1d" stroke-width="4.5" stroke-linejoin="round"/><path d="M7 25L19 36M29 27L42 10" stroke="#a0ffb0" stroke-width="2.2" fill="none" stroke-linecap="round"/>`,[0,0,0,0],'Галочка с согласованной толщиной обводки',[48,42]);
for(const state of ['on','off']){
const edge=state==='on'?'#103b20':'#303342';
await emit('settings_toggle_'+state+'_base',104,60,`<rect x="2" y="2" width="100" height="56" rx="28" fill="url(#${state==='on'?'green':'off'})" stroke="${edge}" stroke-width="3.8"/><path d="M13 19Q19 8 31 8H73" fill="none" stroke="${state==='on'?'#9bff85':'#c7c9d4'}" stroke-width="2.2" stroke-linecap="round"/><path d="M15 44Q20 52 31 52H73Q87 52 93 43" fill="none" stroke="${state==='on'?'#00a92c':'#73788c'}" stroke-width="2.1" stroke-linecap="round"/><path d="M14 17L16 15M21 11L23 10" stroke="#f3fff0" stroke-width="3.8" stroke-linecap="round"/>`,[62,52,62,52],'Фон переключателя '+state+' с одним внешним контуром',[104,58]);
}
await emit('settings_toggle_thumb',48,48,`<circle cx="24" cy="24" r="22" fill="url(#knob)" stroke="#707986" stroke-width="2.4"/><path d="M11 17Q14 9 23 9" fill="none" stroke="#fff" stroke-width="2.5" stroke-linecap="round"/>`,[0,0,0,0],'Белая ручка с мягкой фаской без концентрических колец',[46,46]);
await emit('settings_segment_unselected',200,48,`<rect x="2" y="2" width="196" height="44" rx="11" fill="url(#segment)" stroke="#baa28f" stroke-width="2.2"/><path d="M14 5H186" stroke="#ead8c7" stroke-width="1" stroke-linecap="round"/>`,[28,28,28,28],'Тёплая основа невыбранного сегмента',[360,62]);
fs.writeFileSync(path.join(__dirname,'vector_specs.json'),JSON.stringify(specs,null,2));
}
main().catch(e=>{console.error(e);process.exit(1)});
