<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo/wipriss.svg">
    <img src="assets/logo/wipriss-dark.svg" alt="Wipriss" width="96">
  </picture>
</p>

<h1 align="center">Wipriss</h1>

<p align="center">
  <b>An island at the top of your Windows screen.<br>A dozen small utilities in one place.</b>
</p>

<p align="center">
  <a href="https://github.com/Deskezz-exe/Wipriss/releases/latest"><img src="https://img.shields.io/github/v/release/Deskezz-exe/Wipriss?style=flat-square&label=version&color=2f2f35" alt="Version"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-2f2f35?style=flat-square" alt="Windows 10 and 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-2f2f35?style=flat-square" alt="MIT"></a>
  <a href="https://github.com/Deskezz-exe/Wipriss/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/Deskezz-exe/Wipriss/ci.yml?style=flat-square&label=tests" alt="Tests"></a>
</p>

<h3 align="center">
  <a href="https://github.com/Deskezz-exe/Wipriss/releases/latest">⬇️ Download</a>
  &nbsp;·&nbsp;
  <a href="README.ru.md">🇷🇺 На русском</a>
</h3>

<p align="center">
  <img src="assets/readme/home.png" alt="The open Wipriss island: tasks, clock, timer, Claude Code and Codex" width="860">
</p>

It stays a small pill until you point at it. The interface is in Russian for now.

<p align="center">
  <img src="assets/readme/pill.png" alt="The closed island" width="620">
</p>

## What it can do

| | |
|---|---|
| 📸&nbsp;**Screenshots** | Area, whole screen, or a whole page with scrolling. Editor inside. <kbd>PrtSc</kbd> |
| 📊&nbsp;**Tables** | Open, search, edit and save XLSX and CSV without Excel. Also reads XLS, XLSB, ODS. |
| 🎙️&nbsp;**Voice&nbsp;typing** | Speak, and the text appears at the cursor. Works offline. |
| 📋&nbsp;**Clipboard** | The last 20 copies, pin the ones you need. Skips what password managers mark as secret. |
| 📝&nbsp;**Notes** | Write a thought down without leaving what you do. <kbd>Win</kbd>+<kbd>Alt</kbd>+<kbd>N</kbd> |
| ✅&nbsp;**Tasks&nbsp;and&nbsp;timer** | Always at hand on the home screen. |
| 🖼️&nbsp;**Image&nbsp;converter** | Format, size, file weight, background removal. |
| 🎵&nbsp;**Now&nbsp;playing** | What plays in any app, with controls. |
| 🤖&nbsp;**AI&nbsp;agents** | What Claude Code and Codex are doing and when they wait for you. |
| 🔌&nbsp;**Ports** | Which program holds a port, who started it, and a stop button. |
| 🧹&nbsp;**Cleaning** | Junk, programs and their leftovers. Deletes only what you confirmed. |
| 🔋&nbsp;**Load&nbsp;and&nbsp;battery** | CPU, GPU, memory, network, charge of mice and headphones. |

Every module has its own switch. What you turn off is not loaded.

<p align="center">
  <img src="assets/readme/table.png" alt="A table in Wipriss" width="860">
</p>

## Install

