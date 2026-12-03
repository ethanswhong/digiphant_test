using System;
using UnityEngine;

namespace DigiPhant
{
    [Serializable]
    public sealed class SojuphantGestureSettings
    {
        [Min(0)] public float rollDeadZone = 4;
        [Min(1)] public float fullRoll = 25;
        [Min(0)] public float rollSensitivity = 1;
        [Min(0)] public float rollSmoothing = 12;
        public bool experimentalFingerTravel;
        [Min(0)] public float travelDeadZone = .10f;
        [Min(.05f)] public float travelUpRange = .65f;
        [Min(.05f)] public float travelDownRange = .55f;
        [Min(0)] public float travelSensitivity = 1;
        [Range(0, .99f)] public float indexStart = .58f;
        [Range(.01f, 1)] public float indexFull = .96f;
        public bool enableReverse = true;
        [Range(0, .99f)] public float thumbStart = .72f;
        [Range(.01f, 1)] public float thumbFull = .97f;
        [Min(.1f)] public float handSwitchDelay = .35f;
        [Min(0)] public float trunkNoseRadius = .55f;
        [Min(0)] public float trunkNoseReleaseSlack = .20f;
        [Min(0)] public float trunkOcclusionGrace = .40f;
        [Min(0)] public float trunkDisplacementDeadZone = .008f;
        [Min(.01f)] public float trunkUpRange = .065f;
        [Min(.01f)] public float trunkDownRange = .085f;
        [Min(0)] public float trunkUpGain = 1.35f;
        [Min(0)] public float trunkDownGain = 1f;
        [Min(0)] public float trunkSmoothing = 17;
        [Range(0, 1)] public float drinkGrip = .88f;
        [Min(.05f)] public float drinkNear = .42f;
        [Min(.05f)] public float drinkDirectNear = .25f;
        [Min(.05f)] public float drinkAway = .75f;
        [Min(.05f)] public float drinkHold = .18f;
        [Min(0)] public float drinkCooldown = 1.5f;
    }

    [Serializable]
    public sealed class SojuphantNoseHold
    {
        public float distance;
        public float confidence;
    }

    [Serializable]
    public sealed class SojuphantHand
    {
        public int side;
        public float[] metrics;
        public float Thumb => metrics[0];
        public float Index => metrics[1];
        public float Grip => Mathf.Max(metrics[1], metrics[2]);
        public float Height => metrics[5];
        public float MouthDistance => metrics[6];
    }
}
