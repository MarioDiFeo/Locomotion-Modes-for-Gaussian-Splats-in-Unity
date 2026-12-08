using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.AI;

namespace StarterAssets
{
    public enum MovementMode
    {
        Free = 0,
        Rail = 1,
        Raycast = 2,
        Showcase = 3

    }
    
    public class PerspectiveManagerNavMesh : MonoBehaviour
    {
        [Header("Contenitori (Player 1st / Player 3rd)")]
        public GameObject player1stRoot;
        public GameObject player3rdRoot;

        [Header("Controller")]
        public FirstPersonControllerSlider fpsController;
        public ThirdPersonControllerNavMesh tpsController;

        [Header("Impostazioni iniziali")]
        public bool startInThirdPerson = false;
        public MovementMode initialMovementMode = MovementMode.Free;

        public MovementMode CurrentMovementMode { get; private set; }
        public ShowPointer pointers;
        [Header("Enabled switchable movement modes")]
        [Tooltip("Se true, sarà possibile usare la modalità 'movimento libero' (WASD)")]
        public bool freeMove = true;
        [Tooltip("Se true, sarà possibile usare la modalità 'movimento su rotaie' (muoversi verso le stazioni pre impostate)")]
        public bool rails= true ;
        [Tooltip("Se true, sarà possibile usare la modalità 'movimento con click' (ci si sposterà verso il punto del pavimento dove si clicka)")]
        public bool click= true ;
        [Tooltip("Se true, sarà possibile attivare la panoramica automatica lungo la Spline")]
        public bool showcase = true;
        [Tooltip("Abilita lo switch di prospettiva")]
        public bool prespective = true;
        [Tooltip ("Riferimento al Canvas che contiene gli elementi di UI")]
        public UIScript ui;

        private MovementInputs _input;
        private GroundRaycasterNavMesh _groundRaycaster;
        private bool _isThirdPerson;

      

        

        [Tooltip("Riferimento allo script SplineShowcaseController su ShowCase Camera")]
        public SplineShowcaseController showcaseController;

        private void Awake()
        {
            _input = GetComponent<MovementInputs>();
        }

        private void Start()
        {
            SetUpUI();
            SetUpRails();
            CalibrateFirstPersonCameraToArmature();
            _groundRaycaster = FindFirstObjectByType<GroundRaycasterNavMesh>(FindObjectsInactive.Include);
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
            if (showcaseController != null)
            {
                if (initialMovementMode == MovementMode.Showcase)
                    showcaseController.StartShowcase();
                else
                    showcaseController.StopShowcase();
            }
        }

        private void Update()
        {
            HandleGlobalInputs();
        }

