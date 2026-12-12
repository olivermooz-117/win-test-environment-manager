import sys
from pathlib import Path

sys.path.insert(
    0,
    str(Path(__file__).resolve().parents[2] / "scripts" / "python"),
)

import pytest

from manifest_validator import validate_environment_manifest


@pytest.fixture
def valid_manifest():
    return {
        "SchemaVersion": 1,
        "CapturedAtUtc": "2026-12-12T10:00:00Z",
        "MachineName": "TEST-MACHINE",
        "OperatingSystem": "Ubuntu",
        "Architecture": "X64",
        "PowerShellVersion": "7.6.6",
        "Dependencies": [
            {
                "Name": "Git",
                "Executable": "/usr/bin/git",
                "Status": "Available",
                "Version": "git version 2.55.0",
                "Required": True,
                "Details": "Detected successfully.",
            }
        ],
    }


def test_valid_manifest_has_no_errors(valid_manifest):
    assert validate_environment_manifest(valid_manifest) == []


def test_unsupported_schema_is_rejected(valid_manifest):
    valid_manifest["SchemaVersion"] = 99

    errors = validate_environment_manifest(valid_manifest)

    assert any("Unsupported manifest schema" in e for e in errors)


def test_missing_machine_name_is_rejected(valid_manifest):
    valid_manifest["MachineName"] = ""

    errors = validate_environment_manifest(valid_manifest)

    assert any("MachineName" in e for e in errors)


def test_duplicate_dependencies_are_rejected(valid_manifest):
    valid_manifest["Dependencies"].append(
        valid_manifest["Dependencies"][0].copy()
    )

    errors = validate_environment_manifest(valid_manifest)

    assert any("duplicated" in e for e in errors)


def test_invalid_dependency_status_is_rejected(valid_manifest):
    valid_manifest["Dependencies"][0]["Status"] = "Unknown"

    errors = validate_environment_manifest(valid_manifest)

    assert any("Status is invalid" in e for e in errors)


def test_available_dependency_requires_executable(valid_manifest):
    valid_manifest["Dependencies"][0]["Executable"] = ""

    errors = validate_environment_manifest(valid_manifest)

    assert any("no executable" in e for e in errors)


def test_missing_required_dependency_is_structurally_valid(valid_manifest):
    dependency = valid_manifest["Dependencies"][0]

    dependency["Status"] = "Missing"
    dependency["Executable"] = ""
    dependency["Version"] = ""
    dependency["Details"] = "Not installed."

    errors = validate_environment_manifest(valid_manifest)

    assert errors == []


def test_non_object_manifest_is_rejected():
    errors = validate_environment_manifest(["invalid"])

    assert errors == ["Manifest must be a JSON object."]
