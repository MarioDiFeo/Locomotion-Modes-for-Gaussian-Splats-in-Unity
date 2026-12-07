using StarterAssets;
using UnityEngine;
using UnityEngine.UI;

public class UIScript : MonoBehaviour
{
    public Color highlight = new Color (4f , 162f, 255f, 255f);
    public Color disabilitated = new Color (154f,0,0, 150f);
    public Color abilitated = new Color(51f,213f,51f, 255f);
    private bool mod1 = false;
    private bool mod2 = false;
    private bool mod3 = false;

    private bool mod5 = false;
    private bool presp = false; //true = prima persona, false = terza persona.
    private GameObject m1;
    private GameObject m2;
    private GameObject m3;
    private GameObject m5;
    private GameObject presp1;
    private GameObject presp3;
    private Color normal1;
    private Color normal2;
    private Color normal3;

    private Color normal5;
    private MovementInputs _input;

    private bool scope = true;
    

    // Update is called once per frame

    private void Awake()
    {
        m1 = transform.GetChild(1).gameObject.transform.GetChild(0).gameObject;
       // normal1 = m1.GetComponent<Image>().color;
        m2 = transform.GetChild(1).gameObject.transform.GetChild(1).gameObject;
      //  normal2 = m2.GetComponent<Image>().color;
        m3 = transform.GetChild(1).gameObject.transform.GetChild(2).gameObject;
        //   normal3 = m3.GetComponent<Image>().color;
        m5 = transform.GetChild(1).gameObject.transform.GetChild(4).gameObject;

        normal1 = normal2 = normal3 = normal5= abilitated;
        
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
        ResetAll();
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
    public void SwapMod5()
    {

        ResetAll();
        mod5 = true;
        m5.GetComponent<Image>().color = highlight;
        transform.GetChild(0).gameObject.SetActive(false);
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
    public void SetUp(int mode) 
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
            case 3:
                SwapMod5();
                break;
            default:
                ResetAll();
                break;
        }
    }

    public void ResetAll() {
        m1.GetComponent<Image>().color = normal1;
        mod1 = false;
        m2.GetComponent<Image>().color = normal2;
        mod2 = false;
        m3.GetComponent<Image>().color = normal3;
        mod3 = false;
        m5.GetComponent<Image>().color = normal5;
        mod5 = false;
        transform.GetChild(0).gameObject.SetActive(true);
    }

    public void SetDisableds(bool act1, bool act2, bool act3, bool act4, bool act5) 
    {

        if (!act1)
        {
            m1.GetComponent<Image>().color = disabilitated;
            normal1 = disabilitated;
        }
       /* else
        {
            m1.GetComponent<Image>().color = abilitated;
            normal1 = abilitated;
        }*/
        if (!act2)
        {
            m2.GetComponent<Image>().color = disabilitated;
            normal2 = disabilitated;
        }/*
        else
        {
            m2.GetComponent<Image>().color = abilitated;
            normal2 = abilitated;
        }*/
        if (!act3)
        {
            m3.GetComponent<Image>().color = disabilitated;
            normal3 = disabilitated;
        }/*
        else
        {
            m3.GetComponent<Image>().color = abilitated;
            normal3 = abilitated;
        }*/
        if (!act4)
        {
            presp1.GetComponent<Image>().color = disabilitated;
            presp3.GetComponent<Image>().color = disabilitated;
        }/*
        else 
        {
            presp1.GetComponent<Image>().color = abilitated;
            presp3.GetComponent<Image>().color = abilitated;
        }*/
        if (!act5)
        {
            presp1.GetComponent<Image>().color = disabilitated;
            presp3.GetComponent<Image>().color = disabilitated;
        }
    }


}
