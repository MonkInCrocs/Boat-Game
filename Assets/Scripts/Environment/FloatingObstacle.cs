using UnityEngine;

namespace BoatGame.Environment
{
    /// <summary>
    /// Makes a water obstacle (log, oil barrel, etc.) bob and rock gently on waves
    /// and defines the hull damage / score penalty when struck by the boat.
    /// </summary>
    public class FloatingObstacle : MonoBehaviour
    {
        [Header("Hazard Penalty")]
        public int scorePenalty = 100;
        public float healthDamage = 8f;

        [Header("Wave Bobbing")]
        public float verticalOffset = 0.05f;
        public float bobTiltDegrees = 6f;
        public float bobSpeed = 1.6f;

        private Vector3 _basePos;
        private float _baseYaw;
        private float _phase;

        private void Start()
        {
            _basePos = transform.position;
            _baseYaw = transform.eulerAngles.y;
            _phase = (_basePos.x * 0.13f + _basePos.z * 0.17f);
        }

        private void Update()
        {
            float waterY = WaterSimulation.Instance != null
                ? WaterSimulation.Instance.GetWaterHeight(_basePos.x, _basePos.z)
                : 0f;

            transform.position = new Vector3(_basePos.x, waterY + verticalOffset, _basePos.z);

            float tiltX = Mathf.Sin(Time.time * bobSpeed + _phase) * bobTiltDegrees;
            float tiltZ = Mathf.Cos(Time.time * (bobSpeed * 0.85f) + _phase) * bobTiltDegrees;
            transform.rotation = Quaternion.Euler(tiltX, _baseYaw, tiltZ);
        }
    }
}
