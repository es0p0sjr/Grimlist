"""Build a neutral offline source from a portable GrimList export."""
import argparse
import gzip
import hashlib
import json
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("library", type=Path)
parser.add_argument("--release", required=True)
parser.add_argument("--install-revision", type=int, help="Positive revision for an automatic installer catalogue replacement")
parser.add_argument("--output", type=Path, default=Path(__file__).resolve().parents[1] / "src/GrimList.Application/Resources/included")
args = parser.parse_args()
raw = args.library.read_bytes()
data = json.loads(raw)
allowed = {"Source", "Units", "Game", "Detachments", "ReferenceCards", "ReferenceOnly", "SchemaVersion", "ReferenceCoverage", "FactionContexts", "RulesPacks", "DetachmentSources"}
if set(data) - allowed or data.get("ReferenceOnly") or not data.get("Units"):
    raise ValueError("Only a complete neutral library export may be included")

def neutral(value):
    if isinstance(value, dict):
        for key, child in value.items():
            if key == "ImportedAt": value[key] = ""
            else: neutral(child)
    elif isinstance(value, list):
        for child in value: neutral(child)

neutral(data)
body = json.dumps(data, ensure_ascii=False, allow_nan=False, separators=(",", ":")).encode("utf-8")
if len(body) > 128_000_000:
    raise ValueError("Included source exceeds the current document limit")
manifest = dict(ReleaseId=args.release, FormatVersion=1, DatasetSchemaVersion=data["SchemaVersion"],
    DatabaseSchemaVersion=3, Sha256=hashlib.sha256(body).hexdigest().upper(), ContentBytes=len(body),
    Units=len(data["Units"]), Factions=len({u["Faction"] for u in data["Units"]}), Detachments=len(data["Detachments"]),
    ReferenceCards=len(data["ReferenceCards"]), InputSha256=hashlib.sha256(raw).hexdigest().upper())
if args.install_revision is not None:
    if args.install_revision < 1:
        parser.error("--install-revision must be positive")
    manifest["InstallRevision"] = args.install_revision
args.output.mkdir(parents=True, exist_ok=True)
(args.output / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
(args.output / "library.json.gz").write_bytes(gzip.compress(body, mtime=0))
print(json.dumps(manifest, indent=2))
