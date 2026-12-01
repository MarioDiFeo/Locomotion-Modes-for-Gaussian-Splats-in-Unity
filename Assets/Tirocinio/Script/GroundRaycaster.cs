using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class GroundRaycaster : MonoBehaviour
{
    [Header("Filtro livello (UI in inspector)")]
    public LayerMask groundLayer;

    public float mov_duration = 1.5f;
    public bool CameraMovement = false;

    [Header("Riferimenti")]
    public GameObject player; // Trascina qui il tuo Player dall'inspector
    public Vector3 playerOffset = new Vector3(0, 1f, 0); // Evita che il player sprofondi nel pavimento

    // Opzionale: offset della camera rispetto al punto cliccato per non finire rasoterra
    public Vector3 cameraOffset = new Vector3(0, 5f, -5f);
    private MeshRenderer mesh;
    private Transform playerTransform;
    private Coroutine cameraMovementCoroutine;
    private void Start()
    {
        
        
    }
    void Update()
    {
        if (Mouse.current == null) return;

        // Reycast al click
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Vector2 mousePosition = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(mousePosition);
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit, Mathf.Infinity, groundLayer))
            {
                // hit.point è il punto esatto sulla hitbox del pavimento 
                Vector3 exactHitPoint = hit.point;

              
                // Movimento di cam e player al click
            
                
                    if (cameraMovementCoroutine != null)
                    {
                        StopCoroutine(cameraMovementCoroutine);
                    }
                playerTransform = player.transform;
                cameraMovementCoroutine = StartCoroutine(MoveCameraToTarget(exactHitPoint + cameraOffset, exactHitPoint + playerOffset));
                
            }
        }
    }

    private IEnumerator MoveCameraToTarget(Vector3 targetPosition1, Vector3 targetPosition2)
    {
        Transform camTransform = Camera.main.transform;
        Vector3 startPosition = camTransform.position;
        float elapsedTime = 0f;

        while (elapsedTime < mov_duration)
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / mov_duration;
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            startPosition.y = 0;
            // Spostamento graduale della camera
            camTransform.position = Vector3.Lerp(startPosition, targetPosition1, smoothT);
            
            // Spostamento graduale del player se passato come parametro
            if (playerTransform != null)
            {
                playerTransform.position = Vector3.Lerp(startPosition, targetPosition2, smoothT);
            }

            yield return null;
        }
        //Spostamento finale camera e player;
        camTransform.position = targetPosition1;
        playerTransform.position = targetPosition2;
    }
}