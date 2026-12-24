# QR Code Generator

Makes QR codes on your PC, fully offline. Part of Windows Utility Hub.
One small `.exe`, no administrator rights, no network access, nothing saved.

## What it does
- **Text or web address**, **Wi-Fi network** (`WIFI:T:WPA;S:...;P:...;H:false;;`), **Contact** (vCard 3.0 or MECARD), **Email** (`mailto:` with optional subject and message) and **Phone number** (`tel:`).
- Error correction Low, Medium, Quartile or High (about 7%, 15%, 25%, 30% of the code can be damaged and still be read).
- Live preview, image size slider (1 to 64 pixels per square), **Save PNG**, **Save SVG**, **Copy image**.
- Images are black on white with the 4-module quiet zone the standard asks for. PNGs use whole pixels per module, with no smoothing.
- **Wi-Fi:** the password is stored in the code in readable form, and the app says so on screen and after saving. The app never saves it.

## How it works
- The encoder is written for this project (`source/Core/QrEncoder.cs`, `ReedSolomon.cs`), following ISO/IEC 18004: mode choice (numeric, alphanumeric, UTF-8 bytes), the smallest version that fits, Reed-Solomon over GF(256) (0x11D), block interleaving, the zig-zag placement, all 8 masks scored with the four penalty rules, BCH-coded format and version information.
- The whole text uses one mode. The standard also allows switching modes inside a code; this saves a few modules in rare mixed texts and is not done.
- Escaping: Wi-Fi escapes `\ ; , : "`; MECARD escapes `\ ; , :`; vCard escapes `\ ; ,` and line breaks; email subject and message are percent-encoded as UTF-8.
- Limits: 7089 digits, 4296 capitals/digits, or 2953 bytes at level Low; 1273 bytes at level High.

## Build and test
```powershell
cd source; dotnet build -c Release       # bin\Release\net48\QrCodeGenerator.exe
cd ..\tests; dotnet run -c Release       # 29 tests, no packages
```
Screenshots: `WUH_SAMPLE=1` shows https://example.com, `WUH_SAMPLE=wifi` shows a made-up network "Example-Guest".

## Limits
- Codes were checked with a decoder written for the tests, not yet with a phone or scanner app (see `docs/TESTING.md`).
- Some phones treat a Wi-Fi network name or password made only of hexadecimal digits as raw hex unless it is wrapped in quotes. This app does not add the quotes.

## Download and verify
- Download `QrCodeGenerator.exe` and `SHA256.txt` from the [latest release](https://github.com/tt3214/QrCodeGenerator/releases/latest).
- Check the file before running it: `(Get-FileHash .\QrCodeGenerator.exe -Algorithm SHA256).Hash` must equal the value in `SHA256.txt`.
- Or build it yourself from this source with the .NET SDK: `dotnet build source -c Release`, and run the tests with `dotnet run -c Release --project tests`.
- The exe is not code-signed yet, so Windows SmartScreen may warn on first run.

## Repository layout
- `source/`: the app. `tests/`: dependency-free test runner. `docs/`: testing notes. `assets/`: icon and screenshots.
- `shared/`: the window, theme and button code that every NeatExe tool compiles into its exe (an identical copy is in each tool's repository).

## More free Windows tools
Part of **[NeatExe](https://neatexe.com)**, a collection of free, portable Windows tools. See the [full list of tools](https://github.com/tt3214/windows-utility-hub), each open source with checksummed releases.

Tool page with download and checksum: https://neatexe.com/tools/qr-code-generator

## Licence
[MIT](LICENSE).
