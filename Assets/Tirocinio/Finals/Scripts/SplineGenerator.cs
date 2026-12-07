using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using Unity.Cinemachine;

[RequireComponent(typeof(SplineContainer))]
public class RuntimeSplineGenerator : MonoBehaviour
{
    [Serializable]
    public class RuntimeStopConfig
    {
        [Tooltip("Nome descrittivo opzionale (se vuoto usa il titolo dell'annotazione o il nome del Transform)")]
        public string label;
        [Tooltip("Annotazione associata alla fermata")]
        public AnnotationPointVar annotation;
        [Tooltip("Transform a quota camera in cui fermarsi. Se lasciato vuoto, usa automaticamente annotation.cameraTarget")]
        public Transform stopPoint;
        [Tooltip("Durata della sosta in secondi (ignorata se Unified è attivo su SplineShowcaseController)")]
        [Min(0f)] public float waitDuration = 3f;
        [Tooltip("Target opzionale da inquadrare durante la sosta; se vuoto guarda direttamente l'annotazione")]
        public Transform customLookTarget;

        [Header("Tratto verso la fermata successiva")]
        [Tooltip("Target da osservare in parti uguali durante il movimento verso la tappa successiva (uno slot None segue la spline)")]
        public List<Transform> travelTargets = new List<Transform>();
        [Tooltip("Punti di passaggio intermedi (senza sosta) per aggirare ostacoli; usati solo se Use Intermediate Waypoints è attivo")]
        public List<Transform> intermediateWaypoints = new List<Transform>();
    }

    [Header("Modalità Spline")]
    [Tooltip("True = genera la spline a runtime dai parametri qui sotto. False = usa la spline creata manualmente su SplineContainer.")]
    public bool generateAtRuntime = true;
    [Tooltip("Se attivo, applica CinemachineSplineSmoother.SmoothSplineNow() dopo la generazione della spline")]
    public bool applyCinemachineSmoother = true;
    [Tooltip("Chiude la spline in un percorso circolare continuo")]
    public bool closedLoop = true;
    [Tooltip("Se attivo, inserisce nella spline anche gli Intermediate Waypoints configurati tra una fermata e l'altra")]
    public bool useIntermediateWaypoints = true;
    [Tooltip("Azzera SplineOffset del CinemachineSplineDolly a runtime, dato che i Transform sono già ad altezza camera")]
    public bool zeroDollyOffsetWhenGenerated = true;

    [Header("Riferimenti")]
    [Tooltip("Opzionale: se vuoto viene cercato automaticamente nella scena")]
    public SplineShowcaseController showcaseController;

    [Header("Configurazione Fermate")]
    public List<RuntimeStopConfig> stopsConfig = new List<RuntimeStopConfig>();

    private SplineContainer _splineContainer;
    private bool _hasGenerated = false;

    private void Awake()
    {
        _splineContainer = GetComponent<SplineContainer>();
    }

    private void Start()
    {
        EnsureGenerated();
    }

    /// <summary>
    /// Genera la spline una sola volta all'avvio (o su richiesta di SplineShowcaseController) se Generate At Runtime è attivo.
    /// </summary>
    public void EnsureGenerated(SplineShowcaseController caller = null)
    {
        if (!generateAtRuntime || _hasGenerated) return;

        if (caller != null)
            showcaseController = caller;
        else if (showcaseController == null)
            showcaseController = FindFirstObjectByType<SplineShowcaseController>(FindObjectsInactive.Include);

        RebuildRuntimeSpline();
    }

