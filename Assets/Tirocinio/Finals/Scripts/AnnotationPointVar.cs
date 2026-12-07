using UnityEngine;
using TMPro;
using System;
using UnityEngine.UI;
using System.ComponentModel.Design;

public class AnnotationPointVar : MonoBehaviour
{ 
    //Gestione parametri tramite inspector
    [Header("Dati Annotazione")]
    public int id;
    public string title;
    [TextArea(3, 5)]
    public string description;
    
    // Scala predefinita per ridimensionamento abbastanza regolare
    [Header("Immpostazioni Visualizzazione")]
    public float baseScale = 0.005f; 
   
    // Riferimenti agli object che compongono la nota
    [Header("Riferimenti UI")]
    public TextMeshProUGUI idText;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI descriptionText;
    public GameObject detailsPanel;
    
    //Icona annotazione
    public Image annotationMarker;
    public Color hoverColor;
    public Color highlightColor;

    // Punto di "teletrasposrto" dopo il click sulla nota.
    [Header ("Teletrasporto ad annotazione")]
    [Tooltip("Oggetto che funge da punto di teletrasporto, compreso di rotazione")]
    public Transform cameraTarget;
  
   
    // Variabili per tracciare lo stato
    private bool isHovered = false;
    private bool isLocked = false;
    // Colore di base
    private Color normalColor;
    //rende visibile ad annotationRaycaster IsLocked
    public bool IsLocked => isLocked;

    void Start()
    {   //inizializzazione tramite i parametri inspector
        idText.text = id.ToString();
        
        titleText.text = title;

        normalColor = annotationMarker.color;
        // rende visibile il campo descrizione solo se visibile
        if (string.IsNullOrWhiteSpace(description))
        {
            descriptionText.gameObject.SetActive(false);
        }
        else
        {
            descriptionText.gameObject.SetActive(true);
            descriptionText.text = description;
        }
        // Inizializza lo stato
        UpdateVisibility();
        if (cameraTarget != null) 
        {
            cameraTarget.GetChild(0).gameObject.SetActive(false);
        }
    }

    void Update()
    { 
        //ruota il canvas per angolarlo correttamente verso la camera
        transform.LookAt(transform.position + Camera.main.transform.rotation * Vector3.forward, Camera.main.transform.rotation * Vector3.up);
        
        // modifica la scala del canvas per mantenere la dimensione uguale
        float distance = Vector3.Distance(Camera.main.transform.position, transform.position);
        transform.localScale = Vector3.one * (distance * baseScale);
    
        }

    public void SetHoverState(bool hovering)
    {
        isHovered = hovering;
        UpdateVisibility();
    }

    // Metodo chiamato quando si clicca sul marker
    public void ToggleLock()
    {
        isLocked = !isLocked;
        UpdateVisibility();
    }

    // Aggiorna l'attivazione del pannello in base agli stati
    private void UpdateVisibility()
    {
        // Il pannello è visibile se hoverato o se bloccato col click
        detailsPanel.SetActive(isHovered || isLocked);

        // cambio colore marker se è stato premuto o hoverato
        
        if (isHovered||isLocked)
        {   
            if (isHovered)
            {
                annotationMarker.color = hoverColor;
            }
            else
                annotationMarker.color = highlightColor;
        }
        else
        {
            annotationMarker.color = normalColor;
        }
    }
    public void SetLockState(bool locked)
    {
        if (isLocked == locked) return;
        isLocked = locked;
        UpdateVisibility();
    }
}