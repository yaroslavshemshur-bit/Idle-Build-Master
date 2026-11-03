import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

// Source for the two approval-only icon sheets. Each tile is 64 × 64 source units.
// Preview CSS displays primary icons at 32 × 32 and derived icons at 28 × 28.
const out = path.dirname(fileURLToPath(import.meta.url));
const shapes = [
  // STR: clenched gauntlet
  '<path d="M17 37V25q0-5 5-5h3v-6q0-5 5-5t5 5v4q2-4 6-4 5 0 5 6v4q7-3 9 3 2 6-4 11l-7 15H28q-7-5-11-16Z"/><path d="M25 29h23M35 19v10M45 23v7" fill="none"/>',
  // VIT: heart
  '<path d="M32 53 12 35C-2 21 14 4 27 16l5 5 5-5C50 4 66 21 52 35Z"/><path d="M16 23q5-8 12-3" fill="none"/>',
  // AGI: swept wing
  '<path d="M9 43q24-3 41-29l-3 19q-9 17-31 20Z"/><path d="M18 40 47 25M25 47 46 31" fill="none"/>',
  // DEX: target
  '<circle cx="32" cy="32" r="19"/><circle cx="32" cy="32" r="8"/><path d="M32 5v14M32 45v14M5 32h14M45 32h14" fill="none"/>',
  // Min damage: short sword
  '<path d="m18 46 6-6 22-27 6-1-1 6-27 22-6 6Z"/><path d="m18 39 8 8M13 51l7-7" fill="none"/>',
  // Max damage: raised sword with star
  '<path d="m16 48 8-8 21-28 7-1-1 7-27 22-8 8Z"/><path d="m18 38 9 9M12 54l8-9M42 5l2-4 2 4 4 2-4 2-2 4-2-4-4-2Z" fill="none"/>',
  // Max HP: heart with pulse
  '<path d="M32 52 12 35C-1 22 13 7 27 17l5 5 5-5C51 7 65 22 52 35Z"/><path d="M13 33h9l4-7 5 13 4-7h15" fill="none"/>',
  // Regen: medical cross and ring
  '<circle cx="32" cy="32" r="22"/><path d="M27 16h10v11h11v10H37v11H27V37H16V27h11Z"/>',
  // Block: shield
  '<path d="M32 8 53 16v17q-2 13-21 22Q13 46 11 33V16Z"/><path d="M32 17 44 22v10q-1 7-12 13-11-6-12-13V22Z" fill="none"/>',
  // Accuracy: crosshair
  '<circle cx="32" cy="32" r="18"/><circle cx="32" cy="32" r="6"/><path d="M32 5v15M32 44v15M5 32h15M44 32h15" fill="none"/>',
  // Evasion: motion wing
  '<path d="M12 39q14-2 27-23l14-4-8 22q-8 15-27 19Z"/><path d="M8 21h16M5 29h15M7 47h9" fill="none"/>',
  // Speed: boot and speed streak
  '<path d="M25 11h19l-2 23 10 9v9H16q-6 0-6-6 0-4 5-6l12-8Z"/><path d="M10 18h11M7 26h14M9 34h12" fill="none"/>'
];
const colors = ['#f04435','#2dda57','#38a8ef','#ffc53f','#d8e0eb','#ffa43e','#22d951','#72dc66','#8da9cf','#f5c347','#4cb8f5','#d2b37e'];
function sheet(style) {
  const tiles = shapes.map((shape,i) => {
    const x=(i%4)*64,y=Math.floor(i/4)*64;
    const plate=style==='B'
      ? '<circle cx="32" cy="33" r="26" fill="#fff1d6" stroke="#bd8e34" stroke-width="4"/><circle cx="32" cy="33" r="22" fill="none" stroke="#344b6b" stroke-width="2"/>'
      : '<rect x="3" y="3" width="58" height="58" rx="15" fill="#fcf0dc" stroke="#684f53" stroke-width="3"/><path d="M9 12q3-5 9-5h30" fill="none" stroke="#fff" stroke-width="3" opacity=".7"/>';
    const fill=style==='B'?'#5792c5':colors[i];
    const stroke=style==='B'?'#24354f':'#35263a';
    const highlight=style==='B'?'#f8c44a':'#fff5ce';
    return `<g transform="translate(${x} ${y})">${plate}<g fill="${fill}" stroke="${stroke}" stroke-width="${style==='B'?3.6:4}" stroke-linecap="round" stroke-linejoin="round">${shape}</g><path d="M17 12q7-5 14-3" fill="none" stroke="${highlight}" stroke-width="2.5" opacity=".85"/></g>`;
  }).join('');
  return `<svg xmlns="http://www.w3.org/2000/svg" width="256" height="192" viewBox="0 0 256 192"><title>Approval icon set ${style}, 12 tiles, 64 by 64 source units</title>${tiles}</svg>\n`;
}
for(const style of ['A','B']) writeFileSync(path.join(out,`stats-set-${style}.svg`),sheet(style),'utf8');
writeFileSync(path.join(out,'icon-manifest.json'),JSON.stringify({
  status:'approval preview only',sourceTile:[64,64],previewPrimary:[32,32],previewDerived:[28,28],
  grid:[4,3],order:['STR','VIT','AGI','DEX','Min Damage','Max Damage','Max HP','Regen','Block','Accuracy','Evasion','Attack Speed'],
  sets:{A:'colored enamel square',B:'navy and gold round medallion'},
  referenceArt:'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/HeroScreen/PrimaryIcons and Owner'
},null,2)+'\n','utf8');
