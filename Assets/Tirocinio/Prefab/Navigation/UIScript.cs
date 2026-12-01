using UnityEngine;
using UnityEngine.UI;

public class UIScript : MonoBehaviour
{
    public Color highlight = Color.yellow;
    private bool mod1 = false;
    private bool mod2 = false;
    private bool mod3 = false;
    private bool presp = false; //true = prima persona, false = terza persona.
    private GameObject m1;
    private GameObject m2;
    private GameObject m3;
    private GameObject presp1;
    private GameObject presp3;
    private Color normal1;
    private Color normal2;
    private Color normal3;

    // Update is called once per frame

    private void Awake()
    {
        m1 = transform.GetChild(1).gameObject.transform.GetChild(0).gameObject;
        normal1 = m1.GetComponent<Image>().color;
        m2 = transform.GetChild(1).gameObject.transform.GetChild(1).gameObject;
        normal2 = m2.GetComponent<Image>().color;
        m3 = transform.GetChild(1).gameObject.transform.GetChild(2).gameObject;
        normal3 = m3.GetComponent<Image>().color;
        
        presp1 = transform.GetChild(1).gameObject.transform.GetChild(3).gameObject.transform.GetChild(2).gameObject; 
        presp3 = transform.GetChild(1).gameObject.transform.GetChild(3).gameObject.transform.GetChild(1).gameObject;
        if (presp1 == null)
        {
            Debug.Log($" presp 1 null");
        }
        if (presp3 == null)
        { Debug.Log($"presp 3 null"); }
        presp1.GetComponent<Image>().color = highlight;

        presp3.GetComponent<Image>().color = highlight;
    }
    public void SwapMod1() { 
        
        ResetAll();
        mod1 = true;
        m1.GetComponent<Image>().color = highlight;
        

    }
    public void SwapMod2() {

        ResetAll();
        mod2 = true;
        m2.GetComponent<Image>().color = highlight;
        
    }
    public void SwapMod3() {

        ResetAll();
        mod3 = true;
        m3.GetComponent<Image>().color = highlight;

    }
    public void SetPresp(bool mode) 
    {   // disattiva terza persona e attiva prima 
        if (mode) {
            Debug.Log($" disattiva terza persona e attiva prima, mode = true");
            presp3.SetActive(false);
            presp1.SetActive(true);
        }
        // disattiva prima persona e attiva terza
        else
        {
            Debug.Log($" disattiva prima persona e attiva terza, mode = false");
            presp1.SetActive(false);
            presp3.SetActive(true);
        }
        presp = mode;
    }
    public void SwapPresp() {
        if (presp)
        {
            presp1.SetActive(false);
            presp3.SetActive(true);
            presp = false;
        }
        else 
        {
            presp3.SetActive(false);
            presp1.SetActive(true);
            presp = true;
        }
    
    }
    public void setUp(int mode) 
    {
        switch (mode)
        {
            case 0:
                SwapMod1();
                break;
            case 1:
                SwapMod2();
                break;
            case 2:
                SwapMod3();
                break;
            default:
                ResetAll();
                break;
        }
    }

    private void ResetAll() {
        m1.GetComponent<Image>().color = normal1;
        mod1 = false;
        m2.GetComponent<Image>().color = normal2;
        mod2 = false;
        m3.GetComponent<Image>().color = normal3;
        mod3 = false;
    }



}
