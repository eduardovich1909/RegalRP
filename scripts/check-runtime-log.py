#!/usr/bin/env python3
"""Check a private Linux smoke log; a bound port alone cannot show resource health."""
import re
import sys
from pathlib import Path

if len(sys.argv) != 2:
    raise SystemExit("usage: check-runtime-log.py SERVER_LOG")
log = Path(sys.argv[1]).read_text(encoding="utf-8", errors="replace")
required = {
    "ACL enabled": "ACLEnabled: True",
    "main DB": "Connect to Main DataBase",
    "config DB": "Connect to Main Config",
    "Redis": "Start: All ok.",
    "synchronous game initialization": "REGAL synchronous startup checks passed.",
    "game resource": "Resource NeptuneEvo started!",
    "native network": "The server is ready to accept connections.",
}
missing = [label for label, marker in required.items() if marker not in log]
failures = [line for line in log.splitlines() if re.search(
    r"Could not load file or assembly|Error starting 'NeptuneEvo'|\| Error \||\bException:|No Connect To", line, re.I)]
if missing or failures:
    print("FAILED: missing checks:", ", ".join(missing) or "none")
    # Keep raw DB/game log lines private; print only count.
    print("FAILED: startup error markers:", len(failures))
    raise SystemExit(1)
print("PASS: ACL, main/config DB, Redis, resource and native network")
