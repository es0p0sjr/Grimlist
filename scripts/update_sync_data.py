"""Prepare the files in sync/, which the apps read from GitHub when the user presses Sync data.

  python scripts/update_sync_data.py check                     Check both files. Changes nothing.
  python scripts/update_sync_data.py package <file.json>       Take over a new data package.
  python scripts/update_sync_data.py stratagems                Download the current Wahapedia export.
  python scripts/update_sync_data.py stratagems --from <zip>   Take over an export that you already have.

Every file is checked before it replaces the old one. The script never commits or pushes: publishing is the
push to main, and that stays a decision of the project owner. See docs/deployment.md.
"""
import argparse
import csv
import hashlib
import io
import json
import os
from pathlib import Path
import re
import sys
import urllib.request
import zipfile
from datetime import datetime

ROOT = Path(__file__).resolve().parents[1]
SYNC = ROOT / "sync"
PACKAGE = "grimlist-data-11e.json"
STRATAGEMS = "wahapedia-stratagems-11e.zip"
INCLUDED = ROOT / "src/GrimList.Application/Resources/updates"
EXPORT = "https://wahapedia.ru/wh40k11ed/"
REVISION, FACTIONS, CARDS = "Last_update.csv", "Factions.csv", "Stratagems.csv"
PACKAGE_LIMIT, FILE_LIMIT = 16 * 1024 * 1024, 8_000_000  # The limits of the app.
ENVELOPE = re.compile(rb'\{"FormatVersion":2,"Sha256":"([0-9A-Fa-f]{64})","Data":(\{.*\})\}\s*', re.DOTALL)
COLUMNS = {"id", "name", "faction_id", "detachment", "detachment_id", "type", "cp_cost", "description"}


class Refused(Exception):
    pass


def read_package(content):
    """Returns the revision as (date, number), its name and the hash. The hash covers the raw Data text."""
    if len(content) > PACKAGE_LIMIT:
        raise Refused("The data package exceeds 16 MiB.")
    match = ENVELOPE.fullmatch(content)
    if not match:
        raise Refused("This is not a format 2 data package.")
    digest = hashlib.sha256(match[2]).hexdigest()
    if digest != match[1].decode().lower():
        raise Refused("The data package failed its integrity check.")
    try:
        data = json.loads(match[2])
    except ValueError as error:
        raise Refused("The data package is not valid JSON.") from error
    # The licence of the 40kdc-data unit data is not confirmed, so it must never be published.
    if data.get("Datasheets") is not None or b"40kdc" in content.lower():
        raise Refused("This package holds 40kdc-data unit data. It must not be published.")
    name = str(data.get("ReleaseId", ""))
    revision = re.fullmatch(r"grimlist-data-11e-(\d{4}\.\d{2}\.\d{2})\.(\d{1,8})", name)
    if not revision:
        raise Refused("The data package has no valid revision.")
    return (revision[1], int(revision[2])), name, digest


def table(content, name):
    try:
        text = content.decode("utf-8-sig")
    except UnicodeDecodeError as error:
        raise Refused(f"{name} is not UTF-8 text.") from error
    return list(csv.DictReader(io.StringIO(text, newline=""), delimiter="|", quoting=csv.QUOTE_NONE))


def read_export(content):
    """Returns the export time, the number of Stratagems and the three files."""
    try:
        with zipfile.ZipFile(io.BytesIO(content)) as archive:
            entries = archive.infolist()
            if sorted(e.filename for e in entries) != sorted([REVISION, FACTIONS, CARDS]):
                raise Refused("The ZIP must contain only Stratagems.csv, Factions.csv and Last_update.csv.")
            if any(not 0 < e.file_size <= FILE_LIMIT for e in entries):
                raise Refused("A file of the export is empty or too large.")
            files = {e.filename: archive.read(e) for e in entries}
    except zipfile.BadZipFile as error:
        raise Refused("The Stratagem export is not a readable ZIP.") from error
    times = [row.get("last_update") or "" for row in table(files[REVISION], REVISION)]
    try:
        time, = times
        datetime.strptime(time, "%Y-%m-%d %H:%M:%S")
    except ValueError as error:
        raise Refused("Last_update.csv needs one valid export time.") from error
    links = [row.get("link") or "" for row in table(files[FACTIONS], FACTIONS)]
    if not links or not all(re.match(r"https://(www\.)?wahapedia\.ru/wh40k11ed/factions/", link) for link in links):
        raise Refused("Factions.csv is not the 11th-edition export.")
    cards = table(files[CARDS], CARDS)
    if not cards or not COLUMNS <= set(cards[0]) or not any(row["type"] == "Core Stratagem" for row in cards):
        raise Refused("Stratagems.csv is not the 11th-edition export.")
    return time, len(cards), files


