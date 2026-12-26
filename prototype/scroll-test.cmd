@echo off
rem Runs the nine LCD tests once. Watch the keyboard: each test follows a "TEST n" label.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scroll-test.ps1"
pause
