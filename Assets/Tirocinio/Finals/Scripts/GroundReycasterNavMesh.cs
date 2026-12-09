using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

public class GroundRaycasterNavMesh : MonoBehaviour
{
    [Header("Filtro livello (UI in inspector)")]
    [Tooltip("Layer di scena del piano su cui teletrasportarsi")]
    public LayerMask groundLayer;
    [Tooltip("Velocità di traslazione player (sovrascrive NavMeshAgent.speed in 3ª persona)")]
    public float speed = 1.25f;
    [Tooltip("Eventuale offset verticale rispetto al punto cliccato sul pavimento")]
    public float verticalOffset = 0f;

    [Header("Riferimento al player da muovere")]
    [HideInInspector] public GameObject player;

    private PerspectiveManagerNavMesh _perspectiveManager;
    private Coroutine playerMovementCoroutine;


    [Header("Feedback Visivo Click")]
    [Tooltip("Prefab particellare/animato opzionale da istanziare al click. Se vuoto, genera cerchi concentrici procedurali.")]
    public GameObject clickEffectPrefab;
    [Tooltip("Durata in secondi prima della distruzione automatica dell'effetto")]
    [Min(0.1f)] public float effectDuration = 0.85f;
    [Tooltip("Leggero stacco dal pavimento per evitare compenetrazioni (z-fighting)")]
    public float surfaceOffset = 0.02f;
    [Tooltip("Orienta l'effetto secondo l'inclinazione della superficie colpita")]
    public bool alignToSurfaceNormal = true;

    [Header("Cerchi Concentrici (usati se Click Effect Prefab è vuoto)")]
    public Color rippleColor = new Color(0.35f, 0.82f, 1f, 0.9f);
    [Range(1, 4)] public int rippleRingCount = 3;
    [Min(0.1f)] public float rippleMaxRadius = 0.75f;
    private void Awake()
    {
        _perspectiveManager = FindFirstObjectByType<PerspectiveManagerNavMesh>(FindObjectsInactive.Include);
    }

    private void OnDisable()
    {
        StopCurrentMovement();
    }

    public void SetTargetPlayer(GameObject newPlayer)
    {
        StopCurrentMovement();
        player = newPlayer;
    }

    public void StopCurrentMovement()
    {
        if (playerMovementCoroutine != null)
        {
            StopCoroutine(playerMovementCoroutine);
            playerMovementCoroutine = null;
        }

        if (player != null && player.TryGetComponent(out ThirdPersonControllerNavMesh tps))
        {
            tps.CancelNavigation();
        }
    }

    private bool IsRaycastModeActive()
    {
        if (_perspectiveManager == null)
            _perspectiveManager = FindFirstObjectByType<PerspectiveManagerNavMesh>(FindObjectsInactive.Include);

        if (_perspectiveManager != null && _perspectiveManager.CurrentMovementMode != MovementMode.Raycast)
            return false;

        if (player == null)
            return false;

        if (player.TryGetComponent(out FirstPersonControllerSlider fps))
            return fps.CurrentMovementMode == MovementMode.Raycast;

        if (player.TryGetComponent(out ThirdPersonControllerSlider tps))
            return tps.CurrentMovementMode == MovementMode.Raycast;

        return true;
    }

    private void Update()
    {
        if (!IsRaycastModeActive())
        {
            if (playerMovementCoroutine != null)
            {
                StopCoroutine(playerMovementCoroutine);
                playerMovementCoroutine = null;
            }
            return;
        }

        if (Mouse.current == null || player == null || Camera.main == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            // Il centro dello schermo funge da puntatore
            Ray ray = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f));

