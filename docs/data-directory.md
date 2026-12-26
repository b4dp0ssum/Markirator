# Data Directory

The application is portable: all mutable state is stored next to the executable.

| Path | Contents |
|------|----------|
| `markirator.db` | SQLite database of galleries, files, attributes, and sets (created on first launch) |
| `appsettings.json` | Settings |
| `logs\` | NLog logs |
| `qdrant\storage\`, `qdrant\snapshots\` | Local Qdrant data |
| `XnViewBackups\` | Backups of `XnView.db` created before export |

If there is no `markirator.db` next to the executable, a new empty database is created.
When updating the application, do not overwrite `appsettings.json` or `markirator.db` with files from the new archive.
