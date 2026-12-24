<p align="center"><img src="docs/images/banner.png" alt="PromptGlass: a glass card on the desktop turns the rough prompt 'make me a website for my dog walking business' into a detailed one"></p>

<p align="center">
  <a href="../../releases/latest/download/PromptGlass-Setup.exe"><b>Download for Windows</b></a>
  &nbsp;·&nbsp; <a href="#install">Install guide</a>
  &nbsp;·&nbsp; <a href="#common-problems">Help</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-11%20%7C%2010-4A7BFF" alt="Windows 11 and 10">
  <img src="https://img.shields.io/badge/needs-Claude%20Code-6A48EC" alt="Needs Claude Code">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-1FA9C9" alt="MIT license"></a>
</p>

PromptGlass is a small Windows app that turns a rough prompt into a great one. Press **Ctrl+Alt+P** in any program, type what you want in a few words, and press Enter. Claude rewrites it with the goal, the details and the checks that a good prompt needs. Press Enter again to copy it, then paste it into any AI chat, coding agent or image generator.

Better prompts get better answers, but writing them out every time is slow. This makes it a matter of seconds.

<p align="center"><img src="docs/images/demo.webp" width="640" alt="A nine-word prompt is typed into the card, small lights swarm while Claude works, and a detailed prompt appears"></p>

## Features

- **There when you need it.** The card opens at your mouse and always stays fully on the screen, even in a corner.
- **Prompts that fit the task.** A quick question stays short, a big project gets a proper brief, and an image idea becomes a vivid description. Your names, numbers, links and language are kept.
- **Real glass.** The card bends and blurs whatever is behind it, live, and the text stays readable on any background.
- **Light.** About 22 MB of memory while it waits, measured on a Windows 11 PC.
- **Uses the Claude Code you already have.** No API key to paste in and no extra account.
- **Small and open.** A lightweight Windows app, with its source code available under the MIT licence. You can build it yourself with the included PowerShell script.

<p align="center"><img src="docs/images/on-a-white-page.png" width="640" alt="The card over a white page, still easy to read"></p>

## Install

### What you need