        private void HandleGlobalInputs()
        {
            if (_input == null) return;

            if (_input.mode1 && freeMove)
            {
                SetMovementMode(MovementMode.Free);
                pointers.ShowPoints(false);
                ui.SwapMod1();
            }
            else if (_input.mode2 && rails)
            {
                SetMovementMode(MovementMode.Rail);
                pointers.ShowPoints(true); 
                ui.SwapMod2();
            }
            else if (_input.mode3 && click)
            {
                SetMovementMode(MovementMode.Raycast);
                pointers.ShowPoints(false);
                ui.SwapMod3();
            }
            
            else if (_input.mode4 && prespective && CurrentMovementMode != MovementMode.Showcase)
            {
                ui.SwapPresp();
                ResetSwitchFlags();
                TogglePerspective();
                return;
            }
            else if (_input.mode5 && showcase)
            {
                SetMovementMode(MovementMode.Showcase);
                if (pointers != null) pointers.ShowPoints(false);
                if (ui != null) ui.ResetAll();
                ui.SwapMod5();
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
            _input.mode5 = false;
        }
        public void SetMovementMode(MovementMode newMode)
        {
            CurrentMovementMode = newMode;

            if (newMode == MovementMode.Showcase && _groundRaycaster != null)
            {
                _groundRaycaster.StopCurrentMovement();
                _groundRaycaster.enabled = false;
            }

            if (_isThirdPerson)
                tpsController.SetMovementMode(newMode);
            else
                fpsController.SetMovementMode(newMode);

            if (showcaseController != null)
            {
                if (newMode == MovementMode.Showcase)
                    showcaseController.StartShowcase();
                else
                    showcaseController.StopShowcase();
            }
        }
        private float GetStandingPivotOffset(CharacterController cc, Transform target)
        {
            if (cc == null || target == null) return 0f;
            return -(cc.center.y - cc.height * 0.5f) * target.lossyScale.y + cc.skinWidth;
        }

        private void CalibrateFirstPersonCameraToArmature()
        {
            if (fpsController == null || tpsController == null) return;
            if (fpsController.CinemachineCameraTarget == null || tpsController.CinemachineCameraTarget == null) return;

            CharacterController tpsCC = tpsController.GetComponent<CharacterController>();
            float tpsStandingOffset = GetStandingPivotOffset(tpsCC, tpsController.transform);
            float tpsCamHeightAbovePivot = tpsController.CinemachineCameraTarget.transform.position.y - tpsController.transform.position.y;
            float targetEyeHeightFromGround = tpsStandingOffset + tpsCamHeightAbovePivot;

            fpsController.SetDefaultEyeHeightFromGround(targetEyeHeightFromGround);
        }

        private float ResolveThirdPersonY(Vector3 fpsPos, Vector3 fpsCamWorldPos, float tpsStandingOffset)
        {
            LayerMask groundMask = tpsController.GroundLayers.value != 0
                ? tpsController.GroundLayers
                : fpsController.GroundLayers;

            float rayStartY = Mathf.Max(fpsPos.y, fpsCamWorldPos.y) + 0.8f;
            float rayDistance = 12f + Mathf.Abs(fpsController.CurrentHeightOffset);
            Vector3 origin = new Vector3(fpsCamWorldPos.x, rayStartY, fpsCamWorldPos.z);

            if (groundMask.value != 0 &&
                Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayDistance, groundMask, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y + tpsStandingOffset;
            }

            return fpsPos.y - fpsController.GetCurrentPivotOffsetFromGround() + tpsStandingOffset;
        }

        public void TogglePerspective()
        {
            if (!_isThirdPerson)
            {
                // 1ª -> 3ª persona
                Vector3 fpsPos = fpsController.transform.position;
                Vector3 fpsCamWorldPos = fpsController.CinemachineCameraTarget != null
                    ? fpsController.CinemachineCameraTarget.transform.position
                    : fpsPos;
                float currentYaw = fpsController.transform.eulerAngles.y;
                MovementMode currentMode = fpsController.CurrentMovementMode;
                Node currentNode = fpsController.CurrentNode;

                player1stRoot.SetActive(false);
                player3rdRoot.SetActive(true);

                CharacterController tpsCC = tpsController.GetComponent<CharacterController>();
                float tpsStandingOffset = GetStandingPivotOffset(tpsCC, tpsController.transform);

                // Applica prima lo yaw per calcolare l'eventuale offset XZ del target di PlayerArmature
                TeleportCharacter(tpsController.transform, tpsController.transform.position, currentYaw);
                Vector3 tpsCamOffset = tpsController.CinemachineCameraTarget != null
                    ? tpsController.CinemachineCameraTarget.transform.position - tpsController.transform.position
                    : Vector3.zero;

                Vector3 targetPos = new Vector3(
                    fpsCamWorldPos.x - tpsCamOffset.x,
                    ResolveThirdPersonY(fpsPos, fpsCamWorldPos, tpsStandingOffset),
                    fpsCamWorldPos.z - tpsCamOffset.z
                );

                TeleportCharacter(tpsController.transform, targetPos, currentYaw);

                if (_groundRaycaster != null)
                    _groundRaycaster.SetTargetPlayer(tpsController.gameObject);

                tpsController.SyncAfterPerspectiveSwitch(currentYaw, currentMode, currentNode, alignToInitialNode: false);
                _isThirdPerson = true;
            }
            else
            {
                // 3ª -> 1ª persona
                Vector3 tpsCamWorldPos = tpsController.CinemachineCameraTarget != null
                    ? tpsController.CinemachineCameraTarget.transform.position
                    : tpsController.transform.position;
                float currentYaw = tpsController.CinemachineCameraTarget != null
                    ? tpsController.CinemachineCameraTarget.transform.eulerAngles.y
                    : tpsController.transform.eulerAngles.y;
                MovementMode currentMode = tpsController.CurrentMovementMode;
                Node currentNode = tpsController.CurrentNode;

                player3rdRoot.SetActive(false);
                player1stRoot.SetActive(true);

                // Reset dell'eventuale modifica di altezza dovuta a rotaie o annotazioni
                fpsController.ResetHeightOffset();

                if (fpsController.CinemachineCameraTarget != null)
                    fpsController.CinemachineCameraTarget.transform.localRotation = Quaternion.identity;

                TeleportCharacter(fpsController.transform, fpsController.transform.position, currentYaw);
                Vector3 fpsCamOffset = fpsController.CinemachineCameraTarget != null
                    ? fpsController.CinemachineCameraTarget.transform.position - fpsController.transform.position
                    : Vector3.zero;

                // Fa coincidere il CinemachineCameraTarget della capsula esattamente con quello di PlayerArmature
                Vector3 targetFpsPos = tpsCamWorldPos - fpsCamOffset;
                TeleportCharacter(fpsController.transform, targetFpsPos, currentYaw);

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
            NavMeshAgent agent = target.GetComponent<NavMeshAgent>();
            bool wasCCEnabled = cc != null && cc.enabled;

            if (agent != null && agent.enabled) agent.enabled = false;
            if (cc != null) cc.enabled = false;

            target.position = position;
            target.rotation = Quaternion.Euler(0f, yaw, 0f);
            Physics.SyncTransforms();

            if (cc != null) cc.enabled = wasCCEnabled;
            // NavMeshAgent viene riattivato e allineato da SyncAfterPerspectiveSwitch -> SetMovementMode
        }

        public void MoveActivePlayerToAnnotation(Transform target, float duration)
        {
            bool reycast = true;
            if (target == null) return;

            // Interrompe eventuali movimenti da GroundRaycaster prima di passare a Free
            if (_groundRaycaster != null)
            {   
                _groundRaycaster.StopCurrentMovement();
                _groundRaycaster.enabled = false;
                reycast = false;
            }

            

            if (_isThirdPerson)
            {
                if (tpsController != null)
                    tpsController.MoveToAnnotation(target);
                SetMovementMode(CurrentMovementMode);
            }
            else
            {
                if (fpsController != null)
                    fpsController.MoveToAnnotation(target, duration);
                SetMovementMode(CurrentMovementMode);
            }
            if (!reycast) 
            {
                _groundRaycaster.enabled = true;
            }
        }
        private void SetUpUI() 
        {
            ui.SetPresp(!startInThirdPerson);
            if (initialMovementMode == MovementMode.Free)
                ui.SetUp(0);
            else if (initialMovementMode == MovementMode.Rail)
                ui.SetUp(1);
            else if (initialMovementMode == MovementMode.Raycast)
                ui.SetUp(2);
            else if (initialMovementMode == MovementMode.Showcase)
                ui.SetUp(3);

            ui.SetDisableds(freeMove, rails, click, prespective, showcase);
        }
        private void SetUpRails()
        {
            if (initialMovementMode == MovementMode.Rail)
            {
                pointers.ShowPoints(true);
            }
            /*
            if (initialMovementMode == MovementMode.Free)
            {
                pointers.ShowPoints(false);
            }
            else if (initialMovementMode == MovementMode.Rail)
            {
                pointers.ShowPoints(true);
            }
            else if (initialMovementMode == MovementMode.Raycast)
            {
                pointers.ShowPoints(false);
            }
            else
                pointers.ShowPoints(false);
        */
        }
    }
}