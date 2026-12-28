<div align="center">

<img src="docs/images/icon.png" width="72" alt="">

# Control Deck

**Turn an old tablet or phone into a control panel for your Windows PC.**

[![Version](https://img.shields.io/github/v/release/valasofc/control-deck?label=version&color=f2b04e)](https://github.com/valasofc/control-deck/releases/latest)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011%20(64--bit)-2d7dd2)
[![MIT license](https://img.shields.io/badge/license-MIT-4caf7d)](LICENSE)

**English** · [فارسی](docs/README.fa.md) &lrm;·&lrm; [العربية](docs/README.ar.md) · [Türkçe](docs/README.tr.md) · [Deutsch](docs/README.de.md) · [Español](docs/README.es.md)

### [⬇ Download ControlDeckSetup.exe](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe)

<img src="docs/images/demo.gif" width="760" alt="The panel in use: apps, notes, tools, live charts, a game, themes and the big clock">

</div>

## The story

I had an old iPad that can go no further than iOS 9. New apps no longer run on it and it was practically unusable, but the screen and the touch were still good, and I always wanted to give it a use again.

So it became the control panel of my PC: it opens my apps, shows how busy the computer is, and reminds me of my notes. Because it had to run smoothly on a tablet that old, the panel is very light, and works just as well on other phones and tablets.

If you have an old tablet in a drawer, this is for you.

## What it does

| Page | |
|---|---|
| **Apps** | Open apps, folders, files, websites or a group of apps with one tap. 12, 16 or 20 per page. |
| **Side panel** | Clock, battery, CPU, GPU and memory, network speed, brightness, volume, screenshot and lock. You choose the blocks and their order. |
| **Notes** | Type on the PC with `Ctrl` + `Alt` + `N`, tick off on the device. Reminders ring on the device. |
| **Tools** | Focus timer, touchpad and keys, and text between the device and the PC. |
| **Files** | Send a PDF, photos or any file from the PC and open it on the device. |
| **System** | Live charts for processor, graphics card, memory and network. |
| **Manage** | See which apps use the most memory and close them. Sleep and Restart. |
| **Games** | Tic-tac-toe, 2048, Snake and Memory. They run on the device only. |
| **Claude** | Plan limits and tokens used by Claude Code. Off by default. |

Also: 12 themes, 10 clock faces, five calendars (Gregorian, Persian, Islamic, Hebrew, Buddhist), Persian or English dates and digits, warnings for low battery, heat and full memory, and export and import of your setup.

<table>
<tr><td width="50%"><img src="docs/images/notes.png" alt="Notes"></td><td width="50%"><img src="docs/images/tools.png" alt="Tools"></td></tr>
<tr><td width="50%"><img src="docs/images/system.png" alt="System"></td><td width="50%"><img src="docs/images/clock.png" alt="Big clock"></td></tr>
<tr><td width="50%"><img src="docs/images/games.png" alt="Games"></td><td width="50%"><img src="docs/images/program.png" alt="The program on the PC"></td></tr>
</table>

## Install

**You need** a 64-bit PC with Windows 10 or 11, and a device with a touch screen and a browser on the same network. Everything else is in the setup file; nothing is installed on the device.

1. Download [ControlDeckSetup.exe](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe) and run it.
2. The file is not digitally signed, so Windows may say *Windows protected your PC*. Choose **More info**, then **Run anyway**. You can compare the file's SHA-256 with the one on the [release page](https://github.com/valasofc/control-deck/releases/latest) first.
3. Leave **Let devices on my Wi-Fi connect** on. Windows asks once for approval, to add a firewall rule for your own network.
4. Scan the code in the program with your device, or type the address in its browser.
5. Enter the PIN shown in the program.
6. Make it look like an app:
   - **iPad and iPhone:** in Safari tap Share, then *Add to Home Screen*.
   - **Android:** in Chrome open the ⋮ menu, then *Add to Home screen*.

**Update:** run the newer setup file and choose **Update**. Your apps, notes and PIN are kept.

**Another PC:** use **Export** and **Import** on the General page. The PIN is not in the file.

**Remove:** use *Installed apps* in Windows Settings, or the General page.

## Safety

- **Home network only.** Devices from outside your local network are refused. Don't open the port on your router: the connection is plain `http`, not encrypted, so avoid it on public Wi-Fi too.
- **Anyone with your PIN can control the PC.** Keep a PIN of 6 or more digits. After 5 wrong tries, a device has to wait 5 minutes.
- **Your data stays with you.** Control Deck has no account, no advertising and no tracking. Notes and settings stay on your PC. The optional Claude page uses your own Claude Code sign-in.

## Good to know

- Tested on Windows 11 and an iPad with iOS 9.3.6. It is built to run on Windows 10 too, but has **not been tested there yet**; [tell me](https://github.com/valasofc/control-deck/issues) how it goes.
- GPU use and temperature need an NVIDIA card.
- Some separate monitors don't let Windows change their brightness; the slider is then hidden.

**The panel does not open?** Check that both are on the same network, that the program says *Panel is on*, and that its Connect page shows no firewall message. Guest Wi-Fi networks often block devices from each other.

## How light is it?

Measured on one Windows 11 laptop with version 1.2.3: about 59 MB of private memory after start for the program and its server together, and the page is about 32 KB to load. A helper of about 40 MB runs only while a device is using the panel and closes 3 minutes later.

## Build it yourself

You need 64-bit [Node.js](https://nodejs.org) 26 in its usual folder. The C# compiler is already part of Windows, and there are no packages to install.

```powershell
powershell -ExecutionPolicy Bypass -File app\package.ps1
```

This makes `ControlDeck.exe` and `ControlDeckSetup.exe`. The parts:

| | |
|---|---|
| `server.js` | The server, in plain Node.js |
| `public/` | The panel, written to run on Safari 9 |
| `app/` | The Windows program, the setup and the uninstaller, in C# and WPF |
| `claude-usage.js` | Adds up token counts for the Claude page |

What changed in each version is in the [changelog](CHANGELOG.md).

## License

[MIT](LICENSE) © 2026 Valas. Free to use, change and share, as long as the copyright notice stays.

The setup file also contains [Node.js](app/node-license.txt) and the font [Vazirmatn](https://github.com/rastikerdar/vazirmatn) by Saber Rastikerdar ([SIL Open Font License](app/vazirmatn-license.txt)), whose line position was changed for old versions of Safari. Product names and logos belong to their owners; this project is not connected to them.
