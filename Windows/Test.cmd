@echo off
call "%~dp0Install.cmd" test
if not errorlevel 1 pause
