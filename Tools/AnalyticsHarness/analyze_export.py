"""Validate a voluntary local JSONL export. Offline only; Python standard library."""
from collections import Counter, defaultdict
from pathlib import Path
import argparse
import hashlib
import json
import math
import re

ROOT = Path(__file__).resolve().parents[2]
SCHEMA = json.loads((ROOT / 'Docs/BalanceWeek/AnalyticsEvents.json').read_text(encoding='utf-8-sig'))
EVENTS = {e['name']: {**SCHEMA['common_parameters'], **e['parameters']} for e in SCHEMA['events']}
NUMBER = re.compile(r'(-?(?:0|[1-9][0-9]*))e(-?(?:0|[1-9][0-9]*))\Z')


def decode_number(text):
    """The single export decoder: exact coefficient/exponent, never float."""
    match = NUMBER.fullmatch(text)
    if not match:
        raise ValueError('noncanonical GameNumber')
    coefficient, exponent = map(int, match.groups())
    if len(str(abs(coefficient))) > 34 or not -(2**63) <= exponent < 2**63:
        raise ValueError('GameNumber bounds')
    if coefficient == 0 and exponent != 0 or coefficient != 0 and coefficient % 10 == 0:
        raise ValueError('unnormalized GameNumber')
    return coefficient, exponent


def exact_zero(terms):
    # Cancel equal exponents first. Distant clusters cannot cancel 34-digit terms.
    buckets = defaultdict(int)
    for text, sign in terms:
        coefficient, exponent = decode_number(text)
        buckets[exponent] += coefficient * sign
    values = sorted((e, c) for e, c in buckets.items() if c)
    clusters = []
    for exponent, coefficient in values:
        if not clusters or exponent - clusters[-1][-1][0] > 128:
            clusters.append([])
        clusters[-1].append((exponent, coefficient))
    return all(sum(c * 10 ** (e - group[0][0]) for e, c in group) == 0 for group in clusters)


def analyze(path):
    path = Path(path)
    rows = path / 'events.jsonl' if path.is_dir() else path
    counts, seen = Counter(), set()
    errors, duplicates, parsed = [], 0, []
    for line_number, line in enumerate(rows.read_text(encoding='utf-8-sig').splitlines(), 1):
        try:
            row = json.loads(line)
            name, values = row['name'], row['parameters']
            fields = EVENTS[name]
            if set(values) != set(fields) or len(values) > 25:
                raise ValueError('parameter set')
            for key, definition in fields.items():
                value, kind = values[key], definition['type']
                valid = (isinstance(value, str) and len(value) <= 100 if kind == 'string' else
                         type(value) is int and -(2**63) <= value < 2**63 if kind == 'int' else
                         type(value) in (int, float) and math.isfinite(value))
                if not valid:
                    raise ValueError('parameter type/limit: ' + key)
            if values['schema_v'] != 2:
                raise ValueError('schema version')
            identity = (values['profile_id'], values['event_id'])
            if identity in seen:
                duplicates += 1
                continue
            seen.add(identity)
            counts[name] += 1
            parsed.append(row)
        except (ValueError, KeyError, TypeError) as error:
            errors.append({'line': line_number, 'error': str(error)})
    builds, flows, wallets = defaultdict(Counter), defaultdict(list), []
    headers, wallet_errors = {}, []
    for row in parsed:
        name, v = row['name'], row['parameters']
        if name.startswith('build_'):
            key = (v['profile_id'], v['run_id'], v['build_id'])
            builds[key][name] += 1
            if name == 'build_header':
                headers[key] = v
        if name == 'wallet_flow':
            flows[(v['profile_id'], v['slice_id'])].append(v)
        elif name == 'wallet_slice':
            wallets.append(v)
    for v in wallets:
        try:
            if not exact_zero([(v['before'], 1), (v['earned'], 1), (v['spent'], -1), (v['discarded'], -1), (v['after'], -1)]):
                raise ValueError('exact wallet identity')
            related = flows[(v['profile_id'], v['slice_id'])]
            for direction in ('earned', 'spent', 'discarded'):
                if not exact_zero([(v[direction], -1)] + [(f['amount'], 1) for f in related if f['direction'] == direction]):
                    raise ValueError('flow sum: ' + direction)
            if sum(f['direction'] == 'earned' for f in related) != v['source_rows'] or sum(f['direction'] != 'earned' for f in related) != v['sink_rows']:
                raise ValueError('flow row counts')
        except (ValueError, TypeError) as error:
            wallet_errors.append({'slice_id': v['slice_id'], 'error': str(error)})
    incomplete = []
    mapping = {'power_chunks': 'build_powers', 'primary_rows': 'build_primary', 'derived_rows': 'build_derived', 'gear_count': 'build_gear', 'meta_rows': 'build_meta', 'affix_rows': 'build_affix'}
    for key, header in headers.items():
        for field, name in mapping.items():
            if builds[key][name] != header[field]:
                incomplete.append({'build_id': key[2], 'kind': name, 'expected': header[field], 'actual': builds[key][name]})
    manifest_file = rows.parent / 'manifest.json'
    checksum_matches = None
    if manifest_file.exists():
        manifest = json.loads(manifest_file.read_text(encoding='utf-8-sig'))
        checksum_matches = hashlib.sha256(rows.read_bytes()).hexdigest() == manifest['archive_sha256']
    return {'events': dict(sorted(counts.items())), 'unique_events': sum(counts.values()), 'duplicates': duplicates,
            'invalid_rows': errors, 'wallet_errors': wallet_errors, 'incomplete_builds': incomplete, 'checksum_matches': checksum_matches,
            'complete_for_this_file': not errors and not wallet_errors and not incomplete and checksum_matches is not False}


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('export', help='export directory or events.jsonl file')
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    result = analyze(args.export)
    text = json.dumps(result, ensure_ascii=False, indent=2)
    if args.output:
        args.output.write_text(text + '\n', encoding='utf-8')
    print(text)
    raise SystemExit(0 if result['complete_for_this_file'] else 1)
