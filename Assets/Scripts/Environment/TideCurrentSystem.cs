using UnityEngine;

namespace BoatGame.Environment
{
    /// <summary>
    /// Simulates tidal flood/ebb cycles and spatially varying water currents/eddies.
    /// </summary>
    public class TideCurrentSystem : MonoBehaviour
    {
        public static TideCurrentSystem Instance { get; private set; }

        [Header("Tidal Cycle")]
        [Tooltip("Full flood-ebb cycle duration in seconds.")]
        public float tidePeriodSeconds = 180f;

        [Tooltip("Primary flood current direction in degrees (0 = North/+Z, 90 = East/+X).")]
        [Range(0f, 360f)]
        public float floodDirectionDegrees = 90f;

        [Tooltip("Peak base current speed in m/s (0.75 m/s ≈ 1.45 knots).")]
        [Range(0f, 5f)]
        public float peakCurrentSpeed = 0.75f;

        [Tooltip("Vertical tidal water level amplitude in meters.")]
        public float tideHeightAmplitude = 0.35f;

        [Header("Spatial Variation (Eddies & Channels)")]
        public float eddySpatialScale = 0.004f;
        [Range(0f, 45f)]
        public float maxEddyDeflectionDegrees = 25f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// Normalized tide phase in [-1, 1], where +1 is peak flood and -1 is peak ebb.
        /// </summary>
        public float GetTidePhase()
        {
            if (tidePeriodSeconds <= 0.01f) return 0f;
            return Mathf.Sin((2f * Mathf.PI * Time.time) / tidePeriodSeconds);
        }

        /// <summary>
        /// Vertical water level offset from the tidal cycle.
        /// </summary>
        public float GetTideHeightOffset()
        {
            return GetTidePhase() * tideHeightAmplitude;
        }

        /// <summary>
        /// Returns the horizontal water current velocity (m/s) at a given world position.
        /// </summary>
        public Vector3 GetCurrentAt(Vector3 worldPos)
        {
            float phase = GetTidePhase();

            // Spatial speed & angle modulation for channels and eddies
            float speedNoise = Mathf.PerlinNoise(
                worldPos.x * eddySpatialScale + 100f,
                worldPos.z * eddySpatialScale + 100f
            );
            float angleNoise = Mathf.PerlinNoise(
                worldPos.x * eddySpatialScale + 312.4f,
                worldPos.z * eddySpatialScale + 719.2f
            ) * 2f - 1f;

            float speedScale = Mathf.Lerp(0.6f, 1.5f, speedNoise);
            float speed = peakCurrentSpeed * phase * speedScale;

            float dirDeg = floodDirectionDegrees + angleNoise * maxEddyDeflectionDegrees;
            float dirRad = dirDeg * Mathf.Deg2Rad;

            return new Vector3(Mathf.Sin(dirRad), 0f, Mathf.Cos(dirRad)) * speed;
        }
    }
}
