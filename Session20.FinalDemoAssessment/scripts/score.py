#!/usr/bin/env python3
"""
Session 20 | slide 19 | The suggested assessment scoring as a calculator.

    python3 scripts/score.py assessment/scoring-template.json

The input is one JSON file: for each criterion a mark from 0 to 100 (how well the criterion was met; the rubric in
assessment/rubric.md says what 100, 70 and 40 look like). The script applies the weights of the slide and prints the points per
criterion and the total out of 100. The weights and the bands are SUGGESTIONS (slide 19): edit WEIGHTS and BANDS below to match
your course.
"""
import json, sys

WEIGHTS = {  # criterion -> weight (percent of the total). The slide: 20 + 20 + 15 + 15 + 10 + 10 + 10 = 100
    "architecture_code_quality": 20,
    "api_database_implementation": 20,
    "security": 15,
    "testing": 15,
    "frontend_integration": 10,
    "demo_explanation": 10,
    "problem_solving_qa": 10,
}
LABELS = {
    "architecture_code_quality": "Architecture & code quality",
    "api_database_implementation": "API & database implementation",
    "security": "Security",
    "testing": "Testing",
    "frontend_integration": "Frontend integration",
    "demo_explanation": "Demo & explanation",
    "problem_solving_qa": "Problem-solving / Q&A",
}
BANDS = [(85, "Distinction"), (70, "Merit"), (50, "Pass"), (0, "Not yet: revise and resubmit")]  # suggested, edit freely

assert sum(WEIGHTS.values()) == 100, "the weights must add up to 100"


def main(path):
    marks = json.load(open(path, encoding="utf-8"))
    problems = []
    for key in WEIGHTS:
        if key not in marks:
            problems.append(f"missing criterion: {key}")
        elif not isinstance(marks[key], (int, float)) or not 0 <= marks[key] <= 100:
            problems.append(f"{key} must be a number from 0 to 100 (got {marks[key]!r})")
    problems += [f"unknown criterion: {k}" for k in marks if k not in WEIGHTS and not k.startswith("_")]
    if problems:
        print("Cannot score:\n  " + "\n  ".join(problems))
        return 2

    if marks.get("_student"):
        print(f"Student: {marks['_student']}")
    total = 0.0
    print(f"{'Criterion':<34}{'Mark':>6}{'Weight':>8}{'Points':>8}")
    for key, weight in WEIGHTS.items():
        points = marks[key] * weight / 100
        total += points
        print(f"{LABELS[key]:<34}{marks[key]:>6g}{weight:>7}%{points:>8.1f}")
    print(f"{'Total':<34}{'':>6}{100:>7}%{total:>8.1f}")
    print("Band (suggested): " + next(name for floor, name in BANDS if total >= floor))
    return 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print(__doc__)
        sys.exit(2)
    sys.exit(main(sys.argv[1]))