- A 64-bit PC running **Windows 11 version 22H2 (build 22621) or later** for the installer. The portable ZIP may work on other supported Windows versions, but those configurations are not covered by the Store installer.
- **Smart App Control turned off.** Many PCs have it off already. To check, search the Start menu for `Smart App Control`. While it is on, Windows blocks every unsigned app that it does not know, including this one.
- **[Claude Code](https://code.claude.com/docs/en/overview)**, signed in. It needs a paid Claude plan (Pro, Max, Ultra, Team or Enterprise) or a Claude Console account. The free plan does not include it.

Every prompt you improve uses a little of your Claude allowance.

### Step 1: Set up Claude Code

Skip this step if typing `claude` in a terminal already works for you.

1. Press the Windows key, type `PowerShell` and press Enter. A window with a text prompt opens.
2. Copy this line, paste it into the window with Ctrl+V, and press Enter. It shows no progress while it downloads, so give it a minute.

   ```powershell
   irm https://claude.ai/install.ps1 | iex
   ```

3. Close the window and open PowerShell again in the same way.
4. Type `claude` and press Enter. Your browser opens so that you can sign in. When Claude Code says that you are logged in, close the window.

   If PowerShell says that `claude` is not recognized, paste this line in place of `claude`, here and in the rest of this guide:

   ```powershell
   & "$env:USERPROFILE\.local\bin\claude.exe"
   ```

If something goes wrong here, see the [Claude Code setup guide](https://code.claude.com/docs/en/setup).

### Step 2: Install PromptGlass

1. **[Download PromptGlass.zip](../../releases/latest/download/PromptGlass.zip).** If your browser says that the file is not commonly downloaded, choose **Keep**.
2. Open your Downloads folder, right-click `PromptGlass.zip` and choose **Extract All**. Pick a folder where it can stay, such as `Documents\PromptGlass`, and choose **Extract**.
3. Open that folder and double-click **PromptGlass.exe**.
4. Windows may show a blue window that says **Windows protected your PC**. It appears because the app is new and not code-signed. If you trust the download, choose **Run anyway**. Some versions of Windows show that button only after you choose **More info**. You can [check the download](#check-the-download) first.

   <img src="docs/images/windows-warning.png" width="360" alt="The Windows protected your PC window, with Run anyway and Don't run">

5. The glass card opens at your mouse. Click into it, type a rough prompt and press Enter to try it. From now on, **Ctrl+Alt+P** opens it ready to type.
6. To have it ready every day, right-click the drop icon near the clock and choose **Start with Windows**. If you do not see the icon, click the **^** arrow next to the clock.

<p align="center"><img src="docs/images/tray-menu.png" width="363" alt="The menu of the drop icon: Open, Start with Windows, Quit"></p>

## Use

| To | Do this |
| --- | --- |
| Open or hide the card | Press **Ctrl+Alt+P**, or click the drop icon near the clock |
| Improve your prompt | Press **Enter** |
| Start a new line | Press **Shift+Enter** |
| Copy the result and close | Press **Enter** again |
| Change the result first | Click into it and edit, then choose **Copy** |
| Stop, or close the card | Press **Esc** |
| Move the card | Drag it by an empty part of the glass |

If you close the card without copying, your text is still there the next time you open it.

The result may contain a [blank in brackets] for something that only you know, such as the name of your business. Fill it in before you send the prompt.

## Settings

PromptGlass works without any setup, and has no settings window.

| Setting | Where |
| --- | --- |
| Start with Windows | Right-click the drop icon near the clock |
| Claude account | The one that Claude Code is signed in with |
| Claude model | The one that Claude Code uses by default. Change it with `/model` in Claude Code |
| How prompts are rewritten | Edit [`src/improve.md`](src/improve.md), then [build it yourself](#build-it-yourself) |
| Keyboard shortcut | Edit the `RegisterHotKey` line in [`src/Program.cs`](src/Program.cs), then build it |

## Common problems

| What you see | What to do |
| --- | --- |
| Nothing happens on Ctrl+Alt+P | Check that the drop icon is near the clock. If it is not, start `PromptGlass.exe`. If it is, another program may be using the shortcut: click the icon instead, or close that program and restart PromptGlass. |
| "Claude Code was not found on this PC" | Do [step 1](#step-1-set-up-claude-code), then quit PromptGlass and start it again. |
| "Claude Code is not signed in" | Open PowerShell, type `claude`, press Enter and sign in. |
| "You've hit your session limit" or similar | Your Claude plan's allowance is used up for now. The message says when it resets. |
| "unknown option" | Your Claude Code is too old. Open PowerShell, type `claude update` and press Enter. |
| "Claude could not be reached" | Check your internet connection, VPN or firewall. |
| Smart App Control blocks the app | It has no exceptions for single apps, so PromptGlass cannot run while it is on. |
| The card is missing from screenshots and screen sharing | This is on purpose, or the glass would film itself. To take a screenshot, quit PromptGlass, [open PowerShell in its folder](#open-powershell-in-a-folder) and run `$env:PROMPTGLASS_SHOT=1; .\PromptGlass.exe`. The glass is a still picture in this mode, so quit and start the app normally afterwards. |
| It no longer starts with Windows after you moved it | Start it from the new place and choose **Start with Windows** again. |
| **Start with Windows** is ticked, but it does not start | Press Ctrl+Shift+Esc to open Task Manager, choose **Startup apps** and enable PromptGlass. |
| AltGr+P no longer types its character | Windows treats AltGr as Ctrl+Alt, so the shortcut takes it over. Change the shortcut, or quit PromptGlass when you need the character. |

Still stuck? [Open an issue](../../issues) and say what you did and what you saw.

## Update

Download and run the latest [PromptGlass installer](../../releases/latest/download/PromptGlass-Setup.exe). It updates the installed application in place. Close PromptGlass first if it is running.

If you use the portable ZIP, quit PromptGlass, download the new ZIP, extract it to the same folder and replace the old files.

## Uninstall

1. Close PromptGlass from its tray icon by choosing **Quit**.
2. Open **Settings → Apps → Installed apps**, find **PromptGlass**, and select **Uninstall**.

The uninstaller removes the application and its optional Windows startup entry. Claude Code stays installed.

For the portable ZIP, quit PromptGlass and delete the folder where you extracted it. You can also delete `%LOCALAPPDATA%\\PromptGlass` to remove its local instruction copy.

## Privacy

- Your text goes to Claude through your own Claude Code, and nowhere else. PromptGlass has no server, no tracking and no update check.
- Your prompts are not saved to disk. Claude Code is told not to keep the session either.
- To draw the glass, the app copies the part of the screen behind the card while the card is open. That picture stays in memory and is never saved or sent.
- On your PC it keeps one file, a copy of its rewriting instructions in `%LOCALAPPDATA%\PromptGlass`, and one start-up entry if you turn on **Start with Windows**.

## Check the download

Each [release](../../releases) lists the SHA-256 code of its zip file. [Open PowerShell in your Downloads folder](#open-powershell-in-a-folder) and run:

```powershell
Get-FileHash .\PromptGlass.zip
```

The two codes must match.

### Open PowerShell in a folder

Open the folder in File Explorer, click the address bar at the top, type `powershell` and press Enter.

## Build it yourself

You need nothing but Windows: the build uses the C# compiler that comes with .NET Framework 4.8. [Download the source](../../archive/refs/heads/main.zip), extract it, [open PowerShell in that folder](#open-powershell-in-a-folder) and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This compiles the app, runs the automated test suite and puts `PromptGlass.exe` and `PromptGlass.zip` in `dist`. The tests use a stand-in for Claude Code and do not make API calls. Quit a running copy from that folder first.

| File | What it does |
| --- | --- |
| `src/Program.cs` | Shortcut, icon near the clock, start-up |
| `src/Widget.cs`, `src/widget.xaml` | The card |
| `src/Glass.cs`, `src/glass.hlsl` | The live glass |
| `src/Improver.cs`, `src/improve.md` | Runs Claude Code, and the rewriting instructions |
| `src/Placement.cs` | Keeps the card on the screen |
| `src/Swarm.cs` | The lights while you wait |

## License

[MIT](LICENSE). PromptGlass is an independent project and is not affiliated with Anthropic. Claude is a trademark of Anthropic.
