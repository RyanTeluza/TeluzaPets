# Teluza Pets

<img src="docs/icon.png" width="88" align="right" alt="Teluza Pets icon" />

A handheld-pet style desktop companion for Windows. It lives in a small device window with a clear case, so the circuit board and chip show through while your buddy lives on the LCD. It hatches from an egg, grows through baby and child stages into adulthood, and keeps living while the app is closed (in the tray).

Everything happens on the little machine's own screen. It boots to a **title screen** drawn on the LCD — the name, a bobbing egg and **PRESS A TO START** — and the A button peels a **random egg**: the species and its colourway are both rolled for you, so you never choose who you get. The egg wobbles, cracks, and the buddy steps out.

**C** on the title screen opens the care center. Switching the machine off with **POWER** and back on returns to the title screen, and so does **Reset everything** in Settings, which wipes the name, coins, items, rooms, jobs, graves and streak and rolls a brand new egg.

When a buddy grows up it can hatch a new egg beside it, and when one passes on there is a gravestone: the care center keeps the garden, and every stone keeps the line it was given.

![title screen](docs/screenshot-title.png)

![hatching egg](docs/screenshot-hatch.png)

Built with WPF on .NET 6. No external packages, no browser engine, no installer required.

![pet window](docs/screenshot-pet.png)

The care menu, and the buddies inside it:

![care center](docs/screenshot-menu.png)

At night the screen dims and the stars come out:

![night screen](docs/screenshot-night.png)

Switched off with the **POWER** button in the case: the chip light turns grey and the screen goes dark.

![standby screen](docs/screenshot-off.png)

## The buddies

Each buddy is drawn to look like its name, and grows into its own shape: babies have short ears and stubby wings, and the child and adult stages fill out.

| Buddy | What it is |
| --- | --- |
| **Mochi** | a squishy rice-cake blob with a soft puff tail |
| **Neko** | a peach cat with tall triangular ears, whiskers and a curling tail |
| **Usagi** | a lavender bunny whose long ears grow in as it ages |
| **Drago** | a green baby dragon: little horns, dorsal spikes, bat wings, a spade tail and a snout with a tiny fang |
| **Piyo** | a round yellow songbird with a cowlick antenna and a puff tail |

Every buddy also comes in **five colourways** (Classic, Spotted, Starlight, Striped and Patchwork). The egg rolls one of them, and the Looks tab lets you swap between the colourways that species can hatch as. The species itself is set by the egg and cannot be picked — there is no species chooser anywhere in the game.

A nap is worth watching: the buddy floats up off the floor, breathes slowly, and its **PWR** bar refills at about 7.5 a minute, so an empty battery takes roughly 13 minutes to top off.

## Run it

**If you downloaded the release zip:** unzip it, keep `TeluzaPets.exe` and the `mods` folder together, and double-click `TeluzaPets.exe`. That is the whole install. It needs the [.NET 6 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/6.0) on your PC; if it is missing, Windows tells you and links you straight to it.

**If you downloaded the source (the green Code button):** there is no exe in the repository. You have to build one first.

```bat
build.bat
publish.bat
```

