using System;
using UnityEngine;

namespace DigiPhant
{
    // Accumulate only accepted observations. Missing landmarks never contribute a zero.
    internal sealed class SojuphantNeutralSamples
    {
        const int MinimumSamples = 3;

        struct Mean
        {
            float sum, confidence, screenY;
            public int Count { get; private set; }
            public bool Ready => Count >= MinimumSamples;
            public float Value => Ready ? sum / Count : 0;
            public float Confidence => Ready ? confidence / Count : 0;
            public float ScreenY => Ready ? screenY / Count : -1;

            public void Add(float value, float quality, float y = 0)
            {
                sum += value;
                confidence += quality;
                screenY += y;
                Count++;
            }
        }

        readonly Mean[] movement = new Mean[6];
        readonly Mean[] trunk = new Mean[5];
        readonly Mean[] nose = new Mean[2];
        Mean roll;

        public int Frames { get; private set; }

        public void Add(PerformerFrame pose, bool hands, bool isTrunk, float cutoff, float noseRadius)
        {
            bool usable = false;
            for (int i = 0; i < movement.Length; i++)
            {
                float quality = pose.confidence[i];
                if (quality <= 0 || quality < cutoff) continue;
                float screenY = i < 2 && hands && pose.wristImageY?.Length == 2 ? pose.wristImageY[i] : .5f;
                if (i < 2 && (screenY < 0 || screenY > 1)) continue;
                movement[i].Add(Mathf.Clamp(pose.values[i], -3, 3), quality, screenY);
                usable = true;
            }
            if (hands)
            {
                if (pose.headRoll != null && pose.headRoll[1] > 0 && pose.headRoll[1] >= cutoff)
                {
                    roll.Add(pose.headRoll[0], pose.headRoll[1]);
                    usable = true;
                }
                if (pose.trunkHeights != null)
                    for (int i = 0; i < trunk.Length; i++)
                    {
                        float quality = pose.trunkHeights[i * 3 + 1];
                        float y = pose.trunkHeights[i * 3 + 2];
                        if (quality <= 0 || quality < cutoff || y < 0 || y > 1) continue;
                        if (isTrunk && i >= 3 && !NoseHeld(pose.noseHolds?[i - 3], cutoff, noseRadius)) continue;
                        trunk[i].Add(pose.trunkHeights[i * 3], quality, y);
                        usable = true;
                    }
                if (pose.noseHolds != null)
                    for (int i = 0; i < nose.Length; i++)
                    {
                        var hold = pose.noseHolds[i];
                        if (NoseHeld(hold, cutoff, noseRadius)) nose[i].Add(hold.distance, hold.confidence);
                    }
            }
            if (usable) Frames++;
        }

        static bool NoseHeld(SojuphantNoseHold hold, float cutoff, float radius) =>
            hold != null && hold.distance >= 0 && hold.distance <= radius && hold.confidence > 0 && hold.confidence >= cutoff;

        public PerformerFrame Average(int slot)
        {
            var pose = new PerformerFrame
            {
                slot = slot,
                values = new float[6],
                confidence = new float[6],
                wristImageY = new[] { movement[0].ScreenY, movement[1].ScreenY },
                headRoll = roll.Ready ? new[] { roll.Value, roll.Confidence } : null,
                trunkHeights = new float[15],
                noseHolds = new SojuphantNoseHold[2]
            };
            for (int i = 0; i < movement.Length; i++)
            {
                pose.values[i] = movement[i].Value;
                pose.confidence[i] = movement[i].Confidence;
            }
            for (int i = 0; i < trunk.Length; i++)
            {
                pose.trunkHeights[i * 3] = trunk[i].Value;
                pose.trunkHeights[i * 3 + 1] = trunk[i].Confidence;
                pose.trunkHeights[i * 3 + 2] = trunk[i].ScreenY;
            }
            for (int i = 0; i < nose.Length; i++)
                pose.noseHolds[i] = new SojuphantNoseHold
                { distance = nose[i].Ready ? nose[i].Value : -1, confidence = nose[i].Confidence };
            return pose;
        }

        public void Clear()
        {
            Array.Clear(movement, 0, movement.Length);
            Array.Clear(trunk, 0, trunk.Length);
            Array.Clear(nose, 0, nose.Length);
            roll = default;
            Frames = 0;
        }
    }
}
