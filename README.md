<div align="center">
  <img src="assets/logo.svg" alt="VeSCU Logo" width="112" height="112" />

  ## VeSCU - Versatile Screen Capture Utility

  [![Release](https://img.shields.io/github/v/release/AsjerS/VeSCU?style=flat-square)](https://github.com/AsjerS/VeSCU/releases)
  [![License](https://img.shields.io/github/license/AsjerS/VeSCU?style=flat-square)](LICENSE)
  [![Platform](https://img.shields.io/badge/platform-Windows%2011-0078D4?style=flat-square)](https://github.com/AsjerS/VeSCU/releases)
  [![Runtime](https://img.shields.io/badge/runtime-.NET%2011.0-512BD4?style=flat-square)](https://dotnet.microsoft.com/download/dotnet/11.0)
</div>

A lightweight Windows 11 tray utility to capture full-screen screenshots into organised folders, using any format you want, without disruptions.

## Installation

Download a release from [**here**](https://github.com/AsjerS/VeSCU/releases/latest) and install it.

It's also available on WinGet:

```
winget install AsjerS.VeSCU
```

## Quick Start

1. Open VeSCU; the `Encoder Configurator` should open, from which you can choose your preferred format, and save it.
2. VeSCU now lives in your system tray (near your clock on the taskbar).
3. Press `Ctrl + Alt + PrintScreen` to save a screenshot to `C:\Users\YourName\Pictures\Screenshots`.
4. Right-click the tray icon at any time to manage the app.

## Screenshots

| Tray icon menu | Encoder Configurator screen |
| --- | --- |
| <img src="assets/screenshot-tray.webp" alt="Screenshot of the tray icon menu" /> | <img src="assets/screenshot-encoder.webp" alt="Screenshot of the encoder selection menu" /> |

## Features

- Made to be undisruptive: taking a screenshot does not shift focus, and works with lower CPU priority than your apps and games.
- Only connects to the internet when you prompt it to; used to autonomously download+install encoders.
- Doesn't perform any unnecessary disk writes.
- Out-of-the-box support for JPEG XL, AVIF, WebP, PNG and JPEG.
  - And with a custom configuration, it can stream pixels to any encoder executable you have that supports stdin.

## Configuration

To customise things like the hotkey, save folder, clipboard copying, or custom encoders, a config file is used. To open it, right-click the tray icon and select `Open Config File`, or double-click the icon for quick access.

> [!NOTE]
> Any time you make changes, make sure to save the config file and press `Reload Config` (or middle-click the tray icon) for your changes to apply.

Below is the default config with some explanations:

```toml
ConfigVersion_DoNotModify = 2

[Hotkey]
# uses https://learn.microsoft.com/dotnet/api/system.windows.forms.keys
# e.g. "F12", "Insert", "E", "VolumeDown", "D2" ('2' key), "S"
Key = "PrintScreen"
Ctrl = true
Alt = true
Shift = false
Win = false
# the final hotkey results in: Ctrl+Alt+PrintScreen

[Saving]
# directory to which screenshots should be saved
# this default means C:\Users\YourName\Pictures\Screenshots
Directory = "%USERPROFILE%\\Pictures\\Screenshots"
# base filename of the screenshots
Filename = "Screenshot_{yyyy}-{MM}-{dd}_{HH}-{mm}-{ss}"
# whether to also copy captured screenshots to the clipboard
CopyToClipboard = false
# stuff in curly braces {} can get translated to the current time/date,
# for both Directory and Filename

[Encoder] # can be configured with the Encoder Configurator screen
# the path to the program used to encode the final image
# values that can be auto downloaded are:
# 'avifenc.exe', 'cjpeg.exe', 'cjxl.exe', 'cwebp.exe', 'oxipng.exe'
# but any path to any program that supports stdin can work too
Path = "cwebp.exe"
# the arguments passed to the encoder,
# with {Output} being translated to the final screenshot location
Arguments = "-q 90 -m 6 -o {Output} -- -"
# the format in which pixels should be delivered to the encoder through stdin
# valid values are: 'Ppm', 'Png'
# note: this is only an internal format, and will not be saved to disk
InputFormat = "Png"
# the extension to append to screenshot files
Extension = ".webp"
```

Here's another example, the config I personally use:

```toml
ConfigVersion_DoNotModify = 2

[Hotkey]
Key = "F2"
Ctrl = true
Alt = false
Shift = false
Win = false
# results in: Ctrl+F2
# a bit more dangerous for conflicts with other apps, but easier to reach

[Saving]
# everything sorted per year and month
Directory = "%USERPROFILE%\\Pictures\\VeSCU\\{yyyy}\\{MM}"
# and a bit of a shorter file name
Filename = "{dd}T{HH}-{mm}-{ss}"
# so my screenshots get saved like C:\Users\asjer\Pictures\VeSCU\2026\12\11T17-36-45.jxl
CopyToClipboard = true

[Encoder]
# this just came from the Encoder Configurator screen
Path = "cjxl.exe"
Arguments = "-d 0 - {Output}"
InputFormat = "Ppm"
Extension = ".jxl"
```

## How it works

1. When the program starts up, it checks if the configuration file is valid (not missing keys), and if it isn't, it auto repairs.
2. If the configuration is unusable (unwritable paths or missing encoders), it gives an error and prompts to either close the app or to open the config file to fix it. In the case of a missing encoder it first prompts to auto download the encoder.
3. It binds the hotkey in Windows and makes the tray icon.
4. When the hotkey is pressed or a screen capture is manually initiated, it reads all pixels from the primary screen as a bitmap, hands that bitmap to an intermediary encoder to convert it to a format like PPM/PNG, and streams that into the stdin of the encoder set in the config.
