"""Verify sample output and malformed inputs with an already built project."""
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
COMMAND = ["dotnet", str(ROOT / "bin/Release/net8.0/App.dll")]


def run(path, expected_code=0):
    result = subprocess.run([*COMMAND, str(path)], cwd=ROOT, text=True, capture_output=True, timeout=20)
    assert result.returncode == expected_code, (result.returncode, result.stdout, result.stderr)
    return json.loads(result.stdout) if expected_code == 0 else result.stderr.strip()


def variant(data, expected_code=0):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "input.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return run(path, expected_code)


sample = json.loads((ROOT / "sample.json").read_text(encoding="utf-8"))
report = run(ROOT / "sample.json")
assert variant({}, 2), "Expected a clear error for missing input fields"

assert (report["matched"], report["conflicts"], report["missing"], report["invalidExpected"]) == (1, 1, 1, 1)
assert report["invalidCatalog"] == [{"rowNumber": 4, "isbn": "9780306406158"}]
assert [row["status"] for row in report["results"]] == ["match", "edition-conflict", "not-found", "invalid-isbn"]
assert report["results"][0]["normalized"] == "9780306406157"
assert [row["matchesExpected"] for row in report["results"][1]["candidates"]] == [True, False]
record = {"isbn": "0-8044-2957-x", "title": "Studio Archive", "edition": "First"}
assert variant({"expected": [record], "catalog": [record]})["matched"] == 1
assert variant({"expected": [{**record, "isbn": "080442957:"}], "catalog": []})["invalidExpected"] == 1
assert variant({"expected": [{**record, "isbn": "1234567890128"}], "catalog": []})["invalidExpected"] == 1
assert variant({"expected": [{**record, "title": ""}], "catalog": []}, 2)
print("Sample, edge case and invalid input checks passed.")

root = Path(__file__).resolve().parent
with TemporaryDirectory() as directory:
    path = Path(directory) / "case.json"
    data = json.loads((root / "sample.json").read_text(encoding="utf-8"))
    data.update({'catalog': [{'isbn': '0-306-40615-2', 'title': 'A', 'edition': 'First'}, {'isbn': '9780306406157', 'title': 'A', 'edition': 'First'}]})
    path.write_text(json.dumps(data), encoding="utf-8")
    args = ['dotnet', 'bin/Release/net8.0/App.dll'] + [str(path)]
    actual = json.loads(subprocess.check_output(args, cwd=root, timeout=30))
    assert actual["duplicateCatalogIsbns"] == ['9780306406157'], actual
    path.write_text("{" + json.dumps(next(iter(data))) + ":-1," + json.dumps(data)[1:], encoding="utf-8")
    duplicate = subprocess.run(args, cwd=root, capture_output=True, timeout=30)
    assert duplicate.returncode == 2 and b"Duplicate field" in duplicate.stderr, duplicate

    data.update({'catalog': None})
    path.write_text(json.dumps(data), encoding="utf-8")
    bad = subprocess.run(args, cwd=root, capture_output=True, timeout=30)
    assert bad.returncode == 2 and bad.stderr and not bad.stdout, bad
print("duplicateCatalogIsbns and input validation passed.")
