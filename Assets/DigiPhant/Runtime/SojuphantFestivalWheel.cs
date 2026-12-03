using UnityEngine;

namespace DigiPhant
{
    public sealed class SojuphantFestivalWheel : MonoBehaviour
    {
        public Transform rotor;
        public Transform[] cabins;

        void Update()
        {
            if (!rotor) return;
            float angle = Time.time * 3.3f % 360f;
            rotor.localRotation = Quaternion.Euler(0, 0, angle);
            foreach (var cabin in cabins)
                if (cabin) cabin.localRotation = Quaternion.Euler(0, 0, -angle);
        }
    }
}
