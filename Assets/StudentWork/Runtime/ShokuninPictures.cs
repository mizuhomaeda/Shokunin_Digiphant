using UnityEngine;

/// <summary>
/// The six pictures on the start screen: the three things that happen to a
/// plate, and the three things the players do with their hands.
///
/// They are drawn here rather than imported as image files for the same
/// reason the stars and the station arrows are. Nothing has to be exported,
/// named, placed in a folder and kept in step with the code, and the
/// colours come from the same numbers the stylesheet uses rather than from
/// whatever was in the file the day it was saved.
///
/// Each picture is written in its own flat coordinate space, measured in
/// design units with y running downwards, which is how the same shapes are
/// written in the mockup. The canvas converts that to pixels, so changing
/// the size a picture is drawn at changes nothing but how crisp it is.
/// </summary>
public static class ShokuninPictures
{
    // The five colours these pictures are allowed. Food is vermilion
    // everywhere in this game and a moving mark is gold everywhere, so
    // neither colour ever has two jobs.
    static readonly Color Ink = new Color(0.137f, 0.122f, 0.098f);
    static readonly Color Paper = new Color(0.972f, 0.961f, 0.929f);
    static readonly Color Fish = new Color(0.722f, 0.251f, 0.165f);
    static readonly Color Wasabi = new Color(0.310f, 0.480f, 0.275f);
    static readonly Color Gold = new Color(0.784f, 0.569f, 0.184f);
    static readonly Color Card = new Color(0.624f, 0.604f, 0.565f);

    static Texture2D knife, nigiri, plate, clap, sweep, prop;

    // ------------------------------------------------- what happens to a plate

    /// <summary>A knife over two cut slices. Drawn for a pale wood tile.</summary>
    public static Texture2D Knife()
    {
        if (knife != null) return knife;
        var c = new Canvas(400, 280, 200f);

        c.Rect(16f, 38f, 116f, 22f, 2f, Ink);
        c.Poly(Ink, 132f, 38f, 184f, 49f, 132f, 60f);
        c.Rect(16f, 62f, 80f, 12f, 5f, Fade(Ink, 0.45f));

        c.Rect(40f, 92f, 120f, 16f, 8f, Fish);
        c.Rect(40f, 114f, 120f, 16f, 8f, Fish);

        return knife = c.Bake("Shokunin Knife");
    }

    /// <summary>Rice, a dab of wasabi, and the fish going on top.</summary>
    public static Texture2D Nigiri()
    {
        if (nigiri != null) return nigiri;
        var c = new Canvas(400, 280, 200f);

        c.Rect(38f, 82f, 124f, 40f, 20f, Paper);
        c.Disc(100f, 70f, 11f, Wasabi);
        c.Rect(34f, 54f, 132f, 26f, 13f, Fish);

        return nigiri = c.Bake("Shokunin Nigiri");
    }

    /// <summary>Five finished pieces standing on the board they go out on.</summary>
    public static Texture2D Plate()
    {
        if (plate != null) return plate;
        var c = new Canvas(400, 280, 200f);

        for (int i = 0; i < 5; i++)
            c.Rect(20f + i * 34f, 60f, 26f, 32f, 13f, Fish);

        c.Rect(14f, 92f, 172f, 16f, 2f, Ink);
        c.Rect(34f, 108f, 18f, 16f, 2f, Ink);
        c.Rect(148f, 108f, 18f, 16f, 2f, Ink);

        return plate = c.Bake("Shokunin Plate");
    }

    // ------------------------------------------- what the players' hands do

    /// <summary>
    /// Two hands meeting, with the strike marked. A pictogram, so it is one
    /// silhouette per hand and nothing else: fingers, knuckles and a wrist
    /// drawn at this size turn into a smudge, and a smudge beside the words
    /// CLAP ON THE GREEN is worse than no picture at all.
    /// </summary>
    public static Texture2D Clap()
    {
        if (clap != null) return clap;
        var c = new Canvas(560, 320, 280f);

        // Both hands lean in towards the strike, which is what tells this
        // apart from two hands simply held up.
        c.Turn(-12f, 130f, 88f);
        c.Rect(26f, 56f, 104f, 62f, 20f, Paper);
        c.Rect(12f, 46f, 38f, 26f, 13f, Paper);
        c.Rect(30f, 118f, 56f, 34f, 10f, Paper);
        c.Straight();

        c.Turn(12f, 150f, 88f);
        c.Rect(150f, 56f, 104f, 62f, 20f, Paper);
        c.Rect(230f, 46f, 38f, 26f, 13f, Paper);
        c.Rect(194f, 118f, 56f, 34f, 10f, Paper);
        c.Straight();

        c.Line(140f, 46f, 140f, 16f, 7f, Gold);
        c.Line(116f, 54f, 94f, 28f, 7f, Gold);
        c.Line(164f, 54f, 186f, 28f, 7f, Gold);
        c.Line(100f, 78f, 72f, 68f, 7f, Gold);
        c.Line(180f, 78f, 208f, 68f, 7f, Gold);

        return clap = c.Bake("Shokunin Clap");
    }

