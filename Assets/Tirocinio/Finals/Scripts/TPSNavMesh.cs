using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class ThirdPersonControllerNavMesh : MonoBehaviour
    {
        [Header("Movement Mode Settings")]
        [HideInInspector] public MovementMode CurrentMovementMode = MovementMode.Free;
        private GroundRaycasterNavMesh _groundRaycaster;

        [Header("Rail Movement")]
        [Tooltip("Nodo iniziale da cui partire, o se null, il nodo attuale o più vicino al player")]
        public Node CurrentNode;
        [Tooltip("Velocità di spostamento da un nodo all'altro (sovrascrive NavMeshAgent.speed)")]
        public float RailMoveSpeed = 5.0f;
        [Tooltip("Se falso, mantiene la quota Y attuale del player lungo le rotaie")]
        [HideInInspector] public bool FollowNodeY = false;

        [Header("NavMesh Settings")]
        [Tooltip("Raggio massimo di ricerca del punto camminabile più vicino tramite NavMesh.SamplePosition")]
        public float NavMeshSampleRadius = 5.0f;
        [Tooltip("Distanza di tolleranza per considerare raggiunta la destinazione")]
        public float ArrivalThreshold = 0.15f;
        [Tooltip("Velocità con cui l'armatura ruota verso la direzione di marcia su NavMesh")]
        public float NavTurnSpeed = 12.0f;

        private Node _targetNode;
        private Node[] _allNodesInScene;

        // Stato navigazione NavMesh (condiviso tra Rail e Raycast)
        private NavMeshAgent _agent;
        private bool _isNavigating = false;
        private bool _navPathInitialized = false;
        private bool _reachedExactRailTarget = false;
        private int _navStartFrame = -1;
        private float _navStartTime = 0f;
        private float _totalPathLength = 0f;
        private float _distanceTraveled = 0f;
        private Vector3 _navFinalTargetPos;
        private Vector3 _lastFramePosition;
        private float _railStartYaw;
        private float _railStartPitch;

        [Header("Player")]
        public float MoveSpeed = 2.0f;
        public float SprintSpeed = 5.335f;
        [Range(0.0f, 0.3f)]
        public float RotationSmoothTime = 0.12f;
        public float SpeedChangeRate = 10.0f;

        public AudioClip LandingAudioClip;
        public AudioClip[] FootstepAudioClips;
        [Range(0, 1)] public float FootstepAudioVolume = 0.5f;

        [Space(10)]
        public float JumpHeight = 1.2f;
        public float Gravity = -15.0f;

        [Space(10)]
        public float JumpTimeout = 0.50f;
        public float FallTimeout = 0.15f;

        [Header("Player Grounded")]
        public bool Grounded = true;
        public float GroundedOffset = -0.14f;
        public float GroundedRadius = 0.28f;
        public LayerMask GroundLayers;

        [Header("Cinemachine")]
        public GameObject CinemachineCameraTarget;
        public float TopClamp = 70.0f;
        public float BottomClamp = -30.0f;
        public float CameraAngleOverride = 0.0f;
        [HideInInspector] public bool LockCameraPosition = false;
        public bool RotatePlayerWithCamera = true;

        // cinemachine
        private float _cinemachineTargetYaw;
        private float _cinemachineTargetPitch;
        private float _smoothYaw;
        private float _smoothPitch;

        // player settings
        private float _speed;
        private float _animationBlend;
        private float _targetRotation = 0.0f;
        private float _rotationVelocity;
        private float _verticalVelocity;
        private float _terminalVelocity = -53.0f;

        // timeout deltatime
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;

        // animation IDs
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDJump;
        private int _animIDFreeFall;
        private int _animIDMotionSpeed;

        private Animator _animator;
        private CharacterController _controller;
        private MovementInputs _input;
        private GameObject _mainCamera;

        private const float _threshold = 0.01f;
        private bool _hasAnimator;
        private bool _isSyncedByManager = false;
        private Node _inhabitedNode;
        private bool _isWaitingForNodeAnimation = false;
        private Coroutine _railPreparationCoroutine;
        [Header("Annotation Movement")]
        [Tooltip("Velocità di camminata su NavMesh verso le annotazioni")]
        public float AnnotationMoveSpeed = 3.5f;

        private bool _isMovingToAnnotation = false;
        private Transform _annotationTarget;
        private float _annotationStartYaw;
        private float _annotationStartPitch;
        private float _annotationTargetYaw;
        private float _annotationTargetPitch;
        private void Awake()
        {
            if (_mainCamera == null)
                _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");

            _hasAnimator = TryGetComponent(out _animator);
            _controller = GetComponent<CharacterController>();
            _agent = GetComponent<NavMeshAgent>();
            _input = GetComponentInParent<MovementInputs>();
            _allNodesInScene = FindObjectsByType<Node>(FindObjectsSortMode.None);
            _groundRaycaster = FindFirstObjectByType<GroundRaycasterNavMesh>(FindObjectsInactive.Include);

            if (_agent != null)
            {
                _agent.updateRotation = false;
                _agent.enabled = false;
            }

            AssignAnimationIDs();
        }

        private void Start()
        {
            if (!_isSyncedByManager && CinemachineCameraTarget != null)
            {
                _cinemachineTargetYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;
                _smoothYaw = _cinemachineTargetYaw;
                _smoothPitch = _cinemachineTargetPitch;
            }

            _jumpTimeoutDelta = JumpTimeout;
            _fallTimeoutDelta = FallTimeout;
        }

        private void Update()
        {
            _hasAnimator = TryGetComponent(out _animator);

            if (_isMovingToAnnotation)
            {
                UpdateNavMeshTraversal();
                return;
            }

            if (CurrentMovementMode == MovementMode.Free)
            {
                JumpAndGravity();
                GroundedCheck();
                Move();
            }
            else if (CurrentMovementMode == MovementMode.Rail)
            {
                RailMovementLogic();
            }
            else if (CurrentMovementMode == MovementMode.Raycast)
            {
                RaycastMovementLogic();
            }
            else if (CurrentMovementMode == MovementMode.Showcase)
            {
                UpdateIdleBlend();
            }
        }
        private void LateUpdate()
        {
            if (CurrentMovementMode == MovementMode.Showcase) return;
            CameraRotation();
        }
        private void OnDisable()
        {
            StopRailPreparation();
            SetInhabitedNode(null);
            CancelAnnotationMovement();
            CancelNavigation();
        }

        public void MoveToAnnotation(Transform target)
        {
            if (target == null) return;

            StopRailPreparation();
            SetInhabitedNode(null);

            if (_controller != null) _controller.enabled = false;

            _annotationTarget = target;
            _annotationStartYaw = _cinemachineTargetYaw;
            _annotationStartPitch = _cinemachineTargetPitch;
            _annotationTargetYaw = target.eulerAngles.y;
            _annotationTargetPitch = ClampAngle(NormalizeAngle(target.eulerAngles.x), BottomClamp, TopClamp);
            _isMovingToAnnotation = true;

            bool started = StartNavMeshNavigation(target.position, AnnotationMoveSpeed, railNode: null);
            if (!started)
            {
                CancelAnnotationMovement();
            }
        }

        public void CancelAnnotationMovement()
        {
            if (!_isMovingToAnnotation) return;

            _isMovingToAnnotation = false;
            _annotationTarget = null;
            CancelNavigation();

            if (CurrentMovementMode == MovementMode.Free)
            {
                DisableNavMeshAgent();
                if (_controller != null) _controller.enabled = true;
            }
        }
        
        private void SetInhabitedNode(Node node)
        {
            if (_inhabitedNode == node) return;
            Node temp = _inhabitedNode;

            _inhabitedNode = node;
            

            if (_inhabitedNode != null)
                _inhabitedNode.SetAbitato(true);

            if (temp != null)
                temp.SetAbitato(false);
        }

        private void StopRailPreparation()
        {
            if (_railPreparationCoroutine != null)
            {
                StopCoroutine(_railPreparationCoroutine);
                _railPreparationCoroutine = null;
            }
            _isWaitingForNodeAnimation = false;
        }

        private bool IsOnNodeXZ(Node node, float threshold = 0.6f)
        {
            if (node == null) return false;
            Vector2 playerXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 nodeXZ = new Vector2(node.transform.position.x, node.transform.position.z);
            return Vector2.Distance(playerXZ, nodeXZ) <= threshold;
        }


        public void SyncAfterPerspectiveSwitch(float yaw, MovementMode mode, Node node, bool alignToInitialNode)
        {
            _isSyncedByManager = true;
            _cinemachineTargetYaw = yaw;
            _cinemachineTargetPitch = 0f;
            _smoothYaw = yaw;
            _smoothPitch = 0f;
            _targetRotation = yaw;
            CurrentNode = node;

            if (CinemachineCameraTarget != null)
            {
                CinemachineCameraTarget.transform.rotation = Quaternion.Euler(CameraAngleOverride, yaw, 0f);
            }

            if (alignToInitialNode && CurrentNode != null)
            {
                DisableNavMeshAgent();
                bool wasCCEnabled = _controller != null && _controller.enabled;
                if (_controller != null) _controller.enabled = false;

                Vector3 pos = CurrentNode.transform.position;
                if (!FollowNodeY) pos.y = transform.position.y;
                transform.position = pos;
                Physics.SyncTransforms();

                if (_controller != null) _controller.enabled = wasCCEnabled;
            }

            SetMovementMode(mode, isInitialSetup: true);
        }

        public void SetMovementMode(MovementMode newMode, bool isInitialSetup = false)
        {
            if (!isInitialSetup && CurrentMovementMode == newMode) return;

            CurrentMovementMode = newMode;
            StopRailPreparation();
            CancelAnnotationMovement();
            CancelNavigation();
            _verticalVelocity = 0f;

            if (_groundRaycaster == null)
                _groundRaycaster = FindFirstObjectByType<GroundRaycasterNavMesh>(FindObjectsInactive.Include);

            switch (CurrentMovementMode)
            {
                case MovementMode.Free:
                    SetInhabitedNode(null);
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    DisableNavMeshAgent();
                    if (_controller != null) _controller.enabled = true;
                    break;

                case MovementMode.Rail:
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    if (_controller != null) _controller.enabled = false;
                    EnableNavMeshAgent(RailMoveSpeed);

                    if (!isInitialSetup || CurrentNode == null)
                        CurrentNode = FindClosestNodeInScene(transform.position);

                    SetInhabitedNode(IsOnNodeXZ(CurrentNode) ? CurrentNode : null);
                    break;

                case MovementMode.Raycast:
                    SetInhabitedNode(null);
                    if (_controller != null) _controller.enabled = false;
                    float raycastSpeed = _groundRaycaster != null ? _groundRaycaster.speed : MoveSpeed;
                    EnableNavMeshAgent(raycastSpeed);
                    if (_groundRaycaster != null) _groundRaycaster.enabled = true;
                    break;
                case MovementMode.Showcase:
                    SetInhabitedNode(null);
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    DisableNavMeshAgent();
                    if (_controller != null) _controller.enabled = false;
                    break;
            }

            Debug.Log($"[3rd Person] Modalità di movimento attiva: {CurrentMovementMode}");
        }

        public void MoveToRaycastTarget(Vector3 worldTarget, float moveSpeed)
        {
            if (CurrentMovementMode != MovementMode.Raycast) return;
            StartNavMeshNavigation(worldTarget, moveSpeed, railNode: null);
        }

        public void CancelNavigation()
        {
            _isNavigating = false;
            _navPathInitialized = false;
            _targetNode = null;
            _reachedExactRailTarget = false;
            _totalPathLength = 0f;
            _distanceTraveled = 0f;

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.ResetPath();
            }
        }

        private bool EnableNavMeshAgent(float speed)
        {
            if (_agent == null) return false;

            // Se l'agente è spento o fuori dalla NavMesh, aggancia la posizione PRIMA di abilitarlo
            if (!_agent.enabled || !_agent.isOnNavMesh)
            {
                if (_agent.enabled) _agent.enabled = false;

                int queryMask = _agent.areaMask != 0 ? _agent.areaMask : NavMesh.AllAreas;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit snapHit, NavMeshSampleRadius, queryMask))
                {
                    transform.position = snapHit.position;
                    Physics.SyncTransforms();
                }
                else
                {
                    Debug.LogWarning($"[ThirdPersonControllerSlider] PlayerArmature ({transform.position}) è fuori dalla NavMesh entro {NavMeshSampleRadius}m.");
                    return false;
                }

                _agent.enabled = true;
            }

            if (!_agent.isOnNavMesh)
            {
                Debug.LogWarning("[ThirdPersonControllerSlider] NavMeshAgent abilitato ma non agganciato alla NavMesh.");
                return false;
            }

            _agent.updatePosition = true;
            _agent.updateRotation = false;
            _agent.isStopped = false;
            _agent.speed = Mathf.Max(speed, 0.1f);
            return true;
        }

        private void DisableNavMeshAgent()
        {
            if (_agent == null) return;

            if (_agent.enabled)
            {
                if (_agent.isOnNavMesh)
                    _agent.ResetPath();
                _agent.enabled = false;
            }
        }

        private bool StartNavMeshNavigation(Vector3 targetWorldPos, float speed, Node railNode)
        {
            if (!EnableNavMeshAgent(speed)) return false;

            int queryMask = _agent.areaMask != 0 ? _agent.areaMask : NavMesh.AllAreas;
            if (!NavMesh.SamplePosition(targetWorldPos, out NavMeshHit hit, NavMeshSampleRadius, queryMask))
            {
                Debug.LogWarning($"[ThirdPersonControllerSlider] Nessun punto camminabile sulla NavMesh vicino a {targetWorldPos}.");
                return false;
            }

            _agent.ResetPath();
            _agent.speed = Mathf.Max(speed, 0.1f);
            _agent.isStopped = false;

            if (!_agent.SetDestination(hit.position))
            {
                Debug.LogWarning($"[ThirdPersonControllerNavMesh] SetDestination fallito verso {hit.position}.");
                return false;
            }

            if (railNode == null)
            {
                SetInhabitedNode(null);
            }



            _targetNode = railNode;
            _navFinalTargetPos = hit.position;
            _isNavigating = true;
            _navPathInitialized = false;
            _reachedExactRailTarget = false;
            _navStartFrame = Time.frameCount;
            _navStartTime = Time.time;
            _totalPathLength = 0f;
            _distanceTraveled = 0f;
            _lastFramePosition = transform.position;

            if (railNode != null)
            {
                _railStartYaw = _cinemachineTargetYaw;
                _railStartPitch = _cinemachineTargetPitch;
            }

            return true;
        }

        private float ComputePathLength(Vector3[] corners)
        {
            if (corners == null || corners.Length < 2) return 0f;

            float length = 0f;
            for (int i = 0; i < corners.Length - 1; i++)
            {
                length += Vector3.Distance(corners[i], corners[i + 1]);
            }
            return length;
        }

        private void RaycastMovementLogic()
        {
            if (_isNavigating)
                UpdateNavMeshTraversal();
            else
                UpdateIdleBlend();
        }

        private void RailMovementLogic()
        {
            if (_input == null) return;

            if (_isWaitingForNodeAnimation)
            {
                UpdateIdleBlend();
                return;
            }

            if (_isNavigating)
            {
                UpdateNavMeshTraversal();
                return;
            }

            UpdateIdleBlend();

            if (_input.move != Vector2.zero && _mainCamera != null)
            {
                Vector3 camForward = Vector3.ProjectOnPlane(_mainCamera.transform.forward, Vector3.up).normalized;
                Vector3 camRight = Vector3.ProjectOnPlane(_mainCamera.transform.right, Vector3.up).normalized;
                Vector3 inputDir = (camRight * _input.move.x + camForward * _input.move.y).normalized;

                Node nextNode = GetBestNodeForDirection(inputDir);
                if (nextNode == null) return;

                StopRailPreparation();
                _railPreparationCoroutine = StartCoroutine(PrepareAndMoveOnRail(nextNode));
            }
        }

        private IEnumerator PrepareAndMoveOnRail(Node nextNode)
        {
            Vector3 sampleTarget = nextNode.transform.position;
            if (!FollowNodeY) sampleTarget.y = transform.position.y;

            // Verifica preliminare sulla NavMesh per evitare di alzare un nodo irraggiungibile
            if (!EnableNavMeshAgent(RailMoveSpeed))
                yield break;

            int queryMask = _agent.areaMask != 0 ? _agent.areaMask : NavMesh.AllAreas;
            if (!NavMesh.SamplePosition(sampleTarget, out _, Mathf.Max(NavMeshSampleRadius, 1.0f), queryMask))
                yield break;

            _isWaitingForNodeAnimation = true;

            // Abbassa A e alza + ruota B in contemporanea
            SetInhabitedNode(nextNode);

            // Attende solo la fine di Alza() su B
            while (nextNode != null && nextNode.IsLifting)
            {
                yield return null;
            }

            _isWaitingForNodeAnimation = false;
            _railPreparationCoroutine = null;

            if (CurrentMovementMode != MovementMode.Rail || nextNode == null)
                yield break;

            bool started = StartNavMeshNavigation(sampleTarget, RailMoveSpeed, railNode: nextNode);
            if (!started)
            {
                // Se la navigazione fallisce, ripristina lo stato coerente con la posizione attuale
                SetInhabitedNode(IsOnNodeXZ(CurrentNode) ? CurrentNode : null);
            }
        }

        private void UpdateNavMeshTraversal()
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
            {
                CancelNavigation();
                return;
            }

            // Attende che Unity completi il calcolo asincrono di SetDestination
            if (_agent.pathPending) return;

            if (!_navPathInitialized)
            {
                if (_agent.pathStatus == NavMeshPathStatus.PathInvalid)
                {
                    Debug.LogWarning("[ThirdPersonControllerNavMesh] Percorso NavMesh non valido (PathInvalid).");
                    if (_isMovingToAnnotation)
                    {
                        CancelAnnotationMovement();
                        return;
                    }

                    CancelNavigation();
                    if (CurrentMovementMode == MovementMode.Rail)
                        SetInhabitedNode(IsOnNodeXZ(CurrentNode) ? CurrentNode : null);
                    return;
                }

                _navPathInitialized = true;
                Vector3[] corners = _agent.path.corners;
                _totalPathLength = ComputePathLength(corners);

                if (corners != null && corners.Length > 0)
                {
                    _navFinalTargetPos = corners[corners.Length - 1];
                }

                if (_targetNode != null)
                {
                    Vector2 nodeXZ = new Vector2(_targetNode.transform.position.x, _targetNode.transform.position.z);
                    Vector2 finalXZ = new Vector2(_navFinalTargetPos.x, _navFinalTargetPos.z);
                    _reachedExactRailTarget = (_agent.pathStatus == NavMeshPathStatus.PathComplete)
                                              && (Vector2.Distance(nodeXZ, finalXZ) <= 0.6f);
                }
            }

            float frameDist = Vector3.Distance(transform.position, _lastFramePosition);
            _distanceTraveled += frameDist;
            _lastFramePosition = transform.position;

            Vector3 velocity = _agent.velocity;
            Vector3 flatMoveDir = new Vector3(velocity.x, 0f, velocity.z);
            if (flatMoveDir.sqrMagnitude < 0.001f)
            {
                Vector3 desired = _agent.desiredVelocity;
                flatMoveDir = new Vector3(desired.x, 0f, desired.z);
            }

            bool applyForcedNodeRotation = CurrentMovementMode == MovementMode.Rail
                               && _targetNode != null
                               && _targetNode.rotazione
                               && _reachedExactRailTarget;

            bool applyAnnotationRotation = _isMovingToAnnotation && _annotationTarget != null;

            if (applyForcedNodeRotation || applyAnnotationRotation)
            {
                float progress = _totalPathLength > 0.001f ? Mathf.Clamp01(_distanceTraveled / _totalPathLength) : 1f;
                float smoothT = Mathf.SmoothStep(0f, 1f, progress);

                float targetYaw = applyAnnotationRotation ? _annotationTargetYaw : _targetNode.transform.eulerAngles.y;
                float targetPitch = applyAnnotationRotation
                    ? _annotationTargetPitch
                    : ClampAngle(NormalizeAngle(_targetNode.transform.eulerAngles.x), BottomClamp, TopClamp);

                float startYaw = applyAnnotationRotation ? _annotationStartYaw : _railStartYaw;
                float startPitch = applyAnnotationRotation ? _annotationStartPitch : _railStartPitch;

                _cinemachineTargetYaw = Mathf.LerpAngle(startYaw, targetYaw, smoothT);
                _cinemachineTargetPitch = Mathf.LerpAngle(startPitch, targetPitch, smoothT);

                float distLeftXZ = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_navFinalTargetPos.x, _navFinalTargetPos.z)
                );
                bool onFinalApproach = distLeftXZ < 1.2f || _totalPathLength < 1.2f;

                if (onFinalApproach)
                {
                    Quaternion finalRot = Quaternion.Euler(0f, targetYaw, 0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, finalRot, NavTurnSpeed * Time.deltaTime);
                }
                else if (flatMoveDir.sqrMagnitude > 0.001f)
                {
                    Quaternion walkRot = Quaternion.LookRotation(flatMoveDir.normalized);
                    transform.rotation = Quaternion.Slerp(transform.rotation, walkRot, NavTurnSpeed * Time.deltaTime);
                }
            }
            else if (flatMoveDir.sqrMagnitude > 0.001f)
            {
                Quaternion walkRot = Quaternion.LookRotation(flatMoveDir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, walkRot, NavTurnSpeed * Time.deltaTime);
            }

            float currentSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            _animationBlend = Mathf.Lerp(_animationBlend, currentSpeed, Time.deltaTime * SpeedChangeRate);
            if (_animationBlend < 0.01f) _animationBlend = 0f;

            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, _animationBlend);
                _animator.SetFloat(_animIDMotionSpeed, 1f);
                _animator.SetBool(_animIDJump, false);
                _animator.SetBool(_animIDFreeFall, false);
                _animator.SetBool(_animIDGrounded, true);
            }

            // Controllo arrivo basato sulla distanza XZ reale per evitare il falso remainingDistance == 0
            if (Time.frameCount > _navStartFrame)
            {
                float stopTolerance = Mathf.Max(_agent.stoppingDistance, ArrivalThreshold);
                float distToFinalXZ = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(_navFinalTargetPos.x, _navFinalTargetPos.z)
                );

                bool reachedFinalPoint = distToFinalXZ <= stopTolerance;
                bool stoppedAtEnd = (Time.time - _navStartTime) > 0.2f
                                    && (!_agent.hasPath || (!float.IsInfinity(_agent.remainingDistance)
                                                            && _agent.remainingDistance <= stopTolerance
                                                            && _agent.velocity.sqrMagnitude < 0.01f));

                if (reachedFinalPoint || stoppedAtEnd)
                {
                    CompleteNavMeshTraversal();
                }
            }
        }

        private void CompleteNavMeshTraversal()
        {
            if (_isMovingToAnnotation)
            {
                if (_annotationTarget != null)
                {
                    _cinemachineTargetYaw = _annotationTargetYaw;
                    _cinemachineTargetPitch = _annotationTargetPitch;
                    transform.rotation = Quaternion.Euler(0f, _annotationTargetYaw, 0f);
                }

                _isMovingToAnnotation = false;
                _annotationTarget = null;
                CancelNavigation();

                if (CurrentMovementMode == MovementMode.Free)
                {
                    DisableNavMeshAgent();
                    if (_controller != null) _controller.enabled = true;
                }
                return;
            }

            if (CurrentMovementMode == MovementMode.Rail)
            {
                if (_reachedExactRailTarget && _targetNode != null)
                {
                    CurrentNode = _targetNode;
                    if (_targetNode.rotazione)
                    {
                        float targetYaw = _targetNode.transform.eulerAngles.y;
                        float targetPitch = ClampAngle(NormalizeAngle(_targetNode.transform.eulerAngles.x), BottomClamp, TopClamp);
                        _cinemachineTargetYaw = targetYaw;
                        _cinemachineTargetPitch = targetPitch;
                        transform.rotation = Quaternion.Euler(0f, targetYaw, 0f);
                    }
                    SetInhabitedNode(CurrentNode);
                }
                else
                {
                    CurrentNode = FindClosestNodeInScene(transform.position);
                    SetInhabitedNode(IsOnNodeXZ(CurrentNode) ? CurrentNode : null);
                }
            }

            CancelNavigation();
        }

        private void UpdateIdleBlend()
        {
            _animationBlend = Mathf.Lerp(_animationBlend, 0f, Time.deltaTime * SpeedChangeRate);
            if (_animationBlend < 0.01f) _animationBlend = 0f;

            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, _animationBlend);
                _animator.SetFloat(_animIDMotionSpeed, 1f);
                _animator.SetBool(_animIDJump, false);
                _animator.SetBool(_animIDFreeFall, false);
                _animator.SetBool(_animIDGrounded, true);
            }
        }

        private Node FindClosestNodeInScene(Vector3 position)
        {
            if (_allNodesInScene == null || _allNodesInScene.Length == 0)
                _allNodesInScene = FindObjectsByType<Node>(FindObjectsSortMode.None);

            Node closest = null;
            float minDistSq = float.MaxValue;

            foreach (Node node in _allNodesInScene)
            {
                if (node == null) continue;
                Vector3 diff = node.transform.position - position;
                diff.y = 0f;
                float distSq = diff.sqrMagnitude;
                if (distSq < minDistSq)
                {
                    minDistSq = distSq;
                    closest = node;
                }
            }
            return closest;
        }

        private Node GetBestNodeForDirection(Vector3 inputDir)
        {
            if (CurrentNode == null)
            {
                CurrentNode = FindClosestNodeInScene(transform.position);
                if (CurrentNode == null) return null;
            }

            Node bestNode = null;
            float minDistance = float.MaxValue;
            float dotThreshold = 0.5f;

            List<Node> candidates = new List<Node>();
            if (CurrentNode.neighbors != null)
                candidates.AddRange(CurrentNode.neighbors);

            Vector2 playerPosXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 currentNodeXZ = new Vector2(CurrentNode.transform.position.x, CurrentNode.transform.position.z);
            if (Vector2.Distance(playerPosXZ, currentNodeXZ) > 0.25f)
                candidates.Add(CurrentNode);

            foreach (Node candidate in candidates)
            {
                if (candidate == null) continue;
                Vector3 offsetXZ = candidate.transform.position - transform.position;
                offsetXZ.y = 0f;
                if (offsetXZ.sqrMagnitude < 0.04f) continue;

                float dot = Vector3.Dot(inputDir, offsetXZ.normalized);
                if (dot > dotThreshold && offsetXZ.sqrMagnitude < minDistance)
                {
                    minDistance = offsetXZ.sqrMagnitude;
                    bestNode = candidate;
                }
            }
            return bestNode;
        }

        private void AssignAnimationIDs()
        {
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("Grounded");
            _animIDJump = Animator.StringToHash("Jump");
            _animIDFreeFall = Animator.StringToHash("FreeFall");
            _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
        }

        private void GroundedCheck()
        {
            Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
            Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);

            if (_hasAnimator)
                _animator.SetBool(_animIDGrounded, Grounded);
        }

        private void CameraRotation()
        {
            if (_input == null || CinemachineCameraTarget == null) return;

            bool isForcedNodeRotation = _isNavigating && (
    (_isMovingToAnnotation && _annotationTarget != null) ||
    (CurrentMovementMode == MovementMode.Rail && _targetNode != null && _targetNode.rotazione && _reachedExactRailTarget)
);

            if (!isForcedNodeRotation && _input.look.sqrMagnitude >= _threshold && !LockCameraPosition)
            {
                float deltaTimeMultiplier = _input.lookFromTouch ? Time.deltaTime : 1.0f;
                _cinemachineTargetYaw += _input.look.x * deltaTimeMultiplier;
                _cinemachineTargetPitch += _input.look.y * deltaTimeMultiplier;
            }

            _cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);
            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

            float smoothSpeed = 20.0f;
            float lerpT = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);

            _smoothYaw = Mathf.LerpAngle(_smoothYaw, _cinemachineTargetYaw, lerpT);
            _smoothPitch = Mathf.Lerp(_smoothPitch, _cinemachineTargetPitch, lerpT);

            if (RotatePlayerWithCamera && !_isNavigating)
            {
                Quaternion targetBodyRot = Quaternion.Euler(0.0f, _smoothYaw, 0.0f);
                if (CurrentMovementMode == MovementMode.Free)
                    transform.rotation = targetBodyRot;
                else
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetBodyRot, lerpT);
            }

            CinemachineCameraTarget.transform.rotation = Quaternion.Euler(
                _smoothPitch + CameraAngleOverride,
                _smoothYaw,
                0.0f
            );
        }

        private void Move()
        {
            if (_input == null || _controller == null || !_controller.enabled) return;

            float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;
            if (_input.move == Vector2.zero) targetSpeed = 0.0f;

            float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;
            float speedOffset = 0.1f;
            float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

            if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
            {
                _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);
                _speed = Mathf.Round(_speed * 1000f) / 1000f;
            }
            else
            {
                _speed = targetSpeed;
            }

            _animationBlend = Mathf.Lerp(_animationBlend, targetSpeed, Time.deltaTime * SpeedChangeRate);
            if (_animationBlend < 0.01f) _animationBlend = 0f;

            Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

            if (_input.move != Vector2.zero && _mainCamera != null)
            {
                _targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg + _smoothYaw;

                if (!RotatePlayerWithCamera)
                {
                    float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity, RotationSmoothTime);
                    transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                }
            }

            Vector3 targetDirection = Quaternion.Euler(0.0f, _targetRotation, 0.0f) * Vector3.forward;
            _controller.Move(targetDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, _animationBlend);
                _animator.SetFloat(_animIDMotionSpeed, inputMagnitude);
            }
        }

        private void JumpAndGravity()
        {
            if (_input == null) return;

            if (Grounded)
            {
                _fallTimeoutDelta = FallTimeout;
                if (_hasAnimator)
                {
                    _animator.SetBool(_animIDJump, false);
                    _animator.SetBool(_animIDFreeFall, false);
                }

                if (_verticalVelocity < 0.0f) _verticalVelocity = -2f;

                if (_input.jump && _jumpTimeoutDelta <= 0.0f)
                {
                    _verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                    if (_hasAnimator) _animator.SetBool(_animIDJump, true);
                }

                if (_jumpTimeoutDelta >= 0.0f) _jumpTimeoutDelta -= Time.deltaTime;
            }
            else
            {
                _jumpTimeoutDelta = JumpTimeout;
                if (_fallTimeoutDelta >= 0.0f) _fallTimeoutDelta -= Time.deltaTime;
                else if (_hasAnimator) _animator.SetBool(_animIDFreeFall, true);

                _input.jump = false;
            }

            if (_verticalVelocity > _terminalVelocity)
                _verticalVelocity += Gravity * Time.deltaTime;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            return angle;
        }

        private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
        {
            if (lfAngle < -360f) lfAngle += 360f;
            if (lfAngle > 360f) lfAngle -= 360f;
            return Mathf.Clamp(lfAngle, lfMin, lfMax);
        }

        private void OnDrawGizmosSelected()
        {
            Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
            Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

            Gizmos.color = Grounded ? transparentGreen : transparentRed;
            Gizmos.DrawSphere(new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z), GroundedRadius);
        }

        private void OnFootstep(AnimationEvent animationEvent)
        {
            if (_controller != null && animationEvent.animatorClipInfo.weight > 0.5f && FootstepAudioClips.Length > 0)
            {
                var index = Random.Range(0, FootstepAudioClips.Length);
                AudioSource.PlayClipAtPoint(FootstepAudioClips[index], transform.TransformPoint(_controller.center), FootstepAudioVolume);
            }
        }

        private void OnLand(AnimationEvent animationEvent)
        {
            if (_controller != null && animationEvent.animatorClipInfo.weight > 0.5f && LandingAudioClip != null)
            {
                AudioSource.PlayClipAtPoint(LandingAudioClip, transform.TransformPoint(_controller.center), FootstepAudioVolume);
            }
        }
    }
}