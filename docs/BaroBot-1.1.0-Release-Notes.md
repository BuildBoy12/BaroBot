# BaroBot 1.1.0

Changes since `BaroBot-main.zip` (commit `f3158d1`, project version `1.0.3`).

> [!IMPORTANT]
> This update requires a database migration and persistent storage for the quote deletion journal. New voice rooms no longer grant renters Manage Channels or Move Members by default.

## New commands

| Command | What it does |
| --- | --- |
| `/steam unlink` | Removes your Steam link, saved games and automatic grant preference in this server. You keep your existing Discord roles. |
| `/category pending` | Lists interrupted category archives and removals, with the command to resume each one. |
| `/category resume` | Continues a saved operation using its original category ID and action, even if the parent category is already gone. |

## Changes for members and admins

- **Category recovery** — BaroBot saves the approved channels, role and destination before changing Discord. A restart leaves unfinished operations pending for an administrator. Cleanup stops if an unexpected child appears or an archived channel has incorrect permissions. The configured archive is protected from removal.
- **Steam roles** — Importing a self-assignable category with a positive Steam app ID now schedules grants for opted-in members. The bot skips unnecessary member downloads. Self-service, Steam sync and automated role deletion now reject roles with explicit channel permission denials.
- **Voice rooms** — Each member has a 30-second cooldown between creation attempts per server. Servers can opt back into the two management permissions for new rooms. Existing rooms keep their current permissions.
- **Moderation logs** — Only public text and announcement channels qualify. Admins can exclude channels or entire categories. The bot checks visibility and exclusions when it receives an event and again before delivery.
- **Server data** — After a confirmed departure, BaroBot retains non-quote data for 30 days by default. It rechecks membership before deletion. A confirmed rejoin cancels cleanup.
- **Help** — `/help` now lists the commands registered for the current scope, including server-only test deployments.

## Quote deletion and recovery

Pending deletions now survive restarts once written to disk. Failed batches retry independently, so one failed deletion no longer holds up unrelated channels.

At 2,048 pending batches across the bot, new quote reads pause. They resume once the backlog drops below that threshold and every remaining batch has an in-memory filter. A bulk deletion event counts as one batch. Monitor disk space during database outages. A crash before a batch reaches disk can still lose that event.

## Fixes and maintenance

- Concurrent edits to a category now preserve unrelated fields. A delayed edit can no longer recreate a deleted category.
- Updating the log channel and archive destination at the same time now preserves both settings.
- If category or generator creation fails, BaroBot removes unused resources when safe and preserves occupied or changed resources for review.
- Voice events and moderation log delivery now run in background workers. Reconciliation now removes stale rental and generator records when Discord confirms a channel is missing with a null response.
- Structured JSON logging replaces the static `Log` helper. Discord.Net diagnostics include sanitized exception details. New metrics track moderation log latency, failures and dropped events.
- CI now checks StyleCop and XML documentation in both projects. The standard suite grew from 21 to 74 test cases, with seven new MySQL integration tests.

## Upgrading from this archive

1. Back up MySQL, stop competing writers and test on a restored copy. Run `database-upgrade/01-check.sql` and resolve duplicate registrations or conflicting indexes. Startup now rejects unique quote indexes that omit `MessageId`.
2. Apply `02-unique-keys.sql` and `03-recovery.sql` from the same directory. These add missing indexes, category revisions, saved cleanup plans and server departure records. Leave `BAROBOT_SCHEMA_MODE` unset for normal startup.
3. Give the bot a writable, persistent `BAROBOT_STATE_DIR`. In Docker, mount a volume at `/var/lib/barobot`. Keep each journal with its original database.

### New optional settings

| Environment variable | Purpose |
| --- | --- |
| `BAROBOT_MANAGED_RENTAL_GUILDS` | Comma-separated server IDs that grant new renters Manage Channels and Move Members. Defaults to none. |
| `BAROBOT_RENT_COOLDOWN_SECONDS` | Seconds between rental attempts. Defaults to 30. |
| `BAROBOT_LOG_EXCLUDED_CHANNELS` | Comma-separated channel IDs to exclude from moderation logs. |
| `BAROBOT_LOG_EXCLUDED_CATEGORIES` | Comma-separated category IDs whose children are excluded from moderation logs. |
| `BAROBOT_GUILD_RETENTION_DAYS` | Days to retain non-quote data after departure. Defaults to 30. |
