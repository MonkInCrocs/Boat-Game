using UnityEngine;
using BoatGame.Environment;

namespace BoatGame.Boat
{
    /// <summary>
    /// Dedicated physics class for the 470 Olympic Dinghy (4.7m, 380kg).
    /// Uses surface-clamped 4-point wave buoyancy so the lightweight hull
    /// rides cleanly on top of ocean swells without half-sinking or launching off crests.
    /// </summary>
    public class Dinghy470Physics : SailboatPhysics
    {
        [Header("470 Dinghy Wave Riding")]
        [Tooltip("Target freeboard height of the 470 origin above the local wave surface.")]
        public float targetRideHeight = 0.06f;
        public float maxVerticalWaveSpeed = 1.4f;
        public float surfaceFollowStiffness = 22f;
        public float surfaceDamping = 8f;

        protected override void Awake()
        {
            boatMass = 380f;
            sailForceMultiplier = 82f;
            maxForwardThrust = 2500f;
            rudderAuthority = 1400f;
            rudderDragFactor = 35f;
            keelLateralDrag = 1900f;
            hullForwardDrag = 38f;
            hullQuadraticDrag = 6f;
            rightingTorqueStrength = 4800f;
            heelRollDamping = 1600f;
            yawDamping = 1300f;
            pitchDamping = 1200f;

            bowSample = new Vector3(0f, 0f, 1.9f);
            sternSample = new Vector3(0f, 0f, -1.9f);
            portSample = new Vector3(-0.68f, 0f, 0f);
            starboardSample = new Vector3(0.68f, 0f, 0f);

            base.Awake();
            _rb.centerOfMass = new Vector3(0f, -0.15f, 0f);
            _rb.inertiaTensor = new Vector3(1400f, 1800f, 450f);
            _rb.inertiaTensorRotation = Quaternion.identity;
        }

        protected override void ApplyBuoyancy()
        {
            // Sample 4 hull points to compute average wave height + gentle wave pitch/roll
            float hBow = SampleWave(bowSample);
            float hStern = SampleWave(sternSample);
            float hPort = SampleWave(portSample);
            float hStbd = SampleWave(starboardSample);

            float avgWaveY = (hBow + hStern + hPort + hStbd) * 0.25f;
            float targetY = avgWaveY + targetRideHeight;

            // Smooth vertical spring-damper with clamped vertical velocity so the dinghy never jumps
            float heightError = targetY - _rb.position.y;
            float desiredVy = Mathf.Clamp(heightError * surfaceFollowStiffness, -maxVerticalWaveSpeed, maxVerticalWaveSpeed);
            float accelY = (desiredVy - _rb.linearVelocity.y) * surfaceDamping + Physics.gravity.magnitude;

            _rb.AddForce(Vector3.up * (accelY * _rb.mass), ForceMode.Force);

            // Gentle wave-slope pitch and roll torques
            float wavePitch = (hBow - hStern) / 3.8f;
            float waveRoll = (hPort - hStbd) / 1.36f;

            Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

            _rb.AddTorque(flatRight * (-wavePitch * 650f), ForceMode.Force);
            _rb.AddTorque(flatForwardOrZero(flatFwd) * (waveRoll * 450f), ForceMode.Force);
        }

        private float SampleWave(Vector3 localOffset)
        {
            Vector3 wp = transform.TransformPoint(localOffset);
            return WaterSimulation.Instance != null
                ? WaterSimulation.Instance.GetWaterHeight(wp.x, wp.z)
                : 0f;
        }

        private static Vector3 flatForwardOrZero(Vector3 v) => v.sqrMagnitude > 0.001f ? v : Vector3.forward;
    }
}
