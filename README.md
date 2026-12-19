# MIDI Drum Mapper

Play rhythm games that only take keyboard input with an electronic MIDI drum kit.
Each drum hit becomes one short key press. Per-pad velocity thresholds and debounce work exactly as in YARG, and
the tool imports them from a YARG `.yargbinds` export.

First target: Guitar Hero: Warriors of Rock (GHWoRRecomp 1.2.0 / GHWoR: Ultimate Edition), keyboard drums.

Status: **MVP** with a mapping screen. Windows only.

## What it fixes

| Problem with generic MIDI-to-key tools | Here |
|---|---|
| A hit sends NoteOn v>0 then NoteOn v=0, and both press keys | Velocity 0 (and NoteOff) is a release and never presses a key |
| Weak ghost triggers | Per-note velocity threshold, imported from YARG |
| Double triggers from pad vibration | Per-note debounce (YARG "Press" mode), plus YARG's 5 ms lane gate |
| Lost fast hits | No sleeps on the MIDI thread; each key is released by its own timer |
| No way to tune the press length | `holdMs` per profile, `+`/`-` while running |

## Requirements

- Windows 10/11, x64.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build (8.0.4xx tested).
- A MIDI drum module visible to Windows (`--list` shows it).

## Build and test

```powershell
dotnet build MidiDrumMapper.sln -c Release
dotnet test MidiDrumMapper.sln
```

The tests use the real `Bateria's MidiDevice Bindings #2.yargbinds` in the repository root as a fixture and check
that it is never modified.

## Run

### The exe (no terminal)

```powershell
dotnet publish src/MidiDrumMapper -p:PublishProfile=win-x64
```

This builds `publish\MidiDrumMapper.exe`: one file (~70 MB) that runs without .NET installed. Double-click it.
The first time it asks for a game profile (for example `profiles\ghwor-5lane.json`); after that it opens the last
profile directly (remembered in `%LocalAppData%\MidiDrumMapper\settings.json`). Profiles and drum kits are not copied
into `publish\`: they stay where they are, so publishing again never overwrites your saved edits.

In the window, **Profile** switches between the profiles in the same folder (4-lane / 5-lane), and **MIDI** picks
the input device and channel (saved in the drum kit). The output starts **off**: click **OUTPUT OFF** or press
**Ctrl+Shift+F12** before playing.

### From the source

```powershell
# 1. Find your MIDI input
dotnet run --project src/MidiDrumMapper -c Release -- --list

# 2. Once: create your drum kit file from your YARG export (never overwrites an existing file)
dotnet run --project src/MidiDrumMapper -c Release -- --import "Bateria's MidiDevice Bindings #2.yargbinds" --out drums/ddrum.json --device DDRUM --channel 10

# 3. Open the mapping screen (--dry-run: nothing is sent, output starts on so you see every verdict)
dotnet run --project src/MidiDrumMapper -c Release -- --profile profiles/ghwor-5lane.json --dry-run

