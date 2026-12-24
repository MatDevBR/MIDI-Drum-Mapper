# Releasing

For whoever publishes a version of MIDI Drum Mapper. Copies already installed update themselves from what is published here, so a
release with a missing or wrong file leaves them on the old version.

## Once: the signing key

```powershell
powershell -ExecutionPolicy Bypass -File build\new-signing-key.ps1
```

It writes the private key to `%USERPROFILE%\.midi-drum-mapper\update-signing-key.txt` and prints the public key, which goes in
`PublicKey` in `src/MidiDrumMapper/Updater.cs`. It never replaces an existing key.

- **Keep a copy of the private key in a password manager.** If it is lost, every installed copy refuses the next versions and has to be
  updated by hand.
- **Never commit it or upload it to GitHub.** Whoever has it can sign an update that every copy accepts.

## Each version

1. Change `<Version>` in `src/MidiDrumMapper/MidiDrumMapper.csproj`.
2. If the updater, the installer or the portable package changed, run `build\update-test.ps1`. It tries real updates between two test
   versions from a local server and publishes nothing.
3. Run `build\release.ps1`. It stops if a test fails, and warns if the packages couldn't be signed.
4. Commit, then create a **draft** release with the tag `v<version>` and upload the four files from `artifacts\`:
   - `MIDI-Drum-Mapper-<version>-setup-win-x64.exe`
   - `MIDI-Drum-Mapper-<version>-portable-win-x64.zip`
   - `SHA256SUMS.txt`
   - `SHA256SUMS.txt.sig`
5. Publish the draft only when all four files are there. Don't rename or replace a file afterwards: the app would refuse the update.
   To fix something, publish a higher version.

Drafts and pre-releases are never offered to installed copies.

## Release notes

The app shows the notes as plain text, in its own language. It reads the English part first and the Portuguese part under
`## Português`. Each part ends at its first `---`; what comes after it, such as how to install, appears only on GitHub.

```markdown
- What changed, one line each.

---

How to install, hashes and links.

## Português

- O que mudou, uma linha para cada.

---

Como instalar, hashes e links.
```
