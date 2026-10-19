"""Fixtures exist only in temporary test folders and never in the public feed."""
import datetime as dt
import json
from pathlib import Path
import subprocess
import tempfile
import unittest

from publisher import build, parse_draft

NOW = dt.datetime(2026, 1, 1, tzinfo=dt.timezone.utc)


def draft(**values):
    # Do not use the editable live draft as test input.
    h = {"publish": "true", "title_ko": "검증 제목", "title_en": "", "title_ja": "", "title_es": "",
         "date": "", "starts": "", "ends": "", "pinned": "false", "link": ""}
    body = values.pop("body", "검증 본문")
    h.update(values)
    return "---\n" + "\n".join(k + ": " + v for k, v in h.items()) + "\n---\n## ko\n" + body + "\n## en\n\n## ja\n\n## es\n"


class DraftTests(unittest.TestCase):
    def parse(self, raw):
        return parse_draft(raw, "test-001", 1, NOW)

    def test_blank_unpublished(self):
        self.assertIsNone(self.parse(draft(publish="false", title_ko="", body="")))

    def test_korean_fallback_and_schedule(self):
        e = self.parse(draft(date="2026-01-02 09:00", starts="2026-01-03 09:00", ends="2026-01-04 09:00"))
        self.assertEqual(e["publishedUtc"], "2026-01-02T00:00:00Z")
        self.assertEqual(e["startsUtc"], "2026-01-03T00:00:00Z")
        self.assertEqual([t["language"] for t in e["translations"]], ["ko"])

    def test_bad_dates_rejected(self):
        for values in ({"date": "tomorrow"}, {"date": "2026-02-30 09:00"}, {"starts": "2025-01-01 09:00"},
                       {"ends": "2026-01-01 09:00"}):
            with self.subTest(values=values), self.assertRaises(ValueError):
                self.parse(draft(**values))

    def test_malformed_fields_and_languages_rejected(self):
        for raw in (draft().replace("pinned: false", "pinned: yes"), draft().replace("link:", "typo:"),
                    draft().replace("## en", "## zz"), draft() + "## ko\nagain", draft().replace("---\n##", "publish: true\n---\n##")):
            with self.subTest(raw=raw), self.assertRaises(ValueError):
                self.parse(raw)

    def test_missing_and_partial_translations_rejected(self):
        for values in ({"title_ko": ""}, {"body": ""}, {"title_en": "Title only"}):
            with self.subTest(values=values), self.assertRaises(ValueError):
                self.parse(draft(**values))

    def test_lengths_control_characters_and_links_rejected(self):
        for values in ({"title_ko": "x" * 121}, {"title_ko": "😀" * 61}, {"body": "x" * 8001},
                       {"body": "bad\x00text"}, {"body": "bad\u202etext"}, {"link": "https://example.com/"}):
            with self.subTest(values=values), self.assertRaises(ValueError):
                self.parse(draft(**values))

    def test_invalid_filename_rejected(self):
        for name in ("../other", "UPPER", "한글", "x" * 65):
            with self.subTest(name=name), self.assertRaises(ValueError):
                parse_draft(draft(), name, 1, NOW)

    def test_plain_text_is_not_interpreted(self):
        self.assertEqual(self.parse(draft(body="<b>text</b>\n**plain**"))["translations"][0]["body"], "<b>text</b>\n**plain**")


class HistoryTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name) / "repo"
        self.root.mkdir()
        self.git("init", "-b", "notice-publishing")
        self.git("config", "user.name", "Local test")
        self.git("config", "user.email", "test@example.invalid")
        self.git("config", "commit.gpgsign", "false")
        self.folder = self.root / "notices/content"
        self.folder.mkdir(parents=True)
        self.file = self.folder / "test-001.md"
        self.file.write_text(draft(publish="false", title_ko="", body=""), encoding="utf-8")
        self.commit()
        self.sequence = 0

    def git(self, *args):
        return subprocess.run(["git", "-C", str(self.root), *args], check=True, capture_output=True, encoding="utf-8").stdout.strip()

    def commit(self):
        self.git("add", "notices")
        self.git("commit", "-m", "Test fixture")

    def feed(self):
        self.sequence += 1
        out = Path(self.tmp.name) / ("site-" + str(self.sequence))
        build(self.root, out)
        return out, json.loads((out / "notices/feed.json").read_text(encoding="utf-8"))

    def test_empty_feed_and_exact_public_artifact(self):
        out, feed = self.feed()
        self.assertEqual(feed["entries"], [])
        self.assertEqual(feed["revision"], 1)
        self.assertEqual({p.relative_to(out).as_posix() for p in out.rglob("*") if p.is_file()}, {".nojekyll", "index.html", "notices/feed.json"})

    def test_deterministic_build_and_revision_edits(self):
        first, f = self.feed()
        second, _ = self.feed()
        self.assertEqual((first / "notices/feed.json").read_bytes(), (second / "notices/feed.json").read_bytes())
        self.file.write_text(draft(), encoding="utf-8")
        self.commit()
        _, newer = self.feed()
        self.assertEqual(newer["revision"], f["revision"] + 1)
        self.assertEqual(newer["entries"][0]["revision"], 2)
        (self.root / "notices/README.md").write_text("docs only", encoding="utf-8")
        self.commit()
        _, docs = self.feed()
        self.assertEqual(docs["revision"], 3)
        self.assertEqual(docs["entries"], newer["entries"])

    def test_dirty_drafts_and_reused_output_rejected(self):
        out, _ = self.feed()
        with self.assertRaises(ValueError):
            build(self.root, out)
        self.file.write_text(draft(), encoding="utf-8")
        with self.assertRaises(ValueError):
            self.feed()

    def test_unpublish_retains_history(self):
        self.file.write_text(draft(), encoding="utf-8")
        self.commit()
        self.file.write_text(draft(publish="false"), encoding="utf-8")
        self.commit()
        _, feed = self.feed()
        self.assertEqual(feed["revision"], 3)
        self.assertEqual(feed["entries"], [])

    def test_non_draft_file_rejected(self):
        (self.folder / "private.txt").write_text("must not publish", encoding="utf-8")
        self.commit()
        with self.assertRaises(ValueError):
            self.feed()


if __name__ == "__main__":
    unittest.main()
