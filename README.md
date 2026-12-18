# TapDeck

TapDeck is a **native Windows touchscreen control panel** designed for Logitech Tap and other secondary touch displays.

It is written in **C# with WPF**. The UI uses native Windows controls. There is no HTML, browser engine, Electron, WebView, or local web server.

## Features in 0.1.0

- Dashboard with clock, date, memory usage, CPU model and PC name
- Stream Deck-style page with predefined Windows actions
- Network tools: ping, DNS lookup and traceroute
- Per-user Windows startup registration
- Automatically opens on the smallest non-primary display, suitable for Logitech Tap
- Fullscreen native WPF interface with touch support

## Build

Requirements: Windows 10/11 and .NET 10 SDK.

    dotnet restore
    dotnet run

Publish a self-contained, single-file Windows x64 executable:

    dotnet publish TapDeck.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish

The executable is publish/TapDeck.exe. The user does not need to install .NET separately.

GitHub Actions builds the executable on Windows and publishes it as a workflow artifact.

## Logitech Tap

Connect the Tap as an extended display and ensure Windows has associated its touch input with the Tap display (Tablet PC Settings > Configure). TapDeck detects non-primary monitors and opens on the smallest one. If no secondary display is detected, it opens on the primary display.

## Startup

The Settings page adds/removes TapDeck from the current user's HKCU Software Microsoft Windows CurrentVersion Run key. No administrator privileges are required.

## Scope

This initial release intentionally keeps customization basic. Buttons are predefined. The application runs locally and does not send telemetry or require an internet connection for core functionality.
