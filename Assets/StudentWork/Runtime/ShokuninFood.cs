using UnityEngine;

/// <summary>
/// Team Shokunin: what the food is made of.
///
/// Every piece of food in the kitchen was one flat colour, which is why the
/// tuna read as a piece of red plastic. A single flat colour has no variation
/// and no change in how it catches the light, and those two things are most of
/// what makes something look edible.
///
/// The pictures are generated here rather than downloaded, for two reasons.
/// Nobody has to remember to commit an image file, and a generated picture can
/// be regenerated at a different size or a different colour without anybody
/// opening an image editor. Both of these matter on a three person team where
/// everyone rebuilds the kitchen on their own machine.
///
/// The same generator is used by the kitchen builder in the editor, which saves
/// the result next to the materials, and by the live kitchen at play time, so
/// the tuna cut during a round matches the tuna sitting on the board.
/// </summary>
public static class ShokuninFood
{
    static Texture2D tuna, rice, wasabi;

    /// <summary>
    /// A cut face of tuna. An even red with the pale sinew running across it in
    /// smooth, regular, unbroken curves.
    ///
    /// The first attempt broke the lines up and varied them with noise, and it
    /// came out looking like a cut of beef: broken, uneven marbling reads as fat
    /// running through muscle. On a block of tuna the sinew is regular and runs
    /// the whole way across the cut, so the lines here are continuous, evenly
    /// spaced, and only gently bent. They are also kept pale and low in
    /// contrast, because strong white lines read as fat again.
    /// </summary>
    public static Texture2D Tuna(int size = 256)
    {
        if (tuna != null) return tuna;
        tuna = New("Tuna", size);

        // Deepened. The paler red was reading as beef as much as the broken
        // lines were: raw tuna is a dark, slightly blue red, and lean meat is
        // the lighter pinker one.
        var deep = new Color(0.56f, 0.13f, 0.15f);
        var bright = new Color(0.72f, 0.22f, 0.22f);
        // Close to the red it sits on, not white. The lines should be just
        // visible, because a strong pale line reads as fat rather than sinew.
        var sinew = new Color(0.86f, 0.60f, 0.58f);

        // The sinew runs at an angle across the cut, not straight along it.
        float angle = 22f * Mathf.Deg2Rad;
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;

                // Only a faint unevenness in the red. Any more than this and
                // the flesh starts to look like meat rather than fish.
                float shade = Perlin(u * 3.2f, v * 3.2f, 0f);
                var colour = Color.Lerp(deep, bright, Mathf.Clamp01(shade));

                // A regular set of bands, bent by one slow wave rather than by
                // noise, so every line is smooth and parallel to its neighbours.
                float along = u * cos + v * sin;
                float bend = Mathf.Sin(v * Mathf.PI * 2f) * 0.035f
                           + Mathf.Sin(u * Mathf.PI * 2f + 1.1f) * 0.022f;
                float bands = Mathf.Sin((along + bend) * 34f);

                // Only the crest of each band is kept, which leaves a thin
                // line. Nothing fades it along its length, so no line stops
                // part way across.
                float line = Mathf.InverseLerp(0.86f, 1f, bands);

                colour = Color.Lerp(colour, sinew, line * 0.25f);
                tuna.SetPixel(x, y, colour);
            }
        }

        tuna.Apply();
        return tuna;
    }

    /// <summary>
    /// Pressed sushi rice. Individual grains, each one a slightly different
    /// shade, with the gaps between them a little darker. Rice is almost white,
    /// so the only thing that reads at all is the grain, and a flat white
    /// surface reads as polystyrene.
    /// </summary>
    public static Texture2D Rice(int size = 256)
    {
        if (rice != null) return rice;
        rice = New("Rice", size);

        var gap = new Color(0.80f, 0.78f, 0.73f);
        var grain = new Color(0.98f, 0.97f, 0.93f);

        // The gaps between the grains are the background.
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float shade = Mathf.PerlinNoise(i % size * 0.08f, i / size * 0.08f);
            pixels[i] = Color.Lerp(gap, gap * 1.08f, shade);
        }

        // Grains are stamped one at a time from a fixed seed, so every member
        // of the team generates exactly the same rice.
        var random = new System.Random(20261201);
        int grains = size * size / 90;

        for (int g = 0; g < grains; g++)
        {
            float cx = (float)random.NextDouble() * size;
            float cy = (float)random.NextDouble() * size;
            float turn = (float)random.NextDouble() * Mathf.PI;
            float length = size * (0.030f + (float)random.NextDouble() * 0.013f);
            float width = length * 0.45f;
            float lit = 0.90f + (float)random.NextDouble() * 0.10f;

            Stamp(pixels, size, cx, cy, turn, length, width, grain * lit);
        }

        rice.SetPixels(pixels);
        rice.Apply();
        return rice;
    }

    /// <summary>
    /// One grain: an ellipse, brighter along its middle than at its edge, so it
    /// reads as a rounded thing lying on top of the others rather than a spot.
    /// </summary>
    static void Stamp(Color[] pixels, int size, float cx, float cy,
                      float turn, float length, float width, Color colour)
    {
        float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
        int reach = Mathf.CeilToInt(length) + 1;

        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                // Wrapped, so a grain near an edge continues on the other side
                // and the surface has no seam running down it.
                int x = ((int)cx + dx + size) % size;
                int y = ((int)cy + dy + size) % size;

                float along = (dx * cos + dy * sin) / length;
                float across = (-dx * sin + dy * cos) / width;
                float away = along * along + across * across;
                if (away > 1f) continue;

                // Brightest along the spine of the grain, falling off to the
                // edge, where a thin darker rim separates it from its neighbour.
                float dome = Mathf.Sqrt(1f - away);
                var lit = colour * (0.82f + dome * 0.22f);
                float edge = Mathf.InverseLerp(1f, 0.72f, away);

                int at = y * size + x;
                pixels[at] = Color.Lerp(pixels[at], lit, Mathf.Clamp01(edge));
            }
        }
    }

    /// <summary>
    /// The skin of a wasabi rhizome. A muted green that darkens in patches,
    /// covered in the small round scars left where the leaf stalks were cut
    /// off, which is what makes the surface read as rough rather than painted.
    ///
    /// The shape it goes on is a thin tapered root, closer to a carrot than to
    /// the knotted thing a real rhizome is. Reproducing the real shape would
    /// need a modelled mesh; a tapered root with a rough skin is close enough
    /// at the size it appears on screen.
    /// </summary>
    public static Texture2D Wasabi(int size = 256)
    {
        if (wasabi != null) return wasabi;
        wasabi = New("Wasabi", size);

        var dark = new Color(0.29f, 0.40f, 0.20f);
        var mid = new Color(0.47f, 0.60f, 0.30f);
        var pale = new Color(0.63f, 0.72f, 0.44f);

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;

                // Broad patches, then a fine grain over the top of them.
                float patch = Perlin(u * 5f, v * 5f, 3f);
                float grain = Perlin(u * 38f, v * 38f, 11f);

                var colour = Color.Lerp(dark, mid, Mathf.Clamp01(patch * 1.3f));
                colour = Color.Lerp(colour, pale, grain * 0.22f);

                // Fine rings around the root, which is how the skin of a
                // rhizome actually sits.
                float rings = Mathf.Sin(v * 120f + Perlin(u * 4f, v * 4f, 23f) * 5f);
                colour *= 0.94f + Mathf.InverseLerp(-1f, 1f, rings) * 0.12f;

                pixels[y * size + x] = colour;
            }
        }

        // The scars where the leaf stalks were trimmed off. A fixed seed, so
        // every member of the team generates the same root.
        var random = new System.Random(528);
        int scars = size * size / 1400;

        for (int i = 0; i < scars; i++)
        {
            float cx = (float)random.NextDouble() * size;
            float cy = (float)random.NextDouble() * size;
            float radius = size * (0.013f + (float)random.NextDouble() * 0.011f);
            Scar(pixels, size, cx, cy, radius, pale, dark);
        }

        wasabi.SetPixels(pixels);
        wasabi.Apply();
        return wasabi;
    }

    /// <summary>
    /// One leaf scar: a pale centre inside a darker ring, so it reads as a
    /// small dent in the skin rather than a dot painted on it.
    /// </summary>
    static void Scar(Color[] pixels, int size, float cx, float cy,
                     float radius, Color centre, Color rim)
    {
        int reach = Mathf.CeilToInt(radius) + 1;

        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                int x = ((int)cx + dx + size) % size;
                int y = ((int)cy + dy + size) % size;

                float away = new Vector2(dx, dy).magnitude / radius;
                if (away > 1f) continue;

                int at = y * size + x;
                // The outer third is the rim, the rest is the pale centre.
                var want = away > 0.66f ? rim : centre;
                float strength = away > 0.66f ? 0.75f : 0.55f;
                pixels[at] = Color.Lerp(pixels[at], want, strength);
            }
        }
    }

    /// <summary>
    /// A material carrying one of these pictures. Tuna is given a wetter
    /// surface than rice, because a cut face of fish catches the light and
    /// pressed rice does not.
    /// </summary>
    public static Material Make(string name, Texture2D map, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader) { name = name };

        Dress(material, map, smoothness);
        return material;
    }

    /// <summary>
    /// Puts the picture and the surface settings onto a material that may
    /// already exist. Written every time rather than only on creation, because
    /// a material asset that is already on disk is handed back untouched, and
    /// then a change made here never reaches the screen.
    /// </summary>
    public static void Dress(Material material, Texture2D map, float smoothness)
    {
        if (material == null) return;

        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", map);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", map);

        // White, so the picture is the only thing deciding the colour.
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);

        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
    }

    static Texture2D New(string name, int size)
    {
        return new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Repeat,
            anisoLevel = 4
        };
    }

    /// <summary>Noise with an offset, so several layers do not repeat each other.</summary>
    static float Perlin(float x, float y, float seed)
    {
        return Mathf.PerlinNoise(x + seed, y + seed * 1.7f);
    }
}
