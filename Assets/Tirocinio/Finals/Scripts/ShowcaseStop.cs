using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.Splines;

[RequireComponent(typeof(CinemachineCamera))]
[RequireComponent(typeof(CinemachineSplineDolly))]
public class SplineShowcaseController : MonoBehaviour
{
    [Serializable]
    public class ShowcaseStop
    {
        [Tooltip("Nome descrittivo della tappa (solo per lettura nell'Inspector)")]
        public string label;
        [Tooltip("Posizione lungo la spline nell'unità selezionata in Stop Position Unit")]
        public float splinePosition;
        [Tooltip("Durata della sosta in secondi")]
        [Min(0f)] public float waitDuration = 3f;
        [Tooltip("Annotazione associata a questa tappa (opzionale)")]
        public AnnotationPointVar annotation;
        [Tooltip("Oggetto opzionale da inquadrare durante la sosta; se vuoto, guarda direttamente l'annotazione")]
        public Transform customLookTarget;
        [Tooltip("Target opzionali da osservare in parti uguali nel tratto verso la fermata successiva. Lista vuota = segue la spline; uno slot None segue la spline in quella frazione.")]
        public List<Transform> travelTargets = new List<Transform>();
    }

    [Header("Impostazioni Percorso")]
    [Tooltip("Unità di misura usata per i valori Spline Position nella lista (es. Knot)")]
    public PathIndexUnit stopPositionUnit = PathIndexUnit.Knot;
    [Tooltip("Velocità media lungo la spline in metri/secondo")]
    [Min(0.1f)] public float moveSpeed = 3.0f;
  
    [Tooltip("Se true, riparte sempre dalla prima tappa ogni volta che attivi la modalità Showcase")]
    public bool restartFromFirstStop = true;
    [Tooltip("Se true, tutte le fermate dureranno lo stesso tempo")]
    public bool unified;
    public float unifiedWaitDuration = 3f;

    [Header("Orientamento tra le Fermate")]
    [Tooltip("Percentuale iniziale del tragitto impiegata per staccarsi gradualmente dalla fermata (ridotta automaticamente se ci sono molti target)")]
    [Range(0.05f, 0.5f)] public float leaveStopBlendPercent = 0.2f;
    [Tooltip("Frazione di ciascuna parte dedicata alla transizione morbida tra un target intermedio e il successivo (o la spline)")]
    [Range(0.1f, 1.0f)] public float targetTransitionPercent = 0.4f;
    [Tooltip("Percentuale del tragitto da cui la camera inizia a girarsi gradualmente verso la fermata successiva")]
    [Range(0.5f, 0.95f)] public float approachStopStartPercent = 0.8f;

    [Header("Annotazioni")]
    [Tooltip("Se attivo, apre automaticamente il pannello dell'annotazione associata durante la sosta e lo richiude alla ripartenza")]
    public bool openAnnotationOnStop = true;

    [Header("Priorità Camera")]
    [Tooltip("Priorità assegnata a ShowCase Camera quando è attiva (deve superare quella delle camere del player)")]
    public int activePriority = 50;

    [Header("Tappe di sosta")]
    public List<ShowcaseStop> stops = new List<ShowcaseStop>();
    [HideInInspector]
    public bool useCustomEaseCurve = false;
    [HideInInspector]public AnimationCurve movementEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    private CinemachineCamera _cmCamera;
    private CinemachineSplineDolly _splineDolly;
    private Coroutine _tourCoroutine;
    private AnnotationPointVar _openedAnnotation;
    private float _currentDistance;
    private int _nextStopIndex;
    private bool _hasStartedOnce;

    public bool IsActive { get; private set; }

    private void Awake()
    {
        if (unified)
        {
            foreach (ShowcaseStop s in stops)
                s.waitDuration = unifiedWaitDuration;
        }

        _cmCamera = GetComponent<CinemachineCamera>();
        _splineDolly = GetComponent<CinemachineSplineDolly>();

        // Disattiva Automatic Dolly e Damping interno così easing e rotazione restano sincronizzati
        if (_splineDolly != null)
        {
            var autoDolly = _splineDolly.AutomaticDolly;
            autoDolly.Enabled = false;
            _splineDolly.AutomaticDolly = autoDolly;

            var damping = _splineDolly.Damping;
            damping.Position = Vector3.zero;
            damping.Angular = 0f;
            _splineDolly.Damping = damping;

            _splineDolly.CameraRotation = CinemachineSplineDolly.RotationMode.Default;
        }

        if (TryGetComponent(out CinemachineSplineDollyLookAtTargets lookAtTargets))
        {
            lookAtTargets.enabled = false;
        }

        if (_cmCamera != null)
            _cmCamera.enabled = false;
    }

