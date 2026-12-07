using StarterAssets;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Node : MonoBehaviour
{
    [Header("Lista nodi adiacenti")]
    [Tooltip("Lista di nodi a cui questo nodo è collegato direttamente.")]
    public List<Node> neighbors = new List<Node>();

    [Header("Opzioni Nodo")]
    [Tooltip("Rende visibile il singolo nodo se attivo")]
    public bool gizmos = false;
    public bool rotazione = false;

    [HideInInspector] public bool abitato = false;

    [Header("Animazione Nodo")]
    [Tooltip("Velocità di rotazione in gradi al secondo")]
    public float RotationSpeed = 220f;
    [Tooltip("Altezza di sollevamento del figlio in metri")]
    public float altezza = 0.5f;
    [Tooltip("Velocità di salita e discesa del figlio (m/s)")]
    public float velocitaAlzata = 2f;

    public bool IsLifting { get; private set; }

    private bool prec = false;
    private GameObject figlio;
    private Vector3 posizioneIniziale;
    private Quaternion rotazioneIniziale;

    private Coroutine arrowMovement;
    private Coroutine heightMovement;

    private void Awake()
    {
        if (transform.childCount > 0)
        {
            figlio = transform.GetChild(0).gameObject;
            posizioneIniziale = figlio.transform.localPosition;
            rotazioneIniziale = figlio.transform.localRotation;
            figlio.SetActive(gizmos);
        }
    }

    private void Start()
    {
        if (abitato)
        {
            ApplyAbitatoState(true);
        }
    }

    private void Update()
    {
        // Mantiene funzionante anche il toggle manuale dalla spunta nell'Inspector
        if (abitato != prec)
        {
            ApplyAbitatoState(abitato);
        }
    }

    
    /// Imposta lo stato del nodo e avvia immediatamente l'animazione nello stesso frame.
    
    public void SetAbitato(bool nuovoStato)
    {
        abitato = nuovoStato;
        if (abitato != prec)
        {
            ApplyAbitatoState(abitato);
        }
    }

    private void ApplyAbitatoState(bool stato)
    {
        prec = stato;
        StopCurrentMovement();

        if (figlio == null || !isActiveAndEnabled) return;

        if (stato)
        {
            IsLifting = true;
            arrowMovement = StartCoroutine(Ruota());
            heightMovement = StartCoroutine(Alza());
        }
        else
        {
            heightMovement = StartCoroutine(Abbassa());
        }
    }

    private void SetInvs()
    {
        if (transform.childCount > 0)
        {
            transform.GetChild(0).gameObject.SetActive(gizmos);
        }
    }

    private IEnumerator Ruota()
    {
        while (abitato)
        {
            figlio.transform.Rotate(Vector3.right * RotationSpeed * Time.deltaTime);
            yield return null;
        }
    }

    private IEnumerator Alza()
    {
        Vector3 startPos = figlio.transform.localPosition;
        Vector3 targetPos = posizioneIniziale + Vector3.up * altezza;
        float distanza = Vector3.Distance(startPos, targetPos);
        float durata = distanza / Mathf.Max(velocitaAlzata, 0.01f);
        float elapsed = 0f;

        while (elapsed < durata)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / durata));
            figlio.transform.localPosition = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }

        figlio.transform.localPosition = targetPos;
        IsLifting = false;
        heightMovement = null;
    }

    private IEnumerator Abbassa()
    {
        Vector3 startPos = figlio.transform.localPosition;
        Quaternion startRot = figlio.transform.localRotation;
        float distanza = Vector3.Distance(startPos, posizioneIniziale);
        float durata = Mathf.Max(distanza / Mathf.Max(velocitaAlzata, 0.01f), 0.15f);
        float elapsed = 0f;

        while (elapsed < durata)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / durata));
            figlio.transform.localPosition = Vector3.Lerp(startPos, posizioneIniziale, t);
            figlio.transform.localRotation = Quaternion.Slerp(startRot, rotazioneIniziale, t);
            yield return null;
        }

        figlio.transform.localPosition = posizioneIniziale;
        figlio.transform.localRotation = rotazioneIniziale;
        heightMovement = null;
    }

    public void StopCurrentMovement()
    {
        IsLifting = false;

        if (arrowMovement != null)
        {
            StopCoroutine(arrowMovement);
            arrowMovement = null;
        }

        if (heightMovement != null)
        {
            StopCoroutine(heightMovement);
            heightMovement = null;
        }
    }
}