    /// <summary>
    /// An open hand, with an arrow sweeping into it. The arrow is the part
    /// that does the work: a hand on its own says hand, and an arrow behind
    /// it says which way the hand goes.
    /// </summary>
    public static Texture2D Sweep()
    {
        if (sweep != null) return sweep;
        var c = new Canvas(560, 320, 280f);

        c.Rect(150f, 20f, 22f, 48f, 11f, Paper);
        c.Rect(176f, 10f, 22f, 58f, 11f, Paper);
        c.Rect(202f, 14f, 22f, 54f, 11f, Paper);
        c.Rect(228f, 24f, 22f, 44f, 11f, Paper);
        c.Rect(150f, 58f, 100f, 56f, 20f, Paper);

        c.Turn(-22f, 144f, 82f);
        c.Rect(124f, 70f, 40f, 24f, 12f, Paper);
        c.Straight();

        c.Rect(180f, 110f, 44f, 36f, 10f, Paper);

        c.Line(16f, 118f, 50f, 104f, 9f, Gold);
        c.Line(50f, 104f, 82f, 88f, 9f, Gold);
        c.Line(82f, 88f, 110f, 70f, 9f, Gold);
        c.Poly(Gold, 140f, 58f, 102f, 46f, 104f, 86f);

        return sweep = c.Bake("Shokunin Sweep");
    }

    /// <summary>
    /// A card held up to the camera with a knife printed on it.
    ///
    /// The card is grey and the hand is white rather than both being white,
    /// because the fingers come over the front of the card and white on white
    /// is a hand that is not there.
    /// </summary>
    public static Texture2D Prop()
    {
        if (prop != null) return prop;
        var c = new Canvas(560, 320, 280f);

        c.Rect(104f, 12f, 150f, 104f, 4f, Card);

        c.Rect(118f, 44f, 78f, 15f, 2f, Ink);
        c.Poly(Ink, 196f, 44f, 232f, 51.5f, 196f, 59f);
        c.Rect(118f, 61f, 52f, 10f, 5f, Fade(Ink, 0.55f));

        c.Rect(34f, 52f, 72f, 52f, 18f, Paper);
        c.Rect(54f, 34f, 32f, 20f, 10f, Paper);
        c.Rect(96f, 40f, 46f, 18f, 9f, Paper);
        c.Rect(96f, 64f, 50f, 18f, 9f, Paper);
        c.Rect(96f, 88f, 44f, 18f, 9f, Paper);
        c.Rect(40f, 104f, 52f, 38f, 10f, Paper);

        c.Line(258f, 38f, 274f, 26f, 7f, Gold);
        c.Line(262f, 64f, 278f, 60f, 7f, Gold);

        return prop = c.Bake("Shokunin Prop");
    }

    static Color Fade(Color colour, float alpha)
    {
        colour.a *= alpha;
        return colour;
    }

    // ---------------------------------------------------------- the canvas

    /// <summary>
    /// Somewhere to draw flat shapes with clean edges.
    ///
    /// Every shape is measured as a distance rather than filled in, so the
    /// edge of a shape can be half covered and comes out smooth instead of
    /// stepped. At the sizes these pictures are drawn, a stepped edge is
    /// the difference between a hand and a smudge.
    /// </summary>
    sealed class Canvas
    {
        readonly int width, height;
        readonly Color[] pixels;
        readonly float scale;

        float turn;                 // degrees, anticlockwise on screen
        Vector2 pivot;

        public Canvas(int width, int height, float unitsWide)
        {
            this.width = width;
            this.height = height;

            scale = width / unitsWide;
            pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(0f, 0f, 0f, 0f);
        }

        /// <summary>Everything drawn next is turned about this point.</summary>
        public void Turn(float degrees, float x, float y)
        {
            turn = degrees;
            pivot = new Vector2(x, y);
        }

        /// <summary>Back to drawing square.</summary>
        public void Straight()
        {
            turn = 0f;
        }

        public void Rect(float x, float y, float w, float h, float radius, Color colour)
        {
            radius = Mathf.Min(radius, Mathf.Min(w, h) * 0.5f);
            var middle = new Vector2(x + w * 0.5f, y + h * 0.5f);
            var half = new Vector2(w * 0.5f - radius, h * 0.5f - radius);

            Fill(x - 2f, y - 2f, x + w + 2f, y + h + 2f, point =>
            {
                float dx = Mathf.Max(Mathf.Abs(point.x - middle.x) - half.x, 0f);
                float dy = Mathf.Max(Mathf.Abs(point.y - middle.y) - half.y, 0f);
                return new Vector2(dx, dy).magnitude - radius;
            }, colour);
        }

        public void Disc(float x, float y, float radius, Color colour)
        {
            var middle = new Vector2(x, y);
            Fill(x - radius - 2f, y - radius - 2f, x + radius + 2f, y + radius + 2f,
                 point => (point - middle).magnitude - radius, colour);
        }

