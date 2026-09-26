# MeddlingIdiot.Greenlight.TaskbarClient

Your Windows taskbar, turned the colour of your pipeline.

A runnable reference consumer of the [Greenlight](https://github.com/meddlingidiot/MeddlingIdiot.Greenlight)
SDK. The taskbar is **green** while everything passes and **amber** while a pull request wants
you. When a build breaks it turns **red** and stays that way for as long as the pipeline is
broken. With no Greenlight on the machine at all it goes **grey**: a green taskbar on a
four-minute-old snapshot would be lying to you.

Four colours, and no more. Greenlight also says whether a build is running, and every other
client does something with it — the halo breathes, the lava lamp bubbles — because they draw a
small thing in a corner. The taskbar runs along the bottom of every screen all day, and one that
changed every time somebody pushed would be a flicker at the edge of your eye. **Nothing here
reacts to a build starting.** Only the four answers.

No Azure DevOps client, no GitHub client, no token, no polling loop — everything it knows arrives
through the SDK, from the Greenlight already running on the machine. The integration is about
twenty lines, all of them in [`App.cs`](Greenlight.TaskbarClient/App.cs).

## How it colours the taskbar

Windows has no setting for the taskbar's colour. It has the **accent colour** — the one on
Settings › Personalisation › Colours — and a switch, **Show accent colour on Start and taskbar**.
This client writes both to the registry and sends the same `WM_SETTINGCHANGE` broadcast the
Settings app sends, and the taskbar changes within a second. Nothing is injected into Explorer
and nothing restarts.

Windows keeps an accent as a palette of eight shades, and the taskbar is drawn from the sixth —
two shades darker than the colour you pick in Settings. This client builds its own palette with
your colour in that slot, so the colour in the file is the colour on the taskbar.

What that costs: **the accent colour is shared.** While this is running, whatever else on the
machine draws in the accent colour — the Start button's highlight, toggles in Settings, the odd
app — takes the pipeline's colour too. Title bars are left alone; that is a separate switch and
this does not touch it.

## It gives your colour back

Like the wallpaper client, this one changes something you own, so it borrows it carefully:

- **Before it paints anything**, it writes down all six values it is about to change — the
  palette, the accent, the Start menu shade, DWM's copy of the accent, the taskbar switch, and
  "pick an accent from my background" — exactly as they were, including which ones were not
  there at all.
- **The note is on disk** (`%AppData%\Greenlight.Taskbar\borrowed.json`), so a crash or a hard
  reboot does not lose it. The next start finds it, leaves it alone, and can still give the
  right colour back.
- **If it cannot write that note, it does nothing at all.**
- It hands the colour back when you quit, when you switch it off from the tray, when you ask it
  to, and — if you turn off the grey — when Greenlight goes away, rather than leaving a green
  taskbar up with nothing behind it.

"Pick an accent colour from my background" is turned off while it runs, and back on afterwards
if it was on. Left on, Windows would pick a new accent every time the wallpaper changed — and
beside the Greenlight wallpaper client, that is every time the pipeline does.

## Running it

```bash
dotnet run --project Greenlight.TaskbarClient
```

Windows only. Tried on Windows 11 25H2 in dark mode. Light mode colours the taskbar as well, with
dark icons on it.

## The tray

- **Greenlight on the taskbar** — take it away and bring it back. Taking it away hands your own
  colour back. Clicking the icon does the same.
- **How long a colour has to hold** — two seconds by default, so a pipeline going
  green-amber-green while one run finishes and the next queues does not blink the taskbar
  through three colours to end up where it started.
- **Grey taskbar when Greenlight is away** — on by default. Off gives you your own colour back
  while Greenlight is gone.
- **Put my colour back when this quits** — on by default.
- **Start with Windows** — read from the registry every time it is shown.
- **Give me my taskbar colour back** — now, without stopping.
- **Edit the colours…** opens `taskbar.json`. **Reload the file** picks up hand edits.

## Your own colours

`%AppData%\Greenlight.Taskbar\taskbar.json`, written with the defaults on first run:

```json
{
  "WhenOff": "#5E646D",
  "WhenGreen": "#1F9A4F",
  "WhenAmber": "#C98A0C",
  "WhenRed": "#C8372A",
  "ChangeWhenOff": true,
  "SettleSeconds": 2,
  "RestoreOnExit": true
}
```

The defaults are deeper than the neon Greenlight colours the other clients draw with, on
purpose. The taskbar has white icons and a white clock on it, and you should be able to read the
time off a red one. A colour that is not `#RRGGBB` falls back to the default for that one state.

## How it is put together

| | |
|---|---|
| [`App.cs`](Greenlight.TaskbarClient/App.cs) | The whole Greenlight integration, and the settling |
| [`TaskbarAccent.cs`](Greenlight.TaskbarClient/TaskbarAccent.cs) | Borrowing the colour, and giving it back. Takes the registry as a parameter, so it is tested |
| [`AccentSettings.cs`](Greenlight.TaskbarClient/AccentSettings.cs) | The six values, raw, and what to write for a colour |
| [`TaskbarColour.cs`](Greenlight.TaskbarClient/TaskbarColour.cs) | Hex colours and the eight-shade palette. No Win32 |
| [`AccentNative.cs`](Greenlight.TaskbarClient/AccentNative.cs) | The registry and the one broadcast |
| [`TaskbarTray.cs`](Greenlight.TaskbarClient/TaskbarTray.cs) | The tray icon and its menu |
| [`TaskbarConfig.cs`](Greenlight.TaskbarClient/TaskbarConfig.cs) | The file |

Not `uxtheme`'s `SetUserColorPreference`, which would skip the broadcast but is undocumented and
exported only by ordinal. Not painting the taskbar window directly, which on Windows 11 means
injecting into Explorer — how TranslucentTB has to do it, and a lot of blast radius for a status
light.

```bash
dotnet test
```

Every test in `TaskbarAccentTests` hands the borrowing a fake registry: a suite that used the
real one would turn the taskbar of whoever ran it red.
