using UnityEngine;

/// <summary>
/// Team Shokunin: the sound of the restaurant.
///
/// Every sound in this file is generated at startup rather than imported. No
/// audio file is committed, nothing has to be licensed, and nobody can break
/// the game by forgetting to pull a folder of samples. It also means the music
/// is written in the same place as the rest of the game, in notes rather than
/// in a waveform.
///
/// The instruments are built with Karplus-Strong: fill a short buffer with
/// noise, then play it back on a loop while averaging each sample with the one
/// before it. The noise loses its high frequencies a little at a time, which is
/// exactly what a plucked string does, and the length of the buffer sets the
/// pitch. How fast it loses them is the difference between a koto, which rings,
/// and a shamisen, which snaps.
///
/// The notes come from the yo scale, the five note scale used in Japanese folk
/// music: D, E, G, A, C. Nothing in it can clash, so neither track has to
/// worry about harmony and both can be written as a list of beats.
///
/// There are two tracks, and which one is playing is the loudest thing the
/// game says about how much trouble the players are in. The title screen gets
/// a slow koto over a drone. The round itself gets the same instruments at
/// nearly twice the speed, with a taiko on every beat and the melody an octave
/// up, because a kitchen with five orders and a mouse on the counter should not
/// sound like a tea room. They crossfade, so neither one ever restarts.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninAudio : MonoBehaviour
{
    [Tooltip("The music. Turn it off while working on the kitchen.")]
    [Range(0f, 1f)] public float musicVolume = 0.30f;

    [Tooltip("Knife, plates, mice, mistakes.")]
    [Range(0f, 1f)] public float effectsVolume = 0.55f;

    [Tooltip("Seconds to cross from the title music to the cooking music.")]
    [Min(0.1f)] public float crossfadeSeconds = 0.7f;

    const int Rate = 44100;

    ShokuninGame game;
    ShokuninMice mice;

    AudioSource calmBed, rushBed, effects;
    float rushMix;

    AudioClip cut, grate, punyu, plate, miss, nearly, star, cleared, closed, back;
    AudioClip good, perfect, swat, squeakIn, squeakOut, chair, station;

    /// <summary>
    /// The mice belong to another member and have no event for one arriving or
    /// being cleared, so the live ones are counted instead. They are children
    /// of a single object, so this is a child count read once a frame, and it
    /// costs nothing. Counting rather than asking also means this file does not
    /// have to be changed when the mice are tuned.
    /// </summary>
    Transform pack;
    int miceSeen;
    float swungAt = -10f;

    /// <summary>So the station chime fires once, on the beat it starts.</summary>
    ShokuninGame.Pending heardWaiting = ShokuninGame.Pending.None;

    // The yo scale over two octaves, in hertz. Index 0 is D4.
    static readonly float[] Scale = { 293.665f, 329.628f, 391.995f, 440f,
                                      523.251f, 587.330f, 659.255f, 783.991f };

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        mice = GetComponent<ShokuninMice>();

        // A scene built from menu commands has no guarantee of a listener, and
        // without one every sound plays silently with no warning at all.
        if (FindAnyObjectByType<AudioListener>() == null)
        {
            var ears = Camera.main != null ? Camera.main.gameObject : gameObject;
            ears.AddComponent<AudioListener>();
        }

        calmBed = MakeBed(BuildCalm());
        rushBed = MakeBed(BuildRush());

        effects = gameObject.AddComponent<AudioSource>();
        effects.spatialBlend = 0f;
        effects.playOnAwake = false;

        BuildEffects();

        game.SliceCut += _ => Play(cut, 0.9f);
        game.WasabiPlaced += _ => Play(grate, 0.75f);

        // Soft fish onto packed rice. The one sound in the game that has to
        // feel like something landing on something yielding.
        game.TunaPlaced += _ => Play(punyu, 0.9f);
        game.SushiPlated += _ => Play(punyu, 0.7f);

        // The bright confirmation, once per finished piece, over whatever that
        // station's own sound was. Splitting the two means every station keeps
        // its own texture and still shares one unmistakable "that counted".
        game.PieceFinished += (_, wasPerfect) => Play(wasPerfect ? perfect : good, 0.85f);

        game.PlateServed += _ => Play(plate, 1f);
        game.PieceLost += _ => Play(miss, 0.9f);
        game.PieceNearly += _ => Play(nearly, 0.75f);
        game.StarLost += _ => Play(star, 1f);
        game.ChairChanged += up => { if (up) Play(chair, 0.9f); };
        game.SentBackToStart += () => Play(back, 0.8f);
        game.RoundEnded += ending => Play(ending == ShokuninGame.Phase.Cleared
                                        ? cleared : closed, 1f);

        if (mice != null) mice.TrunkSwung += OnTrunkSwung;
    }

    void OnDestroy()
    {
        if (mice != null) mice.TrunkSwung -= OnTrunkSwung;
    }

    AudioSource MakeBed(AudioClip clip)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
        source.playOnAwake = false;
        return source;
    }

    void OnEnable()
    {
        miceSeen = 0;
        pack = null;
    }

    void OnDisable()
    {
        if (calmBed != null) calmBed.Stop();
        if (rushBed != null) rushBed.Stop();
    }

    void Update()
    {
        Music();
        Mice();
        Station();
    }

    /// <summary>
    /// The chime for a station that has nothing left to do. The rules raise no
    /// event for it, so the waiting state is watched instead, which is the same
    /// thing the display does to put its hand off banner up.
    /// </summary>
    void Station()
    {
        var waiting = game.Waiting;
        if (waiting == heardWaiting) return;

        heardWaiting = waiting;
        if (waiting != ShokuninGame.Pending.None) Play(station, 0.95f);
    }

    /// <summary>
    /// Crosses between the two tracks. Both run the whole time and only the
    /// balance between them moves, so neither one ever restarts from the top
    /// and a stage that ends mid phrase does not cut the music off.
    /// </summary>
    void Music()
    {
        if (calmBed == null || rushBed == null) return;

        bool on = musicVolume > 0f;
        if (on && !calmBed.isPlaying) { calmBed.Play(); rushBed.Play(); }
        if (!on && calmBed.isPlaying) { calmBed.Stop(); rushBed.Stop(); }
        if (!on) return;

        bool cooking = game.CurrentPhase == ShokuninGame.Phase.Cooking;
        rushMix = Mathf.MoveTowards(rushMix, cooking ? 1f : 0f,
                                    Time.unscaledDeltaTime / crossfadeSeconds);

        calmBed.volume = musicVolume * (1f - rushMix);
        rushBed.volume = musicVolume * rushMix;
    }

    /// <summary>
    /// Watches the pack and squeaks when it changes. A mouse that disappears
    /// right after a swing was swatted and gets the hurt squeak. A mouse that
    /// disappears at any other time was cleared by the rules, which happens
    /// while the elephant walks back after a plate, and that is not something
    /// the players did, so it says nothing.
    /// </summary>
    void Mice()
    {
        if (mice == null) return;
        if (pack == null) pack = mice.transform.Find("Live Mice");
        if (pack == null) return;

        int now = pack.childCount;
        if (now > miceSeen) Play(squeakIn, 0.55f);
        else if (now < miceSeen && Time.time - swungAt < 0.45f)
        {
            // One squeak per mouse, capped, because clearing five at once
            // should sound like a crowd rather than like distortion.
            int hit = Mathf.Min(miceSeen - now, 3);
            for (int i = 0; i < hit; i++)
                effects.PlayOneShot(squeakOut,
                    Mathf.Clamp01(0.7f * effectsVolume) * (1f - i * 0.22f));
        }

        miceSeen = now;
    }

    void OnTrunkSwung(int side)
    {
        swungAt = Time.time;
        Play(swat, 0.8f);
    }

    void Play(AudioClip clip, float volume)
    {
        if (clip != null && effects != null && effectsVolume > 0f)
            effects.PlayOneShot(clip, Mathf.Clamp01(volume * effectsVolume));
    }

    // -------------------------------------------------- the title screen music

    /// <summary>
    /// Seventy two beats a minute, sixteen beats long. A koto, a taiko on the
    /// bar, and a drone. Written out as beats and scale positions so it can be
    /// changed by editing numbers.
    /// </summary>
    AudioClip BuildCalm()
    {
        const float beat = 60f / 72f;
        int length = Mathf.RoundToInt(16 * beat * Rate);
        var mix = new float[length];

        // beat, scale position, loudness.
        float[,] melody =
        {
            { 0.0f, 0, 1.00f }, { 1.5f, 3, 0.55f }, { 2.0f, 2, 0.80f }, { 3.0f, 1, 0.50f },
            { 4.0f, 5, 0.90f }, { 5.5f, 4, 0.55f }, { 6.0f, 3, 0.75f }, { 7.0f, 2, 0.45f },
            { 8.0f, 1, 0.90f }, { 9.5f, 2, 0.55f }, { 10.0f, 3, 0.80f }, { 11.0f, 4, 0.50f },
            { 12.0f, 5, 0.85f }, { 13.0f, 3, 0.55f }, { 14.0f, 2, 0.70f }, { 15.0f, 0, 0.45f },
        };

        for (int i = 0; i < melody.GetLength(0); i++)
            Pluck(mix, Mathf.RoundToInt(melody[i, 0] * beat * Rate),
                  Scale[(int)melody[i, 1]], 1.9f, melody[i, 2] * 0.5f, 0.9992f);

        for (int bar = 0; bar < 4; bar++)
        {
            Drum(mix, Mathf.RoundToInt(bar * 4 * beat * Rate), 0.40f, 96f, 54f);
            Drum(mix, Mathf.RoundToInt((bar * 4 + 2.5f) * beat * Rate), 0.16f, 96f, 54f);
        }

        Drone(mix, 0.055f, 0.040f);
        Seam(mix, Rate / 50);
        Soften(mix, 0.26f);
        Limit(mix);

        return Wrap("Shokunin music calm", mix);
    }

    // ------------------------------------------------------ the cooking music

    /// <summary>
    /// A hundred and thirty eight beats a minute. Same instruments and the same
    /// five notes, and it reads as panic rather than calm for four reasons:
    /// the melody is an octave up and runs in eighths instead of resting on
    /// downbeats, the strings are damped so they snap like a shamisen instead
    /// of ringing like a koto, there is a taiko on every single beat with
    /// offbeats between them, and a low string repeats underneath so the
    /// bottom of the mix never settles.
    /// </summary>
    AudioClip BuildRush()
    {
        const float beat = 60f / 138f;
        int length = Mathf.RoundToInt(16 * beat * Rate);
        var mix = new float[length];

        // beat, scale position, loudness. An octave above the calm track, in
        // eighths, with the downbeats accented and the offbeats ghosted so a
        // dense line still has a shape.
        float[,] melody =
        {
            { 0.0f, 0, 0.90f }, { 0.5f, 2, 0.45f }, { 1.0f, 3, 0.70f }, { 1.5f, 2, 0.40f },
            { 2.0f, 4, 0.80f }, { 2.5f, 3, 0.42f }, { 3.0f, 2, 0.66f }, { 3.5f, 1, 0.40f },

            { 4.0f, 3, 0.90f }, { 4.5f, 4, 0.45f }, { 5.0f, 5, 0.74f }, { 5.5f, 4, 0.40f },
            { 6.0f, 3, 0.78f }, { 6.5f, 2, 0.42f }, { 7.0f, 3, 0.64f }, { 7.5f, 4, 0.44f },

            { 8.0f, 5, 0.94f }, { 8.5f, 4, 0.46f }, { 9.0f, 3, 0.72f }, { 9.5f, 4, 0.40f },
            { 10.0f, 2, 0.78f }, { 10.5f, 3, 0.42f }, { 11.0f, 1, 0.64f }, { 11.5f, 2, 0.40f },

            { 12.0f, 0, 0.92f }, { 12.5f, 2, 0.46f }, { 13.0f, 3, 0.74f }, { 13.5f, 5, 0.48f },
            { 14.0f, 4, 0.84f }, { 14.5f, 3, 0.44f }, { 15.0f, 2, 0.70f }, { 15.5f, 0, 0.46f },
        };

        for (int i = 0; i < melody.GetLength(0); i++)
            Pluck(mix, Mathf.RoundToInt(melody[i, 0] * beat * Rate),
                  Scale[(int)melody[i, 1]] * 2f,      // an octave up
                  0.42f,                              // short, so notes do not pile up
                  melody[i, 2] * 0.30f,
                  0.9962f);                           // damped: a shamisen, not a koto

        // The low string underneath. Two notes a fifth apart, moving at the
        // end of each bar, which is what stops sixteen bars of the same figure
        // sounding like a loop.
        float[,] bass =
        {
            { 0.0f, 73.416f }, { 2.0f, 73.416f }, { 3.5f, 97.999f },
            { 4.0f, 73.416f }, { 6.0f, 65.406f }, { 7.5f, 97.999f },
            { 8.0f, 73.416f }, { 10.0f, 73.416f }, { 11.5f, 97.999f },
            { 12.0f, 65.406f }, { 14.0f, 73.416f }, { 15.5f, 97.999f },
        };

        for (int i = 0; i < bass.GetLength(0); i++)
            Pluck(mix, Mathf.RoundToInt(bass[i, 0] * beat * Rate),
                  bass[i, 1], 0.9f, 0.34f, 0.9990f);

        // A taiko on every beat and a lighter one between, which is the whole
        // difference between a kitchen working and a kitchen in trouble.
        for (int b = 0; b < 16; b++)
        {
            float level = b % 4 == 0 ? 0.42f : b % 2 == 0 ? 0.26f : 0.19f;
            Drum(mix, Mathf.RoundToInt(b * beat * Rate), level, 112f, 62f);
            Drum(mix, Mathf.RoundToInt((b + 0.5f) * beat * Rate), 0.10f, 150f, 110f);
        }

        // A small high wood tick riding on top, for the rattle of a busy
        // counter. Sparse enough to be felt and not heard.
        for (int b = 0; b < 16; b++)
            if (b % 4 == 3)
                Pluck(mix, Mathf.RoundToInt((b + 0.75f) * beat * Rate),
                      1760f, 0.07f, 0.16f, 0.968f);

        Drone(mix, 0.030f, 0.022f);
        Seam(mix, Rate / 60);

        // Less filtering than the calm track. Keeping the top end is what makes
        // a fast line read as urgent rather than as muddy.
        Soften(mix, 0.42f);
        Limit(mix);

        return Wrap("Shokunin music rush", mix);
    }

    // --------------------------------------------------------- the effects

    void BuildEffects()
    {
        // The knife. Mostly noise, shaped so the energy lands high up, which is
        // what a blade through fish sounds like rather than a thud.
        cut = Noise("Shokunin cut", 0.13f, 0.62f, 26f, 1f);

        // The grater, under the wasabi. Longer, rougher, and amplitude
        // modulated so it reads as a hand working back and forth.
        grate = Grate();

        // Fish onto rice. A pitch that bends upwards under a soft envelope is
        // what the ear hears as something landing on something springy, and a
        // crumb of noise on the front is the squash before the bounce.
        punyu = Punyu();

        // A plate going out. Two notes of the scale together, plus a bell well
        // above them, held long enough to feel like an announcement.
        plate = Pluck("Shokunin plate", new[] { 587.330f, 783.991f, 1174.659f },
                      1.5f, 0.42f, 0.9994f);

        // The confirmation on a finished piece. Two notes a fourth apart,
        // bright and over quickly, because it fires five times a plate and
        // anything longer would be in the way.
        good = Sequence("Shokunin good", new[] { 880f, 1174.659f },
                        0.055f, 0.3f, 0.30f);

        // The same thing, higher and with a third note, for a press that landed
        // in the middle of the green. Nothing in the rules depends on it. It is
        // there so that doing it well feels different from getting away with it.
        perfect = Sequence("Shokunin perfect",
                           new[] { 1046.502f, 1318.510f, 1760f },
                           0.05f, 0.34f, 0.28f);

        // A ruined piece. A dull knock with two notes falling away over it, so
        // it is unmistakably a failure without being painful forty times in a
        // round.
        miss = Failure();

        // A near miss. A woodblock tick, the cheapest possible way of saying
        // "that was close, go again".
        nearly = Pluck("Shokunin nearly", new[] { 1567.98f }, 0.09f, 0.34f, 0.972f);

        // A star gone. Two notes falling, which is the one place in the game
        // where the music is allowed to say something is wrong.
        star = Sequence("Shokunin star", new[] { 587.330f, 391.995f },
                        0.28f, 1.1f, 0.48f);

        // The trunk going through. Noise that opens up and shuts again inside a
        // fifth of a second, which is what a sweep through air sounds like.
        swat = Whoosh();

        // A mouse arriving: a short chirp that goes up. A mouse being swatted:
        // the same voice falling away, which is the oldest joke in cartoons and
        // works every time.
        squeakIn = Squeak("Shokunin squeak in", 1500f, 2100f, 0.11f, 0.34f);
        squeakOut = Squeak("Shokunin squeak out", 2000f, 650f, 0.2f, 0.4f);

        // The elephant getting up on the chair. A knock and a low thump, for
        // something heavy leaving the floor in a hurry.
        chair = Chair();

        // A station finished. Three notes up with a taiko under them: bigger
        // than the chime for one piece, smaller than clearing a stage, which
        // is exactly where finishing a station sits. It fills the beat the
        // elephant stands still for, so that beat does not sound like the game
        // having stopped.
        station = StationChime();

        // Stage cleared. The scale climbing.
        cleared = Sequence("Shokunin cleared",
                           new[] { 391.995f, 440f, 523.251f, 587.330f },
                           0.16f, 1.4f, 0.46f);

        // Shop closed. The scale falling, slower.
        closed = Sequence("Shokunin closed",
                          new[] { 440f, 391.995f, 329.628f, 293.665f },
                          0.26f, 1.6f, 0.44f);

        // Sent back for more fish. One low note, no drama. Going back is part
        // of the game, not a failure.
        back = Pluck("Shokunin back", new[] { 329.628f }, 0.7f, 0.38f, 0.9988f);
    }

    // ------------------------------------------------------- the instruments

    /// <summary>
    /// A plucked string, written into the mix at a sample offset. A buffer of
    /// noise one wavelength long is played on repeat, and each sample is
    /// averaged with the previous one as it goes past, so the sound loses its
    /// edge over time the way a string does. Damping below about 0.997 turns
    /// the koto into a shamisen.
    /// </summary>
    static void Pluck(float[] mix, int at, float hertz, float seconds,
                      float level, float damping)
    {
        int size = Mathf.Max(2, Mathf.RoundToInt(Rate / hertz));
        var ring = new float[size];
        var random = new System.Random(size * 7919 + at);
        for (int i = 0; i < size; i++) ring[i] = (float)(random.NextDouble() * 2.0 - 1.0);

        int total = Mathf.RoundToInt(seconds * Rate);
        float previous = 0f;
        for (int n = 0; n < total; n++)
        {
            int index = n % size;
            float value = (ring[index] + previous) * 0.5f * damping;
            ring[index] = value;
            previous = value;

            int target = at + n;
            if (target < 0 || target >= mix.Length) continue;

            // A plucked string is loudest at the start. Decay by itself is not
            // quite enough, so the whole note fades over its length as well.
            float fade = 1f - n / (float)total;
            mix[target] += value * level * fade * fade;
        }
    }

    /// <summary>
    /// A drum. A sine that falls from one pitch to another as it decays, with a
    /// short burst of noise on the front for the stick hitting the skin. The
    /// two pitches are what separates a floor taiko from a hand drum.
    /// </summary>
    static void Drum(float[] mix, int at, float level, float from, float to)
    {
        int total = Rate / 3;
        var random = new System.Random(at + 104729);
        int click = Mathf.Max(1, Rate / 220);
        float phase = 0f;

        for (int n = 0; n < total; n++)
        {
            int target = at + n;
            if (target < 0 || target >= mix.Length) continue;

            float through = n / (float)total;
            float decay = Mathf.Exp(-7f * through);
            phase += 2f * Mathf.PI * Mathf.Lerp(from, to, through) / Rate;

            float body = Mathf.Sin(phase) * decay;
            float hit = n < click
                ? (float)(random.NextDouble() * 2.0 - 1.0) * 0.5f * (1f - n / (float)click)
                : 0f;
            mix[target] += (body + hit) * level;
        }
    }

    /// <summary>
    /// A low hum under everything, two voices slightly apart so they beat
    /// against each other very slowly and the floor of the mix never sits
    /// perfectly still.
    /// </summary>
    static void Drone(float[] mix, float first, float second)
    {
        for (int n = 0; n < mix.Length; n++)
        {
            float t = n / (float)Rate;
            mix[n] += first * Mathf.Sin(2f * Mathf.PI * 73.416f * t);
            mix[n] += second * Mathf.Sin(2f * Mathf.PI * 73.9f * t);
        }
    }

    // ------------------------------------------------------- the short sounds

    /// <summary>One or more strings plucked at the same moment.</summary>
    static AudioClip Pluck(string name, float[] hertz, float seconds,
                           float level, float damping)
    {
        var data = new float[Mathf.RoundToInt(seconds * Rate)];
        foreach (float note in hertz) Pluck(data, 0, note, seconds, level, damping);

        Seam(data, Rate / 400);
        Limit(data);
        return Wrap(name, data);
    }

    /// <summary>The same strings, one after another.</summary>
    static AudioClip Sequence(string name, float[] hertz, float gap,
                              float seconds, float level)
    {
        var data = new float[Mathf.RoundToInt((seconds + gap * hertz.Length) * Rate)];
        for (int i = 0; i < hertz.Length; i++)
            Pluck(data, Mathf.RoundToInt(i * gap * Rate), hertz[i],
                  seconds, level, 0.9991f);

        Seam(data, Rate / 400);
        Limit(data);
        return Wrap(name, data);
    }

    /// <summary>
    /// Shaped noise. A one pole filter run forwards gives a dull sound and
    /// subtracted from the original gives a bright one, so one function covers
    /// both the knife and the grater by changing which side is kept.
    /// </summary>
    static AudioClip Noise(string name, float seconds, float level,
                           float decay, float brightness)
    {
        int length = Mathf.RoundToInt(seconds * Rate);
        var data = new float[length];
        var random = new System.Random(20261201);
        float low = 0f;

        for (int n = 0; n < length; n++)
        {
            float raw = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (raw - low) * 0.22f;
            float value = Mathf.Lerp(low, raw - low, brightness);
            data[n] = value * level * Mathf.Exp(-decay * n / (float)length * seconds * 8f);
        }

        Seam(data, Rate / 400);
        Limit(data);
        return Wrap(name, data);
    }

    /// <summary>
    /// The grater. Noise with its loudness swinging up and down about five
    /// times a second, which is roughly the rate of a hand working a grater.
    /// </summary>
    static AudioClip Grate()
    {
        int length = Mathf.RoundToInt(0.42f * Rate);
        var data = new float[length];
        var random = new System.Random(5150);
        float low = 0f;

        for (int n = 0; n < length; n++)
        {
            float raw = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (raw - low) * 0.30f;
            float t = n / (float)Rate;

            float stroke = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 5.5f * t));
            float envelope = Mathf.Min(1f, n / (Rate * 0.03f)) * (1f - n / (float)length);
            data[n] = (raw - low) * 0.34f * stroke * envelope;
        }

        Seam(data, Rate / 400);
        Limit(data);
        return Wrap("Shokunin grate", data);
    }

    /// <summary>
    /// Fish landing on rice. A sine bending upwards is heard as something
    /// springing back, and the short crumb of noise at the start is the squash
    /// before the spring. Keeping it under a sixth of a second is what stops it
    /// sounding like a cartoon.
    /// </summary>
    static AudioClip Punyu()
    {
        int length = Mathf.RoundToInt(0.15f * Rate);
        var data = new float[length];
        var random = new System.Random(4242);
        int squash = Rate / 500;
        float phase = 0f;
        float low = 0f;

        for (int n = 0; n < length; n++)
        {
            float through = n / (float)length;

            // Up, not down. A falling pitch is something deflating.
            phase += 2f * Mathf.PI * Mathf.Lerp(190f, 430f, Mathf.Sqrt(through)) / Rate;

            float raw = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (raw - low) * 0.18f;
            float squish = n < squash ? low * 0.5f * (1f - n / (float)squash) : 0f;

            // Soft at both ends, so there is no click to make it a knock.
            float envelope = Mathf.Sin(Mathf.PI * through);
            data[n] = (Mathf.Sin(phase) * 0.62f + squish) * envelope;
        }

        Seam(data, Rate / 600);
        Limit(data);
        return Wrap("Shokunin punyu", data);
    }

    /// <summary>
    /// A ruined piece. A knock whose pitch drops away, with two notes falling
    /// over the top of it so the ear is told twice.
    /// </summary>
    static AudioClip Failure()
    {
        int length = Mathf.RoundToInt(0.46f * Rate);
        var data = new float[length];
        var random = new System.Random(911);
        float phase = 0f;
        float low = 0f;

        int knock = Mathf.RoundToInt(0.3f * Rate);
        for (int n = 0; n < knock; n++)
        {
            float through = n / (float)knock;
            phase += 2f * Mathf.PI * Mathf.Lerp(196f, 78f, through) / Rate;

            float raw = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (raw - low) * 0.12f;

            data[n] = (Mathf.Sin(phase) * 0.5f + low * 0.7f) * Mathf.Exp(-9f * through) * 0.52f;
        }

        // A minor third falling. The one interval nobody has to be taught.
        Pluck(data, Rate / 60, 466.164f, 0.34f, 0.26f, 0.9975f);
        Pluck(data, Rate / 11, 369.994f, 0.34f, 0.24f, 0.9975f);

        Seam(data, Rate / 400);
        Limit(data);
        return Wrap("Shokunin miss", data);
    }

    /// <summary>
    /// The trunk through the air. Noise with a filter that opens and closes
    /// again, which is the sound of something passing rather than something
    /// starting or stopping.
    /// </summary>
    static AudioClip Whoosh()
    {
        int length = Mathf.RoundToInt(0.26f * Rate);
        var data = new float[length];
        var random = new System.Random(777);
        float low = 0f;

        for (int n = 0; n < length; n++)
        {
            float through = n / (float)length;

            // Wide open in the middle of the sweep and shut at both ends.
            float opening = Mathf.Lerp(0.05f, 0.5f, Mathf.Sin(Mathf.PI * through));

            float raw = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (raw - low) * opening;

            float envelope = Mathf.Sin(Mathf.PI * through);
            data[n] = (raw - low * 0.6f) * envelope * envelope * 0.5f;
        }

        Seam(data, Rate / 500);
        Limit(data);
        return Wrap("Shokunin swat", data);
    }

    /// <summary>
    /// A mouse. One voice with a hard edge on it, sliding from one pitch to
    /// another, with a fast wobble so it reads as an animal rather than as a
    /// test tone. Rising is a mouse arriving and falling is a mouse leaving in
    /// a hurry.
    /// </summary>
    static AudioClip Squeak(string name, float from, float to,
                            float seconds, float level)
    {
        int length = Mathf.RoundToInt(seconds * Rate);
        var data = new float[length];
        float phase = 0f;

        for (int n = 0; n < length; n++)
        {
            float t = n / (float)Rate;
            float through = n / (float)length;

            float hertz = Mathf.Lerp(from, to, through)
                        * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * 38f * t));
            phase += 2f * Mathf.PI * hertz / Rate;

            // Squared off a little. A pure sine at this pitch is a beep; a
            // waveform with corners on it is a voice.
            float wave = Mathf.Sin(phase);
            wave = Mathf.Sign(wave) * Mathf.Pow(Mathf.Abs(wave), 0.6f);

            float envelope = Mathf.Min(1f, through / 0.12f) * (1f - through) * (1f - through);
            data[n] = wave * envelope * level;
        }

        Seam(data, Rate / 700);
        Limit(data);
        return Wrap(name, data);
    }

    /// <summary>
    /// A station finished: three notes of the scale climbing, over one taiko.
    /// </summary>
    static AudioClip StationChime()
    {
        var data = new float[Mathf.RoundToInt(0.95f * Rate)];
        float[] notes = { 440f, 587.330f, 783.991f };
        for (int i = 0; i < notes.Length; i++)
            Pluck(data, Mathf.RoundToInt(i * 0.085f * Rate), notes[i],
                  0.75f, 0.30f, 0.9992f);

        Drum(data, 0, 0.34f, 120f, 60f);

        Seam(data, Rate / 400);
        Limit(data);
        return Wrap("Shokunin station", data);
    }

    /// <summary>The elephant up onto the chair: a knock, then a low thump.</summary>
    static AudioClip Chair()
    {
        var data = new float[Mathf.RoundToInt(0.5f * Rate)];
        Pluck(data, 0, 784f, 0.1f, 0.3f, 0.965f);
        Drum(data, Rate / 12, 0.42f, 130f, 58f);

        Seam(data, Rate / 500);
        Limit(data);
        return Wrap("Shokunin chair", data);
    }

    // ---------------------------------------------------------- the polish

    static AudioClip Wrap(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>Fades both ends, so a clip cannot start or stop on a click.</summary>
    static void Seam(float[] data, int samples)
    {
        int edge = Mathf.Min(samples, data.Length / 2);
        for (int n = 0; n < edge; n++)
        {
            float gain = n / (float)edge;
            data[n] *= gain;
            data[data.Length - 1 - n] *= gain;
        }
    }

    /// <summary>
    /// A one pole low pass over the whole mix. Karplus-Strong on its own is
    /// bright and a little glassy, and taking some of the top off is what turns
    /// it from a synthesiser into an instrument in a room.
    /// </summary>
    static void Soften(float[] data, float amount)
    {
        float low = 0f;
        for (int n = 0; n < data.Length; n++)
        {
            low += (data[n] - low) * amount;
            data[n] = low;
        }
    }

    /// <summary>
    /// Scales the whole buffer down if anything in it went past full scale.
    /// Adding waveforms together overflows easily, and an overflow in Unity is
    /// a hard clip that sounds like a broken speaker.
    /// </summary>
    static void Limit(float[] data)
    {
        float peak = 0f;
        for (int n = 0; n < data.Length; n++) peak = Mathf.Max(peak, Mathf.Abs(data[n]));
        if (peak <= 0.97f || peak <= 0f) return;

        float scale = 0.97f / peak;
        for (int n = 0; n < data.Length; n++) data[n] *= scale;
    }
}
