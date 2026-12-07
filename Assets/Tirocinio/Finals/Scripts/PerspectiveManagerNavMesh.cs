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

        private float offset1;
        private float offset3;

        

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
            offset1 = fpsController.transform.position.y;
            offset3 = tpsController.transform.position.y;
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

                currentPos.y += offset3 - offset1;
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
                currentPos.y += offset1 - offset3;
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