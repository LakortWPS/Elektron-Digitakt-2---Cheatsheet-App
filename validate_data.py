#!/usr/bin/env python3
"""Validate the bundled database against its JSON Schema and companion cross-field invariants."""
import json
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE if (HERE / "Data").is_dir() else HERE.parent
DB_PATH = ROOT / "Data/digitakt_ii_companion_database.json"
SCHEMA_PATH = ROOT / "Data/digitakt_ii_companion_schema.json"
SUPPORTED_KEYWORDS = {
    "$schema", "$id", "title", "type", "required", "properties",
    "additionalProperties", "const", "enum", "minLength", "minItems",
    "minimum", "pattern", "items",
}


def check(instance, schema, location="$", errors=None):
    """Apply the Draft 2020-12 assertion keywords used in the shipped schema."""
    if errors is None:
        errors = []
    unknown = set(schema) - SUPPORTED_KEYWORDS
    if unknown:
        errors.append(f"{location}: validator does not support schema keywords {sorted(unknown)}")
        return errors

    expected = schema.get("type")
    if expected:
        valid = {
            "object": lambda x: isinstance(x, dict),
            "array": lambda x: isinstance(x, list),
            "string": lambda x: isinstance(x, str),
            "integer": lambda x: isinstance(x, int) and not isinstance(x, bool),
        }.get(expected)
        if valid is None:
            errors.append(f"{location}: unsupported schema type {expected!r}")
            return errors
        if not valid(instance):
            errors.append(f"{location}: expected {expected}")
            return errors

    if "const" in schema and instance != schema["const"]:
        errors.append(f"{location}: expected constant {schema['const']!r}")
    if "enum" in schema and instance not in schema["enum"]:
        errors.append(f"{location}: value {instance!r} is not in {schema['enum']!r}")
    if isinstance(instance, str):
        if len(instance) < schema.get("minLength", 0):
            errors.append(f"{location}: string shorter than minLength {schema['minLength']}")
        if "pattern" in schema and re.search(schema["pattern"], instance) is None:
            errors.append(f"{location}: string does not match pattern {schema['pattern']!r}")
    if isinstance(instance, (int, float)) and not isinstance(instance, bool):
        if instance < schema.get("minimum", float("-inf")):
            errors.append(f"{location}: value is below minimum {schema['minimum']}")
    if isinstance(instance, list):
        if len(instance) < schema.get("minItems", 0):
            errors.append(f"{location}: array has fewer than minItems {schema['minItems']}")
        if "items" in schema:
            for index, value in enumerate(instance):
                check(value, schema["items"], f"{location}[{index}]", errors)
    if isinstance(instance, dict):
        for key in schema.get("required", []):
            if key not in instance:
                errors.append(f"{location}: missing required property {key!r}")
        properties = schema.get("properties", {})
        for key, value in instance.items():
            if key in properties:
                check(value, properties[key], f"{location}.{key}", errors)
            elif schema.get("additionalProperties") is False:
                errors.append(f"{location}: unexpected property {key!r}")
    return errors


def main():
    try:
        db = json.loads(DB_PATH.read_text(encoding="utf-8"))
        schema = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as exc:
        print(f"ERROR: cannot read database/schema: {exc}", file=sys.stderr)
        return 1

    if schema.get("$schema") != "https://json-schema.org/draft/2020-12/schema":
        print("ERROR: unsupported or missing JSON Schema dialect marker", file=sys.stderr)
        return 1
    errors = check(db, schema)
    if not errors:
        definitions = db["status_definitions"]
        items = db["items"]
        ids = [item["id"] for item in items]
        if len(set(ids)) != len(ids):
            errors.append("$: item IDs are not unique")
        if db["coverage"]["cheatsheet_items_extracted"] != len(items):
            errors.append("$.coverage.cheatsheet_items_extracted does not equal item count")
        if set(db["coverage"]["by_status"]) != set(definitions):
            errors.append("$.coverage.by_status keys do not match status_definitions")
        actual = {status: sum(item["manual_cross_reference"]["status"] == status for item in items)
                  for status in definitions}
        if actual != db["coverage"]["by_status"]:
            errors.append(f"$.coverage.by_status does not match item statuses: actual {actual}")
        item_ids = set(ids)
        goals = db["task_goals"]
        goal_ids = [goal["id"] for goal in goals]
        if len(set(goal_ids)) != len(goal_ids):
            errors.append("$.task_goals: goal IDs are not unique")
        goal_by_id = {goal["id"]: goal for goal in goals}
        for goal in goals:
            linked_items = goal["item_ids"]
            if len(set(linked_items)) != len(linked_items):
                errors.append(f"$.task_goals.{goal['id']}: item_ids contains duplicates")
            for item_id in linked_items:
                if item_id not in item_ids:
                    errors.append(f"$.task_goals.{goal['id']} links to unknown item ID {item_id!r}")
                else:
                    item = next(item for item in items if item["id"] == item_id)
                    if goal["id"] not in item["task_goals"]:
                        errors.append(f"$.task_goals.{goal['id']} → {item_id} is not reciprocal")
        for item in items:
            linked_goals = item["task_goals"]
            if len(set(linked_goals)) != len(linked_goals):
                errors.append(f"$.items.{item['id']}: task_goals contains duplicates")
            for goal_id in linked_goals:
                if goal_id not in goal_by_id:
                    errors.append(f"$.items.{item['id']} links to unknown task goal {goal_id!r}")
                elif item["id"] not in goal_by_id[goal_id]["item_ids"]:
                    errors.append(f"$.items.{item['id']} → {goal_id} is not reciprocal")
            if not item["steps"] or not item["expected_outcome"] or not item["why_it_works"]:
                errors.append(f"$.items.{item['id']} is missing workflow explanation content")
        glossary = db["glossary"]
        glossary_ids = [entry["id"] for entry in glossary]
        if len(set(glossary_ids)) != len(glossary_ids):
            errors.append("$.glossary: glossary IDs are not unique")
        for entry in glossary:
            linked_items = entry["related_item_ids"]
            if len(set(linked_items)) != len(linked_items):
                errors.append(f"$.glossary.{entry['id']}: related_item_ids contains duplicates")
            for item_id in linked_items:
                if item_id not in item_ids:
                    errors.append(f"$.glossary.{entry['id']} links to unknown item ID {item_id!r}")

    if errors:
        print("ERROR: database failed validation:", file=sys.stderr)
        for error in errors:
            print(f" - {error}", file=sys.stderr)
        return 1
    counts = db["coverage"]["by_status"]
    print(f"OK: Draft 2020-12 schema assertions, cross-field counts and cross-links; "
          f"{len(db['items'])} unique items; {len(db['task_goals'])} goals; "
          f"{len(db['glossary'])} glossary terms; statuses {counts}.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
