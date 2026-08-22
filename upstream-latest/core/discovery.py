"""热榜 / 搜索数据采集模块。

仅负责数据落盘（JSONL），不下载媒体本体。用户拿到结果后可挑感兴趣的链接再丢进下载器。
"""

from __future__ import annotations

import asyncio
import html
import json
import re
from datetime import datetime
from html.parser import HTMLParser
from pathlib import Path
from typing import TYPE_CHECKING, Any, Dict, List, Optional

import aiofiles
import aiohttp

from utils.logger import setup_logger

if TYPE_CHECKING:  # pragma: no cover
    from core.api_client import DouyinAPIClient

logger = setup_logger("Discovery")

_PUBLIC_RESULT_PATH = re.compile(r"^/(video|note|gallery|slides)/(\d+)")


class _PublicIndexParser(HTMLParser):
    """Extract canonical Douyin result links from a public search index page."""

    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.items: List[Dict[str, Any]] = []
        self._seen: Dict[str, Dict[str, Any]] = {}
        self._current: Optional[Dict[str, Any]] = None
        self._text: List[str] = []

    def handle_starttag(self, tag: str, attrs) -> None:
        values = {str(key).lower(): value for key, value in attrs if key}
        if tag.lower() == "a":
            self._finish_link()
            target = html.unescape(str(values.get("data-mdurl") or "").strip())
            match = re.match(
                r"^https?://(?:www\.)?douyin\.com(/(?:video|note|gallery|slides)/\d+)",
                target,
                re.IGNORECASE,
            )
            if match:
                path_match = _PUBLIC_RESULT_PATH.match(match.group(1))
                if path_match:
                    kind, aweme_id = path_match.groups()
                    self._current = {
                        "kind": kind.lower(),
                        "aweme_id": aweme_id,
                        "cover": "",
                    }
                    self._text = []
        elif tag.lower() == "img" and self._current is not None:
            source = values.get("src") or values.get("data-src") or ""
            if str(source).startswith(("https://", "http://")):
                self._current["cover"] = html.unescape(str(source))

    def handle_data(self, data: str) -> None:
        if self._current is not None and data:
            self._text.append(data)

    def handle_endtag(self, tag: str) -> None:
        if tag.lower() == "a":
            self._finish_link()

    def close(self) -> None:
        self._finish_link()
        super().close()

    def _finish_link(self) -> None:
        if self._current is None:
            return
        aweme_id = self._current["aweme_id"]
        title = " ".join(" ".join(self._text).split())
        if re.fullmatch(r"\d{1,3}:\d{2}", title):
            title = ""
        existing = self._seen.get(aweme_id)
        if existing is None:
            item = {
                "aweme_id": aweme_id,
                "aweme_type": 68 if self._current["kind"] != "video" else 0,
                "desc": title,
                "create_time": 0,
                "author": {"nickname": "公开网页结果"},
                "statistics": {"digg_count": 0},
                "video": {
                    "duration": 0,
                    "origin_cover": {
                        "url_list": [self._current["cover"]]
                        if self._current["cover"]
                        else []
                    },
                },
            }
            self._seen[aweme_id] = item
            self.items.append(item)
        else:
            if title and not str(existing.get("desc") or "").strip():
                existing["desc"] = title
            cover_urls = existing.get("video", {}).get("origin_cover", {}).get("url_list", [])
            if self._current["cover"] and not cover_urls:
                existing["video"]["origin_cover"]["url_list"] = [self._current["cover"]]
        self._current = None
        self._text = []


def _parse_public_index_html(content: str, keyword: str, maximum: int) -> List[Dict[str, Any]]:
    parser = _PublicIndexParser()
    parser.feed(content or "")
    parser.close()
    limit = max(1, int(maximum or 1))
    results = parser.items[:limit]
    for item in results:
        if not str(item.get("desc") or "").strip():
            item["desc"] = f"{keyword}相关作品"
    return results


