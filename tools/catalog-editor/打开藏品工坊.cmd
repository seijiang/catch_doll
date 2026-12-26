@echo off
cd /d "%~dp0"
python serve.py --port 0 --open
if errorlevel 1 pause
