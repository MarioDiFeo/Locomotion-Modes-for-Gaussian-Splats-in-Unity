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
}