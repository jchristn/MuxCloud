@echo off
REM Vendors @mux/sdk from a Mux checkout (MuxRoot, default ..\Mux) into src\vendor\mux-sdk. --check reports drift
REM instead of writing. Options and exit codes are documented at the top of vendor-mux-sdk.mjs. Needs Node.js 20+.
node "%~dp0vendor-mux-sdk.mjs" %*
exit /b %ERRORLEVEL%
