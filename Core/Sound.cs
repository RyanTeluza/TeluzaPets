using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace TeluzaPets.Core
{
    /// <summary>
    /// Tiny synthesized sound. No audio files ship with the game: every blip, chirp and the little
    /// welcome-tune are generated at runtime out of sine waves, soft harmonics and gentle vibrato.
    /// </summary>
    public static class Sound
    {
        // winmm has no "PlaySound" export, only the A and W flavours, so the import must name one.
        // PlaySoundA + SND_MEMORY = a PCM WAV held in memory, which is exactly what Build() writes.
        [DllImport("winmm.dll", EntryPoint = "PlaySoundA", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern bool PlaySoundNative(IntPtr data, IntPtr module, uint flags);

        private const uint SndAsync = 0x0001;
        private const uint SndMemory = 0x0004;
        private const uint SndNoDefault = 0x0002;
        private const uint SndLoop = 0x0008;
        private const uint SndPurge = 0x0040;
        private const uint SndNoStop = 0x0010;

        private const int SampleRate = 44100;

        /// <summary>Peak sample value of a fully turned up sound (about -2 dBFS).</summary>
        private const double SoundsReal = 0.8;

        private static readonly Dictionary<string, (double F, double Ms)[]> Notes = new()
        {
            // playful little pops and chirps, tuned to land together nicely
            ["click"] = new[] { (1174.7, 40.0) },                                     // D6
            ["tap"] = new[] { (1568.0, 26.0), (1760.0, 32.0) },                       // G6 A6
            ["pet"] = new[] { (1174.7, 50.0), (1568.0, 50.0), (2093.0, 85.0) },       // D6 G6 C7
            ["happy"] = new[] { (1046.5, 45.0), (1318.5, 45.0), (1568.0, 60.0), (2093.0, 100.0) },
            ["eat"] = new[] { (784.0, 50.0), (1046.5, 50.0), (1318.5, 70.0) },       // G5 C6 E6
            ["coin"] = new[] { (1760.0, 45.0), (2349.3, 85.0) },                     // A6 D7
            ["buy"] = new[] { (1318.5, 42.0), (1760.0, 42.0), (2093.0, 75.0) },
            ["error"] = new[] { (392.0, 110.0), (311.1, 150.0) },                    // plain, no vibrato
            ["sleep"] = new[] { (659.3, 120.0), (523.3, 150.0), (392.0, 220.0) },
            ["wake"] = new[] { (523.3, 75.0), (659.3, 75.0), (784.0, 75.0), (1046.5, 130.0) },
            ["evolve"] = new[] { (784.0, 75.0), (1046.5, 75.0), (1318.5, 75.0), (1568.0, 75.0), (2093.0, 180.0) },
            ["achieve"] = new[] { (880.0, 65.0), (1174.7, 65.0), (1568.0, 65.0), (2093.0, 130.0), (2637.0, 140.0) },
            ["bubble"] = new[] { (2217.5, 26.0), (2637.0, 26.0), (3136.0, 42.0) },
            ["hatch"] = new[] { (1046.5, 45.0), (1318.5, 45.0), (1760.0, 55.0), (2093.0, 110.0) },
            // a slow, low bell for a buddy who has gone. soft on purpose, nothing scary
            ["sad"] = new[] { (659.3, 220.0), (523.3, 240.0), (440.0, 260.0), (392.0, 520.0) },
            ["win"] = new[] { (1046.5, 75.0), (1318.5, 75.0), (1568.0, 75.0), (2093.0, 220.0) },
            ["lose"] = new[] { (523.3, 85.0), (440.0, 85.0), (349.2, 160.0) },
            ["flip"] = new[] { (880.0, 36.0), (1174.7, 36.0) },
            ["pop"] = new[] { (1568.0, 32.0) }
        };

        /// <summary>Voices that should stay flat and serious.</summary>
        private static readonly HashSet<string> Plain = new() { "error", "lose", "sad" };

        private static readonly Dictionary<string, byte[]> Cache = new();

        /// <summary>How much audio the cache is holding, so it is bounded by weight and not by count.</summary>
        private static long CacheSamples;

        /// <summary>The buffer PlaySound is using right now. Held here so it can never be collected.</summary>
        private static byte[]? _playing;

        // PlaySound reads these buffers straight from memory, so they must stay pinned while playing
        private static byte[]? _musicWav;   // looped tune, held for the whole session
        private static byte[]? _effectsWav; // one-shot blip, held until the next one

        // ------------------------------------------------------------------ channels
        /// <summary>Everything the player can tune in Settings.</summary>
        public sealed class Mix
        {
            public bool Effects = true;        // blips, chirps, coins
            public double EffectsVolume = 0.7; // 0..1
            public double MusicVolume = 0.5;   // 0..1, the welcome lullaby
            public bool Muted;                  // silence everything at once

            public Mix Clone() => new()
            {
                Effects = Effects,
                EffectsVolume = EffectsVolume,
                MusicVolume = MusicVolume,
                Muted = Muted
            };
        }

        private static Mix _mix = new();

        /// <summary>Clean samples of the playing loop, so its volume can change without a re-render.</summary>
        private static short[]? _musicRaw;
        private static string _liveKey = "";
        private static double _liveLevel;

        /// <summary>
        /// Remembers a rendered loop's samples at full scale, so any level can be cut from them.
        /// The buffer handed in has already been scaled by its render level; dividing that back out
        /// here is what stops the level from being applied twice (which faded the tune to nothing).
        /// </summary>
        private static void RememberRaw(byte[] wav, string key, double renderLevel)
        {
            int count = (wav.Length - 44) / 2;
            var raw = new short[count];
            double peak = 0;
            for (int i = 0; i < count; i++)
            {
                raw[i] = BitConverter.ToInt16(wav, 44 + i * 2);
                peak = Math.Max(peak, Math.Abs((double)raw[i]));
            }
            Peaks[key] = peak;
            // undo the render level so <see cref="_musicRaw"/> is the tune itself, in the same
            // units as Build's unscaled mix: |values| top out at SoundsReal * 32767
            double unscaled = renderLevel > 0.0001 ? 1.0 / Math.Clamp(renderLevel, 0, 1) : 1.0;
            if (unscaled != 1.0)
            {
                for (int i = 0; i < count; i++)
                    raw[i] = (short)Math.Clamp(raw[i] * unscaled, short.MinValue, short.MaxValue);
            }
            _musicRaw = raw;
            _liveKey = key;
            _liveLevel = renderLevel;
        }

        public static Mix Current => _mix.Clone();

        public static double EffectsGain => _mix.Muted || !_mix.Effects ? 0 : Math.Clamp(_mix.EffectsVolume, 0, 1);
        public static double MusicGain => _mix.Muted ? 0 : Math.Clamp(_mix.MusicVolume, 0, 1);

        /// <summary>Level for the tune that plays behind the buddy, so it never buries the chirps.</summary>
        public static double ScreenGain => _mix.Muted ? 0 : Math.Clamp(_mix.MusicVolume * 0.7, 0, 1);

        /// <summary>Applies settings, restarting the tune if its level changed while it was playing.</summary>
        public static void Apply(Mix mix)
        {
            string id = _wantedId;
            bool wasPlaying = MusicPlaying;
            _mix = mix.Clone();
            if (_mix.Muted || (id == "menu-music" && MusicGain <= 0.001) ||
                (id != "menu-music" && ScreenGain <= 0.001))
            {
                MusicPlaying = false;
                return;
            }
            if (!_musicWanted) return;
            if (wasPlaying)
            {
                // already running: rescale the samples it is playing from, never re-render them.
                // a render is ~45ms of sine math, doubled when the loop has to restart
                if (!SetLiveVolume(id == "menu-music" ? MusicGain : ScreenGain))
                    StartMusic(id);
                return;
            }
            StartMusic(id);
        }

        /// <summary>Cuts the sound without forgetting which tune the player wanted.</summary>
        private static void Silence()
        {
            MusicPlaying = false;
            // SND_PURGE stops reading the buffer, and only then may it be released: clearing the
            // field first only drops a reference, the pinned block stays put until a collection, so
            // the purge sat waiting on its own buffer (~760ms every time the tune was restarted).
            GC.KeepAlive(_musicWav);
            HaltTune();
            if (_musicPin.IsAllocated) _musicPin.Free();
            _musicWav = null;
        }

        private const uint SndNoWait = 0x2000;

        /// <summary>
        /// Cuts the tune without a purge. SND_PURGE is a synchronous teardown of every sound the
        /// process owns and blocks the calling thread for about 780ms while a loop is playing, which
        /// froze the window and stopped the music whenever a slider was touched.
        /// </summary>
        private static void HaltTune()
        {
            if (_musicWav == null) return;
            GC.KeepAlive(_musicWav);
            try { PlaySoundNative(IntPtr.Zero, IntPtr.Zero, SndPurge); }
            catch { }
        }

        /// <summary>Auditions the current effects level.</summary>
        public static void Blip(string id) => Play(id, true);

        public static void Play(string id, bool enabled)
        {
            if (!enabled) return;
            // check for silence before rendering: a muted game should not build a wave at all
            if (EffectsGain <= 0.001) return;
            try
            {
                var wav = Wave(id, EffectsGain);
                if (wav == null) return;
                _effectsWav = wav;   // held, so the buffer outlives the call
                _playing = wav;
                // pin the buffer for the duration of the call: the interop reads it as raw memory,
                // so it must not move under the garbage collector mid-play
                var pin = GCHandle.Alloc(wav, GCHandleType.Pinned);
                try
                {
                    PlaySoundNative(pin.AddrOfPinnedObject(), IntPtr.Zero, SndMemory | SndAsync | SndNoDefault);
                }
                finally { pin.Free(); }
            }
            catch { /* never let audio break the pet */ }
        }

        /// <summary>Keeps the lullaby going: called from the frame loop twice a second, so it restarts if
        /// anything ever cut it short (a system sound, a device change) instead of going quiet for good.</summary>
        public static void KeepMusicAlive()
        {
            if (!_musicWanted) return;
            if (MusicPlaying) return;
            StartMusic(_wantedId);
        }

        /// <summary>Which loop is playing: the welcome lullaby, the title screen, or the buddy screen.</summary>
        private static string _wantedId = "menu-music";

        /// <summary>Starts the tune that belongs to the buddy screen (a no-op if it already is).</summary>
        public static void StartScreenMusic() => StartMusic("screen-music");

        /// <summary>True when the buddy-screen tune is the one playing (or waiting to play).</summary>
        public static bool ScreenMusicWanted => _musicWanted && _wantedId == "screen-music";

        /// <summary>Which loop the player wants: menu-music or screen-music.</summary>
        public static string WantedId => _wantedId;

        /// <summary>The player asked for music, whatever the mixer currently says.</summary>
        private static bool _musicWanted;

        /// <summary>Plays the welcome lullaby on repeat until it is stopped.</summary>
        public static void StartMusic(bool enabled = true) => StartMusic("menu-music", enabled);

        /// <summary>Plays one of the loops on repeat until it is stopped: menu-music or screen-music.</summary>
        public static void StartMusic(string id, bool enabled = true)
        {
            if (!enabled) return;
            // changing loop means cutting the old one, or the two would overlap. a new level for the
            // same loop is left to the caller, which replaces the buffer instead of purging
            bool sameLoop = MusicPlaying && _wantedId == id;
            if (MusicPlaying && !sameLoop) StopAll();

            _musicWanted = true;
            _wantedId = id;
            double gain = id == "screen-music" || id == "title-music" ? ScreenGain : MusicGain;
            if (gain <= 0.001) return;
            try
            {
                var wav = Wave(id, gain);
                if (wav == null) return;
                // Wave quantises the level to 5% steps, so the raw samples must be divided back out
                // by the step it really used. Passing the un-quantised gain left every loop slightly
                // quieter than the slider asked for, by a different factor at each step.
                int step = (int)Math.Round(Math.Clamp(gain, 0, 1) * 20);
                RememberRaw(wav, id + "#" + step, step / 20.0);
                MusicPlaying = true;
                // SND_MEMORY together with SND_LOOP plays the buffer on repeat for the whole session,
                // so the wave is kept in a field (never collected) until StopMusic purges it.
                _musicWav = wav;
                _playing = wav;
                _liveKey = id + "#" + step;
                // a freshly rendered loop is already at its level, but _musicRaw is the unscaled
                // sample set: forget the last applied level so the next slider move always rescales
                // it instead of trusting a buffer that was scaled for a different gain
                _lastLevel = double.NaN;
                _lastMix = null;
                IntPtr waveStart = Marshal.UnsafeAddrOfPinnedArrayElement(wav, 0);
                PlaySoundNative(waveStart, IntPtr.Zero, SndMemory | SndAsync | SndLoop | SndNoDefault);
            }
            catch { }
        }

        /// <summary>Silences every sound at once, the tune included.</summary>
        public static void StopAll()
        {
            MusicPlaying = false;
            // _musicWanted is left alone on purpose: it records that the player asked for music,
            // not that a buffer is currently running, so the frame loop can pick the tune back up
            // after anything that cut it short (a system sound, a device change).
            HaltTune();
            _musicWav = null;
        }

        public static void StopMusic() => StopAll();

        public static bool MusicPlaying { get; private set; }

        /// <summary>Holds the looped buffer still while winmm reads it.</summary>
        private static GCHandle _musicPin;

        /// <summary>
        /// The loudest sample of the tune as it is playing now, as a fraction of full scale. The
        /// self-test watches it while the music slider comes down, to prove the fade never kills it.
        /// </summary>
        public static double LivePeak
        {
            get
            {
                if (_musicWav == null) return 0;
                int peak = 0;
                for (int i = 44; i + 1 < _musicWav.Length; i += 2)
                    peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(_musicWav, i)));
                return peak / 32767.0;
            }
        }

        private static Mix? _lastMix;
        private static double _lastLevel = -1;

        /// <summary>The loudest raw sample of a rendered buffer, so its volume can be changed in place.</summary>
        private static readonly Dictionary<string, double> Peaks = new();

        /// <summary>
        /// Rescales a tune that is already playing, in place, instead of rendering it again: dragging
        /// a volume slider must not rebuild twenty seconds of audio for every pixel of the drag.
        /// </summary>
        public static bool SetLiveVolume(double musicLevel)
        {
            if (!MusicPlaying || _musicWav == null || _musicRaw == null) return false;
            // _musicRaw is unscaled, so its loudest sample is the tune's own peak
            var wanted = Math.Clamp(musicLevel, 0, 1);
            if (_lastMix != null && _lastMix.EffectsVolume == _mix.EffectsVolume && _lastMix.Effects == _mix.Effects &&
                Math.Abs(wanted - _lastLevel) < 0.0005) { _lastMix = _mix.Clone(); return true; }
            _lastMix = _mix.Clone();
            _lastLevel = wanted;
            double peak = 0;
            for (int i = 0; i < _musicRaw.Length; i++) peak = Math.Max(peak, Math.Abs((double)_musicRaw[i]));
            // _musicRaw is already at the tune's own scale (|x| tops out at SoundsReal * 32767),
            // so the slider must NOT be multiplied by SoundsReal again: doing that capped the loudest
            // setting at 80% and turned 50% into 40%, which is why dragging the slider barely changed
            // anything. Scale straight to the requested fraction of full scale.
            double gain = peak > 0 ? wanted * short.MaxValue / peak : 0;
            for (int i = 0; i < _musicRaw.Length; i++)
            {
                short v = (short)Math.Clamp(_musicRaw[i] * gain, short.MinValue, short.MaxValue);
                _musicWav[44 + i * 2] = (byte)(v & 0xFF);
                _musicWav[45 + i * 2] = (byte)((v >> 8) & 0xFF);
            }
            try
            {
                // the loop is read straight out of this buffer, so it has to stay put: a live tune
                // is pinned for as long as it plays, not just for the call
                _musicPin.Free();
                _musicPin = GCHandle.Alloc(_musicWav, GCHandleType.Pinned);
                PlaySoundNative(_musicPin.AddrOfPinnedObject(), IntPtr.Zero,
                    SndMemory | SndAsync | SndLoop | SndNoDefault);
            }
            catch { }
            return true;
        }

        /// <summary>
        /// Renders the short sounds the pet uses at one effects level, so the next time one plays the
        /// buffer is already there. Each is a few milliseconds of sine math, done once per drag step.
        /// </summary>
        public static void PreRenderEffects(IEnumerable<string> ids, double level)
        {
            foreach (var id in ids) Wave(id, level);
        }

        /// <summary>Renders a sound at the given level and keeps it, so sliders stay instant.</summary>
        public static byte[]? Wave(string id, double gain = 1.0)
        {
            int step = (int)Math.Round(Math.Clamp(gain, 0, 1) * 20);   // 5% steps
            string key = id + "#" + step;
            if (Cache.TryGetValue(key, out var cached)) return cached;

            // a tune is two seconds; a blip is a fraction of one, so the cap is by weight, and one
            // slider sweep does not throw the whole set away just to re-render it on the way back
            if (CacheSamples > 40L * 44100 * 2 * 20) { Cache.Clear(); CacheSamples = 0; }

            double level = step / 20.0;
            if (id == "menu-music")
            {
                var tune = Build(FullMenuTune(), level, key);
                Cache[key] = tune;
                CacheSamples += tune.Length;
                return tune;
            }
            if (id == "screen-music")
            {
                var tune = Build(ScreenTune(), level, key);
                Cache[key] = tune;
                CacheSamples += tune.Length;
                return tune;
            }
            if (id == "title-music")
            {
                var tune = Build(TitleTune(), level, key);
                Cache[key] = tune;
                CacheSamples += tune.Length;
                return tune;
            }
            if (!Notes.TryGetValue(id, out var notes)) return null;
            var built = Build(Voices(notes, !Plain.Contains(id)), level);
            Cache[key] = built;
                CacheSamples += built.Length;
            return built;
        }

        // ------------------------------------------------------------------ voices
        private sealed class MsSample
        {
            public long Start;
            public int Length;
            public double Freq, Amp, Decay, Vibrato, Bend;
            public bool Bell;
        }

        private static readonly int[] Melody =
        {
            // bar 1            bar 2             bar 3            bar 4
            76, 79, 84, 79,     81, 84, 88, 84,    79, 81, 83, 84,   81, 76, 72, 74,
            76, 79, 84, 86,     88, 84, 79, 76,    77, 81, 84, 88,   86, 84, 79, 76
        };

        private static readonly int[] Bass = { 48, 43, 41, 43 };   // C3 G2 F2 G2

        // the tune that greets you behind the buddy: brighter and a touch quicker than the welcome one
        private static readonly int[] ScreenMelody =
        {
            // bar 1            bar 2             bar 3             bar 4
            72, 76, 79, 84,     83, 79, 76, 79,    81, 84, 88, 91,   88, 84, 81, 79,
            72, 76, 79, 84,     86, 84, 81, 79,    77, 81, 84, 88,   84, 79, 76, 72
        };

        private static readonly int[] ScreenBass = { 48, 45, 41, 43 };   // C3 A2 F2 G2

        /// <summary>The buddy-screen tune: eight bars at 108 bpm, one seamless loop so it never seems to end.</summary>
        private static List<MsSample> ScreenTune()
        {
            const double beat = 60000.0 / 108.0;
            var list = new List<MsSample>();

            for (int i = 0; i < ScreenMelody.Length; i++)
            {
                double start = i * beat * 0.5;
                bool last = i % 4 == 3;
                list.Add(new MsSample
                {
                    Start = (long)(start * SampleRate / 1000.0),
                    Length = (int)((beat * (last ? 0.55 : 0.38)) * SampleRate / 1000.0),
                    Freq = Midi(ScreenMelody[i]),
                    Amp = last ? 1.25 : 1.0,
                    Decay = 4.4,
                    Vibrato = 0.6,
                    Bend = 1.03
                });

                // a soft shimmer an octave up on the off beats
                if (i % 2 == 1)
                {
                    list.Add(new MsSample
                    {
                        Start = (long)(start * SampleRate / 1000.0),
                        Length = (int)(beat * 0.8 * SampleRate / 1000.0),
                        Freq = Midi(ScreenMelody[i] + 12),
                        Amp = 0.3,
                        Decay = 3.2,
                        Bell = true
                    });
                }
            }

            for (int bar = 0; bar < ScreenBass.Length; bar++)
            {
                list.Add(new MsSample
                {
                    Start = (long)(bar * beat * 4 * SampleRate / 1000.0),
                    Length = (int)(beat * 3.8 * SampleRate / 1000.0),
                    Freq = Midi(ScreenBass[bar]),
                    Amp = 0.9,
                    Decay = 1.6,
                    Vibrato = 0.2
                });
            }

            return list;
        }

        private static readonly int[] TitleBass = { 45, 41, 43, 40 };   // A2 F2 G2 E2

        /// <summary>
        /// The title-screen tune: the room's lullaby at half speed, so coming back to the machine
        /// feels like settling in rather than starting work.
        /// </summary>
        private static List<MsSample> TitleTune()
        {
            const double beat = 60000.0 / 76.0;
            var list = new List<MsSample>();

            for (int i = 0; i < ScreenMelody.Length; i++)
            {
                // one note per beat, and the phrase's last note is left to ring out
                double start = i * beat;
                bool last = i % 4 == 3;
                list.Add(new MsSample
                {
                    Start = (long)(start * SampleRate / 1000.0),
                    Length = (int)(beat * (last ? 0.9 : 0.55) * SampleRate / 1000.0),
                    Freq = Midi(ScreenMelody[i]),
                    Amp = last ? 1.1 : 0.85,
                    Decay = 3.6,
                    Vibrato = 0.8,
                    Bend = 1.02
                });

                // a quiet bell on the down beat of each phrase
                if (i % 4 == 0)
                {
                    list.Add(new MsSample
                    {
                        Start = (long)(start * SampleRate / 1000.0),
                        Length = (int)(beat * 2.0 * SampleRate / 1000.0),
                        Freq = Midi(ScreenMelody[i] + 12),
                        Amp = 0.22,
                        Decay = 2.6,
                        Bell = true
                    });
                }
            }

            for (int bar = 0; bar < TitleBass.Length; bar++)
            {
                list.Add(new MsSample
                {
                    Start = (long)(bar * beat * 4 * SampleRate / 1000.0),
                    Length = (int)(beat * 3.9 * SampleRate / 1000.0),
                    Freq = Midi(TitleBass[bar]),
                    Amp = 0.95,
                    Decay = 1.4,
                    Vibrato = 0.15
                });
            }

            return list;
        }

        /// <summary>One pass of the tune, rendered as a whole loop with its own soft mix.</summary>
        private static List<MsSample> FullMenuTune()
        {
            const double beat = 60000.0 / 96.0;     // 96 bpm
            var list = new List<MsSample>();

            // the welcome tune: eight bars in F major, 96 bpm, soft bass, plucky melody, little bells.
            // melody: eight bars of four eighth notes, one per beat-half
            for (int i = 0; i < Melody.Length; i++)
            {
                double start = i * beat * 0.5;
                bool last = i % 4 == 3;
                list.Add(new MsSample
                {
                    Start = (long)(start * SampleRate / 1000.0),
                    Length = (int)((beat * (last ? 0.62 : 0.42)) * SampleRate / 1000.0),
                    Freq = Midi(Melody[i]),
                    Amp = last ? 1.2 : 1.0,   // relative only, the tune is normalised as a whole
                    Decay = 5.2,
                    Vibrato = 0.5,
                    Bend = 1.0
                });
                // a soft octave bell on the strong beats
                if (i % 4 == 0)
                {
                    list.Add(new MsSample
                    {
                        Start = (long)(start * SampleRate / 1000.0),
                        Length = (int)(beat * 1.6 * SampleRate / 1000.0),
                        Freq = Midi(Melody[i] + 12),
                        Amp = 0.35,
                        Decay = 2.6,
                        Bell = true
                    });
                }
            }

            // bass: one warm note per bar, two octaves down
            for (int bar = 0; bar < Bass.Length; bar++)
            {
                list.Add(new MsSample
                {
                    Start = (long)(bar * beat * 4 * SampleRate / 1000.0),
                    Length = (int)(beat * 3.6 * SampleRate / 1000.0),
                    Freq = Midi(Bass[bar]),
                    Amp = 0.8,
                    Decay = 1.5,
                    Vibrato = 0.2
                });
            }

            return list;
        }

        private static double Midi(int note) => 440.0 * Math.Pow(2, (note - 69) / 12.0);

        private static List<MsSample> Voices((double F, double Ms)[] notes, bool cute)
        {
            var list = new List<MsSample>();
            long at = 0;
            foreach (var (freq, ms) in notes)
            {
                list.Add(new MsSample
                {
                    Start = at,
                    Length = (int)(ms * SampleRate / 1000.0),
                    Freq = freq,
                    Amp = 1.0,        // relative only: every wave is normalised to its own peak
                    Decay = cute ? 3.4 : 0.2,
                    Vibrato = cute ? 0.55 : 0,
                    Bend = cute ? 1.035 : 1.0
                });
                at += (long)(ms * SampleRate / 1000.0) + (long)(SampleRate * (cute ? 0.016 : 0.012));
            }
            return list;
        }

        /// <summary>Mixes the notes into one WAV file.</summary>
        /// <summary>Renders every loop once at a couple of levels, so later steps only rescale.</summary>
        public static void PreRenderAll()
        {
            foreach (var id in new[] { "menu-music", "screen-music", "title-music" })
                foreach (var level in new[] { 0.2, 0.5, 0.8 }) Wave(id, level);
        }

        private static byte[] Build(List<MsSample> notes, double level, string? key = null)
        {
            long total = 0;
            foreach (var n in notes) total = Math.Max(total, n.Start + n.Length);
            total += SampleRate / 5;                        // a little tail so the last note fades out
            var mix = new double[total];

            foreach (var n in notes)
            {
                int attack = Math.Max(1, (int)(SampleRate * 0.004));
                int release = Math.Max(1, (int)(SampleRate * 0.045));
                double wobble = n.Vibrato;
                for (int i = 0; i < n.Length; i++)
                {
                    double t = i / (double)SampleRate;
                    double u = i / (double)n.Length;
                    double env = Math.Min(1.0, i / (double)attack) * Math.Min(1.0, (n.Length - i) / (double)release);
                    env *= Math.Exp(-n.Decay * u);
                    double glide = 1.0 + (n.Bend - 1.0) * Math.Exp(-24.0 * u);
                    double vib = 1.0 + wobble * 0.006 * Math.Sin(2 * Math.PI * 5.6 * t);
                    double phase = 2 * Math.PI * n.Freq * glide * vib * t;

                    double wave = n.Bell
                        ? Math.Sin(phase) * 0.6 + Math.Sin(phase * 2.01) * 0.25 + Math.Sin(phase * 3.02) * 0.12
                        : Math.Sin(phase) * 0.62 + Math.Sin(2 * phase) * 0.16 + Math.Sin(3 * phase) * 0.06;

                    mix[n.Start + i] += wave * env * n.Amp;
                }
            }

            // gentle low-pass so the sines stay soft, then normalise
            double prev = 0;
            for (int i = 0; i < mix.Length; i++)
            {
                mix[i] = mix[i] * 0.78 + prev * 0.22;
                prev = mix[i];
            }

            // normalise so the sound is as loud as it can be without clipping: a soft blip and the
            // lullaby both reach this level, then the slider scales it.
            double peak = 0;
            foreach (var v in mix) peak = Math.Max(peak, Math.Abs(v));
            double gain = peak > 0 ? SoundsReal / peak : 0;
            if (key != null) Peaks[key] = peak;
            gain *= Math.Clamp(level, 0, 1);

            using var msOut = new MemoryStream();
            using var bw = new BinaryWriter(msOut);
            int dataBytes = mix.Length * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            foreach (var v in mix) bw.Write((short)Math.Clamp(v * gain * short.MaxValue, short.MinValue, short.MaxValue));
            return msOut.ToArray();
        }
    }
}
