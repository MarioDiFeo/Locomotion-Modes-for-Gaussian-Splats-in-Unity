using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class GroundRaycasterPlayer : MonoBehaviour
{
    [Header("Filtro livello (UI in inspector)")]
    [Tooltip("Layer di scena del piano su cui teletrasportarsi")]
    public LayerMask groundLayer;
    [Tooltip("Velocità di traslazione player")]
    public float speed = 1.25f;
    [Tooltip("Eventuale offset verticale rispetto al punto cliccato sul pavimento")]
    public float verticalOffset = 0f;

    [Header("Riferimento al player da muovere")]
   [HideInInspector] public GameObject player;

    private Coroutine playerMovementCoroutine;

    private void OnDisable()
    {
        if (playerMovementCoroutine != null)
        {
            StopCoroutine(playerMovementCoroutine);
            playerMovementCoroutine = null;
        }
    }

    public void SetTargetPlayer(GameObject newPlayer)
    {
        if (playerMovementCoroutine != null)
        {
            StopCoroutine(playerMovementCoroutine);
            playerMovementCoroutine = null;
        }
        player = newPlayer;
    }

    private void Update()
    {
        if (Mouse.current == null || player == null || Camera.main == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Vector2 mousePosition = Mouse.current.position.ReadValue();
            // Cursore usato solo per il movimento, il centro dello schermo diventa il "cursore" di input per la visuale.
            Ray ray = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f));//Camera.main.ScreenPointToRay(mousePosition);

            if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, groundLayer))
            {
                Vector3 targetPos = new Vector3(hit.point.x, hit.point.y + (player.transform.position.y- hit.point.y), hit.point.z);

                if (playerMovementCoroutine != null)
                {
                    StopCoroutine(playerMovementCoroutine);
                }
                playerMovementCoroutine = StartCoroutine(MovePlayerToTarget(targetPos));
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