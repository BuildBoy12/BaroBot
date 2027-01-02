# BaroBot 1.1.0

A Discord.Net bot for game categories, self-service roles, per-server Steam links, temporary voice rooms, moderation logs and random quotes. It targets .NET 11 and uses NHibernate with MySQL 8.

## Complete source package

Open `BaroBot.sln` in Rider. This tree includes the 1.1.0 fixes, MySQL mapping corrections, Discord server commands and GameHost v3. All previous patches are already applied. Extract into a fresh folder to avoid retaining obsolete source files from an earlier version. Keep deployment secrets, private keys and production data separate.

- [BaroBot 1.1.0 release notes](docs/BaroBot-1.1.0-Release-Notes.md) cover the base release. For current database instructions, use [Database setup and migration](#database-setup-and-migration) below.
- [GameHost v3 setup](GameHost/README.md) covers Minecraft Java, SCP: Secret Laboratory, Barotrauma and Rust. It includes branch selection, opt-in Steam updates and the procedure for adding providers. Set `BAROBOT_GAME_HOSTS_FILE` on the bot to point to your private inventory.
- [Public hosting and SCP:SL replacement](docs/BaroBot-Public-Cutover.md) covers port forwarding, migration and rollback. Follow this guide before using `/server create` on a replacement host. That command installs and starts a new instance. Transfer your existing server data separately.

## First run

1. Install the .NET 11 SDK and provision an empty MySQL 8 database for staging. Use an isolated Discord application for testing.
2. In the Discord developer portal, enable **Server Members Intent** and **Message Content Intent**. Invite the application with the `bot` and `applications.commands` scopes.
3. Configure the environment below. For a new empty database, follow the schema setup steps before starting normal operation.
4. From the directory containing `BaroBot.sln`, build and run the tests. In Rider, open that solution and run the test project from the Unit Tests window.

```sh
dotnet restore BaroBot.sln
dotnet build BaroBot.sln -c Release --no-restore
dotnet test BaroBot.Tests/BaroBot.Tests.csproj -c Release --no-build
dotnet run --project BaroBot/BaroBot.csproj -c Release --no-build
```

For deployment, publish to a fresh directory. Use the new output even if the source archive contained an older Release build.

```sh
dotnet publish BaroBot/BaroBot.csproj -c Release --no-build -o artifacts/publish
```

## Runtime settings

Set these in the process environment, Rider run configuration or deployment secret store. A local `.env` file is not loaded automatically by the application. Keep credentials outside the repository and supply them at runtime.

| Variable | Use |
|---|---|
| `BAROBOT_DISCORD_TOKEN` | Required Discord bot token |
| `BAROBOT_DATABASE_NAME` | Required MySQL schema |
| `BAROBOT_DATABASE_USER` | Required MySQL user |
| `BAROBOT_DATABASE_PASSWORD` | Required password |
| `BAROBOT_DATABASE_IP` | MySQL host, default `localhost`. In Docker use the database service name on the same network. |
| `BAROBOT_DATABASE_PORT` | Defaults to `3306`. Accepted range is 1 through 65535. |
| `BAROBOT_STEAM_API_KEY` | Needed for Steam profile and game lookups |
| `BAROBOT_TEST_GUILD_ID` | Register in this test guild. Omit completely to register global commands. An empty value is invalid. |
| `BAROBOT_SCHEMA_MODE` | Only the exact value `update` enables schema changes. Omit for normal startup validation. |
| `BAROBOT_STATE_DIR` | Writable, persistent directory for one bot instance and one database. Defaults to `.barobot-state` under the working directory, or `/var/lib/barobot` in the included Docker image. |
| `BAROBOT_MANAGED_RENTAL_GUILDS` | Comma-separated guild IDs that explicitly grant Manage Channel and Move Members to new renters. Empty by default. |
| `BAROBOT_RENT_COOLDOWN_SECONDS` | Minimum time between creation attempts per member per guild. Defaults to 30 seconds. Range 1–3600. |
| `BAROBOT_LOG_EXCLUDED_CHANNELS` | Comma-separated channel IDs excluded from edit and deletion logs. |
| `BAROBOT_LOG_EXCLUDED_CATEGORIES` | Comma-separated category IDs whose children are excluded from logs. |
| `BAROBOT_GUILD_RETENTION_DAYS` | Grace period for non-quote data after a confirmed guild departure. Defaults to 30 days. Range 1–3650. |

Invalid nonempty ID lists and out-of-range values stop startup. Restart after changing settings. Example values below use illustrative Discord IDs.

```sh
BAROBOT_MANAGED_RENTAL_GUILDS=123456789012345678
BAROBOT_RENT_COOLDOWN_SECONDS=30
BAROBOT_LOG_EXCLUDED_CHANNELS=123456789012345679,123456789012345680
BAROBOT_LOG_EXCLUDED_CATEGORIES=123456789012345681
BAROBOT_GUILD_RETENTION_DAYS=30
```

### Docker

The example assumes a Docker network called `barobot` shared with MySQL. Put the settings above in a private file, one `NAME=value` per line. Use separate volumes and credentials for staging and production. Keep `BAROBOT_STATE_DIR` at the image default for the mount below.

```sh
docker build -t barobot:1.1.0 .
docker volume create barobot-staging-state
docker run --rm --network barobot --env-file /absolute/private/path/barobot-staging.env \
  --mount type=volume,src=barobot-staging-state,dst=/var/lib/barobot barobot:1.1.0
```

For a bind mount, grant write access to the image's non-root app user. Keep the volume across container replacement. A pending deletion journal belongs to its original database. Do not share it across installations.

## Database setup and migration

**New database.** Create the schema first. With a temporary DDL-capable user and `BAROBOT_SCHEMA_MODE=update`, start the bot once against the empty staging database. Stop it after initialization, remove the variable and restart with the runtime account. Verify the indexes with [01-check.sql](database-upgrade/01-check.sql). Keep production DDL privileges separate from normal read and write access.

**Existing database from the reviewed project.**

1. Back up MySQL, restore a staging copy, and stop competing writers during the upgrade. MySQL can commit DDL statements separately.
2. Run [01-check.sql](database-upgrade/01-check.sql). Resolve duplicate guild configurations and duplicate category names within a guild. The application trims and compares names without regard to case. Review the column collation and use a case-insensitive collation for matching cross-process enforcement.
3. For an older schema only, compare its columns with [the legacy reference](database-upgrade/00-legacy-reference.sql). Apply only missing changes after review. This file assumes existing domain tables and is not a complete initial schema. Legacy links with guild ID zero are inactive. Relink per guild. Approve historical roles and category ownership individually after verification.
4. Run [02-unique-keys.sql](database-upgrade/02-unique-keys.sql) on the staged copy. It skips equivalent existing unique keys. The unique guild key makes per-field configuration upserts safe even on first use. The category key rejects duplicate names within a server. No script deletes or merges conflicting data.
5. Run [03-recovery.sql](database-upgrade/03-recovery.sql) after resolving all duplicate IDs and inspecting legacy indexes. This adds the NHibernate category revision, a nullable cleanup plan, the departure table and missing indexes. Existing registrations have no pending operation. A global unique index on `SteamLink(UserId)` or `Category(Name)` needs manual review before removal. The scripts never silently drop an existing key.
6. Check the resulting indexes, especially unique `GuildConfig(GuildId)`, unique `Category(GuildId, Name)`, unique `SteamLink(GuildId, UserId)` and a non-unique lookup index on `QuoteMessage(GuildId, ChannelId)`. The only required unique quote key is `MessageId`. Every additional unique key on that table must also include the full `MessageId` column. Invisible keys still affect inserts. Inspect the final result of `01-check.sql` for unsafe indexes in either column order. Confirm startup with schema mode unset. Repeat the reviewed sequence during the production maintenance window. Restore the matching database backup and previous build for rollback if needed.

**Boolean columns.** MySQL stores `BOOLEAN` as `TINYINT(1)`. The mappings use that spelling so NHibernate can compare them with the `tinyint` type MySQL reports. Check `Category.BotOwned`, `Category.SelfAssignable`, `Category.ResolveIpOnQuery` and `SteamLink.UpdateAutomatically` in the column results from `01-check.sql`. Columns already stored as `TINYINT(1)` need no change. If an earlier script created `BIT(1)` columns, review the values, nullability and defaults on the staging copy before planning a conversion. The bot will report mismatches during validation.

If you discover a conflicting unique quote key, review its purpose and correct it on a backup first. A previously incomplete index can have gaps below its highest saved message ID. After fixing the key, rebuild affected channel indexes from Discord history with the bot stopped for the database maintenance step. Preserve the deletion journal throughout recovery.

## Discord permissions and commands

- Give the bot View Channel, Read Message History, Send Messages and Embed Links where required. For category and rental management it also needs Manage Channels, Manage Roles and Move Members as applicable. Position its highest role above managed game roles.
- `/help` uses the command collection Discord returned at startup. Staging help is limited to the configured guild.
- `/category` requires Manage Channels and Manage Roles. `/configure` requires Manage Server. `/makegenerator` requires Manage Channels. Renters get View Channel, Connect, Speak and Stream. Management grants need explicit guild opt-in. Inherited permissions still apply. Existing rooms keep their current overwrites.
- `/role list` and `/role toggle` use approved, unprivileged game roles. Any explicit channel denial makes a role ineligible for self-service, Steam synchronization and automated role deletion. Only view grants inside its registered category are permitted. An import with self-assignment enabled and a positive game ID schedules automatic grants. Other imports stay out of automatic grants.
- `/steam link`, `/steam toggle` and `/steam sync` operate in one server. `/steam unlink` removes the member’s link, saved games and automatic grant preference in this guild. Existing Discord roles remain. Automatic grants require opt-in. Manual sync can remove eligible roles. A public Steam profile does not prove account ownership and must never authorize privileged access.
- `/randomquote pull` replies privately. Eligible sources are registered categories and fully public channels. The caller and bot both need access to the history. The first scan runs in the background. Subsequent pulls reuse 15-minute snapshots and the MySQL ID index.
- `/configure log-channel` requires a private text channel with an explicit everyone view denial. Only the bot and server managers may have explicit view grants. Give the bot send and embed permissions. Only public text and announcement channel sources are eligible. The bot checks source privacy and exclusions at intake and delivery. Threads, restricted sources and unavailable channels are skipped. Previously delivered moderation entries can retain content after quote deletion.

## Failure recovery and monitoring

### Category recovery

The bot commits the confirmed action, original parent ID, role ID, destination and child IDs before changing Discord. Address and game edits load the current version in a transaction, update only their fields and never insert a missing registration. Create, import, edits, cleanup and archive configuration share the guild lock within the bot process. Run one bot instance per database. A conflicting version from an external writer fails the operation.

1. After a failure, run `/category pending` in the affected server. Inspect the remaining channels, original role and configured archive. The bot preserves the registration until all steps finish.
2. Resolve changed permissions or unexpected channel moves. Restore the original archive destination if the setting changed. Newly added children are outside the confirmed plan and block deletion.
3. Use the original category ID even if its Discord object is gone. For example, run `/category resume category-id:123456789012345678 operation:archive` or use `operation:remove` for a confirmed removal. The original action must match. A restart alone never resumes destructive operations.
4. Verify the pending entry disappears. The bot checks each surviving child against a fresh Discord inventory before deleting the original parent, removing the role and clearing the registration. Every archived child must have exactly two overwrites. The everyone role must deny View Channel and the bot member must allow View Channel. No additional bits or recipients are allowed. A manually moved channel with different permissions pauses cleanup. Correct its location and permissions before resuming. Discord administrators retain their inherent access. If a deleted archive destination cannot be restored, reconcile the registration and resources manually from the backup.

Keep the archive outside bot-owned game categories. The active archive is protected from destructive category commands. Imported registrations still unlink without deleting the underlying Discord resources.

### Guild retention

A Discord `LeftGuild` event queues quote removal and records the start of the grace period in the same MySQL transaction. Temporary gateway outages do not create markers. Rejoining cancels the marker when the worker confirms membership. The worker checks at readiness, on joins and hourly. After the grace period, it requires a connected client, no cached membership and a Discord response confirming an unknown guild or lost access. Discord.Net can return null on HTTP 404. Both a null result and an explicit unknown-guild response use the same guarded cleanup path. The worker rechecks membership under the guild lock and inside the transaction. Uncertain responses, timeouts and cancellation leave the data intact. A conditional transaction then deletes the guild’s configuration, game registrations, pending plans, Steam links, rental records, generators and remaining quote rows. No Discord resources are deleted by retention. Protect database backups separately.

### Workers and monitoring

The host emits structured JSON through `ILogger<T>`. `DiscordLoggingService` subscribes to both Discord.Net log sources before command registration and login. Critical, Error and Warning retain their levels. Info maps to Information, Verbose to Debug and Debug to Trace. Discord.Net and the host each apply their own minimum level. The host category is `BaroBot.Services.DiscordLoggingService`.

The bot filters request-like and credential-like diagnostics before forwarding them. For third-party failures it records exception type names, available Discord or MySQL error codes and stack frames for up to eight nested causes. It omits exception messages, SQL and request data. Restrict access to the resulting operational logs.

Voice callbacks enqueue IDs for eight ordered workers, each with 256 entries. Members retain FIFO ordering. Overflow triggers reconciliation. A missed generator join can require leaving and rejoining. The creation cooldown resets on restart. Reconciliation removes orphaned rentals and generators after an unknown-channel response or REST 404 with a null result. A final cache and connection check protects returning channels. A failed lookup leaves the registration intact.

### Quote deletion

The journal in `BAROBOT_STATE_DIR/quote-deletes` stores message IDs and retry metadata. Existing `.pending` files replay without conversion. Keep this directory on persistent storage with a single bot writer.

- A 128-entry buffer feeds the journal writer. Gateway callbacks normally return after enqueueing. A saturated disk writer applies asynchronous backpressure. A MySQL outage alone does not require waiting for a database transaction in the gateway.
- The consumer streams one file at a time. A batch waits for overlapping page writes. After a failure, its next deadline is saved with the record. Delays start at one second, double and stop increasing at 60 seconds. A commit followed by a crash can cause a safe, repeated delete.
- The service retains at most 2,048 individual deletion filters and 64 command acknowledgments. New quote reads pause at the filter limit or while any batches have only a disk record. A command without an acknowledgment slot reports failure while cleanup remains queued.
- A graceful shutdown waits for accepted events to reach disk within the host timeout. A crash before the atomic rename or a storage failure during shutdown can lose events. Monitor disk space, write errors and the number of pending files. Extending a database outage increases disk usage and the cost of each pass through the journal.
- If storage fails, fix space or permissions promptly. Invalid journal records fail startup. Preserve the files for inspection. A deletion missed while the bot was offline can still be discovered when a later pull checks the original message.

### Other workers

**Discord creation.** A failed creation checks the database if a save may have committed. Unused Discord objects created by the request are removed in reverse order where safe. Occupied, changed or uncertain objects are preserved and logged with IDs. Review those IDs against Discord and MySQL before retrying. A notification failure after the commit leaves the saved category intact. If Steam scheduling is unavailable, members can run `/steam sync`.

**Moderation logs.** A 512-entry queue keeps database reads and Discord sends off the gateway. Permissions are checked again when delivering. The worker emits a duration histogram in milliseconds with stages `queue`, `database` and `discord`, plus counters for failed and dropped entries. The queue is in memory. A full queue rejects new moderation entries and shutdown can interrupt delivery. This queue is separate from durable quote cleanup.

```sh
dotnet-counters monitor --process-id <PID> --counters BaroBot.MessageLogging
```

## Verification

The default suite runs without Discord or MySQL. The extra integration tests require an isolated schema named exactly `barobot_tests` and `BAROBOT_RUN_MYSQL_TESTS=1`. Set the database variables above for a disposable test server, provision its schema as described above, and run the test command. The integration suite checks concurrent settings, deleted and pending category edits, guild retention, guild-scoped Steam unlinking and two writes of the same 100-message quote page followed by a read of all IDs. The GitHub workflow provisions a fresh MySQL 8.4 service and enables schema setup only against its test database. Both projects load StyleCop. The workflow fails on enabled StyleCop warnings or missing public XML documentation. Never supply a production account for this test.

Run these checks in a disposable test guild.

1. Interrupt an archive after moving a child and before removing the parent. Add an extra overwrite to the moved child. Resume and verify that the parent, role and pending registration remain. Restore the two expected overwrites and resume.
2. In a second archive, interrupt cleanup after parent deletion. Restart and confirm that the original category ID still works with `/category resume`.
3. Delete a rental while the bot is offline. Confirm that reconciliation removes only its row.
4. Verify excluded and restricted channels produce no moderation entry. Check both Discord.Net sources in the host logs.
5. Join a generator twice during the cooldown, then try again after it expires. Check room permissions in a default guild and an opted-in guild.

Before release, confirm guild-scoped help, an approved import with and without opted-in members, and log delivery to a private destination in a test server. Simulate a database outage during deletion. Confirm a pending file survives restart with the same state volume and disappears after a successful retry. Simulate a failure during channel creation and verify the bot preserves occupied rooms and unrelated channels.