def new_package(content, published):
    """Checks a new package against the published and included ones. False when it is already there."""
    revision, name, digest = read_package(content)
    for other in published:
        other_revision, other_name, other_digest = read_package(other)
        if name == other_name and digest != other_digest:
            raise Refused(f"{name} already exists with other content. New content needs a higher revision.")
        if revision < other_revision:
            raise Refused(f"{name} is older than {other_name}.")
    return content != published[0]


def new_export(content, published):
    time, count, files = read_export(content)
    old_time, old_count, old_files = read_export(published)
    if time < old_time:
        raise Refused(f"The export of {time} is older than the one of {old_time}.")
    if time == old_time:
        if files != old_files:
            raise Refused(f"The export of {time} differs from the published one with the same time.")
        return False
    if count < old_count * 0.9:
        raise Refused(f"The export has only {count} Stratagems instead of {old_count}. Check it before publishing.")
    return True


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *_):
        return None


def download_export():
    opener = urllib.request.build_opener(NoRedirect)

    def read(name):
        request = urllib.request.Request(EXPORT + name, headers={"User-Agent": "GrimList/1.0", "Cache-Control": "no-cache"})
        with opener.open(request, timeout=60) as response:
            content = response.read(FILE_LIMIT + 1)
        if len(content) > FILE_LIMIT:
            raise Refused(f"{name} is too large.")
        return content

    first, factions, cards, last = (read(name) for name in (REVISION, FACTIONS, CARDS, REVISION))
    if first != last:
        raise Refused("Wahapedia published a new export during the download. Try again.")
    return pack({REVISION: first, FACTIONS: factions, CARDS: cards})


def pack(files):
    output = io.BytesIO()
    with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED) as archive:
        for name in (REVISION, FACTIONS, CARDS):
            entry = zipfile.ZipInfo(name)  # A fixed file time: the same export gives the same ZIP.
            entry.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(entry, files[name])
    return output.getvalue()


def replace(path, content):
    temporary = path.with_name(path.name + ".new")
    temporary.write_bytes(content)
    os.replace(temporary, path)


def check():
    package = (SYNC / PACKAGE).read_bytes()
    new_package(package, [(INCLUDED / PACKAGE).read_bytes()])
    _, name, digest = read_package(package)
    time, count, _ = read_export((SYNC / STRATAGEMS).read_bytes())
    print(f"Data package: {name}, data hash {digest}")
    print(f"Stratagems:   export of {time}, {count} entries")


def main(arguments=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("check")
    commands.add_parser("package").add_argument("file", type=Path)
    commands.add_parser("stratagems").add_argument("--from", dest="file", type=Path)
    options = parser.parse_args(arguments)
    try:
        changed = False
        if options.command == "package":
            content = options.file.read_bytes()
            changed = new_package(content, [(SYNC / PACKAGE).read_bytes(), (INCLUDED / PACKAGE).read_bytes()])
            if changed:
                replace(SYNC / PACKAGE, content)
        elif options.command == "stratagems":
            content = options.file.read_bytes() if options.file else download_export()
            changed = new_export(content, (SYNC / STRATAGEMS).read_bytes())
            if changed:
                replace(SYNC / STRATAGEMS, content)
        check()
    except (Refused, OSError) as error:
        print(f"Refused, nothing changed: {error}", file=sys.stderr)
        return 1
    if options.command != "check":
        print("Changed in sync/. Not published yet: run the app checks, then commit and push to main."
              if changed else "Nothing new. sync/ is unchanged.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
