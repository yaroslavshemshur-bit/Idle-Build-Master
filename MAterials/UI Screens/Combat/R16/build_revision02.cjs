// Reuse the unchanged R15 proof renderer; write only new revision evidence.
const fs = require('fs'), path = require('path'), Module = require('module');
let code = fs.readFileSync(path.join(__dirname, 'build_asset_proof.cjs'), 'utf8');
code = code.replace("checks=path.join(dir,'Checks')", "checks=path.join(dir,'Revision02')");
code = code.replace('R16/Candidate/GreenFields_B_master_2560.png', 'R16/Revision02/GreenFields_B_v2_source.png');
code = code.replace('groundTop=(1024-crop.sourceCrop.y)*k', 'groundTop=y+asset.h*0.58*k');
code = code.replaceAll('groundEnvelopeWithinLower60Percent', 'groundEnvelopeBelowObservedScenery');
code = code.replaceAll('R16 · КАНДИДАТ Б · НЕ КАДР UNITY', 'R16 · ФОН Б v2 · НЕ КАДР UNITY');
code = code.replaceAll('R16 · Б · луг у рощи · кандидат мастера', 'R16 · Б v2 · роща ближе к персонажам');
code = code.replace('Pending inspection of rendered sheets; object-free lower60 must be confirmed by visual review, not geometry alone.', 'Review rendered sheets. Ground boundary uses conservative observed source y=58%, not the superseded lower60 rule.');
code = code.replace('1254-to-2560 Lanczos3 upscale, not native 2560 detail.', 'Generated source used at native resolution; dimensions available in source metadata.');
const mod = new Module(path.join(__dirname, 'revision02_runtime.cjs'), module);
mod.filename = path.join(__dirname, 'revision02_runtime.cjs');
mod.paths = module.paths;
mod._compile(code, mod.filename);
