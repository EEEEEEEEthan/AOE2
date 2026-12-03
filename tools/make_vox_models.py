#!/usr/bin/env python3
"""兼容入口：体素生成已迁至 `.voxels/make_vox_models.py`。"""
from __future__ import annotations

import runpy
from pathlib import Path

runpy.run_path(str(Path(__file__).resolve().parent.parent / ".voxels" / "make_vox_models.py"), run_name="__main__")
