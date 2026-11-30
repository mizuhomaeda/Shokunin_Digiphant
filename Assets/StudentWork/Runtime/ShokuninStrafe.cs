using UnityEngine;
using DigiPhant;

/// <summary>
/// Team Shokunin: the elephant only slides left and right.
///
/// The kitchen is a flat stage seen from the front, so there is nothing to
/// walk towards. Raising the right hand slides the elephant right, raising
/// the left hand slides it left, and raising neither leaves it still. While
/// this component is enabled the built in forward movement and turning are
/// both parked at zero, and both are restored when it is removed.
/// </summary>
[DisallowMultipleComponent]
public class ShokuninStrafe : MonoBehaviour
{
    [Tooltip("Which performer's body drives the sideways movement.")]
    [Range(1, 4)] public int performer = 1;

    [Tooltip("Raising this sends the elephant left.")]
    public Movement leftSignal = Movement.LeftHandHeight;

    [Tooltip("Raising this sends the elephant right.")]
    public Movement rightSignal = Movement.RightHandHeight;

    [Tooltip("Units per second when the hand is raised all the way.")]
    [Min(0f)] public float speed = 3.5f;

    [Tooltip("How strongly a small movement counts. Raise it if the elephant barely moves.")]
    [Range(0.1f, 6f)] public float sensitivity = 2f;

    [Tooltip("Movement smaller than this is ignored, so standing still stays still.")]
    [Range(0f, 0.5f)] public float deadZone = 0.08f;

    [Tooltip("How quickly the elephant reaches the speed the hands ask for.")]
    [Range(0f, 20f)] public float smoothing = 8f;

    [Tooltip("Furthest the elephant may slide from where it started, in Unity units. Zero removes the limit.")]
    [Min(0f)] public float sideLimit = 9f;

    [Tooltip("Tick this if raising the right hand sends the elephant left.")]
    public bool invert = false;

    DigiPhantController controller;
    DigiPhantLocomotion locomotion;
    Transform travelRoot;
    Vector3 startPosition;
    float previousTurnRate, previousForwardSensitivity;
    float current;

    void OnEnable()
    {
        controller = FindFirstObjectByType<DigiPhantController>();
        locomotion = FindFirstObjectByType<DigiPhantLocomotion>();
        if (locomotion != null)
        {
            travelRoot = locomotion.travelRoot != null ? locomotion.travelRoot : locomotion.transform;
            // Walking forward and turning in place would both break the flat
            // front view, so they are parked while this component is running.
            previousTurnRate = locomotion.turnDegreesPerSecond;
            previousForwardSensitivity = locomotion.forward.sensitivity;
            locomotion.turnDegreesPerSecond = 0f;
            locomotion.forward.sensitivity = 0f;
        }
        if (travelRoot != null) startPosition = travelRoot.position;
        current = 0f;
    }

    void OnDisable()
    {
        if (locomotion == null) return;
        locomotion.turnDegreesPerSecond = previousTurnRate;
        locomotion.forward.sensitivity = previousForwardSensitivity;
    }

    void LateUpdate()
    {
        if (travelRoot == null || controller == null) return;

        // Held down every frame, not just once. The scene's own setup step can
        // rewrite these when play starts, which would bring walking back.
        if (locomotion != null)
        {
            locomotion.turnDegreesPerSecond = 0f;
            locomotion.forward.sensitivity = 0f;
        }

        // One hand pushes one way, the other pushes back. Raising both cancels
        // out, which gives the performer a clear way to stop.
        var now = Time.time;
        var left = controller.TryReadMovement(performer, leftSignal, now, out float l) ? l : 0f;
        var right = controller.TryReadMovement(performer, rightSignal, now, out float r) ? r : 0f;

        var target = 0f;
        var value = Mathf.Clamp((right - left) * sensitivity, -1f, 1f);
        if (Mathf.Abs(value) > deadZone)
            target = Mathf.Sign(value) * Mathf.InverseLerp(deadZone, 1f, Mathf.Abs(value));
        if (invert) target = -target;

        var blend = smoothing <= 0f ? 1f : 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        current = Mathf.Lerp(current, target, blend);
        if (Mathf.Abs(current) < 0.01f) return;

        var position = travelRoot.position + travelRoot.right * (current * speed * Time.deltaTime);
        if (sideLimit > 0f)
        {
            var offset = position - startPosition;
            offset.y = 0f;
            if (offset.magnitude > sideLimit)
                position = startPosition + Vector3.ClampMagnitude(offset, sideLimit) + Vector3.up * (position.y - startPosition.y);
        }
        travelRoot.position = position;
    }
}
