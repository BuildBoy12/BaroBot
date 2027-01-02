# BaroBot public hosting and SCP:SL replacement

Use this alongside the GameHost v3 guide. It replaces the assumption that players connect through a VPN. Keep the public hostname and working SCP:SL player port. During cutover, redirect the existing router rule to the replacement VM. Only one server should be using your production identity at a time.

## Record the working setup

| Item | Value to record privately |
| --- | --- |
| Public hostname and IP | |
| External game port and protocol | |
| Current internal IP and port | |
| Replacement VM's reserved internal IP and port | |
| Other required game ports or IPv6 rules | |
| Steam branch, game build and plugin versions | |
| Current server account, configuration path and data stores | |
| Last verified backup and rollback owner | |

Do not put verification tokens, passwords or keys in this checklist. Save the old router rule before editing it. If your current public and internal ports differ, preserve that working mapping and verify what the game advertises.

## Separate player traffic from management

Put the public game VM on an isolated game network or VLAN. Use firewall rules to deny new connections from that network to the Proxmox management interface, bot database, backups and household LAN. Allow the required return traffic and outbound game authentication, updates, DNS and time services. Keep the bot on a separate guest. An ordinary VM attached to the same unrestricted LAN still has access to that LAN.

| Traffic | Route |
| --- | --- |
| Public players | Existing public IP and game port to the replacement VM's game port |
| BaroBot control | Bot's private IP to the VM's private SSH port, with a restricted key per slot |
| Administrator access | Trusted management network or VPN |
| Rust WebRCON | Loopback only inside the Rust VM |
| Proxmox, MySQL, deployment keys and GameHost control sockets | No public forwarding |

Keep the private management IP and SSH port in `hosts.json`. The source IP passed to `add-slot.sh` is the address sshd sees from BaroBot. Keep existing public DNS separate. Multiple names sharing one IPv4 address still share a port namespace. Ordinary port forwarding distinguishes destination IP, protocol and port. It cannot distinguish those DNS names. If an AAAA record exists, check the IPv6 address and inbound firewall independently. An IPv4 forwarding change does not move IPv6 traffic.

## Player ports and provider settings

These are v3 example values. Match the ports configured on your hosts and only expose services you intend players to use.

| Game | Player port | Additional considerations |
| --- | --- | --- |
| SCP: Secret Laboratory | Existing UDP port, often 7777 | Reuse your proven game rules. Confirm the server's advertised address and verification status after the switch. |
| Minecraft Java | TCP 25565 | New slots enable the whitelist. Keep online authentication enabled. Change whitelist policy separately if anyone should be able to join. |
| Barotrauma | UDP 27015 | UDP 27016 is the example Steam query port. The current adapter passes `-public false` and `-upnp false`. Public listing needs a provider change. |
| Rust | UDP 28015 | UDP 28017 is the example query port. Keep TCP 28016 private. The example disables the Rust+ companion service. |

Use the intended public query ports for server discovery where required. Never forward a whole range merely to cover two nonadjacent ports. BaroBot's current `/category ip` expects a bare host, and `resolve-on-query:false` preserves recognized domains. The current implementation does not parse `hostname:port`. Publish a nondefault player port separately until explicit endpoint support is added.

## Prepare without interrupting the live server

- [ ] Create the replacement as a separate VM with a stable private address. Keep the router pointing to the existing server.
- [ ] Keep automatic updates and automatic boot recovery disabled during migration. Match the existing branch and check the actual build. SteamCMD can install a newer build even on the same branch.
- [ ] Back up the current game configuration, staff and Remote Admin permissions, bans, whitelist, plugin assemblies and configuration, plugin data, external databases and verification material. Identify what changes while the old server is live.
- [ ] Test with a private staging identity. Keep the production verification material off the test instance. Blocking inbound traffic alone does not block outbound server-list registration. If necessary, restrict staging egress or use a separate test port until cutover.
- [ ] Remember that `/server create` both installs and launches LocalAdmin. It does not import your current installation. Stop the test game before restoring data. The example `lab` unit uses `/var/lib/baro-lab` as its home. Inspect the paths the new build actually created, including port-specific configuration under that user's home.
- [ ] Check file ownership, external data connections and plugin compatibility. Do not attach both instances to the same writable production data during testing. Test joins over the private network, staff permissions, clean shutdown and restart.
- [ ] On a disposable copy, test a full GameHost update. The SCP:SL provider replaces the release directory. It does not migrate arbitrary plugins or custom files installed alongside LocalAdmin. Keep persistent files outside the alternating build directories or implement and test a provider-specific migration first.

## Cut over

1. Announce maintenance. Stop the old server gracefully and disable its automatic restart. Leave the original VM and files available for rollback.
2. Take a final consistent backup and transfer the last changes with both game processes stopped. Follow Northwood's current verification rules for a replacement host. Be ready to reverify. A stable IP and port do not guarantee the listing will carry over.
3. Apply production settings to the new instance, set the intended port and restore any supported identity material securely. Make sure the temporary test configuration is no longer active.
4. Change only the internal destination of the existing game forwarding rule and any required companion rules. Start the replacement. Leave the public A record unchanged if it already points at the same WAN IP.
5. Join from outside the LAN using the normal hostname and port. Check direct join, the public listing, staff and ordinary player permissions, plugins and a full round. A local bound-port check cannot verify the internet route. Test IPv6 separately if advertised.
6. After a stable observation period, take a fresh backup. Enable automatic updates only after a full update and restore drill. Use a low-traffic window and test a player warning, or select `restart_running = false` for operator-controlled downtime.

## Roll back if necessary

If public joins, the listing or critical plugins fail, stop the replacement and disable its restart policy. Preserve new moderation and plugin changes before restoring anything. Restore the saved forwarding rule and the compatible original data, then start only the original server. Confirm external joins again. Reconcile any writes made during the failed cutover before retrying.