            if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, groundLayer))
            {
                SpawnClickFeedback(hit);
                if (player.TryGetComponent(out ThirdPersonControllerNavMesh tps))
                {
                    tps.MoveToRaycastTarget(hit.point, speed);
                }
                else
                {
                    Vector3 targetPos = new Vector3(hit.point.x, player.transform.position.y + verticalOffset, hit.point.z);

                    if (playerMovementCoroutine != null)
                    {
                        StopCoroutine(playerMovementCoroutine);
                    }
                    playerMovementCoroutine = StartCoroutine(MovePlayerToTarget(targetPos));
                }
            }
        }
    }

    private IEnumerator MovePlayerToTarget(Vector3 targetPosition)
    {
        Vector3 startPosition = player.transform.position;
        float elapsedTime = 0f;
        float duration = Vector3.Distance(startPosition, targetPosition) / Mathf.Max(speed, 0.01f);

        while (elapsedTime < duration)
        {
            if (!IsRaycastModeActive())
            {
                playerMovementCoroutine = null;
                yield break;
            }

            elapsedTime += Time.deltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsedTime / duration) : 1f;
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            if (player != null)
            {
                player.transform.position = Vector3.Lerp(startPosition, targetPosition, smoothT);
                Physics.SyncTransforms();
            }

            yield return null;
        }

        if (player != null && IsRaycastModeActive())
        {
            player.transform.position = targetPosition;
            Physics.SyncTransforms();
        }
        playerMovementCoroutine = null;
    }
    private void SpawnClickFeedback(RaycastHit hit)
    {
        Vector3 normal = hit.normal.sqrMagnitude > 0.001f ? hit.normal.normalized : Vector3.up;
        Vector3 spawnPos = hit.point + normal * surfaceOffset;
        Quaternion spawnRot = alignToSurfaceNormal
            ? Quaternion.FromToRotation(Vector3.up, normal)
            : Quaternion.identity;

        if (clickEffectPrefab != null)
        {
            GameObject instance = Instantiate(clickEffectPrefab, spawnPos, spawnRot);
            if (instance.TryGetComponent(out ParticleSystem ps))
            {
                ps.Play(true);
            }
            Destroy(instance, effectDuration);
            return;
        }

        GameObject rippleObj = new GameObject("ClickRippleEffect");
        rippleObj.transform.SetPositionAndRotation(spawnPos, spawnRot);

        ProceduralClickRipple ripple = rippleObj.AddComponent<ProceduralClickRipple>();
        ripple.Initialize(rippleColor, rippleRingCount, rippleMaxRadius, effectDuration);
    }

    private class ProceduralClickRipple : MonoBehaviour
    {
        private const int CircleSegments = 48;
        private LineRenderer[] _rings;
        private Material _lineMaterial;
        private Color _baseColor;
        private float _maxRadius;
        private float _duration;
        private float _elapsed;

        public void Initialize(Color color, int ringCount, float maxRadius, float duration)
        {
            _baseColor = color;
            _maxRadius = Mathf.Max(maxRadius, 0.05f);
            _duration = Mathf.Max(duration, 0.1f);

            Shader spriteShader = Shader.Find("Sprites/Default");
            _lineMaterial = new Material(spriteShader != null ? spriteShader : Shader.Find("Unlit/Color"));

            int count = Mathf.Clamp(ringCount, 1, 4);
            _rings = new LineRenderer[count];

            for (int i = 0; i < count; i++)
            {
                GameObject ringGo = new GameObject($"Ring_{i}");
                ringGo.transform.SetParent(transform, false);

                LineRenderer lr = ringGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.positionCount = CircleSegments;
                lr.sharedMaterial = _lineMaterial;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.alignment = LineAlignment.TransformZ;
                ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                _rings[i] = lr;
            }

            UpdateRings(0f);
        }

        private void Update()
        {
            if (_rings == null) return;

            _elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(_elapsed / _duration);
            UpdateRings(normalizedTime);

            if (normalizedTime >= 1f)
            {
                Destroy(gameObject);
            }
        }

        private void UpdateRings(float t)
        {
            int count = _rings.Length;
            float staggerStep = count > 1 ? 0.35f / (count - 1) : 0f;

            for (int i = 0; i < count; i++)
            {
                float startOffset = i * staggerStep;
                float ringSpan = 1f - startOffset;
                float localT = ringSpan > 0.001f
                    ? Mathf.Clamp01((t - startOffset) / ringSpan)
                    : 1f;

                if (t < startOffset)
                {
                    _rings[i].enabled = false;
                    continue;
                }

                _rings[i].enabled = true;

                float easeOut = 1f - Mathf.Pow(1f - localT, 3f);
                float radius = Mathf.Lerp(0.03f, _maxRadius, easeOut);

                float width = Mathf.Lerp(0.032f, 0.006f, localT);
                _rings[i].startWidth = width;
                _rings[i].endWidth = width;

                Color c = _baseColor;
                c.a = _baseColor.a * (1f - localT);
                _rings[i].startColor = c;
                _rings[i].endColor = c;

                for (int s = 0; s < CircleSegments; s++)
                {
                    float angle = (s / (float)CircleSegments) * Mathf.PI * 2f;
                    _rings[i].SetPosition(s, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
                }
            }
        }

        private void OnDestroy()
        {
            if (_lineMaterial != null)
            {
                Destroy(_lineMaterial);
            }
        }
    }
}