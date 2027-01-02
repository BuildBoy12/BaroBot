# GameHost v3 for BaroBot

For public player access, see the [public hosting and SCP:SL replacement checklist](../docs/BaroBot-Public-Cutover.md) in the full project. Keep the SSH management connection private. The private community example below applies only to VPN deployments.

Start with one **x86-64 Linux VM on Proxmox** and keep the bot in a separate guest. A useful starting allocation for the original Minecraft and SCP:SL pair is 6–8 vCPUs, 16–24 GiB RAM and 100 GiB of expandable SSD storage. Budget for two builds of each game, growing worlds, logs and backups. Size from actual use. Prefer a second VM for untrusted mods, different operators or higher isolation. Each additional VM uses the same inventory format.

The bot manages **game instances inside the guest**. An administrator provisions a named slot once. The bot can install its game from scratch, launch, stop, restart, update and write arbitrary in-game console lines. It receives no hypervisor token, general SSH shell, sudo access, Docker socket or arbitrary file upload ability. A new alias requires a host policy, Unix account and key. Management stays on private SSH. Rust uses a second, loopback-only WebRCON connection inside the VM. No changes to the BaroBot MySQL schema are required. The existing per-slot SQLite database gains a schedule state table automatically.

| Example slot | Provider | Player traffic | Other reserved ports | Console |
| --- | --- | --- | --- | --- |
| `survival` | Minecraft Java | TCP 25565 | None | Standard input |
| `lab` | SCP: Secret Laboratory | UDP 7777 | Check the active game build | LocalAdmin terminal |
| `europa` | Barotrauma | UDP 27015 | UDP 27016 for Steam queries | DedicatedServer terminal |
| `island` | Rust | UDP 28015 | UDP 28017 for Steam queries and TCP 28016 for local WebRCON | WebRCON |

