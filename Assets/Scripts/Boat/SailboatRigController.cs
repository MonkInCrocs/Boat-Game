using UnityEngine;

namespace BoatGame.Boat
{
    /// <summary>
    /// Animates the rigged J/24 bones (Rudder_Tiller, Boom_Mainsail, Jib_Pivot)
    /// from SailboatPhysics telemetry.
    /// </summary>
    public class SailboatRigController : MonoBehaviour
    {
        [SerializeField] private SailboatPhysics physics;

        private Transform _hullRoot;
        private Transform _rudderBone;
        private Transform _rudderPortBone;
        private Transform _rudderStbdBone;
        private Transform _boomBone;

        private Quaternion _rudderRestLocal;
        private Quaternion _rudderPortRestLocal;
        private Quaternion _rudderStbdRestLocal;
        private Quaternion _boomRestLocal;

        private void Awake()
        {
            if (physics == null) physics = GetComponent<SailboatPhysics>();

            _hullRoot = FindDeep(transform, "Hull_Root");
            _rudderBone = FindDeep(transform, "Rudder_Tiller");
            _rudderPortBone = FindDeep(transform, "Rudder_Port");
            _rudderStbdBone = FindDeep(transform, "Rudder_Stbd");
            _boomBone = FindDeep(transform, "Boom_Mainsail");

            if (_rudderBone != null) _rudderRestLocal = _rudderBone.localRotation;
            if (_rudderPortBone != null) _rudderPortRestLocal = _rudderPortBone.localRotation;
            if (_rudderStbdBone != null) _rudderStbdRestLocal = _rudderStbdBone.localRotation;
            if (_boomBone != null) _boomRestLocal = _boomBone.localRotation;
        }

        private void LateUpdate()
        {
            if (physics == null) return;

            // Rotate Rudder_Tiller & twin rudders around the boat's vertical axis (transform.up)
            RotateAroundBoatUp(_rudderBone, _rudderRestLocal, -physics.RudderAngle);
            RotateAroundBoatUp(_rudderPortBone, _rudderPortRestLocal, -physics.RudderAngle);
            RotateAroundBoatUp(_rudderStbdBone, _rudderStbdRestLocal, -physics.RudderAngle);

            // Rotate Boom_Mainsail horizontally left/right around the boat's vertical mast axis (transform.up)
            RotateAroundBoatUp(_boomBone, _boomRestLocal, physics.BoomAngleDeg);
        }

        private void RotateAroundBoatUp(Transform bone, Quaternion restLocal, float angleDeg)
        {
            if (bone == null) return;
            Vector3 localAxis = bone.parent.InverseTransformDirection(transform.up);
            bone.localRotation = Quaternion.AngleAxis(angleDeg, localAxis) * restLocal;
        }

        private static Transform FindDeep(Transform parent, string targetName)
        {
            if (parent.name == targetName) return parent;
            foreach (Transform child in parent)
            {
                Transform found = FindDeep(child, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
