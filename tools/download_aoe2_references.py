#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""按 .references/映射清单.json 的 image_url 下载到各实体 参考图/（gitignore）。

用法：
  python tools/download_aoe2_references.py
  python tools/download_aoe2_references.py --units-only
  python tools/download_aoe2_references.py --buildings-only
"""

from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path
from urllib.parse import unquote, urlparse

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / ".references"
MANIFEST = REF / "映射清单.json"
REVISION_TAIL_RE = re.compile(r"/revision(?:/latest)?/?$", re.IGNORECASE)


def ext_from_url(url: str) -> str:
	"""从 wikia revision URL 或直链解析扩展名（CDN 可能实际回 WebP，落盘后再校正）。"""
	path = unquote(urlparse(url).path)
	path = REVISION_TAIL_RE.sub("", path)
	parts = [p for p in path.split("/") if p]
	name = parts[-1] if parts else "image.png"
	if re.match(r"^\d+px-", name, re.IGNORECASE):
		name = name.split("-", 1)[-1]
	suffix = Path(name).suffix.lower()
	return suffix if suffix in {".png", ".jpg", ".jpeg", ".webp", ".gif"} else ".png"


def ext_from_bytes(data: bytes) -> str | None:
	"""按文件头识别真实图片格式（Fandom 常把 .png 直链转成 WebP）。"""
	if data.startswith(b"\x89PNG\r\n\x1a\n"):
		return ".png"
	if data.startswith(b"\xff\xd8\xff"):
		return ".jpg"
	if len(data) >= 12 and data[:4] == b"RIFF" and data[8:12] == b"WEBP":
		return ".webp"
	if data[:6] in (b"GIF87a", b"GIF89a"):
		return ".gif"
	return None


def resolve_curl() -> str | None:
	for candidate in ("curl", "curl.exe"):
		found = shutil.which(candidate)
		if found:
			return found
	return None


def download(url: str, dest: Path, curl_bin: str) -> tuple[bool, str]:
	dest.parent.mkdir(parents=True, exist_ok=True)
	tmp = dest.with_suffix(dest.suffix + ".part")
	# Fandom CDN 大图在 HTTP/2 上偶发 PROTOCOL_ERROR，强制 HTTP/1.1 更稳。
	cmd = [
		curl_bin,
		"-L",
		"--http1.1",
		"--fail",
		"--silent",
		"--show-error",
		"--retry",
		"5",
		"--retry-delay",
		"2",
		"--max-time",
		"180",
		"-A",
		"AOE2ReferenceFetcher/1.0",
		"-o",
		str(tmp),
		url,
	]
	try:
		r = subprocess.run(cmd, capture_output=True, text=True)
		if r.returncode != 0:
			err = (r.stderr or r.stdout or "").strip() or f"curl 退出码 {r.returncode}"
			tmp.unlink(missing_ok=True)
			return False, err
		if not tmp.exists() or tmp.stat().st_size < 64:
			tmp.unlink(missing_ok=True)
			return False, "文件过小或不存在（可能不是有效图片）"
		data = tmp.read_bytes()
		real_ext = ext_from_bytes(data)
		if real_ext is None:
			tmp.unlink(missing_ok=True)
			return False, "内容不是可识别图片（PNG/JPEG/WebP/GIF）"
		final = dest if dest.suffix.lower() == real_ext else dest.with_suffix(real_ext)
		# 清理同名其它扩展，避免残留错后缀
		for sibling in final.parent.glob(final.stem + ".*"):
			if sibling.suffix.lower() in {".png", ".jpg", ".jpeg", ".webp", ".gif", ".part"}:
				if sibling != tmp:
					sibling.unlink(missing_ok=True)
		tmp.replace(final)
		if final != dest:
			return True, f"CDN 实际格式 {real_ext}，已改存为 {final.name}"
		return True, ""
	except OSError as e:
		tmp.unlink(missing_ok=True)
		return False, str(e)


def collect_jobs(scope: str) -> list[tuple[Path, str, str]]:
	"""从映射清单.json 生成下载任务：分类决定落盘目录，实体名作文件名。"""
	jobs: list[tuple[Path, str, str]] = []
	manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
	groups = [("buildings", "建筑"), ("units", "单位")]
	for key, directory in groups:
		if scope == "units" and key != "units":
			continue
		if scope == "buildings" and key != "buildings":
			continue
		for entry in manifest.get(key, []):
			entity = entry["name"]
			url = entry["image_url"].strip()
			if not url:
				continue
			dest = REF / directory / entity / "参考图" / f"{entity}{ext_from_url(url)}"
			jobs.append((dest, url, entity))
	return jobs


def already_downloaded(dest: Path) -> Path | None:
	"""同名任意常见扩展已存在且够大则视为已下。"""
	candidates = [dest]
	for ext in (".png", ".jpg", ".jpeg", ".webp", ".gif"):
		candidates.append(dest.with_suffix(ext))
	seen: set[Path] = set()
	for c in candidates:
		if c in seen:
			continue
		seen.add(c)
		if c.exists() and c.stat().st_size > 64:
			return c
	return None


def main(argv: list[str] | None = None) -> int:
	parser = argparse.ArgumentParser(description="按 .references/映射清单.json 下载外观参考图到本地（不进 git）")
	group = parser.add_mutually_exclusive_group()
	group.add_argument("--units-only", action="store_true", help="只下载单位外观图")
	group.add_argument("--buildings-only", action="store_true", help="只下载建筑外观图")
	parser.add_argument("--force", action="store_true", help="忽略已存在文件，强制重下")
	args = parser.parse_args(argv)

	if not MANIFEST.is_file():
		print(f"找不到 {MANIFEST}", file=sys.stderr)
		return 1

	curl_bin = resolve_curl()
	if not curl_bin:
		print("找不到 curl / curl.exe，请先安装 curl", file=sys.stderr)
		return 1

	scope = "units" if args.units_only else "buildings" if args.buildings_only else "all"
	jobs = collect_jobs(scope)
	if not jobs:
		print("未找到参考图链接", file=sys.stderr)
		return 1

	ok = fail = skip = 0
	print(f"范围={scope}，共 {len(jobs)} 个任务（curl={curl_bin}）\n")
	for dest, url, label in jobs:
		if not args.force:
			existing = already_downloaded(dest)
			if existing is not None:
				print(f"SKIP {existing.relative_to(ROOT)}")
				skip += 1
				continue
		print(f"GET  {label}\n     {url}")
		success, note = download(url, dest, curl_bin)
		if success:
			final = already_downloaded(dest) or dest
			msg = f"OK   {final.relative_to(ROOT)} ({final.stat().st_size} B)"
			if note:
				msg += f" — {note}"
			print(msg)
			ok += 1
		else:
			print(f"FAIL {label}: {note}", file=sys.stderr)
			fail += 1
	print(f"\n完成：成功 {ok}，跳过 {skip}，失败 {fail}")
	print("提醒：参考图已 gitignore，勿强制 add。")
	return 0 if fail == 0 else 2


if __name__ == "__main__":
	raise SystemExit(main())