**Automatic updates are opt-in per slot.** The game VM runs the scheduler even when Discord or the bot is offline. SCP:SL, Rust and Barotrauma can follow their installed Steam branch. Minecraft keeps its existing manual update behavior. See [Automatic Steam updates](#5-automatic-steam-updates) for configuration.

**Upgrading an existing installation**

1. This archive already includes the current bot and host changes. Build from the included solution. If you maintain a modified checkout, merge your local changes before deploying. Skip this upgrade section for a new GameHost installation.
2. Back up the VM and each slot's state. Gracefully stop the games and wait for operations to finish. Stop the affected supervisors and their sockets locally, for example `sudo systemctl stop baro@lab.socket baro@lab.service`. Keep existing keys, state directories, account names, policies and aliases.
3. Install prerequisites for new games as described below. From the new `GameHost` directory run `sudo bash install-host.sh`. Transfer the entire directory including `updates.py` and `games/builds.py`. Install the system `tzdata` package for named time zones. Restart every existing supervisor and socket, for example `sudo systemctl start baro@lab.socket baro@lab.service`. The installer leaves existing TOML files intact. Add the desired Steam branch and automatic update policies to the live TOML before starting the unit. Leave automation off until manual update and shutdown have been tested.
4. Add only **new** slots using the pairing procedure. Merge the corresponding JSON entries into the bot inventory and restart the rebuilt bot so Discord receives the new slash options. Old Minecraft and SCP:SL releases remain readable. The original SCP:SL release is treated as `public`.
5. Check `/server branches name:lab`, `/server autoupdate name:lab`, `/server status name:lab` and a test start before updating a production world. For rollback restore the matching host code and state backup together. Earlier supervisors may not recognize the new release markers.


## 1. Define the boundary

- Example addresses are a bot at `10.60.0.5` and a game host at `10.60.0.10`. Use a private bridge or WireGuard/Tailscale subnet. The inventory accepts canonical RFC 1918 or 100.64.0.0/10 IPv4 addresses.
- Use the Proxmox firewall and guest firewall to default-deny inbound traffic on **both IPv4 and IPv6**. Allow private SSH to the VM from the bot and your management station only. Block the guest from reaching Proxmox management, the bot database and other sensitive LAN services. Allow the outbound services needed for DNS, time, HTTPS, authentication and Steam downloads.
- Initially block every game port. For a private community, allow only player VPN peers to reach the required game ports. Allow query traffic from trusted peers only if needed for discovery. Never publish the Rust WebRCON port. Keep admin and forwarding ports closed. Check the current game build's networking requirements before opening more. Sharing a home IP directly with players exposes it. A VPN or a suitable game relay is a separate decision.
- Minecraft starts with online authentication and a whitelist. Review SCP:SL's current listing, verification, whitelist and remote-admin settings locally before admitting players. Barotrauma launches with public listing and UPnP disabled. Rust can advertise its game address and contact third parties. These games can contact publishers or Steam even with inbound ports blocked.
- Rust starts with a fresh random WebRCON credential on each launch. The game requires it in its local process arguments. Administrators, local process inspection, monitoring tools and some game logs can see it. Keep untrusted accounts outside this VM, restrict process visibility and do not collect full command lines. Each game service uses `ProtectProc=invisible`. The adapter requires a loopback listener owned by the same slot UID and bypasses proxies. It never forwards console replies to Discord.
- A compromised bot or stolen slot key can impersonate an allowed operator for that key. The worker trusts Discord IDs asserted by the bot. Separate keys limit a single key leak. Keep Discord MFA on, limit console rights, protect your bot VM and use different VMs for different trust domains. Game code and its local supervisor share one Unix UID per slot. A malicious game plugin could compromise that slot, including its local receipts.
- Replies are ephemeral. Discord can still see slash-command input. Never enter passwords, tokens or sensitive player details. The bridge sends no raw console output, player names, chat or host diagnostics back to Discord. Games and plugins may themselves log commands. Host service logs contain action names, user IDs, interaction IDs and result codes. Apply a local retention policy.

## 2. Prepare the VM

Use a fresh systemd guest with Python 3.11+ and a working OpenSSH server, for example Ubuntu Server 24.04 x86-64. Take a snapshot before provisioning. Use the VM console to preserve administrative access. Run these commands **inside the VM**, never on the Proxmox node.

```bash
sudo apt-get update
sudo apt-get install -y openssh-server openssh-client python3 ca-certificates tzdata
sudo systemctl enable --now ssh
```

Install only the prerequisites for the selected games.

- **Minecraft Java** needs the JRE required by your selected vanilla server release. Check `java -version`. Pin a supported release ID and set the matching absolute Java path in the TOML. Different slots can use different JREs. Review the [Minecraft EULA](https://www.minecraft.net/eula) and set `accept_eula = true` only if you accept it. The example starts disabled. The special value `release` resolves the current stable version on each create or update, which can require a newer JRE or change the world format.
- **SCP: Secret Laboratory** uses [SteamCMD](https://developer.valvesoftware.com/wiki/SteamCMD) with anonymous login and dedicated server app 996560. On Ubuntu, enable the multiverse repository and i386 architecture if needed, then install SteamCMD and its runtime dependencies. Accept Steam's terms interactively if appropriate. See the [SCP:SL server documentation](https://en.scpslgame.com/index.php?title=Guide:Hosting_a_server) for the current Linux dependencies, ports and server rules. The adapter expects the Linux `LocalAdmin` executable at the release root. If the distributor changes that layout, installation fails before publication.

- **Barotrauma** uses SteamCMD app `1026340` and the Linux `DedicatedServer` executable. Install the current Linux native dependencies, including ICU, OpenSSL and SDL as required by the selected build. The defaults use a private 12-player server. Check the saved server settings, permissions and whitelist before allowing connections. Private listing does not enforce player authentication.
- **Rust** uses SteamCMD app `258550`, the Linux `RustDedicated` executable and Python's `websockets` package, version 10 or later. On Ubuntu 24.04 install `sudo apt-get install -y python3-websockets`. Confirm with `/usr/bin/python3 -I -c 'import websockets; print(websockets.__version__)'`. Other providers do not load this dependency. The example selects a fixed map seed, world size 3500 and 20 players. Size Rust independently. The default 8 GiB unit limit can be too small for Rust, particularly while staging an update. Increase the limit within the guest's actual RAM budget before first launch and monitor the unit. Check Facepunch's current server requirements and wipe schedule.

Example SteamCMD setup on Ubuntu with the multiverse repository enabled

```bash
sudo dpkg --add-architecture i386
sudo apt-get update
sudo apt-get install -y steamcmd lib32gcc-s1 lib32stdc++6
test -x /usr/games/steamcmd
```

Copy the reviewed `GameHost` folder to a root-controlled directory on the VM. From that directory, run the offline tests and install the root-owned Python files and unit templates.

```bash
python3 -m unittest discover -s tests -v
sudo bash install-host.sh
sudo systemd-analyze verify /etc/systemd/system/baro@.service /etc/systemd/system/baro@.socket
```

The installer creates a dedicated `barolink` SSH account with a root-owned home. Keep password and keyboard-interactive login disabled for that account. Do not grant it groups, unforced keys, alternate key sources or sudo. Use OpenSSH public-key authentication. Verify any customized `AuthorizedKeysFile`, `AllowUsers`, `ForceCommand`, PAM and certificate policies. The setup scripts do not rewrite sshd or firewall configuration.

## 3. Pair the bot and host

On the **Linux bot machine**, outside the checkout, create one independent service key per slot you are provisioning. The bot must be able to read the private keys noninteractively. Run this as the bot service account or arrange ownership accordingly. Never commit or copy a private key to the game host.

```bash
umask 077
mkdir -p "$HOME/game-secrets"
ssh-keygen -t ed25519 -N '' -f "$HOME/game-secrets/survival"
ssh-keygen -t ed25519 -N '' -f "$HOME/game-secrets/lab"
ssh-keygen -t ed25519 -N '' -f "$HOME/game-secrets/europa"
ssh-keygen -t ed25519 -N '' -f "$HOME/game-secrets/island"
```

Transfer **only the .pub files** to the VM administrator. Pin the server key independently. For example, read this line on the VM through the trusted Proxmox console.

```bash
awk '{print "10.60.0.10 " $1 " " $2}' /etc/ssh/ssh_host_ed25519_key.pub
```

Put that line into `$HOME/game-secrets/known_hosts` on the bot. Replace the example IP. For a nonstandard port use `[10.60.0.10]:2222`. Do not accept a key on first connection without verifying it.

On the **game VM**, copy each example to a private admin directory, edit the IDs, ports and prerequisites, then provision each selected slot once. This example assumes the administrator put the public keys under `/root`. Use the source address actually seen by sshd after container NAT.

```bash
sudo cp survival.example.toml /root/survival.toml
sudo cp lab.example.toml /root/lab.toml
sudo cp europa.example.toml /root/europa.toml
sudo cp island.example.toml /root/island.toml
sudoedit /root/survival.toml /root/lab.toml /root/europa.toml /root/island.toml
sudo bash add-slot.sh /root/survival.toml /root/survival.pub 10.60.0.5
sudo bash add-slot.sh /root/lab.toml /root/lab.pub 10.60.0.5
sudo bash add-slot.sh /root/europa.toml /root/europa.pub 10.60.0.5
sudo bash add-slot.sh /root/island.toml /root/island.pub 10.60.0.5
sudo systemctl status baro@survival.service baro@lab.service baro@europa.service baro@island.service
```

Run only the commands for new slots. The installer checks the configured game, query and RCON ports against other slots on this host. Keep these unique after manual edits and check for unrelated listeners too. Each fresh slot gets its own user, its own SSH forced command, a root-owned config at `/etc/barohost/NAME.toml`, a systemd socket accessible to `barolink` and a 0700 state directory at `/var/lib/baro-NAME`. The slots start their supervisors only. No game downloads until an authorized create request. The installed unit caps each slot at 8 GiB, 400% CPU and 768 tasks. Use `sudo systemctl edit baro@survival.service` to override resource limits under `[Service]`. Keep Java heap comfortably below the service memory cap. Use disk quotas or separate volumes if storage exhaustion is a concern.

On the **bot**, copy `hosts.json.example` to `$HOME/game-secrets/hosts.json` and edit the entries. Match the TOML alias, guild, operators and console subset exactly. Use your actual Discord snowflakes. The JSON uses integers, while the operator-edited TOML uses quoted strings. Avoid editors that round large JSON integers. Empty `ConsoleUsers` and `console` arrays disable console control. A private key path must be unique per alias. Only list slots you installed.

- **Docker** — Rebuild the supplied Dockerfile with the OpenSSH client. Bind mount the secrets directory at `/run/game-secrets` read-only and set `BAROBOT_GAME_HOSTS_FILE=/run/game-secrets/hosts.json`. Make the container's app UID the owner of the private keys with mode 0600. Keep the quote state volume separate.
- **Native Linux** — Set the inventory variable and each key path to absolute paths on the machine. Use `/usr/bin/ssh`. Paths cannot contain spaces. On Windows the client uses the built-in System32 OpenSSH path. Use absolute Windows paths, appropriate private-key ACLs and test your platform.

Run `bash GameHost/smoke-test.sh /absolute/path/to/hosts.json survival` from a Linux environment with Python, the bot's key paths and the same source IP. Repeat for every configured alias. This reads status only. The minimal .NET runtime container might not include Python. In that case run the test from the host with a copy of the inventory adjusted for native key paths, and verify the container separately through Discord.

Run `dotnet test BaroBot.sln -c Release` and start the bot in a test guild. With the inventory variable absent the commands have no targets. Restart BaroBot after inventory changes. Discord defaults the command group to Manage Server. Server integrations can adjust command visibility. The explicit user list still applies even to administrators.

## 4. Choose a Steam branch

All three Steam providers use the same optional controls. By default only `public` is allowed. To opt in to another SCP:SL branch, check the branches currently published for dedicated server app **996560**. For example, on the VM under an ordinary SteamCMD account run the following read-only lookup.

```bash
/usr/games/steamcmd +login anonymous +app_info_update 1 +app_info_print 996560 +quit
```

Find the current `depots` → `branches` names. The name `publicbeta` below is illustrative. Replace it with an actual available name. Only branches accessible to anonymous SteamCMD are supported. Do not put Steam credentials or branch unlock codes in Discord.

For an existing slot, stop the game and edit `/etc/barohost/lab.toml`. Set the two properties once, replacing any existing values. Restart the supervisor with `sudo systemctl restart baro@lab.service` and start the game again if needed.

```toml
allowed_branches = ["public", "publicbeta"]
default_branch = "public"
```

| Command | Effect |
| --- | --- |
| `/server branches name:lab` | Show the installed branch, installation default and approved choices. This list reflects the host policy, not a live Steam lookup. |
| `/server create name:lab branch:publicbeta` | Install a new slot directly on an approved branch. Omit the branch to use the default. |
| `/server update name:lab confirm:lab branch:publicbeta` | Switch an installed slot to the selected branch. |
| `/server update name:lab confirm:lab` | Update the installed branch, including after a reboot. |
| `/server update name:lab confirm:lab branch:public` | Return to the public release explicitly. |

The host accepts up to 12 exact branch names. Each must start with an ASCII letter or digit, followed by letters, digits, dots, underscores or hyphens, with a maximum length of 48 characters. The default must be allowed. Removing a branch from the policy prevents future installation on that branch. Select an allowed replacement explicitly. A branch switch can make saves or plugins incompatible. Test on a separate slot with its own ports and backup first.

The installer uses a fresh directory, checks SteamCMD success and the executable, and verifies non-public builds against the mounted beta or the installed build ID and Steam branch metadata. Missing evidence or a mismatch fails the operation while the previous game remains active. Check the slot's staged `steamapps/appmanifest_996560.acf` if a branch is rejected after download. The active branch marker switches with the release. A missing or damaged marker on a new-format installation requires an explicit branch on the next update. Changing `default_branch` alone does not migrate a server.

## 5. Automatic Steam updates

### Enable a schedule

Start with a disposable server and a verified backup. Check that SteamCMD can install the selected branch, that the game saves correctly and that a manual stop exits cleanly. Enable one slot at a time. No cron job, extra systemd timer or Discord connection is required.

For an existing SCP:SL slot, use `/server stop name:lab` and wait for a clean stop. Edit the live configuration with `sudoedit /etc/barohost/lab.toml`. Put the following block **at the end** after all top-level game settings. If the table already exists, edit it in place. The same table works with the Rust and Barotrauma examples.

```toml
[auto_update]
enabled = true
interval_minutes = 30
window = "04:00-06:00"
timezone = "America/New_York"
restart_running = true
bind_timeout_seconds = 300
```

Reload with `sudo systemctl restart baro@lab.service`, then use `/server start name:lab` if the game should be online. Restarting a supervisor directly can shut down a running game. Check `/server autoupdate name:lab` for the effective policy. Changing an example file alone has no effect. Leave the service enabled on boot, even if the game should remain stopped.

| Setting | Behavior when omitted | Details |
| --- | --- | --- |
| `enabled` | `false` | Host opt-in. Operators can pause and resume an approved schedule. Discord cannot override host policy. |
| `interval_minutes` | `30` | Minimum 5, maximum 1440. The worker checks eligibility about every 30 seconds. It staggers the first check by 10–40 seconds and observes the previous attempt time across restarts. |
| `window` | `"always"` | Use local 24-hour `HH:MM-HH:MM`. The start is inclusive, the end exclusive. An overnight window such as `23:00-02:00` works. For all-day checks, use `"always"`. |
| `timezone` | `"UTC"` | An IANA name such as `America/New_York` follows daylight saving. A missing local hour can skip a window. |
| `restart_running` | `true` | Set false to check and update only while the game is stopped. A stopped game stays stopped. A running game may restart even with players online. |
| `bind_timeout_seconds` | `300` | Allow 15–1800 seconds for a restarted process to open its configured game port. Large Rust maps may need more time. |
| `notice_command` and `notice_seconds` | Empty and 0 | Optional fixed game console line and 1–900 seconds of warning before a scheduled restart. Set both together and enable restarts. Use a single line of up to 512 UTF-8 bytes without control characters. |

**Players and downtime.** If the server stays busy, pick a low-traffic window or use stopped-only mode. There is no automatic player-count check. To warn players, first verify the command on the exact game build. For example, these optional lines go under the same `[auto_update]` heading for a Rust server.

```toml
notice_command = "say Server update in 60 seconds. Please get somewhere safe."
notice_seconds = 60
```

The host sends that line using the provider's existing local console only after staging a new build. A transport failure prevents the switch. A successful write cannot guarantee in-game delivery. Keep secrets out of notices.

### Operator commands

| Command | Effect |
| --- | --- |
| `/server autoupdate name:lab` | Privately show the schedule, latest check time, checked branch, local and advertised builds and outcome. |
| `/server autoupdate name:lab mode:pause` | Persist a pause in the slot's local database. An ongoing check or download may finish, but the worker rechecks before starting downtime. |
| `/server autoupdate name:lab mode:resume` | Clear the pause for a host-enabled slot. The next eligible check respects the window and interval. |
| `/server status name:lab` | Show the running state, most recent manual action and a short automatic-update summary. |
| `/server update name:lab confirm:lab` | Run the existing manual update, including during a pause. Manual installations and branch switches remain explicit operator actions and do not use the automatic window or warning. |

The same slot operator allowlist applies to these controls. A pause survives bot and VM restarts. Once activation begins, a pause request can return busy. Check status again after the switch. Commands that would change the game cannot run concurrently with a check, download or activation.

### What the scheduler does

1. Only an already installed slot can update. During an eligible window the host reads its branch and local Steam manifest, then calls SteamCMD anonymously with `+app_info_update 1` and `+app_info_print` for the dedicated server app. It selects the exact branch from that app's depot metadata.
2. An equal build requires no download or restart. An older advertised build is skipped. Review intentional upstream rollbacks manually. Missing, contradictory or invalid metadata fails the check. The worker never guesses a branch or silently switches a preview server to public.
3. A higher build is staged in the inactive release directory. The current process stays up. The new app, branch and build must match the check. If a second release arrives in the middle, the mismatch is retried at a future interval. Allow sufficient disk space, bandwidth and time for a fresh staging directory.
4. The worker rechecks the window, pause, process identity and builds before requesting shutdown. If the window closed, it defers the switch. The next attempt can download again. A switch that already started can finish after the window closes. Make the window longer than the expected download and notice delay.
5. The same manual release path performs graceful shutdown, state transfer and atomic publication. Only a previously running game restarts. The worker waits for the game UID to own the expected socket. This is a basic health check. Verify actual gameplay separately.
6. An error before activation is retried on a later cycle. A failed or interrupted activation or post-restart check pauses automation for inspection. The previous release directory is retained. Game saves may have changed, so no unattended binary downgrade occurs. Resolve the issue, verify the game and then explicitly resume.

### Verify and troubleshoot

- For a first test, try `window = "always"` and `restart_running = false` with an installed, stopped slot. Use a 5-minute interval, check status and watch `sudo journalctl -fu baro@lab.service`. An up-to-date game should show matching builds and stay stopped.
- For a metadata failure, inspect `/var/lib/baro-lab/current/steamapps/appmanifest_996560.acf`, the active branch marker and the SteamCMD lookup in section 4. Use app ID 1026340 for Barotrauma or 258550 for Rust. Check server disk space and outbound access. A missing local manifest requires investigation or a supervised reinstall to restore reliable build checks.
- If an update is paused after activation, inspect the active release, the bound port and the game logs. A timeout leaves the process in place for inspection. Preserve the previous build and make a backup before trying another installation. A terminal or WebRCON startup delay can require a longer timeout. Use `/server autoupdate name:lab mode:resume` once the slot is healthy.
- A stopped-only policy skips running games entirely. A disabled service, missing installation, manual pause or closed maintenance window also prevents polling. Use the effective schedule and last check timestamp to distinguish these cases.

## 6. First launch

| Command | Behavior |
| --- | --- |
| `/server list` | Show the aliases assigned to you in this guild. |
| `/server status name:survival` | Check installation, process uptime, local port and most recent operation. |
| `/server create name:survival` | Fetch the configured release, verify it and start a fresh instance. Repeating create cannot overwrite an installed server. |
| `/server console name:survival command:whitelist add YourName` | Write one line to the Minecraft console without a leading slash. |
| `/server console name:survival command:say Server test` | Verify delivery from an admitted game client. |
| `/server create name:lab` | Install the SCP:SL dedicated server and launch LocalAdmin. |
| `/server console name:lab command:help` | Submit a LocalAdmin command. Check the local game behavior separately. |
| `/server create name:europa` | Install and launch Barotrauma. |
| `/server console name:europa command:help` | Exercise Barotrauma's terminal and inspect the game locally. |
| `/server create name:island` | Install Rust and launch the configured world. Wait for server and console initialization. |
| `/server console name:island command:server.save` | Request a save over local WebRCON. Confirm the save on the VM. |
| `/server stop name:lab` | Request a graceful shutdown and wait up to 75 seconds on the VM. |
| `/server start name:lab` | Start the installed release. |
| `/server restart name:survival` | Stop and restart without downloading a new build. |
| `/server update name:survival confirm:survival` | Stage and verify the download, then stop if running, switch releases and resume only if previously running. |

An accepted request runs on the host after SSH disconnects. Status and branch queries stay available during staging. The host rejects other operations for that slot as busy until the job finishes. Poll status. `sent` means that the supervisor wrote a console line. `completed` on startup means the process survived the initial launch check. A bound port means the worker UID owns a TCP listener or UDP socket on the configured port. Confirm readiness by joining the game. No player-count or reachability claim is inferred. The current version has no public web UI, player analytics, notification subscriptions, live console reader, destructive reset command or remote shell.

For SCP:SL, verify the stop command on your LocalAdmin build before scheduling updates. If `quit` does not shut down the launcher and its child, investigate locally. The host accepts `quit`, `exit` or `shutdown` for `stop_line`. A failed shutdown blocks deployment. Check server configuration under that user's home, including `.config`, for the active game version. Ensure vanilla servers work before adding any plugins.

For Barotrauma, verify private listing, disabled UPnP, game and query ports, actual save location and graceful `exit` behavior. The configuration also accepts `quit` for builds that use that command. For Rust, verify `sudo ss -lntup` shows only `127.0.0.1:28016` for WebRCON. If the service is still loading, wait before submitting a command. A console shutdown failure prevents publication. Never open a remote RCON port to fix startup. Verify the map, a save, a graceful restart and an update on a test instance.

## 7. Maintenance, failures and rollback

- For **updates**, make a consistent backup of the full state directory first, stopping the game if needed. Include Minecraft `world-data`, SCP user configuration, all Barotrauma campaigns and Rust `rust-data`. A Proxmox snapshot is useful for testing and rollback. Keep separate, private backups. Verify a restore. The two release directories hold binaries. Each update reuses the inactive directory and deletes its previous contents. Files manually installed there, including plugins, are not preserved. Keep durable configuration outside release directories.
- **Barotrauma** keeps the slot home. At publication the provider copies recognized settings and access files from the release root and `Data/` plus the `Save/`, `Saves/` and `Multiplayer/` directories. The exact names are in `games/barotrauma.py`. Check actual paths for your build. Workshop content, arbitrary modified assets and custom save paths require separate management.
- **Rust** maps `server/barobot` inside each release to the same persistent `rust-data/` directory in the slot home. Back it up before changing the world size, seed, branch or game version. The adapter does not bypass mandated wipes. Avoid overriding the configured identity, ports or RCON settings in `cfg/server.cfg`.
- For **policy or pinned version changes**, stop the game, edit `/etc/barohost/NAME.toml` with root privileges and restart the corresponding supervisor. Verify status, then run update or start as appropriate. Editing example files has no runtime effect.
- For **failed downloads**, the previous release stays selected and a running game continues. A failure during final state transfer can leave the old release stopped. A failure after the switch can leave the new release stopped. Inspect `sudo journalctl -u baro@survival.service -n 80` and check permissions, space, runtime versions, service limits and game-specific logs. The supervisor discards terminal output to protect chat. Troubleshoot launch problems locally in a disposable copy under the slot account. If the release switched but the game failed to launch, restore compatible binaries and world data from backup. Never assume that downgrading a converted world is safe.
- For **disconnects**, check status before repeating requests, especially console commands. The SQLite receipt journal tracks the last 4,096 accepted interaction IDs per slot, without storing console text. A fresh Discord command has a new ID. Operations left pending when the supervisor dies are marked interrupted on startup and never replayed automatically. A crash can occur after a side effect but before its result is recorded. The release switch uses a same-filesystem rename. It is not a transaction over game saves or power loss.
- For **boot recovery**, `resume_on_boot` defaults to false. When true, a successful start writes a marker. The worker can resume a previously running instance after service or VM restart. An ordinary game exit clears it. Mid-update recovery can require manual review. Check for stale markers and game state after abrupt failures.
- For **immediate revocation**, remove the relevant public key from the root-owned `/var/lib/barolink/.ssh/authorized_keys`, block the management connection and update the bot inventory. Stop the slot's socket and service locally for emergency isolation. An already accepted task may still run. Change compromised credentials and inspect the host.

## 8. Add a provider

1. Create a module in `games/`. Extend `GameProvider` in `games/base.py` or `SteamProvider` in `games/steam.py`. Keep the provider key stable. Only host administrators can install modules.
2. Declare the key, display title, main port protocol and shutdown command. Reserve extra ports through `reserve()`. Use a lowercase key matching `[a-z][a-z0-9-]{0,31}` and a title of up to 48 ASCII characters containing letters, numbers, spaces, dots, colons or hyphens. Start the title with a letter or number. The bot validates that metadata without loading game-specific code.
3. Implement the executable arguments in `launch()`. Use `prepare()` for state transfer after shutdown. The standard console uses stdin or a terminal. Override `send()` for another private transport. A Steam provider supplies the app ID and executable and inherits branch handling and automatic build checks. Providers without build metadata keep automatic updates disabled.
4. Import the class in `providers.py`, add it to `BUILTINS`, provide a sample TOML and tests, then reinstall and restart the supervisor. Never load a module path, executable or arbitrary SteamCMD arguments from Discord.

Before admitting players, test a denied user, a different guild, a wrong key, a successful in-game command, a normal save and stop, an update on a disposable world, a bot restart during installation, and restoration from backup.
