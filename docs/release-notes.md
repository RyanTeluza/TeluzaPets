Teluza Pets %VER%

### What's new in this version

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
