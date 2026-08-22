"""Generate Douyin guest cookies in an isolated system-browser session.

The browser is launched with Playwright's temporary profile. It never opens or
reads the user's normal Chrome/Edge profile, and only cookies scoped to
``https://www.douyin.com`` are returned.
"""

from __future__ import annotations

import asyncio
import time
from typing import Any, Dict, Iterable, Mapping

from utils.cookie_utils import sanitize_cookies
from utils.logger import setup_logger

logger = setup_logger("GuestCookieBootstrap")

REQUIRED_GUEST_COOKIES = {"ttwid", "odin_tt", "passport_csrf_token"}


def normalize_browser_cookies(items: Iterable[Mapping[str, Any]]) -> Dict[str, str]:
    values: Dict[str, Any] = {}
    for item in items or []:
        name = item.get("name")
        value = item.get("value")
        if name and value:
            values[str(name)] = value
    return sanitize_cookies(values)


def has_required_guest_cookies(cookies: Mapping[str, str]) -> bool:
    return all(str(cookies.get(name) or "").strip() for name in REQUIRED_GUEST_COOKIES)


async def bootstrap_guest_cookies(
    target_url: str,
    *,
    timeout_seconds: int = 28,
) -> Dict[str, str]:
    """Return guest cookies without touching any existing browser profile."""
    try:
        from playwright.async_api import async_playwright
    except Exception as exc:
        logger.warning("Guest browser is unavailable: %s", exc)
        return {}

    safe_target = str(target_url or "").strip() or "https://www.douyin.com/"
    if not safe_target.startswith(("https://www.douyin.com/", "https://v.douyin.com/")):
        safe_target = "https://www.douyin.com/"

    async with async_playwright() as playwright:
        for channel in ("chrome", "msedge"):
            browser = None
            try:
                browser = await playwright.chromium.launch(
                    channel=channel,
                    headless=True,
                    args=[
                        "--disable-blink-features=AutomationControlled",
                        "--disable-dev-shm-usage",
                        "--no-sandbox",
                        "--mute-audio",
                    ],
                )
                context = await browser.new_context(
                    locale="zh-CN",
                    viewport={"width": 1280, "height": 800},
                )
                try:
                    page = await context.new_page()
                    try:
                        await page.goto(
                            safe_target,
                            wait_until="domcontentloaded",
                            timeout=45000,
                        )
                    except Exception as exc:
                        logger.info("Guest browser navigation continued after: %s", exc)

                    deadline = time.monotonic() + max(8, int(timeout_seconds))
                    reloaded = False
                    latest: Dict[str, str] = {}
                    while time.monotonic() < deadline:
                        latest = normalize_browser_cookies(
                            await context.cookies("https://www.douyin.com")
                        )
                        if has_required_guest_cookies(latest):
                            logger.info(
                                "Guest browser cookies ready: count=%s names=%s",
                                len(latest),
                                ",".join(sorted(latest)),
                            )
                            return latest
                        if not reloaded and time.monotonic() + 10 >= deadline:
                            reloaded = True
                            try:
                                await page.reload(wait_until="domcontentloaded", timeout=30000)
                            except Exception:
                                pass
                        await asyncio.sleep(1)

                    logger.warning(
                        "Guest browser did not obtain all required cookies: names=%s",
                        ",".join(sorted(latest)),
                    )
                finally:
                    await context.close()
            except Exception as exc:
                logger.info("Guest browser channel %s unavailable: %s", channel, exc)
            finally:
                if browser is not None:
                    await browser.close()

    return {}