    /// <summary>
    /// Ricostruisce la spline e aggiorna le tappe su SplineShowcaseController (utile anche se sposti i Transform a runtime).
    /// </summary>
    public void RebuildRuntimeSpline()
    {
        if (!generateAtRuntime) return;

        if (_splineContainer == null)
            _splineContainer = GetComponent<SplineContainer>();

        if (stopsConfig == null || stopsConfig.Count == 0)
        {
            Debug.LogWarning("[RuntimeSplineGenerator] Nessuna fermata configurata in Stops Config.");
            return;
        }

        Spline spline = _splineContainer.Spline;
        if (spline == null)
            spline = _splineContainer.AddSpline();

        spline.Clear();
        spline.Closed = closedLoop;

        List<SplineShowcaseController.ShowcaseStop> generatedStops = new List<SplineShowcaseController.ShowcaseStop>();

        for (int i = 0; i < stopsConfig.Count; i++)
        {
            RuntimeStopConfig cfg = stopsConfig[i];
            if (cfg == null) continue;

            Transform effectiveStopPoint = ResolveStopTransform(cfg);
            if (effectiveStopPoint == null)
            {
                Debug.LogWarning($"[RuntimeSplineGenerator] Fermata #{i} ('{cfg.label}') ignorata: stopPoint e annotation.cameraTarget sono entrambi vuoti.");
                continue;
            }

            Vector3 localStopPos = _splineContainer.transform.InverseTransformPoint(effectiveStopPoint.position);
            int stopKnotIndex = spline.Count;
            spline.Add(new BezierKnot((float3)localStopPos), TangentMode.AutoSmooth);

            string resolvedLabel = !string.IsNullOrWhiteSpace(cfg.label)
                ? cfg.label
                : (cfg.annotation != null && !string.IsNullOrWhiteSpace(cfg.annotation.title)
                    ? cfg.annotation.title
                    : effectiveStopPoint.name);

            generatedStops.Add(new SplineShowcaseController.ShowcaseStop
            {
                label = resolvedLabel,
                splinePosition = stopKnotIndex,
                waitDuration = cfg.waitDuration,
                annotation = cfg.annotation,
                customLookTarget = cfg.customLookTarget,
                travelTargets = cfg.travelTargets != null
                    ? new List<Transform>(cfg.travelTargets)
                    : new List<Transform>()
            });

            if (useIntermediateWaypoints && cfg.intermediateWaypoints != null)
            {
                foreach (Transform wp in cfg.intermediateWaypoints)
                {
                    if (wp == null) continue;
                    Vector3 localWpPos = _splineContainer.transform.InverseTransformPoint(wp.position);
                    spline.Add(new BezierKnot((float3)localWpPos), TangentMode.AutoSmooth);
                }
            }
        }

        if (spline.Count < 2)
        {
            Debug.LogWarning("[RuntimeSplineGenerator] Servono almeno 2 punti validi per generare una spline percorribile.");
            return;
        }

        // Ricalcola le tangenti di tutti i nodi (inclusa la chiusura del loop)
        spline.Closed = closedLoop;

        if (applyCinemachineSmoother && TryGetComponent(out CinemachineSplineSmoother smoother))
        {
            smoother.SmoothSplineNow();
        }
        else
        {
            spline.SetTangentMode(TangentMode.AutoSmooth);
        }
        if (showcaseController != null)
        {
            showcaseController.ApplyGeneratedStops(generatedStops, zeroDollyOffsetWhenGenerated);
        }

        _hasGenerated = true;

    }

    private static Transform ResolveStopTransform(RuntimeStopConfig cfg)
    {
        if (cfg.stopPoint != null) return cfg.stopPoint;
        if (cfg.annotation != null) return cfg.annotation.cameraTarget;
        return null;
    }

    private void OnDrawGizmosSelected()
    {
        if (!generateAtRuntime || stopsConfig == null || stopsConfig.Count == 0) return;

        List<Vector3> previewPoints = new List<Vector3>();

        foreach (RuntimeStopConfig cfg in stopsConfig)
        {
            if (cfg == null) continue;
            Transform stopT = ResolveStopTransform(cfg);
            if (stopT == null) continue;

            Gizmos.color = Color.green;
            Gizmos.DrawSphere(stopT.position, 0.22f);
            previewPoints.Add(stopT.position);

            if (useIntermediateWaypoints && cfg.intermediateWaypoints != null)
            {
                Gizmos.color = Color.yellow;
                foreach (Transform wp in cfg.intermediateWaypoints)
                {
                    if (wp == null) continue;
                    Gizmos.DrawSphere(wp.position, 0.14f);
                    previewPoints.Add(wp.position);
                }
            }
        }

        if (previewPoints.Count < 2) return;

        Gizmos.color = Color.cyan;
        for (int i = 0; i < previewPoints.Count - 1; i++)
        {
            Gizmos.DrawLine(previewPoints[i], previewPoints[i + 1]);
        }

        if (closedLoop)
        {
            Gizmos.DrawLine(previewPoints[previewPoints.Count - 1], previewPoints[0]);
        }
    }
}