# 4. Play
dotnet run --project src/MidiDrumMapper -c Release -- --profile profiles/ghwor-5lane.json
```

`drums/ddrum.json` is already in the repository, imported from the YARG file above.

### The mapping screen

One card per lane of the profile's group (plus the kick), like YARG's binding page:

- **Key**: the keyboard key the lane presses (`A`-`Z`, `Space`, `Backspace`, `D0`-`D9`, `F1`…). Empty = no key.
- **+ Add (hit a pad)**: the next pad you hit is added to the lane. **● Re-learn** replaces a note the same way;
  **Delete** removes it. Esc cancels.
- **Current value**: the bar shows the last velocity, the white mark is the threshold. The dot and the text say what
  the mapper did with the strike: **HIT** (green), or red with the reason: `weak: 22 < 35`, `debounce`,
  `lane gate (5 ms)`, `no release since last hit`.
- **Min velocity** (1-127) and **Debounce (ms)**: the filters of that note. The original YARG value is shown beside.
- **Last MIDI** (top): every pad you hit, its note number and where it went (or "not mapped").
- **OUTPUT ON/OFF**: keys are sent only while it is on. **Ctrl+Shift+F12** toggles it from any window, the game
  included. Off releases every key the mapper holds.
- **Hold − / +**: how long each key stays down.
- **Save**: writes the drum kit (`drums/ddrum.json`) and the profile. Edits apply immediately, before saving; closing
  with unsaved edits asks first.
- **Drum kit drawing** (above the cards): each piece shows the lanes and keys its notes feed, and lights on a strike:
  lane colour on a hit, red when it was rejected, grey when the note is not mapped. Pieces are found by General MIDI
  note (38 snare, 42/46 hi-hat, 44 pedal, 49 crash, 51 ride, 48/50, 45/47, 41/43 toms, 36 kick); any other note
  lights **Other**.

The menu on the left has two more pages:

- **Monitor**: the last 500 MIDI messages (time, channel, type, note, velocity) and what each lane did with them,
  with the key sent. **Pause** and **Clear**.
- **Diagnostics**: counters (hits, rejections by reason, unmapped, keys, conflicts, send failures), the latency from
  MIDI to key, the log, **● Record session** (saves every MIDI message and its result to
  `sessions/<date-time>.csv`; a red **● REC** shows in the top bar while it runs), **Open sessions folder** and
  **Reset counters**.

### Terminal mode

Add `--console` to use the terminal instead of the window (Enter toggles output, V per-hit log, S statistics,
+ / - hold, Q quits). `--monitor --device DDRUM` shows the raw MIDI messages only.

`--record FILE.csv` starts a recording from the command line in either mode. The CSV (never overwritten) has the
profile and lanes as `#` comments, one row per MIDI message (`time_ms,channel,type,note,velocity,actions,results,keys,output`),
hold changes, and the final statistics. A recording can be replayed through the processor
(`SessionRecord.ReadNotes`), so a problem found in play becomes an automated test.

## Files

**Drum kit** (`drums/ddrum.json`): the physical kit, set up once and reused by every game. Device name (part of it,
case-insensitive), MIDI channel (1-16 or null for all), and for every action of the three groups (Elite, FourLane,
FiveLane, plus the shared Kick) its notes with `minVelocity`, `debounceMs` and `mode`. `yargPressPoint` keeps the
imported YARG value until you change the threshold.

**Game profile** (`profiles/ghwor-5lane.json`, `profiles/ghwor-4lane.json`): `drums` (path of the kit), `group`,
`holdMs`, and `keys` (action → key; their order is the screen's order). Saving from the screen rewrites the file.

Default GHWoR keys: five lanes Red **D**, Yellow **F**, Blue **J**, Orange **K**, Green **L**, Kick **Space**;
four lanes Red **D**, Yellow **F**, Blue **J**, Green **K**, Kick **Space**. Star Power is not mapped yet.
## Tuning

- **Hold time** must last at least one game frame, or the game can miss the press: 17 ms at 60 FPS, 7 ms at 144 FPS.
  Keep it at or below the pads' debounce (25 ms) so two hits on one pad never overlap. Start at 25 ms.
- **Thresholds**: the value YARG stores is compared in single precision, so `0,2834646` ("36/127") needs velocity
  **37**. The mapper does the same, so a hit that counts in YARG counts here.

## Limits and warnings

- Not every game accepts synthesized keyboard input. A test in a text editor does not prove the game will accept it.
- If the game runs as administrator, run the mapper as administrator too (Windows blocks input from a lower
  integrity process; the mapper logs "SendInput failed" when this happens).
- The mapper sends keys to whichever window has focus.
- Nothing here bypasses anti-cheat or input protection, and it never will. Use it where synthesized input is allowed.
- Added latency is measured (`S`): time from the MIDI callback to `SendInput` returning. USB, the drum module and the
  game's own polling are not included. It is not zero.
- Killing the process from Task Manager skips cleanup. A key it held may stay down until you press it once.

## Licence

MIT (see `LICENSE`). Uses [NAudio](https://github.com/naudio/NAudio) (MS-PL). YARG (LGPL-3.0) was studied for its
behaviour; no YARG code is included.
