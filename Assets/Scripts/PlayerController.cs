using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Configuración de Movimiento")]
    public float velocidadCaminar = 3.0f;
    public float velocidadCorrer = 8.0f;
    public float gravedad = -9.81f;
    public float fuerzaSalto = 1.5f;

    [Header("Sensibilidad de Cámara (1ra Persona)")]
    public Transform camaraTransform;
    public float sensibilidadMouse = 180.0f;

    [Header("Sistema de Resistencia (Estamina al Correr)")]
    [Tooltip("Estamina máxima del jugador para limitar correr infinitamente.")]
    public float estaminaMaxima = 100f;
    [Tooltip("Consumo de estamina por segundo al correr con Shift.")]
    public float consumoEstaminaPorSegundo = 28f;
    [Tooltip("Recuperación de estamina por segundo al caminar o descansar.")]
    public float regeneracionEstaminaPorSegundo = 22f;
    [Tooltip("Pausa breve tras dejar de correr antes de comenzar a recargar.")]
    public float retrasoRegeneracion = 0.70f;
    [Tooltip("Porcentaje mínimo (0-100) requerido tras agotarse por completo antes de volver a correr.")]
    public float umbralRecuperacionAgotado = 24f;

    [Header("Asistencia de Plataformas (Anti-Traspaso)")]
    [Tooltip("Margen breve para saltar justo al dejar el borde de una plataforma.")]
    public float tiempoCoyote = 0.13f;
    [Tooltip("Margen breve si pulsas Espacio instantes antes de aterrizar.")]
    public float tiempoBufferSalto = 0.12f;

    private CharacterController controller;
    private Vector3 velocidadVertical;
    private bool estaEnSuelo;
    private float rotacionXCamara = 0f;
    private float tiempoUltimoSuelo = -10f;
    private float tiempoUltimoInputSalto = -10f;

    // Estado de resistencia / estamina
    private float estaminaActual = 100f;
    private float tiempoUltimoSprint = -10f;
    private bool estaCorriendo = false;
    private bool estaminaAgotada = false;

    public float EstaminaActual => estaminaActual;
    public float EstaminaNormalizada => estaminaMaxima > 0.01f ? Mathf.Clamp01(estaminaActual / estaminaMaxima) : 1f;
    public bool EstaCorriendo => estaCorriendo;
    public bool EstaminaAgotada => estaminaAgotada;

    // Seguimiento estable de plataforma móvil
    private Transform plataformaActual;
    private PlataformaMovil scriptPlataformaActual;
    private Vector3 ultimaPosicionPlataforma;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        estaminaActual = estaminaMaxima;
        estaminaAgotada = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (PergaminoInteractivo.HayPergaminoAbierto)
        {
            estaCorriendo = false;
            return;
        }
        ManejarRotacionCamara();
        ManejarMovimiento();
    }

    /// <summary>
    /// Restaura la inclinación vertical/lateral de la cámara, detiene caídas y recarga la resistencia al reaparecer.
    /// </summary>
    public void ResetearRotacionCamara()
    {
        rotacionXCamara = 0f;
        velocidadVertical = Vector3.zero;
        plataformaActual = null;
        scriptPlataformaActual = null;
        tiempoUltimoSuelo = -10f;
        tiempoUltimoInputSalto = -10f;
        estaminaActual = estaminaMaxima;
        estaminaAgotada = false;
        estaCorriendo = false;
        if (camaraTransform != null)
        {
            camaraTransform.localRotation = Quaternion.identity;
        }
    }

    void ManejarRotacionCamara()
    {
        if (camaraTransform == null) return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float mouseX = Input.GetAxis("Mouse X") * sensibilidadMouse * dt;
        float mouseY = Input.GetAxis("Mouse Y") * sensibilidadMouse * dt;

        rotacionXCamara -= mouseY;
        rotacionXCamara = Mathf.Clamp(rotacionXCamara, -80f, 80f);
        camaraTransform.localRotation = Quaternion.Euler(rotacionXCamara, 0f, 0f);

        transform.Rotate(Vector3.up * mouseX);
    }

    void ManejarMovimiento()
    {
        // Limitar dt para que jamás un micro-tirón teletransporte al jugador a través de una plataforma delgada
        float dt = Mathf.Min(Time.deltaTime, 0.04f);
        if (dt <= 0f) return;

        // 1. Detectar si hay plataforma sólida bajo los pies ANTES de mover (refuerza controller.isGrounded)
        bool apoyoDirecto = DetectarSueloBajoPies(0.22f, out RaycastHit hitSueloInicial);
        estaEnSuelo = controller.isGrounded || (apoyoDirecto && velocidadVertical.y <= 0.2f);

        if (apoyoDirecto && velocidadVertical.y <= 0.2f)
        {
            PlataformaMovil pm = hitSueloInicial.collider.GetComponentInParent<PlataformaMovil>();
            if (pm != null && plataformaActual != pm.transform)
            {
                plataformaActual = pm.transform;
                scriptPlataformaActual = pm;
                ultimaPosicionPlataforma = plataformaActual.position;
            }
            else if (pm == null && hitSueloInicial.collider.CompareTag("Agua") == false)
            {
                plataformaActual = null;
                scriptPlataformaActual = null;
            }
        }

        if (estaEnSuelo)
        {
            tiempoUltimoSuelo = Time.time;
            if (velocidadVertical.y < 0f)
            {
                velocidadVertical.y = -2f;
            }
        }

        // 2. Arrastre sincronizado sobre plataformas móviles (evita atravesar elevadores ascendentes o perder plataformas descendentes)
        Vector3 deltaPlataforma = Vector3.zero;
        if (plataformaActual != null)
        {
            if (scriptPlataformaActual != null)
            {
                deltaPlataforma = scriptPlataformaActual.DeltaMovimiento;
            }
            else
            {
                deltaPlataforma = plataformaActual.position - ultimaPosicionPlataforma;
            }
            ultimaPosicionPlataforma = plataformaActual.position;

            // Si la plataforma subió, elevar primero al jugador por encima del desplazamiento vertical para que jamás lo atraviese
            if (deltaPlataforma.sqrMagnitude > 1e-10f)
            {
                controller.Move(deltaPlataforma);
            }
        }

        // 3. Input de salto con Coyote Time + Jump Buffer
        if (Input.GetButtonDown("Jump"))
        {
            tiempoUltimoInputSalto = Time.time;
        }

        bool puedeSaltar = (Time.time - tiempoUltimoSuelo) <= tiempoCoyote;
        bool quiereSaltar = (Time.time - tiempoUltimoInputSalto) <= tiempoBufferSalto;
        bool saltoEjecutado = false;

        if (quiereSaltar && puedeSaltar)
        {
            velocidadVertical.y = Mathf.Sqrt(fuerzaSalto * -2f * gravedad);
            plataformaActual = null;
            scriptPlataformaActual = null;
            tiempoUltimoSuelo = -10f;
            tiempoUltimoInputSalto = -10f;
            estaEnSuelo = false;
            saltoEjecutado = true;
        }

        // 4. Desplazamiento horizontal + vertical con estamina limitada y barrido anti-traspaso
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");
        Vector3 inputDir = new Vector3(x, 0f, z);
        if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

        bool intentandoCorrer = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            && inputDir.sqrMagnitude > 0.01f;

        if (intentandoCorrer && !estaminaAgotada && estaminaActual > 0.5f)
        {
            estaCorriendo = true;
            estaminaActual = Mathf.Max(0f, estaminaActual - consumoEstaminaPorSegundo * dt);
            tiempoUltimoSprint = Time.time;

            if (estaminaActual <= 0.01f)
            {
                estaminaActual = 0f;
                estaminaAgotada = true;
                estaCorriendo = false;
            }
        }
        else
        {
            estaCorriendo = false;
            if (Time.time - tiempoUltimoSprint >= retrasoRegeneracion && estaminaActual < estaminaMaxima)
            {
                estaminaActual = Mathf.Min(estaminaMaxima, estaminaActual + regeneracionEstaminaPorSegundo * dt);
                if (estaminaAgotada && estaminaActual >= umbralRecuperacionAgotado)
                {
                    estaminaAgotada = false;
                }
            }
        }

        float velocidadActual = estaCorriendo ? velocidadCorrer : velocidadCaminar;
        Vector3 desplazamientoHorizontal = (transform.right * inputDir.x + transform.forward * inputDir.z) * (velocidadActual * dt);

        velocidadVertical.y += gravedad * dt;
        // Limitar velocidad terminal para impedir túneles en caídas largas
        velocidadVertical.y = Mathf.Max(velocidadVertical.y, -18f);
        float desplazamientoY = velocidadVertical.y * dt;

        // Barrido continuo anti-túnel cuando el jugador cae hacia abajo (evita traspasar plataformas de 0.05m-0.08m)
        bool aterrizoPorSweep = false;
        RaycastHit hitAterrizaje = default;
        if (!saltoEjecutado && desplazamientoY < 0f)
        {
            float distCaida = -desplazamientoY;
            if (BarrerPlataformaEnCaida(desplazamientoHorizontal, distCaida, out hitAterrizaje))
            {
                float piesActualY = controller.bounds.min.y;
                float distRealASuperficie = piesActualY - hitAterrizaje.point.y;
                if (distRealASuperficie <= distCaida + 0.06f)
                {
                    // Colocar suavemente justo sobre la cara superior de la plataforma sin atravesarla jamás
                    desplazamientoY = -Mathf.Max(0f, distRealASuperficie - 0.008f);
                    aterrizoPorSweep = true;
                }
            }
        }

        Vector3 desplazamientoTotal = new Vector3(desplazamientoHorizontal.x, desplazamientoY, desplazamientoHorizontal.z);
        CollisionFlags flags = controller.Move(desplazamientoTotal);

        bool tocoSueloAhora = (flags & CollisionFlags.Below) != 0 || controller.isGrounded || aterrizoPorSweep;
        if (tocoSueloAhora && !saltoEjecutado && velocidadVertical.y < 0f)
        {
            velocidadVertical.y = -2f;
            estaEnSuelo = true;
            tiempoUltimoSuelo = Time.time;

            if (aterrizoPorSweep && hitAterrizaje.collider != null)
            {
                PlataformaMovil pm = hitAterrizaje.collider.GetComponentInParent<PlataformaMovil>();
                if (pm != null)
                {
                    plataformaActual = pm.transform;
                    scriptPlataformaActual = pm;
                    ultimaPosicionPlataforma = plataformaActual.position;
                }
            }
        }
        else if (!tocoSueloAhora && !saltoEjecutado)
        {
            // Verificar con tolerancia si seguimos encima de la plataforma móvil (ej. al bajar Cube 34) antes de soltarnos
            if (plataformaActual != null)
            {
                if (DetectarSueloBajoPies(0.32f, out RaycastHit hitStick)
                    && hitStick.collider.transform.IsChildOf(plataformaActual))
                {
                    float hueco = controller.bounds.min.y - hitStick.point.y;
                    if (hueco > 0.01f && hueco < 0.30f)
                    {
                        controller.Move(new Vector3(0f, -(hueco - 0.005f), 0f));
                        velocidadVertical.y = -2f;
                        estaEnSuelo = true;
                        tiempoUltimoSuelo = Time.time;
                    }
                }
                else
                {
                    plataformaActual = null;
                    scriptPlataformaActual = null;
                }
            }
        }

        // 5. Seguridad extra contra elevadores ascendentes: si una plataforma móvil subió y penetró nuestros pies, sacarnos arriba
        if (plataformaActual != null && !saltoEjecutado)
        {
            Collider colPlat = plataformaActual.GetComponent<Collider>();
            if (colPlat != null)
            {
                Bounds bPlat = colPlat.bounds;
                Vector3 posJ = transform.position;
                bool sobreEnXZ = posJ.x >= bPlat.min.x - 0.15f && posJ.x <= bPlat.max.x + 0.15f
                              && posJ.z >= bPlat.min.z - 0.15f && posJ.z <= bPlat.max.z + 0.15f;
                if (sobreEnXZ)
                {
                    float piesY = controller.bounds.min.y;
                    if (piesY < bPlat.max.y - 0.005f && piesY > bPlat.min.y - 0.25f)
                    {
                        float elevar = (bPlat.max.y - piesY) + 0.01f;
                        controller.Move(new Vector3(0f, elevar, 0f));
                    }
                }
            }
        }
    }

    private bool DetectarSueloBajoPies(float distanciaExtra, out RaycastHit mejorHit)
    {
        mejorHit = default;
        if (controller == null) return false;

        Bounds b = controller.bounds;
        float radio = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 0.9f, 0.08f, 0.28f);
        Vector3 origen = new Vector3(b.center.x, b.min.y + radio + 0.12f, b.center.z);
        float largo = 0.12f + distanciaExtra;

        RaycastHit[] hits = Physics.SphereCastAll(origen, radio, Vector3.down, largo, ~0, QueryTriggerInteraction.Ignore);
        float menorDist = float.MaxValue;
        bool encontro = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.CompareTag("Basura") || c.CompareTag("Agua")) continue;
            if (hits[i].normal.y < 0.55f) continue;

            if (hits[i].distance < menorDist)
            {
                menorDist = hits[i].distance;
                mejorHit = hits[i];
                encontro = true;
            }
        }
        return encontro;
    }

    private bool BarrerPlataformaEnCaida(Vector3 pasoXZ, float distanciaCaida, out RaycastHit mejorHit)
    {
        mejorHit = default;
        if (controller == null) return false;

        Bounds b = controller.bounds;
        float radio = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 0.92f, 0.10f, 0.26f);
        // Comenzar ligeramente arriba de los pies en la posición XZ proyectada para capturar plataformas finas (0.05m)
        Vector3 origen = new Vector3(b.center.x + pasoXZ.x, b.min.y + radio + 0.18f, b.center.z + pasoXZ.z);
        float largo = 0.18f + distanciaCaida + 0.12f;

        RaycastHit[] hits = Physics.SphereCastAll(origen, radio, Vector3.down, largo, ~0, QueryTriggerInteraction.Ignore);
        float mayorY = float.MinValue;
        bool encontro = false;
        float techoValido = b.min.y + 0.24f;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.CompareTag("Basura") || c.CompareTag("Agua")) continue;
            if (hits[i].normal.y < 0.55f) continue;
            if (hits[i].point.y > techoValido) continue;

            if (hits[i].point.y > mayorY)
            {
                mayorY = hits[i].point.y;
                mejorHit = hits[i];
                encontro = true;
            }
        }
        return encontro;
    }

    // Detecta automáticamente qué objeto pisa el CharacterController
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.5f)
        {
            PlataformaMovil pm = hit.gameObject.GetComponentInParent<PlataformaMovil>();
            if (pm != null)
            {
                if (plataformaActual != pm.transform)
                {
                    plataformaActual = pm.transform;
                    scriptPlataformaActual = pm;
                    ultimaPosicionPlataforma = plataformaActual.position;
                }
            }
            else if (!hit.gameObject.CompareTag("Agua"))
            {
                plataformaActual = null;
                scriptPlataformaActual = null;
            }
        }
    }
}
