using UnityEngine;
using UnityEngine.InputSystem;

namespace StarterAssets
{/*
    public enum MovementMode
    {
        Free = 0,
        Rail = 1,
        Raycast = 2
    }
    */
    public class PlayerPerspectiveManagerAStar : MonoBehaviour
    {
        [Header("Contenitori (Player 1st / Player 3rd)")]
        public GameObject player1stRoot;
        public GameObject player3rdRoot;

        [Header("Controller")]
        public FirstPersonControllerSlider fpsController;
        public ThirdPersonControllerSliderCollisions tpsController;

        [Header("Impostazioni iniziali")]
        public bool startInThirdPerson = false;
        public MovementMode initialMovementMode = MovementMode.Free;

        public MovementMode CurrentMovementMode { get; private set; }

        private MovementInputs _input;
        private GroundRaycasterPlayer _groundRaycaster;
        private bool _isThirdPerson;

        private float offset1;
        private float offset3;
        private void Awake()
        {
            _input = GetComponent<MovementInputs>();
        }

        private void Start()
        {
            offset1 = fpsController.transform.position.y;
            offset3 = tpsController.transform.position.y;
            _groundRaycaster = FindFirstObjectByType<GroundRaycasterPlayer>(FindObjectsInactive.Include);
            _isThirdPerson = startInThirdPerson;
            CurrentMovementMode = initialMovementMode;

            if (_isThirdPerson)
            {
                player1stRoot.SetActive(false);
                player3rdRoot.SetActive(true);

                if (_groundRaycaster != null)
                    _groundRaycaster.SetTargetPlayer(tpsController.gameObject);

                tpsController.SyncAfterPerspectiveSwitch(
                    tpsController.transform.eulerAngles.y,
                    initialMovementMode,
                    tpsController.CurrentNode,
                    alignToInitialNode: initialMovementMode == MovementMode.Rail
                );
            }
            else
            {
                player3rdRoot.SetActive(false);
                player1stRoot.SetActive(true);

                if (_groundRaycaster != null)
                    _groundRaycaster.SetTargetPlayer(fpsController.gameObject);

                fpsController.SyncAfterPerspectiveSwitch(
                    fpsController.transform.eulerAngles.y,
                    initialMovementMode,
                    fpsController.CurrentNode,
                    alignToInitialNode: initialMovementMode == MovementMode.Rail
                );
            }
        }

        private void Update()
        {
            HandleGlobalInputs();
        }

        private void HandleGlobalInputs()
        {
            if (_input == null) return;

            if (_input.mode1)
            {
                SetMovementMode(MovementMode.Free);
            }
            else if (_input.mode2)
            {
                SetMovementMode(MovementMode.Rail);
            }
            else if (_input.mode3)
            {
                SetMovementMode(MovementMode.Raycast);
            }
            else if (_input.switchMode)
            {
                int nextMode = ((int)CurrentMovementMode + 1) % 3;
                SetMovementMode((MovementMode)nextMode);
            }
            else if (_input.mode4)
            {
                ResetSwitchFlags();
                TogglePerspective();
                return;
            }

            ResetSwitchFlags();
        }

        private void ResetSwitchFlags()
        {
            if (_input == null) return;
            _input.switchMode = false;
            _input.mode1 = false;
            _input.mode2 = false;
            _input.mode3 = false;
            _input.mode4 = false;
        }

        public void SetMovementMode(MovementMode newMode)
        {
            CurrentMovementMode = newMode;

            if (_isThirdPerson)
                tpsController.SetMovementMode(newMode);
            else
                fpsController.SetMovementMode(newMode);
        }

        public void TogglePerspective()
        {
            if (!_isThirdPerson)
            {
                // 1ª -> 3ª persona
                Vector3 currentPos = fpsController.transform.position;
                float currentYaw = fpsController.transform.eulerAngles.y;
                MovementMode currentMode = fpsController.CurrentMovementMode;
                Node currentNode = fpsController.CurrentNode;

                player1stRoot.SetActive(false);
                player3rdRoot.SetActive(true);

                currentPos.y = offset3;
                TeleportCharacter(tpsController.transform, currentPos, currentYaw);

                if (_groundRaycaster != null)
                    _groundRaycaster.SetTargetPlayer(tpsController.gameObject);

                tpsController.SyncAfterPerspectiveSwitch(currentYaw, currentMode, currentNode, alignToInitialNode: false);
                _isThirdPerson = true;
            }
            else
            {
                // 3ª -> 1ª persona
                Vector3 currentPos = tpsController.transform.position;
                float currentYaw = tpsController.transform.eulerAngles.y;
                MovementMode currentMode = tpsController.CurrentMovementMode;
                Node currentNode = tpsController.CurrentNode;

                player3rdRoot.SetActive(false);
                player1stRoot.SetActive(true);
                currentPos.y = offset1;
                TeleportCharacter(fpsController.transform, currentPos, currentYaw);

                if (_groundRaycaster != null)
                    _groundRaycaster.SetTargetPlayer(fpsController.gameObject);

                fpsController.SyncAfterPerspectiveSwitch(currentYaw, currentMode, currentNode, alignToInitialNode: false);
                _isThirdPerson = false;
            }

            CurrentMovementMode = _isThirdPerson ? tpsController.CurrentMovementMode : fpsController.CurrentMovementMode;
        }

        private void TeleportCharacter(Transform target, Vector3 position, float yaw)
        {
            CharacterController cc = target.GetComponent<CharacterController>();
            bool wasEnabled = cc != null && cc.enabled;

            if (cc != null) cc.enabled = false;
            target.position = position;
            target.rotation = Quaternion.Euler(0f, yaw, 0f);
            Physics.SyncTransforms();
            if (cc != null) cc.enabled = wasEnabled;
        }
    }
}