#!/usr/bin/env python3
"""Summarize actual webpack build warnings; never suppress or rewrite them."""
import collections
import json
import pathlib
import re
import sys


def summarize(log):
    details = collections.Counter()
    modules = collections.Counter()
    for match in re.finditer(r'(?m)^WARNING[^\n]*\n(.*?)(?=\nWARNING|\nERROR|\Z)', log, re.S):
        block = match.group(0)
        modules[block.splitlines()[0].split(' in ')[-1]] += 1
        code = re.search(r'(?m)^([a-z][a-z0-9_]+):', block)
        if code:
            kind = code[1]
        elif 'Deprecation Warning' in block:
            kind = 'sass_deprecation'
        elif 'Module Warning (from ./node_modules/sass-loader' in block:
            kind = 'sass_warning'
        elif 'asset size limit' in block:
            kind = 'asset_size'
        elif 'entrypoint size limit' in block:
            kind = 'entrypoint_size'
        elif 'WARN_WEBPACK_NO_ASYNC_CHUNKS' in block:
            kind = 'no_async_chunks'
        elif 'export ' in block and 'was not found' in block:
            kind = 'missing_export'
        elif 'Critical dependency' in block:
            kind = 'critical_dependency'
        else:
            kind = 'other'
        details[kind] += 1
    groups = collections.Counter()
    for kind, count in details.items():
        group = ('accessibility' if kind.startswith('a11y_') else
                 'html' if kind.startswith('element_') else
                 'sass' if kind.startswith('sass_') else
                 'svelte_legacy' if 'deprecated' in kind else
                 'unused' if kind == 'export_let_unused' else
                 'performance' if kind in {'asset_size', 'entrypoint_size', 'no_async_chunks'} else 'other')
        groups[group] += count
    compiled = re.findall(r'compiled with (\d+) warnings', log)
    expected = int(compiled[-1]) if compiled else 0 if 'compiled successfully' in log else None
    if expected is None or sum(details.values()) != expected:
        raise ValueError(f'Incomplete/mismatched build log: counted {sum(details.values())}, footer {expected}')
    return {'total': expected, 'groups': dict(groups.most_common()), 'codes': dict(details.most_common()), 'modules': dict(modules.most_common(15))}


if __name__ == '__main__':
    if len(sys.argv) != 2:
        raise SystemExit('Usage: python tests/cef-warning-summary.py webpack-build.log')
    print(json.dumps(summarize(pathlib.Path(sys.argv[1]).read_text(errors='replace')), indent=2, ensure_ascii=False))
