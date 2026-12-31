# Files for Sync data

GrimList reads these files from the `main` branch when the user presses **Sync data**. A push to `main` that changes a file here publishes it to every app that uses this folder.

| File | Contents |
| --- | --- |
| `grimlist-data-11e.json` | The GrimList data package: official points, costs, errata checklist and approved errata |
| `wahapedia-stratagems-11e.zip` | The Wahapedia 11th-edition Stratagem export: `Stratagems.csv`, `Factions.csv` and `Last_update.csv` |

- Do not edit, rename or move these files. Change them only with `scripts/update_sync_data.py`. See [Publish data for Sync data](../docs/deployment.md#publish-data-for-sync-data).
- Never put official rules wording, 40kdc-data unit data, armies or personal data here. The folder is public.

Source of the Stratagems: [Wahapedia](https://wahapedia.ru/wh40k11ed/the-rules/data-export/).
