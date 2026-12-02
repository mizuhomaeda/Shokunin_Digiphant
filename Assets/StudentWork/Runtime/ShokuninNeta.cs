using UnityEngine;

/// <summary>
/// Team Shokunin: the shape of a slice of tuna lying on rice.
///
/// One builder, used by the live kitchen, by the piece that floats in the air,
/// and by the nigiri lab in the editor, so the shape that was approved in the
/// lab is the shape the game actually uses. Before this there were three
/// different slabs of tuna in three different files and they all looked
/// slightly different.
///
/// How the shape is worked out.
///
/// The rice is an ellipsoid. The underside of the slice simply follows the top
/// of that ellipsoid, which is what makes the slice sit on the rice instead of
/// hovering above it. An earlier version drew the drape as a bell curve chosen
/// by eye, and the two shapes never met: the slice floated with daylight under
/// it however the numbers were tuned.
///
/// The slice is longer than the rice, so past a certain point there is no rice
/// left to follow. From there it carries straight on along the slope it had at
/// that point, which drops the ends of the slice down to about the level of
/// the board. That is what the overhanging ends of a real piece do. The slice
/// stops following the rice a little before the rice actually ends, because
/// the last part of an ellipsoid turns almost vertical, and a slice does not
/// wrap down the side of the rice: it bridges and then hangs.
/// </summary>
public static class ShokuninNeta
{
    /// <summary>The pressed rice the slice sits on, as a scale for a sphere.</summary>
    public static readonly Vector3 RiceSize = new Vector3(0.26f, 0.14f, 0.42f);

    /// <summary>
    /// The width of a slice: a tenth wider than the rice, so it covers it with
    /// a little showing at each side and no more.
    /// </summary>
    public const float Width = 0.286f;

    public const float Length = 0.54f;
    public const float Thickness = 0.040f;

    /// <summary>How far along the rice the slice follows it before hanging off.</summary>
    const float Hug = 0.78f;

    const int Segments = 13;

    static float RiceHalfHeight => RiceSize.y * 0.5f;
    static float RiceHalfLength => RiceSize.z * 0.5f;

    /// <summary>
    /// Builds a slice under the given parent, with the parent sitting at the
    /// middle of the rice. Returns the group holding the pieces.
    ///
    /// It is made of short flat segments laid end to end, each one lifted to
    /// the height of the curve at that point and pitched to its slope, so the
    /// segments meet face to face and the top reads as one surface rather than
    /// as a staircase.
    /// </summary>
    public static Transform Build(string name, Transform parent, Material material)
    {
        var neta = new GameObject(name).transform;
        neta.SetParent(parent, false);

        float step = Length / Segments;

        for (int i = 0; i < Segments; i++)
        {
            float z = ((i + 0.5f) / Segments - 0.5f) * Length;

            float bottom = Underside(z);
            float slope = Slope(z);

            // Narrower at the two ends than in the middle, so the outline is
            // not a hard rectangle.
            float across = Mathf.Abs(z) / (Length * 0.5f);
            float width = Width * Mathf.Lerp(1f, 0.86f, across * across);

            // Overlapped along their length, so no gap opens between two
            // segments once they are pitched.
            var piece = Piece("Slice " + i, neta,
                              new Vector3(0f, bottom + Thickness * 0.5f, z),
                              new Vector3(width, Thickness, step * 1.5f),
                              material);

            piece.localRotation = Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, 0f, 0f);
        }

        return neta;
    }

    /// <summary>The height of the underside of the slice at this point.</summary>
    static float Underside(float z)
    {
        float edge = Hug * RiceHalfLength;
        float away = Mathf.Abs(z);

        if (away <= edge) return RiceTop(away);

        // Past the rice, carried on along the slope it had where it left.
        return RiceTop(edge) + SlopeAt(edge) * (away - edge);
    }

    /// <summary>How steeply the underside is falling at this point.</summary>
    static float Slope(float z)
    {
        float edge = Hug * RiceHalfLength;
        float away = Mathf.Abs(z);
        float slope = away <= edge ? SlopeAt(away) : SlopeAt(edge);

        // Mirrored, because the far half of the slice falls the other way.
        return z < 0f ? -slope : slope;
    }

    /// <summary>The top of the rice ellipsoid, measured from its middle.</summary>
    static float RiceTop(float away)
    {
        float along = away / RiceHalfLength;
        if (along >= 1f) return 0f;
        return RiceHalfHeight * Mathf.Sqrt(1f - along * along);
    }

    /// <summary>How steeply the rice is falling away at this point.</summary>
    static float SlopeAt(float away)
    {
        float along = away / RiceHalfLength;
        float left = Mathf.Sqrt(Mathf.Max(0.0001f, 1f - along * along));
        return -RiceHalfHeight * along / (RiceHalfLength * left);
    }

    static Transform Piece(string name, Transform parent, Vector3 at,
                           Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = size;
        if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;

        var collider = go.GetComponent<Collider>();
        if (collider == null) return go.transform;

        // DestroyImmediate is the only one that works outside play mode, which
        // is where the nigiri lab builds these.
        if (Application.isPlaying) Object.Destroy(collider);
        else Object.DestroyImmediate(collider);

        return go.transform;
    }
}
