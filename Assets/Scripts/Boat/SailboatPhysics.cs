using UnityEngine;
using UnityEngine.InputSystem;
using BoatGame.Environment;

namespace BoatGame.Boat
{
    /// <summary>
    /// Simulates J/24 sailboat aerodynamics (mainsail, jib, apparent wind),
    /// hydrodynamics (keel lateral grip, hull drag, rudder authority, tide/current drift),
    /// and 4-point wave buoyancy.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class SailboatPhysics : MonoBehaviour
    {
        [Header("Controls & Sensitivity")]
        [Range(15f, 45f)] public float maxRudderAngle = 35f;
        public float rudderTurnRate = 90f;
        public float rudderAutoCenterRate = 45f;
        public float throttleRate = 0.85f;
        public float maxForwardThrust = 5200f;

        [Header("Sail Aerodynamics")]
        [Tooltip("Overall sail power multiplier.")]
        public float sailForceMultiplier = 155f;
        public float boomResponseSpeed = 6f;

        [Header("Hydrodynamics & Keel")]
        public float rudderAuthority = 2600f;
        public float rudderDragFactor = 70f;
        public float keelLateralDrag = 4800f;
        public float hullForwardDrag = 85f;
        public float hullQuadraticDrag = 14f;

        [Header("Stability & Buoyancy")]
        public float boatMass = 1400f;
        public float buoyancySpring = 40000f;
        public float buoyancyDamper = 5500f;
        public float rightingTorqueStrength = 12000f;
        [HideInInspector] public float rightingTorqueScale = 1f;
        [HideInInspector] public bool isInvertedCapsize;
        [HideInInspector] public bool hasExternalWheelInput;
        [HideInInspector] public float externalWheelTargetNormalized;
        [HideInInspector] public bool hasExternalThrottleInput;
        [HideInInspector] public float externalThrottleTarget;
        public float heelRollDamping = 3800f;
        public float yawDamping = 3500f;
        public float pitchDamping = 3000f;

        [Header("Buoyancy Sample Offsets (Local Space)")]
        public Vector3 bowSample = new Vector3(0f, -0.35f, 3.0f);
        public Vector3 sternSample = new Vector3(0f, -0.35f, -3.0f);
        public Vector3 portSample = new Vector3(-1.05f, -0.35f, 0f);
        public Vector3 starboardSample = new Vector3(1.05f, -0.35f, 0f);

        // Live telemetry for Rig & HUD
        public float RudderAngle { get; private set; }
        public float Throttle { get; private set; } = 0.5f;
        public float MainsheetTrim { get; private set; } = 0.25f;
        public float BoomAngleDeg { get; private set; }
        public float BoatSpeedKnots { get; private set; }
        public float WaterSpeedKnots { get; private set; }
        public float HeadingDeg { get; private set; }
        public float HeelAngleDeg { get; private set; }
        public Vector3 TrueWind { get; private set; }
        public Vector3 ApparentWind { get; private set; }
        public Vector3 CurrentVelocity { get; private set; }
        public bool IsLuffing { get; private set; }
        public bool IsNearBoundary { get; private set; }
        public float BoundaryProximity { get; private set; }

        public void ResetPhysicsState()
        {
            RudderAngle = 0f;
            Throttle = 0.5f;
            BoomAngleDeg = 0f;
            HeelAngleDeg = 0f;
            HeadingDeg = 0f;
            BoatSpeedKnots = 0f;
            WaterSpeedKnots = 0f;
            IsLuffing = false;
            isInvertedCapsize = false;
            rightingTorqueScale = 1f;

            transform.position = new Vector3(0f, 0.08f, 0f);
            transform.rotation = Quaternion.identity;

            if (_rb != null)
            {
                _rb.position = new Vector3(0f, 0.08f, 0f);
                _rb.rotation = Quaternion.identity;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        protected Rigidbody _rb;
        private float _luffFlutterPhase;

        protected virtual void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.mass = boatMass;
            _rb.centerOfMass = new Vector3(0f, -0.35f, 0f);
            _rb.linearDamping = 0.08f;
            _rb.angularDamping = 0.35f;

            // Ensure realistic boat inertia tensor even if no Collider is attached
            if (GetComponent<Collider>() == null)
            {
                _rb.inertiaTensor = new Vector3(5800f, 7200f, 1600f);
                _rb.inertiaTensorRotation = Quaternion.identity;
            }
        }

        private void Update()
        {
            ReadPlayerInput();
        }

        private void ReadPlayerInput()
        {
            var kb = Keyboard.current;

            // Rudder: Mobile Spin Wheel OR Keyboard A/D / Left/Right Arrow
            if (hasExternalWheelInput)
            {
                float targetAngle = Mathf.Clamp(externalWheelTargetNormalized, -1f, 1f) * maxRudderAngle;
                RudderAngle = Mathf.MoveTowards(RudderAngle, targetAngle, rudderTurnRate * 2.5f * Time.deltaTime);
            }
            else
            {
                float steerInput = 0f;
                if (kb != null)
                {
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerInput -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerInput += 1f;
                }

                if (Mathf.Abs(steerInput) > 0.01f)
                {
                    RudderAngle = Mathf.Clamp(
                        RudderAngle + steerInput * rudderTurnRate * Time.deltaTime,
                        -maxRudderAngle,
                        maxRudderAngle
                    );
                }
                else
                {
                    RudderAngle = Mathf.MoveTowards(RudderAngle, 0f, rudderAutoCenterRate * Time.deltaTime);
                }
            }

            // Speed / Throttle: Mobile Throttle Lever OR Keyboard W/S / Up/Down Arrow
            if (hasExternalThrottleInput)
            {
                Throttle = Mathf.Clamp(externalThrottleTarget, -0.35f, 1f);
            }
            else if (kb != null)
            {
                float throttleInput = 0f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttleInput += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttleInput -= 1f;

                if (Mathf.Abs(throttleInput) > 0.01f)
                {
                    Throttle = Mathf.Clamp(Throttle + throttleInput * throttleRate * Time.deltaTime, -0.35f, 1f);
                }
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 pos = _rb.position;

            // 1. Sample Environment
            TrueWind = WindSystem.Instance != null
                ? WindSystem.Instance.GetTrueWindAt(pos)
                : new Vector3(-5f, 0f, -5f);

            ApparentWind = WindSystem.Instance != null
                ? WindSystem.Instance.GetApparentWind(pos, _rb.linearVelocity)
                : TrueWind - new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);

            CurrentVelocity = TideCurrentSystem.Instance != null
                ? TideCurrentSystem.Instance.GetCurrentAt(pos)
                : Vector3.zero;

            // 2. Buoyancy (4-point wave sampling)
            ApplyBuoyancy();

            // 3. Sail & Jib Aerodynamics
            ApplySailForces(dt);

            // 4. Hydrodynamics (Keel, Hull Drag, Rudder)
            ApplyHydrodynamics();

            // 5. Righting Moment & Angular Stabilization
            ApplyStabilityTorques();

            // 6. Arena Boundary
            ApplyBoundary(pos);

            // 7. Update Telemetry
            Vector3 flatVel = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
            BoatSpeedKnots = flatVel.magnitude * WindSystem.MsToKnots;
            WaterSpeedKnots = (flatVel - CurrentVelocity).magnitude * WindSystem.MsToKnots;
            HeadingDeg = Mathf.Repeat(transform.eulerAngles.y, 360f);

            // Gimbal-free heel angle (0 = upright, 90 = on side, 180 = upside down)
            float tiltAngle = Vector3.Angle(transform.up, Vector3.up);
            float tiltSign = Vector3.Dot(transform.right, Vector3.up) >= 0f ? -1f : 1f;
            HeelAngleDeg = tiltAngle * tiltSign;
        }

        protected virtual void ApplyBuoyancy()
        {
            ApplyBuoyancyPoint(bowSample, 0.25f);
            ApplyBuoyancyPoint(sternSample, 0.25f);
            ApplyBuoyancyPoint(portSample, 0.25f);
            ApplyBuoyancyPoint(starboardSample, 0.25f);
        }

        private void ApplyBuoyancyPoint(Vector3 localOffset, float weight)
        {
            Vector3 worldPt = transform.TransformPoint(localOffset);
            float waterY = WaterSimulation.Instance != null
                ? WaterSimulation.Instance.GetWaterHeight(worldPt.x, worldPt.z)
                : 0f;

            float submersion = Mathf.Min(waterY - worldPt.y, 1.5f);
            if (submersion > 0f)
            {
                Vector3 ptVel = _rb.GetPointVelocity(worldPt);
                float upward = (submersion * buoyancySpring - ptVel.y * buoyancyDamper) * weight;
                upward = Mathf.Max(0f, upward);
                _rb.AddForceAtPosition(Vector3.up * upward, worldPt, ForceMode.Force);
            }
        }

        private void ApplySailForces(float dt)
        {
            if (isInvertedCapsize)
            {
                IsLuffing = true;
                return;
            }

            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

            float appSpeed = ApparentWind.magnitude;
            if (appSpeed < 0.2f)
            {
                IsLuffing = true;
                return;
            }

            Vector3 windTowardDir = ApparentWind / appSpeed;
            // Direction wind is coming FROM in boat-local horizontal plane
            Vector3 windFromDir = -windTowardDir;
            float windFromRight = Vector3.Dot(windFromDir, flatRight);
            float windFromForward = Vector3.Dot(windFromDir, flatForward);

            // Leeward side: if wind comes from starboard (+right), boom swings to port (-angle)
            float leewardSign = windFromRight >= 0f ? -1f : 1f;

            // Auto-trim mainsheet to optimal point-of-sail angle based on wind bow angle
            float windBowAngle = Mathf.Acos(Mathf.Clamp(windFromForward, -1f, 1f)) * Mathf.Rad2Deg;
            float optimalTrim = Mathf.InverseLerp(30f, 160f, windBowAngle);
            MainsheetTrim = Mathf.Lerp(MainsheetTrim, optimalTrim, dt * 3.5f);

            // Max boom swing allowed by auto-trimmed mainsheet
            float maxBoomAngle = Mathf.Lerp(10f, 78f, MainsheetTrim);

            // Ideal natural wind-pushed boom angle (points downwind from mast)
            float windTowardAngleFromStern = Vector3.SignedAngle(-flatForward, windTowardDir, Vector3.up);
            float targetBoomAngle = Mathf.Clamp(windTowardAngleFromStern, -maxBoomAngle, maxBoomAngle);

            // If wind is nearly dead ahead, boom stays near centerline and flutters
            if (windBowAngle < 26f)
            {
                _luffFlutterPhase += dt * 14f;
                targetBoomAngle = leewardSign * 6f + Mathf.Sin(_luffFlutterPhase) * 3.5f;
            }

            BoomAngleDeg = Mathf.Lerp(BoomAngleDeg, targetBoomAngle, dt * boomResponseSpeed);

            // Sail chord direction (pointing aft from mast at BoomAngleDeg)
            Vector3 boomDir = Quaternion.AngleAxis(BoomAngleDeg, Vector3.up) * (-flatForward);

            // Angle of attack between apparent wind (blowing toward) and boom chord
            float aoa = Vector3.SignedAngle(boomDir, windTowardDir, Vector3.up);
            float absAoa = Mathf.Abs(aoa);

            IsLuffing = absAoa < 10f || windBowAngle < 26f;

            // Lift & Drag coefficients (peaking around 35 deg, stalling > 75 deg)
            float liftCoeff = 0f;
            float dragCoeff = 0.015f;

            if (!IsLuffing)
            {
                if (absAoa <= 35f)
                {
                    liftCoeff = Mathf.Sin((absAoa / 35f) * (Mathf.PI * 0.5f)) * 1.35f;
                }
                else if (absAoa <= 75f)
                {
                    float stallT = (absAoa - 35f) / 40f;
                    liftCoeff = Mathf.Lerp(1.35f, 0.55f, stallT);
                }
                else
                {
                    liftCoeff = 0.25f;
                }
                dragCoeff = 0.10f + 0.75f * Mathf.Pow(Mathf.Sin(absAoa * Mathf.Deg2Rad), 2f);
            }

            float dynamicPressure = appSpeed * appSpeed * sailForceMultiplier;

            // Lift is perpendicular to apparent wind toward leeward/forward
            Vector3 liftDir = Vector3.Cross(Vector3.up, windTowardDir).normalized;
            if (Vector3.Dot(liftDir, flatForward) < 0f) liftDir = -liftDir;

            Vector3 totalSailForce = (liftDir * liftCoeff + windTowardDir * dragCoeff) * dynamicPressure;
            // Scale wind drive by positive throttle and add direct speed control thrust
            float windScale = Mathf.Clamp01(Throttle + 0.15f);
            Vector3 directDrive = flatForward * (Throttle * maxForwardThrust);
            Vector3 horizontalForce = new Vector3(totalSailForce.x, 0f, totalSailForce.z) * windScale + directDrive;

            _rb.AddForce(horizontalForce, ForceMode.Force);

            // Heeling torque from lateral sail force (heels boat to leeward, away from wind)
            float lateralForce = Vector3.Dot(horizontalForce, flatRight);
            _rb.AddTorque(flatForward * (lateralForce * 2.1f), ForceMode.Force);

            // Mild weather helm: subtle cue without overpowering the rudder
            float weatherHelm = -lateralForce * 0.04f * (1f - MainsheetTrim);
            _rb.AddTorque(Vector3.up * weatherHelm, ForceMode.Force);
        }

        private void ApplyHydrodynamics()
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

            Vector3 flatVel = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
            Vector3 waterRelVel = flatVel - CurrentVelocity;

            float forwardSpeed = Vector3.Dot(waterRelVel, flatForward);
            float lateralSpeed = Vector3.Dot(waterRelVel, flatRight);

            // Keel lateral resistance + hull forward drag
            Vector3 keelDragForce = -flatRight * (lateralSpeed * keelLateralDrag);
            float forwardDragMag = forwardSpeed * hullForwardDrag + Mathf.Sign(forwardSpeed) * forwardSpeed * forwardSpeed * hullQuadraticDrag;
            Vector3 forwardDragForce = -flatForward * forwardDragMag;

            // Induced rudder drag
            float rudderRad = RudderAngle * Mathf.Deg2Rad;
            float rudderDragMag = Mathf.Abs(forwardSpeed) * Mathf.Abs(Mathf.Sin(rudderRad)) * rudderDragFactor;
            Vector3 rudderDragForce = -flatForward * (Mathf.Sign(forwardSpeed) * rudderDragMag);

            _rb.AddForce(keelDragForce + forwardDragForce + rudderDragForce, ForceMode.Force);

            // Hydrodynamic rudder yaw torque (only invert steering when intentionally reversing)
            float effectiveSpeed = (Throttle < -0.05f && forwardSpeed < -0.5f)
                ? Mathf.Min(forwardSpeed, -1.5f)
                : Mathf.Max(forwardSpeed, 1.6f);
            float steerTorque = effectiveSpeed * Mathf.Sin(rudderRad) * rudderAuthority;
            _rb.AddTorque(Vector3.up * steerTorque, ForceMode.Force);
        }

        private void ApplyStabilityTorques()
        {
            if (isInvertedCapsize)
            {
                // Flip boat completely upside down (180 deg turtle)
                Vector3 invertedCorrection = Vector3.Cross(transform.up, Vector3.down);
                _rb.AddTorque(invertedCorrection * (rightingTorqueStrength * 0.55f), ForceMode.Force);
            }
            else
            {
                // Righting moment: Vector3.Cross(transform.up, Vector3.up) always points along
                // the exact torque axis that rotates transform.up back toward world up.
                Vector3 uprightCorrection = Vector3.Cross(transform.up, Vector3.up);
                _rb.AddTorque(uprightCorrection * (rightingTorqueStrength * rightingTorqueScale), ForceMode.Force);
            }

            // Angular damping
            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 angVel = _rb.angularVelocity;
            float rollRate = Vector3.Dot(angVel, flatForward);
            float pitchRate = Vector3.Dot(angVel, flatRight);
            float yawRate = angVel.y;

            _rb.AddTorque(-flatForward * (rollRate * heelRollDamping), ForceMode.Force);
            _rb.AddTorque(-flatRight * (pitchRate * pitchDamping), ForceMode.Force);
            _rb.AddTorque(-Vector3.up * (yawRate * yawDamping), ForceMode.Force);
        }

        private void ApplyBoundary(Vector3 pos)
        {
            if (WaterSimulation.Instance == null)
            {
                IsNearBoundary = false;
                BoundaryProximity = 0f;
                return;
            }

            IsNearBoundary = WaterSimulation.Instance.IsNearBoundary(pos, out float prox);
            BoundaryProximity = prox;

            if (IsNearBoundary)
            {
                Vector3 push = WaterSimulation.Instance.GetBoundaryReturnForce(pos);
                _rb.AddForce(push, ForceMode.Force);
            }

            // Hard clamp at outer boundary
            Vector2 flatPos = new Vector2(pos.x, pos.z);
            float maxR = WaterSimulation.Instance.arenaBoundaryRadius;
            if (flatPos.magnitude > maxR)
            {
                Vector2 clamped = flatPos.normalized * maxR;
                _rb.position = new Vector3(clamped.x, pos.y, clamped.y);
            }
        }
    }
}
