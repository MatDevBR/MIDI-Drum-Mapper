# MIDI Drum Mapper

**English** · [Português (Brasil)](README.pt-BR.md)

**Play Guitar Hero, Rock Band and other keyboard-controlled rhythm games on your PC with an electronic drum kit.**

MIDI Drum Mapper is a free Windows app that turns each hit on a MIDI drum kit into a key press. Many games can play the
drums from a keyboard but don't recognize a MIDI kit. This app sits in between: hit your pads to check them, set your game
to play the drums from the keyboard, and play.

**[Download the latest version](https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/latest)** ·
[User guide](docs/GUIDE.md) · [Report a problem](https://github.com/MatDevBR/MIDI-Drum-Mapper/issues)

![Animation of the Mapping screen: each hit lights up a pad, shows its strength and lights the lane and key it plays; a hit that is too weak turns red and isn't sent](docs/images/en/demo.gif)

## Why not a generic MIDI-to-keyboard converter?

Drum pads don't behave like piano keys. They pick up vibration from the pad next to them, bounce, and send a separate
message when a note ends. MIDI Drum Mapper is built around that:

- **One hit, one key press.** The message a pad sends when a note ends never triggers a second key.
- **Sensitivity for each pad.** Ignore light touches and vibration on one pad without affecting the others.
- **Double-hit filter.** A pad that bounces counts once.
- **Set up your kit once.** Every game profile uses the same kit, so a new game only needs its keys.
- **See what happened.** The screen shows every hit, the key it became, or why it was ignored.

The app and the installer are available in English and Brazilian Portuguese.

## Does it work with my game?

The game must accept the keyboard for drums. Beyond that, it falls into one of three groups.

### Tested

Played by the author on Windows 11, using community-made recompiled PC ports:

| Game | Mode in the app |
|---|---|
| Guitar Hero: Warriors of Rock | Guitar Hero — 5 Lanes |
| Guitar Hero 5 | Guitar Hero — 5 Lanes |
| Guitar Hero: Metallica | Guitar Hero — 5 Lanes |
| Rock Band 2 | Rock Band — 4 Lanes |

The **Guitar Hero — 4 Lanes** mode has been tested too, and it works.

### May work, not tested

- **Recompiled ports of [Guitar Hero: Smash Hits](https://github.com/ElGuslml/GHSmashHRecomp),
  [Guitar Hero: Van Halen](https://github.com/ElGuslml/GHVanHRecomp) and [Band Hero](https://github.com/ElGuslml/BandHRecomp).** Their
  launchers can also use the keyboard as a drum kit, but they haven't been tried with this app.
- **Any other game with up to five drum lanes plus kick** that reads them from the keyboard. Choose the mode with the same
  number of lanes and change the keys to match the game.

Tried one of these? [Tell me how it went](https://github.com/MatDevBR/MIDI-Drum-Mapper/issues).

### You don't need this app

[YARG](https://github.com/YARC-Official/YARG) and
[Clone Hero](https://wiki.clonehero.net/books/guitars-drums-controllers/page/midi-drums) support electronic kits directly.

## Download and install

You need Windows 10 (version 1607 or later) or Windows 11, 64-bit, and an electronic drum kit that connects as a MIDI
device, usually by USB. There is nothing else to install.

On the [latest release page](https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/latest), open **Assets** and pick one:

| File | Choose it if |
|---|---|
| `…-setup-win-x64.exe` (**recommended**) | You want a normal install with a Start menu shortcut. Installing just for you doesn't need administrator rights. |
| `…-portable-win-x64.zip` | You'd rather extract a folder and run it, for example from a USB drive. Everything stays in that folder. |

The files aren't digitally signed yet, so Windows may show "Windows protected your PC" the first time. If you downloaded the
file from the page above, click **More info**, then **Run anyway**. You can also
[check the download](docs/GUIDE.md#check-the-download) first.

## Get started

1. **Connect your kit.** Turn it on, open the app and hit any pad. The app finds which MIDI input it came from.
2. **Pick your game.** Choose the series and the number of lanes. The keys are already filled in; change any that
   differ in your game, then click **Create and test pads**.

   <img src="docs/images/en/setup-game.png" width="560" alt="Pick your game: Guitar Hero and Rock Band modes, and the key for each lane">

3. **Test your pads.** Accept the suggested notes if the app offers them, then hit each pad. A lane gets a ✓ when a hit
   reaches it. If a pad goes to the wrong lane, fix it here, then click **Save & Finish**.

   ![Test your pads: four of six lanes tested, with a check mark on each](docs/images/en/setup-test.png)

4. **Set your game to keyboard drums.** The game sees key presses, not your drum kit, so it must treat the keyboard as
   drums. In the game's launcher, before you start the game:
   - Open **Controls** and select **Keyboard and mouse**.
   - Turn on **Play with keyboard and mouse**.
   - Set **Instrument** to **Drums**.
   - In Guitar Hero, set **Drum kit** to the number of lanes you picked in step 2: **5 lanes · Guitar Hero** or
     **4 lanes · Rock Band**. Rock Band 2 doesn't have this option.

   ![Animation of the Warriors of Rock launcher: open Controls, turn on Play with keyboard and mouse, set Instrument to Drums, and choose five or four lanes in Drum kit](docs/images/launcher-setup.gif)

   The launcher's default drum keys are the same as the app's, so there is usually nothing else to change. See
   [Set up your game](docs/GUIDE.md#set-up-your-game) for the details.

5. **Play.** Press **Play** in the launcher, click into the game and press **Ctrl+Shift+F12** to start sending keys. Press it
   again to stop.

Next time, the app opens straight into your last profile. The [user guide](docs/GUIDE.md) covers the pad layout, profiles,
fine-tuning and [what to check if the game doesn't respond](docs/GUIDE.md#troubleshooting).

## Good to know

- **Keys go to whichever window is in front.** That is why output always starts off.
- **Game running as administrator?** Run MIDI Drum Mapper as administrator too, or Windows blocks its keys.
- **Windows may let only one program use the kit at a time.** Close YARG or your music software if the kit shows as in use.
- **Some games ignore simulated keys.** The app doesn't bypass anti-cheat or input protection. Use it only where simulated
  input is allowed.
- **Your drums work offline.** The internet is used only to look for new versions and, if you choose to update, to download
  them. None of your profiles, settings or usage data is sent. You can turn the check off in `⋯` > **Updates…**
  ([details](docs/GUIDE.md#update)).

### Current limits

- **Star Power** works in Guitar Hero — 5 Lanes by hitting the yellow and orange cymbals together. Assigning a separate pad to
  Star Power or Overdrive is available, but hasn't been tested in a game yet.
- **Rock Band — Pro Drums** appears in the app but can't be selected yet.

## Feedback and support

Reports are the most useful way to help. [Open an issue](https://github.com/MatDevBR/MIDI-Drum-Mapper/issues) to report a
problem, suggest an idea, or say which game and drum kit you tried. For a problem, include your Windows version, the game
and, if you can, a [recorded session](docs/GUIDE.md#diagnostics).

MIDI Drum Mapper is free, with nothing locked. If it's useful to you and you'd like to support its development, you can do so
through [GitHub Sponsors](https://github.com/sponsors/MatDevBR).

## Build from source

You need Windows and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build MidiDrumMapper.sln -c Release
dotnet test MidiDrumMapper.sln
dotnet publish src/MidiDrumMapper -p:PublishProfile=win-x64   # creates publish\MidiDrumMapper.exe
```

See the guide for the [command line](docs/GUIDE.md#command-line) and for
[building the release packages](docs/GUIDE.md#build-the-release-packages). The [design notes](docs/DESIGN.md) explain how it
works inside (in Portuguese).

## License and credits

Released under the [MIT License](LICENSE). It uses [NAudio](https://github.com/naudio/NAudio) (MIT) to read MIDI. The hit
filtering follows the behavior of [YARG](https://github.com/YARC-Official/YARG) (LGPL-3.0), which was studied for that only;
no YARG code is included.

Guitar Hero and Rock Band are trademarks of their respective owners. This project is not affiliated with or endorsed by them.
