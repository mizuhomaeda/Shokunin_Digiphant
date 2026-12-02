using DigiPhant;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(ShokuninMice))]
public sealed class ShokuninTrunkInput : MonoBehaviour
{
    const float SwingDuration = 0.38f;
    const float EyeReactionDuration = 0.52f;

    readonly Transform[] trunk = new Transform[7];
    readonly Quaternion[] basePose = new Quaternion[7];
    readonly Transform[] eyelids = new Transform[4];
    readonly Quaternion[] baseEyelidPose = new Quaternion[4];
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];
    ShokuninGame game;
    ShokuninMice mice;
    DigiPhantController tracking;
    Transform swingStation;
    float swingStart;
    int swingSide;
    bool poseApplied;
    bool eyePoseApplied;
    bool rigFound;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        mice = GetComponent<ShokuninMice>();
        tracking = FindAnyObjectByType<DigiPhantController>();

        var counter = GameObject.Find("Counter");
        if (counter != null)
        {
            stations[0] = counter.transform.Find("Station Chop");
            stations[1] = counter.transform.Find("Station Roll");
            stations[2] = counter.transform.Find("Station Plate");
        }

        var locomotion = FindAnyObjectByType<DigiPhantLocomotion>();
        if (locomotion == null) return;
        var elephant = locomotion.travelRoot != null ? locomotion.travelRoot : locomotion.transform;
        foreach (var bone in elephant.GetComponentsInChildren<Transform>(true))
        {
            for (int i = 0; i < trunk.Length; i++)
                if (bone.name == $"elephant_Trunk{i + 1}_bone") trunk[i] = bone;

            int eyelidIndex = bone.name switch
            {
                "elephant_l_UpperEyelid_bone" => 0,
                "elephant_r_UpperEyelid_bone" => 1,
                "elephant_l_LowerEyelid_bone" => 2,
                "elephant_r_LowerEyelid_bone" => 3,
                _ => -1
            };
            if (eyelidIndex >= 0 && bone.childCount > 0) eyelids[eyelidIndex] = bone;
        }

        rigFound = System.Array.TrueForAll(trunk, bone => bone != null);
    }

    void OnEnable()
    {
        mice.TrunkSwung += BeginSwing;
        if (tracking != null) tracking.RequirePalmCalibration = true;
    }

    void OnDisable()
    {
        mice.TrunkSwung -= BeginSwing;
        if (tracking != null) tracking.RequirePalmCalibration = false;
        RestorePose();
        swingStation = null;
    }

    void Update()
    {
        // Remove the previous overlay before the elephant rig updates its pose.
        RestorePose();

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        // The test panel reads T when the legacy input manager is available.
        if (Keyboard.current?.tKey.wasPressedThisFrame == true) mice.SwingTrunk();
#endif
        ReadWebcamSwipe();
    }

    void ReadWebcamSwipe()
    {
        if (tracking == null) return;
        int performer = tracking.performerCount == 1 ? 1 : 2;
        if (tracking.TryConsumePalmSwipe(performer, Time.realtimeSinceStartup, out int side) &&
            game.CurrentPhase == ShokuninGame.Phase.Cooking && !game.OnChair)
            mice.SwingTrunk(side);
    }

    void BeginSwing(int side)
    {
        swingStation = stations[(int)game.CurrentStep];
        swingStart = Time.time;
        swingSide = side;
    }

    void LateUpdate()
    {
        if (!rigFound || swingStation == null) return;
        float elapsed = Time.time - swingStart;
        if (elapsed < EyeReactionDuration) OpenEyelids(elapsed);

        float progress = elapsed / SwingDuration;
        if (progress >= 1f) return;

        var tip = trunk[trunk.Length - 1];
        var root = trunk[0].position;
        float reach = 0f;
        for (int i = 0; i < trunk.Length; i++)
        {
            basePose[i] = trunk[i].localRotation;
            if (i > 0) reach += Vector3.Distance(trunk[i - 1].position, trunk[i].position);
        }

        // Keep the tip just above the mouse path and sweep across the active station.
        float across = swingSide * Mathf.SmoothStep(-0.65f, 0.65f, (progress - 0.18f) / 0.50f);
        float height = mice.counterHeight + 0.23f;
        var aim = swingStation.position - root;
        aim.y = 0f;
        float maxForward = Mathf.Sqrt(Mathf.Max(0f, reach * reach - (height - root.y) * (height - root.y)));
        var target = root + aim.normalized * Mathf.Min(aim.magnitude, maxForward * 0.86f);
        target += swingStation.right * across;
        target.y = height;

        for (int pass = 0; pass < 6; pass++)
        {
            for (int i = trunk.Length - 2; i >= 0; i--)
            {
                var joint = trunk[i];
                var turn = Quaternion.FromToRotation(tip.position - joint.position, target - joint.position);
                joint.rotation = Quaternion.RotateTowards(Quaternion.identity, turn, 24f) * joint.rotation;
            }
        }

        float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress / 0.18f, (1f - progress) / 0.28f));
        for (int i = 0; i < trunk.Length; i++)
            trunk[i].localRotation = Quaternion.Slerp(basePose[i], trunk[i].localRotation, weight);
        poseApplied = true;
    }

    void OpenEyelids(float elapsed)
    {
        float weight = Mathf.SmoothStep(0f, 1f,
            Mathf.Min(elapsed / 0.08f, (EyeReactionDuration - elapsed) / 0.20f));

        for (int i = 0; i < eyelids.Length; i++)
        {
            var lid = eyelids[i];
            if (lid == null) continue;
            baseEyelidPose[i] = lid.localRotation;

            // Each lid pivots around its eye. Use the direction of its bone tip
            // so the mirrored left and right lids open the same way.
            var radial = lid.GetChild(0).position - lid.position;
            var axis = Vector3.Cross(radial.normalized, Vector3.up);
            if (axis.sqrMagnitude < 0.0001f) continue;
            float degrees = i < 2 ? 24f : -12f;
            lid.rotation = Quaternion.AngleAxis(degrees * weight, axis.normalized) * lid.rotation;
        }
        eyePoseApplied = true;
    }

    void RestorePose()
    {
        if (eyePoseApplied)
        {
            for (int i = 0; i < eyelids.Length; i++)
                if (eyelids[i] != null) eyelids[i].localRotation = baseEyelidPose[i];
            eyePoseApplied = false;
        }

        if (!poseApplied) return;
        for (int i = 0; i < trunk.Length; i++)
            if (trunk[i] != null) trunk[i].localRotation = basePose[i];
        poseApplied = false;
    }
}
