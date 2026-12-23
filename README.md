<p align="center">
  <img src="docs/images/header.png" alt="Xyron PC Optimizer: the Boost and Health check pages next to the name of the app" width="100%">
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-Apache--2.0-D2B06A?style=flat-square&labelColor=1B1B1E" alt="License: Apache 2.0"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-D2B06A?style=flat-square&labelColor=1B1B1E" alt="Windows 10 and 11, 64-bit">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-D2B06A?style=flat-square&labelColor=1B1B1E" alt=".NET Framework 4.8">
</p>

**Xyron PC Optimizer** puts 142 Windows settings, cleanup, startup control, app removal and a health check into one small program. Every setting explains what it does and what it can break. Before anything is written, the old value is saved, so **Undo** gives you back exactly what you had instead of a guessed default.

It is a single `.exe` of about 0.7 MB. There is nothing to install, no account, no background service and no network code.

[Download](../../releases/latest) · [Features](#features) · [How it works](#how-it-works) · [Project files](#project-files) · [Build it yourself](#build-it-yourself) · [Licence](#licence)

## Why use it

| Common problem with tweak tools | What this app does |
| --- | --- |
| You cannot tell what a switch really changes | The info button shows the effect, the side effect, the Windows version, the saved old value and the exact registry path |
| "Restore defaults" is not the state you had | Old values are recorded before the first write and restored one by one |
| Speed is bought by turning protection off | Defender, SmartScreen, UAC, the firewall, BitLocker and the Windows Update services are locked in the code |
| One failed step leaves the PC half changed | A setting is applied completely or rolled back |
| Cleaners delete too much | Only known cache folders are cleaned, links are never followed and passwords are never listed |
| You have to trust it blindly | `--dry-run` lets you press every button while nothing is written |

## Features

### Settings with an explanation

<img src="docs/images/privacy.png" alt="Privacy page: a list of settings with an info button, importance, state, and Apply and Undo buttons" width="100%">

Select several settings and apply them together, or change one at a time. The app reads the current state from Windows, so a setting that was already made elsewhere is shown as applied. 16 settings are marked **Very important** and are collected on a page of their own.

<img src="docs/images/info.png" alt="Info window of the setting Hardware-accelerated GPU scheduling, with effect, side effect, restart note, Windows version and registry path" width="394">

| Category | Settings | Examples |
| --- | ---: | --- |
| Privacy | 25 | Advertising ID, diagnostic data, Recall |
| File Explorer | 21 | File extensions, classic right-click menu |
| Taskbar and Start | 20 | Web search, Widgets, Copilot |
| Gaming and graphics | 16 | Game Mode, background recording, HAGS |
| Performance | 12 | Animations, background apps, Storage Sense |
| Power | 12 | Power plan, Fast Startup, hibernation |
| Look and sound | 9 | Dark theme, transparency, system sounds |
| Mouse and keyboard | 9 | Mouse acceleration, Sticky Keys |
| Services | 8 | Telemetry, maps, fax, Xbox |
| Network | 5 | Update sharing, Wake-on-LAN |
| Updates | 5 | Temporary pause, driver updates |

### Boost

<img src="docs/images/boost.png" alt="Boost page: memory use, temporary files, the Boost button and a list of running apps" width="100%">

One button gives unused memory of background programs back to Windows and deletes old temporary files. Below it you see which programs use the most memory and can close them. A small bar for the desktop shows the load and keeps Boost one click away:

<img src="docs/images/desktop-bar.png" alt="Desktop bar with memory and processor load, Boost and shortcuts" width="464">

### Panel next to the clock

<img src="docs/images/tray.png" alt="Small panel with memory use, the Boost button and a list of background programs that can be closed" width="336">

The app adds an icon to the hidden icons of the taskbar. A click opens this panel: boost, close background programs or jump to a page. When you close the main window, the app keeps running there. **Exit** ends it, and **Settings and about** has a switch to turn the icon off.

### Health check

<img src="docs/images/health.png" alt="Health check page: four things to look at, followed by the checks that are fine" width="100%">

Looks at virus protection, firewall, updates, pending restarts, System Restore, disk space and health, devices, battery, memory, temporary files and startup programs. It only reads. **Open** takes you to the page where you can act.

### Cleanup and duplicate files

| Cleanup | Duplicate files |
| --- | --- |
| <img src="docs/images/clean.png" alt="Cleanup page with the size of each cache"> | <img src="docs/images/duplicates.png" alt="Duplicate files page with three groups of equal files"> |
| Scan first, then choose. Browser caches are listed, but saved passwords, cookies and history are not touched. | Finds files with the same content, whatever they are called. Extra copies go to the Recycle Bin. |

### Startup, apps, pop-ups and tools

| Startup | Apps |
| --- | --- |
| <img src="docs/images/startup.png" alt="Startup page with a switch for each program"> | <img src="docs/images/apps.png" alt="Apps page sorted by size"> |
| Switches programs off without deleting them, the same way Task Manager does. | Removes desktop programs with their own uninstaller, and Store apps. |

| Pop-ups | Tools |
| --- | --- |
| <img src="docs/images/popups.png" alt="Pop-ups page with a switch for each program that sends notifications"> | <img src="docs/images/tools.png" alt="Tools page with groups of shortcuts"> |
| Mutes notifications per program. Security messages are locked. | 124 entries: system repair, virus scan, restore points, large files, a setup answer file and official download pages. |

### History and undo

<img src="docs/images/history.png" alt="History page: each changed setting with its registry values before and after" width="100%">

Every change made to a setting is listed with its old and new value. Undo one setting or all of them, today or months later.

The interface is available in **English, Turkish and Russian**.

> [!NOTE]
> The screenshots show the real interface filled with sample data. No real PC or person is shown.

## How it works

### Apply and undo

<img src="docs/images/apply-undo.svg" alt="Diagram: Apply checks, reads, saves and writes, and rolls back if a write fails. Undo loads the record, restores the old values and removes the record." width="100%">

A setting is a list of small items: a registry value, a single bit, a service start type or a power option. The engine reads all of them first. If one cannot be read, it stops before changing anything. The record is written to a temporary file, flushed to disk and then swapped in, and the previous version stays as a second copy. The code is in [`Engine.cs`](src/Core/Engine.cs).

### Safety guard

<img src="docs/images/safety-guard.svg" alt="Diagram: every change passes SafetyGuard, which checks protected registry paths, an exact list for Windows Update and an allow list for services" width="100%">

The guard sits between the engine and Windows, so a mistake in the settings list cannot reach a protected key. It also covers dry-run and the tests. The code is in [`SafetyGuard.cs`](src/Core/SafetyGuard.cs).

### Safe deletion

<img src="docs/images/safe-delete.svg" alt="Diagram: known folder, old enough, open without following links, ask Windows for the real path, then delete through the same handle or skip" width="100%">

The app runs with administrator rights, so a cleaner must not be tricked into deleting the wrong file. It opens the file, asks Windows where that file really is, and deletes it through the same handle. The code is in [`Cleaner.cs`](src/Modules/Cleaner.cs).

### Duplicate finder

<img src="docs/images/duplicate-finder.svg" alt="Diagram: files are narrowed down by size, by the first 64 KB and by the whole content before extra copies can be moved to the Recycle Bin" width="100%">

Reading every file completely would take far too long. Each step removes the files that cannot be equal, so only likely copies are read to the end. The code is in [`Files.cs`](src/Modules/Files.cs).

### Boost in detail

<img src="docs/images/boost.svg" alt="Diagram: Boost starts by hand or automatically, trims unused memory of background programs, deletes old temporary files and reports the result" width="100%">

### Architecture

<img src="docs/images/architecture.svg" alt="Diagram: the interface uses the catalogue, engine and modules, which reach Windows through guarded interfaces with a live, a dry-run and a test version" width="100%">

## Get started

1. Download `Xyron.PC.Optimizer.exe` from [Releases](../../releases/latest) and start it. Windows asks for administrator rights, because many settings apply to the whole PC.
2. Create a restore point under **Tools**. Undo covers the settings of this app, a restore point covers the rest.
3. Open **Very important**, read the info of each entry and apply what you want.
4. Restart if the app asks for it.

The program is not signed with a paid certificate, so SmartScreen may show a warning on the first start. You can [build it yourself](#build-it-yourself) instead of trusting the download.

**Requirements:** 64-bit Windows 10 or 11 with .NET Framework 4.8, which is part of Windows since Windows 10 version 1903. Settings that do not fit your Windows version cannot be applied.

| Switch | Effect |
| --- | --- |
| `--dry-run` | Everything can be clicked, nothing is written |
| `--lang en` | Start in `en`, `tr` or `ru` |
| `--page <name>` | Open a page directly, such as `clean` or `health` |
| `--fake-build 26100` | Together with `--dry-run`: behave as on another Windows build |

## What to expect

- **No promised FPS.** The settings remove background work, delays and distractions. How much you notice depends on your PC.
- **Memory gains are temporary.** Windows fills free memory again, and that is normal.
- **Not everything can be undone.** Deleted cache files and uninstalled programs do not come back. The app says so before it starts.
- **Some settings have a price.** Full clock speeds use more power, for example. The info button names it.
- **Tested in simulation.** All settings are applied and undone against a simulated Windows 10 and 11. They have not been tried one by one on every real Windows build.

## Project files

```text
Xyron-PC-Optimizer
├─ src
│  ├─ Core        engine, backup records, safety guard, access to Windows
│  ├─ Catalog     the 142 settings, written as data
│  ├─ Modules     cleanup, startup, apps, health check, files, tools
│  └─ UI          WPF pages, texts in three languages, animations
├─ tests          39 tests and the simulated Windows they run on
├─ assets         icon and application manifest
├─ docs/images    pictures of this page
├─ licenses       licence of the scripts this project is based on
├─ build.ps1      compiles and tests everything
├─ LICENSE        Apache License 2.0
└─ NOTICE         copyright and origin
```

<details>
<summary><strong>What each source file does</strong></summary>

| File | Purpose |
| --- | --- |
| **`src/Core`** | |
| [`Atoms.cs`](src/Core/Atoms.cs) | The smallest changes: a value, a bit, a service, a power option |
| [`Engine.cs`](src/Core/Engine.cs) | State, apply, rollback, undo and the backup records |
| [`SafetyGuard.cs`](src/Core/SafetyGuard.cs) | Decides what may never be changed |
| [`Registry.cs`](src/Core/Registry.cs), [`Sys.cs`](src/Core/Sys.cs) | Interfaces to Windows and the dry-run layer |
| [`Real.cs`](src/Core/Real.cs) | The live versions of these interfaces |
| [`Host.cs`](src/Core/Host.cs) | Puts the parts together at start |
| **`src/Catalog`** | |
| [`Builder.cs`](src/Catalog/Builder.cs) | Short notation for describing a setting |
| [`TweaksShell.cs`](src/Catalog/TweaksShell.cs) | Look, taskbar, Start and File Explorer |
| [`TweaksSpeed.cs`](src/Catalog/TweaksSpeed.cs) | Performance, gaming and power |
| [`TweaksSystem.cs`](src/Catalog/TweaksSystem.cs) | Privacy, input, network, updates and services |
| **`src/Modules`** | |
| [`Cleaner.cs`](src/Modules/Cleaner.cs) | Finds and deletes cache and temporary files |
| [`Files.cs`](src/Modules/Files.cs) | Large files and duplicates |
| [`Background.cs`](src/Modules/Background.cs) | Running apps and memory |
| [`Health.cs`](src/Modules/Health.cs), [`Machine.cs`](src/Modules/Machine.cs) | Health check and system information |
| [`Startup.cs`](src/Modules/Startup.cs), [`Apps.cs`](src/Modules/Apps.cs), [`Notifications.cs`](src/Modules/Notifications.cs) | Startup, uninstall and pop-ups |
| [`Tools.cs`](src/Modules/Tools.cs), [`Unattend.cs`](src/Modules/Unattend.cs) | Tool list and the setup answer file |
| **`src/UI`** | |
| [`Main.xaml`](src/UI/Main.xaml), [`Mini.xaml`](src/UI/Mini.xaml), [`Tray.xaml`](src/UI/Tray.xaml), [`Styles.xaml`](src/UI/Styles.xaml) | Main window, desktop bar, tray panel and design |
| [`Tray.cs`](src/UI/Tray.cs) | Icon next to the clock and its panel |
| [`App.cs`](src/UI/App.cs), [`MainVM.cs`](src/UI/MainVM.cs), [`Care.cs`](src/UI/Care.cs), [`ViewModels.cs`](src/UI/ViewModels.cs) | Start of the program and the logic behind the pages |
| [`Loc.cs`](src/UI/Loc.cs), [`Motion.cs`](src/UI/Motion.cs) | Texts and animations |
| [`Shots.cs`](src/UI/Shots.cs), [`Showcase.cs`](src/UI/Showcase.cs) | Page checks and sample data, only in the preview build |

</details>

## Build it yourself

You need a .NET SDK. Only its C# compiler is used, there are no NuGet packages.

```powershell
.\build.ps1
```

The script runs the tests and writes `dist\Xyron PC Optimizer.exe`, plus `build\Preview.exe`, which has no code for writing settings and is safe to try.

| Option | Effect |
| --- | --- |
| `-TestsOnly` | Run only the tests |
| `-SkipTests` | Build without tests |
| `-SdkRoot <folder>` | Use a .NET SDK from another folder |

If PowerShell blocks the script, use `powershell -ExecutionPolicy Bypass -File build.ps1`.

## Contributing

Bug reports are most useful with your Windows build (`winver`), the name of the setting and what you expected. For a new setting, please add the texts in all three languages, name the side effect and run `.\build.ps1`. Changes that weaken a security feature are not accepted.

## Licence

Xyron PC Optimizer is released under the [Apache License 2.0](LICENSE). You may use, change and share it, also commercially, if you follow its terms, such as passing on the licence and the [NOTICE](NOTICE) file.

Many settings are based on the PowerShell scripts of **[FR33THY](https://www.youtube.com/fr33thy)**, published as the [Ultimate Windows Optimization Guide](https://github.com/FR33THYFR33THY/Ultimate-Windows-Optimization-Guide). Those parts stay under the [MIT License](licenses/FR33THY-MIT.txt), whose text is included unchanged.

This project is not affiliated with Microsoft or FR33THY. The software comes without warranty, see the licence for details.
