#!/usr/bin/env python3
"""
Incremental updater for data/locations_mapnames.csv from AQW Wiki.

Fetches https://aqwwiki.wikidot.com/locations (1 request), diffs the listed
location pages against data/locations_mapnames.csv, and only fetches the
individual wiki pages for locations not yet present in the CSV.

Uses only the Python standard library so it runs cleanly in GitHub Actions
and local environments without extra dependencies.
"""

from __future__ import annotations

import argparse
import concurrent.futures
import html as html_mod
import pathlib
import re
import sys
import time
import urllib.error
import urllib.request
from typing import Iterable

WIKI_BASE = "https://aqwwiki.wikidot.com"
LOCATIONS_INDEX_URL = f"{WIKI_BASE}/locations"
USER_AGENT = "GrimCodex-Ruffle-LocationUpdater/1.0 (+https://github.com/zsxbb/grimcodex-ruffle)"

LIST_ITEM_RE = re.compile(
    r'<div\s+class="list-pages-item"[^>]*>.*?<a\s+href="/([^"#?]+)"[^>]*>(.*?)</a>',
    re.IGNORECASE | re.DOTALL,
)
MAP_NAME_RE = re.compile(
    r"<strong>\s*Map\s+Names?\s*:?\s*</strong>\s*:?\s*(.*?)(?:<br\s*/?>|</p>|</div>|</li>|\n)",
    re.IGNORECASE | re.DOTALL,
)
HTML_TAG_RE = re.compile(r"<[^>]+>")
VALID_MAP_TOKEN_RE = re.compile(r"^[a-z0-9][a-z0-9_-]{1,39}$")

INVALID_MAP_VALUES = {
    "n/a",
    "na",
    "none",
    "unknown",
    "tba",
    "tbd",
    "varies",
    "various",
    "special",
    "removed",
    "rare",
    "seasonal",
    "member",
    "legend",
    "note",
    "normal",
    "public",
    "private",
    "and",
    "or",
}


def fetch_html(url: str, timeout: float = 20.0, retries: int = 3) -> str:
    last_err: Exception | None = None
    for attempt in range(1, retries + 1):
        req = urllib.request.Request(
            url,
            headers={
                "User-Agent": USER_AGENT,
                "Accept": "text/html,application/xhtml+xml",
            },
        )
        try:
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                charset = resp.headers.get_content_charset() or "utf-8"
                return resp.read().decode(charset, errors="replace")
        except (urllib.error.URLError, TimeoutError, OSError) as exc:
            last_err = exc
            if attempt < retries:
                time.sleep(1.5 * attempt)
    raise RuntimeError(f"Failed to fetch {url}: {last_err}")


def title_to_slug(title: str) -> str:
    text = HTML_TAG_RE.sub("", title)
    text = html_mod.unescape(text)
    text = re.sub(r"\s*\(location\)\s*", " ", text, flags=re.IGNORECASE)
    text = text.replace("'", "").replace("\u2019", "").replace("\u2018", "")
    text = re.sub(r"[^a-zA-Z0-9]+", " ", text).strip().lower()
    return text


def href_to_slug(href: str) -> str:
    slug = re.sub(r"-location(?=-|$)", "", href, flags=re.IGNORECASE)
    slug = re.sub(r"-s(?=-|$)", "s", slug, flags=re.IGNORECASE)
    slug = re.sub(r"[^a-zA-Z0-9]+", " ", slug).strip().lower()
    return slug


def parse_index_locations(index_html: str) -> list[tuple[str, str]]:
    seen_hrefs: set[str] = set()
    locations: list[tuple[str, str]] = []
    for raw_href, raw_title in LIST_ITEM_RE.findall(index_html):
        href = raw_href.strip().lstrip("/")
        if not href or href in seen_hrefs:
            continue
        seen_hrefs.add(href)
        title = HTML_TAG_RE.sub("", raw_title).strip()
        locations.append((href, title))
    return locations


def extract_map_names(page_html: str) -> list[str]:
    found: list[str] = []
    seen: set[str] = set()

    for raw_value in MAP_NAME_RE.findall(page_html):
        text = HTML_TAG_RE.sub(" ", raw_value)
        text = html_mod.unescape(text)
        # Drop parenthetical notes like "(Normal)" or "(Member-Only)"
        text = re.sub(r"\([^)]*\)", " ", text)
        # Strip `/join ` prefixes before splitting on `/`
        text = re.sub(r"/join\s+", "", text, flags=re.IGNORECASE)
        # Split multiple map names separated by commas, slashes, pipes, semicolons, or "and"/"or"
        segments = re.split(r"[,/|;]|\b(?:and|or)\b", text, flags=re.IGNORECASE)
        for seg in segments:
            seg = seg.strip()
            if not seg:
                continue
            # Take the first word of the segment to avoid picking up trailing notes
            first = seg.split()[0].strip(".:;!?\"'`").lstrip("/").lower()
            if not first or first in INVALID_MAP_VALUES:
                continue
            if not VALID_MAP_TOKEN_RE.match(first):
                continue
            if first not in seen:
                seen.add(first)
                found.append(first)
    return found


def load_existing_csv(csv_path: pathlib.Path) -> tuple[str, list[tuple[str, str]]]:
    header = "map_names, slug"
    rows: list[tuple[str, str]] = []
    if not csv_path.exists():
        return header, rows

    lines = csv_path.read_text(encoding="utf-8-sig").splitlines()
    for idx, raw_line in enumerate(lines):
        line = raw_line.strip()
        if not line:
            continue
        if idx == 0 and line.lower().startswith("map_names"):
            header = line
            continue
        if "," not in line:
            continue
        col1, col2 = line.split(",", 1)
        map_col = col1.strip()
        slug = col2.strip()
        if not map_col:
            continue
        if map_col.lower().startswith("/join "):
            map_name = map_col[6:].strip().lower()
        else:
            map_name = map_col.lstrip("/").strip().lower()
        if map_name:
            rows.append((map_name, slug))
    return header, rows


