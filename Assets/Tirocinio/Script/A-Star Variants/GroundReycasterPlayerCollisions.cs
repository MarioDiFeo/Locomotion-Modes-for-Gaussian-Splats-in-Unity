using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

public class GroundRaycasterPlayerCollisions : MonoBehaviour
{
    [Header("Filtro livello (UI in inspector)")]
    [Tooltip("Layer di scena del piano su cui teletrasportarsi")]
    public LayerMask groundLayer;
    [Tooltip("Velocità di traslazione player")]
    public float speed = 1.25f;
    [Tooltip("Eventuale offset verticale rispetto al punto cliccato sul pavimento")]
    public float verticalOffset = 0f;

    [Header("Riferimento al player da muovere")]
    public GameObject player;

    private Coroutine playerMovementCoroutine;

    private void OnDisable()
    {
        StopCurrentMovement();
    }

    public void SetTargetPlayer(GameObject newPlayer)
    {
        StopCurrentMovement();
        player = newPlayer;
    }

    private void StopCurrentMovement()
    {
        if (playerMovementCoroutine != null)
        {
            StopCoroutine(playerMovementCoroutine);
            playerMovementCoroutine = null;
        }

        if (player != null && player.TryGetComponent(out ThirdPersonControllerSliderCollisions tps))
        {
            tps.CancelActivePath();
        }
    }

    private void Update()
    {
        if (Mouse.current == null || player == null || Camera.main == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = Camera.main.ViewportPointToRay(new Vector3 (0.5f, 0.5f));

            if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, groundLayer))
            {
                Vector3 targetPos = new Vector3(hit.point.x, hit.point.y + verticalOffset, hit.point.z);

                // In 3ª persona usa A* evitando i collider sul layer Ambient con animazione di camminata
                if (player.TryGetComponent(out ThirdPersonControllerSliderCollisions tps))
                {
                    tps.MoveToRaycastTarget(targetPos, speed);
                }
                else
                {
                    // In 1ª persona mantiene lo scivolamento lineare diretto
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

        if (player != null)
        {
            player.transform.position = targetPosition;
            Physics.SyncTransforms();
        }
        playerMovementCoroutine = null;
    }
}