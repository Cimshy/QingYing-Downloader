from auth import CookieManager
from auth.guest_cookie_bootstrap import (
    has_required_guest_cookies,
    normalize_browser_cookies,
)


def test_cookie_manager_validation_requires_all_keys(tmp_path):
    cookie_file = tmp_path / ".cookies.json"
    manager = CookieManager(str(cookie_file))

    manager.set_cookies({"msToken": "token", "ttwid": "id"})
    assert manager.validate_cookies() is False

    manager.set_cookies(
        {
            "msToken": "token",
            "ttwid": "id",
            "odin_tt": "odin",
            "passport_csrf_token": "csrf",
        }
    )

    assert manager.validate_cookies() is True


def test_cookie_manager_validation_allows_missing_ms_token(tmp_path):
    cookie_file = tmp_path / ".cookies.json"
    manager = CookieManager(str(cookie_file))

    manager.set_cookies(
        {
            "ttwid": "id",
            "odin_tt": "odin",
            "passport_csrf_token": "csrf",
        }
    )

    assert manager.validate_cookies() is True


def test_cookie_manager_filters_illegal_cookie_keys(tmp_path):
    cookie_file = tmp_path / ".cookies.json"
    manager = CookieManager(str(cookie_file))

    manager.set_cookies(
        {
            "": "douyin.com",
            "ttwid": "id",
        }
    )

    cookies = manager.get_cookies()
    assert "" not in cookies
    assert cookies["ttwid"] == "id"


def test_guest_cookie_normalization_is_scoped_and_requires_all_keys():
    cookies = normalize_browser_cookies(
        [
            {"name": "", "value": "ignored"},
            {"name": "ttwid", "value": "guest-id"},
            {"name": "odin_tt", "value": "guest-odin"},
            {"name": "passport_csrf_token", "value": "guest-csrf"},
            {"name": "empty", "value": ""},
        ]
    )

    assert cookies == {
        "ttwid": "guest-id",
        "odin_tt": "guest-odin",
        "passport_csrf_token": "guest-csrf",
    }
    assert has_required_guest_cookies(cookies) is True
    assert has_required_guest_cookies({"ttwid": "guest-id"}) is False
