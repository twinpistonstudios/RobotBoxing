using IronKnuckle.Robot;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace IronKnuckle.World
{
    [RequireComponent(typeof(RobotBuilder))]
    [RequireComponent(typeof(RobotVisualController))]
    public class WastelandPlayerController : MonoBehaviour
    {
        public IronKnuckle.UI.VirtualJoystick joystick;
        public Transform followCamera;
        public bool inputEnabled = true;

        public const float WorldExtent = 48f;
        public const float WalkSpeed = 5.4f;
        public const float NitroSpeed = 9.2f;

        private RobotVisualController visuals;
        private Vector3 currentVel;
        private float camYaw = 15f;
        private float camPitch = 20f;
        private float dashTimer;
        private float dashCooldown;
        private Vector2 prevLookPos;
        private bool draggingLook;

        public Vector3 CameraOffset { get; } = new Vector3(0f, 3.2f, -6.4f);

        private void Awake()
        {
            visuals = GetComponent<RobotVisualController>();
        }

        public void InitializeRig(IronKnuckle.Data.GameDatabase db, IronKnuckle.Data.PlayerSaveData save)
        {
            var builder = GetComponent<RobotBuilder>();
            if (builder != null && db != null && save != null)
            {
                builder.ApplyLoadout(db,
                    save.equippedHeadId, save.equippedTorsoId,
                    save.equippedLeftArmId, save.equippedRightArmId,
                    save.equippedLegsId, save.equippedCoreId,
                    save.equippedColorId, save.equippedFinishIndex, save.equippedSkeletonId);
            }
            if (visuals == null) visuals = GetComponent<RobotVisualController>();
            visuals?.Initialize(true);
            if (followCamera == null && Camera.main != null) followCamera = Camera.main.transform;
        }

        public void TeleportTo(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, -WorldExtent, WorldExtent);
            pos.z = Mathf.Clamp(pos.z, -WorldExtent, WorldExtent);
            pos.y = 0f;
            transform.position = pos;
            currentVel = Vector3.zero;
        }

        public void TriggerNitroBoost()
        {
            if (!inputEnabled || dashCooldown > 0f) return;
            dashTimer = 0.55f;
            dashCooldown = 1.4f;
        }

        private void Update()
        {
            if (dashCooldown > 0f) dashCooldown = Mathf.Max(0f, dashCooldown - Time.deltaTime);
            if (dashTimer > 0f) dashTimer = Mathf.Max(0f, dashTimer - Time.deltaTime);

            HandleCameraOrbit();
            HandleMovement();
            UpdateFollowCamera();
        }

        private void HandleCameraOrbit()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.isPressed) camYaw -= 75f * Time.deltaTime;
                if (kb.eKey.isPressed) camYaw += 75f * Time.deltaTime;
                if (kb.leftShiftKey.wasPressedThisFrame) TriggerNitroBoost();
            }

            if (joystick != null && joystick.IsDragging)
            {
                draggingLook = false;
                return;
            }

            var ptr = Pointer.current;
            if (ptr == null || !inputEnabled) return;

            if (ptr.press.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                Vector2 p = ptr.position.ReadValue();
                if (p.x >= Screen.width * 0.35f)
                {
                    draggingLook = true;
                    prevLookPos = p;
                }
            }
            else if (ptr.press.wasReleasedThisFrame)
            {
                draggingLook = false;
            }
            else if (draggingLook && ptr.press.isPressed)
            {
                Vector2 cur = ptr.position.ReadValue();
                Vector2 d = cur - prevLookPos;
                prevLookPos = cur;
                camYaw += d.x * 0.28f;
                camPitch = Mathf.Clamp(camPitch - d.y * 0.16f, 8f, 38f);
            }
        }

        private void HandleMovement()
        {
            Vector2 move = Vector2.zero;
            if (inputEnabled)
            {
                if (joystick != null) move = joystick.Direction;
                var kb = Keyboard.current;
                if (kb != null)
                {
                    Vector2 k = Vector2.zero;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1f;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1f;
                    if (k.sqrMagnitude > 0.01f) move += k.normalized;
                }
            }
            move = Vector2.ClampMagnitude(move, 1f);

            Vector3 fwd = Quaternion.Euler(0f, camYaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, camYaw, 0f) * Vector3.right;
            float speed = dashTimer > 0f ? NitroSpeed : WalkSpeed;
            Vector3 desired = (fwd * move.y + right * move.x) * speed;

            float rate = desired.sqrMagnitude > currentVel.sqrMagnitude ? 18f : 22f;
            currentVel = Vector3.MoveTowards(currentVel, desired, rate * Time.deltaTime);

            Vector3 pos = transform.position + currentVel * Time.deltaTime;
            pos.x = Mathf.Clamp(pos.x, -WorldExtent, WorldExtent);
            pos.z = Mathf.Clamp(pos.z, -WorldExtent, WorldExtent);
            pos.y = 0f;
            transform.position = pos;

            if (currentVel.sqrMagnitude > 0.08f)
            {
                Quaternion look = Quaternion.LookRotation(currentVel.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, Mathf.Clamp01(Time.deltaTime * 10f));
            }

            if (visuals != null)
            {
                float norm = Mathf.Clamp01(currentVel.magnitude / WalkSpeed);
                visuals.SetMoveSpeed(norm);
                visuals.SetMoveVelocity(new Vector2(0f, norm));
            }
        }

        private void UpdateFollowCamera()
        {
            if (followCamera == null) return;
            Quaternion rot = Quaternion.Euler(camPitch, camYaw, 0f);
            Vector3 desired = transform.position + Vector3.up * 1.35f + rot * new Vector3(0f, 0f, -6.5f);
            desired.y = Mathf.Max(0.8f, desired.y);
            followCamera.position = Vector3.Lerp(followCamera.position, desired, Time.deltaTime * 9f);
            followCamera.LookAt(transform.position + Vector3.up * 1.45f);
        }
    }
}
