#!/bin/bash
# Run in the Linux bot environment. Sends only a harmless status request.
set -euo pipefail
if [[ "$#" != 2 ]]; then
    echo "Usage: smoke-test.sh <hosts.json> <alias>" >&2
    exit 1
fi
python3 -I - "$@" <<'PY'
import json, re, subprocess, sys
from pathlib import Path
inventory = json.loads(Path(sys.argv[1]).read_text())
entry, = [item for item in inventory if item["Name"] == sys.argv[2]]
frame = dict(actor=str(entry["Operators"][0]), guild=str(entry["GuildId"]), name=entry["Name"],
             request="1", action="status", command="")
argv = ["/usr/bin/ssh", "-F", "none", "-T", "-o", "BatchMode=yes", "-o", "IdentitiesOnly=yes",
        "-o", "IdentityFile=none", "-o", "IdentityAgent=none", "-o", "ClearAllForwardings=yes", "-o", "ConnectTimeout=5",
        "-o", "StrictHostKeyChecking=yes", "-o", "UpdateHostKeys=no", "-o", "GlobalKnownHostsFile=none",
        "-o", "UserKnownHostsFile="+entry["KnownHostsPath"], "-i", entry["KeyPath"],
        "-p", str(int(entry["Port"])), "barolink@"+entry["Address"]]
proc = subprocess.run(argv, input=json.dumps(frame).encode()+b"\n", stdout=subprocess.PIPE,
                      timeout=15, check=True)
result = json.loads(proc.stdout)
if result.get("code") != "status" or not re.fullmatch("[a-z][a-z0-9-]{0,31}", result["game"]):
    raise SystemExit("Unexpected response or access denied")
print("Verified private status request for", result["game"], "running:", result["running"] is True)
PY
