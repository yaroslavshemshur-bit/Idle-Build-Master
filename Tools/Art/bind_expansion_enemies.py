"""Bind finished expansion enemy PNGs to the existing combat and world entries."""
import argparse
import re
import uuid
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "Unity Project [Idle build master]" / "IdleRPGBuildMaster" / "Assets" / "Project"
ART = PROJECT / "Art/UI"
CATALOGS = PROJECT / "Content/Authoring/Presentation"
ID = r"location-0[234]\.(?:slot-\d{3}\.[\w-]+|quarry-overseer|raider-captain|citadel-warden)"
FIELDS = ("x", "y", "width", "height")


def read(path):
    return path.read_bytes().decode("utf-8")


def write(path, content):
    data = content.encode("utf-8")
    if not path.exists() or path.read_bytes() != data:
        path.write_bytes(data)


def key_for(enemy):
    location, *parts = enemy.split(".")
    role = parts[-1].rsplit("-", 1)[0].replace("-", "_") if len(parts) == 2 else "boss"
    return "l" + location[-2:] + "_" + role


def sprite(path):
    with Image.open(path) as im:
        if im.mode != "RGBA" or max(im.size) > 1024:
            raise ValueError(f"{path.name}: expected RGBA, longest side <=1024, got {im.mode} {im.size}")
        width, height = im.size
        alpha = im.getchannel("A")
        # Match the production layout's visible silhouette, ignoring near-transparent matte.
        box = alpha.point(lambda a: 255 if a >= 8 else 0).getbbox()
        if box is None or alpha.getextrema() != (0, 255):
            raise ValueError(f"{path.name}: missing transparent or opaque pixels")
    meta = path.with_suffix(".png.meta")
    existing = re.search(r"^guid: (\w+)", read(meta), re.M) if meta.exists() else None
    guid = existing[1] if existing else uuid.uuid5(uuid.NAMESPACE_URL, "ibm.art/" + path.name).hex
    template = read(ART / "ContentExpansion/enemy_boss2.png.meta")
    template = re.sub(r"^guid: \w+", "guid: " + guid, template, flags=re.M)
    template = re.sub(r"spriteID: \w+", "spriteID: " + uuid.uuid5(uuid.NAMESPACE_URL, guid).hex, template)
    left, top, right, bottom = box
    pixels = (left, height-bottom, right-left, bottom-top)
    local = ((left-width/2)/100, (height/2-bottom)/100, (right-left)/100, (bottom-top)/100)
    normalized = tuple(value/size for value, size in zip(pixels, (width,height,width,height)))
    ref = "{fileID: 21300000, guid: " + guid + ", type: 3}"
    return ref, pixels, local, normalized, (meta, template)


def fields(rect):
    return "".join(f"      {key}: {value:.9g}\n" for key, value in zip(FIELDS, rect))


def set_bounds(text, label, ref, rect, before=None):
    entry = f"  - sprite: {ref}\n    {label}:\n      serializedVersion: 2\n" + fields(rect)
    pattern = r"  - sprite: " + re.escape(ref) + r"\n    " + label + r":\n      serializedVersion: 2\n(?:      [^\n]+\n){4}"
    if re.search(pattern, text):
        return re.sub(pattern, lambda m: entry, text)
    if before:
        pos = text.index(before, text.index("  actorBounds:"))
        return text[:pos] + entry + text[pos:]
    return text.rstrip("\n") + "\n" + entry


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--partial", action="store_true", help="Bind only finished body/portrait pairs for the pilot.")
    args = parser.parse_args()
    hero_path = CATALOGS / "HeroScreenCatalog.asset"
    world_path = CATALOGS / "WorldScreenCatalog.asset"
    bounds_path = PROJECT / "Resources/CombatParticipant/ArtBounds.asset"
    paths = (hero_path, world_path, bounds_path)
    original = [read(path) for path in paths]
    hero, world, bounds = [s.replace("\r\n","\n") for s in original]
    ids = re.findall(r"^  - id: (" + ID + r")$", hero, re.M)
    if len(ids) != len(set(ids)) or len(ids) != 913:
        raise ValueError(f"Unexpected production roster: {len(ids)} entries")
    assets = {}
    writes = []
    for key in sorted({key_for(enemy) for enemy in ids}):
        body = ART / f"EnemySprites/enemy_{key}.png"
        portrait = ART / f"EnemyPortraits/portrait_{key}.png"
        is_retained_boss = key.endswith("_boss")
        if is_retained_boss:
            location_number = int(key[1:3])
            body = ART / f"ContentExpansion/enemy_boss{location_number}.png"
            portrait = ART / f"ContentExpansion/portrait_boss{location_number}.png"
        if args.partial and not body.exists() and not portrait.exists():
            continue
        actor, face = sprite(body), sprite(portrait)
        assets[key] = (actor, face)
        if not is_retained_boss:
            writes.extend((actor[4], face[4]))
        hero = set_bounds(hero, "local", actor[0], actor[2], before="  font:")
        bounds = set_bounds(bounds, "bounds", face[0], face[3])
    if not assets:
        raise ValueError("No complete body/portrait pairs")
    counts = [0, 0]
    def bind_hero(match):
        pair = assets.get(key_for(match[2]))
        if not pair:
            return match[0]
        counts[0] += 1
        return match[1] + pair[0][0]
    def bind_world(match):
        pair = assets.get(key_for(match[3]))
        if not pair:
            return match[0]
        art = pair[1] if match[2] else pair[0]
        counts[1] += 1
        return match[1] + art[0] + match[4] + fields(art[1])
    hero = re.sub(r"(^  - id: (" + ID + r")\n    text: [^\n]*\n    sprite: )\{[^\n]+\}",bind_hero,hero,flags=re.M)
    world = re.sub(r"(^  - id: (portrait\.)?(" + ID + r")\n    sprite: )\{[^\n]+\}(\n    visiblePixels:\n      serializedVersion: 2\n)(?:      [^\n]+\n){4}",bind_world,world,flags=re.M)
    wanted = sum(key_for(enemy) in assets for enemy in ids)
    if counts != [wanted, 2*wanted]:
        raise ValueError(f"Expected {wanted} combat, {2*wanted} world, found {counts}")
    for path, old, new in zip(paths, original, (hero,world,bounds)):
        writes.append((path, new.replace("\n","\r\n") if "\r\n" in old else new))
    for path, value in writes:
        write(path, value)
    print(f"{len(assets)} body and portrait pairs; {wanted} enemy IDs; {counts[1]} world entries.")


if __name__ == "__main__":
    main()
