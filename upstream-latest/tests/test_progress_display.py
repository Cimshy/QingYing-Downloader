from types import SimpleNamespace

import cli.progress_display as progress_display_module
from cli.progress_display import ProgressDisplay


class _FakeProgress:
    def __init__(self):
        self.tasks = {}
        self.removed = []
        self._next_id = 1
        self.console = SimpleNamespace(print=lambda *_args, **_kwargs: None)

    def add_task(self, description, total, completed=0, detail="", **kwargs):
        task_id = self._next_id
        self._next_id += 1
        self.tasks[task_id] = {
            "description": description,
            "total": total,
            "completed": completed,
            "detail": detail,
        }
        self.tasks[task_id].update(kwargs)
        return task_id

    def update(self, task_id, **kwargs):
        self.tasks[task_id].update(kwargs)

    def advance(self, task_id, advance=1):
        self.tasks[task_id]["completed"] = self.tasks[task_id].get("completed", 0) + advance

    def remove_task(self, task_id):
        self.removed.append(task_id)
        self.tasks.pop(task_id, None)


class _FakeProgressContext:
    def __init__(self, progress):
        self.progress = progress
        self.exited = False

    def __enter__(self):
        return self.progress

    def __exit__(self, *_args):
        self.exited = True


def test_single_url_overall_progress_follows_item_count(monkeypatch):
    display = ProgressDisplay()
    fake_progress = _FakeProgress()
    fake_ctx = _FakeProgressContext(fake_progress)
    monkeypatch.setattr(display, "create_progress", lambda: fake_ctx)

    display.start_download_session(1)
    overall_task_id = display._overall_task_id
    assert overall_task_id is not None
    assert fake_progress.tasks[overall_task_id]["total"] == 1

    display.start_url(1, 1, "https://example.com/u")
    display.set_item_total(5, "作品待下载")
    assert fake_progress.tasks[overall_task_id]["total"] == 5
    assert fake_progress.tasks[overall_task_id]["completed"] == 0

    display.advance_item("success", "a1")
    display.advance_item("failed", "a2")
    assert fake_progress.tasks[overall_task_id]["completed"] == 2

    display.complete_url(SimpleNamespace(success=3, failed=1, skipped=1))
    assert fake_progress.tasks[overall_task_id]["completed"] == 5


def test_multi_url_overall_progress_stays_url_based(monkeypatch):
    display = ProgressDisplay()
    fake_progress = _FakeProgress()
    fake_ctx = _FakeProgressContext(fake_progress)
    monkeypatch.setattr(display, "create_progress", lambda: fake_ctx)

    display.start_download_session(2)
    overall_task_id = display._overall_task_id
    assert overall_task_id is not None
    assert fake_progress.tasks[overall_task_id]["total"] == 2

    display.start_url(1, 2, "https://example.com/u1")
    display.set_item_total(8, "作品待下载")
    display.advance_item("success", "a1")
    assert fake_progress.tasks[overall_task_id]["completed"] == 0

    display.complete_url(SimpleNamespace(success=8, failed=0, skipped=0))
    assert fake_progress.tasks[overall_task_id]["completed"] == 1

    display.start_url(2, 2, "https://example.com/u2")
    display.fail_url("url failed")
    assert fake_progress.tasks[overall_task_id]["completed"] == 2


def test_plain_output_uses_ascii_markers(monkeypatch):
    monkeypatch.setattr(progress_display_module, "_PLAIN_OUTPUT", True)
    lines = []
    display = ProgressDisplay()
    display.console = SimpleNamespace(print=lambda value, **_kwargs: lines.append(value))

    display.print_info("one")
    display.print_success("two")
    display.print_warning("three")
    display.print_error("four")

    assert lines == ["INFO one", "OK two", "WARN three", "ERROR four"]


def test_plain_output_emits_machine_readable_result(monkeypatch):
    monkeypatch.setattr(progress_display_module, "_PLAIN_OUTPUT", True)
    lines = []
    display = ProgressDisplay()
    display.console = SimpleNamespace(print=lambda value, **_kwargs: lines.append(value))

    display.show_result(SimpleNamespace(total=16, success=14, failed=1, skipped=1))

    assert lines[-1] == "QINGYING_RESULT total=16 success=14 failed=1 skipped=1"


def test_plain_output_emits_collection_limit(monkeypatch):
    monkeypatch.setattr(progress_display_module, "_PLAIN_OUTPUT", True)
    lines = []
    display = ProgressDisplay()
    display.console = SimpleNamespace(print=lambda value, **_kwargs: lines.append(value))

    display.report_collection_limit(16, 21)

    assert lines[-1] == "QINGYING_COLLECTION_LIMIT fetched=16 profile=21"
