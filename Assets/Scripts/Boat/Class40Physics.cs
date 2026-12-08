using UnityEngine;

namespace BoatGame.Boat
{
    /// <summary>
    /// Dedicated physics class for the Class40 Offshore Racing Yacht (12.19m, 4,500kg).
    /// High sail power, deep-keel righting moment, twin-rudder authority, and heavy wave-cutting inertia.
    /// </summary>
    public class Class40Physics : SailboatPhysics
    {
        protected override void Awake()
        {
            boatMass = 4500f;
            sailForceMultiplier = 310f;
            maxForwardThrust = 11500f;
            rudderAuthority = 7800f;
            rudderDragFactor = 140f;
            keelLateralDrag = 11500f;
            hullForwardDrag = 180f;
            hullQuadraticDrag = 28f;

            buoyancySpring = 125000f;
            buoyancyDamper = 16000f;
            rightingTorqueStrength = 38000f;
            heelRollDamping = 9500f;
            yawDamping = 7500f;
            pitchDamping = 7000f;

            bowSample = new Vector3(0f, -0.30f, 5.2f);
            sternSample = new Vector3(0f, -0.30f, -5.2f);
            portSample = new Vector3(-1.95f, -0.30f, 0f);
            starboardSample = new Vector3(1.95f, -0.30f, 0f);

            base.Awake();
            _rb.centerOfMass = new Vector3(0f, -0.65f, 0f);
            _rb.inertiaTensor = new Vector3(48000f, 56000f, 11000f);
            _rb.inertiaTensorRotation = Quaternion.identity;
        }
    }
}
