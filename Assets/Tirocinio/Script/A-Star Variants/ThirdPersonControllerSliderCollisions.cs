using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(AStarGridNavigator))]
    public class ThirdPersonControllerSliderCollisions : MonoBehaviour
    {
        [Header("Movement Mode Settings")]
        [HideInInspector] public MovementMode CurrentMovementMode = MovementMode.Free;
        private GroundRaycasterPlayer _groundRaycaster;
        private AStarGridNavigator _pathNavigator;

        [Header("Rail Movement")]
        [Tooltip("Il nodo attuale o più vicino al player")]
        public Node CurrentNode;
        [Tooltip("Velocità di spostamento da un nodo all'altro")]
        public float RailMoveSpeed = 5.0f;
        [Tooltip("Se falso, mantiene la quota Y attuale del player lungo le rotaie")]
        public bool FollowNodeY = false;

        private Node _targetNode;
        private Node[] _allNodesInScene;

        // Stato navigazione A* condiviso tra Rail e Raycast
        private readonly List<Vector3> _activePath = new List<Vector3>();
        private int _currentWaypointIndex = 0;
        private bool _isFollowingPath = false;
        private float _activePathSpeed = 0f;
        private float _totalPathLength = 0f;
        private float _distanceTraveled = 0f;
        private bool _reachedExactRailTarget = false;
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
        public bool LockCameraPosition = false;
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

        private void Awake()
        {
            if (_mainCamera == null)
                _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");

            _hasAnimator = TryGetComponent(out _animator);
            _controller = GetComponent<CharacterController>();
            _input = GetComponentInParent<MovementInputs>();
            _pathNavigator = GetComponent<AStarGridNavigator>();
            if (_pathNavigator == null)
                _pathNavigator = gameObject.AddComponent<AStarGridNavigator>();

            _allNodesInScene = FindObjectsByType<Node>(FindObjectsSortMode.None);
            _groundRaycaster = FindFirstObjectByType<GroundRaycasterPlayer>(FindObjectsInactive.Include);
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
        }

        private void LateUpdate()
        {
            CameraRotation();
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
                bool wasEnabled = _controller != null && _controller.enabled;
                if (_controller != null) _controller.enabled = false;
                Vector3 pos = CurrentNode.transform.position;
                if (!FollowNodeY) pos.y = transform.position.y;
                transform.position = pos;

                Physics.SyncTransforms();

                if (_controller != null) _controller.enabled = wasEnabled;
            }

            SetMovementMode(mode, isInitialSetup: true);
        }

        // Cambia la modalità tra FREE, RAIL e RAYCAST
        public void SetMovementMode(MovementMode newMode, bool isInitialSetup = false)
        {
            if (!isInitialSetup && CurrentMovementMode == newMode) return;

            CurrentMovementMode = newMode;
            CancelActivePath();
            _verticalVelocity = 0f;

            if (_groundRaycaster == null)
                _groundRaycaster = FindFirstObjectByType<GroundRaycasterPlayer>(FindObjectsInactive.Include);

            switch (CurrentMovementMode)
            {
                case MovementMode.Free:
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    if (_controller != null) _controller.enabled = true;
                    break;

                case MovementMode.Rail:
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    if (_controller != null) _controller.enabled = false;

                    if (!isInitialSetup || CurrentNode == null)
                        CurrentNode = FindClosestNodeInScene(transform.position);
                    break;

                case MovementMode.Raycast:
                    if (_controller != null) _controller.enabled = false;
                    if (_groundRaycaster != null) _groundRaycaster.enabled = true;
                    break;
            }

            Debug.Log($"[3rd Person] Modalità di movimento attiva: {CurrentMovementMode}");
        }

        /// <summary>
        /// Richiamato da GroundRaycasterPlayer quando si clicca sul pavimento in terza persona.
        /// </summary>
        public void MoveToRaycastTarget(Vector3 worldTarget, float moveSpeed)
        {
            if (CurrentMovementMode != MovementMode.Raycast || _pathNavigator == null) return;

            if (_pathNavigator.CalculatePath(transform.position, worldTarget, out List<Vector3> path, out _))
            {
                _targetNode = null;
                _reachedExactRailTarget = false;
                StartFollowingPath(path, Mathf.Max(moveSpeed, 0.1f));
            }
        }

        public void CancelActivePath()
        {
            _isFollowingPath = false;
            _activePath.Clear();
            _currentWaypointIndex = 0;
            _targetNode = null;
            _reachedExactRailTarget = false;
            _totalPathLength = 0f;
            _distanceTraveled = 0f;
        }

        private void StartFollowingPath(List<Vector3> path, float moveSpeed)
        {
            _activePath.Clear();
            _activePath.AddRange(path);
            _currentWaypointIndex = 0;
            _activePathSpeed = moveSpeed;
            _distanceTraveled = 0f;
            _totalPathLength = ComputePathLength(transform.position, _activePath);
            _isFollowingPath = _activePath.Count > 0;
        }

        private float ComputePathLength(Vector3 start, List<Vector3> waypoints)
        {
            float total = 0f;
            Vector3 prev = start;
            for (int i = 0; i < waypoints.Count; i++)
            {
                total += Vector3.Distance(prev, waypoints[i]);
                prev = waypoints[i];
            }
            return total;
        }

        private void RaycastMovementLogic()
        {
            if (_isFollowingPath)
            {
                FollowActivePath();
            }
            else
            {
                UpdateIdleBlend();
            }
        }

        private void RailMovementLogic()
        {
            if (_input == null) return;

            if (_isFollowingPath)
            {
                FollowActivePath();
            }
            else
            {
                UpdateIdleBlend();

                if (_input.move != Vector2.zero && _mainCamera != null)
                {
                    Vector3 camForward = Vector3.ProjectOnPlane(_mainCamera.transform.forward, Vector3.up).normalized;
                    Vector3 camRight = Vector3.ProjectOnPlane(_mainCamera.transform.right, Vector3.up).normalized;
                    Vector3 inputDir = (camRight * _input.move.x + camForward * _input.move.y).normalized;

                    Node nextNode = GetBestNodeForDirection(inputDir);

                    if (nextNode != null && _pathNavigator != null)
                    {
                        Vector3 targetPos = nextNode.transform.position;
                        if (!FollowNodeY) targetPos.y = transform.position.y;

                        if (_pathNavigator.CalculatePath(transform.position, targetPos, out List<Vector3> path, out bool reachedExact))
                        {
                            _targetNode = nextNode;
                            _reachedExactRailTarget = reachedExact;
                            _railStartYaw = _cinemachineTargetYaw;
                            _railStartPitch = _cinemachineTargetPitch;

                            StartFollowingPath(path, Mathf.Max(RailMoveSpeed, 0.1f));
                        }
                    }
                }
            }
        }

        private void FollowActivePath()
        {
            if (_activePath.Count == 0 || _currentWaypointIndex >= _activePath.Count)
            {
                CompleteActivePath();
                return;
            }

            Vector3 previousPos = transform.position;
            float remainingStep = _activePathSpeed * Time.deltaTime;

            while (remainingStep > 0f && _currentWaypointIndex < _activePath.Count)
            {
                Vector3 wp = _activePath[_currentWaypointIndex];
                if (CurrentMovementMode == MovementMode.Rail && !FollowNodeY)
                {
                    wp.y = transform.position.y;
                }

                Vector3 toWp = wp - transform.position;
                float dist = toWp.magnitude;

                if (dist <= remainingStep)
                {
                    transform.position = wp;
                    _distanceTraveled += dist;
                    remainingStep -= dist;
                    _currentWaypointIndex++;
                }
                else
                {
                    transform.position += (toWp / dist) * remainingStep;
                    _distanceTraveled += remainingStep;
                    remainingStep = 0f;
                }
            }

            Physics.SyncTransforms();

            Vector3 frameDelta = transform.position - previousPos;
            Vector3 flatMoveDir = new Vector3(frameDelta.x, 0f, frameDelta.z);

            bool applyForcedNodeRotation = CurrentMovementMode == MovementMode.Rail
                                           && _targetNode != null
                                           && _targetNode.rotazione
                                           && _reachedExactRailTarget;

            if (applyForcedNodeRotation)
            {
                float progress = _totalPathLength > 0.001f ? Mathf.Clamp01(_distanceTraveled / _totalPathLength) : 1f;
                float smoothT = Mathf.SmoothStep(0f, 1f, progress);

                _cinemachineTargetYaw = Mathf.LerpAngle(_railStartYaw, _targetNode.transform.eulerAngles.y, smoothT);
                _cinemachineTargetPitch = Mathf.LerpAngle(_railStartPitch, _targetNode.transform.eulerAngles.x, smoothT);

                float remainingDistance = Mathf.Max(0f, _totalPathLength - _distanceTraveled);
                bool onFinalApproach = (_currentWaypointIndex >= _activePath.Count - 1) && (remainingDistance < 1.2f || _activePath.Count == 1);

                if (onFinalApproach)
                {
                    Quaternion nodeRot = Quaternion.Euler(0f, _targetNode.transform.eulerAngles.y, 0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, nodeRot, 10f * Time.deltaTime);
                }
                else if (flatMoveDir.sqrMagnitude > 0.00001f)
                {
                    Quaternion walkRot = Quaternion.LookRotation(flatMoveDir.normalized);
                    transform.rotation = Quaternion.Slerp(transform.rotation, walkRot, 12f * Time.deltaTime);
                }
            }
            else if (flatMoveDir.sqrMagnitude > 0.00001f)
            {
                Quaternion walkRot = Quaternion.LookRotation(flatMoveDir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, walkRot, 12f * Time.deltaTime);
            }

            // Animazione di camminata fluida lungo i segmenti A*
            _animationBlend = Mathf.Lerp(_animationBlend, _activePathSpeed, Time.deltaTime * SpeedChangeRate);
            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, _animationBlend);
                _animator.SetFloat(_animIDMotionSpeed, 1f);
                _animator.SetBool(_animIDJump, false);
                _animator.SetBool(_animIDFreeFall, false);
                _animator.SetBool(_animIDGrounded, true);
            }

            if (_currentWaypointIndex >= _activePath.Count)
            {
                CompleteActivePath();
            }
        }

        private void CompleteActivePath()
        {
            if (CurrentMovementMode == MovementMode.Rail)
            {
                if (_reachedExactRailTarget && _targetNode != null)
                {
                    CurrentNode = _targetNode;
                    if (_targetNode.rotazione)
                    {
                        transform.rotation = Quaternion.Euler(0f, _targetNode.transform.eulerAngles.y, 0f);
                    }
                }
                else
                {
                    CurrentNode = FindClosestNodeInScene(transform.position);
                }
            }

            _isFollowingPath = false;
            _activePath.Clear();
            _currentWaypointIndex = 0;
            _targetNode = null;
            _reachedExactRailTarget = false;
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

            bool isForcedNodeRotation = _isFollowingPath
                                        && CurrentMovementMode == MovementMode.Rail
                                        && _targetNode != null
                                        && _targetNode.rotazione
                                        && _reachedExactRailTarget;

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

            // Ruota il corpo con la visuale solo quando non sta camminando lungo un percorso A*
            if (RotatePlayerWithCamera && !_isFollowingPath)
            {
                transform.rotation = Quaternion.Euler(0.0f, _smoothYaw, 0.0f);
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