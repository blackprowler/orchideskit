"""Validate the single test project's VSTest and Cobertura reports."""

import sys
import xml.etree.ElementTree as ET

trx, cobertura = sys.argv[1:]
counts = ET.parse(trx).find('.//{*}Counters').attrib
total = int(counts['total'])
passed = int(counts['passed'])
if passed != total or int(counts['notExecuted']):
    sys.exit(f'Only {passed}/{total} tests passed. Skipped tests are not allowed.')
if total < 6:
    sys.exit(f'Only {total} tests discovered; expected at least the original 6 cases.')

coverage = ET.parse(cobertura).getroot()
if coverage.find("./packages/package[@name='Orchideskit']") is None or not int(coverage.get('lines-valid', 0)):
    sys.exit('Missing or empty Orchideskit coverage report.')
print(f"{passed} tests passed. Line coverage: {float(coverage.get('line-rate')):.1%}.")
