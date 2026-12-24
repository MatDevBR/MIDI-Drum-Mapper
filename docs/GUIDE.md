# User guide

**English** · [Português (Brasil)](GUIDE.pt-BR.md) · [Back to the README](../README.md)

- [Set up your kit](#set-up-your-kit)
- [Set up your game](#set-up-your-game)
- [Which pad plays which lane](#which-pad-plays-which-lane)
- [Star Power and Overdrive](#star-power-and-overdrive)
- [Profiles and drum kits](#profiles-and-drum-kits)
- [The main window](#the-main-window)
- [Fine-tuning](#fine-tuning)
- [Troubleshooting](#troubleshooting)
- [Language](#language)
- [Your files](#your-files)
- [Check, update or uninstall](#check-update-or-uninstall)
- [Command line](#command-line)
- [Build the release packages](#build-the-release-packages)

## Set up your kit

The first time you open the app, a three-step setup starts.

### 1. Drum kit

Connect the kit by USB and hit any pad. The app selects the MIDI input that received the hit, and its channel. If your kit
doesn't appear, the screen lists what to check.

You can also bring in the kit you already use in YARG (**Import from YARG…**, from a `.yargbinds` file), or choose
**Connect my drum kit later**.

<img src="images/en/setup-kit.png" width="560" alt="Step 1: the MIDI inputs, with the one that received the hit selected">

### 2. Game

Choose the game series and the number of drum lanes you see in the game. These are the default keys:

| Mode | Red | Yellow | Blue | Orange | Green | Kick | Special |
|---|---|---|---|---|---|---|---|
| Guitar Hero — 5 Lanes | D | F | J | K | L | Space | Star Power: Backspace |
| Guitar Hero — 4 Lanes | D | F | J | | K | Space | Star Power: Backspace |
| Rock Band — 4 Lanes | D | F | J | | K | Space | Overdrive: Backspace |

If your game uses other keys, click a key box and press the new key. **Restore defaults** brings back the ones above.
**Create and test pads** saves the kit and the profile.

For a game that isn't Guitar Hero or Rock Band, choose the mode with the same number of lanes and set its keys.

### 3. Test pads

The main window opens with the test on top. If a lane has no notes yet, **Accept … suggestions** fills in all of them at once. A
suggestion comes from the notes your kit already uses (`FROM YOUR KIT`) or, without those, from the standard MIDI drum notes
(`GM SUGGESTION`). Kits differ, so check each one by hitting the pad.

A lane gets a ✓ when a hit reaches it. Output stays off during the test. Click **Save & Finish** when you're done, or
**Finish later** to continue the next time you open this profile.

## Set up your game

MIDI Drum Mapper sends key presses. The game never sees your drum kit, only a keyboard, so it has to be set to play the drums
from the keyboard. You do this once for each game.

These steps are for the recompiled PC ports the app was tested with. Their launchers don't all look the same, but the options
have the same names. Do this before you start the game: the launcher saves each change right away and applies it when you
press **Play**.

### Guitar Hero

For [Warriors of Rock](https://github.com/ElGuslml/GHWoR-Ultimate-Edition),
[Guitar Hero 5](https://github.com/ElGuslml/GH5Recomp) and [Metallica](https://github.com/ElGuslml/GHMetalRecomp):

1. Open the game's launcher and go to **Controls**.
2. Select **Keyboard and mouse**.
3. Turn on **Play with keyboard and mouse**. The launcher labels it "Experimental". That's normal.
4. Set **Instrument** to **Drums**. The **Drum kit** option appears.
5. Set **Drum kit** to the number of lanes of your profile, as in the [table below](#which-modes-go-together).
6. [Check the keys](#check-the-keys).

![Animation of the Warriors of Rock launcher: open Controls, turn on Play with keyboard and mouse, set Instrument to Drums, and choose five or four lanes in Drum kit](images/launcher-setup.gif)

This is the Warriors of Rock launcher. The others look a little different.

### Rock Band 2

In [Rock Band 2](https://github.com/ElGuslml/RB2Recomp), follow steps 1 to 4 above, then check the keys. There is no **Drum kit**
option to look for: the game always has four drum lanes.

### Which modes go together

| Game | Mode in MIDI Drum Mapper | **Drum kit** in the launcher |
|---|---|---|
| Guitar Hero: Warriors of Rock, 5 and Metallica | Guitar Hero — 5 Lanes | **5 lanes · Guitar Hero** |
| Guitar Hero: Warriors of Rock, 5 and Metallica | Guitar Hero — 4 Lanes | **4 lanes · Rock Band** |
| Rock Band 2 | Rock Band — 4 Lanes | No such option |

In a Guitar Hero game, **4 lanes · Rock Band** is only the launcher's name for four lanes. Use it with **Guitar Hero — 4 Lanes**.

### Check the keys

The launchers' default drum keys are the same as the [app's default keys](#2-game). If you never changed either one, they
already match.

If they differ, change one side. In the app, click the lane's key in **Mapping** and press the new one. In the launcher, choose
the pad in the list under **Keyboard and mouse** and press the new key.

### Other games

Look in the game's control settings for a way to play the drums from the keyboard. Without one, this app can't help with that
game. If there is one, use the mode with the same number of lanes and make the keys match.

### Play

1. Press **Play** in the launcher and click into the game.
2. Press **Ctrl+Shift+F12** to turn output on. It works from inside the game, and pressing it again turns output off.
3. Pick a song. In the menus of these ports, the arrow keys move, the green lane's key selects and the red lane's key goes back.

## Which pad plays which lane

This is the suggested layout. You can change all of it in **Mapping**.

| Pad | Guitar Hero — 5 Lanes | 4 Lanes (Guitar Hero and Rock Band) |
|---|---|---|
| Snare | Red | Red |
| Hi-hat | Yellow | Yellow |
| Tom 1 | Blue | Yellow |
| Tom 2 | Blue | Blue |
| Ride | Orange | Blue |
| Crash | Orange | Green |
| Floor tom | Green | Green |
| Kick | Kick | Kick |

To add a note to a lane, click **+** on that lane and hit the pad. If the pad already plays another lane, the app asks whether to
move it (**Move to …**) or play both (**Also link to …**).

## Star Power and Overdrive

- **Guitar Hero — 5 Lanes:** hit the yellow and orange cymbals together, for example the hi-hat and the crash. No extra setup is
  needed. This has been tested in a game.
- **With a pad or pedal of its own:** the key is ready (Backspace), but no pad is assigned. In **Mapping**, go to the last row,
  click **+** and hit the pad or pedal you want. This hasn't been tested in a game yet.

## Profiles and drum kits

- The **drum kit** holds what is physical: the MIDI input, the channel and, for each pad, its notes, min velocity and debounce.
- The **profile** holds what belongs to the game: the mode, the key of each lane and the hold time. Several profiles can use the
  same kit.
- 5-lane and 4-lane notes are kept apart, so adjusting a 4-lane profile doesn't change your 5-lane one. The kick, the pads, the
  MIDI input and the channel are shared by all of them. When a change also affects other profiles, the app names them
  (`also applies to …`).
- To play in another mode, create another profile with **New profile…**. The kit stays the same.

The `⋯` menu next to the profile has **New profile…**, **New drum kit…**, **Duplicate…**, **Rename…**, **Open…** and
**Language / Idioma**. None of them overwrites an existing file.

## The main window

The **ⓘ** icon beside a setting explains what it does and when to change it. Hover over it, click it or reach it with Tab.

- **OUTPUT OFF / ON:** keys are sent only while output is on. It always starts off, and turning it off releases every key.
- **Hold − / +:** how long each key stays pressed. You can change it while the game is running.

### Mapping

The drawing lights up with each hit. **SIGNAL** shows the last one: note, pad, result and key. On the right are the game's lanes
and their keys. Each row below is one note, with the strength of its last hit, **Min velocity**, **Debounce** and
**Re-learn**, which replaces the note with the next pad you hit.

![Mapping screen: the drum kit, the last hit and the key each lane sends to the game](images/en/mapping.png)

### Monitor

The last 500 MIDI messages and what happened to each one: `HIT → F`, `too weak`, `debounce`, `release`.

![Monitor: a list of MIDI messages with the lane, the result and the key](images/en/monitor.png)

### Diagnostics

Counters for hits, ignored hits and send failures, the time from hit to key, and a log. **Record session** saves every message to
a CSV file in the sessions folder. It's the best thing to attach when you report a problem that happened while playing.

![Diagnostics: counters, latency and the log](images/en/diagnostics.png)

### Support Project

Shows how to support the project through [GitHub Sponsors](https://github.com/sponsors/MatDevBR). The app is free and complete
either way, and this screen never opens on its own.

## Fine-tuning

| What happens | What to change |
|---|---|
| A pad triggers when you hit the one next to it | Raise **Min velocity** on the pad that triggers by mistake |
| Soft hits don't count | Lower **Min velocity** |
| One hit counts twice | Raise **Debounce** |
| Fast hits on one pad go missing | Lower **Debounce** and **Hold** |
| The app shows every hit but the game misses some | Raise **Hold** |

- **Hold** must last at least one game frame, or the game may never see the key: 17 ms at 60 FPS, 7 ms at 144 FPS. Keep it at or
  below the debounce so two hits on the same pad don't overlap. Start with 25 ms.
- **Min velocity** starts at 20 for new notes, on MIDI's 1–127 scale. The bar in each row shows the last hit and marks the minimum.
- **Debounce** starts at 25 ms for new notes.
- **Lane gate:** two notes on the same lane less than 5 ms apart count as one hit, as in YARG. The app has no control for it.
- Notes imported from YARG keep YARG's values. YARG stores the minimum as a fraction (`0.2834646` = 36/127) and compares it in
  single precision, so that value needs a strength of **37**. MIDI Drum Mapper does the same. Notes that use YARG's `Release` or
  `PressAndRelease` debounce modes aren't supported yet.

## Troubleshooting

- **The kit doesn't appear, or shows as in use.** Check the USB cable and that the kit is on. Close YARG, music software and
  anything else that uses the kit: Windows may give a MIDI input to one program only.
- **Pads light up in the app, but nothing happens in the game.** Check, in this order:
  1. Output is on: the button at the top left says **OUTPUT ON**.
  2. The game's window is in front. Click into it.
  3. The keyboard is on in the game's launcher: **Controls**, **Keyboard and mouse**, **Play with keyboard and mouse**.
  4. **Instrument** is set to **Drums** on that same page.
  5. In Guitar Hero, **Drum kit** has [the same number of lanes](#which-modes-go-together) as your profile.
  6. [The keys are the same](#check-the-keys) in the app and in the launcher.
  7. If the game runs as administrator, MIDI Drum Mapper does too. Otherwise **Send failures** goes up in Diagnostics.

  If you changed something in the launcher, close the game and press **Play** again.
- **The wrong color plays, or the game shows a different number of lanes.** The lanes in the launcher and in your profile
  [don't match](#which-modes-go-together): with the default keys, K is orange in five lanes and green in four. If you chose five
  lanes and the game still shows four, update the game: early versions of these ports had that problem. In Warriors of Rock,
  custom songs made for four lanes always show four.
- **It works in Notepad but not in the game.** Some games ignore simulated keys. The app doesn't bypass anti-cheat or input
  protection.
- **Ctrl+Shift+F12 does nothing.** Another program may be using it. Click **OUTPUT OFF** in the app, then click into the game.
- **A key is stuck.** This can happen if the app is killed from Task Manager. Press that key once on your keyboard.
- **A black window flashes when the app opens.** This is expected.
- **The latency shown looks lower than what you feel.** It covers only the app. The drum module, USB and the game add their own.

## Language

The installer asks for the language at the start, and the app opens in it. The portable version starts in the language of
Windows: Portuguese if Windows is in Portuguese, English otherwise. To change it later, use **Language / Idioma** in the `⋯`
menu. The change applies the next time you open the app.

## Your files

| Version | Where |
|---|---|
| Installed | `Documents\MIDI Drum Mapper\`, in `drums\`, `profiles\` and `sessions\` |
| Portable | `Data\`, next to `MidiDrumMapper.exe`. Nothing goes to Documents. |

If Windows blocks writing to Documents, the installed version uses `%LocalAppData%\MidiDrumMapper\` and tells you. If you delete
`portable.txt` from the portable folder, the app uses Documents, like the installed version.

## Check, update or uninstall

### Check the download

Each release includes a `SHA256SUMS.txt`. In PowerShell, run the command below on the file you downloaded and compare the result
with its line in that file:

```powershell
Get-FileHash .\MIDI-Drum-Mapper-<version>-setup-win-x64.exe
```

### Update

Version 0.1.0 can't update itself. Update it by hand once, as described [below](#update-by-hand).

When there is a new version, a button with its number appears next to **Support Project**. It opens a window with what's new.
Nothing is downloaded or installed until you click **Update** and then **Install and reopen**. You can keep playing during the
download, but installing waits until output is off and no session is being recorded.

The app closes, updates and opens again. Your kits, profiles, sessions and settings stay as they are.

- **Installed for all users:** Windows asks for permission and shows the publisher as unknown.
- **Portable:** the app replaces its own files and never moves `Data\`. If the new version closes before it can show a window, the
  old one is put back.
- **Built from the source code:** the app only shows the download page.

**Checking for new versions.** The app checks a few seconds after it opens and then every 12 hours, never while output is on or a
session is being recorded. To check yourself, or to turn this off, use `⋯` > **Updates…**.

**What is sent.** The app asks GitHub for this project's public list of releases. As with any download, GitHub sees your IP address,
and the request includes the app's version. Nothing about your profiles, settings or use of the app is sent.

**How an update is checked.** The app only connects to GitHub, over HTTPS. SHA-256 shows that the file arrived whole. To confirm that
it comes from this project, the list of hashes is signed with the project's own key, and the app refuses anything else. This is not a
Windows code signature: Windows doesn't know this key. Windows also doesn't show its "downloaded from the internet" warning for
files the app downloads, so this check is what protects you. Your antivirus still works as usual.

#### Update by hand

Get the new version from the [latest release page](https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/latest).

- **Installed:** run the new installer over the old version. It closes the app if it's open and keeps your profiles. If the app
  asks whether to save, answer it so the installer can continue.
- **Portable:** extract the new version and copy the `Data\` folder from the old one into it.

#### If a portable update is cut off

If the computer turned off during the update and the app doesn't open, copy the files from `Data\updates\backup` to the folder that
has `MidiDrumMapper.exe`. If that folder doesn't exist, update by hand. Your files in `Data\` aren't affected.

### Uninstall

- **Installed:** use Installed apps in Windows Settings. Your kits, profiles and sessions stay in
  `Documents\MIDI Drum Mapper\`; delete that folder if you don't want them.
- **Portable:** delete the folder.

## Command line

The command line is in English only.

```powershell
# List the MIDI inputs
MidiDrumMapper.exe --list

# Show raw MIDI messages and send nothing
MidiDrumMapper.exe --monitor --device "Electronic Drums"

# Create a drum kit from a YARG export (never overwrites an existing file)
MidiDrumMapper.exe --import kit.yargbinds --out drums/kit.json --device "Electronic Drums" --channel 10

# Open a profile without sending any keys; every result is shown
MidiDrumMapper.exe --profile profiles/game.json --dry-run
```

With `--profile` you can also use:

- `--console`: runs in the terminal instead of the window. Enter turns output on or off, `V` logs each hit, `S` shows the
  statistics, `+`/`-` change the hold time and `Q` quits.
- `--record FILE.csv`: starts recording as soon as the app opens. There is one line per message
  (`time_ms,channel,type,note,velocity,actions,results,keys,output`).

From the source code, replace `MidiDrumMapper.exe` with `dotnet run --project src/MidiDrumMapper -c Release --`.

## Build the release packages

This creates the installer, the portable ZIP and `SHA256SUMS.txt` in `artifacts\`, plus its signature if you have the project's
signing key ([how releases are made](RELEASING.md)). Besides the .NET 8 SDK, you need
[Inno Setup 7](https://jrsoftware.org/isinfo.php):

```powershell
winget install --id JRSoftware.InnoSetup.7 -e
powershell -ExecutionPolicy Bypass -File build\release.ps1
```

The version comes only from `<Version>` in `src/MidiDrumMapper/MidiDrumMapper.csproj`. The script runs the tests first and stops if
one fails.

The tests use the sample files in `tests/MidiDrumMapper.Tests/Fixtures`, including a YARG export, and check that it is never changed.
Recorded sessions can be replayed in tests with `SessionRecord.ReadNotes`.
