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
    private float offsetPivoteAPies = 0.35f;
    private bool alturaAjustada = false;
    private bool reajusteInicialPendiente = true;
    private bool nacioSobrePlataforma = false;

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
        reajusteInicialPendiente = true;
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
    /// Calcula los bounds reales de la malla 3D (incluso fuera de cámara), alinea el CapsuleCollider
    /// exactamente con los pies visibles y coloca la basurita apoyada sobre la superficie superior de la plataforma.
    /// </summary>
    public void AjustarColliderYAlturaSobrePiso()
    {
        // Asegurar que los rigs procedurales de las basuras actualicen bounds aunque inicien lejos de cámara
        ProceduralBodyRig[] rigs = GetComponentsInChildren<ProceduralBodyRig>(true);
        for (int i = 0; i < rigs.Length; i++)
        {
            if (rigs[i] != null && rigs[i].RendererActivo != null)
            {
                rigs[i].RendererActivo.updateWhenOffscreen = true;
            }
        }

        if (ObtenerBoundsVisualesExactos(out Bounds boundsVisuales))
        {
            // Distancia real en metros mundo desde transform.position.y hasta la planta de los pies del modelo 3D
            offsetPivoteAPies = Mathf.Max(0.04f, transform.position.y - boundsVisuales.min.y);

            CapsuleCollider cap = miCollider as CapsuleCollider;
            if (cap != null)
            {
                // Transformar los 8 vértices de boundsVisuales al espacio local del CapsuleCollider
                Vector3 cMin = boundsVisuales.min;
                Vector3 cMax = boundsVisuales.max;
                Vector3 lMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 lMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 cornerW = new Vector3(
                        ix == 0 ? cMin.x : cMax.x,
                        iy == 0 ? cMin.y : cMax.y,
                        iz == 0 ? cMin.z : cMax.z
                    );
                    Vector3 cornerL = transform.InverseTransformPoint(cornerW);
                    lMin = Vector3.Min(lMin, cornerL);
                    lMax = Vector3.Max(lMax, cornerL);
                }

                float alturaLocal = Mathf.Max(0.4f, lMax.y - lMin.y);
                float anchoLocal = Mathf.Max(lMax.x - lMin.x, lMax.z - lMin.z);
                float radioLocal = Mathf.Clamp(anchoLocal * 0.42f, 0.25f, alturaLocal * 0.48f);

                cap.center = new Vector3(
                    (lMin.x + lMax.x) * 0.5f,
                    (lMin.y + lMax.y) * 0.5f,
                    (lMin.z + lMax.z) * 0.5f
                );
                cap.height = Mathf.Max(alturaLocal, radioLocal * 2f);
                cap.radius = radioLocal;
            }
        }

        Physics.SyncTransforms();
        ColocarEncimaDelPiso(forzarPosicionExacta: true);
        alturaAjustada = true;
    }

    /// <summary>
    /// Devuelve la basura de forma segura a su plataforma de origen (ej. si el jugador cae al ácido cargándola).
    /// </summary>
    public void RegresarAPosicionInicial()
    {
        transform.position = posicionInicial;
        if (rb != null)
        {
            rb.position = posicionInicial;
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
        ColocarEncimaDelPiso(forzarPosicionExacta: true);
    }

    public void ColocarEncimaDelPiso(bool forzarPosicionExacta = false)
    {
        if (ObtenerBoundsVisualesExactos(out Bounds bVis))
        {
            offsetPivoteAPies = Mathf.Max(0.04f, transform.position.y - bVis.min.y);
        }

        bool sobrePlataforma;
        float mejorY = ObtenerAlturaSuperficieBajo(transform.position, out sobrePlataforma);
        if (forzarPosicionExacta)
        {
            nacioSobrePlataforma = sobrePlataforma;
        }

        float yObjetivo = mejorY + offsetPivoteAPies + 0.02f;
        if (forzarPosicionExacta || transform.position.y < yObjetivo)
        {
            Vector3 nuevaPos = new Vector3(transform.position.x, yObjetivo, transform.position.z);
            transform.position = nuevaPos;
            if (rb != null && !rb.isKinematic)
            {
                rb.position = nuevaPos;
                Vector3 v = rb.linearVelocity;
                if (forzarPosicionExacta || v.y < 0f)
                {
                    rb.linearVelocity = new Vector3(v.x, 0f, v.z);
                }
            }
            Physics.SyncTransforms();
        }
    }

    /// <summary>
    /// Encuentra la altura Y exacta de la superficie sólida (plataforma o suelo) directamente bajo una posición XZ.
    /// </summary>
    private float ObtenerAlturaSuperficieBajo(Vector3 posRef, out bool esPlataformaSobreAgua)
    {
        esPlataformaSobreAgua = false;
        float mejorY = alturaAguaMinima;
        bool encontro = false;

        // Probar centro y 4 puntos muy cercanos para nunca perder el borde de una plataforma
        Vector2[] offsets = new Vector2[]
        {
            Vector2.zero,
            new Vector2(0.12f, 0f),
            new Vector2(-0.12f, 0f),
            new Vector2(0f, 0.12f),
            new Vector2(0f, -0.12f)
        };

        float yInicioRay = Mathf.Max(posRef.y + 2.2f, alturaAguaMinima + 3.0f);
        float maxYPermitida = posRef.y + 1.35f;

        for (int k = 0; k < offsets.Length; k++)
        {
            Vector3 origen = new Vector3(posRef.x + offsets[k].x, yInicioRay, posRef.z + offsets[k].y);
            RaycastHit[] hits = Physics.RaycastAll(origen, Vector3.down, 8.0f, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.isTrigger) continue;
                if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
                if (c.CompareTag("Player") || c.CompareTag("Basura")) continue;
                if (hits[i].normal.y < 0.6f) continue;
                if (hits[i].point.y > maxYPermitida) continue;

                // Ignorar tachos y barreras energéticas como "piso"
                if (c.GetComponentInParent<BinController>() != null) continue;
                if (c.GetComponentInParent<BarreraFaseSlime>() != null) continue;

                if (!encontro || hits[i].point.y > mejorY)
                {
                    mejorY = hits[i].point.y;
                    encontro = true;
                    esPlataformaSobreAgua = !c.CompareTag("Agua") && mejorY > alturaAguaMinima + 0.04f;
                }
            }

            if (k == 0 && esPlataformaSobreAgua) break;
        }

        return mejorY;
    }

    /// <summary>
    /// Calcula el Bounding Box exacto en espacio mundo a partir de las mallas reales de los hijos
    /// (funciona con precisión milimétrica incluso en el frame 0 cuando la basura está fuera de cámara).
    /// </summary>
    private bool ObtenerBoundsVisualesExactos(out Bounds resultado)
    {
        resultado = new Bounds();
        bool tieneAlguno = false;

        // 1. Preferir mallas de los hijos con ProceduralBodyRig (CajaMonstruo, BotellaMonstruo, ManzanaMonstruo)
        ProceduralBodyRig[] rigs = GetComponentsInChildren<ProceduralBodyRig>(true);
        for (int i = 0; i < rigs.Length; i++)
        {
            if (rigs[i] == null) continue;
            MeshFilter mf = rigs[i].GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                EncapsularMeshEnMundo(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref resultado, ref tieneAlguno);
            }
        }

        if (tieneAlguno) return true;

        // 2. Respaldo: cualquier MeshFilter con MeshRenderer habilitado
        MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(false);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;
            EncapsularMeshEnMundo(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref resultado, ref tieneAlguno);
        }

        if (tieneAlguno) return true;

        // 3. Último respaldo: renderers activos no-partícula
        Renderer[] renderers = GetComponentsInChildren<Renderer>(false);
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

    private static void EncapsularMeshEnMundo(Bounds localBounds, Matrix4x4 localToWorld, ref Bounds destino, ref bool inicializado)
    {
        Vector3 min = localBounds.min;
        Vector3 max = localBounds.max;
        for (int ix = 0; ix < 2; ix++)
        for (int iy = 0; iy < 2; iy++)
        for (int iz = 0; iz < 2; iz++)
        {
            Vector3 pLocal = new Vector3(
                ix == 0 ? min.x : max.x,
                iy == 0 ? min.y : max.y,
                iz == 0 ? min.z : max.z
            );
            Vector3 pWorld = localToWorld.MultiplyPoint3x4(pLocal);
            if (!inicializado)
            {
                destino = new Bounds(pWorld, Vector3.zero);
                inicializado = true;
            }
            else
            {
                destino.Encapsulate(pWorld);
            }
        }
    }

    void FixedUpdate()
    {
        if (jugador == null || rb == null) return;
        if (rb.isKinematic) return;

        // Revalidar en el primer tick físico tras el Start() de todos los scripts y plataformas
        if (!alturaAjustada || reajusteInicialPendiente)
        {
            AjustarColliderYAlturaSobrePiso();
            posicionInicial = rb.position;
            reajusteInicialPendiente = false;
        }

        // Mantener siempre la postura erguida (solo rotación en el eje Y)
        Quaternion rotActualDePie = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
        if (Quaternion.Angle(rb.rotation, rotActualDePie) > 0.5f)
        {
            rb.MoveRotation(rotActualDePie);
        }

        // Seguridad anti-traspaso de plataformas: mantener siempre los pies apoyados ENCIMA de la plataforma real bajo la basura
        float superficieActualY = ObtenerAlturaSuperficieBajo(rb.position, out _);
        float pisoMinY = superficieActualY + offsetPivoteAPies + 0.015f;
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

            // Si nació sobre una plataforma segura, evitar que al huir se tire al agua o se quede a medio borde traspasada
            if (nacioSobrePlataforma)
            {
                Vector3 puntoAdelante = rb.position + dirFinal * (paso + 0.32f);
                ObtenerAlturaSuperficieBajo(puntoAdelante, out bool sigueEnPlataforma);
                if (!sigueEnPlataforma)
                {
                    // Intentar bordear lateralmente sobre la plataforma
                    Vector3 izq = new Vector3(-dirFinal.z, 0f, dirFinal.x);
                    Vector3 der = -izq;
                    ObtenerAlturaSuperficieBajo(rb.position + izq * (paso + 0.32f), out bool okIzq);
                    ObtenerAlturaSuperficieBajo(rb.position + der * (paso + 0.32f), out bool okDer);

                    if (okIzq && !HayObstaculoEnDireccion(centroCast, radioCuerpo, izq, paso + margenPared, out _))
                    {
                        dirFinal = izq;
                        nuevaPosicion = rb.position + dirFinal * paso;
                    }
                    else if (okDer && !HayObstaculoEnDireccion(centroCast, radioCuerpo, der, paso + margenPared, out _))
                    {
                        dirFinal = der;
                        nuevaPosicion = rb.position + dirFinal * paso;
                    }
                    else
                    {
                        rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                        return;
                    }
                }
            }

            // Mantener la altura alineada con la plataforma en el destino
            float supDestinoY = ObtenerAlturaSuperficieBajo(nuevaPosicion, out _);
            nuevaPosicion.y = Mathf.Max(nuevaPosicion.y, supDestinoY + offsetPivoteAPies + 0.015f);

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
