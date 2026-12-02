using IronKnuckle.Data;
using IronKnuckle.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Reads movement and attack input from the on-screen joystick/buttons, keyboard and gamepad.
    ///
    /// Keyboard:  WASD / arrows = move   J = jab   K = cross   U = left hook   O = right hook   I = uppercut
    ///            Space / L / Left Shift (hold) = guard   Q / E = slip left / right   1 / 2 = specials   Esc = pause
    /// Gamepad:   Left stick = move   X/Square = jab   Y/Triangle = cross   B/Circle = hook   A/Cross = uppercut
    ///            LT (hold) = guard   LB / RB = slip   RT = special 1   D-pad up = special 2
    /// </summary>
    public class PlayerInputController : MonoBehaviour
    {
        public FighterController playerFighter;
        public VirtualJoystick moveJoystick;
        public Camera viewCamera;

        public bool inputEnabled = true;

        public event System.Action<string> OnPlayerActionPerformed;

        private bool keyboardGuard;
        private bool gamepadGuard;
        private bool buttonGuard;
        private bool guardApplied;
        private bool lastHookWasLeft;
        private bool wasEnabled;
        private bool movedReported;

        private void Update()
        {
            if (playerFighter == null) return;

            // Paused: Update still runs, but keys must not throw punches or spend stamina.
            if (Time.timeScale <= 0f) return;

            if (!inputEnabled)
            {
                if (wasEnabled)
                {
                    // Make sure nothing stays "held" while control is taken away (knockdowns, round end...).
                    keyboardGuard = gamepadGuard = buttonGuard = false;
                    ApplyGuard();
                    playerFighter.SetMoveDirection(Vector3.zero);
                }
                wasEnabled = false;
                return;
            }
            wasEnabled = true;

            HandleMovement();
            HandleKeyboardActions();
            HandleGamepadActions();
            ApplyGuard();
        }

        private void HandleMovement()
        {
            Vector2 stick = Vector2.zero;

            if (moveJoystick != null && moveJoystick.IsHeld) stick = moveJoystick.Value;

            var kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 k = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1f;
                if (k.sqrMagnitude > 0f) stick = k.normalized;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 g = gp.leftStick.ReadValue();
                if (g.magnitude > 0.18f) stick = Vector2.ClampMagnitude(g, 1f);
            }

            // Camera-relative: up on the stick walks toward the screen's "forward" (the opponent).
            Transform camT = viewCamera != null ? viewCamera.transform : (Camera.main != null ? Camera.main.transform : null);
            Vector3 fwd, right;
            if (camT != null)
            {
                fwd = camT.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = playerFighter.transform.forward;
                fwd.Normalize();
                right = Vector3.Cross(Vector3.up, fwd);
            }
            else
            {
                fwd = playerFighter.transform.forward;
                right = playerFighter.transform.right;
            }

            Vector3 world = fwd * stick.y + right * stick.x;
            playerFighter.SetMoveDirection(world);

            if (!movedReported && stick.sqrMagnitude > 0.25f)
            {
                movedReported = true;
                OnPlayerActionPerformed?.Invoke("MOVE");
            }
            else if (stick.sqrMagnitude < 0.01f)
            {
                movedReported = false;
            }
        }

        private void HandleKeyboardActions()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.jKey.wasPressedThisFrame) TriggerJab();
            if (kb.kKey.wasPressedThisFrame) TriggerCross();
            if (kb.uKey.wasPressedThisFrame) TriggerLeftHook();
            if (kb.oKey.wasPressedThisFrame) TriggerRightHook();
            if (kb.iKey.wasPressedThisFrame) TriggerUppercut();
            if (kb.qKey.wasPressedThisFrame) TriggerSlipLeft();
            if (kb.eKey.wasPressedThisFrame) TriggerSlipRight();
            if (kb.digit1Key.wasPressedThisFrame) TriggerSpecial1();
            if (kb.digit2Key.wasPressedThisFrame) TriggerSpecial2();

            bool held = kb.spaceKey.isPressed || kb.lKey.isPressed || kb.leftShiftKey.isPressed;
            if (held && !keyboardGuard) OnPlayerActionPerformed?.Invoke("GUARD");
            keyboardGuard = held;
        }

        private void HandleGamepadActions()
        {
            var gp = Gamepad.current;
            if (gp == null) return;

            if (gp.buttonWest.wasPressedThisFrame) TriggerJab();
            if (gp.buttonNorth.wasPressedThisFrame) TriggerCross();
            if (gp.buttonEast.wasPressedThisFrame) TriggerHook();
            if (gp.buttonSouth.wasPressedThisFrame) TriggerUppercut();
            if (gp.leftShoulder.wasPressedThisFrame) TriggerSlipLeft();
            if (gp.rightShoulder.wasPressedThisFrame) TriggerSlipRight();
            if (gp.rightTrigger.wasPressedThisFrame) TriggerSpecial1();
            if (gp.dpad.up.wasPressedThisFrame) TriggerSpecial2();

            bool held = gp.leftTrigger.isPressed;
            if (held && !gamepadGuard) OnPlayerActionPerformed?.Invoke("GUARD");
            gamepadGuard = held;
        }

        private void ApplyGuard()
        {
            bool want = inputEnabled && (keyboardGuard || gamepadGuard || buttonGuard);
            if (want != guardApplied || (want && playerFighter.State == FighterState.Idle))
            {
                playerFighter.SetGuardHeld(want);
                guardApplied = want;
            }
        }

        // ---------------- On-screen button hooks ----------------

        public void TriggerJab()
        {
            if (inputEnabled && playerFighter != null && playerFighter.PressPunch(PunchType.LeftJab))
                OnPlayerActionPerformed?.Invoke("JAB");
        }

        public void TriggerCross()
        {
            if (inputEnabled && playerFighter != null && playerFighter.PressPunch(PunchType.RightCross))
                OnPlayerActionPerformed?.Invoke("CROSS");
        }

        /// <summary>Alternates left and right hooks so a single button can chain them.</summary>
        public void TriggerHook()
        {
            if (lastHookWasLeft) TriggerRightHook();
            else TriggerLeftHook();
        }

        public void TriggerLeftHook()
        {
            if (inputEnabled && playerFighter != null && playerFighter.PressPunch(PunchType.LeftHook))
            {
                lastHookWasLeft = true;
                OnPlayerActionPerformed?.Invoke("HOOK");
            }
        }

        public void TriggerRightHook()
        {
            if (inputEnabled && playerFighter != null && playerFighter.PressPunch(PunchType.RightHook))
            {
                lastHookWasLeft = false;
                OnPlayerActionPerformed?.Invoke("HOOK");
            }
        }

        public void TriggerUppercut()
        {
            if (inputEnabled && playerFighter != null && playerFighter.PressPunch(PunchType.Uppercut))
                OnPlayerActionPerformed?.Invoke("UPPER");
        }

        public void TriggerSlipLeft()
        {
            if (inputEnabled && playerFighter != null && playerFighter.TrySlip(true))
                OnPlayerActionPerformed?.Invoke("SLIP");
        }

        public void TriggerSlipRight()
        {
            if (inputEnabled && playerFighter != null && playerFighter.TrySlip(false))
                OnPlayerActionPerformed?.Invoke("SLIP");
        }

        /// <summary>Single dodge button: slips toward the side the joystick is pushed (left by default).</summary>
        public void TriggerDodge()
        {
            float x = moveJoystick != null ? moveJoystick.Value.x : 0f;
            if (x > 0.2f) TriggerSlipRight();
            else TriggerSlipLeft();
        }

        /// <summary>Called by the on-screen GUARD button (pointer down = true, up = false).</summary>
        public void SetGuardHeld(bool held)
        {
            if (held && !buttonGuard) OnPlayerActionPerformed?.Invoke("GUARD");
            buttonGuard = held;
            if (inputEnabled && playerFighter != null) ApplyGuard();
        }

        public void TriggerSpecial1()
        {
            if (inputEnabled && playerFighter != null && playerFighter.TryStartPunch(PunchType.Special1))
                OnPlayerActionPerformed?.Invoke("SPECIAL");
        }

        public void TriggerSpecial2()
        {
            if (inputEnabled && playerFighter != null && playerFighter.TryStartPunch(PunchType.Special2))
                OnPlayerActionPerformed?.Invoke("SPECIAL");
        }
    }
}
