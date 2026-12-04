@echo off
REM Source guardrails: file size budget, em-dashes, and localhost (ENDPOINT_SYNC_PLAN.md task P0.5). The rules and
REM options are documented at the top of check-source.cs; extra arguments (--ratchet, --quiet) pass through.
REM Needs the .NET 10 SDK. Exit code 0 means no violations.
REM When a Mux checkout is present (MuxRoot, default ..\Mux), the vendored @mux/sdk in src\vendor\mux-sdk must match it
REM (vendor-mux-sdk.bat --check); without one that check is skipped with a message.
setlocal
set "MUX_ROOT=%MuxRoot%"
if "%MUX_ROOT%"=="" set "MUX_ROOT=%~dp0..\..\Mux"
if exist "%MUX_ROOT%\sdk\typescript\package.json" (
  node "%~dp0vendor-mux-sdk.mjs" --check --mux-root "%MUX_ROOT%"
  if errorlevel 1 exit /b 1
) else (
  echo check-source: skipped the vendored @mux/sdk check ^(no Mux checkout at %MUX_ROOT%; set MuxRoot to check it^).
)
dotnet run --file "%~dp0check-source.cs" -- --root "%~dp0.." %*
exit /b %ERRORLEVEL%