`build.bat` makes the dev build in `bin\`. `publish.bat` makes the single-file release in `publish\TeluzaPets.exe`, which is the one to run. Both need the .NET 6 SDK and will fetch nothing else.

Running it from a checkout, without publishing:

```bat
run.bat
```

`publish\TeluzaPets.exe` is a single-file build of the game: it is the only file you need to launch, and it uses the installed .NET 6 Desktop runtime.

If `dotnet` is not on PATH, the scripts use `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe`.
## If your antivirus flags this

It probably will, and it is a false positive. Here is the honest reason why.

Malwarebytes (the one that has actually done it) reports it as **`MachineLearning/Anomalous.96%`**. Note what that is:

- It is **not a virus signature**. No known malware was matched, because there isn't any.
- It is a **machine-learning guess** — a model looked at the compiled `TeluzaPets.dll` and coldly estimated a 96% chance it was suspicious.
- The vendor's own log records `cleanResultReason: HubbleUnknown`, which means **their cloud had never seen that file before**. A file nobody has run yet, with no reputation, is exactly what a model is most suspicious of.

Every fresh build produces a new `TeluzaPets.dll` with a new hash, so a scanner has never seen it before and starts from zero trust. That is why a rebuild can be flagged even when the previous release ran fine on the same PC.

It also happens because of what this *is*: an unsigned, self-contained .NET app that you downloaded from the internet and double-clicked. That silhouette — unsigned binary, no publisher, first time seen — is shared with a lot of real droppers. The model cannot see that it is a pet game.

**What you can safely do**

- If you trust the source (this repository's releases), restore the file from your antivirus quarantine and add the folder to its Allow List.
- In Malwarebytes: **Settings → Allow List → Add folder**, and pick **Exclude from all detections**.
- You can also report the false positive to your vendor. Be aware it is tied to one specific file hash, so a new version means reporting again.

**What would actually fix it**

Code signing — a signed build from a recognised publisher makes these heuristics stand down, for everyone, permanently. That costs roughly **$200–400 a year** for a standard certificate, which this project does not spend, so it is not signed. The free options (Azure Trusted Signing, SignPath) require an identity or business check.

So the situation is deliberate: an unsigned hobby build that some antivirus products will misjudge. It is open source — the entire game is in this repository, compile it yourself if you would rather run your own binary.

## Controls

| Action | How |
| --- | --- |
| Move the device | drag anywhere on the shell (it remembers the spot on your screen) |
| Resize the device | drag the small grip in the bottom-right corner of the case, or use Settings > Device size (80% - 180%) |
| Arcade | the ▶ ARCADE button at the bottom of the case, or care center > Arcade |
| Minimize to tray | `MINIMIZE` button in the case, tray menu, or close the window; bring it back with `Ctrl+Alt+M` |
| Power on / off | `POWER` button in the case (green chip light), or `Ctrl+Alt+P` |
| Pet your buddy | click the screen |
| Start the game | `A` button on the title screen (a random egg is rolled for you) |
| Care center from the title screen | `C` button |
| Feed | `A` button, or right-click > Feed |
| Play | `B` button |
| Clean / sleep / medicine | right-click, tray menu, or care center |
| Care center | `C` button, double-click the device, or tray menu |
| Toggle click-through | `Ctrl+Alt+T` (or tray / settings) |
| Toggle sleep | `Ctrl+Alt+S` |
| Bring the window back | `Ctrl+Alt+M` |
| Quick menu | right-click the device |
| Quit | tray menu > Quit |

The pet window is draggable and remembers its position. Click-through mode makes the whole window ignore the mouse, which is useful when it sits over an editor; `Ctrl+Alt+T` or the tray icon brings it back.

## What is inside

- **Five species** (Mochi, Neko, Usagi, Drago, Piyo), each with its own palette, ears and tail, plus procedural idle animation, blinking, moods and expressions.
- **Five colourways** per species (Classic, Spotted, Starlight, Striped, Patchwork), each with its own spot, star, stripe or patch pattern.
- **Welcome screen:** a random egg is waiting in the case when the game starts. Name it, start, done.
- **Life stages:** egg -> baby -> child -> teen -> adult, with care-based accessories (a crown for well-cared-for adults).
- **Five stats:** fullness, joy, energy, hygiene, health. They decay in real time, including up to 8 hours of offline time.
- **Sickness, sleep, medicine and care mistakes.** Neglect has consequences; naps restore energy.
- **Shop, bag and coins.** 38 built-in items (plus 4 in the example mod): snacks, drinks, treats, reusable toys, care items and a few rare ones.
- **Achievements:** 24 milestones, with coin rewards and tray notifications. Raising buddies back to back pays a streak bonus (up to 400 coins), and every finished game keeps the streak alive.
- **Rooms:** a meadow to start, then a cabin, a starship, an aquarium and a cherry grove to buy, each drawn behind your buddy on the pet screen.
- **Jobs:** teens and grown-ups can take a shift (flyers, lemonade stand, cafe, bookshop, arcade) and earn coins while you are away, up to 8 hours a shift.
- **The arcade:** *Snack Catch*, a 22 second mini game played right on the pet's screen. Catch cake and star candy for coins and happiness, dodge the coffee, and beat 25 points for a perfect bonus. A lucky raffle (25 coins, always a prize) is a click away.
- **Day/night screen**, stars, particles, hearts, bubbles and synthesized chiptune beeps, plus a cozy tune that plays on the pet screen from launch, whether you are petting or just watching, and keeps looping while the care center is open.
- **Settings:** opacity, pet size, device size, always-on-top, click-through, tray icon, notifications, day/night, particles, stat bars, start with Windows, and **audio controls**: an effects on/off switch, separate Effects and Music sliders, preview buttons, Mute everything and Reset audio.
- **Mod support** for foods, toys, care items and species.
- **Its own mark:** the icon is the handheld itself - clear case, teal board, the buddy on the glass and the green power light on the chip. It is drawn by the app at 16-256 px for the taskbar, tray, Alt-Tab, the care-center header and the About tab.
- **Autosave** every 20 seconds, on every action, and on exit. The previous save is kept as a backup.

## Audio

Every sound is synthesized on the fly (no audio files ship with the game): soft little chirps, coins that jingle, a hatch jingle and a looping menu lullaby at the welcome screen.

Care center > **Settings > SOUND**:

| Control | What it does |
| --- | --- |
| Sound effects | switches off every blip while keeping the music |
| Effects slider | 0 - 100% for taps, chirps, coins and prompts |
| Music slider | 0 - 100% for the cozy tune (and the menu lullaby on the play menu); the tune restarts softly at the new level |
| Preview effects / Preview music | hear the current level right away |
| Mute everything | one switch for total silence |
| Reset audio | back to the defaults (effects 75%, music 50%) |

Every sound is normalised to about -2 dBFS, so the sliders are honest: 100% is as loud as the game gets. The cozy buddy tune starts with the pet screen and loops forever on its own, idle or not; if anything ever interrupts it (a system sound, a device change) the game picks it back up within half a second. It only goes quiet when you switch it off with the little **MUSIC** switch under the button row, mute everything, or power the case off, and it comes straight back when you do the opposite.

## Updates

The game keeps itself current from GitHub releases of `RyanTeluza/TeluzaPets`.

**Friends:** care center → **About** → **Check for updates**. It downloads the release, swaps the files while the game is closed for a second and starts back up. Saves are never touched. When a new version is out, the game also mentions it once shortly after launch (Settings → Check for updates turns that off).

**You, publishing a new version:**

```bat
publish.bat 1.1.1
```

That one command builds, stamps the version, commits, pushes to GitHub, and creates or replaces the release with `TeluzaPets-<version>.zip` and the `latest.json` pointer the game reads. Leave the version off to re-release the current one. The repository is created on the first run (`gh repo create`), so all it needs is [GitHub CLI](https://cli.github.com) signed in via `gh auth login`.

The pointer lives at `releases/latest/download/latest.json`; override it with the `TELUZAPETS_UPDATE_URL` variable to test against a local copy.

## Saves

`%APPDATA%\TeluzaPets\save.json`

A backup is written to `save.backup.json` on every save. `error.log` appears only if something goes wrong. Delete `save.json` (or use Settings > Reset progress) for a fresh egg.

Set the `TELUZAPETS_DATA` environment variable to use a different data folder (handy for testing or a portable install).

## Mods

Bundled mods live in `mods\` next to the exe; user mods in `%APPDATA%\TeluzaPets\mods\`. A file is loaded on startup, and additions are skipped if an id already exists. See `mods\cozy-pack.json` for a working example: a species (`pip`) plus new food, a toy and a care item.

```json
{
  "name": "My Mod",
  "foods": [
    {
      "id": "moonpie",
      "name": "Moon Pie",
      "icon": "\u2726",
      "color": "#FFD166",
      "desc": "A crumbly little treat.",
      "price": 9,
      "fullness": 18,
      "joy": 9
    }
  ],
  "toys": [
    { "id": "kite", "name": "Paper Kite", "icon": "\u25C6", "color": "#7FD7FF", "price": 22, "joy": 19, "energy": -5 }
  ],
  "care": [
    { "id": "tea", "name": "Herbal Tea", "icon": "\u2615", "color": "#A8D8A0", "price": 9, "energy": 16, "health": 8 }
  ],
  "species": {
    "pip": {
      "name": "Pip",
      "desc": "A round little songbird.",
      "body": "#FFD166",
      "accent": "#E8A93B",
      "belly": "#FFF3D1",
      "blush": "#FF9F9F",
      "ears": "antenna",
      "tail": "puff"
    }
  }
}
```

Item effects are all optional numbers: `fullness`, `joy`, `energy`, `hygiene`, `health`; `cures: true` clears sickness. Species `ears` can be `round`, `cat`, `bunny`, `antenna` or `horns`; `tail` can be `puff`, `curl`, `thin` or `none`. Restart the app after changing mods.

Icon glyphs use Segoe UI Symbol characters. Emoji can render unevenly in WPF, so single-symbol glyphs (✦ ▣ ▲ ◆ ● ✚ ✧ ♪ ≈) are the safest choice.

## Notes

- Windows 10/11, x64. The build targets `net6.0-windows`; the installed .NET 6 Desktop runtime is used.
- The window is transparent and borderless by design. Use the tray icon or `Ctrl+Alt+M` to bring it back, `Ctrl+Alt+T` if click-through ever makes it feel "lost".
- Offline simulation is capped at 8 hours so a long break does not kill your pet. Neglect makes your buddy sick and sad, but it never dies.
- Development flags: `TeluzaPets.exe --demo --shot shot.png --shot-tabs` renders the demo pet and every menu tab to PNG files; add `--shot-picker` for the feed picker, `--night` to preview the night screen and `--shot-off` for the standby screen. `TeluzaPets.exe --icon docs` writes `icon-16.png` ... `icon-256.png` and `TeluzaPets.ico`; `screenshots.bat` runs both. `TeluzaPets.exe --selftest` exercises feeding, playing, cleaning, sleeping, shopping, medicine, renaming and evolution, then writes the results to `error.log` and exits. Demo and self-test modes never touch your save.