async def _search_public_index(keyword: str, maximum: int) -> List[Dict[str, Any]]:
    """Anonymous fallback for when Douyin requires login for its search API."""
    timeout = aiohttp.ClientTimeout(total=12, connect=5, sock_read=10)
    headers = {
        "User-Agent": (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/139.0.0.0 Safari/537.36"
        ),
        "Accept-Language": "zh-CN,zh;q=0.9",
    }
    request_specs = []
    for page in range(1, 3):
        request_specs.append((f"{keyword} 抖音 视频", page))
    for page in range(1, 5):
        request_specs.append((f"{keyword} site:douyin.com", page))
    for page in range(1, 3):
        request_specs.append((f"#{keyword} 抖音", page))

    semaphore = asyncio.Semaphore(4)

    async def fetch_page(session, query: str, page: int) -> str:
        async with semaphore:
            try:
                async with session.get(
                    "https://www.so.com/s",
                    params={"q": query, "pn": page},
                ) as response:
                    response.raise_for_status()
                    return await response.text(errors="ignore")
            except Exception as exc:  # noqa: BLE001
                logger.info("Public index page skipped (page=%s): %s", page, exc)
                return ""

    try:
        connector = aiohttp.TCPConnector(limit=4)
        async with aiohttp.ClientSession(
            timeout=timeout,
            headers=headers,
            connector=connector,
        ) as session:
            pages = await asyncio.gather(
                *(fetch_page(session, query, page) for query, page in request_specs)
            )

        limit = max(1, int(maximum or 1))
        results: List[Dict[str, Any]] = []
        seen: Dict[str, Dict[str, Any]] = {}
        fallback_title = f"{keyword}相关作品"
        for content in pages:
            for item in _parse_public_index_html(content, keyword, limit):
                aweme_id = str(item.get("aweme_id") or "")
                if not aweme_id:
                    continue
                existing = seen.get(aweme_id)
                if existing is None:
                    seen[aweme_id] = item
                    results.append(item)
                else:
                    new_title = str(item.get("desc") or "").strip()
                    old_title = str(existing.get("desc") or "").strip()
                    if new_title and (not old_title or old_title == fallback_title):
                        existing["desc"] = new_title
                    old_covers = (
                        existing.get("video", {}).get("origin_cover", {}).get("url_list", [])
                    )
                    new_covers = item.get("video", {}).get("origin_cover", {}).get("url_list", [])
                    if not old_covers and new_covers:
                        existing["video"]["origin_cover"]["url_list"] = new_covers
                if len(results) >= limit:
                    return results
        return results
    except Exception as exc:  # noqa: BLE001
        logger.warning("Public search index fallback failed: %s", exc)
        return []


async def _write_jsonl(path: Path, items: List[Dict[str, Any]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    async with aiofiles.open(path, "w", encoding="utf-8") as f:
        for item in items:
            await f.write(json.dumps(item, ensure_ascii=False))
            await f.write("\n")


async def dump_hot_board(
    api_client: "DouyinAPIClient",
    output_dir: Path,
    *,
    limit: int = 0,
) -> Dict[str, Any]:
    """抓取抖音热搜榜并写入 output_dir/hot_board/{ts}.jsonl。

    Args:
        limit: 上限（0=全部）
    Returns:
        dict(items, path)
    """
    page = await api_client.get_hot_search_board()
    items = list(page.get("items") or [])
    if limit and limit > 0:
        items = items[:limit]

    ts = datetime.now().strftime("%Y%m%d_%H%M%S")
    out_path = output_dir / "hot_board" / f"{ts}.jsonl"
    await _write_jsonl(out_path, items)
    logger.info("Hot board snapshot saved: %s items -> %s", len(items), out_path)
    return {"items": items, "path": str(out_path), "count": len(items)}


async def search_and_dump(
    api_client: "DouyinAPIClient",
    keyword: str,
    output_dir: Path,
    *,
    max_items: int = 50,
    page_size: int = 10,
    sort_type: int = 0,
    publish_time: int = 0,
    rate_limiter: Optional[Any] = None,
) -> Dict[str, Any]:
    """搜索作品并将结果写入 output_dir/search/{keyword}_{ts}.jsonl。

    Args:
        max_items: 最多累计条数（0=不限，建议设置以防失控）
    """
    accumulated: List[Dict[str, Any]] = []
    offset = 0
    seen_ids: set = set()

    try:
        while True:
            if rate_limiter is not None:
                try:
                    await rate_limiter.acquire()
                except Exception:  # noqa: BLE001
                    pass

            page = await api_client.search_aweme(
                keyword,
                offset=offset,
                count=page_size,
                sort_type=sort_type,
                publish_time=publish_time,
            )
            items = page.get("items") or []
            if not items:
                break

            for item in items:
                if not isinstance(item, dict):
                    continue
                aweme_id = str(item.get("aweme_id") or "")
                if aweme_id in seen_ids:
                    continue
                if aweme_id:
                    seen_ids.add(aweme_id)
                accumulated.append(item)
                if 0 < max_items <= len(accumulated):
                    break

            if 0 < max_items <= len(accumulated):
                break
            if not page.get("has_more"):
                break
            next_offset = int(page.get("max_cursor") or 0)
            if next_offset == offset:
                break
            offset = next_offset
            await asyncio.sleep(0.1)
    except Exception as exc:  # noqa: BLE001
        from core.api_client import LoginRequiredError

        if not isinstance(exc, LoginRequiredError):
            raise
        logger.warning("Douyin search requires login; using anonymous public index fallback")

    if not accumulated:
        logger.info("Official anonymous search returned no items; trying public web index")
        fallback_limit = int(max_items or 50)
        accumulated = await _search_public_index(keyword, fallback_limit)

    ts = datetime.now().strftime("%Y%m%d_%H%M%S")
    safe_keyword = "".join(c if c.isalnum() else "_" for c in keyword)[:40] or "query"
    out_path = output_dir / "search" / f"{safe_keyword}_{ts}.jsonl"
    await _write_jsonl(out_path, accumulated)
    logger.info("Search '%s' saved: %s items -> %s", keyword, len(accumulated), out_path)
    return {
        "keyword": keyword,
        "items": accumulated,
        "count": len(accumulated),
        "path": str(out_path),
    }
