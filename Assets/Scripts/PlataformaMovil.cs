using UnityEngine;

/// <summary>
/// Mueve una plataforma entre puntoA y puntoB antes del PlayerController (DefaultExecutionOrder -20)
/// exponiendo su desplazamiento exacto por frame para que el jugador jamás la atraviese ni se resbale.
/// </summary>
[DefaultExecutionOrder(-20)]
public class PlataformaMovil : MonoBehaviour
{
    [Header("Configuración de Movimiento")]
    public Transform puntoA;
    public Transform puntoB;
    public float velocidad = 3f;
    public float tiempoEspera = 1f;

    public Vector3 DeltaMovimiento { get; private set; }

    private Transform destinoActual;
    private float temporizadorEspera;
    private bool estaEsperando = false;

    void Start()
    {
        destinoActual = puntoB;
        DeltaMovimiento = Vector3.zero;

        if (puntoA == null)
        {
            GameObject tempGO = new GameObject(gameObject.name + "_PuntoA");
            tempGO.transform.position = transform.position;
            puntoA = tempGO.transform;
        }
    }

    void Update()
    {
        DeltaMovimiento = Vector3.zero;
        if (puntoA == null || puntoB == null) return;

        if (estaEsperando)
        {
            temporizadorEspera += Mathf.Min(Time.deltaTime, 0.04f);
            if (temporizadorEspera >= tiempoEspera)
            {
                estaEsperando = false;
                temporizadorEspera = 0f;
            }
            return;
        }

        float dt = Mathf.Min(Time.deltaTime, 0.04f);
        Vector3 posAnterior = transform.position;
        Vector3 nuevaPos = Vector3.MoveTowards(posAnterior, destinoActual.position, velocidad * dt);
        transform.position = nuevaPos;
        DeltaMovimiento = nuevaPos - posAnterior;

        // Sincronizar collider de la plataforma inmediatamente antes de que PlayerController ejecute Move()
        if (DeltaMovimiento.sqrMagnitude > 1e-10f)
        {
            Physics.SyncTransforms();
        }

        if (Vector3.Distance(nuevaPos, destinoActual.position) < 0.05f)
        {
            destinoActual = (destinoActual == puntoA) ? puntoB : puntoA;
            estaEsperando = true;
        }
    }
}
