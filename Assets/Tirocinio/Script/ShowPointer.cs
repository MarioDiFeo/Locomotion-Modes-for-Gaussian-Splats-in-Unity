using System;
using UnityEngine;

public class ShowPointer : MonoBehaviour
{
    [Tooltip("True = Lascia gli indicatori invariati , False = Nasconde gli indicatori")]
    [Header("Indicatori")]
    public bool show = false;
    private bool prec;
    void Start()
    {
        prec = show;
        Visible();
    }

    // Update is called once per frame
    void Update()
    {
        // Solo al cambio stato aggiorna se sono visibili o meno (show viene modificato al cambio modalità di movimento)
        if (show != prec) { 
            Visible();
            prec = show;
        }
    }
    private void Visible() {

        for (int i = 0; i< this.transform.childCount; i++) 
        {
            GameObject t = this.transform.GetChild(i).gameObject;
            t.transform.GetChild(0).gameObject.SetActive(show);
        }
    }
}