    private void OnDisable()
    {
        StopTourRoutine();
        CloseCurrentAnnotation();
        IsActive = false;
    }

    public void StartShowcase()
    {
        if (_cmCamera == null || _splineDolly == null || _splineDolly.Spline == null)
        {
            
            Debug.LogWarning("[SplineShowcaseController] Componenti Cinemachine o Spline mancanti su ShowCase Camera.");
            return;
        }
        if (_splineDolly.Spline.TryGetComponent(out RuntimeSplineGenerator generator))
        {
            generator.EnsureGenerated(this);
        }

        IsActive = true;
        StopTourRoutine();
        CloseCurrentAnnotation();

        Spline spline = _splineDolly.Spline.Spline;
        float totalLength = spline != null ? spline.GetLength() : 0f;

        if (spline != null && totalLength > 0.001f)
        {
            if (restartFromFirstStop || !_hasStartedOnce)
            {
                _nextStopIndex = 0;
                _currentDistance = stops.Count > 0
                    ? ConvertStopToDistance(spline, stops[0].splinePosition, totalLength)
                    : 0f;

                ApplyDollyDistance(spline, _currentDistance);

                Transform firstTarget = stops.Count > 0 ? GetStopLookTarget(stops[0]) : null;
                ApplyLookAtTarget(spline, _currentDistance, firstTarget, 1f);
                _cmCamera.PreviousStateIsValid = false;
            }
            _hasStartedOnce = true;
        }

        _cmCamera.Priority = activePriority;
        _cmCamera.enabled = true;
        _tourCoroutine = StartCoroutine(ShowcaseLoop());
    }

    public void StopShowcase()
    {
        IsActive = false;
        StopTourRoutine();
        CloseCurrentAnnotation();

        if (_cmCamera != null)
            _cmCamera.enabled = false;
    }

    private void StopTourRoutine()
    {
        if (_tourCoroutine != null)
        {
            StopCoroutine(_tourCoroutine);
            _tourCoroutine = null;
        }
    }

    private IEnumerator ShowcaseLoop()
    {
        Spline spline = _splineDolly.Spline.Spline;
        if (spline == null) yield break;

        float totalLength = spline.GetLength();
        if (totalLength <= 0.001f) yield break;

        // Fallback senza tappe: giro continuo seguendo la direzione della spline
        if (stops == null || stops.Count == 0)
        {
            while (IsActive)
            {
                _currentDistance = WrapDistance(_currentDistance + moveSpeed * Time.deltaTime, totalLength, spline.Closed);
                ApplyDollyDistance(spline, _currentDistance);
                ApplyLookAtTarget(spline, _currentDistance, null, 1f);
                yield return null;
            }
            yield break;
        }

        int currentIndex = Mathf.Clamp(_nextStopIndex, 0, stops.Count - 1);

        // Se riprende da metà percorso (restartFromFirstStop = false), raggiunge la tappa seguendo la spline
        float firstTargetDist = ConvertStopToDistance(spline, stops[currentIndex].splinePosition, totalLength);
        if (Mathf.Abs(firstTargetDist - _currentDistance) > 0.05f)
        {
            float initialDelta = ComputeTravelDelta(_currentDistance, firstTargetDist, totalLength, spline.Closed);
            yield return MoveAlongSegment(
                spline,
                totalLength,
                _currentDistance,
                initialDelta,
                travelTargets: null,
                toTarget: GetStopLookTarget(stops[currentIndex])
            );
        }

        while (IsActive)
        {
            ShowcaseStop currentStop = stops[currentIndex];
            _nextStopIndex = (currentIndex + 1) % stops.Count;
            ShowcaseStop nextStop = stops[_nextStopIndex];

            Transform currentTarget = GetStopLookTarget(currentStop);
            Transform nextTarget = GetStopLookTarget(nextStop);

            // 1. Sosta sull'annotazione corrente
            ApplyLookAtTarget(spline, _currentDistance, currentTarget, 1f);

            if (openAnnotationOnStop && currentStop.annotation != null)
            {
                OpenAnnotation(currentStop.annotation);
            }

            float waitTime = unified ? unifiedWaitDuration : currentStop.waitDuration;
            if (waitTime > 0f)
            {
                float waitElapsed = 0f;
                while (waitElapsed < waitTime && IsActive)
                {
                    waitElapsed += Time.deltaTime;
                    yield return null;
                }
            }

            CloseCurrentAnnotation();
            if (!IsActive) yield break;

            // 2. Spostamento verso la fermata successiva con target intermedi della fermata corrente
            float targetDist = ConvertStopToDistance(spline, nextStop.splinePosition, totalLength);
            float travelDelta = ComputeTravelDelta(_currentDistance, targetDist, totalLength, spline.Closed);

            yield return MoveAlongSegment(
                spline,
                totalLength,
                _currentDistance,
                travelDelta,
                currentStop.travelTargets,
                nextTarget
            );

            currentIndex = _nextStopIndex;
        }
    }

