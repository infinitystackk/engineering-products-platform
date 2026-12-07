"""Run deterministic inference for digest-pinned JSON linear models."""
import argparse
import hashlib
import json
import math
from pathlib import Path
import sys
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from operate import MAX, model, read_json, require  # noqa: E402


def pinned(path, expected):
    path = Path(path)
    require(path.stat().st_size <= MAX, "Input exceeds size limit")
    payload = path.read_bytes()
    require(len(payload) <= MAX and hashlib.sha256(payload).hexdigest() == expected, "Input digest mismatch")
    return json.loads(payload)


def predict(spec, features, labels):
    require(spec["labels"] == labels, "Models must share the reviewed class order")
    require(len(labels) == len(spec["weights"]) == len(spec["bias"]), "Invalid model dimensions")
    scores = []
    for weights, bias in zip(spec["weights"], spec["bias"], strict=True):
        require(len(weights) == len(features), "Model input dimension mismatch")
        require(all(type(value) in (int, float) and math.isfinite(value)
                    for value in [*weights, *features, bias]), "Invalid numeric input")
        scores.append(math.fsum(value * weight for value, weight in zip(features, weights, strict=True)) + bias)
    require(all(math.isfinite(score) for score in scores), "Inference overflow")
    return labels[max(range(len(scores)), key=scores.__getitem__)]


def evaluate(config):
    artifacts = config["modelArtifacts"]
    require(set(artifacts) == {"baseline", "candidate"}, "Both artifacts are required")
    rows = pinned(config["datasetPath"], config["datasetSha256"])
    require(isinstance(rows, list) and 1 <= len(rows) <= 10000, "Dataset must contain 1–10000 examples")
    models = {role: pinned(spec["path"], spec["sha256"]) for role, spec in artifacts.items()}
    predictions = [{"actual": row["label"], "cohort": row["cohort"],
                    **{role: predict(spec, row["features"], config["labels"]) for role, spec in models.items()}}
                   for row in rows]
    with TemporaryDirectory(prefix="model-assessment-") as temporary:
        output = Path(temporary) / "predictions.json"
        output.write_text(json.dumps(predictions, sort_keys=True, separators=(",", ":")))
        result = model(config | {"predictions": str(output)})
    return result | {"inferenceEngine": "linear-json-v1", "tieBreak": "first-declared-label"} | {"datasetSha256": config["datasetSha256"],
                     "decision": "eligible-for-review" if result["passed"] else "hold"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("config", type=Path)
    args = parser.parse_args()
    try:
        result = evaluate(read_json(args.config))
    except (KeyError, TypeError, ValueError, OverflowError, OSError):
        result = {"passed": False, "decision": "hold", "failure": "Invalid model, dataset or policy"}
    print(json.dumps(result, sort_keys=True))
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
