#!/usr/bin/env python3
"""Build the method-level SQLite parity test plan from the reviewed upstream inventory."""
import csv
import sys
from collections import defaultdict
from pathlib import Path

inventory = Path(sys.argv[1] if len(sys.argv) > 1 else 'docs/upstream-tests/TESTS.tsv')
coverage = Path(sys.argv[2] if len(sys.argv) > 2 else 'docs/upstream-tests/sqlite-coverage.tsv')
output = Path(sys.argv[3] if len(sys.argv) > 3 else 'docs/upstream-tests/sqlite-test-plan.tsv')

def read(path):
    with path.open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader((line for line in stream if not line.startswith('#')), delimiter='\t'))

upstream = [row for row in read(inventory) if row['implementation'] == 'sqlite' and row['active'] == 'yes']
coverage_rows = {row['behavior']: row for row in read(coverage)}
groups = defaultdict(list)
for row in upstream:
    groups[row['behaviour']].append(row)

with output.open('w', encoding='utf-8', newline='') as stream:
    writer = csv.writer(stream, delimiter='\t', lineterminator='\n')
    writer.writerow(['behavior', 'area', 'upstream_test_count', 'upstream_tests', 'upstream_assertion_summary', 'target_test', 'status', 'local_tests'])
    for behavior, rows in sorted(groups.items()):
        mapped = coverage_rows[behavior]
        summary = ' || '.join(sorted({row['description'] for row in rows}))
        suffix = behavior.replace('.', '_').replace('-', '_')
        target = ','.join(mapped.get('local_test', '').split(',')) or f'SqliteUpstreamParityTests.{suffix}'
        status = mapped['status'] if mapped['status'] in {'behavior-tested', 'test-failing'} else 'test-needed'
        writer.writerow([
            behavior,
            mapped['area'],
            len(rows),
            ';'.join(f"{row['test']} [{row['where']}]" for row in rows),
            summary,
            target,
            status,
            mapped.get('local_test', ''),
        ])

print(f'{len(upstream)} upstream methods, {len(groups)} behavior tests planned -> {output}')