    private IEnumerator MoveAlongSegment(
        Spline spline,
        float totalLength,
        float startDist,
        float travelDelta,
        List<Transform> travelTargets,
        Transform toTarget)
    {
        float absDistance = Mathf.Abs(travelDelta);
        if (absDistance <= 0.001f) yield break;

        float travelSign = travelDelta >= 0f ? 1f : -1f;
        float duration = absDistance / Mathf.Max(moveSpeed, 0.01f);
        float elapsed = 0f;

        // Costruisce gli slot del tratto: se la lista è vuota usa un unico slot null (direzione spline)
        int slotCount = (travelTargets != null && travelTargets.Count > 0) ? travelTargets.Count : 1;
        Transform[] slots = new Transform[slotCount];
        if (travelTargets != null && travelTargets.Count > 0)
        {
            for (int i = 0; i < slotCount; i++)
                slots[i] = travelTargets[i];
        }

        float[] slotUnwrappedYaw = new float[slotCount];
        bool[] slotInitialized = new bool[slotCount];

        // Rotazione di partenza
        GetYawPitchFromRotation(transform.rotation, out float startYaw, out float startPitch);
        float lastYaw = startYaw;

        // Rotazione di arrivo sulla fermata successiva
        float endDist = WrapDistance(startDist + travelDelta, totalLength, spline.Closed);
        EvaluateCameraPoseOnSpline(spline, endDist, out Vector3 endCamPos, out Vector3 endTangent);

        float endYaw, endPitch;
        if (toTarget != null)
            GetLookYawPitch(endCamPos, toTarget.position, endTangent * travelSign, out endYaw, out endPitch);
        else
            GetDirectionYawPitch(endTangent * travelSign, out endYaw, out endPitch);

        bool needsEndBlend = toTarget != null || slots[slotCount - 1] != null;
        bool endInitialized = false;
        float unwrappedEndYaw = endYaw;

        // Divisione del tratto in parti uguali con finestre di transizione mai sovrapposte
        float slotWidth = 1f / slotCount;
        float halfInternalBlend = slotCount > 1
            ? slotWidth * 0.5f * Mathf.Clamp01(targetTransitionPercent)
            : 0f;

        float leaveEnd;
        float approachStart;
        if (slotCount == 1)
        {
            leaveEnd = Mathf.Clamp(leaveStopBlendPercent, 0.01f, 0.5f);
            approachStart = Mathf.Clamp(approachStopStartPercent, leaveEnd, 0.99f);
        }
        else
        {
            float maxLeave = Mathf.Max(0.001f, slotWidth - halfInternalBlend);
            float minApproach = Mathf.Min(0.999f, (1f - slotWidth) + halfInternalBlend);
            leaveEnd = Mathf.Clamp(leaveStopBlendPercent, 0.001f, maxLeave);
            approachStart = Mathf.Clamp(approachStopStartPercent, minApproach, 0.999f);
        }

        while (elapsed < duration && IsActive)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float moveT = Mathf.SmoothStep(0f, 1f, t);

            _currentDistance = WrapDistance(startDist + travelDelta * moveT, totalLength, spline.Closed);
            ApplyDollyDistance(spline, _currentDistance);
            EvaluateCameraPoseOnSpline(spline, _currentDistance, out Vector3 camPos, out Vector3 tangent);

            float currentYaw;
            float currentPitch;

            if (t < leaveEnd)
            {
                // Fase 1: uscita graduale dalla fermata verso il primo slot (target o spline)
                GetSlotYawPitch(
                    camPos, tangent, travelSign, slots[0],
                    ref slotUnwrappedYaw[0], ref slotInitialized[0], lastYaw,
                    out float firstYaw, out float firstPitch);

                float leaveT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, leaveEnd, t));
                currentYaw = Mathf.Lerp(startYaw, firstYaw, leaveT);
                currentPitch = Mathf.Lerp(startPitch, firstPitch, leaveT);
            }
            else if (needsEndBlend && t >= approachStart)
            {
                // Fase 3: avvicinamento graduale dall'ultimo slot alla fermata successiva
                int lastIndex = slotCount - 1;
                GetSlotYawPitch(
                    camPos, tangent, travelSign, slots[lastIndex],
                    ref slotUnwrappedYaw[lastIndex], ref slotInitialized[lastIndex], lastYaw,
                    out float prevYaw, out float prevPitch);

                if (!endInitialized)
                {
                    unwrappedEndYaw = prevYaw + Mathf.DeltaAngle(prevYaw, endYaw);
                    endInitialized = true;
                }

                float approachT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(approachStart, 1f, t));
                currentYaw = Mathf.Lerp(prevYaw, unwrappedEndYaw, approachT);
                currentPitch = Mathf.Lerp(prevPitch, endPitch, approachT);
            }
            else
            {
                // Fase 2: crociera attraverso gli slot in parti uguali (target o direzione spline)
                bool inInternalBlend = false;
                int boundaryIndex = 1;

                if (slotCount > 1 && halfInternalBlend > 0.0001f)
                {
                    boundaryIndex = Mathf.Clamp(Mathf.RoundToInt(t / slotWidth), 1, slotCount - 1);
                    float boundaryTime = boundaryIndex * slotWidth;
                    if (Mathf.Abs(t - boundaryTime) < halfInternalBlend)
                    {
                        inInternalBlend = true;
                    }
                }

                if (inInternalBlend)
                {
                    int prevIdx = boundaryIndex - 1;
                    int nextIdx = boundaryIndex;
                    float boundaryTime = boundaryIndex * slotWidth;

                    GetSlotYawPitch(
                        camPos, tangent, travelSign, slots[prevIdx],
                        ref slotUnwrappedYaw[prevIdx], ref slotInitialized[prevIdx], lastYaw,
                        out float prevYaw, out float prevPitch);

                    GetSlotYawPitch(
                        camPos, tangent, travelSign, slots[nextIdx],
                        ref slotUnwrappedYaw[nextIdx], ref slotInitialized[nextIdx], prevYaw,
                        out float nextYaw, out float nextPitch);

                    float blendT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                                    boundaryTime - halfInternalBlend,
                                    boundaryTime + halfInternalBlend,
                                    t));

                    currentYaw = Mathf.Lerp(prevYaw, nextYaw, blendT);
                    currentPitch = Mathf.Lerp(prevPitch, nextPitch, blendT);
                }
                else
                {
                    int activeIdx = Mathf.Clamp(Mathf.FloorToInt(t / slotWidth), 0, slotCount - 1);
                    GetSlotYawPitch(
                        camPos, tangent, travelSign, slots[activeIdx],
                        ref slotUnwrappedYaw[activeIdx], ref slotInitialized[activeIdx], lastYaw,
                        out currentYaw, out currentPitch);
                }
            }

            lastYaw = currentYaw;
            transform.rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            yield return null;
        }

        if (IsActive)
        {
            _currentDistance = endDist;
            ApplyDollyDistance(spline, _currentDistance);
            transform.rotation = Quaternion.Euler(endPitch, endYaw, 0f);
        }
    }

    private void GetSlotYawPitch(
        Vector3 camPos,
        Vector3 tangent,
        float travelSign,
        Transform slotTarget,
        ref float unwrappedYaw,
        ref bool initialized,
        float referenceYaw,
        out float yaw,
        out float pitch)
    {
        float rawYaw;
        if (slotTarget != null)
            GetLookYawPitch(camPos, slotTarget.position, tangent * travelSign, out rawYaw, out pitch);
        else
            GetDirectionYawPitch(tangent * travelSign, out rawYaw, out pitch);

        if (!initialized)
        {
            unwrappedYaw = referenceYaw + Mathf.DeltaAngle(referenceYaw, rawYaw);
            initialized = true;
        }
        else
        {
            unwrappedYaw += Mathf.DeltaAngle(unwrappedYaw, rawYaw);
        }

        yaw = unwrappedYaw;
    }
    public void ApplyGeneratedStops(List<ShowcaseStop> generatedStops, bool zeroSplineOffset = false)
    {
        stopPositionUnit = PathIndexUnit.Knot;
        stops = generatedStops ?? new List<ShowcaseStop>();

        if (unified)
        {
            foreach (ShowcaseStop s in stops)
                s.waitDuration = unifiedWaitDuration;
        }

        if (zeroSplineOffset && _splineDolly != null)
        {
            _splineDolly.SplineOffset = Vector3.zero;
        }
    }
    private float EvaluateEase(float t)
    {
        if (useCustomEaseCurve && movementEase != null && movementEase.length >= 2)
            return movementEase.Evaluate(t);

        return SmootherStep(t);
    }

    private static float SmootherStep(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    private void EvaluateCameraPoseOnSpline(Spline spline, float distance, out Vector3 camWorldPos, out Vector3 tangent)
    {
        float normalizedT = SplineUtility.ConvertIndexUnit(spline, distance, PathIndexUnit.Distance, PathIndexUnit.Normalized);
        Vector3 splineWorldPos = _splineDolly.Spline.EvaluatePosition(normalizedT);
        tangent = _splineDolly.Spline.EvaluateTangent(normalizedT);

        Quaternion splineRot = tangent.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(tangent.normalized, Vector3.up)
            : transform.rotation;

        camWorldPos = splineWorldPos + splineRot * _splineDolly.SplineOffset;
    }

    private void ApplyLookAtTarget(Spline spline, float distance, Transform target, float travelSign)
    {
        EvaluateCameraPoseOnSpline(spline, distance, out Vector3 camPos, out Vector3 tangent);

        float yaw, pitch;
        if (target != null)
            GetLookYawPitch(camPos, target.position, tangent * travelSign, out yaw, out pitch);
        else
            GetDirectionYawPitch(tangent * travelSign, out yaw, out pitch);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private static void GetLookYawPitch(Vector3 fromPos, Vector3 targetPos, Vector3 fallbackDir, out float yaw, out float pitch)
    {
        Vector3 dir = targetPos - fromPos;
        if (dir.sqrMagnitude < 0.0001f)
            dir = fallbackDir;

        GetDirectionYawPitch(dir, out yaw, out pitch);
    }

    private static void GetDirectionYawPitch(Vector3 dir, out float yaw, out float pitch)
    {
        if (dir.sqrMagnitude < 0.0001f)
        {
            yaw = 0f;
            pitch = 0f;
            return;
        }

        Vector3 n = dir.normalized;
        yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
        pitch = -Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg;
    }

    private static void GetYawPitchFromRotation(Quaternion rot, out float yaw, out float pitch)
    {
        Vector3 euler = rot.eulerAngles;
        yaw = euler.y;
        pitch = euler.x > 180f ? euler.x - 360f : euler.x;
    }

    private Transform GetStopLookTarget(ShowcaseStop stop)
    {
        if (stop == null) return null;
        if (stop.customLookTarget != null) return stop.customLookTarget;
        return stop.annotation != null ? stop.annotation.transform : null;
    }

    private float ConvertStopToDistance(Spline spline, float rawPosition, float totalLength)
    {
        float dist = SplineUtility.ConvertIndexUnit(spline, rawPosition, stopPositionUnit, PathIndexUnit.Distance);
        return WrapDistance(dist, totalLength, spline.Closed);
    }

    private static float ComputeTravelDelta(float startDist, float targetDist, float totalLength, bool isClosed)
    {
        float delta = targetDist - startDist;
        if (isClosed && delta <= 0.001f)
            delta += totalLength;

        return delta;
    }

    private static float WrapDistance(float dist, float totalLength, bool isClosed)
    {
        return isClosed ? Mathf.Repeat(dist, totalLength) : Mathf.Clamp(dist, 0f, totalLength);
    }

    private void ApplyDollyDistance(Spline spline, float distance)
    {
        _splineDolly.CameraPosition = SplineUtility.ConvertIndexUnit(
            spline,
            distance,
            PathIndexUnit.Distance,
            _splineDolly.PositionUnits
        );
    }

    private void OpenAnnotation(AnnotationPointVar annotation)
    {
        CloseCurrentAnnotation();
        _openedAnnotation = annotation;
        _openedAnnotation.SetLockState(true);
    }

    private void CloseCurrentAnnotation()
    {
        if (_openedAnnotation != null)
        {
            _openedAnnotation.SetLockState(false);
            _openedAnnotation = null;
        }
    }
}