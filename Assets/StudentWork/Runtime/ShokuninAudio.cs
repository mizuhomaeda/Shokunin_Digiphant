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
/// The music is a koto, built with Karplus-Strong: fill a short buffer with
/// noise, then play it back on a loop while averaging each sample with the one
/// before it. The noise loses its high frequencies a little at a time, which is
/// exactly what a plucked string does, and the length of the buffer sets the
/// pitch. Fifteen lines of arithmetic sound closer to a real string than a
/// stack of sine waves ever does.
///
/// The notes come from the yo scale, the five note scale used in Japanese folk
/// music: D, E, G, A, C. Nothing in it can clash, so a sparse melody over a low
/// drone stays out of the way of a game that people are shouting over.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninAudio : MonoBehaviour
{
    [Tooltip("The music. Turn it off while working on the kitchen.")]
    [Range(0f, 1f)] public float musicVolume = 0.30f;

    [Tooltip("Knife, plates, mistakes.")]
    [Range(0f, 1f)] public float effectsVolume = 0.55f;

    const int Rate = 44100;

    // 72 beats per minute. Slow enough that a sparse melody reads as calm
    // rather than as a gap waiting to be filled.
    const float Beat = 60f / 72f;
    const int Beats = 16;

    ShokuninGame game;
    AudioSource music, effects;

    AudioClip cut, grate, place, plate, miss, nearly, star, cleared, closed, back;

    // The yo scale over two octaves, in hertz. Index 0 is D4.
    static readonly float[] Scale = { 293.665f, 329.628f, 391.995f, 440f,
                                      523.251f, 587.330f, 659.255f, 783.991f };

    void Awake()
    {
        game = GetComponent<ShokuninGame>();

        // A scene built from menu commands has no guarantee of a listener, and
        // without one every sound plays silently with no warning at all.
        if (FindAnyObjectByType<AudioListener>() == null)
        {
            var ears = Camera.main != null ? Camera.main.gameObject : gameObject;
            ears.AddComponent<AudioListener>();
        }

        music = gameObject.AddComponent<AudioSource>();
        music.clip = BuildMusic();
        music.loop = true;
        music.spatialBlend = 0f;
        music.volume = musicVolume;
        music.playOnAwake = false;

        effects = gameObject.AddComponent<AudioSource>();
        effects.spatialBlend = 0f;
        effects.playOnAwake = false;

        BuildEffects();

        game.SliceCut += _ => Play(cut, 0.9f);
        game.WasabiPlaced += _ => Play(grate, 0.75f);
        game.TunaPlaced += _ => Play(place, 0.8f);
        game.SushiPlated += _ => Play(place, 0.7f);
        game.PlateServed += _ => Play(plate, 1f);
        game.PieceLost += _ => Play(miss, 0.85f);
        game.PieceNearly += _ => Play(nearly, 0.7f);
        game.StarLost += _ => Play(star, 1f);
        game.SentBackToStart += () => Play(back, 0.8f);
        game.RoundEnded += ending => Play(ending == ShokuninGame.Phase.Cleared
                                        ? cleared : closed, 1f);
    }

    void OnEnable()
    {
        if (music != null && musicVolume > 0f) music.Play();
    }

    void OnDisable()
    {
        if (music != null) music.Stop();
    }

    void Update()
    {
        if (music == null) return;

        // Read from the Inspector every frame so the balance can be set while
        // the game is running, which is the only practical way to mix it.
        music.volume = musicVolume;
        if (musicVolume > 0f && !music.isPlaying) music.Play();
        if (musicVolume <= 0f && music.isPlaying) music.Stop();
    }

    void Play(AudioClip clip, float volume)
    {
        if (clip != null && effects != null && effectsVolume > 0f)
            effects.PlayOneShot(clip, Mathf.Clamp01(volume * effectsVolume));
    }

    // ----------------------------------------------------------- the music

    /// <summary>
    /// One sixteen beat phrase that loops. The melody is written out as beats
    /// and scale positions, so it can be changed by editing numbers.
    /// </summary>
    AudioClip BuildMusic()
    {
        int length = Mathf.RoundToInt(Beats * Beat * Rate);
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
        {
            int at = Mathf.RoundToInt(melody[i, 0] * Beat * Rate);
            Pluck(mix, at, Scale[(int)melody[i, 1]], 1.9f, melody[i, 2] * 0.5f, 0.9992f);
        }

        // A taiko on the first beat of each group of four, and a quieter one
        // off the beat between them, which is what keeps a slow phrase moving.
        for (int bar = 0; bar < 4; bar++)
        {
            Drum(mix, Mathf.RoundToInt(bar * 4 * Beat * Rate), 0.40f);
            Drum(mix, Mathf.RoundToInt((bar * 4 + 2.5f) * Beat * Rate), 0.16f);
        }

        // A low drone under everything, two voices slightly apart so they beat
        // against each other very slowly and the floor of the mix never sits
        // perfectly still.
        for (int n = 0; n < length; n++)
        {
            float t = n / (float)Rate;
            mix[n] += 0.055f * Mathf.Sin(2f * Mathf.PI * 73.416f * t);
            mix[n] += 0.040f * Mathf.Sin(2f * Mathf.PI * 73.9f * t);
        }

        // The loop has to meet itself without a click, so the first and last
        // fiftieth of a second are faded.
        Seam(mix, Rate / 50);
        Soften(mix, 0.26f);
        Limit(mix);

        var clip = AudioClip.Create("Shokunin music", length, 1, Rate, false);
        clip.SetData(mix, 0);
        return clip;
    }

    /// <summary>
    /// A plucked string, written into the mix at a sample offset. A buffer of
    /// noise one wavelength long is played on repeat, and each sample is
    /// averaged with the previous one as it goes past, so the sound loses its
    /// edge over time the way a string does.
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
    /// A taiko. A low sine that falls in pitch as it decays, with a short burst
    /// of noise on the front for the sound of the stick hitting the skin.
    /// </summary>
    static void Drum(float[] mix, int at, float level)
    {
        int total = Rate / 3;
        var random = new System.Random(at + 104729);
        float phase = 0f;
        for (int n = 0; n < total; n++)
        {
            int target = at + n;
            if (target < 0 || target >= mix.Length) continue;

            float through = n / (float)total;
            float decay = Mathf.Exp(-7f * through);
            phase += 2f * Mathf.PI * Mathf.Lerp(96f, 54f, through) / Rate;

            float body = Mathf.Sin(phase) * decay;
            float hit = n < Rate / 220
                ? (float)(random.NextDouble() * 2.0 - 1.0) * 0.5f * (1f - n / (Rate / 220f))
                : 0f;
            mix[target] += (body + hit) * level;
        }
    }

    // --------------------------------------------------------- the effects

    void BuildEffects()
    {
        // The knife. Mostly noise, shaped so the energy lands high up, which is
        // what a blade through fish sounds like rather than a thud.
        cut = Noise("Shokunin cut", 0.13f, 0.62f, 26f, 1f);

        // The grater, under the wasabi. Longer, rougher, and amplitude
        // modulated so it reads as a repeated back and forth rather than a
        // single hiss.
        grate = Grate();

        // Something soft set down on rice.
        place = Pluck("Shokunin place", new[] { 1174.6f }, 0.16f, 0.45f, 0.986f);

        // A plate going out. Two notes of the scale together, plus a bell well
        // above them, held long enough to feel like an announcement.
        plate = Pluck("Shokunin plate", new[] { 587.330f, 783.991f, 1174.659f },
                      1.5f, 0.42f, 0.9994f);

        // A ruined piece. Low, short, and dull on purpose: it has to be
        // obviously bad without being painful forty times in a round.
        miss = Thud();

        // A near miss. A woodblock tick, the cheapest possible way of saying
        // "that was close, go again".
        nearly = Pluck("Shokunin nearly", new[] { 1567.98f }, 0.09f, 0.34f, 0.972f);

        // A star gone. Two notes falling, which is the one place in the game
        // where the music is allowed to say something is wrong.
        star = Sequence("Shokunin star", new[] { 587.330f, 391.995f },
                        0.28f, 1.1f, 0.48f);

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

    /// <summary>One or more strings plucked at the same moment.</summary>
    static AudioClip Pluck(string name, float[] hertz, float seconds,
                           float level, float damping)
    {
        int length = Mathf.RoundToInt(seconds * Rate);
        var data = new float[length];
        foreach (float note in hertz)
            Pluck(data, 0, note, seconds, level, damping);

        Seam(data, Rate / 400);
        Limit(data);

        var clip = AudioClip.Create(name, length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>The same strings, one after another.</summary>
    static AudioClip Sequence(string name, float[] hertz, float gap,
                              float seconds, float level)
    {
        int length = Mathf.RoundToInt((seconds + gap * hertz.Length) * Rate);
        var data = new float[length];
        for (int i = 0; i < hertz.Length; i++)
            Pluck(data, Mathf.RoundToInt(i * gap * Rate), hertz[i],
                  seconds, level, 0.9991f);

        Seam(data, Rate / 400);
        Limit(data);

        var clip = AudioClip.Create(name, length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>
    /// Shaped noise. A one pole filter run forwards gives a dull sound and run
    /// against itself gives a bright one, so one function covers both the knife
    /// and the grater by changing which side of the filter is kept.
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

        var clip = AudioClip.Create(name, length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>
    /// The grater. Noise with its loudness swinging up and down about eleven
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
            float envelope = Mathf.Min(1f, n / (Rate * 0.03f))
                           * (1f - n / (float)length);
            data[n] = (raw - low) * 0.34f * stroke * envelope;
        }

        Seam(data, Rate / 400);
        Limit(data);

        var clip = AudioClip.Create("Shokunin grate", length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>Something dropped. A pitch that falls away under a dull knock.</summary>
    static AudioClip Thud()
    {
        int length = Mathf.RoundToInt(0.34f * Rate);
        var data = new float[length];
        var random = new System.Random(911);
        float phase = 0f;
        float low = 0f;

        for (int n = 0; n < length; n++)
        {
            float through = n / (float)length;
            phase += 2f * Mathf.PI * Mathf.Lerp(196f, 82f, through) / Rate;

            float raw = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (raw - low) * 0.12f;

            float decay = Mathf.Exp(-9f * through);
            data[n] = (Mathf.Sin(phase) * 0.5f + low * 0.7f) * decay * 0.55f;
        }

        Seam(data, Rate / 400);
        Limit(data);

        var clip = AudioClip.Create("Shokunin miss", length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ---------------------------------------------------------- the polish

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
    /// bright and a little glassy, and taking the top off is what turns it from
    /// a synthesiser into an instrument in a room.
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
