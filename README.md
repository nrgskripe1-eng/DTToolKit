<div align="center">

<img src="docs/images/banner.svg" width="100%" alt="DTToolKit">

**The control panel for DTOS: tweaks, apps, power plans, and repairs in one place**

Dynamic Tweaks project · [Support website](https://dynamictweaks.netlify.app/)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-0078D4)](#-requirements)
[![License](https://img.shields.io/badge/license-GPL--3.0-A42E2B?logo=gnu&logoColor=white)](LICENSE)
[![Discord](https://img.shields.io/discord/1395215998646489211?color=5865F2&logo=discord&logoColor=white&label=Discord)](https://dynamictweaks.netlify.app/)

[Features](#-features) · [Undo](#-undo) · [Download](#-download) · [Build from source](#-build-from-source) · [Community](#-community)

**English** · [ไทย](docs/README.th.md) · [العربية](docs/README.ar.md) · [Deutsch](docs/README.de.md) · [Español](docs/README.es.md) · [Français](docs/README.fr.md) · [日本語](docs/README.ja.md) · [한국어](docs/README.ko.md) · [Português (Brasil)](docs/README.pt-BR.md) · [Português (Portugal)](docs/README.pt-PT.md) · [Русский](docs/README.ru.md) · [Svenska](docs/README.sv.md) · [Türkçe](docs/README.tr.md) · [Tiếng Việt](docs/README.vi.md) · [简体中文](docs/README.zh-CN.md)

</div>

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/screenshots/home-en-dark.webp"><img src="docs/images/screenshots/home-en-light.webp" width="100%" alt="DTToolKit Home page with the grouped menu, link tiles, PC status, and recently changed tweaks"></picture>

<br>

DTToolKit is Dynamic Tweaks' Windows configuration app. It brings system information, Windows settings, and desktop tools into one workspace.

## ✨ Features

<table>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/tweaks-en-dark.svg"><img src="docs/images/features/tweaks-en-light.svg" width="100%" alt="Turning tweaks on and off"></picture><br><b>Tweaks</b><br>Adjust performance, network, privacy, and interface settings. Each one explains what it does.</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/history-en-dark.svg"><img src="docs/images/features/history-en-light.svg" width="100%" alt="Undoing a tweak from the history"></picture><br><b>Tweak history</b><br>See what you changed and when, then undo one change or restore the original value.</td>
</tr>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/installer-en-dark.svg"><img src="docs/images/features/installer-en-light.svg" width="100%" alt="Searching for an app and installing it"></picture><br><b>Installer</b><br>Install apps one by one or as a queue. Packages come from the WinGet catalog.</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/power-plans-en-dark.svg"><img src="docs/images/features/power-plans-en-light.svg" width="100%" alt="Switching the active power plan"></picture><br><b>Power plans</b><br>Import, edit, compare, and activate Windows power plans, with a way back to the previous one.</td>
</tr>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/gpu-en-dark.svg"><img src="docs/images/features/gpu-en-light.svg" width="100%" alt="Downloading a driver and unchecking parts of it"></picture><br><b>Graphics drivers</b><br>Download NVIDIA and AMD drivers, trim the package before installing, or remove leftovers.</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/display-en-dark.svg"><img src="docs/images/features/display-en-light.svg" width="100%" alt="Dragging a monitor and changing the refresh rate"></picture><br><b>Display</b><br>Arrange monitors and set scale, resolution, refresh rate, orientation, and HDR.</td>
</tr>
<tr>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/attention-en-dark.svg"><img src="docs/images/features/attention-en-light.svg" width="100%" alt="Checking drivers and finding a missing one"></picture><br><b>Needs attention</b><br>Checks drivers, disk space, restore points, the Windows clock, and app updates. Many items have a button that fixes them.</td>
<td width="50%" valign="top"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/features/cleaner-en-dark.svg"><img src="docs/images/features/cleaner-en-light.svg" width="100%" alt="Scanning a drive and cleaning the selected files"></picture><br><b>Drives Cleaner</b><br>Finds temporary files, caches, and leftovers, and maps what is using space.</td>
</tr>
</table>

<table>
<tr>
<td width="50%" valign="top"><b>Uninstaller</b><br>Removes several desktop and Store apps in one go.</td>
<td width="50%" valign="top"><b>Games</b><br>Lists Steam, Epic, and GOG games, plus any you add yourself.</td>
</tr>
<tr>
<td width="50%" valign="top"><b>Audio mixer</b><br>Sets the volume of each app, remembers it, and switches the output device.</td>
<td width="50%" valign="top"><b>Specs</b><br>Shows your hardware and Windows version, with live CPU usage.</td>
</tr>
<tr>
<td width="50%" valign="top"><b>Security</b><br>Controls Defender, core isolation, mitigations, and UAC.</td>
<td width="50%" valign="top"><b>Appearance</b><br>Light and dark themes, an optional winter theme, and 15 interface languages. Some are only partly translated.</td>
</tr>
</table>

<sub>Screenshots show the current <code>main</code> branch. Some parts, such as the grouped menu and tweak history, are not in release 1.8. The animations use sample data.</sub>

## ⏪ Undo

Before a tweak changes a registry value or a Windows service, DTToolKit records its current state on your PC. From **Home** or **Restoration** you can then:

- **Undo** a change to return to the state just before it.
- **Restore original** to return to the state before DTToolKit first changed that tweak. If DTOS had already set a value, that value comes back.

Tweaks that change boot settings or run external commands cannot be undone this way yet. Create a restore point before changing those.

## 📦 Download

Get project information and support from the [Dynamic Tweaks website](https://dynamictweaks.netlify.app/).

> [!IMPORTANT]
> Only download DTToolKit from this repository or the official Discord. We are not responsible for modified or repackaged copies.

## 💻 Requirements

- DTOS, the supported Dynamic Tweaks Windows environment
- Windows 10 version 2004 (build 19041) or later, or Windows 11
- A 64-bit PC and administrator rights

## 🔧 Build from source

1. Install [Visual Studio 2022](https://visualstudio.microsoft.com/vs/) with the **.NET desktop development** workload and the **Windows App SDK** components.
2. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
3. Open `DTToolKit.sln`, choose the `DTToolKit` startup project and the **x64** platform, then run it.

To publish a release build and create the installer, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) and run:

```powershell
.\build-installer.ps1
```

Add `-SkipInstaller` to publish only, or `-SkipBuild` to reuse an existing publish output.

## 💬 Community

Support: [Dynamic Tweaks](https://dynamictweaks.netlify.app/)

For support and project updates, visit the Dynamic Tweaks website. A project-owned source repository and release feed have not been configured yet.

> [!TIP]
> Want to contribute? Comment on an issue before you start, so we can assign it to you and avoid duplicate work.


## 🙏 Credits

| Project | Used for |
| --- | --- |
| [WinUI 3 Gallery](https://apps.microsoft.com/detail/9P3JFPWWDZRC) | Home page tile gallery and related UI patterns |
| [Windows Community Toolkit](https://github.com/CommunityToolkit/Windows) | Settings cards, expanders, animations, and MVVM helpers |
| [Atlas Toolbox](https://github.com/Atlas-OS/atlas-toolbox) | Early base structure |
| [Ameliorated Privacy+ Settings](https://github.com/Ameliorated-LLC/ame-settings-cli) | Customization settings ideas |
| [Ameliorated App Fetch](https://github.com/Ameliorated-LLC/appfetch) | Installer catalog approach |
| [Roomy](https://github.com/krezio/roomy) | Drives Cleaner engine and cleanup UX foundation (MIT) |
| [SteamTrayWebHelper](https://github.com/NobbyBollocks/SteamTrayWebHelper) | Steam WebHelper toggle (GPL-3.0) |
| [Argus](https://github.com/Ray-lea/Argus) | Inspiration for the README layout and animated previews |

Portable tools under `DTToolKit/Assets`, such as CrystalDiskMark and 7-Zip, keep their own licenses. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [LICENSE-MIT.md](LICENSE-MIT.md).

## ⭐ Star history

  <picture>
  </picture>
</a>

## 📄 License

DTToolKit is free software under the [GNU General Public License v3.0](LICENSE).

<div align="center">
<br>
<sub>DTToolKit · Control panel for DTOS · Made by Mika and contributors</sub>
</div>