1. Download `Wipriss-Setup` from the [latest release](https://github.com/Deskezz-exe/Wipriss/releases/latest).
2. Run it. No admin rights, nothing else to install.
3. Point at the island at the top of the screen.

<details>
<summary><b>Windows says "Windows protected your PC". What now?</b></summary>
<br>

The installer is not signed yet, and Windows does not know new files. Press **More info**, then **Run anyway**.

You can check the file yourself: every release is built by GitHub Actions from this code and comes with a SHA-256 and a build attestation.

```powershell
gh attestation verify Wipriss-Setup-0.1.0.exe --repo Deskezz-exe/Wipriss
```

</details>

<details>
<summary><b>Install with one command</b></summary>
<br>

Downloads the same installer, checks its SHA-256 and opens it. Usually without the warning.

```powershell
irm https://raw.githubusercontent.com/Deskezz-exe/Wipriss/main/install.ps1 | iex
```

</details>

<details>
<summary><b>Updates, data, uninstall</b></summary>
<br>

- **Updates.** Once a day Wipriss asks GitHub for a new version (can be turned off) and installs it only when you say yes.
- **Data.** Everything is in `%USERPROFILE%\Wipriss`. Notes, clipboard and tasks are encrypted for your Windows account.
- **Uninstall.** Windows Settings → Apps. Wipriss removes its traces and asks about your notes; saved screenshots stay.
- **From a shortcut.** `Wipriss.exe --open clipboard` (or `ports`, `cleaner`) opens a module directly.

</details>

## Light and private

- **Light.** About 26 MB in Task Manager and 0.1% CPU at idle, measured on my PC. Heavy work runs in separate processes that exit when done.
- **No ads, no accounts, no telemetry.** Wipriss goes online only to check for updates and to download what you asked for.
- **Voice stays on your PC.** Speech is recognized locally, the microphone is on only while you record.
- **Open code.** How it protects you: [SECURITY.md](SECURITY.md).

## Please read before you use it

> [!WARNING]
> **I made Wipriss for myself, with the help of AI (Claude Code), and I am sharing it as it is.**
>
> - I give no guarantees and take no responsibility for anything: lost data, deleted files, broken settings or programs, or any other damage.
> - **You use it at your own risk.**
> - Be careful with cleaning, removing programs and stopping processes: read the list before you confirm.
> - Keep copies of what matters to you.
>
> The code is open, so you can look inside first. The legal text is in the [MIT license](LICENSE).

## Thanks

Wipriss would not exist without other people's work. Full list with license texts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

**Code we took**

| From | Author | What is used |
|---|---|---|
| [Filee](https://github.com/KnifeLemon/Filee) | Myeonggu Kim (KnifeLemon), MIT | Removal of a plain background, the Windows 11 Explorer menu and the script that builds it |
| [HaloBattery](https://github.com/HeyOkay/HaloBattery) | HaloBattery authors, MIT | How mice, keyboards and headsets report their charge, rewritten in C# |
| [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) | Microsoft, MIT | Line icons of the pill |

**Ideas we were inspired by**

| From | Author | Idea |
|---|---|---|
| [nabyscape](https://github.com/BillyNabil/nabyscape) | BillyNabil, MIT | The island itself: a dynamic-island dock for Windows |
| [Filee](https://github.com/KnifeLemon/Filee) | Myeonggu Kim (KnifeLemon), MIT | Drop files in and get them converted |
| [SuperDictate](https://github.com/shlgd/SuperDictate) | shlgd, MIT | Voice typing that runs on your own computer |
| [OpenScreen](https://github.com/getopenscreen/openscreen) | OpenScreen contributors, MIT | Screen recording (planned) |
| [ShareX](https://github.com/ShareX/ShareX), [BleachBit](https://github.com/bleachbit/bleachbit) | their contributors, GPL | Screenshots and cleaning. Ideas only, no code |

**Libraries and models**

| | Author |
|---|---|
| [.NET and WPF](https://github.com/dotnet/wpf) | Microsoft, .NET Foundation |
| [Magick.NET](https://github.com/dlemstra/Magick.NET) and [ImageMagick](https://imagemagick.org) | Dirk Lemstra, ImageMagick Studio |
| [ExcelDataReader](https://github.com/ExcelDataReader/ExcelDataReader), [ExcelNumberFormat](https://github.com/andersnm/ExcelNumberFormat) | ExcelDataReader contributors, andersnm |
| [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx), [ONNX Runtime](https://onnxruntime.ai) | k2-fsa, Microsoft |
| [GigaAM](https://github.com/salute-developers/GigaAM), [Moonshine](https://github.com/moonshine-ai/moonshine), [Whisper](https://github.com/openai/whisper) | Salute Developers, Useful Sensors, OpenAI |
| [Inno Setup](https://jrsoftware.org/isinfo.php), [Zig](https://ziglang.org) | Jordan Russell and Martijn Laan, Zig contributors |

Did I forget you? Write to me and I will add you.

## Contact

[Telegram](https://t.me/dessguides) · [Instagram](https://www.instagram.com/deskezz.exe) · [Report a problem](https://github.com/Deskezz-exe/Wipriss/issues)

<p align="center"><sub><a href="LICENSE">MIT</a> © 2026 Deskezz-exe</sub></p>
