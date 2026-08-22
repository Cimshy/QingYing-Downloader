#!/usr/bin/env python3
import os
import sys
from pathlib import Path

project_root = Path(__file__).parent
sys.path.insert(0, str(project_root))
# The QingYing desktop client deliberately keeps its working directory in the
# per-user data folder so CookieManager never tries to write beside a packaged
# executable (which may be read-only under Program Files).
if os.environ.get("QINGYING_PLAIN_OUTPUT") != "1":
    os.chdir(project_root)

if __name__ == "__main__":
    from cli.main import main

    main()
