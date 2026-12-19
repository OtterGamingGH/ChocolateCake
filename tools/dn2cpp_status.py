"""Summarize a completed dn2cpp measure pass; do not treat absent reports as success."""
from collections import Counter
from pathlib import Path
import sys


def summarize(output):
    metrics = {}
    for line in (output / "s0-measure.tsv").read_text().splitlines():
        key, value = line.split("\t")
        if key in metrics:
            raise ValueError(f"Duplicate measurement field: {key}")
        metrics[key] = value
    expected = {
        "schemaVersion": "1",
        "runStatus": "completed",
        "discoveryStatus": "no-reported-failure",
        "bodyPassStatus": "finished",
        "symbolAuditStatus": "executed",
    }
    for key, value in expected.items():
        if metrics.get(key) != value:
            raise ValueError(f"{key} is {metrics.get(key)!r}, expected {value!r}")
    rows = [line.split("\t") for line in
            (output / "s0-gaps-detail.tsv").read_text().splitlines()]
    bodies = int(metrics["successfulBodyCount"])
    count = int(metrics["recordedGapCount"])
    if bodies <= 0 or count != len(rows) or any(len(row) != 7 for row in rows):
        raise ValueError("Incomplete or inconsistent compiler reports")
    legacy = output / "s0-gaps.tsv"
    if legacy.exists() and bool(legacy.stat().st_size) != bool(count):
        raise ValueError("Legacy gap list disagrees with the detailed report")
    print(f"dn2cpp measure: {bodies:,} successful bodies, {count} recorded gaps")
    for (phase, namespace), total in sorted(Counter((r[0], r[1]) for r in rows).items()):
        print(f"  {phase} {namespace or '<unnamed>'}: {total}")
    if count:
        print(f"Unresolved dn2cpp methods, see {output / 's0-gaps-detail.tsv'}", file=sys.stderr)
        return 3
    print("Measurement only; native linking and game execution have not been tested.")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(summarize(Path(sys.argv[1])))
    except (OSError, ValueError, KeyError) as error:
        print(f"Invalid or incomplete dn2cpp report: {error}", file=sys.stderr)
        sys.exit(4)