        /// <summary>A line with rounded ends, given as a thickness not a radius.</summary>
        public void Line(float x1, float y1, float x2, float y2, float thickness, Color colour)
        {
            var a = new Vector2(x1, y1);
            var b = new Vector2(x2, y2);
            float radius = thickness * 0.5f;

            Fill(Mathf.Min(x1, x2) - thickness, Mathf.Min(y1, y2) - thickness,
                 Mathf.Max(x1, x2) + thickness, Mathf.Max(y1, y2) + thickness, point =>
            {
                var along = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(point - a, along) / Vector2.Dot(along, along));
                return (point - (a + along * t)).magnitude - radius;
            }, colour);
        }

        /// <summary>A straight sided shape, given as x, y, x, y and so on.</summary>
        public void Poly(Color colour, params float[] coordinates)
        {
            int count = coordinates.Length / 2;
            var shape = new Vector2[count];
            float left = float.MaxValue, top = float.MaxValue;
            float right = float.MinValue, bottom = float.MinValue;

            for (int i = 0; i < count; i++)
            {
                shape[i] = new Vector2(coordinates[i * 2], coordinates[i * 2 + 1]);
                left = Mathf.Min(left, shape[i].x);
                right = Mathf.Max(right, shape[i].x);
                top = Mathf.Min(top, shape[i].y);
                bottom = Mathf.Max(bottom, shape[i].y);
            }

            // A straight sided shape has no distance to measure, so this one
            // is sampled four times per pixel instead. Four is enough for
            // the one diagonal in these pictures, the point of the knife.
            Sample(left - 2f, top - 2f, right + 2f, bottom + 2f, shape, colour);
        }

        public Texture2D Bake(string name)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // ------------------------------------------------------------ inside

        delegate float Distance(Vector2 point);

        void Fill(float left, float top, float right, float bottom, Distance away, Color colour)
        {
            Walk(left, top, right, bottom, (point) =>
            {
                // Half a pixel either side of the edge is the band where a
                // pixel is partly covered.
                return Mathf.Clamp01(0.5f - away(point) * scale);
            }, colour);
        }

        void Sample(float left, float top, float right, float bottom, Vector2[] shape, Color colour)
        {
            float step = 0.25f / scale;
            Walk(left, top, right, bottom, (point) =>
            {
                int hits = 0;
                for (int s = 0; s < 4; s++)
                {
                    var at = new Vector2(point.x + (s % 2 == 0 ? -step : step),
                                         point.y + (s < 2 ? -step : step));
                    if (Inside(shape, at)) hits++;
                }
                return hits / 4f;
            }, colour);
        }

        delegate float Coverage(Vector2 point);

        void Walk(float left, float top, float right, float bottom, Coverage covered, Color colour)
        {
            // The box is in the shape's own space, so a turned shape needs
            // the box turned with it before it is worth looking at.
            if (!Mathf.Approximately(turn, 0f))
            {
                float reach = Mathf.Max(right - left, bottom - top);
                left -= reach; right += reach;
                top -= reach; bottom += reach;
            }

            int x0 = Mathf.Max(0, Mathf.FloorToInt(left * scale));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(right * scale));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(top * scale));
            int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(bottom * scale));

            float radians = turn * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    // Design units, y downwards, at the middle of the pixel.
                    var point = new Vector2((x + 0.5f) / scale, (y + 0.5f) / scale);

                    if (!Mathf.Approximately(turn, 0f))
                    {
                        var from = point - pivot;
                        point = pivot + new Vector2(from.x * cos + from.y * sin,
                                                   -from.x * sin + from.y * cos);
                    }

                    float alpha = covered(point);
                    if (alpha <= 0f) continue;
                    Blend(x, y, colour, alpha * colour.a);
                }
            }
        }

        void Blend(int x, int y, Color colour, float alpha)
        {
            // SetPixel counts rows from the bottom of the picture and these
            // shapes are written with y downwards, so the row is flipped
            // here. Everything above can be read the way it is drawn.
            int index = (height - 1 - y) * width + x;
            var under = pixels[index];

            float over = alpha + under.a * (1f - alpha);
            if (over <= 0f) { pixels[index] = new Color(0f, 0f, 0f, 0f); return; }

            var mixed = (new Vector3(colour.r, colour.g, colour.b) * alpha
                       + new Vector3(under.r, under.g, under.b) * under.a * (1f - alpha)) / over;
            pixels[index] = new Color(mixed.x, mixed.y, mixed.z, over);
        }

        static bool Inside(Vector2[] shape, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
            {
                if ((shape[i].y > point.y) == (shape[j].y > point.y)) continue;
                float cross = (shape[j].x - shape[i].x) * (point.y - shape[i].y)
                            / (shape[j].y - shape[i].y) + shape[i].x;
                if (point.x < cross) inside = !inside;
            }
            return inside;
        }
    }
}
