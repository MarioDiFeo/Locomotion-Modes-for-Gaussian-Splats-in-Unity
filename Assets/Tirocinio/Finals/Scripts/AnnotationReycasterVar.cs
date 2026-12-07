using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

public class AnnotationRaycasterVar : MonoBehaviour
{
    [Header("Filtro livello (UI in inspector)")]
    public LayerMask annotationLayer;

    [Header("Impostazioni movimento verso annotazione")]
    [Tooltip("Durata dello spostamento fluido in 1ª persona (secondi)")]
    public float mov_duration = 1.5f;
    [Tooltip("Attiva o disattiva il movimento automatico del player al click sull'annotazione")]
    public bool CameraMovement = false;

    private AnnotationPointVar currentHoverAnnotation;
    private PerspectiveManagerNavMesh _perspectiveManager;

    private void Awake()
    {
        _perspectiveManager = FindFirstObjectByType<PerspectiveManagerNavMesh>(FindObjectsInactive.Include);
    }

    private void Update()
    {
        if (_perspectiveManager != null && _perspectiveManager.CurrentMovementMode == MovementMode.Showcase)
        {
            ClearHover();
            return;
        }
        if (Mouse.current == null || Camera.main == null) return;

        Ray ray = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f));

        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, annotationLayer))
        {
            AnnotationPointVar hitAnnotation = hit.collider.GetComponent<AnnotationPointVar>();
            if (hitAnnotation == null)
                hitAnnotation = hit.collider.GetComponentInParent<AnnotationPointVar>();

            if (hitAnnotation != null)
            {
                // 1. Gestione dell'Hover
                if (currentHoverAnnotation != hitAnnotation)
                {
                    ClearHover();
                    currentHoverAnnotation = hitAnnotation;
                    currentHoverAnnotation.SetHoverState(true);
                }

                // 2. Gestione del Click e movimento del player attivo
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    hitAnnotation.ToggleLock();

                    if (CameraMovement && hitAnnotation.IsLocked && hitAnnotation.cameraTarget != null)
                    {
                        if (_perspectiveManager == null)
                            _perspectiveManager = FindFirstObjectByType<PerspectiveManagerNavMesh>(FindObjectsInactive.Include);

                        if (_perspectiveManager != null)
                        {
                            _perspectiveManager.MoveActivePlayerToAnnotation(hitAnnotation.cameraTarget, mov_duration);
                        }
                        else
                        {
                            Debug.LogWarning("[AnnotationRaycaster] PerspectiveManagerNavMesh non trovato in scena.");
                        }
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
}