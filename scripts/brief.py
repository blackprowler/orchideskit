"""Print the live handoff or selected story IDs, decision IDs and shared checks."""

from pathlib import Path
import re
import sys


ROADMAP = Path('docs/milestones/README.md')
STORIES = 'Stories and acceptance checks'


def only(matches, label):
    if len(matches) != 1:
        raise ValueError(f'Expected one {label}, found {len(matches)}.')
    return matches[0]


def blocks(text, *, nested=True):
    boundary = r'(?m)(?=^#{1,6}[ \t]+)' if nested else r'(?m)(?=^#{1,2}[ \t]+)'
    return re.split(boundary, text)


def section(text, title, *, intro=False):
    matches = [part for part in blocks(text, nested=intro)
               if part.partition('\n')[0].rstrip() == f'## {title}']
    part = only(matches, f'## {title}')
    if not part.partition('\n')[2].strip():
        raise ValueError(f'Empty ## {title}.')
    return part.rstrip()


def active_plan():
    active = section(ROADMAP.read_text(encoding='utf-8-sig'), 'Active milestone', intro=True)
    links = re.findall(r'\[[^\]\n]+\]\(([^)\n]+)#handoff\)', active)
    name = only(links, 'Active milestone link to a plan.md#handoff')
    if not re.fullmatch(r'[\w. -]+\.md', name):
        raise ValueError(f'Expected a local Active milestone filename, got {name!r}.')
    return ROADMAP.parent / name


def select(plan, key):
    if key == 'checks':
        return section(plan, STORIES, intro=True)

    heading = re.compile(r'^#{3,6}[ \t]+' + re.escape(key) + r'(?:\s|$)')
    stories = section(plan, STORIES)
    if re.fullmatch(r'D\d+', key):
        log = section(plan, 'Decision log')
        rows = [line for line in log.splitlines()
                if line.startswith('|') and line.split('|')[1].strip() == key]
        row = only(rows, f'{key} decision row')
        details = [part.rstrip() for part in blocks(stories + '\n' + log) if heading.match(part)]
        if details or f'](#{key.lower()}-' in row:
            return row + '\n\n' + only(details, f'{key} detail heading')
        return row

    if not re.fullmatch(r'M\d+(?:\.\d+)*-[A-Za-z]*\d+[a-z]*', key):
        raise ValueError(f'Expected a story ID, decision ID or checks, got {key!r}.')
    # The optional Phase column precedes Story, State and Needs.
    rows = []
    for line in section(plan, 'Backlog').splitlines():
        cells = line.rstrip().strip('|').split('|')
        if line.startswith('|') and len(cells) >= 3 and cells[-3].strip().startswith(f'[{key} '):
            rows.append(line)
    row = only(rows, f'{key} backlog row')
    story = only([part for part in blocks(stories) if heading.match(part)], f'{key} story')
    return row + '\n\n' + story.rstrip()


def brief(args):
    path = active_plan()
    plan = path.read_text(encoding='utf-8-sig')
    if not args:
        return path.as_posix() + '\n\n' + section(plan, 'Handoff', intro=True)
    return '\n\n'.join(select(plan, key) for key in args)


if __name__ == '__main__':
    # Redirected streams on Windows may default to a legacy code page.
    sys.stdout.reconfigure(encoding='utf-8')
    sys.stderr.reconfigure(encoding='utf-8')
    try:
        print(brief(sys.argv[1:]))
    except (OSError, ValueError) as error:
        sys.exit(f'brief: {error}')
