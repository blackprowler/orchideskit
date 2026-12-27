"""Validate the single test project's VSTest and Cobertura reports."""

import sys
import xml.etree.ElementTree as ET

MIN_TESTS = 575
MIN_OVERALL_COVERAGE = 0.85
MIN_CORE_COVERAGE = 0.90
CORE_CLASSES = ('Orchideskit.Orchid', 'Orchideskit.OrchidStore')


def class_line_rate(matches: list[ET.Element]) -> float:
    total_lines = 0
    covered_lines = 0
    for element in matches:
        for line in element.findall('./lines/line'):
            total_lines += 1
            if int(line.get('hits', 0)) > 0:
                covered_lines += 1
    if total_lines > 0:
        return covered_lines / total_lines
    return min(float(element.get('line-rate', 0)) for element in matches)


def main() -> None:
    trx, cobertura = sys.argv[1:]
    counts = ET.parse(trx).find('.//{*}Counters').attrib
    total = int(counts['total'])
    passed = int(counts['passed'])
    if passed != total or int(counts['notExecuted']):
        sys.exit(f'Only {passed}/{total} tests passed. Skipped tests are not allowed.')
    if total < MIN_TESTS:
        sys.exit(f'Only {total} tests discovered; expected at least {MIN_TESTS} cases.')

    coverage = ET.parse(cobertura).getroot()
    package = coverage.find("./packages/package[@name='Orchideskit']")
    if package is None or not int(coverage.get('lines-valid', 0)):
        sys.exit('Missing or empty Orchideskit coverage report.')

    overall = float(coverage.get('line-rate', 0))
    if overall < MIN_OVERALL_COVERAGE:
        sys.exit(f'Overall line coverage {overall:.1%} is below required {MIN_OVERALL_COVERAGE:.0%}.')

    core_summary = []
    for class_name in CORE_CLASSES:
        matches = package.findall(f"./classes/class[@name='{class_name}']")
        if not matches:
            sys.exit(f'Missing coverage entry for core class {class_name}.')
        rate = class_line_rate(matches)
        if rate < MIN_CORE_COVERAGE:
            sys.exit(f'{class_name} line coverage {rate:.1%} is below required {MIN_CORE_COVERAGE:.0%}.')
        core_summary.append(f'{class_name.rsplit(".", 1)[-1]} {rate:.1%}')

    print(f"{passed} tests passed. Line coverage: {overall:.1%} ({', '.join(core_summary)}).")


if __name__ == '__main__':
    main()
