@echo off
rem Runs the four-variant LCD test. Watch the keyboard: each variant follows a "TEST n" label.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0hybrid-test.ps1"
pause
