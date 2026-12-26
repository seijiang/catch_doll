@echo off
chcp 65001 >nul
cd /d "%~dp0"
python serve.py --port 0 --open
if errorlevel 1 pause
