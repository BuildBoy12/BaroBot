#!/bin/bash
# Fresh dedicated systemd VM. Run from an administrator-owned checkout.
set -euo pipefail
cd -- "$(dirname -- "$0")"
if [[ "$(id -u)" != 0 ]]; then
    echo "Run on the game VM as root after reading the deployment guide." >&2
    exit 1
fi
/usr/bin/python3 -I -c 'import tomllib, sqlite3, asyncio, pty'
if ! id barolink > /dev/null 2>&1; then
    useradd --system --user-group --no-create-home --home-dir /var/lib/barolink --shell /bin/sh barolink
fi
[[ "$(getent passwd barolink | cut -d: -f6-7)" == /var/lib/barolink:/bin/sh ]] || exit 1
install -d -o root -g root -m 0755 /var/lib/barolink /var/lib/barolink/.ssh /etc/barohost /opt/barohost
install -d -o root -g root -m 0755 /opt/barohost/games
install -o root -g root -m 0644 games/*.py /opt/barohost/games/
install -o root -g root -m 0644 providers.py updates.py worker.py bridge.py /opt/barohost/
install -o root -g root -m 0644 systemd/baro@.service systemd/baro@.socket /etc/systemd/system/
systemctl daemon-reload
echo "Installed units. No keys added or games started."
