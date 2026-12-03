using UnityEngine;

public class TrashFlee : MonoBehaviour
{
    [Header("Configuración de Huida")]
    public float distanciaDeteccion = 4.0f; // A qué distancia empieza a huir
    public float velocidadHuida = 3.5f;     // Qué tan rápido corre del jugador
    public float velocidadGiro = 10.0f;     // Qué tan rápido gira hacia la dirección de huida

    private Transform jugador;
    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        AsegurarPosturaDePie();
    }

    void Start()
    {
        // Buscamos al jugador automáticamente por su Tag
        GameObject objJugador = GameObject.FindGameObjectWithTag("Player");
        if (objJugador != null)
        {
            jugador = objJugador.transform;
        }

        if (rb == null) rb = GetComponent<Rigidbody>();
        AsegurarPosturaDePie();
    }

    void OnEnable()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        AsegurarPosturaDePie();
    }

    /// <summary>
    /// Congela las rotaciones físicas del Rigidbody y endereza la basurita para que
    /// jamás se vuelque ni ruede de costado al correr o caer al suelo.
    /// </summary>
    public void AsegurarPosturaDePie()
    {
        Vector3 euler = transform.eulerAngles;
        Quaternion rotDePie = Quaternion.Euler(0f, euler.y, 0f);
        transform.rotation = rotDePie;

        if (rb != null)
        {
            rb.constraints |= RigidbodyConstraints.FreezeRotation;
            if (!rb.isKinematic)
            {
                rb.angularVelocity = Vector3.zero;
                rb.rotation = rotDePie;
            }
        }
    }

    void FixedUpdate()
    {
        // Si no hay jugador, o si el Rigidbody no existe, no hacemos nada
        if (jugador == null || rb == null) return;

        // Si la basura está siendo sostenida (isKinematic está activado al levantarla), no huye
        if (rb.isKinematic) return;

        // Mantener siempre la postura erguida (solo rotación en el eje Y)
        Quaternion rotActualDePie = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
        if (Quaternion.Angle(rb.rotation, rotActualDePie) > 0.5f)
        {
            rb.MoveRotation(rotActualDePie);
        }

        // Medimos la distancia horizontal entre la basura y el jugador
        Vector3 diferencia = rb.position - jugador.position;
        diferencia.y = 0f;
        float distancia = diferencia.magnitude;

        if (distancia < distanciaDeteccion && distancia > 0.001f)
        {
            // Dirección horizontal normalizada opuesta al jugador
            Vector3 direccionHuida = diferencia / distancia;

            // Movemos la basura usando el Rigidbody en FixedUpdate para respetar colisiones sin volcarse
            Vector3 nuevaPosicion = rb.position + direccionHuida * velocidadHuida * Time.fixedDeltaTime;
            rb.MovePosition(nuevaPosicion);

            // Giramos suavemente para que corra mirando hacia adelante y completamente de pie
            Quaternion rotObjetivo = Quaternion.LookRotation(direccionHuida, Vector3.up);
            rb.MoveRotation(Quaternion.Slerp(rotActualDePie, rotObjetivo, Time.fixedDeltaTime * velocidadGiro));
        }
    }
}
