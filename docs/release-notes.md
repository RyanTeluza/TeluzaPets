Teluza Pets %VER%

### If your antivirus flags this (a false positive)

Some scanners flag the game, including during in-game updates. It is a false positive, and here is why:

- The verdict is a machine-learning guess such as `MachineLearning/Anomalous.96%`, not a virus signature. No known malware is matched, because there is none.
- The vendor log records `HubbleUnknown`: their cloud had never seen that exact file before. A brand-new file with no reputation is what a model is most suspicious of.
- Every build produces a new `TeluzaPets.dll` with a new hash, so scanners start again from zero trust.
- It is also an unsigned, self-contained .NET app downloaded from the internet - a silhouette shared with a lot of real droppers. The model cannot see that it is a pet game.

**If it happens to you:** restore the file from quarantine and allow the folder (Malwarebytes: Settings > Allow List > Add folder > Exclude from all detections).

**The real fix** is code signing (~$200-400/year), which this project does not do, so it stays unsigned. The full game is in this repository - build it yourself if you would rather run your own binary.
