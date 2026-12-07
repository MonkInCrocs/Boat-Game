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
        private Transform _boomBone;

        private Quaternion _rudderRestLocal;
        private Quaternion _boomRestLocal;

        private void Awake()
        {
            if (physics == null) physics = GetComponent<SailboatPhysics>();

            _hullRoot = FindDeep(transform, "Hull_Root");
            _rudderBone = FindDeep(transform, "Rudder_Tiller");
            _boomBone = FindDeep(transform, "Boom_Mainsail");

            if (_rudderBone != null) _rudderRestLocal = _rudderBone.localRotation;
            if (_boomBone != null) _boomRestLocal = _boomBone.localRotation;
        }

        private void LateUpdate()
        {
            if (physics == null) return;

            // Rotate Rudder_Tiller around the boat's vertical axis (transform.up)
            if (_rudderBone != null)
            {
                Vector3 localAxis = _rudderBone.parent.InverseTransformDirection(transform.up);
                _rudderBone.localRotation = Quaternion.AngleAxis(-physics.RudderAngle, localAxis) * _rudderRestLocal;
            }

            // Rotate Boom_Mainsail horizontally left/right around the boat's vertical mast axis (transform.up)
            if (_boomBone != null)
            {
                Vector3 localAxis = _boomBone.parent.InverseTransformDirection(transform.up);
                _boomBone.localRotation = Quaternion.AngleAxis(physics.BoomAngleDeg, localAxis) * _boomRestLocal;
            }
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
