using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace DigiPhant
{
    public enum Movement { LeftHandHeight, RightHandHeight, LeftFootLift, RightFootLift, Lean, ArmSpread, HandDrive, HandShake }
    public enum InputMode { TestSliders, Camera }

    [Serializable] public class PerformerFrame
    {
        public int slot;
        public float[] values;
        public float[] confidence;
        public int openPalmCount;
        public bool faceVisible;
        public bool bothWristsRaised;
        public long palmSwipeId;
        public int palmSwipeDirection;
        public HandFrame[] hands;
    }
    [Serializable] public class PoseFrame
    {
        public int version;
        public int performerCount;
        public bool upperBodyOnly;
        public PerformerFrame[] people;
    }
    [Serializable] public class BoneControl
    {
        public string label;
        [Range(1, 4)] public int performer = 1;
        public Movement movement;
        public Transform[] bones;
        [Tooltip("Rotation axis in each bone's local coordinates.")]
        public Vector3 localAxis = Vector3.forward;
        [Tooltip("Maximum rotation per bone for an input of 1. Negative values invert direction.")]
        public float degrees = 20;
        [Range(0, 3)] public float sensitivity = 1;
        [Range(0, 20)] public float smoothing = 8;
        [Range(-1, 1)] public float testValue;
        [Tooltip("How much of this gesture is added over locomotion animation. Zero lets the animation own this joint.")]
        [Range(0, 1)] public float locomotionWeight = 1;
        [NonSerialized] public float current;
    }

    [DefaultExecutionOrder(-50)]
    public class DigiPhantController : MonoBehaviour
    {
        // Number of movement signals in one tracking packet; must match bridge.py FEATURES.
        public const int FeatureCount = 8;
        public InputMode inputMode = InputMode.TestSliders;
        [HideInInspector] public int performerCount = 3;
        public bool upperBodyOnly;
        public BoneControl[] controls = Array.Empty<BoneControl>();
        [Tooltip("Local camera bridge port. Change outside Play mode.")]
        public int port = 5055;
        [Range(0, 1)] public float minimumConfidence = .5f;
        [Min(.1f)] public float trackingTimeout = .5f;
        public bool showControls = true;
        public bool showCameraPreview = true;
        public string Status { get; private set; } = "Test sliders ready";
        public int ReceivedFrames { get; private set; }
        public bool IsCalibrated { get; private set; }
        public bool RequirePalmCalibration { get; set; }
        public bool UsesRoleZones => performerCount == 2 || performerCount == 3;
        public int ClapPerformer => (CalibrationPending || IsCalibrated) ? p1NeutralSlot : 0;
        public int ClapCount { get; private set; }
        public int TotalClaps { get; private set; }
        public event Action ClapDetected;
        public event Action<float> NeutralCalibrated;
        public bool ClapReady => IsCalibrated && (clapArmed[0] || clapArmed[1]);
        public bool ClapSucceeded => IsCalibrated && clapSuccessHands != 0;
        public int TrunkPerformer => performerCount == 1 ? (ClapPerformer == 1 ? 0 : 1)
            : UsesRoleZones ? 2
            : ClapPerformer == 2 ? 1 : 2;
        float calibrationDeadline = -1;
        public bool CalibrationPending => calibrationDeadline >= 0;
        readonly float[,] values = new float[4, FeatureCount];
        readonly float[,] confidence = new float[4, FeatureCount];
        readonly float[,] neutral = new float[4, FeatureCount];
        readonly int[] openPalmCount = new int[4];
        readonly bool[] faceVisible = new bool[4];
        readonly bool[] bothWristsRaised = new bool[4];
        readonly bool[] performerSeen = new bool[4];
        readonly long[] palmSwipeId = new long[4];
        readonly int[] palmSwipeDirection = new int[4];
        readonly long[] consumedPalmSwipe = new long[4];
        readonly HandFrame[,] hands = new HandFrame[4, 2];
        readonly float[] lastSeen = { -1000, -1000, -1000, -1000 };
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        UdpClient socket;
        Vector2 scroll;
        float nextCountRequest;
        bool soloFistSeenDuringNeutral;
        bool p2FistSeenDuringNeutral;
        internal bool P2NeutralPoseSeen => CalibrationPending && p2FistSeenDuringNeutral;
        int p1NeutralSlot;
        readonly bool[] clapArmed = new bool[2];
        readonly int[] clapReleaseFrames = new int[2];
        readonly int[] clapCurlFrames = new int[2];
        float nextClapAt;
        int clapSuccessHands;
        int lastClapFrame;
        readonly float[,] openFingerReach = new float[2, 4];
        readonly bool[] openPoseUsesWorld = new bool[2];
        readonly int[] curledFingers = { -1, -1 };
        int previousCount;
        InputMode previousMode;
        bool previousUpperBodyOnly;

        void OnEnable()
        {
            if (Application.isPlaying && !Application.isBatchMode && showCameraPreview && GetComponent<DigiPhantCameraPreview>() == null)
                gameObject.AddComponent<DigiPhantCameraPreview>();
            if (Application.isPlaying && !Application.isBatchMode && GetComponent<DigiPhantRecording>() == null)
                gameObject.AddComponent<DigiPhantRecording>();
            previousCount = performerCount;
            previousUpperBodyOnly = upperBodyOnly;
            ClearTracking();
            nextCountRequest = 0;
            ReceivedFrames = 0;
            Status = "Test sliders ready";
            CaptureRestPose();
            previousMode = inputMode;
            if (inputMode == InputMode.Camera) StartReceiver();
        }
        public void SetPerformerCount(int count)
        {
            performerCount = previousCount = Mathf.Clamp(count, 1, 4);
            foreach (var c in controls)
            {
                switch (c.label)
                {
                    case "Front left leg": case "Front right leg": c.performer = 1; break;
                    case "Rear left leg": case "Rear right leg": case "Tail sway":
                        c.performer = Mathf.Min(2, performerCount); break;
                    case "Head turn": case "Left ear": case "Right ear":
                        c.performer = Mathf.Min(3, performerCount); break;
                    case "Trunk curl": c.performer = performerCount; break;
                    default: c.performer = Mathf.Clamp(c.performer, 1, performerCount); break;
                }
            }
            GetComponent<DigiPhantLocomotion>()?.ClampPerformers(performerCount);
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Group size changed. Set neutral pose again in Camera mode.";
        }
        public void SetUpperBodyOnly(bool enabled)
        {
            upperBodyOnly = previousUpperBodyOnly = enabled;
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Movement mode changed. Wait for camera, then set neutral pose.";
        }
        public void CaptureRestPose()
        {
            rest.Clear();
            foreach (var c in controls)
                if (c.bones != null)
                    foreach (var bone in c.bones)
                        if (bone != null && !rest.ContainsKey(bone)) rest.Add(bone, bone.localRotation);
        }
        void StartReceiver()
        {
            StopReceiver();
            try
            {
                socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                socket.Client.Blocking = false;
                Status = "Waiting for local camera bridge";
            }
            catch (Exception e) when (e is SocketException || e is ArgumentOutOfRangeException)
            { StopReceiver(); Status = "Cannot open camera port: " + e.Message; }
        }
        void StopReceiver() { socket?.Close(); socket = null; }
        public void SetInputMode(InputMode mode)
        {
            inputMode = previousMode = mode;
            ClearTracking();
            if (mode == InputMode.Camera) StartReceiver();
            else { StopReceiver(); Status = "Test sliders ready"; }
        }
        void ClearTracking()
        {
            calibrationDeadline = -1;
            soloFistSeenDuringNeutral = false;
            p2FistSeenDuringNeutral = false;
            p1NeutralSlot = 0;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
            IsCalibrated = false;
            Array.Clear(confidence, 0, confidence.Length);
            ClearPalmReadings();
            Array.Clear(neutral, 0, neutral.Length);
            for (int i = 0; i < 4; i++) lastSeen[i] = -1000;
        }
        public bool AcceptPacket(string json, float now)
        {
            PoseFrame frame;
            try { frame = JsonUtility.FromJson<PoseFrame>(json); }
            catch (ArgumentException) { return false; }
            if (frame == null || frame.version != 1 || frame.people == null || frame.people.Length > 4) return false;
            if (frame.performerCount != 0 && frame.performerCount != performerCount)
            {
                Array.Clear(confidence, 0, confidence.Length);
                ClearPalmReadings();
                Status = "Updating camera group size...";
                return false;
            }
            if (frame.upperBodyOnly != upperBodyOnly)
            {
                Array.Clear(confidence, 0, confidence.Length);
                ClearPalmReadings();
                Status = "Updating camera movement mode...";
                return false;
            }
            var slots = new HashSet<int>();
            foreach (var p in frame.people)
            {
                if (p == null || p.slot < 1 || p.slot > 4 || !slots.Add(p.slot) ||
                    p.values == null || p.confidence == null || p.values.Length != FeatureCount || p.confidence.Length != FeatureCount) return false;
                for (int k = 0; k < FeatureCount; k++)
                    if (!Finite(p.values[k]) || !Finite(p.confidence[k]) || p.confidence[k] < 0 || p.confidence[k] > 1) return false;
            }
            Array.Clear(confidence, 0, confidence.Length);
            ClearPalmReadings();
            foreach (var p in frame.people)
            {
                int i = p.slot - 1;
                lastSeen[i] = now;
                performerSeen[i] = true;
                openPalmCount[i] = Mathf.Clamp(p.openPalmCount, 0, 2);
                faceVisible[i] = p.faceVisible;
                bothWristsRaised[i] = p.bothWristsRaised;
                if (p.palmSwipeId > 0 && (p.palmSwipeDirection == -1 || p.palmSwipeDirection == 1))
                {
                    palmSwipeId[i] = p.palmSwipeId;
                    palmSwipeDirection[i] = p.palmSwipeDirection;
                }
                for (int k = 0; k < FeatureCount; k++)
                { values[i, k] = Mathf.Clamp(p.values[k], -3, 3); confidence[i, k] = p.confidence[k]; }
                ReadHands(i, p.hands);
            }
            ReceivedFrames++;
            return true;
        }
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        void ReadHands(int slot, HandFrame[] frames)
        {
            if (frames == null || frames.Length > 2) return;
            foreach (var hand in frames)
            {
                if (hand == null || hand.side < 0 || hand.side > 1 ||
                    !ValidLandmarks(hand.image) || hands[slot, hand.side] != null) continue;

                if (!ValidLandmarks(hand.world)) hand.world = null;
                if (hand.swipeId <= 0 || (hand.swipeDirection != -1 && hand.swipeDirection != 1))
                {
                    hand.swipeId = 0;
                    hand.swipeDirection = 0;
                }
                hands[slot, hand.side] = hand;
            }
        }

        static bool ValidLandmarks(float[] coordinates)
        {
            if (coordinates == null || coordinates.Length != TrackedHand.LandmarkCount * 3) return false;
            foreach (float coordinate in coordinates)
                if (!Finite(coordinate)) return false;
            return true;
        }

        public void PollCamera(float now)
        {
            if (socket == null) return;
            try
            {
                if (now >= nextCountRequest)
                {
                    bool showSoloP2 = performerCount == 1 && RequirePalmCalibration && ClapPerformer == 0 &&
                        soloFistSeenDuringNeutral && (CalibrationPending || IsCalibrated);
                    var request = Encoding.UTF8.GetBytes("{\"version\":1,\"performerCount\":" + performerCount +
                        ",\"upperBodyOnly\":" + (upperBodyOnly ? "true" : "false") +
                        ",\"showSoloP2\":" + (showSoloP2 ? "true" : "false") +
                        ",\"p1Slot\":" + ClapPerformer + "}");
                    socket.Send(request, request.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                    nextCountRequest = now + .5f;
                }
                // Bound per-frame work; use the newest datagram from this batch.
                byte[] latest = null;
                IPEndPoint sender = new IPEndPoint(IPAddress.Loopback, 0);
                for (int i = 0; i < 64 && socket.Available > 0; i++) latest = socket.Receive(ref sender);
                if (latest != null && latest.Length < 16000 && !AcceptPacket(Encoding.UTF8.GetString(latest), now))
                    Status = "Ignored invalid camera packet";
            }
            catch (SocketException e) { Status = "Camera connection: " + e.Message; }
        }
        public bool IsTracked(int slot, float now)
        {
            int i = slot - 1;
            if (i < 0 || i >= 4 || now - lastSeen[i] > trackingTimeout) return false;
            if (UsesRoleZones) return performerSeen[i];
            for (int k = 0; k < FeatureCount; k++) if (confidence[i, k] >= minimumConfidence) return true;
            return false;
        }
        public void ReassignPeople()
        {
            ClearTracking();
            if (socket == null) return;
            try
            {
                var request = Encoding.UTF8.GetBytes("{\"version\":1,\"performerCount\":" + performerCount + ",\"upperBodyOnly\":" + (upperBodyOnly ? "true" : "false") + ",\"reset\":true}");
                socket.Send(request, request.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                Status = "Reassigning people. Set neutral pose when visible.";
            }
            catch (SocketException e) { Status = e.Message; }
        }
        public void InvalidateCalibration()
        {
            calibrationDeadline = -1;
            soloFistSeenDuringNeutral = false;
            p2FistSeenDuringNeutral = false;
            p1NeutralSlot = 0;
            nextCountRequest = 0;
            IsCalibrated = false;
            ClapCount = 0;
            clapSuccessHands = 0;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
        }
        public bool IsMovementVisible(int performer, Movement movement, float now)
        {
            int i = performer - 1, k = (int)movement;
            return i >= 0 && i < performerCount && k >= 0 && k < FeatureCount &&
                IsTracked(performer, now) && confidence[i, k] >= minimumConfidence;
        }
        public bool TryReadMovement(int performer, Movement movement, float now, out float value)
        {
            value = 0;
            if (!IsCalibrated || !IsMovementVisible(performer, movement, now)) return false;
            value = values[performer - 1, (int)movement] - neutral[performer - 1, (int)movement];
            return true;
        }

        void ClearPalmReadings()
        {
            Array.Clear(openPalmCount, 0, openPalmCount.Length);
            Array.Clear(faceVisible, 0, faceVisible.Length);
            Array.Clear(bothWristsRaised, 0, bothWristsRaised.Length);
            Array.Clear(performerSeen, 0, performerSeen.Length);
            Array.Clear(palmSwipeId, 0, palmSwipeId.Length);
            Array.Clear(palmSwipeDirection, 0, palmSwipeDirection.Length);
            Array.Clear(hands, 0, hands.Length);
        }

        /// <summary>Returns the latest camera hand for a performer slot, including before neutral calibration.</summary>
        public bool TryGetHand(int performer, HandSide side, out TrackedHand hand) =>
            TryGetHand(performer, side, Time.realtimeSinceStartup, out hand);

        public bool TryGetHand(int performer, HandSide side, float now, out TrackedHand hand)
        {
            hand = default;
            int slot = performer - 1;
            int sideIndex = (int)side;
            if (inputMode != InputMode.Camera || slot < 0 || slot >= performerCount || slot >= hands.GetLength(0) ||
                sideIndex < 0 || sideIndex > 1 || now - lastSeen[slot] > trackingTimeout)
                return false;

            var frame = hands[slot, sideIndex];
            if (frame == null) return false;
            hand = new TrackedHand(frame);
            return true;
        }

        public bool TryConsumePalmSwipe(int performer, float now, out int direction)
        {
            direction = 0;
            int slot = performer - 1;
            if (inputMode != InputMode.Camera || !IsCalibrated || slot < 0 ||
                slot >= performerCount || !IsTracked(performer, now) ||
                palmSwipeId[slot] <= consumedPalmSwipe[slot]) return false;

            consumedPalmSwipe[slot] = palmSwipeId[slot];
            direction = palmSwipeDirection[slot];
            return true;
        }
        public void BeginCalibrationCountdown(float now)
        {
            if (inputMode != InputMode.Camera) return;
            InvalidateCalibration();
            ResetControls();
            calibrationDeadline = now + 10;
            Status = RequirePalmCalibration && performerCount == 3
                ? "Any two can set neutral. P1: open palm. P2: fist. P3: empty hands."
                : RequirePalmCalibration && performerCount == 2
                ? "P1: show an open palm in the left zone. P2 can join on the right."
                : "Get into your neutral pose and hold still.";
        }
        public void CancelCalibrationCountdown()
        {
            calibrationDeadline = -1;
            Status = "Calibration cancelled. Set neutral pose when ready.";
        }
        public void UpdateCalibrationCountdown(float now)
        {
            if (!CalibrationPending || now < calibrationDeadline) return;
            calibrationDeadline = -1;
            CalibrateAt(now);
        }
        public void Calibrate() => CalibrateAt(Time.realtimeSinceStartup);

        internal int CountVisibleFists(int performer, float now)
        {
            int count = 0;
            for (int side = 0; side < 2; side++)
                if (TryGetHand(performer, (HandSide)side, now, out var hand) && hand.IsSwatFist)
                    count++;
            return count;
        }

        public bool CalibrateAt(float now)
        {
            calibrationDeadline = -1;
            bool splitRoles = RequirePalmCalibration && UsesRoleZones;
            if (RequirePalmCalibration)
            {
                // The countdown has ended, but the detected role is still needed to validate this frame.
                bool soloP1 = performerCount == 1 && p1NeutralSlot == 1;
                int performer = performerCount == 1 || p1NeutralSlot == 2 ? 1 : 2;
                if (splitRoles)
                {
                    bool p1Present = ZoneRecentlyVisible(1, now);
                    bool p2Present = ZoneRecentlyVisible(2, now);
                    bool p3Present = performerCount == 3 && ZoneRecentlyVisible(3, now);
                    int present = (p1Present ? 1 : 0) + (p2Present ? 1 : 0) + (p3Present ? 1 : 0);
                    if (performerCount == 3 && present < 2)
                    {
                        Status = "Neutral needs two players in their zones. The third can be absent.";
                        return false;
                    }
                    if ((performerCount == 2 || p1Present) && (!p1Present || p1NeutralSlot != 1))
                    {
                        Status = "Neutral needs P1's face and one open palm or both hands raised in the left zone.";
                        return false;
                    }
                    if (performerCount == 3 && p2Present && !p2FistSeenDuringNeutral)
                    {
                        Status = "Neutral needs P2 to show a fist in the middle zone.";
                        return false;
                    }
                    if (!p1Present) p1NeutralSlot = 0;
                }
                else
                {
                    bool handVisible = soloP1 ? openPalmCount[0] > 0
                        : openPalmCount[performer - 1] > 0 || CountVisibleFists(performer, now) > 0;
                    if (!IsTracked(performer, now) || !faceVisible[performer - 1] || !handVisible)
                    {
                        Status = soloP1 ? "P1 calibration needs your face and one open palm."
                            : "P2 trunk calibration needs your face and one visible fist or open palm.";
                        return false;
                    }
                }
            }

            // Require every mapped input, so occluded landmarks cannot silently become neutral.
            foreach (var c in controls)
            {
                int i = c.performer - 1, k = (int)c.movement;
                if (splitRoles && (c.performer >= 2 || !IsTracked(c.performer, now))) continue;
                if (i < 0 || i >= performerCount || k < 0 || k >= DigiPhantController.FeatureCount ||
                    !IsTracked(c.performer, now) || confidence[i, k] < minimumConfidence)
                { Status = "Calibration needs all assigned movements visible"; return false; }
            }
            var locomotion = GetComponent<DigiPhantLocomotion>();
            if (!splitRoles && locomotion != null && locomotion.isActiveAndEnabled && !locomotion.InputsVisible(now))
            { Status = "Calibration needs speed and steering inputs visible"; return false; }
            Array.Copy(values, neutral, values.Length);
            for (int i = 0; i < palmSwipeId.Length; i++)
                consumedPalmSwipe[i] = Math.Max(consumedPalmSwipe[i], palmSwipeId[i]);
            IsCalibrated = true;
            ClapCount = 0;
            clapSuccessHands = 0;
            Array.Clear(clapArmed, 0, clapArmed.Length);
            Array.Clear(clapReleaseFrames, 0, clapReleaseFrames.Length);
            Array.Clear(clapCurlFrames, 0, clapCurlFrames.Length);
            nextClapAt = now;
            Array.Clear(openFingerReach, 0, openFingerReach.Length);
            // In the kitchen zones, the open palm held through neutral is
            // already the starting pose for the first curl. Raised wrists
            // alone can establish the role, but cannot arm a hand.
            if (splitRoles && p1NeutralSlot != 0)
            {
                for (int side = 0; side < clapArmed.Length; side++)
                {
                    if (TryGetHand(p1NeutralSlot, (HandSide)side, now, out var hand) &&
                        hand.IsOpenPalm && !hand.IsClosedFist)
                    {
                        SaveClapOpenPose(side, hand);
                        clapArmed[side] = true;
                    }
                }
            }
            // Only a new camera frame can register the first clap.
            lastClapFrame = ReceivedFrames;
            Status = !splitRoles ? "Neutral pose saved"
                : performerCount == 3 ? "Neutral pose saved. Ready to start."
                : CountVisibleFists(2, now) > 0 ? "Neutral pose saved. P1 and P2 ready."
                : "Neutral pose saved. P1 ready. P2 can join on the right.";
            NeutralCalibrated?.Invoke(now);
            return true;
        }
        public void ResetControls()
        {
            foreach (var c in controls) { c.testValue = 0; c.current = 0; }
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
        }
        public void ApplyControls(float now, float dt)
        {
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
            var locomotion = GetComponent<DigiPhantLocomotion>();
            bool animated = locomotion != null && locomotion.isActiveAndEnabled && locomotion.Evaluate(now, dt);
            foreach (var c in controls)
            {
                float target = 0;
                int i = c.performer - 1, k = (int)c.movement;
                if (i >= 0 && i < performerCount && k >= 0 && k < FeatureCount)
                {
                    if (inputMode == InputMode.TestSliders) target = c.testValue;
                    else if (IsCalibrated && IsTracked(c.performer, now) && confidence[i, k] >= minimumConfidence)
                        target = values[i, k] - neutral[i, k];
                }
                target = Mathf.Clamp(target * c.sensitivity, -1, 1);
                c.current = c.smoothing <= 0 ? target : Mathf.Lerp(c.current, target, 1 - Mathf.Exp(-c.smoothing * dt));
                if (c.bones == null || c.localAxis.sqrMagnitude < .0001f) continue;
                foreach (var bone in c.bones)
                    if (bone != null && rest.ContainsKey(bone))
                        bone.localRotation *= Quaternion.AngleAxis(c.current * c.degrees * (animated ? c.locomotionWeight : 1), c.localAxis.normalized);
            }
        }
        void Update()
        {
            if (previousUpperBodyOnly != upperBodyOnly) SetUpperBodyOnly(upperBodyOnly);
            if (previousCount != performerCount) SetPerformerCount(performerCount);
            if (previousMode != inputMode) SetInputMode(inputMode);
            float now = Time.realtimeSinceStartup;
            if (inputMode == InputMode.Camera)
            {
                PollCamera(now);
                if (CalibrationPending && RequirePalmCalibration) DetectNeutralRoles(now);
            }
            UpdateCalibrationCountdown(now);
            DetectClap(now);
        }

        void LateUpdate()
        {
            ApplyControls(Time.realtimeSinceStartup, Time.deltaTime);
            var stageCamera = Camera.main;
            if (stageCamera != null)
            {
                float left = showControls ? (Mathf.Min(350, Screen.width * .32f) + 20) / Mathf.Max(1, Screen.width) : 0;
                stageCamera.rect = new Rect(left, 0, 1 - left, 1);
            }
        }

        void DetectClap(float now)
        {
            int performer = ClapPerformer;
            if (performer == 0 || !IsCalibrated || !IsTracked(performer, now))
            {
                Array.Clear(clapReleaseFrames, 0, clapReleaseFrames.Length);
                Array.Clear(clapCurlFrames, 0, clapCurlFrames.Length);
                curledFingers[0] = curledFingers[1] = -1;
                return;
            }
            if (lastClapFrame == ReceivedFrames) return;
            lastClapFrame = ReceivedFrames;

            int curlingMask = 0;
            for (int side = 0; side < 2; side++)
            {
                curledFingers[side] = -1;
                if (!TryGetHand(performer, (HandSide)side, now, out var hand))
                {
                    clapReleaseFrames[side] = 0;
                    clapCurlFrames[side] = 0;
                    continue;
                }

                int curled = MeasureClapHand(side, hand, out bool open, out int shortened);
                curledFingers[side] = curled;
                clapReleaseFrames[side] = open ? Mathf.Min(2, clapReleaseFrames[side] + 1) : 0;
                if (clapReleaseFrames[side] == 2)
                {
                    clapArmed[side] = true;
                    clapSuccessHands &= ~(1 << side);
                }
                // Angle noise alone should not count while the camera still
                // sees an open palm. A real curl shortens multiple fingers.
                bool curling = clapArmed[side] && (hand.IsClosedFist ||
                    (curled >= 2 && !hand.IsPinching && (!hand.IsOpenPalm || shortened >= 2)));
                clapCurlFrames[side] = curling ? Mathf.Min(2, clapCurlFrames[side] + 1) : 0;
                bool clearCurl = curling && (hand.IsClosedFist || curled >= 3);
                if (clearCurl || clapCurlFrames[side] == 2) curlingMask |= 1 << side;
            }

            if (curlingMask == 0) return;
            for (int side = 0; side < 2; side++)
                if ((curlingMask & (1 << side)) != 0) clapArmed[side] = false;
            if (now < nextClapAt) return;
            nextClapAt = now + 0.25f;
            clapSuccessHands |= curlingMask;
            ClapCount++;
            TotalClaps++;
            ClapDetected?.Invoke();
        }

        int MeasureClapHand(int side, TrackedHand hand, out bool open, out int shortenedFingers)
        {
            int straight = 0;
            int curled = 0;
            shortenedFingers = 0;
            // A finger can curl at the knuckle with little bend near the tip.
            // Compare its reach against that hand's open pose too.
            for (int finger = (int)HandFinger.Index; finger <= (int)HandFinger.Pinky; finger++)
            {
                var bend = hand.GetFingerBendDegrees((HandFinger)finger);
                float curl = bend.y + bend.z;
                float reach = hand.GetFingerReach((HandFinger)finger);
                float openReach = openFingerReach[side, finger - 1];
                bool shortened = openPoseUsesWorld[side] == hand.HasWorldLandmarks &&
                    openReach > 0f && reach < openReach * 0.88f;
                if (shortened) shortenedFingers++;
                if (curl < 28f) straight++;
                if (curl >= 38f || bend.x >= 58f || shortened) curled++;
            }

            open = !hand.IsClosedFist && curled <= 1 && (hand.IsOpenPalm || straight >= 3);
            if (open && !clapArmed[side]) SaveClapOpenPose(side, hand);
            return curled;
        }

        void SaveClapOpenPose(int side, TrackedHand hand)
        {
            openPoseUsesWorld[side] = hand.HasWorldLandmarks;
            for (int finger = (int)HandFinger.Index; finger <= (int)HandFinger.Pinky; finger++)
                openFingerReach[side, finger - 1] = hand.GetFingerReach((HandFinger)finger);
        }

        void DetectNeutralRoles(float now)
        {
            if (UsesRoleZones)
            {
                if (!ZoneRecentlyVisible(1, now)) p1NeutralSlot = 0;
                if (!ZoneRecentlyVisible(2, now)) p2FistSeenDuringNeutral = false;
                if (CountVisibleFists(2, now) > 0) p2FistSeenDuringNeutral = true;
            }

            if (p1NeutralSlot != 0) return;

            int candidate = 0;
            int lastCandidate = UsesRoleZones ? 1 : performerCount;
            for (int slot = 1; slot <= lastCandidate; slot++)
            {
                if (!HasClapNeutralPose(slot, now)) continue;
                if (candidate != 0) return;
                candidate = slot;
            }

            if (candidate != 0)
            {
                p1NeutralSlot = candidate;
                nextCountRequest = 0;
            }
            else if (performerCount == 1 && !soloFistSeenDuringNeutral && CountVisibleFists(1, now) > 0)
            {
                soloFistSeenDuringNeutral = true;
                nextCountRequest = 0;
            }
        }

        bool HasClapNeutralPose(int performer, float now) =>
            IsTracked(performer, now) && faceVisible[performer - 1] &&
            (openPalmCount[performer - 1] > 0 || (UsesRoleZones && bothWristsRaised[performer - 1])) &&
            (UsesRoleZones || CountVisibleFists(performer, now) == 0);

        internal bool ZoneRecentlyVisible(int performer, float now) =>
            performer >= 1 && performer <= performerCount && performer <= lastSeen.Length &&
            now - lastSeen[performer - 1] <= Mathf.Max(trackingTimeout, 0.8f);

        void OnDisable() { calibrationDeadline = -1; StopReceiver(); GetComponent<DigiPhantLocomotion>()?.StopAnimation(); ResetControls(); }
        void OnGUI()
        {
            if (!showControls) return;
            float width = Mathf.Min(350, Screen.width * .32f);
            GUI.DrawTexture(new Rect(0, 0, width + 20, Screen.height), Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            var labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            void Label(string text) => GUILayout.Label(text, labelStyle, GUILayout.Width(width - 32));
            GUILayout.BeginArea(new Rect(10, 10, width, Screen.height - 20), GUI.skin.box);
            GetComponent<DigiPhantCameraPreview>()?.DrawInline(width - 20);
            GetComponent<DigiPhantRecording>()?.DrawControls(width - 32);
            scroll = GUILayout.BeginScrollView(scroll);
            Label("DIGIPHANT | collective digital twin");
            Label("Choose your group size");
            int count = GUILayout.Toolbar(performerCount - 1, new[] { "1", "2", "3", "4" }) + 1;
            if (count != performerCount) SetPerformerCount(count);
            bool upper = GUILayout.Toolbar(upperBodyOnly ? 1 : 0, new[] { "Full body", "Seated / upper body" }) == 1;
            if (upper != upperBodyOnly) SetUpperBodyOnly(upper);
            if (upperBodyOnly) Label("Keep shoulders and hands visible. Raise hands for legs; tilt shoulders for steering, head and tail. Solo: left hand also drives travel; right hand curls trunk.");
            int mode = GUILayout.Toolbar((int)inputMode, new[] { "Test sliders", "Camera" });
            if (mode != (int)inputMode) SetInputMode((InputMode)mode);
            Label(Status);
            GetComponent<DigiPhantLocomotion>()?.DrawControls(width - 32);
            if (inputMode == InputMode.Camera)
            {
                for (int i = 1; i <= performerCount; i++)
                {
                    float readingTime = Time.realtimeSinceStartup;
                    bool visible = UsesRoleZones ? ZoneRecentlyVisible(i, readingTime) : IsTracked(i, readingTime);
                    Label("Performer " + i + (visible ? " · visible" : " · waiting / lost"));
                }
                if (RequirePalmCalibration)
                {
                    int palmPerformer = TrunkPerformer;
                    float now = Time.realtimeSinceStartup;
                    if (ClapPerformer != 0)
                    {
                        var p1Label = new GUIStyle(labelStyle);
                        p1Label.normal.textColor = new Color(0.86f, 0.55f, 1f);
                        GUILayout.Label($"P1 pose detected · claps {ClapCount}", p1Label, GUILayout.Width(width - 32));
                        if (IsCalibrated)
                        {
                            string leftCurls = curledFingers[0] < 0 ? "not visible" : $"{curledFingers[0]}/4";
                            string rightCurls = curledFingers[1] < 0 ? "not visible" : $"{curledFingers[1]}/4";
                            GUILayout.Label($"Curled fingers · left {leftCurls} · right {rightCurls}",
                                p1Label, GUILayout.Width(width - 32));
                        }
                    }
                    if (palmPerformer != 0)
                    {
                        bool tracked = IsTracked(palmPerformer, now);
                        int visiblePalms = tracked ? openPalmCount[palmPerformer - 1] : 0;
                        int visibleFists = CountVisibleFists(palmPerformer, now);
                        string face = tracked && faceVisible[palmPerformer - 1] ? "visible" : "waiting";
                        string trunkRole = performerCount == 1 ? "P2 trunk swat · solo test" : "P2 trunk swat";
                        Label($"{trunkRole} · face {face} · fists {visibleFists} · open palms {visiblePalms}");
                    }
                    Label("For neutral, P1 shows an open palm. P2 holds one fist beside their face.");
                }
                if (!IsCalibrated) Label("Set neutral pose to begin controlling the elephant.");
                if (CalibrationPending)
                {
                    int seconds = Mathf.Max(0, Mathf.CeilToInt(calibrationDeadline - Time.realtimeSinceStartup));
                    Label("Setting neutral pose in " + seconds + " seconds — hold your resting pose.");
                    if (GUILayout.Button("Cancel countdown")) CancelCalibrationCountdown();
                }
                else if (GUILayout.Button("Set neutral pose (10 seconds)"))
                    BeginCalibrationCountdown(Time.realtimeSinceStartup);
                if (GUILayout.Button("Reassign people")) ReassignPeople();
                Label("Hold a comfortable pose, then set neutral.");
            }
            else
            {
                Label("Move a slider to test its elephant part.");
                foreach (var c in controls)
                {
                    Label(c.label + "  · P" + c.performer);
                    c.testValue = GUILayout.HorizontalSlider(c.testValue, -1, 1);
                }
                if (GUILayout.Button("Reset body sliders")) ResetControls();
            }
            GUILayout.Space(8);
            Label("To adapt: stop Play, select DigiPhant Controls,\nthen edit Controls in the Inspector.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
