@echo off
rem MultiArena launcher: double-click to start the server, the game and bots.
setlocal
cd /d "%~dp0"
title MultiArena launcher
set "SERVER=src\MultiArena.Server\bin\Debug\net10.0\MultiArena.Server.exe"
set "TOOLS=src\MultiArena.Tools\bin\Debug\net10.0\MultiArena.Tools.exe"
set "GAME=unity\MultiArena\Builds\MultiArena.exe"

set "HAS_SDK="
where dotnet >nul 2>nul
if not errorlevel 1 for /f "tokens=1 delims=." %%V in ('dotnet --list-sdks') do if "%%V"=="10" set "HAS_SDK=1"
if not defined HAS_SDK (
    echo The .NET 10 SDK was not found. Install it, then run this file again:
    echo https://dotnet.microsoft.com/download/dotnet/10.0
    pause
    exit /b 1
)

rem A running server locks its files, so only build when it is stopped.
call :is_running
if not errorlevel 1 if exist "%TOOLS%" goto menu
echo Building, please wait...
dotnet build src\MultiArena.Server -v q --nologo
if errorlevel 1 goto build_failed
dotnet build src\MultiArena.Tools -v q --nologo
if errorlevel 1 goto build_failed

:menu
echo.
echo ================ MultiArena ================
call :is_running
if errorlevel 1 (echo   Server: stopped) else (echo   Server: running on port 7777)
echo.
echo   1. Play            start the server and the game
echo   2. Server only     to host for other players
echo   3. Add bots        computer opponents
echo   4. Find servers    search the local network
echo   5. Exit
echo.
set "CHOICE="
set /p "CHOICE=Choose 1-5: "
if not defined CHOICE exit /b 0
if "%CHOICE%"=="1" goto play
if "%CHOICE%"=="2" goto server
if "%CHOICE%"=="3" goto bots
if "%CHOICE%"=="4" goto find
if "%CHOICE%"=="5" exit /b 0
echo Please type a number from 1 to 5.
goto menu

:play
call :start_server
if errorlevel 1 goto menu
if exist "%GAME%" (
    start "" "%GAME%"
    echo In the game, connect to 127.0.0.1 port 7777.
) else (
    echo.
    echo The game has not been built yet, so start it from Unity:
    echo   open the folder unity\MultiArena in Unity and press Play.
    echo To start it from here next time, build it in Unity into the folder
    echo   unity\MultiArena\Builds
)
goto menu

:server
call :start_server
goto menu

:bots
call :start_server
if errorlevel 1 goto menu
echo.
echo   1. Tic-Tac-Toe   2. Connect Four   3. Ludo
echo   4. Archery       5. Pong           6. Chess
set "PICK="
set /p "PICK=Which game? 1-6: "
set "BOTGAME="
if "%PICK%"=="1" set "BOTGAME=tictactoe"
if "%PICK%"=="2" set "BOTGAME=connect4"
if "%PICK%"=="3" set "BOTGAME=ludo"
if "%PICK%"=="4" set "BOTGAME=archery"
if "%PICK%"=="5" set "BOTGAME=pong"
if "%PICK%"=="6" set "BOTGAME=chess"
if not defined BOTGAME (
    echo Please type a number from 1 to 6.
    goto menu
)
set "COUNT="
set /p "COUNT=How many bots? 1-4 (Enter = 1): "
if not defined COUNT set "COUNT=1"
set "VALID="
for %%N in (1 2 3 4) do if "%COUNT%"=="%%N" set "VALID=1"
if not defined VALID (
    echo Please type a number from 1 to 4.
    goto menu
)
start "MultiArena bots" cmd /k ""%TOOLS%" bot --game %BOTGAME% --count %COUNT%"
echo Bots are waiting. In the game, press Quick Match on the same game.
goto menu

:find
"%TOOLS%" discover
goto menu

:build_failed
echo.
echo The build failed. Read the error above.
pause
exit /b 1

rem ---- helpers ----

:is_running
netstat -an | findstr /r /c:":7777 .*LISTENING" >nul
exit /b %errorlevel%

:start_server
call :is_running
if not errorlevel 1 (
    echo The server is already running.
    exit /b 0
)
start "MultiArena server" cmd /k ""%SERVER%""
for /l %%I in (1,1,15) do (
    ping -n 2 127.0.0.1 >nul
    call :is_running
    if not errorlevel 1 (
        echo Server started in its own window. Keep that window open while playing.
        exit /b 0
    )
)
echo The server did not start. Look at its window for the reason.
exit /b 1
