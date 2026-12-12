Teluza Pets %VER%

### What's new in this version

- **Sound is steadier.** The tiny synthesized effects are now handed to Windows from memory that is held still for the whole call, and a switched-off game no longer builds a wave just to throw it away. The looping tune is pinned for as long as it plays, so a device change or a busy moment can no longer cut it short mid-bar. Every one of the sixteen sounds is now checked to actually produce an audible wave, and the on/off switch is checked to produce real silence rather than just flipping a flag.
- **A dead buddy no longer looks like a switched-off device.** When a buddy passed away, the "Hatch a new egg" button was landing on the case over the B button instead of on the screen, and the gravestone was being painted out by the sky behind it. So the glass went blank and there was no obvious way forward. The button now sits on the screen under the stone, is clearly lit, and says *tap here to start again*; the stone and its epitaph are visible again.
- **Two new arcade cabinets.** *Bumper Bounce* keeps a little pod flying through a scrolling wall of gaps, and *Beat Drop* is a three-lane rhythm game where late taps cost a heart. Both pay out coins like the rest of the arcade.
- **An achievement for every cabinet.** Each machine now has its own badge once you have played it five times, plus **Arcade Owner** for having a go on all six (50 coins). The cabinet menu was tightened up so all six machines fit on the screen at once instead of hiding two behind a scrollbar.
- **A model plate on the case.** The top of the shell is engraved `TP-64 HANDHELD` instead of repeating the name a third time on the start screen.
- **Bumper Bounce plays fairly now.** Two real bugs made it impossible to win: a single flap lifted the pod further than the gap it had to fit through, and the walls arrived so close together that you had to thread two gaps at once. The flap is now a nudge instead of a launch, and the walls are spaced so you clear one before the next.
- **The sound sliders now do what they say.** The music and effects sliders were each being scaled twice, so dragging music down to 50% actually gave about 40%, and lower settings sank faster than the slider showed. Both sliders now measure exactly on their curve (100% = full, 50% = half, 25% = a quarter).
- **The power bar drains much more slowly.** It used to empty while you were using the pet. A full bar now lasts about 14 hours of normal play, and one arcade game costs 5 instead of 8.
- **A proper sleep cycle.** From empty the bar refills in roughly 3 minutes of sleep instead of 10 hours, and the buddy wakes on its own.


### If your antivirus flags this (a false positive)

Some scanners flag the game, including during in-game updates. It is a false positive, and here is why:

- The verdict is a machine-learning guess such as `MachineLearning/Anomalous.96%`, not a virus signature. No known malware is matched, because there is none.
- The vendor log records `HubbleUnknown`: their cloud had never seen that exact file before. A brand-new file with no reputation is what a model is most suspicious of.
- Every build produces a new `TeluzaPets.dll` with a new hash, so scanners start again from zero trust.
- It is also an unsigned, self-contained .NET app downloaded from the internet - a silhouette shared with a lot of real droppers. The model cannot see that it is a pet game.

**If it happens to you:** restore the file from quarantine and allow the folder (Malwarebytes: Settings > Allow List > Add folder > Exclude from all detections).

**The real fix** is code signing (~$200-400/year), which this project does not do, so it stays unsigned. The full game is in this repository - build it yourself if you would rather run your own binary.
