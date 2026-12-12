from __future__ import annotations

import json
from pathlib import Path
from typing import Any


VALID_STATUSES = {
    "Available",
    "Missing",
    "Failed",
    "TimedOut",
}


def validate_environment_manifest(
    manifest: Any,
) -> list[str]:
    """Validate the structure of an environment inspection manifest."""

    if not isinstance(manifest, dict):
        return ["Manifest must be a JSON object."]

    errors: list[str] = []

    if type(manifest.get("SchemaVersion")) is not int:
        errors.append("SchemaVersion must be an integer.")
    elif manifest["SchemaVersion"] != 1:
        errors.append("Unsupported manifest schema version.")

    for field in (
        "CapturedAtUtc",
        "MachineName",
        "OperatingSystem",
        "Architecture",
        "PowerShellVersion",
    ):
        if not isinstance(manifest.get(field), str) or not manifest[field].strip():
            errors.append(f"{field} must be a non-empty string.")

    dependencies = manifest.get("Dependencies")

    if not isinstance(dependencies, list):
        errors.append("Dependencies must be an array.")
        return errors

    names: set[str] = set()

    for index, dependency in enumerate(dependencies):
        prefix = f"Dependencies[{index}]"

        if not isinstance(dependency, dict):
            errors.append(f"{prefix} must be an object.")
            continue

        name = dependency.get("Name")

        if not isinstance(name, str) or not name.strip():
            errors.append(f"{prefix}.Name must be a non-empty string.")
        elif name.casefold() in names:
            errors.append(f"{prefix}.Name is duplicated: {name}.")
        else:
            names.add(name.casefold())

        status = dependency.get("Status")

        if status not in VALID_STATUSES:
            errors.append(f"{prefix}.Status is invalid.")

        if not isinstance(dependency.get("Required"), bool):
            errors.append(f"{prefix}.Required must be a boolean.")

        for field in ("Executable", "Version", "Details"):
            if not isinstance(dependency.get(field), str):
                errors.append(f"{prefix}.{field} must be a string.")

        if status == "Available":
            if not dependency.get("Executable"):
                errors.append(
                    f"{prefix} has no executable despite being available."
                )

            if not dependency.get("Version"):
                errors.append(
                    f"{prefix} has no version despite being available."
                )

    return errors


def validate_manifest_file(path: str | Path) -> list[str]:
    """Load and validate a JSON manifest file."""

    try:
        manifest = json.loads(Path(path).read_text(encoding="utf-8"))
    except FileNotFoundError:
        return ["Manifest file does not exist."]
    except json.JSONDecodeError as exc:
        return [f"Invalid JSON: {exc}"]
    except OSError as exc:
        return [f"Unable to read manifest: {exc}"]

    return validate_environment_manifest(manifest)


def main() -> int:
    import argparse

    parser = argparse.ArgumentParser(
        description="Validate a test environment JSON manifest."
    )

    parser.add_argument("manifest", type=Path)

    args = parser.parse_args()

    errors = validate_manifest_file(args.manifest)

    if errors:
        for error in errors:
            print(f"ERROR: {error}")

        return 1

    print("Environment manifest validation passed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
