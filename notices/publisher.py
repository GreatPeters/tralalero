"""Build the public notice feed from committed, validated plain-text drafts."""
from __future__ import annotations

import argparse
import datetime as dt
import json
from pathlib import Path
import re
import subprocess
import unicodedata

UTC = dt.timezone.utc
KST = dt.timezone(dt.timedelta(hours=9))
LANGUAGES = ("ko", "en", "ja", "es")
FIELDS = {"publish", "date", "starts", "ends", "pinned", "link"} | {"title_" + x for x in LANGUAGES}
SCOPES = ["notices", ".github/workflows/notices.yml"]


def git(root: Path, *args: str) -> str:
    p = subprocess.run(["git", "-C", str(root), *args], check=True, capture_output=True, encoding="utf-8")
    return p.stdout.strip()


def utc(value: dt.datetime) -> str:
    return value.astimezone(UTC).strftime("%Y-%m-%dT%H:%M:%SZ")


def date(value: str, fallback: dt.datetime | None = None) -> dt.datetime | None:
    if not value:
        return fallback
    if not re.fullmatch(r"\d{4}-\d{2}-\d{2} \d{2}:\d{2}", value):
        raise ValueError("Dates use Korea time: YYYY-MM-DD HH:mm")
    return dt.datetime.strptime(value, "%Y-%m-%d %H:%M").replace(tzinfo=KST).astimezone(UTC)


def text(value: str, limit: int, multiline: bool) -> None:
    if len(value.encode("utf-16-le")) // 2 > limit:
        raise ValueError(f"Text exceeds {limit} UTF-16 characters")
    if any((unicodedata.category(c) == "Cc" and not (multiline and c in "\n\r\t")) or c in "\u202d\u202e" for c in value):
        raise ValueError("Text contains unsupported control characters")


def parse_draft(raw: str, identifier: str, revision: int, changed: dt.datetime) -> dict | None:
    if not re.fullmatch(r"[a-z0-9][a-z0-9_-]{0,63}", identifier):
        raise ValueError("Filename must be 1–64 lowercase letters, numbers, hyphens or underscores")
    if len(raw.encode("utf-8")) > 131072:
        raise ValueError("Draft exceeds 128 KiB")
    lines = raw.splitlines()
    if not lines or lines[0] != "---" or "---" not in lines[1:]:
        raise ValueError("Draft requires --- header delimiters")
    end = lines.index("---", 1)
    header = {}
    for line in lines[1:end]:
        key, colon, value = line.partition(":")
        if not colon or key not in FIELDS or key in header:
            raise ValueError("Unknown or duplicate header field: " + key)
        header[key] = value.strip()
    if set(header) != FIELDS:
        raise ValueError("Missing fields: " + ", ".join(sorted(FIELDS - set(header))))
    for key in ("publish", "pinned"):
        if header[key] not in ("true", "false"):
            raise ValueError(key + " must be true or false")
    if header["link"]:
        raise ValueError("Links are not enabled; leave link blank")
    bodies, current = {}, None
    for line in lines[end + 1:]:
        if line.startswith("## "):
            language = line[3:]
            if language not in LANGUAGES or language in bodies:
                raise ValueError("Unknown or duplicate language section: " + language)
            bodies[language], current = [], language
        elif current:
            bodies[current].append(line)
        elif line.strip():
            raise ValueError("Body must start under ## ko, ## en, ## ja or ## es")
    published = date(header["date"], changed)
    starts = date(header["starts"], published)
    ends = date(header["ends"])
    if starts < published or (ends and ends <= starts):
        raise ValueError("Require date <= starts < ends (blank ends means no expiry)")
    translations = []
    for language in sorted(LANGUAGES):
        title = header["title_" + language]
        body = "\n".join(bodies.get(language, [])).strip()
        text(title, 120, False)
        text(body, 8000, True)
        if header["publish"] == "true" and bool(title) != bool(body):
            raise ValueError(language + " requires both a title and body")
        if title and body:
            translations.append({"language": language, "title": title, "body": body})
    if header["publish"] == "false":
        return None
    if not any(t["language"] == "ko" for t in translations):
        raise ValueError("Published notices require a Korean title and body")
    return {"id": identifier, "revision": revision, "publishedUtc": utc(published),
            "startsUtc": utc(starts), "endsUtc": utc(ends) if ends else "",
            "pinned": header["pinned"] == "true", "linkUrl": "", "translations": translations}


def build(root: Path, output: Path) -> dict:
    root, output = root.resolve(), output.resolve()
    # The publication branch has its own small history. Never derive revisions from a shallow clone.
    shallow = Path(git(root, "rev-parse", "--git-path", "shallow"))
    if not shallow.is_absolute():
        shallow = root / shallow
    if shallow.exists() and set(shallow.read_text().splitlines()) & set(git(root, "rev-list", "HEAD").splitlines()):
        raise ValueError("Full publication branch history is required")
    if git(root, "status", "--porcelain", "--untracked-files=all", "--", *SCOPES):
        raise ValueError("Commit notice changes before building")
    revision = int(git(root, "rev-list", "--count", "HEAD", "--", *SCOPES))
    if not 1 <= revision <= 2147483647:
        raise ValueError("Invalid feed revision")
    generated = dt.datetime.fromisoformat(git(root, "log", "-1", "--format=%cI", "--", *SCOPES))
    if generated > dt.datetime.now(UTC) + dt.timedelta(minutes=5):
        raise ValueError("Commit time is in the future")
    folder = root / "notices/content"
    files = sorted(folder.iterdir())
    if len(files) > 100:
        raise ValueError("At most 100 draft files are allowed")
    entries = []
    for path in files:
        if path.is_symlink() or not path.is_file() or path.suffix != ".md":
            raise ValueError("Only regular .md draft files are allowed")
        relative = path.relative_to(root).as_posix()
        count = int(git(root, "rev-list", "--count", "HEAD", "--", relative))
        changed = dt.datetime.fromisoformat(git(root, "log", "-1", "--format=%cI", "--", relative))
        try:
            entry = parse_draft(path.read_text(encoding="utf-8"), path.stem, count, changed)
        except (ValueError, UnicodeError) as exc:
            raise ValueError(f"{relative}: {exc}") from exc
        if entry:
            entries.append(entry)
    if len(entries) > 50:
        raise ValueError("At most 50 published notices are allowed")
    feed = {"version": 1, "revision": revision, "generatedUtc": utc(generated), "entries": entries}
    payload = (json.dumps(feed, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    if len(payload) > 524288:
        raise ValueError("Feed exceeds the game's 512 KiB limit")
    if output.exists() and any(output.iterdir()):
        raise ValueError("Output directory must be empty to prevent accidental publication")
    (output / "notices").mkdir(parents=True, exist_ok=True)
    (output / "notices/feed.json").write_bytes(payload)
    (output / ".nojekyll").touch()
    (output / "index.html").write_text('<!doctype html><html lang="en"><meta charset="utf-8"><title>Tralalero Shooter notices</title><p><a href="notices/feed.json">Notice feed</a></p></html>\n', encoding="utf-8")
    return {"revision": revision, "entries": len(entries), "bytes": len(payload), "generatedUtc": feed["generatedUtc"]}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    try:
        print(json.dumps(build(args.root, args.output), ensure_ascii=False))
    except (ValueError, UnicodeError, subprocess.CalledProcessError) as exc:
        parser.exit(1, f"Notice validation failed: {exc}\n")
