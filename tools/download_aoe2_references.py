#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""按 .references/**/外观要点.md 的「参考图链接」下载到各实体 参考图/（gitignore）。"""

from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path
from urllib.parse import unquote, urlparse

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / ".references"
LINK_RE = re.compile(r"参考图链接[：:]\s*(\S+)")
AUX_LABEL_RE = re.compile(r"辅图\s*([^\s：:]+)\s*[：:]\s*(https?://\S+)")


def ext_from_url(url: str) -> str:
	path = unquote(urlparse(url).path)
	parts = [p for p in path.split("/") if p and p not in {"revision", "latest"}]
	name = parts[-1] if parts else "image.png"
	suffix = Path(name).suffix.lower()
	return suffix if suffix in {".png", ".jpg", ".jpeg", ".webp", ".gif"} else ".png"


def download(url: str, dest: Path) -> bool:
	dest.parent.mkdir(parents=True, exist_ok=True)
	tmp = dest.with_suffix(dest.suffix + ".part")
	cmd = [
		"curl.exe", "-L", "--fail", "--retry", "3", "--retry-delay", "2",
		"--max-time", "90", "-A", "AOE2ReferenceFetcher/1.0", "-o", str(tmp), url,
	]
	try:
		r = subprocess.run(cmd, capture_output=True, text=True)
		if r.returncode != 0 or not tmp.exists() or tmp.stat().st_size < 64:
			tmp.unlink(missing_ok=True)
			return False
		tmp.replace(dest)
		return True
	except OSError as e:
		print(f"  curl 失败：{e}", file=sys.stderr)
		tmp.unlink(missing_ok=True)
		return False


def main() -> int:
	if not REF.is_dir():
		print(f"找不到 {REF}", file=sys.stderr)
		return 1
	jobs: list[tuple[Path, str, str]] = []
	for md in sorted(REF.rglob("外观要点.md")):
		entity = md.parent.name
		text = md.read_text(encoding="utf-8")
		m = LINK_RE.search(text)
		if m:
			url = m.group(1).rstrip("）)、.")
			jobs.append((md.parent / "参考图" / f"{entity}{ext_from_url(url)}", url, entity))
		for aux in AUX_LABEL_RE.finditer(text):
			label, url = aux.group(1), aux.group(2).rstrip("）)、.")
			jobs.append(
				(md.parent / "参考图" / f"{entity}_{label}{ext_from_url(url)}", url, f"{entity}/{label}")
			)
	if not jobs:
		print("未找到参考图链接")
		return 1
	ok = fail = skip = 0
	print(f"共 {len(jobs)} 个任务\n")
	for dest, url, label in jobs:
		if dest.exists() and dest.stat().st_size > 64:
			print(f"SKIP {dest.relative_to(ROOT)}")
			skip += 1
			continue
		print(f"GET  {label}\n     {url}")
		if download(url, dest):
			print(f"OK   {dest.relative_to(ROOT)} ({dest.stat().st_size} B)")
			ok += 1
		else:
			print(f"FAIL {label}", file=sys.stderr)
			fail += 1
	print(f"\n完成：成功 {ok}，跳过 {skip}，失败 {fail}")
	print("提醒：参考图已 gitignore，勿强制 add。")
	return 0 if fail == 0 else 2


if __name__ == "__main__":
	raise SystemExit(main())
