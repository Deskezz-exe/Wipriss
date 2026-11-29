<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo/wipriss.svg">
    <img src="assets/logo/wipriss-dark.svg" alt="Wipriss logo" width="120">
  </picture>
</p>

<h1 align="center">Wipriss</h1>

<p align="center">One tiny, fast island at the top of your Windows screen with the everyday tools you need.</p>

<p align="center">
  <a href="https://github.com/Deskezz-exe/Wipriss/releases/latest"><b>Download for Windows 10 and 11</b></a>
</p>

## Install

**One file.** Take `Wipriss-Setup-x.y.z.exe` from the [latest release](https://github.com/Deskezz-exe/Wipriss/releases/latest) and run it. No admin rights, nothing else to install: .NET is inside.

The installer is not signed yet, so Windows may show "Windows protected your PC". Press **More info**, then **Run anyway**. Every release is built by GitHub Actions from this source and comes with a SHA-256 and a build attestation, so you can check it yourself.

**Or one command.** It downloads the same installer, checks its SHA-256 and opens it (PowerShell):

```powershell
irm https://raw.githubusercontent.com/Deskezz-exe/Wipriss/main/install.ps1 | iex
```

**Updates.** Wipriss asks GitHub once a day whether there is a new version (you can turn this off) and installs it only when you say yes. The file is checked by SHA-256 before it runs.

**Uninstall** in Windows Settings like any other program. It takes itself out of autostart, Explorer's menu and the agents' settings, and asks whether to delete your notes and settings too.

Windows only for now.

## Why

I got tired of installing a dozen separate utilities, so I'm building one place for the tools I use every day. I made it for myself and I'm sharing it with anyone who finds it useful.

Wipriss is built with the help of AI (Claude Code).

## Principles

- **Fast and light.** Uses almost no memory and 0% CPU when idle, so it runs fine on weak PCs. Heavy work runs in separate processes that exit when done.
- **Private.** No telemetry, no accounts. Your data stays on your PC and is encrypted. See [SECURITY.md](SECURITY.md).
- **Modular.** Turn any module off and it isn't loaded at all. New modules plug in without touching the core.

## Modules

| Module | What it does | Status |
|---|---|---|
| Home screen | To-do list, timer, now playing (any app), what Claude Code and Codex are doing, and Claude's 5-hour and weekly usage limits. | ✅ ready |
| Notes | Quick notes that survive crashes and reboots. Encrypted on disk. | ✅ ready |
| Clipboard history | Last 20 copies with pinning, skips password-manager content. Encrypted on disk. | ✅ ready |
| Ports | The ports your own programs and agents opened, as `localhost:5173 · project · who started it` (you, Claude Code, Codex), with a stop button for the whole process tree. Windows and services never show up. Anything odd (Notepad holding a port, an unsigned file from Temp, a fake `svchost.exe`, a link to a mining pool) goes on top with plain reasons. | ✅ ready |
| Screenshots | PrtSc freezes the screen: drag an area or click a window, take the whole screen, or scroll: the page scrolls by itself and is glued into one tall picture. The shot goes straight to the clipboard and never into clipboard history; a small card offers an editor (pen, marker, arrow, frame, blur for private details, crop, size). Nothing is written to disk unless you press Save. | ✅ ready |
| Image converter | Format, size, target file size, background removal. Drop pictures on the island or use Explorer's menu. | ✅ ready |
| Tables | XLSX, XLS, ODS, CSV and TSV in their own dark window: search, sort, edit, formatting. Opens from Explorer's menu. | ✅ ready |
| Voice typing | Press a key, speak, the text appears at the cursor. Runs fully offline. | ✅ ready |
| Cleaner | Junk and leftovers of uninstalled programs, with colors and reasons; nothing is deleted without your confirmation. | ✅ ready |

Tip: `Wipriss.exe --open clipboard` (or `ports`, `cleaner`) opens a module directly. Put it in a shortcut with a hotkey for one-key access.

## One folder

Everything Wipriss keeps is in one place, `%USERPROFILE%\Wipriss` by default (you can move it in settings):

- `Скриншоты` (screenshots): only the ones you saved;
- `Служебное` (internal): notes, clipboard history, to-do list and settings, encrypted with Windows DPAPI.

## Thanks

Wipriss stands on the shoulders of these open-source projects. Their ideas shaped it. Any code taken from them keeps its original copyright and license and is listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

- [nabyscape](https://github.com/BillyNabil/nabyscape) by BillyNabil: a dynamic-island dock for Windows (MIT).
- [Filee](https://github.com/KnifeLemon/Filee) by Myeonggu Kim (KnifeLemon): a drag-and-drop file converter (MIT).
- [OpenScreen](https://github.com/getopenscreen/openscreen) by the OpenScreen contributors: screen recording and demo editing (MIT).
- [SuperDictate](https://github.com/shlgd/SuperDictate) by shlgd: local voice dictation for macOS (MIT).

## License

[MIT](LICENSE). Provided "as is", without warranty. Always review what the cleaner shows before deleting anything.
