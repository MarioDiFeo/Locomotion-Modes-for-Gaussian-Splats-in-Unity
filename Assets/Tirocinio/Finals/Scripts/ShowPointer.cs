using UnityEngine;

public class ShowPointer : MonoBehaviour
{
    [Tooltip("True = Mostra gli indicatori, False = Nasconde gli indicatori")]
    [Header("Indicatori")]
    public bool show = false;
    private bool prec;

    private void Start()
    {
        prec = show;
        Visible();
    }

    private void Update()
    {
        if (show != prec)
        {
            prec = show;
            Visible();
        }
    }

    private void Visible()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform node = transform.GetChild(i);
            if (node.childCount > 0)
            {
                node.GetChild(0).gameObject.SetActive(show);
            }
        }
    }

    public void ShowPoints(bool val)
    {
        show = val;
        prec = val;
        Visible();
    }

    public void Hide()
    {
        ShowPoints(false);
    }
}