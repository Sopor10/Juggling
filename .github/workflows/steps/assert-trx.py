#!/usr/bin/env python3
"""Fail when a test invocation did not execute passing tests."""

import glob
import sys
import xml.etree.ElementTree as ET

result_files = glob.glob(f"{sys.argv[1]}/**/*.trx", recursive=True)
if not result_files:
    raise SystemExit("dotnet vstest produced no TRX results")

total = passed = failed = 0
for result_file in result_files:
    root = ET.parse(result_file).getroot()
    counters = next((node for node in root.iter() if node.tag.endswith("Counters")), None)
    if counters is None:
        raise SystemExit(f"TRX result has no counters: {result_file}")
    total += int(counters.attrib.get("total", "0"))
    passed += int(counters.attrib.get("passed", "0"))
    failed += int(counters.attrib.get("failed", "0"))

print(f"Test results: total={total} passed={passed} failed={failed}")
if total == 0:
    raise SystemExit("dotnet vstest completed without running any tests")
if failed:
    raise SystemExit(f"dotnet vstest reported {failed} failed tests")
