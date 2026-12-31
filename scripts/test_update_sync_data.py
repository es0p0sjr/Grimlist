"""python -B -m unittest scripts.test_update_sync_data   (offline; uses temporary folders)"""
import contextlib
import hashlib
import io
import json
from pathlib import Path
import tempfile
import unittest
from unittest import mock

from scripts import update_sync_data as sync


def package(revision, **sections):
    data = json.dumps({"ReleaseId": "grimlist-data-11e-" + revision, **sections}, separators=(",", ":"))
    return f'{{"FormatVersion":2,"Sha256":"{hashlib.sha256(data.encode()).hexdigest()}","Data":{data}}}\n'.encode()


def export(time, cards=10, text="Effect."):
    rows = "".join(f"{n}|Card {n}|ORK|Horde|d1|{'Core' if n == 0 else 'Horde'} Stratagem|1|{text}|\n" for n in range(cards))
    return sync.pack({sync.REVISION: f"\ufefflast_update|\n{time}|\n".encode(),
                      sync.FACTIONS: b"id|name|link|\nORK|Orks|https://wahapedia.ru/wh40k11ed/factions/orks/|\n",
                      sync.CARDS: ("id|name|faction_id|detachment|detachment_id|type|cp_cost|description|\n" + rows).encode()})


class UpdateSyncData(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        for name in ("sync", "included"):
            (self.root / name).mkdir()
            (self.root / name / sync.PACKAGE).write_bytes(package("2026.12.31.5"))
        (self.root / "sync" / sync.STRATAGEMS).write_bytes(export("2026-12-25 10:00:00"))
        for name, value in (("SYNC", self.root / "sync"), ("INCLUDED", self.root / "included")):
            patch = mock.patch.object(sync, name, value)
            patch.start()
            self.addCleanup(patch.stop)

    def run_with(self, command, content, option=()):
        source = self.root / "new"
        source.write_bytes(content)
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()) as errors:
            code = sync.main([command, *option, str(source)])
        return code, errors.getvalue()

    def files(self):
        return {p.name: p.read_bytes() for p in (self.root / "sync").iterdir()}

    def refused(self, reason, command, content, option=()):
        before = self.files()
        code, errors = self.run_with(command, content, option)
        self.assertEqual(code, 1)
        self.assertIn(reason, errors)
        self.assertEqual(self.files(), before)

    def test_package(self):
        newer = package("2026.12.31.10")
        self.assertEqual(self.run_with("package", newer)[0], 0)
        self.assertEqual(self.files()[sync.PACKAGE], newer)
        self.assertEqual(self.run_with("package", newer)[0], 0)
        self.refused("older", "package", package("2026.12.31.9"))
        self.refused("other content", "package", package("2026.12.31.10", Units=[1]))
        self.refused("40kdc", "package", package("2027.01.01.1", Datasheets={}))
        self.refused("40kdc", "package", package("2027.01.01.1", Warnings=["From 40kdc-data"]))
        self.refused("integrity", "package", package("2027.01.01.1").replace(b"2027.01.01.1", b"2027.01.01.2"))
        self.refused("format 2", "package", b"{}")
        self.refused("revision", "package", package("tomorrow"))

    def test_stratagems(self):
        option = ["--from"]
        newer = export("2026-12-28 02:05:25", text="New effect.")
        self.assertEqual(self.run_with("stratagems", newer, option)[0], 0)
        self.assertEqual(self.files()[sync.STRATAGEMS], newer)
        self.refused("older", "stratagems", export("2026-12-26 10:00:00"), option)
        self.refused("same time", "stratagems", export("2026-12-28 02:05:25"), option)
        self.refused("only 5", "stratagems", export("2026-12-29 10:00:00", 5), option)
        self.refused("valid export time", "stratagems", export("yesterday"), option)
        self.refused("readable ZIP", "stratagems", b"<html>", option)

    def test_download_reads_only_the_export(self):
        self.assertIsNone(sync.NoRedirect().redirect_request(None, None, 302, "", {}, "https://example.test/"))
        content = sync.read_export(export("2026-12-29 10:00:00"))[2]
        asked = []

        class Opener:
            def open(self, request, timeout):
                asked.append((request.full_url, dict(request.header_items())))
                return contextlib.closing(io.BytesIO(content[request.full_url.rsplit("/", 1)[1]]))

        with mock.patch.object(sync.urllib.request, "build_opener", return_value=Opener()), contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(sync.main(["stratagems"]), 0)
        self.assertEqual(self.files()[sync.STRATAGEMS], export("2026-12-29 10:00:00"))
        self.assertTrue(all(url.startswith("https://wahapedia.ru/wh40k11ed/") and set(headers) == {"User-agent", "Cache-control"} for url, headers in asked))
        self.assertEqual(len(asked), 4)


if __name__ == "__main__":
    unittest.main()
