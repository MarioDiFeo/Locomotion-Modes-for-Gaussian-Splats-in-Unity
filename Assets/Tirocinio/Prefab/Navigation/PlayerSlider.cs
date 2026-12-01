using UnityEngine;

public class PlayerRailMovement : MonoBehaviour
{
    public Node currentNode;     // Il nodo in cui si trova il player all'inizio
    public float moveSpeed = 5f; // Velocità di scivolamento

    private Node targetNode;
    private bool isMoving = false;

    void Start()
    {
        // Allinea il player al nodo iniziale all'avvio
        if (currentNode != null)
        {
            transform.position = currentNode.transform.position;
        }
    }

    void Update()
    {
        if (isMoving)
        {
            MoveTowardsTarget();
        }
        else
        {
            HandleInput();
        }
    }

    void HandleInput()
    {
        // Nota: Se stai usando l'Input System nuovo, sostituisci queste righe
        // leggendo il Vector2 dalla tua InputAction (es: Vector2 moveInput = moveAction.ReadValue<Vector2>();)
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        Vector3 inputDir = new Vector3(h, 0, v).normalized;

        if (inputDir.magnitude > 0.1f)
        {
            targetNode = GetBestNodeForDirection(inputDir);

            if (targetNode != null)
            {
                isMoving = true;
            }
        }
    }

    Node GetBestNodeForDirection(Vector3 inputDir)
    {
        Node bestNode = null;

        // Soglia minima: 0.5 significa che la direzione del nodo deve essere 
        // almeno a 45 gradi rispetto all'input. Evita che premendo "Avanti" 
        // il player vada "A destra" se non ci sono nodi davanti.
        float highestDot = 0.5f;

        foreach (Node neighbor in currentNode.neighbors)
        {
            // Calcola la direzione dal nodo attuale verso il vicino
            Vector3 dirToNeighbor = (neighbor.transform.position - currentNode.transform.position).normalized;

            // Il Dot Product restituisce 1 se le direzioni sono identiche, -1 se opposte.
            float dot = Vector3.Dot(inputDir, dirToNeighbor);

            if (dot > highestDot)
            {
                highestDot = dot;
                bestNode = neighbor;
            }
        }

        return bestNode;
    }

    void MoveTowardsTarget()
    {
        // Interpolazione fluida verso il target
        transform.position = Vector3.MoveTowards(transform.position, targetNode.transform.position, moveSpeed * Time.deltaTime);

        // Controlla se siamo arrivati (usando una piccolissima tolleranza per i float)
        if (Vector3.Distance(transform.position, targetNode.transform.position) < 0.01f)
        {
            transform.position = targetNode.transform.position;
            currentNode = targetNode; // Il target diventa il nuovo nodo di partenza
            isMoving = false;
        }
    }
}