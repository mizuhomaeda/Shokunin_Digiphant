using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Team Shokunin: what the players read while they cook.
///
/// The display itself is a UI Toolkit document, so the layout lives in
/// ShokuninHud.uxml and the look lives in ShokuninHud.uss. This file only
/// listens to the rules and switches style classes on and off. Nothing here
/// decides a colour, a size or a position; if the display needs to look
/// different, the stylesheet is the file to open.
///
/// It was drawn with OnGUI before, which is Unity's old debug interface. That
/// system has one built in font, no letter spacing and no real layout, so the
/// display could only ever look like a developer's overlay. Moving it here is
/// what makes a designed display possible at all.
///
/// Three pictures are still generated in code rather than imported: the star,
/// the dark wash under the top row, and the red glow that comes in from the
/// edges when a star is lost. Generating them means the display cannot break
/// because an image file was not committed, and all three are shapes a
/// gradient can describe exactly.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
[RequireComponent(typeof(UIDocument))]
public class ShokuninHud : MonoBehaviour
{
    [Tooltip("Draw the display. Turn it off while working on the kitchen.")]
    public bool show = true;

    [Tooltip("How long a message stays on screen, in seconds.")]
    [Min(0.4f)] public float messageSeconds = 2.2f;

    [Tooltip("Seconds left on the clock before the time turns red.")]
    [Min(1f)] public float lateSeconds = 30f;

    ShokuninGame game;
    ShokuninMeter meter;
    UIDocument document;

    VisualElement root, scrim, alarm, toast;
    VisualElement meterRoot, meterGood, meterWarn, meterGloss, meterFlare, meterMarker;
    VisualElement hint;
    Label toastLine, servedLabel, timeLabel, meterCaption, hintLine;
    readonly List<VisualElement> stars = new List<VisualElement>();
    readonly List<VisualElement> stations = new List<VisualElement>();

    string shownServed = "", shownTime = "";
    bool shownLate;
    bool built;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        meter = GetComponent<ShokuninMeter>();
        document = GetComponent<UIDocument>();

