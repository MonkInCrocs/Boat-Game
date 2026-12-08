using UnityEngine;

namespace BoatGame.Environment
{
    /// <summary>
    /// Evaluates multi-octave wave height/normals on CPU and synchronizes parameters
    /// with the URP water shader. Also enforces the approximate open-sea arena boundary.
    /// </summary>
    public class WaterSimulation : MonoBehaviour
    {
        public static WaterSimulation Instance { get; private set; }

        [System.Serializable]
        public struct WaveOctave
        {
            public Vector2 direction;
            public float amplitude;
            public float wavelength;
            public float speed;
        }

        [Header("Wave Octaves (Matched with Shader)")]
        public WaveOctave wave1 = new WaveOctave
        {
            direction = new Vector2(0.8f, 0.6f),
            amplitude = 0.45f,
            wavelength = 55f,
            speed = 3.6f
        };

        public WaveOctave wave2 = new WaveOctave
        {
            direction = new Vector2(-0.5f, 0.86f),
            amplitude = 0.24f,
            wavelength = 32f,
            speed = 2.5f
        };

        public WaveOctave wave3 = new WaveOctave
        {
            direction = new Vector2(0.3f, -0.95f),
            amplitude = 0.10f,
            wavelength = 18f,
            speed = 1.8f
        };

        [Header("Water Material & Visuals")]
        public Material waterMaterial;
        public Transform waterPlaneTransform;

        [Header("Arena Boundary")]
        [Tooltip("Soft warning radius in meters (buoys placed here).")]
        public float warningRadius = 950f;

        [Tooltip("Hard outer boundary radius in meters.")]
        public float arenaBoundaryRadius = 1000f;

        [Tooltip("Strength of restoring force between warningRadius and arenaBoundaryRadius.")]
        public float boundaryPushStrength = 8000f;

        private static readonly int Wave1Id = Shader.PropertyToID("_Wave1");
        private static readonly int Wave2Id = Shader.PropertyToID("_Wave2");
        private static readonly int Wave3Id = Shader.PropertyToID("_Wave3");
        private static readonly int SimTimeId = Shader.PropertyToID("_SimTime");
        private static readonly int TideOffsetId = Shader.PropertyToID("_TideOffset");
        private static readonly int ChopScaleId = Shader.PropertyToID("_WindChopScale");
        private static readonly int BoatInvMatrixId = Shader.PropertyToID("_BoatInvMatrix");
        private static readonly int BoatMaskParamsId = Shader.PropertyToID("_BoatMaskParams");

        private float _windChopScale = 1f;
        private Boat.SailboatPhysics _cachedBoat;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            // Scale wind chop slightly with wind speed
            if (WindSystem.Instance != null)
            {
                float windRatio = Mathf.Clamp(WindSystem.Instance.baseWindSpeed / 7.5f, 0.4f, 2.0f);
                _windChopScale = Mathf.Lerp(_windChopScale, windRatio, Time.deltaTime * 0.5f);
            }

            float tideOffset = TideCurrentSystem.Instance != null
                ? TideCurrentSystem.Instance.GetTideHeightOffset()
                : 0f;

            if (waterMaterial != null)
            {
                waterMaterial.SetVector(Wave1Id, PackWave(wave1, 1f));
                waterMaterial.SetVector(Wave2Id, PackWave(wave2, 1f));
                waterMaterial.SetVector(Wave3Id, PackWave(wave3, _windChopScale));
                waterMaterial.SetFloat(SimTimeId, Time.time);
                waterMaterial.SetFloat(TideOffsetId, tideOffset);
                waterMaterial.SetFloat(ChopScaleId, _windChopScale);

                UpdateBoatWaterMask();
            }
        }

        private void UpdateBoatWaterMask()
        {
            if (SailingCourseManager.Instance != null && SailingCourseManager.Instance.sailboat != null)
                _cachedBoat = SailingCourseManager.Instance.sailboat;
            else if (_cachedBoat == null)
                _cachedBoat = FindFirstObjectByType<Boat.SailboatPhysics>();

            if (_cachedBoat == null)
            {
                waterMaterial.SetVector(BoatMaskParamsId, Vector4.zero);
                return;
            }

            waterMaterial.SetMatrix(BoatInvMatrixId, _cachedBoat.transform.worldToLocalMatrix);

            // (halfBeamX, halfLengthZ, minY, maxY) tailored per boat class
            Vector4 maskParams;
            if (_cachedBoat is Boat.Dinghy470Physics)
                maskParams = new Vector4(0.76f, 2.25f, -0.45f, 0.44f);
            else if (_cachedBoat is Boat.Class40Physics)
                maskParams = new Vector4(2.10f, 5.95f, -1.10f, 1.25f);
            else
                maskParams = new Vector4(1.18f, 3.45f, -0.95f, 0.85f);
            waterMaterial.SetVector(BoatMaskParamsId, maskParams);
        }

        private static Vector4 PackWave(WaveOctave w, float ampScale)
        {
            Vector2 d = w.direction.sqrMagnitude > 0.0001f ? w.direction.normalized : Vector2.right;
            return new Vector4(d.x, d.y, w.amplitude * ampScale, w.wavelength);
        }

        /// <summary>
        /// Evaluates exact water surface Y height at world (x, z).
        /// </summary>
        public float GetWaterHeight(float x, float z)
        {
            float t = Time.time;
            float tide = TideCurrentSystem.Instance != null
                ? TideCurrentSystem.Instance.GetTideHeightOffset()
                : 0f;

            float h = tide;
            h += EvalWaveHeight(wave1, x, z, t, 1f);
            h += EvalWaveHeight(wave2, x, z, t, 1f);
            h += EvalWaveHeight(wave3, x, z, t, _windChopScale);
            return h;
        }

        private static float EvalWaveHeight(WaveOctave w, float x, float z, float t, float ampScale)
        {
            Vector2 d = w.direction.sqrMagnitude > 0.0001f ? w.direction.normalized : Vector2.right;
            float k = (2f * Mathf.PI) / Mathf.Max(0.1f, w.wavelength);
            float phase = k * (d.x * x + d.y * z) - w.speed * t;
            return w.amplitude * ampScale * Mathf.Sin(phase);
        }

        /// <summary>
        /// Returns true if the position is inside the soft boundary warning zone.
        /// </summary>
        public bool IsNearBoundary(Vector3 worldPos, out float normalizedProximity)
        {
            float dist = new Vector2(worldPos.x, worldPos.z).magnitude;
            if (dist <= warningRadius)
            {
                normalizedProximity = 0f;
                return false;
            }
            normalizedProximity = Mathf.Clamp01((dist - warningRadius) / Mathf.Max(1f, arenaBoundaryRadius - warningRadius));
            return true;
        }

        /// <summary>
        /// Soft restoring force pushing the boat back inside the arena boundary.
        /// </summary>
        public Vector3 GetBoundaryReturnForce(Vector3 worldPos)
        {
            Vector2 flat = new Vector2(worldPos.x, worldPos.z);
            float dist = flat.magnitude;
            if (dist <= warningRadius || dist < 0.001f) return Vector3.zero;

            float t = Mathf.Clamp01((dist - warningRadius) / Mathf.Max(1f, arenaBoundaryRadius - warningRadius));
            Vector2 inward = -flat / dist;
            float mag = boundaryPushStrength * t * t;
            return new Vector3(inward.x, 0f, inward.y) * mag;
        }
    }
}
