using UnityEngine;
using System.Collections.Generic;

public class PlayerPickup : MonoBehaviour
{
    private List<GameObject> basurasEnRango = new List<GameObject>();

    [Header("Referencias de Carga")]
    public GameObject basuraEnMano = null; // La basura que estamos cargando actualmente
    public Transform puntoMano;           // El objeto PuntoMano que creamos frente al jugador

    [Header("Sonidos")]
    public AudioClip sonidoRecoger;

    private Vector3 escalaOriginalBasura = Vector3.one;
    private bool escalaGuardada = false;

    void Update()
    {
        // Si el jugador está leyendo o a punto de interactuar con un pergamino, ceder la tecla E al pergamino
        if (PergaminoInteractivo.HayPergaminoAbierto
            || PergaminoInteractivo.CerradoEnEsteFrame
            || PergaminoInteractivo.JugadorCercaDePergamino)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (basuraEnMano == null)
            {
                IntentarRecogerBasura();
            }
            else
            {
                SoltarBasura();
            }
        }
    }

    void LateUpdate()
    {
        // Garantiza que la basura en mano siga siempre pegada a la mano del jugador sin retraso ni desfase
        if (basuraEnMano != null)
        {
            Transform objetivoMano = puntoMano != null ? puntoMano : transform;
            if (basuraEnMano.transform.parent != objetivoMano)
            {
                basuraEnMano.transform.SetParent(objetivoMano, true);
            }

            if (puntoMano != null)
            {
                basuraEnMano.transform.localPosition = Vector3.zero;
                basuraEnMano.transform.localRotation = Quaternion.identity;
            }
            else
            {
                basuraEnMano.transform.localPosition = new Vector3(0f, 0.5f, 1.2f);
                basuraEnMano.transform.localRotation = Quaternion.identity;
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Basura"))
        {
            if (!basurasEnRango.Contains(other.gameObject) && basuraEnMano != other.gameObject)
            {
                basurasEnRango.Add(other.gameObject);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Basura"))
        {
            if (basurasEnRango.Contains(other.gameObject))
            {
                basurasEnRango.Remove(other.gameObject);
            }
        }
    }

    void IntentarRecogerBasura()
    {
        basurasEnRango.RemoveAll(item => item == null);

        if (basurasEnRango.Count > 0)
        {
            // Elegimos realmente la basura más cercana al jugador
            GameObject basuraAAtrapar = basurasEnRango[0];
            float menorDist = Vector3.SqrMagnitude(basuraAAtrapar.transform.position - transform.position);
            for (int i = 1; i < basurasEnRango.Count; i++)
            {
                float d = Vector3.SqrMagnitude(basurasEnRango[i].transform.position - transform.position);
                if (d < menorDist)
                {
                    menorDist = d;
                    basuraAAtrapar = basurasEnRango[i];
                }
            }

            basurasEnRango.Remove(basuraAAtrapar);
            basuraEnMano = basuraAAtrapar;
            escalaOriginalBasura = basuraEnMano.transform.lossyScale;
            escalaGuardada = true;

            // 1. Desactivamos físicas e interpolación para que el Rigidbody no retenga la posición del suelo
            Rigidbody rb = basuraEnMano.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.interpolation = RigidbodyInterpolation.None;
                rb.detectCollisions = false;
                rb.isKinematic = true;
            }

            Collider[] cols = basuraEnMano.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                cols[i].enabled = false;
            }

            // 2. Desactivamos temporalmente su script de huida
            TrashFlee flee = basuraEnMano.GetComponent<TrashFlee>();
            if (flee != null) flee.enabled = false;

            // 3. La colocamos en la mano del jugador conservando su tamaño real
            if (puntoMano != null)
            {
                basuraEnMano.transform.SetParent(puntoMano, true);
                basuraEnMano.transform.localPosition = Vector3.zero;
                basuraEnMano.transform.localRotation = Quaternion.identity;
            }
            else
            {
                basuraEnMano.transform.SetParent(transform, true);
                basuraEnMano.transform.localPosition = new Vector3(0f, 0.5f, 1.2f);
                basuraEnMano.transform.localRotation = Quaternion.identity;
            }

            // 4. Sonido al recoger
            if (sonidoRecoger != null) AudioSource.PlayClipAtPoint(sonidoRecoger, transform.position);

            Debug.Log("¡Has levantado la basura! Llévala a su tacho.");
        }
    }

    public void SoltarBasura()
    {
        if (basuraEnMano == null) return;

        // 1. La sacamos de la mano y restauramos su escala original si aplica
        basuraEnMano.transform.SetParent(null, true);
        if (escalaGuardada)
        {
            basuraEnMano.transform.localScale = escalaOriginalBasura;
            escalaGuardada = false;
        }

        // 2. La ponemos un poco delante del jugador y completamente erguida
        basuraEnMano.transform.position = transform.position + transform.forward * 0.65f + Vector3.up * 0.15f;
        Quaternion rotDePie = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        basuraEnMano.transform.rotation = rotDePie;

        // 3. Le devolvemos sus físicas (sin volcarse), sus colliders y su script de huida
        Rigidbody rb = basuraEnMano.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.constraints |= RigidbodyConstraints.FreezeRotation;
            rb.detectCollisions = true;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = basuraEnMano.transform.position;
            rb.rotation = rotDePie;
        }

        Collider[] cols = basuraEnMano.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            cols[i].enabled = true;
        }

        TrashFlee flee = basuraEnMano.GetComponent<TrashFlee>();
        if (flee != null)
        {
            flee.enabled = true;
            flee.AsegurarPosturaDePie();
            flee.ColocarEncimaDelPiso();
        }

        // 4. La mano queda libre
        basuraEnMano = null;

        Debug.Log("Soltaste la basura.");
    }
}
