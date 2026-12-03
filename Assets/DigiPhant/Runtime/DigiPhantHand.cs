using System;
using UnityEngine;

namespace DigiPhant
{
    public enum HandSide { Left, Right }
    public enum HandFinger { Thumb, Index, Middle, Ring, Pinky }
    public enum HandSwipeDirection { Left = -1, None = 0, Right = 1 }

    // Indices match MediaPipe Hand Landmarker.
    public enum HandLandmark
    {
        Wrist,
        ThumbCmc, ThumbMcp, ThumbIp, ThumbTip,
        IndexMcp, IndexPip, IndexDip, IndexTip,
        MiddleMcp, MiddlePip, MiddleDip, MiddleTip,
        RingMcp, RingPip, RingDip, RingTip,
        PinkyMcp, PinkyPip, PinkyDip, PinkyTip
    }

    [Serializable]
    public sealed class HandFrame
    {
        public int side;
        public float[] image;
        public float[] world;
        public bool openPalm;
        public bool closedFist;
        public bool pinching;
        public long swipeId;
        public int swipeDirection;
    }

    public readonly struct TrackedHand
    {
        public const int LandmarkCount = 21;

        readonly HandFrame frame;

        internal TrackedHand(HandFrame frame) => this.frame = frame;

        public HandSide Side => (HandSide)frame.side;
        public bool IsOpenPalm => frame.openPalm;
        public bool IsClosedFist => frame.closedFist;
        public bool IsSwatFist
        {
            get
            {
                if (IsClosedFist) return true;
                if (IsOpenPalm || IsPinching) return false;
                int curled = 0;
                for (int finger = (int)HandFinger.Index; finger <= (int)HandFinger.Pinky; finger++)
                {
                    var bend = GetFingerBendDegrees((HandFinger)finger);
                    if (bend.y + bend.z >= 52f || bend.x >= 60f) curled++;
                }
                return curled >= 3;
            }
        }
        public bool IsSwatOpenHand
        {
            get
            {
                if (IsOpenPalm) return true;
                if (IsPinching || IsSwatFist) return false;
                int extended = 0;
                for (int finger = (int)HandFinger.Index; finger <= (int)HandFinger.Pinky; finger++)
                {
                    var bend = GetFingerBendDegrees((HandFinger)finger);
                    if (bend.x < 52f && bend.y + bend.z < 35f &&
                        GetFingerReach((HandFinger)finger) >= 1.25f)
                        extended++;
                }
                return extended >= 3;
            }
        }
        public bool IsPinching => frame.pinching;
        public bool HasWorldLandmarks => frame.world != null;
        public long SwipeId => frame.swipeId;
        public HandSwipeDirection SwipeDirection => (HandSwipeDirection)frame.swipeDirection;

        /// <summary>Unmirrored image coordinates. X goes right, Y goes down, and Z is relative to the wrist.</summary>
        public Vector3 GetImageLandmark(HandLandmark landmark) => ReadLandmark(frame.image, (int)landmark);

        /// <summary>MediaPipe hand-local coordinates in metres, centered on the hand.</summary>
        public bool TryGetWorldLandmark(HandLandmark landmark, out Vector3 position)
        {
            position = HasWorldLandmarks ? ReadLandmark(frame.world, (int)landmark) : default;
            return HasWorldLandmarks;
        }

        /// <summary>
        /// Finger flexion in degrees, from base joint to tip. The first angle
        /// uses the wrist as its reference. A straight joint is near zero.
        /// </summary>
        public Vector3 GetFingerBendDegrees(HandFinger finger)
        {
            if ((int)finger < 0 || (int)finger > (int)HandFinger.Pinky)
                throw new ArgumentOutOfRangeException(nameof(finger));

            int first = 1 + (int)finger * 4;
            var points = frame.world ?? frame.image;
            var wrist = ReadLandmark(points, 0);
            var baseJoint = ReadLandmark(points, first);
            var middleJoint = ReadLandmark(points, first + 1);
            var endJoint = ReadLandmark(points, first + 2);
            var tip = ReadLandmark(points, first + 3);
            var proximal = middleJoint - baseJoint;
            var middle = endJoint - middleJoint;
            return new Vector3(
                Vector3.Angle(baseJoint - wrist, proximal),
                Vector3.Angle(proximal, middle),
                Vector3.Angle(middle, tip - endJoint));
        }

        internal float GetFingerReach(HandFinger finger)
        {
            var points = frame.world ?? frame.image;
            var wrist = ReadLandmark(points, (int)HandLandmark.Wrist);
            var palm = ReadLandmark(points, (int)HandLandmark.MiddleMcp);
            var tip = ReadLandmark(points, (int)HandLandmark.ThumbTip + (int)finger * 4);
            return Vector3.Distance(wrist, tip) / Mathf.Max(0.0001f, Vector3.Distance(wrist, palm));
        }

        static Vector3 ReadLandmark(float[] values, int index)
        {
            if (index < 0 || index >= LandmarkCount)
                throw new ArgumentOutOfRangeException(nameof(index));

            int offset = index * 3;
            return new Vector3(values[offset], values[offset + 1], values[offset + 2]);
        }
    }
}
