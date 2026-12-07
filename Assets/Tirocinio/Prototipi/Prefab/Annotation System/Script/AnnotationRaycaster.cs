using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class AnnotationRaycaster : MonoBehaviour
{   
    // Layer di ricezione input mouse
    [Header ("Filtro livello (UI in inspector)")]
    public LayerMask annotationLayer;
    private AnnotationPoint currentHoverAnnotation;
    [Header ("Impostazioni telecamera")]
    public float mov_duration =1.5f;

    //attiva o disattiva movimento camera
    public bool CameraMovement= false;
    private Coroutine cameraMovementCoroutine;
    void Update()
    {
        if (Mouse.current == null) return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit , Mathf.Infinity, annotationLayer ))
        {
            AnnotationPoint hitAnnotation = hit.collider.GetComponent<AnnotationPoint>();

            if (hitAnnotation != null)
            {
                // 1. Gestione dell'Hover
                if (currentHoverAnnotation != hitAnnotation)
                {
                    ClearHover();
                    currentHoverAnnotation = hitAnnotation;
                    currentHoverAnnotation.SetHoverState(true);
                }

                // 2. Gestione del Click e del teletrasporto
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    hitAnnotation.ToggleLock();
                    if (CameraMovement &&  hitAnnotation.IsLocked && hitAnnotation.cameraTarget != null)
                    {
                        if (cameraMovementCoroutine != null)
                        {
                            StopCoroutine(cameraMovementCoroutine);
                        }
                        cameraMovementCoroutine = StartCoroutine(MoveCameraToTarget(hitAnnotation.cameraTarget));

                    }
                }
            }
            else
            {
                ClearHover();
            }
        }
        else
        {
            ClearHover();
        }
    }
   
    private void ClearHover()
    {
        if (currentHoverAnnotation != null)
        {
            currentHoverAnnotation.SetHoverState(false);
            currentHoverAnnotation = null;
        }
    }
    //Movimento Camera verso il target
    private IEnumerator MoveCameraToTarget(Transform target) 
    {   
        
        Transform camTransform = Camera.main.transform;
        Vector3 startPostition = camTransform.position;
        Quaternion startRotation = camTransform.rotation;
        float elapsedTime = 0f;
        Vector3 finalPosition = target.position;
        Quaternion finalRotation = target.rotation;
       

        while (elapsedTime < mov_duration)
        {
            elapsedTime += Time.deltaTime;

            float t = elapsedTime / mov_duration;
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            camTransform.position = Vector3.Lerp(startPostition, target.transform.position, smoothT);
            camTransform.rotation = Quaternion.Lerp(startRotation, target.transform.rotation, smoothT);
            yield return null;

        }
        camTransform.position = finalPosition;
        camTransform.rotation = finalRotation;

    }
    
}