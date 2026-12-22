<img src="assets/aside.svg" width="96" alt="">

# Aside

**Talk to your PC without your Discord call hearing it.**

![While Right Ctrl is held, your PC hears you and your call hears nothing. Let go and the call hears you again.](assets/demo.svg)

You're in a voice call. You hold your dictation key and talk, and everyone in the call hears you too.
Aside mutes your Discord mic while you hold that key and unmutes it when you let go.

[**Download Aside.exe**](../../releases/latest) (Windows 10 and 11, about 65 KB, nothing to install)

## Use it

1. Run `Aside.exe`. It sits in the tray, next to the clock.
2. Hold **Right Ctrl** and talk. Discord shows you as muted until you let go.
3. To use another key or start it with Windows, right-click the tray icon.

If you were already muted, Aside leaves you muted.

Windows may warn you the first time, because the app isn't signed. You can read the code here and
[build it yourself](#build-it) in a few seconds.

## Why not a Discord keybind?

Discord has a Push to Mute keybind, and if it works for you, use it. Some dictation apps keep their hotkey to
themselves, so Discord never sees you press it. Aside was made for [Handy](https://github.com/cjpais/Handy), which does this.

## What it touches

- **Your keyboard:** it watches for the one key you chose. Which other keys you press is ignored,
  and nothing is recorded unless you turn on the log.
- **Discord:** it presses the same Mute button you would, through the Windows feature screen readers use. It doesn't use
  your account, a bot or a token.
- **The internet:** never.

## Good to know

- Keep Discord's window open. Behind other windows is fine. If you close it to the tray, Aside may not find the button.
- If Discord isn't in English, open `%APPDATA%\Aside\settings.ini` and set `button` to the name of its Mute button.
  The file appears after you pick a key from the menu.
- Stuck or odd? Set `log = on` in the same file and restart Aside. `settings.log` then shows when your key went down
  and up, and what the microphone did. It stays on your PC.
- A Discord update could rename the button. The tray icon tells you when Aside can't find it.

## Build it

```powershell
.\build.ps1
```

This runs the tests and puts `Aside.exe` in `dist`. It uses the C# compiler that comes with Windows, so there is
nothing to install.

## License

[MIT](LICENSE). Not affiliated with Discord.

Made with Claude.
