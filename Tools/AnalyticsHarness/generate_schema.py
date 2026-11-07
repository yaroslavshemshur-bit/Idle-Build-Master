"""Regenerate only the C# schema mirror; never rewrites gameplay sources."""
from pathlib import Path
import json
import sys

root = Path(__file__).resolve().parents[2]
schema = json.loads((root / 'Docs/BalanceWeek/AnalyticsEvents.json').read_text(encoding='utf-8-sig'))
lines = [
    '// Generated from Docs/BalanceWeek/AnalyticsEvents.json by Tools/AnalyticsHarness/generate_schema.py.',
    'namespace IBM.Analytics { public static class EventSchema {',
    f'public const int Version = {schema["schema_version"]};',
    'public static readonly EventDefinition[] All = new EventDefinition[] {'
]
def definition(event, parameters, priority):
    fields = ','.join(
        'new FieldDefinition("' + key + '","' + value['type'] + '",' + str(value.get('required', False)).lower() + ')'
        for key, value in {**schema['common_parameters'], **parameters}.items()
    )
    return 'new EventDefinition("' + event['name'] + '",' + str(priority == 'P1').lower() + ',new FieldDefinition[]{' + fields + '}),'

for event in schema['events']:
    lines.append(definition(event, event['parameters'], event['priority']))
lines.append('};')
lines.append('internal static readonly EventDefinition[] ChangedSinceV2 = new EventDefinition[] {')
for event in schema['events']:
    if 'v2_parameters' in event:
        lines.append(definition(event, event['v2_parameters'], event.get('v2_priority', event['priority'])))
lines.append('}; } }')
expected = '\n'.join(lines)
target = root / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/Analytics/EventSchema.Generated.cs'
if '--check' in sys.argv:
    if target.read_text(encoding='utf-8-sig') != expected:
        raise SystemExit('Generated event schema differs from AnalyticsEvents.json')
    print(f'PASS: {len(schema["events"])} event definitions match the authoritative JSON')
else:
    target.write_text(expected, encoding='utf-8')
