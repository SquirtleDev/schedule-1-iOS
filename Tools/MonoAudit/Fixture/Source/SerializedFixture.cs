using UnityEngine;

namespace MonoAuditFixture
{
    public sealed class SerializedFixture : MonoBehaviour
    {
        [SerializeField] private int seed = 7;

        public int Evaluate() => seed * 3 + 2;

        private void Awake()
        {
            if (Evaluate() != 125)
                Debug.LogError("Fixture scene lost its serialized value.");
        }
    }
}
