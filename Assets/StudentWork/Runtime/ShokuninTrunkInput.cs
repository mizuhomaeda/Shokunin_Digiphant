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
    const float HandOcclusionGrace = 0.25f;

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
    readonly int[] fistFrames = new int[2];
    readonly bool[] armedHands = new bool[2];
    readonly float[] lastHandSeen = new float[2];
    int lastHandFrame;
    int handPerformer;
    public int OpenGestureCount { get; private set; }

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
        if (tracking != null)
        {
            tracking.RequirePalmCalibration = true;
            tracking.NeutralCalibrated += ArmNeutralFist;
        }
    }

    void Start()
    {
        // Existing kitchen scenes can still be saved with the solo default.
        if (tracking != null && tracking.performerCount == 1)
            tracking.SetPerformerCount(2);
    }

    void OnDisable()
    {
        mice.TrunkSwung -= BeginSwing;
        if (tracking != null)
        {
            tracking.NeutralCalibrated -= ArmNeutralFist;
            tracking.RequirePalmCalibration = false;
        }
        RestorePose();
        swingStation = null;
        ResetHandGesture();
    }

    void ArmNeutralFist(float now)
    {
        ResetHandGesture();
        int performer = tracking.TrunkPerformer;
        if (performer == 0 || !tracking.IsTracked(performer, now)) return;

        handPerformer = performer;
        lastHandFrame = tracking.ReceivedFrames;
        for (int i = 0; i < armedHands.Length; i++)
        {
            if (!tracking.TryGetHand(performer, (HandSide)i, now, out var hand) || !hand.IsSwatFist) continue;
            armedHands[i] = true;
            fistFrames[i] = 2;
            lastHandSeen[i] = now;
        }
    }

    void Update()
    {
        // Remove the previous overlay before the elephant rig updates its pose.
        RestorePose();

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        // The test panel reads T when the legacy input manager is available.
        if (Keyboard.current?.tKey.wasPressedThisFrame == true) mice.SwingTrunk();
#endif
    }

    void ReadOpenHandGesture()
    {
        if (tracking == null) return;
        int performer = tracking.TrunkPerformer;
        float now = Time.realtimeSinceStartup;
        if (performer == 0 || !tracking.IsCalibrated ||
            tracking.inputMode != InputMode.Camera || !tracking.IsTracked(performer, now))
        {
            if (handPerformer != 0) ResetHandGesture();
            return;
        }

        if (handPerformer != performer)
        {
            ResetHandGesture();
            handPerformer = performer;
        }
        if (lastHandFrame == tracking.ReceivedFrames) return;
        lastHandFrame = tracking.ReceivedFrames;

        bool opened = false;
        for (int i = 0; i < armedHands.Length; i++)
        {
            if (!tracking.TryGetHand(performer, (HandSide)i, now, out var hand))
            {
                fistFrames[i] = 0;
                if (now - lastHandSeen[i] > HandOcclusionGrace) armedHands[i] = false;
                continue;
            }

            if (now - lastHandSeen[i] > HandOcclusionGrace)
            {
                armedHands[i] = false;
                fistFrames[i] = 0;
            }
            lastHandSeen[i] = now;
            fistFrames[i] = hand.IsSwatFist ? Mathf.Min(fistFrames[i] + 1, 2) : 0;
            if (fistFrames[i] == 2) armedHands[i] = true;
            if (!armedHands[i] || !hand.IsOpenPalm) continue;
            armedHands[i] = false;
            opened = true;
        }

        if (!opened) return;
        OpenGestureCount++;
        if (game.CurrentPhase == ShokuninGame.Phase.Cooking && !game.OnChair)
            mice.SweepAcrossCounter();
    }

    void ResetHandGesture()
    {
        System.Array.Clear(fistFrames, 0, fistFrames.Length);
        System.Array.Clear(armedHands, 0, armedHands.Length);
        System.Array.Clear(lastHandSeen, 0, lastHandSeen.Length);
        lastHandFrame = 0;
        handPerformer = 0;
    }

    void BeginSwing(int side)
    {
        swingStation = stations[(int)game.CurrentStep];
        swingStart = Time.time;
        swingSide = side;
    }

    void LateUpdate()
    {
        // Read the current camera packet after the rig has updated its pose.
        ReadOpenHandGesture();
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

        // Move into position below the counter, then make one pass at mouse height.
        // Hold the finish side while lowering so the reset cannot look like a second swat.
        float across = swingSide * Mathf.SmoothStep(-0.65f, 0.65f, (progress - 0.24f) / 0.40f);
        float lift = Mathf.SmoothStep(0f, 1f, (progress - 0.10f) / 0.14f)
                   * Mathf.SmoothStep(0f, 1f, (0.85f - progress) / 0.21f);
        float loweredHeight = Mathf.Min(tip.position.y, mice.counterHeight - 0.5f);
        float height = Mathf.Lerp(loweredHeight, mice.counterHeight + 0.23f, lift);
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

        float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress / 0.10f, (1f - progress) / 0.15f));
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