        game.StarLost += OnStarLost;
        game.PlateServed += pieces => Say(pieces + " SERVED", "good");
        game.SentBackToStart += () => Say("BACK TO THE START", "warn");
        game.RoundEnded += phase => Say(
            phase == ShokuninGame.Phase.Cleared ? "THE GUESTS ARE HAPPY" : "CLOSED",
            phase == ShokuninGame.Phase.Cleared ? "good" : "warn");
    }

    /// <summary>
    /// Finds the pieces of the document and fills in the parts that depend on
    /// the rules. UIDocument builds its tree in its own OnEnable, which may run
    /// after this component's, so this is called from Update until it works
    /// rather than once at startup.
    /// </summary>
    bool Build()
    {
        if (built) return true;
        if (document == null) return false;

        var tree = document.rootVisualElement;
        if (tree == null) return false;

        root = tree.Q("root");
        if (root == null) return false;

        scrim = root.Q("scrim");
        alarm = root.Q("alarm");
        toast = root.Q("toast");
        toastLine = root.Q<Label>("toast-line");
        servedLabel = root.Q<Label>("served");
        timeLabel = root.Q<Label>("time");

        meterRoot = root.Q("meter");
        meterCaption = root.Q<Label>("meter-caption");
        meterWarn = root.Q("meter-warn");
        meterGood = root.Q("meter-good");
        meterGloss = root.Q("meter-gloss");
        meterFlare = root.Q("meter-flare");
        meterMarker = root.Q("meter-marker");
        hint = root.Q("hint");
        hintLine = root.Q<Label>("hint-line");

        var row = root.Q("stars");

        // Everything the display needs is checked in one go, and anything
        // missing is named. The first version of this walked straight into the
        // elements it had just looked up, so one element renamed in the layout
        // file threw in Update on every single frame. Nothing was ever drawn
        // and the only clue was eleven thousand identical lines in the console.
        string missing = Missing(("scrim", scrim), ("alarm", alarm), ("toast", toast),
                                 ("toast-line", toastLine), ("served", servedLabel),
                                 ("time", timeLabel), ("meter", meterRoot),
                                 ("meter-caption", meterCaption), ("meter-warn", meterWarn),
                                 ("meter-good", meterGood), ("meter-gloss", meterGloss),
                                 ("meter-flare", meterFlare), ("meter-marker", meterMarker),
                                 ("hint", hint), ("hint-line", hintLine), ("stars", row));
        if (missing != null)
        {
            Debug.LogError("Shokunin: the display cannot be built. ShokuninHud.uxml "
                         + "has no element named " + missing + ". Nothing will be drawn.");
            return false;
        }

        scrim.style.backgroundImage = new StyleBackground(Images.DownwardWash(64));
        alarm.style.backgroundImage = new StyleBackground(Images.EdgeGlow(128));
        meterGloss.style.backgroundImage = new StyleBackground(Images.Gloss(96));
        meterFlare.style.backgroundImage = new StyleBackground(Images.Flare(128));
        meterFlare.style.unityBackgroundImageTintColor = Amber;

        // One star per star in the rules, so changing the number of stars in
        // the Inspector does not need the layout file changed as well.
        row.Clear();
        stars.Clear();
        var starImage = new StyleBackground(Images.Star(128));
        for (int i = 0; i < game.startingStars; i++)
        {
            var piece = new VisualElement { name = "star-" + i, pickingMode = PickingMode.Ignore };
            piece.AddToClassList("star");
            piece.AddToClassList("star--held");
            piece.style.backgroundImage = starImage;
            piece.style.unityBackgroundImageTintColor = Amber;
            row.Add(piece);
            stars.Add(piece);
        }

        // The arrow shape behind each step. One picture, tinted per step by the
        // stylesheet, stretched to the size the stylesheet gives the element.
        var arrowTexture = Images.StepArrow(256, 72);
        var arrow = new StyleBackground(arrowTexture);
        stations.Clear();
        for (int i = 0; i < ShokuninGame.StepCount; i++)
        {
            var mark = root.Q("station-" + i);
            if (mark == null) continue;
            mark.style.backgroundImage = arrow;
            stations.Add(mark);
        }

        built = true;

        // Says enough to tell a layout problem from a picture problem without
        // anybody having to guess at it again.
        var starTexture = Images.Star(128);
        Debug.Log("Shokunin: the display is live. "
                + stars.Count + " stars, " + stations.Count + " steps. "
                + "Star picture " + (starTexture == null ? "MISSING"
                    : starTexture.width + "x" + starTexture.height) + ", "
                + "step picture " + (arrowTexture == null ? "MISSING"
                    : arrowTexture.width + "x" + arrowTexture.height) + ". "
                + "Screen " + Screen.width + "x" + Screen.height + ".");
        return true;
    }

    /// <summary>The name of the first thing that was not found, or null.</summary>
    static string Missing(params (string name, VisualElement found)[] wanted)
    {
        for (int i = 0; i < wanted.Length; i++)
            if (wanted[i].found == null) return wanted[i].name;
        return null;
    }

    static readonly Color Amber = new Color(0.91f, 0.71f, 0.30f);
    static readonly Color Vermilion = new Color(0.84f, 0.27f, 0.19f);
    static readonly Color Ash = new Color(0.40f, 0.39f, 0.37f);

    void Update()
    {
        if (!Build() || root == null) return;

        root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show) return;

        ShowServed();
        ShowTime();
        ShowStations();
        ShowStars();
        ShowMeter();
        ShowHint();
    }

    // -------------------------------------------------------------- the meter

    /// <summary>
    /// Places the two coloured zones and the marker. Everything is set as a
    /// percentage of the bar, so none of this has to know how wide the bar
    /// actually is on screen, and the bar can be resized in the stylesheet
    /// without a line changing here.
    /// </summary>
    void ShowMeter()
    {
        bool uses = meter != null
                 && game.CurrentPhase == ShokuninGame.Phase.Cooking
                 && game.UsesMeter;

        meterRoot.EnableInClassList("meter--up", uses);
        if (!uses) return;

        bool live = game.MeterIsLive;
        meterRoot.EnableInClassList("meter--waiting", !live);

        meterCaption.text = !live ? "WAITING FOR THE PROP"
            : game.CurrentStep == ShokuninGame.Step.Roll && !game.WasabiIsOn
                ? "STOP ON THE GREEN"
                : "CLAP ON THE GREEN";

        if (!live) return;

        float centre = meter.ZoneCentre;
        float warn = meter.WarnHalf;
        float good = meter.GoodHalf;

        // The yellow band first, then the green one on top of the middle of it.
        meterWarn.style.left = Length.Percent((centre - warn) * 100f);
        meterWarn.style.width = Length.Percent(warn * 200f);

        meterGood.style.left = Length.Percent((centre - good) * 100f);
        meterGood.style.width = Length.Percent(good * 200f);

        // The glow is a fixed width, so it is pulled back by half of itself to
        // sit centred on the perfect zone.
        meterFlare.style.left = Length.Percent(centre * 100f);
        meterFlare.style.marginLeft = -90f;

        meterMarker.style.left = Length.Percent(meter.Marker * 100f);
        meterRoot.EnableInClassList("meter--perfect", meter.MarkerIsOnGreen);
    }

    // --------------------------------------------------------------- the hint

    void ShowHint()
    {
        string line = WhatToDoNow();
        bool any = !string.IsNullOrEmpty(line);

        hint.EnableInClassList("hint--up", any);
        if (any && hintLine.text != line) hintLine.text = line;
    }

    /// <summary>
    /// One line saying what the players have to do. It replaces the two blocks
    /// of text the meter and the floating food used to draw across the top of
    /// the screen, which landed on top of the stars and the clock.
    /// </summary>
    string WhatToDoNow()
    {
        if (game.CurrentPhase != ShokuninGame.Phase.Cooking) return "";
        if (game.OnChair) return "On the chair. The food is safe";
        if (game.Waiting != ShokuninGame.Pending.None) return "";

        if (!game.ReadyToWork)
            return "P3: hold up the " + game.NeededProp.ToString().ToLowerInvariant();

        if (game.DropIsLive)
            return game.CurrentStep == ShokuninGame.Step.Plate
                ? "Drop the sushi when it is over the tray"
                : "Drop the tuna when it is over a bed of rice";

        return "";
    }

    void ShowServed()
    {
        string text = game.PlatesServed + "/" + game.platesToClear;
        if (text == shownServed) return;
        shownServed = text;
        servedLabel.text = text;
        Beat(servedLabel);
    }

    void ShowTime()
    {
        int whole = Mathf.Max(0, Mathf.CeilToInt(game.TimeLeft));
        string text = (whole / 60) + ":" + (whole % 60).ToString("00");
        if (text != shownTime)
        {
            shownTime = text;
            timeLabel.text = text;
        }

        bool late = game.TimeLeft <= lateSeconds;
        if (late == shownLate) return;
        shownLate = late;
        timeLabel.EnableInClassList("figure--late", late);
    }

    /// <summary>A short swell on a number that has just changed.</summary>
    void Beat(VisualElement element)
    {
        element.AddToClassList("figure--beat");
        element.schedule.Execute(() => element.RemoveFromClassList("figure--beat"))
               .ExecuteLater(170);
    }

    void ShowStations()
    {
        int at = (int)game.CurrentStep;
        for (int i = 0; i < stations.Count; i++)
        {
            stations[i].EnableInClassList("station--here", i == at);
            stations[i].EnableInClassList("station--done", i < at);
        }
    }

    /// <summary>
    /// Puts a star back after a restart. Losing one is animated from the event
    /// instead, because an animation cannot be driven from a comparison that
    /// only says the count is different now.
    /// </summary>
    void ShowStars()
    {
        for (int i = 0; i < stars.Count; i++)
        {
            if (i >= game.Stars) continue;
            if (!stars[i].ClassListContains("star--lost")) continue;

            stars[i].RemoveFromClassList("star--lost");
            stars[i].RemoveFromClassList("star--popping");
            stars[i].AddToClassList("star--held");
            stars[i].style.unityBackgroundImageTintColor = Amber;
        }
    }

    /// <summary>
    /// A star going out, in three beats: it swells and turns white hot, then it
    /// goes the colour of tuna, then it darkens and tips over as it falls. The
    /// loss is something the players should see happen, rather than a star that
    /// is quietly already grey the next time anybody looks.
    /// </summary>
    void OnStarLost(int starsLeft)
    {
        Say("A MOUSE GOT THE FOOD", "warn");

        if (built && alarm != null)
        {
            alarm.AddToClassList("alarm--on");
            alarm.schedule.Execute(() => alarm.RemoveFromClassList("alarm--on"))
                 .ExecuteLater(90);
        }

        // The event reports how many are left, so the one that just went out is
        // the one sitting at that index.
        if (!built || starsLeft < 0 || starsLeft >= stars.Count) return;
        var star = stars[starsLeft];

        star.RemoveFromClassList("star--held");
        star.AddToClassList("star--popping");
        star.style.unityBackgroundImageTintColor = Color.white;

        star.schedule.Execute(() =>
        {
            star.style.unityBackgroundImageTintColor = Vermilion;
        }).ExecuteLater(170);

        star.schedule.Execute(() =>
        {
            star.RemoveFromClassList("star--popping");
            star.AddToClassList("star--lost");
            star.style.unityBackgroundImageTintColor = Ash;
        }).ExecuteLater(330);
    }

    void Say(string line, string tone)
    {
        if (!Build()) return;

        toastLine.text = line;
        toastLine.EnableInClassList("toast__line--warn", tone == "warn");
        toastLine.EnableInClassList("toast__line--good", tone == "good");

        toast.AddToClassList("toast--up");
        toast.schedule.Execute(() => toast.RemoveFromClassList("toast--up"))
             .ExecuteLater((long)(messageSeconds * 1000f));
    }

    // ------------------------------------------------- the generated pictures

    /// <summary>
    /// The three shapes the display needs that a gradient can describe exactly.
    /// They are built once each and shared by every element that uses them.
    /// </summary>
    static class Images
    {
        static Texture2D wash, glow, star, gloss, flare, arrow;

        /// <summary>Black at the top edge, clear further down.</summary>
        public static Texture2D DownwardWash(int height)
        {
            if (wash != null) return wash;
            wash = New(1, height);

            for (int y = 0; y < height; y++)
            {
                float down = 1f - y / (float)(height - 1);   // 0 at the top row
                // Raised to a power so the wash is strong where the text sits
                // and gone well before it reaches the counter.
                float alpha = Mathf.Pow(1f - down, 2.1f) * 0.78f;
                wash.SetPixel(0, y, new Color(0.03f, 0.04f, 0.06f, alpha));
            }

            wash.Apply();
            return wash;
        }

        /// <summary>Red at every edge of the screen, clear in the middle.</summary>
        public static Texture2D EdgeGlow(int size)
        {
            if (glow != null) return glow;
            glow = New(size, size);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // How far this pixel is from the nearest edge, as a share of
                    // half the picture. The nearest edge is what matters, so the
                    // glow hugs all four sides instead of the corners only.
                    float half = size * 0.5f;
                    float fromEdge = Mathf.Min(Mathf.Min(x, size - 1 - x),
                                               Mathf.Min(y, size - 1 - y)) / half;
                    float alpha = Mathf.Pow(1f - Mathf.Clamp01(fromEdge), 3.2f) * 0.62f;
                    glow.SetPixel(x, y, new Color(0.84f, 0.27f, 0.19f, alpha));
                }
            }

            glow.Apply();
            return glow;
        }

        /// <summary>
        /// Light falling across a bar: a highlight along the top edge, nothing
        /// through the middle, a shadow along the bottom. Laid over the whole
        /// timing bar, this is what turns flat coloured rectangles into
        /// something that reads as lit and slightly sunken.
        /// </summary>
        public static Texture2D Gloss(int height)
        {
            if (gloss != null) return gloss;
            gloss = New(1, height);

            for (int y = 0; y < height; y++)
            {
                // The texture's first row is the bottom of the picture, so the
                // highlight is written at the far end.
                float down = 1f - y / (float)(height - 1);
                Color pixel;

                if (down < 0.42f)
                {
                    float strength = Mathf.Pow(1f - down / 0.42f, 1.6f) * 0.30f;
                    pixel = new Color(1f, 1f, 1f, strength);
                }
                else
                {
                    float strength = Mathf.Pow((down - 0.42f) / 0.58f, 1.5f) * 0.34f;
                    pixel = new Color(0f, 0f, 0f, strength);
                }

                gloss.SetPixel(0, y, pixel);
            }

            gloss.Apply();
            return gloss;
        }

        /// <summary>
        /// A five sided box with a point on its right edge and a notch cut out
        /// of its left, so a row of them interlocks and reads as a sequence of
        /// steps. White, and tinted by the stylesheet.
        /// </summary>
        public static Texture2D StepArrow(int width, int height)
        {
            if (arrow != null) return arrow;
            arrow = New(width, height);

            float point = height * 0.5f;          // how far the point sticks out
            float half = height * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // How far along its own slope the pixel is, measured from
                    // the middle row outwards. Both the point and the notch are
                    // the same diagonal, which is what makes them interlock.
                    float fromMiddle = Mathf.Abs(y + 0.5f - half);
                    float rightEdge = width - point * (fromMiddle / half);
                    float leftEdge = point - point * (fromMiddle / half);

                    // Measured against the nearer edge, so the diagonals come
                    // out smooth rather than stepped.
                    float inside = Mathf.Min(rightEdge - (x + 0.5f), (x + 0.5f) - leftEdge);
                    float alpha = Mathf.Clamp01(inside);

                    arrow.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            arrow.Apply();
            return arrow;
        }

        /// <summary>A soft round glow, brightest in the middle.</summary>
        public static Texture2D Flare(int size)
        {
            if (flare != null) return flare;
            flare = New(size, size);

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float away = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - away), 2.6f);
                    flare.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            flare.Apply();
            return flare;
        }

        /// <summary>A five pointed star, white, on nothing.</summary>
        public static Texture2D Star(int size)
        {
            if (star != null) return star;
            star = New(size, size);

            var points = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float radius = (i % 2 == 0) ? 0.48f : 0.195f;
                points[i] = new Vector2(0.5f + Mathf.Cos(angle) * radius,
                                        0.5f - Mathf.Sin(angle) * radius) * size;
            }

            var clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Four samples per pixel, so the points of the star do not
                    // come out ragged at the size it is drawn.
                    int hits = 0;
                    for (int s = 0; s < 4; s++)
                    {
                        var p = new Vector2(x + (s % 2 == 0 ? 0.25f : 0.75f),
                                            y + (s < 2 ? 0.25f : 0.75f));
                        if (Inside(points, p)) hits++;
                    }

                    star.SetPixel(x, y, hits == 0 ? clear
                                                  : new Color(1f, 1f, 1f, hits / 4f));
                }
            }

            star.Apply();
            return star;
        }

        static Texture2D New(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        /// <summary>Crossing count test, so the star can be any shape we like.</summary>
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
