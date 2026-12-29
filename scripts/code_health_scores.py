"""Validate the numeric file scores returned by CodeScene."""

import json
from decimal import Decimal

MINIMUM = Decimal("10.0")


class GateError(Exception):
    """An incomplete analysis must block the commit."""


def parse_score(output):
    try:
        report = json.loads(output, parse_float=Decimal)
    except (ValueError, UnicodeError) as error:
        raise GateError("CodeScene returned invalid JSON.") from error
    report = single_report(report)
    if not isinstance(report, dict) or "score" not in report:
        raise GateError("CodeScene returned no explicit file score.")
    return numeric_score(report["score"])


def single_report(report):
    if not isinstance(report, list):
        return report
    if len(report) != 1:
        raise GateError("Expected exactly one file in the CodeScene review.")
    return report[0]


def numeric_score(score):
    if score is None:  # cs review --help: null means no scorable code, not 10.0.
        return None
    if isinstance(score, bool) or not isinstance(score, (int, Decimal)):
        raise GateError("CodeScene score is not numeric.")
    score = Decimal(score)
    if not score.is_finite() or not Decimal(1) <= score <= MINIMUM:
        raise GateError("CodeScene score is outside its documented 1.0-10.0 range.")
    return score
