// Run from repository root after BuildPowerIconOptimization.cs completes.
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
const buildRoot = 'Builds/PowerIconASTC-Nov07';
const build = JSON.parse(fs.readFileSync(`${buildRoot}/BuildVerification.json`, 'utf8'));
const geometry = JSON.parse(fs.readFileSync(`${buildRoot}/AtlasVerification.json`, 'utf8'));
if (!build.success || !geometry.success || geometry.icons !== 79 || geometry.geometryCases !== 474 || geometry.pixelComparisonPerformed !== false)
  throw Error('Expected successful ASTC build and geometry-only verification');
function measure(file) {
  const b = fs.readFileSync(file);
  let end = b.length - 22;
  while (end >= Math.max(0, b.length - 65557) && b.readUInt32LE(end) !== 0x06054b50) end--;
  if (end < Math.max(0, b.length - 65557)) throw Error('ZIP directory not found');
  const count = b.readUInt16LE(end + 10); let pos = b.readUInt32LE(end + 16);
  const groups = {}, nativeEntries = [];
  for (let n = 0; n < count; n++) {
    if (b.readUInt32LE(pos) !== 0x02014b50) throw Error('Invalid ZIP directory');
    const len = b.readUInt16LE(pos + 28), name = b.toString('utf8', pos + 46, pos + 46 + len);
    const key = name.includes('sharedassets0') ? 'sharedassets0' : name.startsWith('lib/') ? 'nativeLibraries' : name.startsWith('assets/') ? 'otherAssets' : 'other';
    const row = groups[key] ??= { bytes: 0, compressedBytes: 0 };
    row.bytes += b.readUInt32LE(pos + 24); row.compressedBytes += b.readUInt32LE(pos + 20);
    if (key === 'nativeLibraries') nativeEntries.push({ name, crc32: b.readUInt32LE(pos + 16), bytes: b.readUInt32LE(pos + 24), compressedBytes: b.readUInt32LE(pos + 20) });
    pos += 46 + len + b.readUInt16LE(pos + 30) + b.readUInt16LE(pos + 32);
  }
  return { file: path.relative(process.cwd(), file).replaceAll('\\', '/'), bytes: b.length, sha256: crypto.createHash('sha256').update(b).digest('hex'), entries: count, groups, nativeEntries: nativeEntries.sort((a, b) => a.name.localeCompare(b.name)) };
}
const original = measure('Builds/Development-Status-Barrier-Nov06/IdleBuildMaster-Android-Development.apk');
const rgbaAtlas = measure('Builds/PowerIconOptimization-Nov06/Android/20261106-214228-6a5feb/IdleBuildMaster.apk');
const control = JSON.parse(fs.readFileSync(`${buildRoot}/Control-RGBA32/BuildVerification.json`, 'utf8'));
if (!control.success) throw Error('Controlled RGBA32 build failed');
const rgbaControl = measure(control.outputPath);
const astc = measure(build.outputPath);
const icons = build.packedAssets.flatMap(p => p.contents).filter(c => /PowerIcons|power_[ANP]/.test(c.sourceAssetPath));
const textures = icons.filter(c => c.type.startsWith('UnityEngine.Texture2D,'));
if (textures.length !== 4 || !textures.every(t => /ASTC 4x4/.test(t.sourceAssetPath))) throw Error('Expected four actual ASTC4x4 atlas textures in BuildReport');
const result = {
  original, rgbaAtlas, rgbaControl, astc,
  savingsVsOriginal: { bytes: original.bytes - astc.bytes, percent: (original.bytes - astc.bytes) / original.bytes * 100 },
  savingsVsRgbaAtlas: { bytes: rgbaAtlas.bytes - astc.bytes, percent: (rgbaAtlas.bytes - astc.bytes) / rgbaAtlas.bytes * 100 },
  savingsVsRgbaControl: { bytes: rgbaControl.bytes - astc.bytes, percent: (rgbaControl.bytes - astc.bytes) / rgbaControl.bytes * 100 },
  texturePayload: { originalRgbaBytes: geometry.originalBytes, rgbaAtlasBytes: 58720256, astcAtlasBytes: geometry.atlasBytes },
  build: { success: build.success, seconds: build.seconds, errors: build.totalErrors, warnings: build.totalWarnings, errorMessages: build.errorMessages },
  geometry: { icons: geometry.icons, cases: geometry.geometryCases, success: geometry.success, pixelComparisonPerformed: false },
  nativeLibrariesMatchControl: JSON.stringify(astc.nativeEntries) === JSON.stringify(rgbaControl.nativeEntries),
  packedTextures: textures, packedSpriteCount: icons.filter(c => c.type.startsWith('UnityEngine.Sprite,')).length,
  qualityComparison: 'Deferred at owner request; no visual or device quality claim.'
};
const out = 'Docs/Technical/PowerIconASTC20261107'; fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(`${out}/Measurements.json`, JSON.stringify(result, null, 2) + '\n');
fs.copyFileSync(`${buildRoot}/AtlasVerification.json`, `${out}/GeometryVerification.json`);
console.log(JSON.stringify({ original: original.bytes, rgba: rgbaAtlas.bytes, rgbaControl: rgbaControl.bytes, astc: astc.bytes, savingsVsOriginal: result.savingsVsOriginal, savingsVsRgbaControl: result.savingsVsRgbaControl, build: result.build, textures }, null, 2));
