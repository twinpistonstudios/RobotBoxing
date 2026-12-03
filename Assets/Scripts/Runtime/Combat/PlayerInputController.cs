using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace IronKnuckle.Combat
{
    public class PlayerInputController : MonoBehaviour
    {
        public FighterController playerFighter;
        public IronKnuckle.UI.VirtualJoystick movementJoystick;
        public bool inputEnabled = true;

        private Vector2 pointerDownPos;
        private bool trackingGesture;
        private bool guardHeldFromSwipe;
        private float lastJabTapTime = -10f;
        private bool jabToggle;
        private float lastHookTapTime = -10f;
        private bool hookToggle;

        // Hold-to-Charge Heavy Attack state
        private bool isChargingPunch;
        private PunchType chargingType;
        private float chargeStartTime;

        private const float MinSwipeDistance = 55f;
        private const float AlternatingComboWindow = 0.95f;
        private const float ChargeMinHoldTime = 0.16f;
        private const float ChargeMaxHoldTime = 0.70f;

        public event System.Action<string> OnPlayerActionPerformed;

        private void Update()
        {
            if (playerFighter == null) return;
            if (playerFighter.CameraBasisTransform == null && Camera.main != null)
                playerFighter.CameraBasisTransform = Camera.main.transform;

            if (!inputEnabled)
            {
                playerFighter.MoveInput = Vector2.zero;
                isChargingPunch = false;
                return;
            }

            HandleMovementInput();
            HandleKeyboardInput();
            HandlePointerGestures();
        }

        private void HandleMovementInput()
        {
            Vector2 move = movementJoystick != null ? movementJoystick.Direction : Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 kbMove = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbMove.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbMove.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbMove.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbMove.x -= 1f;
                if (kbMove.sqrMagnitude > 0.01f) move += kbMove.normalized;
            }

            playerFighter.MoveInput = Vector2.ClampMagnitude(move, 1f);
        }

        private void HandleKeyboardInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.jKey.wasPressedThisFrame) TriggerJab();
            else if (kb.kKey.wasPressedThisFrame) TriggerCross();
            else if (kb.uKey.wasPressedThisFrame) TriggerLeftHook();
            else if (kb.oKey.wasPressedThisFrame) TriggerRightHook();
            else if (kb.iKey.wasPressedThisFrame) BeginCharge(PunchType.Uppercut);
            else if (kb.iKey.wasReleasedThisFrame && isChargingPunch && chargingType == PunchType.Uppercut) ReleaseCharge();
            else if (kb.qKey.wasPressedThisFrame) TriggerSlipLeft();
            else if (kb.eKey.wasPressedThisFrame) TriggerSlipRight();
            else if (kb.rKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame) TriggerPartSignature();
            else if (kb.digit1Key.wasPressedThisFrame) TriggerSpecial1();
            else if (kb.digit2Key.wasPressedThisFrame) TriggerSpecial2();
            else if (kb.leftShiftKey.wasPressedThisFrame) TriggerDash();
            else if (kb.tabKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) ToggleLockOn();

            if (kb.spaceKey.wasPressedThisFrame)
                SetGuardHeld(true);
            else if (kb.spaceKey.wasReleasedThisFrame)
                SetGuardHeld(false);
        }

        private void HandlePointerGestures()
        {
            if (movementJoystick != null && movementJoystick.IsDragging)
            {
                trackingGesture = false;
                return;
            }

            var pointer = Pointer.current;
            if (pointer == null) return;

            if (pointer.press.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    trackingGesture = false;
                    return;
                }
                pointerDownPos = pointer.position.ReadValue();
                trackingGesture = true;
            }
            else if (trackingGesture && pointer.press.wasReleasedThisFrame)
            {
                trackingGesture = false;
                if (guardHeldFromSwipe)
                {
                    guardHeldFromSwipe = false;
                    SetGuardHeld(false);
                    return;
                }

                Vector2 endPos = pointer.position.ReadValue();
                Vector2 delta = endPos - pointerDownPos;

                if (delta.magnitude < MinSwipeDistance)
                {
                    if (endPos.x < Screen.width * 0.5f) TriggerJab();
                    else TriggerCross();
                }
                else
                {
                    if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                    {
                        if (delta.x > 0) TriggerLeftHook();
                        else TriggerRightHook();
                    }
                    else
                    {
                        if (delta.y > 0) TriggerUppercut();
                        else
                        {
                            playerFighter.SetGuardHeld(true);
                            Invoke(nameof(ReleaseSwipeGuard), 0.35f);
                            OnPlayerActionPerformed?.Invoke("GUARD");
                        }
                    }
                }
            }
            else if (trackingGesture && pointer.press.isPressed)
            {
                Vector2 curPos = pointer.position.ReadValue();
                Vector2 delta = curPos - pointerDownPos;
                if (!guardHeldFromSwipe && delta.y < -MinSwipeDistance * 1.15f && Mathf.Abs(delta.y) > Mathf.Abs(delta.x))
                {
                    guardHeldFromSwipe = true;
                    SetGuardHeld(true);
                }
            }
        }

        private void ReleaseSwipeGuard()
        {
            if (playerFighter != null) playerFighter.SetGuardHeld(false);
        }

        public void BeginCharge(PunchType type)
        {
            if (!inputEnabled || playerFighter == null) return;
            if (type == PunchType.LeftHook)
            {
                bool alternate = (Time.unscaledTime - lastHookTapTime <= AlternatingComboWindow);
                hookToggle = alternate ? !hookToggle : false;
                lastHookTapTime = Time.unscaledTime;
                type = hookToggle ? PunchType.RightHook : PunchType.LeftHook;
            }
            isChargingPunch = true;
            chargingType = type;
            chargeStartTime = Time.unscaledTime;
        }

        public void ReleaseCharge()
        {
            if (!isChargingPunch || !inputEnabled || playerFighter == null)
            {
                isChargingPunch = false;
                return;
            }
            isChargingPunch = false;
            float held = Mathf.Max(0f, Time.unscaledTime - chargeStartTime);
            float chargeMult = 1f;
            if (held >= ChargeMinHoldTime)
            {
                float ratio = Mathf.Clamp01((held - ChargeMinHoldTime) / (ChargeMaxHoldTime - ChargeMinHoldTime));
                chargeMult = 1f + Mathf.Lerp(0.18f, 0.50f, ratio);
            }
            if (playerFighter.RequestPunch(chargingType, chargeMult))
            {
                OnPlayerActionPerformed?.Invoke(chargingType == PunchType.Uppercut ? "UPPER" : "HOOK");
            }
        }

        public void TriggerDash()
        {
            if (inputEnabled && playerFighter != null && playerFighter.TryDash(playerFighter.MoveInput))
            {
                OnPlayerActionPerformed?.Invoke("DASH");
            }
        }

        public bool ToggleLockOn()
        {
            if (playerFighter == null) return false;
            playerFighter.IsLockedOn = !playerFighter.IsLockedOn;
            return playerFighter.IsLockedOn;
        }

        public void TriggerJab()
        {
            if (!inputEnabled || playerFighter == null) return;
            bool alternate = (Time.unscaledTime - lastJabTapTime <= AlternatingComboWindow);
            jabToggle = alternate ? !jabToggle : false;
            lastJabTapTime = Time.unscaledTime;
            PunchType punch = jabToggle ? PunchType.RightCross : PunchType.LeftJab;
            if (playerFighter.RequestPunch(punch))
                OnPlayerActionPerformed?.Invoke(punch == PunchType.LeftJab ? "JAB" : "CROSS");
        }

        public void TriggerCross()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestPunch(PunchType.RightCross))
                OnPlayerActionPerformed?.Invoke("CROSS");
        }

        public void TriggerHookCombo()
        {
            if (!inputEnabled || playerFighter == null) return;
            bool alternate = (Time.unscaledTime - lastHookTapTime <= AlternatingComboWindow);
            hookToggle = alternate ? !hookToggle : false;
            lastHookTapTime = Time.unscaledTime;
            PunchType punch = hookToggle ? PunchType.RightHook : PunchType.LeftHook;
            if (playerFighter.RequestPunch(punch))
                OnPlayerActionPerformed?.Invoke("HOOK");
        }

        public void TriggerLeftHook()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestPunch(PunchType.LeftHook))
                OnPlayerActionPerformed?.Invoke("HOOK");
        }

        public void TriggerRightHook()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestPunch(PunchType.RightHook))
                OnPlayerActionPerformed?.Invoke("HOOK");
        }

        public void TriggerUppercut()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestPunch(PunchType.Uppercut))
                OnPlayerActionPerformed?.Invoke("UPPER");
        }

        public void TriggerSlipLeft()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestSlip(true))
                OnPlayerActionPerformed?.Invoke("SLIP");
        }

        public void TriggerSlipRight()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestSlip(false))
                OnPlayerActionPerformed?.Invoke("SLIP");
        }

        public void SetGuardHeld(bool held)
        {
            if (!inputEnabled || playerFighter == null) return;
            playerFighter.SetGuardHeld(held);
            if (held) OnPlayerActionPerformed?.Invoke("GUARD");
        }

        public void TriggerSpecial1()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestPunch(PunchType.Special1))
                OnPlayerActionPerformed?.Invoke("SPECIAL");
        }

        public void TriggerSpecial2()
        {
            if (inputEnabled && playerFighter != null && playerFighter.RequestPunch(PunchType.Special2))
                OnPlayerActionPerformed?.Invoke("SPECIAL");
        }

        public void TriggerPartSignature()
        {
            if (inputEnabled && playerFighter != null && playerFighter.TryUsePartSignature())
                OnPlayerActionPerformed?.Invoke("SIGNATURE");
        }
    }
}
