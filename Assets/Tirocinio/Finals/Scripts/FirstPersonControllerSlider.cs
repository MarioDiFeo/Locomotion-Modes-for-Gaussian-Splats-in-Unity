using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonControllerSlider : MonoBehaviour
    {
        [Header("Movement Mode Settings")]
        [HideInInspector] public MovementMode CurrentMovementMode = MovementMode.Free;
        private GroundRaycasterNavMesh _groundRaycaster;

        [Header("Rail Movement")]
        [Tooltip("Nodo iniziale da cui partire, o se null, il nodo attuale o più vicino al player ")]
        public Node CurrentNode;
        [Tooltip("Velocità di spostamento da un nodo all'altro")]
        public float RailMoveSpeed = 5.0f;
        [Tooltip("Se falso, mantiene la quota Y attuale del player lungo le rotaie")]
        public bool FollowNodeY = false;

        private Node _targetNode;
        private bool _isMovingOnRail = false;
        private Node[] _allNodesInScene;

        [Header("Player")]
        public float MoveSpeed = 4.0f;
        public float SprintSpeed = 6.0f;
        public float RotationSpeed = 1.0f;
        public float SpeedChangeRate = 10.0f;

        [Space(10)]
        public float JumpHeight = 1.2f;
        public float Gravity = -15.0f;

        [Space(10)]
        public float JumpTimeout = 0.1f;
        public float FallTimeout = 0.15f;

        [Header("Player Grounded")]
        public bool Grounded = true;
        public float GroundedOffset = -0.14f;
        public float GroundedRadius = 0.5f;
        public LayerMask GroundLayers;

        [Header("Cinemachine")]
        public GameObject CinemachineCameraTarget;
        public float TopClamp = 90.0f;
        public float BottomClamp = -90.0f;

        // cinemachine
        private float _cinemachineTargetPitch;
        private float _cinemachineTargetYaw;
        // player
        private float _speed;
        private float _verticalVelocity;
        private float _terminalVelocity = -53.0f;

        // timeout deltatime
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;

        private CharacterController _controller;
        private MovementInputs _input;

        private const float _threshold = 0.01f;
        private GameObject _capsuleVisual;

        private Vector3 _railStartPosition;
        private Vector3 _railTargetPosition;
        private float _railTravelTime;
        private float _currentRailTime;
        private float _railStartYaw;
        private float _railStartPitch;
        private Node _inhabitedNode;
        private bool _isWaitingForNodeAnimation = false;
        private Coroutine _railPreparationCoroutine;
        [Header("Annotation Movement")]
        [Tooltip("Se falso, mantiene la quota Y attuale del player verso le annotazioni")]
        [HideInInspector]   public bool FollowAnnotationY = false;

        private bool _isMovingToAnnotation = false;
        private Transform _annotationTarget;
        private Vector3 _annotationStartPos;
        private Vector3 _annotationTargetPos;
        private float _annotationStartYaw;
        private float _annotationStartPitch;
        private float _annotationTargetYaw;
        private float _annotationTargetPitch;
        private float _annotationDuration;
        private float _annotationElapsed;

        [Header("Uniform Ground Height")]
        [Tooltip("Velocità con cui la capsula segue scale e rampe in modalità Raycast")]
        public float HeightSmoothSpeed = 10.0f;

        private float _smoothedY;
        private float _runtimeHeightOffset = 0f;
        private Vector3 _baseControllerCenter;
        private bool _controllerInitialized = false;

        public float CurrentHeightOffset => _runtimeHeightOffset;
        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponentInParent<MovementInputs>();
            _allNodesInScene = FindObjectsByType<Node>(FindObjectsSortMode.None);
            _groundRaycaster = FindFirstObjectByType<GroundRaycasterNavMesh>(FindObjectsInactive.Include);
        }

        private void Start()
        {
            
            _jumpTimeoutDelta = JumpTimeout;
            _fallTimeoutDelta = FallTimeout;

            Transform capsuleTransform = transform.Find("Capsule");
            _capsuleVisual = capsuleTransform != null ? capsuleTransform.gameObject : null;
            if (_capsuleVisual != null && _capsuleVisual.TryGetComponent(out MeshRenderer mr))
            {
                mr.enabled = false;
            }
        }

        private void Update()
        {
            if (_isMovingToAnnotation)
            {
                AnnotationMovementLogic();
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
        }

        private void LateUpdate()
        {
            if (CurrentMovementMode == MovementMode.Showcase) return;
            if (CurrentMovementMode == MovementMode.Raycast && !_isMovingToAnnotation)
            {
                FollowGroundSmooth();
            }
            else
            {
                _smoothedY = transform.position.y;
            }
            CameraRotation();
        }
        public void MoveToAnnotation(Transform target, float duration)
        {
            if (target == null) return;

            _isMovingOnRail = false;
            _targetNode = null;
            _verticalVelocity = 0f;

            if (_controller != null) _controller.enabled = false;

            if (_cinemachineTargetYaw == 0f && transform.eulerAngles.y != 0f)
                _cinemachineTargetYaw = transform.eulerAngles.y;

            _annotationTarget = target;
            _annotationStartPos = transform.position;
            _annotationTargetPos = target.position;
            if (!FollowAnnotationY) _annotationTargetPos.y = _annotationStartPos.y;

            _annotationStartYaw = _cinemachineTargetYaw;
            _annotationStartPitch = _cinemachineTargetPitch;
            _annotationTargetYaw = target.eulerAngles.y;
            _annotationTargetPitch = ClampAngle(NormalizeAngle(target.eulerAngles.x), BottomClamp, TopClamp);

            _annotationDuration = Mathf.Max(duration, 0.01f);
            _annotationElapsed = 0f;
            _isMovingToAnnotation = true;
        }

        public void CancelAnnotationMovement()
        {
            if (!_isMovingToAnnotation) return;

            _isMovingToAnnotation = false;
            _annotationTarget = null;

            CaptureCurrentHeightOffsetFromGround();

            if (CurrentMovementMode == MovementMode.Free)
                EnableCharacterControllerSafely();
        }

        private void AnnotationMovementLogic()
        {
            if (_annotationTarget == null)
            {
                CancelAnnotationMovement();
                return;
            }

            _annotationElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_annotationElapsed / _annotationDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            transform.position = Vector3.Lerp(_annotationStartPos, _annotationTargetPos, smoothT);
            Physics.SyncTransforms();

            _cinemachineTargetYaw = Mathf.LerpAngle(_annotationStartYaw, _annotationTargetYaw, smoothT);
            _cinemachineTargetPitch = Mathf.LerpAngle(_annotationStartPitch, _annotationTargetPitch, smoothT);

            if (t >= 1f)
            {
                transform.position = _annotationTargetPos;
                Physics.SyncTransforms();
                _cinemachineTargetYaw = _annotationTargetYaw;
                _cinemachineTargetPitch = _annotationTargetPitch;

                _isMovingToAnnotation = false;
                _annotationTarget = null;

                CaptureCurrentHeightOffsetFromGround();

                if (CurrentMovementMode == MovementMode.Free)
                    EnableCharacterControllerSafely();
            }
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            return angle;
        }
        private void OnDisable()
        {
            CancelAnnotationMovement();
            StopRailPreparation();
            SetInhabitedNode(null);
        }

        private void SetInhabitedNode(Node node)
        {
            if (_inhabitedNode == node) return;

            if (_inhabitedNode != null)
                _inhabitedNode.SetAbitato(false);

            _inhabitedNode = node;

            if (_inhabitedNode != null)
                _inhabitedNode.SetAbitato(true);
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




        private void EnsureControllerInitialized()
        {
            if (_controllerInitialized) return;
            if (_controller == null) _controller = GetComponent<CharacterController>();
            if (_controller != null)
            {
                _baseControllerCenter = _controller.center;
                _controllerInitialized = true;
            }
        }

        public float GetBaseStandingPivotOffset()
        {
            EnsureControllerInitialized();
            if (_controller == null) return 0f;
            return -(_baseControllerCenter.y - _controller.height * 0.5f) * transform.lossyScale.y + _controller.skinWidth;
        }

        public float GetCurrentPivotOffsetFromGround()
        {
            return GetBaseStandingPivotOffset() + _runtimeHeightOffset;
        }

        /// <summary>
        /// Regola la quota locale del CinemachineCameraTarget della capsula affinché coincida
        /// con l'altezza da terra del CinemachineCameraTarget di PlayerArmature.
        /// </summary>
        public void SetDefaultEyeHeightFromGround(float targetEyeHeightFromGround)
        {
            EnsureControllerInitialized();
            if (CinemachineCameraTarget == null) return;

            float desiredWorldOffsetY = targetEyeHeightFromGround - GetBaseStandingPivotOffset();
            Transform camTarget = CinemachineCameraTarget.transform;

            if (camTarget.parent != null)
            {
                Vector3 desiredWorldPos = camTarget.position;
                desiredWorldPos.y = transform.position.y + desiredWorldOffsetY;
                Vector3 localPos = camTarget.parent.InverseTransformPoint(desiredWorldPos);
                camTarget.localPosition = new Vector3(camTarget.localPosition.x, localPos.y, camTarget.localPosition.z);
            }
        }

        /// <summary>
        /// Ripristina l'altezza standard (usato allo swap da 3ª a 1ª persona).
        /// </summary>
        public void ResetHeightOffset()
        {
            EnsureControllerInitialized();
            _runtimeHeightOffset = 0f;
            ApplyRuntimeHeightOffsetToController();
            _smoothedY = transform.position.y;
        }

        private void ApplyRuntimeHeightOffsetToController()
        {
            EnsureControllerInitialized();
            if (_controller == null) return;

            float scaleY = Mathf.Max(Mathf.Abs(transform.lossyScale.y), 0.0001f);
            Vector3 center = _baseControllerCenter;
            center.y -= _runtimeHeightOffset / scaleY;
            _controller.center = center;
            Physics.SyncTransforms();
        }

        private bool TryGetGroundY(Vector3 position, out float groundY)
        {
            float upOffset = 0.8f + Mathf.Max(0f, -_runtimeHeightOffset);
            float maxDistance = upOffset + Mathf.Max(0f, GetCurrentPivotOffsetFromGround()) + 8.0f;
            Vector3 origin = new Vector3(position.x, position.y + upOffset, position.z);

            if (GroundLayers.value != 0 &&
                Physics.Raycast(origin, Vector3.down, out RaycastHit hit, maxDistance, GroundLayers, QueryTriggerInteraction.Ignore))
            {
                groundY = hit.point.y;
                return true;
            }

            groundY = position.y;
            return false;
        }

        /// <summary>
        /// Registra l'eventuale variazione di altezza rispetto al terreno introdotta da una rotaia o annotazione.
        /// </summary>
        private void CaptureCurrentHeightOffsetFromGround()
        {
            EnsureControllerInitialized();

            Vector3 origin = new Vector3(transform.position.x, transform.position.y + 1.2f, transform.position.z);
            if (GroundLayers.value == 0 ||
                !Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 15.0f, GroundLayers, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            float newOffset = transform.position.y - (hit.point.y + GetBaseStandingPivotOffset());
            if (Mathf.Abs(newOffset) < 0.02f)
                newOffset = 0f;

            _runtimeHeightOffset = newOffset;
            ApplyRuntimeHeightOffsetToController();
            _smoothedY = transform.position.y;
        }

        private void FollowGroundSmooth()
        {
            Vector3 probePos = new Vector3(transform.position.x, _smoothedY, transform.position.z);
            if (TryGetGroundY(probePos, out float groundY))
            {
                float targetY = groundY + GetCurrentPivotOffsetFromGround();
                _smoothedY = Mathf.Lerp(_smoothedY, targetY, 1f - Mathf.Exp(-HeightSmoothSpeed * Time.deltaTime));

                Vector3 pos = transform.position;
                pos.y = _smoothedY;
                transform.position = pos;
                Physics.SyncTransforms();
            }
        }

        private void EnableCharacterControllerSafely()
        {
            EnsureControllerInitialized();
            if (_controller == null) return;

            ApplyRuntimeHeightOffsetToController();
            _controller.enabled = false;

            if (TryGetGroundY(transform.position, out float groundY))
            {
                float minSafeY = groundY + GetCurrentPivotOffsetFromGround();
                if (transform.position.y < minSafeY - 0.02f)
                {
                    Vector3 pos = transform.position;
                    pos.y = minSafeY + 0.01f;
                    transform.position = pos;
                }
            }

            _verticalVelocity = 0f;
            _smoothedY = transform.position.y;
            Physics.SyncTransforms();
            _controller.enabled = true;
        }

        public void SyncAfterPerspectiveSwitch(float yaw, MovementMode mode, Node node, bool alignToInitialNode)
        {
            _cinemachineTargetYaw = yaw;
            _cinemachineTargetPitch = 0f;
            CurrentNode = node;

            if (CinemachineCameraTarget != null)
            {
                CinemachineCameraTarget.transform.localRotation = Quaternion.identity;
            }

            if (alignToInitialNode && CurrentNode != null)
            {
                CaptureCurrentHeightOffsetFromGround();
                bool wasEnabled = _controller != null && _controller.enabled;
                if (_controller != null) _controller.enabled = false;
                Vector3 pos = CurrentNode.transform.position;
                if (!FollowNodeY) pos.y = transform.position.y;
                transform.position = pos;
                Physics.SyncTransforms();
                if (_controller != null) _controller.enabled = wasEnabled;
            }
            _smoothedY = transform.position.y;
            SetMovementMode(mode, isInitialSetup: true);
        }

        public void SetMovementMode(MovementMode newMode, bool isInitialSetup = false)
        {
            if (!isInitialSetup && CurrentMovementMode == newMode) return;

            CurrentMovementMode = newMode;

            // 1. Salva lo stato prima di azzerarlo, per sapere se stavamo cambiando quota su una rotaia
            bool wasMovingOnRail = _isMovingOnRail;

            CancelAnnotationMovement();
            StopRailPreparation();
            _isMovingOnRail = false;
            _targetNode = null;
            _verticalVelocity = 0f;

            // 2. Se hai cambiato modalità a metà tragitto su una rotaia, salva l'altezza raggiunta
            if (wasMovingOnRail)
            {
                CaptureCurrentHeightOffsetFromGround();
            }

            if (_groundRaycaster == null)
                _groundRaycaster = FindFirstObjectByType<GroundRaycasterNavMesh>(FindObjectsInactive.Include);

            switch (CurrentMovementMode)
            {
                case MovementMode.Free:
                    SetInhabitedNode(null);
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    if (_controller != null) _controller.enabled = true;
                    break;

                case MovementMode.Rail:
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    if (_controller != null) _controller.enabled = false;

                    if (!isInitialSetup || CurrentNode == null)
                        CurrentNode = FindClosestNodeInScene(transform.position);

                    SetInhabitedNode(IsOnNodeXZ(CurrentNode) ? CurrentNode : null);
                    break;

                case MovementMode.Raycast:
                    SetInhabitedNode(null);
                    if (_controller != null) _controller.enabled = false;
                    _smoothedY = transform.position.y;
                    if (_groundRaycaster != null) _groundRaycaster.enabled = true;
                    break;
                case MovementMode.Showcase:
                    SetInhabitedNode(null);
                    if (_groundRaycaster != null) _groundRaycaster.enabled = false;
                    if (_controller != null) _controller.enabled = false;
                    break;
            }

            Debug.Log($"[1st Person] Modalità di movimento attiva: {CurrentMovementMode}");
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

        private void GroundedCheck()
        {
            Vector3 spherePosition = new Vector3(
                transform.position.x,
                transform.position.y - _runtimeHeightOffset - GroundedOffset,
                transform.position.z
            );
            Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);
        }

        private void CameraRotation()
        {
            if (_input == null || CinemachineCameraTarget == null) return;

            if (_cinemachineTargetYaw == 0.0f && transform.eulerAngles.y != 0.0f)
            {
                _cinemachineTargetYaw = transform.eulerAngles.y;
            }

            bool isForcedNodeRotation = _isMovingToAnnotation || (_isMovingOnRail && _targetNode != null && _targetNode.rotazione);
            float smoothSpeed = 20.0f;

            if (!isForcedNodeRotation && _input.look.sqrMagnitude >= _threshold)
            {
                _cinemachineTargetPitch += _input.look.y * RotationSpeed;
                _cinemachineTargetYaw += _input.look.x * RotationSpeed;
            }

            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);
            _cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);

            Quaternion targetCameraRotation = Quaternion.Euler(_cinemachineTargetPitch, 0.0f, 0.0f);
            CinemachineCameraTarget.transform.localRotation = Quaternion.Slerp(
                CinemachineCameraTarget.transform.localRotation,
                targetCameraRotation,
                smoothSpeed * Time.deltaTime
            );

            Quaternion targetPlayerRotation = Quaternion.Euler(0.0f, _cinemachineTargetYaw, 0.0f);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetPlayerRotation,
                smoothSpeed * Time.deltaTime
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

            Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;
            if (_input.move != Vector2.zero)
            {
                inputDirection = transform.right * _input.move.x + transform.forward * _input.move.y;
            }

            _controller.Move(inputDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
        }

        private void RailMovementLogic()
        {
            if (_input == null || _isWaitingForNodeAnimation) return;

            if (_isMovingOnRail)
            {
                if (_targetNode == null)
                {
                    _isMovingOnRail = false;
                    return;
                }

                _currentRailTime += Time.deltaTime;
                float t = _railTravelTime > 0f ? Mathf.Clamp01(_currentRailTime / _railTravelTime) : 1f;
                float smoothT = Mathf.SmoothStep(0.0f, 1.0f, t);

                if (_targetNode.rotazione)
                {
                    _cinemachineTargetYaw = Mathf.LerpAngle(_railStartYaw, _targetNode.transform.eulerAngles.y, smoothT);
                    _cinemachineTargetPitch = Mathf.LerpAngle(_railStartPitch, _targetNode.transform.eulerAngles.x, smoothT);
                }

                transform.position = Vector3.Lerp(_railStartPosition, _railTargetPosition, smoothT);
                Physics.SyncTransforms();

                if (t >= 1f)
                {
                    transform.position = _railTargetPosition;
                    Physics.SyncTransforms();
                    CurrentNode = _targetNode;
                    _isMovingOnRail = false;
                    CaptureCurrentHeightOffsetFromGround();
                    // Il nodo di arrivo resta alzato e in rotazione
                    SetInhabitedNode(CurrentNode);
                }
            }
            else
            {
                if (_input.move != Vector2.zero)
                {
                    Vector3 forwardXZ = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                    Vector3 rightXZ = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
                    Vector3 inputDir = (rightXZ * _input.move.x + forwardXZ * _input.move.y).normalized;

                    Node nextNode = GetBestNodeForDirection(inputDir);

                    if (nextNode != null)
                    {
                        StopRailPreparation();
                        _railPreparationCoroutine = StartCoroutine(PrepareAndMoveOnRail(nextNode));
                    }
                }
            }
        }

        private IEnumerator PrepareAndMoveOnRail(Node nextNode)
        {
            _isWaitingForNodeAnimation = true;

            // Abbassa A e alza + ruota B in contemporanea
            SetInhabitedNode(nextNode);

            // Attende solo il completamento di Alza() su B
            while (nextNode != null && nextNode.IsLifting)
            {
                yield return null;
            }

            _isWaitingForNodeAnimation = false;
            _railPreparationCoroutine = null;

            if (CurrentMovementMode != MovementMode.Rail || nextNode == null)
                yield break;

            _targetNode = nextNode;
            _isMovingOnRail = true;
            _railStartPosition = transform.position;
            _railTargetPosition = _targetNode.transform.position;
            if (!FollowNodeY) _railTargetPosition.y = _railStartPosition.y;

            float totalDistance = Vector3.Distance(_railStartPosition, _railTargetPosition);
            _railTravelTime = totalDistance / Mathf.Max(RailMoveSpeed, 0.01f);
            _currentRailTime = 0f;

            _railStartYaw = _cinemachineTargetYaw;
            _railStartPitch = _cinemachineTargetPitch;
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

            // Se il player è fuori dal nodo corrente, include anche CurrentNode tra i candidati
            Vector2 playerPosXZ = new Vector2(transform.position.x, transform.position.z);
            Vector2 currentNodeXZ = new Vector2(CurrentNode.transform.position.x, CurrentNode.transform.position.z);
            if (Vector2.Distance(playerPosXZ, currentNodeXZ) > 0.25f)
                candidates.Add(CurrentNode);

            foreach (Node candidate in candidates)
            {
                if (candidate == null) continue;

                // Confronto puramente orizzontale (XZ) per evitare errori dovuti alla quota Y dei nodi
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

        private void JumpAndGravity()
        {
            if (_input == null) return;

            if (Grounded)
            {
                _fallTimeoutDelta = FallTimeout;
                if (_verticalVelocity < 0.0f) _verticalVelocity = -2f;

                if (_input.jump && _jumpTimeoutDelta <= 0.0f)
                    _verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);

                if (_jumpTimeoutDelta >= 0.0f) _jumpTimeoutDelta -= Time.deltaTime;
            }
            else
            {
                _jumpTimeoutDelta = JumpTimeout;
                if (_fallTimeoutDelta >= 0.0f) _fallTimeoutDelta -= Time.deltaTime;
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

            float heightOffset = Application.isPlaying ? _runtimeHeightOffset : 0f;
            Gizmos.color = Grounded ? transparentGreen : transparentRed;
            Gizmos.DrawSphere(
                new Vector3(transform.position.x, transform.position.y - heightOffset - GroundedOffset, transform.position.z),
                GroundedRadius
            );
        }

    }
}