using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    public class MovementInputs : MonoBehaviour
    {
        [Header("Character Input Values")]
        public Vector2 move;
        public Vector2 look;
        public bool jump;
        public bool sprint;

        // Flag nascosti dall'Inspector per cambio modalità e visuale
        [HideInInspector] public bool switchMode;
        [HideInInspector] public bool mode1;
        [HideInInspector] public bool mode2;
        [HideInInspector] public bool mode3;
        [HideInInspector] public bool mode4;
        [HideInInspector] public bool mode5;

        [Header("Movement Settings")]
        public bool analogMovement;
        public bool lookFromTouch;

        [Header("Mouse Cursor Settings")]
        public bool cursorLocked = true;
        public bool cursorInputForLook = true;

#if ENABLE_INPUT_SYSTEM
        public void OnMove(InputValue value)
        {
            MoveInput(value.Get<Vector2>());
        }

        public void OnLook(InputValue value)
        {
            if (cursorInputForLook)
            {
                LookInput(value.Get<Vector2>());
            }
        }

        public void OnJump(InputValue value)
        {
            JumpInput(value.isPressed);
        }

        public void OnSprint(InputValue value)
        {
            SprintInput(value.isPressed);
        }

        public void OnSwitch(InputValue value)
        {
            if (value.isPressed)
            {
                SwitchModeInput(true);
            }
        }

        public void OnMode1(InputValue value)
        {
            if (value.isPressed)
            {
                Mode1Input(true);
            }
        }

        public void OnMode2(InputValue value)
        {
            if (value.isPressed)
            {
                Mode2Input(true);
            }
        }

        public void OnMode3(InputValue value)
        {
            if (value.isPressed)
            {
                Mode3Input(true);
            }
        }

        public void OnMode4(InputValue value)
        {
            if (value.isPressed)
            {
                Mode4Input(true);
            }
        }
        public void OnMode5(InputValue value)
        {
            if (value.isPressed)
            {
                Mode5Input(true);
            }
        }
#endif

        public void MoveInput(Vector2 newMoveDirection)
        {
            move = newMoveDirection;
        }

        public void LookInput(Vector2 newLookDirection)
        {
            look = newLookDirection;
        }

        public void JumpInput(bool newJumpState)
        {
            jump = newJumpState;
        }

        public void SprintInput(bool newSprintState)
        {
            sprint = newSprintState;
        }

        public void SwitchModeInput(bool newSwitchState)
        {
            switchMode = newSwitchState;
        }

        public void Mode1Input(bool newMode1State)
        {
            mode1 = newMode1State;
        }

        public void Mode2Input(bool newMode2State)
        {
            mode2 = newMode2State;
        }

        public void Mode3Input(bool newMode3State)
        {
            mode3 = newMode3State;
        }

        public void Mode4Input(bool newMode4State)
        {
            mode4 = newMode4State;
        }
        public void Mode5Input(bool newMode5State)
        {
            mode5 = newMode5State;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            SetCursorState(cursorLocked);
        }

        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}