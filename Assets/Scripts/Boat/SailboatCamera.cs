using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BoatGame.Boat
{
    /// <summary>
    /// Multi-angle sailboat camera.
    /// Press C to cycle or 1/2/3/4 to switch directly:
    /// 1: Chase (orbit + zoom), 2: Cockpit (helmsman), 3: Bow (forward over waves), 4: Broadside (cinematic side).
    /// </summary>
    public class SailboatCamera : MonoBehaviour
    {
        public enum CameraMode
        {
            Chase = 0,
            Cockpit = 1,
            Bow = 2,
            Broadside = 3
        }

        public Transform target;
        public CameraMode mode = CameraMode.Chase;

        [Header("Chase Settings")]
        public Vector3 targetOffset = new Vector3(0f, 2.2f, 0f);
        public float distance = 15f;
        public float minDistance = 6f;
        public float maxDistance = 35f;
        public float pitch = 18f;
        public float orbitSensitivity = 0.25f;
        public float zoomSensitivity = 1.5f;
        public float followSmooth = 6f;

        private float _yawOffset;

        private void Awake()
        {
            var cam = GetComponent<Camera>();
            if (cam != null)
            {
                cam.nearClipPlane = 0.4f;
                cam.farClipPlane = 3000f;
            }
        }

        public string ModeLabel => mode switch
        {
            CameraMode.Chase => "Chase",
            CameraMode.Cockpit => "Cockpit",
            CameraMode.Bow => "Bow",
            CameraMode.Broadside => "Broadside",
            _ => "Chase"
        };

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null)
            {
                var input = es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>();
                if (input != null && input.isFocused) return;
            }

            if (kb.cKey.wasPressedThisFrame)
                mode = (CameraMode)(((int)mode + 1) % 4);
            if (kb.digit1Key.wasPressedThisFrame) mode = CameraMode.Chase;
            if (kb.digit2Key.wasPressedThisFrame) mode = CameraMode.Cockpit;
            if (kb.digit3Key.wasPressedThisFrame) mode = CameraMode.Bow;
            if (kb.digit4Key.wasPressedThisFrame) mode = CameraMode.Broadside;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            switch (mode)
            {
                case CameraMode.Chase:
                    UpdateChaseCamera();
                    break;
                case CameraMode.Cockpit:
                    UpdateCockpitCamera();
                    break;
                case CameraMode.Bow:
                    UpdateBowCamera();
                    break;
                case CameraMode.Broadside:
                    UpdateBroadsideCamera();
                    break;
            }
        }

        private void UpdateChaseCamera()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                bool dragOrbit = (!overUI && mouse.leftButton.isPressed)
                    || mouse.rightButton.isPressed
                    || mouse.middleButton.isPressed;

                if (dragOrbit)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yawOffset += delta.x * orbitSensitivity;
                    pitch = Mathf.Clamp(pitch - delta.y * orbitSensitivity, 4f, 65f);
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * zoomSensitivity, minDistance, maxDistance);
                }
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.isPressed) _yawOffset -= 75f * Time.deltaTime;
                if (kb.eKey.isPressed) _yawOffset += 75f * Time.deltaTime;
            }

            float targetYaw = target.eulerAngles.y + _yawOffset;
            Quaternion camRot = Quaternion.Euler(pitch, targetYaw, 0f);
            Vector3 desiredPos = target.position + targetOffset - (camRot * Vector3.forward) * distance;
            desiredPos.y = Mathf.Max(desiredPos.y, 1.0f);

            transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * followSmooth);
            transform.LookAt(target.position + targetOffset);
        }

        private void UpdateCockpitCamera()
        {
            Vector3 desiredPos = target.TransformPoint(new Vector3(0f, 1.75f, -2.1f));
            Vector3 lookTarget = target.TransformPoint(new Vector3(0f, 2.2f, 12f));
            transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * 12f);
            transform.LookAt(lookTarget, Vector3.up);
        }

        private void UpdateBowCamera()
        {
            Vector3 desiredPos = target.TransformPoint(new Vector3(0f, 1.6f, 3.4f));
            Vector3 lookTarget = target.TransformPoint(new Vector3(0f, 1.1f, 18f));
            transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * 12f);
            transform.LookAt(lookTarget, Vector3.up);
        }

        private void UpdateBroadsideCamera()
        {
            float targetYaw = target.eulerAngles.y + 90f;
            Quaternion camRot = Quaternion.Euler(12f, targetYaw, 0f);
            Vector3 desiredPos = target.position + new Vector3(0f, 2.5f, 0f) - (camRot * Vector3.forward) * 16f;
            desiredPos.y = Mathf.Max(desiredPos.y, 1.2f);
            transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * followSmooth);
            transform.LookAt(target.position + new Vector3(0f, 2.5f, 0f));
        }
    }
}
