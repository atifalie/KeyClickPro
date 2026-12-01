# KeyClick Pro

A single-file Windows typing-sound app: **20 sound packs embedded inside one .exe**, with a live volume slider and system-tray controls. No install, no external sound folders — copy the exe anywhere and it just works.

Roman Urdu mein: ek hi `.exe` jis ke andar saare 20 sound packs hain, volume slider hai, aur tray icon se pack badla ja sakta hai.

## Features

- Global keyboard hook (press + release sounds, all key classes)
- 20 packs embedded as .NET resources (16-bit mono 44.1 kHz WAV clips)
- Tray menu: enable/disable, pack picker, volume slider (0–100%), start with Windows, exit
- Randomized press variants for natural variation
- Settings persist in `%APPDATA%\KeyClickPro\settings.json`
- `--test` mode prints a self-check to `%TEMP%\keyclickpro-test.txt`
- No third-party runtime dependencies; built with the Windows C# 5 compiler

## Packs (20)

`akko-fun-60`, `apex-pro-tkl`, `aula-f75`, `bubble-pop`, `calm-drops`, `cherry-mx-blue`, `cherry-mx-brown`, `cherry-mx-red`, `clicky`, `deep-thock`, `fortnite-keyboard`, `huntsman-v3-pro`, `keychron-q3`, `membrane-laptop`, `mk2-blue-switch`, `rainy75-creamy`, `real-laptop`, `retro-beep`, `stealth-quiet`, `typewriter`

## Usage

1. Run `KeyClickPro.exe` (or build it with `build.ps1`).
2. Right-click the tray icon (bottom-right of taskbar) → **Sound pack** to switch.
3. Use the **Volume** slider for live 0–100% control.
4. Double-click the tray icon toggles sound on/off.

Settings are saved automatically to `%APPDATA%\KeyClickPro\settings.json`.

## Repository layout

```
src/KeyClickPro.cs     main app (C# 5, .NET Framework 4)
src/MakeRes.cs         resource packer (sounds/ -> packs.resources)
sounds/<pack>/         config.json + WAV clips (340 files total)
build.ps1              full build + smoke test
```

## Build from source

Windows with .NET Framework 4 installed:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The exe is written to `build\KeyClickPro.exe`. To rebuild with different packs, replace/add folders under `sounds/` (each needs `config.json` plus WAV clips, 16-bit mono 44.1 kHz).

## Notes on sound-pack licenses

This repository is **private** on purpose. Several community packs came from the Mechvibes library with "personal use only" terms — do not make the repo public or redistribute those packs without the rights holders' permission. See [LICENSES.md](LICENSES.md) for details.
