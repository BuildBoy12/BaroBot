#!/bin/bash
# Explicitly provision one new server account and a restricted OpenSSH key.
set -euo pipefail
if [[ "$(id -u)" != 0 || "$#" != 3 ]]; then
    echo "Usage as root: add-slot.sh <config.toml> <public-key.pub> <private-bot-address>" >&2
    exit 1
fi
config="$1"
public="$2"
address="$3"
test -d /var/lib/barolink/.ssh
name="$(/usr/bin/python3 -I - "$config" "$address" <<'PY'
import ipaddress, sys, tomllib
from pathlib import Path
sys.path.insert(0, "/opt/barohost")
from worker import PROVIDERS, require, validate
cfg = tomllib.loads(Path(sys.argv[1]).read_text())
validate(cfg)
ip = ipaddress.IPv4Address(sys.argv[2])
require(any(ip in ipaddress.ip_network(n) for n in ("10.0.0.0/8","172.16.0.0/12","192.168.0.0/16","100.64.0.0/10")))
obj = PROVIDERS[cfg["game"]](cfg, Path.cwd())
obj.preflight()
for path in Path("/etc/barohost").glob("*.toml"):
    other = tomllib.loads(path.read_text())
    used = PROVIDERS[other["game"]](other, Path.cwd()).ports
    require(other["name"] != cfg["name"] and used.isdisjoint(obj.ports))
print(cfg["name"])
PY
)"
[[ "$name" =~ ^[a-z][a-z0-9-]{0,19}$ ]]
read -r kind key comment < "$public"
[[ "$kind" == ssh-ed25519 && "$key" =~ ^[a-zA-Z0-9+/=]+$ ]]
printf '%s %s\n' "$kind" "$key" | ssh-keygen -l -f -
auth=/var/lib/barolink/.ssh/authorized_keys
if [[ -e "$auth" ]] && grep -Fq -- "$key" "$auth"; then
    echo "Supply a unique public key for each slot." >&2
    exit 1
fi
useradd --system --user-group --no-create-home --home-dir "/var/lib/baro-$name" --shell /usr/sbin/nologin "baro-$name"
install -o root -g "baro-$name" -m 0640 "$config" "/etc/barohost/$name.toml"
printf 'restrict,from="%s",command="/usr/bin/python3 -I /opt/barohost/bridge.py %s" %s %s\n' "$address" "$name" "$kind" "$key" >> "$auth"
chown root:root "$auth"
chmod 0644 "$auth"
systemctl enable --now "baro@$name.socket" "baro@$name.service"
systemctl is-active "baro@$name.service"
