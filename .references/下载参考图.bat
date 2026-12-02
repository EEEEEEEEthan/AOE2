@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0\.."
echo 按 .references 中外观要点.md 的链接下载参考图（仅本地，不进 git）
echo.
python "tools\download_aoe2_references.py"
set ERR=%ERRORLEVEL%
echo.
if %ERR% neq 0 (
  echo 下载未全部成功，退出码 %ERR%
  pause
  exit /b %ERR%
)
echo 全部完成。图片在各实体\参考图\ 下。
pause
exit /b 0
