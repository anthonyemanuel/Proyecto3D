using UnityEngine;

public class TrashFlee : MonoBehaviour
{
    [Header("Configuración de Huida")]
    public float distanciaDeteccion = 3.0f; // A qué distancia empieza a huir
    public float velocidadHuida = 1.55f;    // Velocidad moderada para que no corran demasiado
    public float velocidadGiro = 10.0f;     // Qué tan rápido gira hacia la dirección de huida
    public float radioMaximoZona = 6.5f;    // Distancia máxima desde su punto inicial para que no se vaya a otra zona

    private Transform jugador;
    private Rigidbody rb;
    private Collider miCollider;
    private Vector3 posicionInicial;
    private float alturaAguaMinima = 0.85f;
    private float margenPared = 0.22f;
    private bool alturaAjustada = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        miCollider = GetComponent<Collider>();
        AsegurarPosturaDePie();
    }

    void Start()
    {
        // Limitar valores serializados antiguos de prefabs para que no corran demasiado rápido
        velocidadHuida = Mathf.Min(velocidadHuida, 1.65f);
        distanciaDeteccion = Mathf.Min(distanciaDeteccion, 3.2f);

        GameObject objJugador = GameObject.FindGameObjectWithTag("Player");
        if (objJugador != null)
        {
            jugador = objJugador.transform;
        }

        GameObject objAgua = GameObject.FindGameObjectWithTag("Agua");
        if (objAgua != null)
        {
            alturaAguaMinima = objAgua.transform.position.y;
        }

        if (rb == null) rb = GetComponent<Rigidbody>();
        if (miCollider == null) miCollider = GetComponent<Collider>();

        AsegurarPosturaDePie();
        AjustarColliderYAlturaSobrePiso();
        posicionInicial = transform.position;
    }

    void OnEnable()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (miCollider == null) miCollider = GetComponent<Collider>();
        AsegurarPosturaDePie();
    }

    /// <summary>
    /// Congela las rotaciones físicas del Rigidbody, activa colisión continua y endereza la basurita
    /// para que nunca se vuelque ni atraviese paredes o suelos.
    /// </summary>
    public void AsegurarPosturaDePie()
    {
        Vector3 euler = transform.eulerAngles;
        Quaternion rotDePie = Quaternion.Euler(0f, euler.y, 0f);
        transform.rotation = rotDePie;

        if (rb != null)
        {
            rb.constraints |= RigidbodyConstraints.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            if (!rb.isKinematic)
            {
                rb.angularVelocity = Vector3.zero;
                rb.rotation = rotDePie;
            }
        }
    }

    /// <summary>
    /// Alinea el CapsuleCollider con los pies reales del modelo 3D y coloca la basurita
    /// exactamente encima de la superficie del suelo/plataforma para que no quede atravesada por el piso.
    /// </summary>
    public void AjustarColliderYAlturaSobrePiso()
    {
        Bounds boundsVisuales;
        if (ObtenerBoundsVisuales(out boundsVisuales))
        {
            CapsuleCollider cap = miCollider as CapsuleCollider;
            if (cap != null)
            {
                Vector3 localMin = transform.InverseTransformPoint(boundsVisuales.min);
                Vector3 localMax = transform.InverseTransformPoint(boundsVisuales.max);
                Vector3 localCenter = transform.InverseTransformPoint(boundsVisuales.center);

                float alturaLocal = Mathf.Max(0.4f, Mathf.Abs(localMax.y - localMin.y));
                float anchoLocal = Mathf.Max(Mathf.Abs(localMax.x - localMin.x), Mathf.Abs(localMax.z - localMin.z));
                float radioLocal = Mathf.Clamp(anchoLocal * 0.42f, 0.25f, alturaLocal * 0.48f);

                cap.center = new Vector3(localCenter.x, (localMin.y + localMax.y) * 0.5f, localCenter.z);
                cap.height = Mathf.Max(alturaLocal, radioLocal * 2f);
                cap.radius = radioLocal;
            }
        }

        ColocarEncimaDelPiso();
        alturaAjustada = true;
    }

    public void ColocarEncimaDelPiso()
    {
        // Calcular cuánto hay desde el pivote del objeto hasta el punto más bajo real (pies)
        float distPivoteAPies = 0.25f;
        if (ObtenerBoundsVisuales(out Bounds bVis))
        {
            distPivoteAPies = Mathf.Max(0.05f, transform.position.y - bVis.min.y);
        }
        else if (miCollider != null)
        {
            distPivoteAPies = Mathf.Max(0.05f, transform.position.y - miCollider.bounds.min.y);
        }

        // Buscar la superficie sólida más alta justo debajo de la basurita (plataforma, suelo o agua)
        Vector3 origen = new Vector3(transform.position.x, transform.position.y + 1.8f, transform.position.z);
        RaycastHit[] hits = Physics.RaycastAll(origen, Vector3.down, 6.0f, ~0, QueryTriggerInteraction.Ignore);
        float mejorY = alturaAguaMinima;
        bool encontroPiso = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform.IsChildOf(transform) || c.transform == transform) continue;
            if (c.CompareTag("Player") || c.CompareTag("Basura")) continue;
            if (hits[i].normal.y < 0.5f) continue;

            if (!encontroPiso || hits[i].point.y > mejorY)
            {
                mejorY = hits[i].point.y;
                encontroPiso = true;
            }
        }

        float yObjetivo = mejorY + distPivoteAPies + 0.03f;
        if (transform.position.y < yObjetivo)
        {
            Vector3 nuevaPos = new Vector3(transform.position.x, yObjetivo, transform.position.z);
            transform.position = nuevaPos;
            if (rb != null && !rb.isKinematic)
            {
                rb.position = nuevaPos;
                Vector3 v = rb.linearVelocity;
                if (v.y < 0f) rb.linearVelocity = new Vector3(v.x, 0f, v.z);
            }
        }
    }

    private bool ObtenerBoundsVisuales(out Bounds resultado)
    {
        resultado = new Bounds();
        bool tieneAlguno = false;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
            if (!tieneAlguno)
            {
                resultado = r.bounds;
                tieneAlguno = true;
            }
            else
            {
                resultado.Encapsulate(r.bounds);
            }
        }
        return tieneAlguno;
    }

    void FixedUpdate()
    {
        if (jugador == null || rb == null) return;
        if (rb.isKinematic) return;

        // Revalidar en los primeros instantes por si el rig procedural terminó de escalar
        if (!alturaAjustada)
        {
            AjustarColliderYAlturaSobrePiso();
        }

        // Mantener siempre la postura erguida (solo rotación en el eje Y)
        Quaternion rotActualDePie = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
        if (Quaternion.Angle(rb.rotation, rotActualDePie) > 0.5f)
        {
            rb.MoveRotation(rotActualDePie);
        }

        // Seguridad anti-hundimiento: nunca permitir que caiga debajo de la superficie del agua/suelo
        float distPies = miCollider != null ? Mathf.Max(0.05f, rb.position.y - miCollider.bounds.min.y) : 0.25f;
        float pisoMinY = alturaAguaMinima + distPies + 0.01f;
        if (rb.position.y < pisoMinY)
        {
            Vector3 posCorregida = new Vector3(rb.position.x, pisoMinY, rb.position.z);
            rb.position = posCorregida;
            Vector3 v = rb.linearVelocity;
            if (v.y < 0f) rb.linearVelocity = new Vector3(v.x, 0f, v.z);
        }

        // Medimos la distancia horizontal entre la basura y el jugador
        Vector3 diferencia = rb.position - jugador.position;
        diferencia.y = 0f;
        float distancia = diferencia.magnitude;

        if (distancia < distanciaDeteccion && distancia > 0.001f)
        {
            // No escapar infinitamente lejos de su zona original
            Vector3 desdeInicio = rb.position - posicionInicial;
            desdeInicio.y = 0f;

            Vector3 direccionHuida = diferencia / distancia;
            if (desdeInicio.magnitude > radioMaximoZona)
            {
                // Si llegó al límite de su zona, solo permitir movimiento tangencial o de regreso a la zona
                Vector3 haciaInicio = (-desdeInicio).normalized;
                if (Vector3.Dot(direccionHuida, haciaInicio) < 0f)
                {
                    direccionHuida = Vector3.ProjectOnPlane(direccionHuida, -haciaInicio);
                    direccionHuida.y = 0f;
                    if (direccionHuida.sqrMagnitude < 0.01f) return;
                    direccionHuida.Normalize();
                }
            }

            float paso = velocidadHuida * Time.fixedDeltaTime;
            float radioCuerpo = ObtenerRadioColisionMundo();
            Vector3 centroCast = miCollider != null ? miCollider.bounds.center : (rb.position + Vector3.up * 0.35f);

            // Verificar si hay una pared, columna u obstáculo sólido delante antes de moverse
            Vector3 dirFinal = direccionHuida;
            if (HayObstaculoEnDireccion(centroCast, radioCuerpo, dirFinal, paso + margenPared, out RaycastHit hitPared))
            {
                // Intentar deslizarse suavemente a lo largo de la pared sin atravesarla
                Vector3 tangente = Vector3.ProjectOnPlane(direccionHuida, hitPared.normal);
                tangente.y = 0f;
                if (tangente.sqrMagnitude > 0.01f)
                {
                    tangente.Normalize();
                    if (!HayObstaculoEnDireccion(centroCast, radioCuerpo, tangente, paso + margenPared, out _))
                    {
                        dirFinal = tangente;
                    }
                    else
                    {
                        // Acorralada en una esquina: detenerse limpiamente contra la pared
                        rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                        return;
                    }
                }
                else
                {
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                    return;
                }
            }

            Vector3 nuevaPosicion = rb.position + dirFinal * paso;
            rb.MovePosition(nuevaPosicion);

            // Girar suavemente hacia la dirección real de movimiento, siempre de pie
            Quaternion rotObjetivo = Quaternion.LookRotation(dirFinal, Vector3.up);
            rb.MoveRotation(Quaternion.Slerp(rotActualDePie, rotObjetivo, Time.fixedDeltaTime * velocidadGiro));
        }
    }

    private float ObtenerRadioColisionMundo()
    {
        if (miCollider != null)
        {
            Vector3 ext = miCollider.bounds.extents;
            return Mathf.Clamp(Mathf.Max(ext.x, ext.z) * 0.9f, 0.16f, 0.45f);
        }
        return 0.22f;
    }

    private bool HayObstaculoEnDireccion(Vector3 origen, float radio, Vector3 direccion, float distancia, out RaycastHit mejorHit)
    {
        mejorHit = default;
        RaycastHit[] hits = Physics.SphereCastAll(origen, radio, direccion, distancia, ~0, QueryTriggerInteraction.Ignore);
        float menorDist = float.MaxValue;
        bool bloqueo = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.CompareTag("Player") || c.CompareTag("Agua") || c.CompareTag("Basura")) continue;

            // Ignorar superficies planas del suelo que estamos pisando; bloquear paredes/columnas/obstáculos verticales
            if (hits[i].normal.y > 0.65f) continue;

            if (hits[i].distance < menorDist)
            {
                menorDist = hits[i].distance;
                mejorHit = hits[i];
                bloqueo = true;
            }
        }
        return bloqueo;
    }
}
