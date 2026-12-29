"""Extract the accepted preview's neutral Custodes snapshot; never read armies."""
import argparse
import gzip
import hashlib
import json
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("preview_export", type=Path)
args = parser.parse_args()
raw = args.preview_export.read_bytes()
data = json.loads(raw)
fields = ("Units", "Detachments", "ReferenceCards", "ReferenceCoverage", "FactionContexts", "DetachmentSources")
scoped = {"Source": data["Source"], "Game": data["Game"], "SchemaVersion": 4, "ReferenceOnly": False}
scoped.update({key: [row for row in data.get(key, []) if row["Faction"] == "Adeptus Custodes"] for key in fields})
if [len(scoped[key]) for key in fields] != [39, 13, 120, 13, 1, 1]:
    raise ValueError("Not the accepted Custodes preview snapshot")

def neutral(value):
    if isinstance(value, dict):
        for key, child in value.items():
            if key == "ImportedAt": value[key] = ""
            else: neutral(child)
    elif isinstance(value, list):
        for child in value: neutral(child)

neutral(scoped)
body = json.dumps(scoped, ensure_ascii=False, allow_nan=False, separators=(",", ":")).encode("utf-8")
output = Path(__file__).resolve().parents[1] / "src/GrimList.Application/Resources/updates/custodes-preview.json.gz"
output.write_bytes(gzip.compress(body, mtime=0))
print(json.dumps({"inputSha256": hashlib.sha256(raw).hexdigest(), "sha256": hashlib.sha256(body).hexdigest(),
                  "bytes": len(body), "counts": {key: len(scoped[key]) for key in fields}}, indent=2))
