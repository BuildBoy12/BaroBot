"""Read Steam build IDs from bounded Valve KeyValues without guessing the active branch."""

import re

from .base import require

TOKEN = re.compile(r'\s*(?://[^\n]*\n|("(?:[^"\\]|\\.)*")|([{}]))')
BUILD = re.compile(r"[1-9][0-9]{0,17}")


def _object(text, key):
    """Read the requested top-level object, ignoring SteamCMD's surrounding diagnostics."""
    prefix = re.compile(r'(?m)^[ \t]*"' + re.escape(key) + r'"\s*\{')
    match = prefix.search(text)
    require(match is not None)
    pos = match.end()

    def token():
        nonlocal pos
        while True:
            match = TOKEN.match(text, pos)
            require(match is not None)
            pos = match.end()
            if match[1] or match[2]:
                return match[1] or match[2]

    def descend(depth):
        require(depth < 32)
        pairs = []
        while True:
            name = token()
            if name == "}":
                return pairs
            require(name.startswith('"'))
            value = token()
            require(value != "}")
            pairs.append((name[1:-1], descend(depth + 1) if value == "{" else value[1:-1]))

    result = descend(0)
    # A nested depot may reuse the application's numeric key. Another root is ambiguous.
    require(prefix.search(text, pos) is None)
    return result


def _field(pairs, key, *, optional=False, exact=False):
    """Reject duplicate paths, including case variants of structural keys."""
    require(isinstance(pairs, list))
    values = [v for k, v in pairs if (k == key if exact else k.lower() == key.lower())]
    if not values and optional:
        return None
    require(len(values) == 1)
    return values[0]


def _build_id(pairs):
    value = _field(pairs, "buildid")
    require(isinstance(value, str) and BUILD.fullmatch(value))
    return int(value)


def installed_build(release, app_id, branch):
    """Check the installed application and any recorded beta keys before reading its build."""
    path = release / "steamapps" / f"appmanifest_{app_id}.acf"
    require(path.is_file() and not path.is_symlink() and path.stat().st_size <= 4 << 20)
    root = _object(path.read_text(encoding="utf-8-sig"), "AppState")
    require(_field(root, "appid") == app_id)
    for name in ("UserConfig", "MountedConfig"):
        section = _field(root, name, optional=True)
        if section is not None:
            beta = _field(section, "betakey", optional=True)
            if beta is not None:
                require((beta or "public") == branch)
    return _build_id(root)


def published_build(output, app_id, branch):
    """Select only the exact app's depots.branches entry, including dotted branch names."""
    require(len(output) <= 16 << 20)
    text = output.decode("utf-8-sig", "replace")
    text = re.sub(r"\x1b\[[0-9;]*m", "", text)
    root = _object(text, app_id)
    branches = _field(_field(root, "depots"), "branches")
    return _build_id(_field(branches, branch, exact=True))