def insert_sorted_rows(
    existing: list[tuple[str, str]],
    additions: Iterable[tuple[str, str]],
) -> list[tuple[str, str]]:
    """Insert new (map_name, slug) rows in alphabetical slug position without reordering existing rows."""
    result = list(existing)
    for map_name, slug in sorted(additions, key=lambda r: (r[1].lower(), r[0].lower())):
        key = slug.lower()
        insert_at = len(result)
        for idx, (_, existing_slug) in enumerate(result):
            if existing_slug.lower() > key:
                insert_at = idx
                break
        result.insert(insert_at, (map_name, slug))
    return result


def write_csv(csv_path: pathlib.Path, header: str, rows: list[tuple[str, str]]) -> None:
    lines = [header] + [f"/join {map_name}, {slug}" for map_name, slug in rows]
    csv_path.parent.mkdir(parents=True, exist_ok=True)
    csv_path.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")


def scrape_location_page(href: str, title: str, delay: float) -> tuple[str, str, list[str], str | None]:
    if delay > 0:
        time.sleep(delay)
    url = f"{WIKI_BASE}/{href}"
    try:
        page_html = fetch_html(url)
        maps = extract_map_names(page_html)
        return href, title, maps, None
    except Exception as exc:
        return href, title, [], str(exc)


def main() -> int:
    parser = argparse.ArgumentParser(description="Update data/locations_mapnames.csv from AQW Wiki.")
    parser.add_argument(
        "--csv",
        type=pathlib.Path,
        default=pathlib.Path("data/locations_mapnames.csv"),
        help="Path to locations_mapnames.csv",
    )
    parser.add_argument(
        "--full",
        action="store_true",
        help="Check all wiki location pages instead of only newly listed ones.",
    )
    parser.add_argument(
        "--workers",
        type=int,
        default=4,
        help="Max concurrent HTTP workers for fetching new location pages (default: 4).",
    )
    parser.add_argument(
        "--delay",
        type=float,
        default=0.15,
        help="Polite per-request delay in seconds (default: 0.15).",
    )
    parser.add_argument(
        "--dry-run",
        action="store_true",
        help="Preview changes without writing to the CSV file.",
    )
    args = parser.parse_args()

    header, existing_rows = load_existing_csv(args.csv)
    existing_slugs = {slug.lower() for _, slug in existing_rows}
    existing_pairs = {(m.lower(), s.lower()) for m, s in existing_rows}
    existing_maps = {m.lower() for m, _ in existing_rows}

    print(f"Loaded {len(existing_rows)} existing rows from {args.csv}")
    print(f"Fetching {LOCATIONS_INDEX_URL} ...")
    index_html = fetch_html(LOCATIONS_INDEX_URL)
    wiki_locations = parse_index_locations(index_html)
    print(f"Found {len(wiki_locations)} location pages on AQW Wiki")

    if len(wiki_locations) < 500:
        print(
            f"ERROR: Unexpectedly low location count ({len(wiki_locations)}); aborting to protect CSV.",
            file=sys.stderr,
        )
        return 1

    candidates: list[tuple[str, str, str]] = []
    for href, title in wiki_locations:
        t_slug = title_to_slug(title)
        h_slug = href_to_slug(href)
        if not args.full and (t_slug in existing_slugs or h_slug in existing_slugs):
            continue
        preferred_slug = t_slug or h_slug
        if preferred_slug:
            candidates.append((href, title, preferred_slug))

    print(f"Pages to fetch: {len(candidates)} (mode={'full' if args.full else 'incremental'})")

    additions: list[tuple[str, str]] = []
    errors: list[str] = []

    if candidates:
        workers = max(1, min(args.workers, len(candidates)))
        with concurrent.futures.ThreadPoolExecutor(max_workers=workers) as pool:
            future_map = {
                pool.submit(scrape_location_page, href, title, args.delay): preferred_slug
                for href, title, preferred_slug in candidates
            }
            for future in concurrent.futures.as_completed(future_map):
                preferred_slug = future_map[future]
                href, title, maps, err = future.result()
                if err:
                    errors.append(f"/{href}: {err}")
                    continue
                if not maps:
                    print(f"  [skip] /{href} ({title}): no valid Map Name found")
                    continue
                for map_name in maps:
                    pair = (map_name, preferred_slug)
                    if pair in existing_pairs:
                        continue
                    if not args.full and map_name in existing_maps and preferred_slug in existing_slugs:
                        continue
                    existing_pairs.add(pair)
                    existing_maps.add(map_name)
                    existing_slugs.add(preferred_slug)
                    additions.append(pair)
                    print(f"  [add]  /join {map_name}, {preferred_slug}  (from /{href})")

    if errors:
        print(f"Warnings ({len(errors)} page fetch errors):", file=sys.stderr)
        for err in errors[:20]:
            print(f"  {err}", file=sys.stderr)

    if not additions:
        print("No new locations to add. CSV is already up to date.")
        return 0

    updated_rows = insert_sorted_rows(existing_rows, additions)
    if args.dry_run:
        print(f"[dry-run] Would add {len(additions)} row(s) (total {len(updated_rows)}).")
        return 0

    write_csv(args.csv, header, updated_rows)
    print(f"Updated {args.csv}: added {len(additions)} row(s) (total {len(updated_rows)}).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
