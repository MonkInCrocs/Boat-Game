using UnityEngine;

namespace BoatGame.Environment
{
    /// <summary>
    /// Simulates true wind with temporal gusts, direction shifts, and spatial wind streaks.
    /// Convention: windFromDegrees follows nautical convention (0 = from North/+Z, 90 = from East/+X).
    /// </summary>
    public class WindSystem : MonoBehaviour
    {
        public static WindSystem Instance { get; private set; }

        [Header("Base Wind")]
        [Tooltip("Direction wind is blowing FROM in degrees (0 = North/+Z, 90 = East/+X).")]
        [Range(0f, 360f)]
        public float baseWindFromDegrees = 45f;

        [Tooltip("Base wind speed in m/s (7.5 m/s ≈ 14.6 knots).")]
        [Range(0f, 25f)]
        public float baseWindSpeed = 7.5f;

        [Header("Temporal Variation (Gusts & Shifts)")]
        [Range(0f, 0.6f)]
        public float gustSpeedVariance = 0.30f;

        [Range(0f, 30f)]
        public float directionShiftDegrees = 12f;

        [Tooltip("Speed of temporal gust/shift evolution.")]
        public float temporalFrequency = 0.08f;

        [Header("Spatial Variation (Wind Streaks)")]
        [Tooltip("World-space scale of gust patches (smaller = larger patches).")]
        public float spatialFrequency = 0.008f;

        [Range(0f, 0.5f)]
        public float spatialSpeedVariance = 0.20f;

        public const float MsToKnots = 1.943844f;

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
        /// Returns the true wind velocity vector (m/s) at the given world position.
        /// The vector points in the direction the wind is blowing TOWARD.
        /// </summary>
        public Vector3 GetTrueWindAt(Vector3 worldPos)
        {
            float t = Time.time * temporalFrequency;

            // Temporal speed & direction modulation
            float gustNoise = Mathf.PerlinNoise(t, 13.7f) * 2f - 1f;
            float shiftNoise = Mathf.PerlinNoise(t * 0.7f, 47.3f) * 2f - 1f;

            // Spatial patch modulation
            float spatialNoise = Mathf.PerlinNoise(
                worldPos.x * spatialFrequency + t * 0.5f,
                worldPos.z * spatialFrequency + t * 0.5f
            ) * 2f - 1f;

            float speedMultiplier = 1f + gustNoise * gustSpeedVariance + spatialNoise * spatialSpeedVariance;
            float speed = Mathf.Max(0.5f, baseWindSpeed * speedMultiplier);

            float fromDeg = baseWindFromDegrees + shiftNoise * directionShiftDegrees;
            // Wind blows TOWARD (fromDeg + 180)
            float towardRad = (fromDeg + 180f) * Mathf.Deg2Rad;

            return new Vector3(Mathf.Sin(towardRad), 0f, Mathf.Cos(towardRad)) * speed;
        }

        /// <summary>
        /// Returns the apparent wind vector (m/s) experienced by a moving boat.
        /// </summary>
        public Vector3 GetApparentWind(Vector3 worldPos, Vector3 boatVelocity)
        {
            Vector3 trueWind = GetTrueWindAt(worldPos);
            Vector3 horizontalVel = new Vector3(boatVelocity.x, 0f, boatVelocity.z);
            return trueWind - horizontalVel;
        }

        /// <summary>
        /// Converts a wind velocity vector (pointing toward) into nautical "from" degrees (0-360).
        /// </summary>
        public static float VectorToWindFromDegrees(Vector3 windToward)
        {
            Vector3 flat = new Vector3(windToward.x, 0f, windToward.z);
            if (flat.sqrMagnitude < 0.0001f) return 0f;
            float towardDeg = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            return Mathf.Repeat(towardDeg + 180f, 360f);
        }
    }
}
