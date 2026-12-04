using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

[RequireComponent(typeof(NavMeshAgent))]
public class MonsterAI : MonoBehaviour
{
    [Header("Configuración de Velocidades")]
    public float velocidadTranquilo = 1.5f;   // Velocidad lenta cuando patrulla
    public float velocidadCorriendo = 4.5f;   // Velocidad rápida cuando escucha ruido

    [Header("Tamaño del Monstruo")]
    [Tooltip("Multiplicador visual sobre el modelo del monstruo para que se vea imponente frente al niño.")]
    public float factorEscalaMonstruo = 2.40f;

    [Header("Referencias")]
    public Transform jugador;
    public DetectorAgua detectorAgua;

    [Header("Puntos de Patrulla / Punto de Ruido")]
    public Vector3 puntoRuido;
    public float radioPatrulla = 8.0f;
    public float tiempoInvestigando = 3.0f;   // Segundos que investiga el último ruido

    [Header("Sistema de Vidas, Atrapado y Screamer")]
    public int vidasMaximas = 3;
    public float distanciaAtrapar = 1.5f;
    public float duracionSusto = 1.25f;       // Duración del screamer cinematográfico antes de reaparecer / Game Over
    public float tiempoInmunidadRespawn = 2.5f;
    public float intensidadSacudidaCamara = 0.22f;
    public float zoomFovScreamer = 20f;
    public float inclinacionMaxScreamer = 13f;

    [Header("Aura Visual de Pesadilla")]
    public Color colorAuraPatrulla = new Color(0.18f, 0.78f, 1.0f, 1f);
    public Color colorAuraInvestigando = new Color(1.0f, 0.58f, 0.10f, 1f);
    public Color colorAuraPersecucion = new Color(1.0f, 0.08f, 0.12f, 1f);
    public float intensidadLuzPatrulla = 0.65f;
    public float intensidadLuzPersecucion = 1.95f;

    private NavMeshAgent agente;
    private bool persiguiendo = false;
    private bool investigando = false;
    private float tiempoFinInvestigacion = 0f;
    private float tiempoSiguientePunto = 0f;
    private float proximaActualizacionDestino = 0f;
    private float tiempoSiguienteSalpicadura = 0f;
    private float tiempoAtascado = 0f;
    private Vector3 ultimaPosicionMonstruo;
    private Vector3 ultimaPosicionSinPared;
    private Vector3 puntoDesvioTemporal;
    private float tiempoFinDesvio = 0f;

    // Estado de Vidas, Respawn y Efectos Visuales
    private int vidasActuales;
    private Vector3 posicionInicialJugador;
    private Quaternion rotacionInicialJugador;
    private Vector3 posicionInicialMonstruo;
    private PlayerPickup playerPickup;
    private CharacterController playerController;
    private PlayerController playerControllerScript;
    private MonsterSonido monsterSonido;
    private Transform camaraJugador;
    private Camera camaraComp;
    private Vector3 posLocalOriginalCamara;
    private Quaternion rotLocalOriginalCamara = Quaternion.identity;
    private float fovOriginalCamara = 60f;
    private bool camaraInicializada = false;

    private bool enSecuenciaAtrapar = false;
    private float tiempoInicioScreamer = 0f;
    private float tiempoFinSecuenciaAtrapar = 0f;
    private float tiempoFinInmunidad = 0f;
    private float tiempoCartelAtrapar = 0f;
    private float intensidadFlashRojo = 0f;
    private float alphaNegroScreamer = 0f;
    private Vector3 direccionScreamerXZ = Vector3.forward;
    private float alturaCaraMonstruo = 1.25f;
    private bool juegoTerminado = false;

    // Perfil de agresividad por fase (Fase 2 = menos agresivo, Fase 3 = furia completa)
    private int faseActualMonstruo = 3;
    private float distanciaAudicionMaxima = 999f;
    private float retrasoReaccionAgua = 0f;
    private float tiempoEnAguaContinuo = 0f;
    private bool modoAgresivoActivo = true;
    private bool alturaReajustadaEnLateStart = false;
    private bool escalaVisualAplicada = false;

    public static bool UsarGameOverExterno = false;
    public bool JuegoTerminado => juegoTerminado;
    public int VidasActuales => vidasActuales;
    public bool EstaPersiguiendo => persiguiendo;
    public bool EstaInvestigando => investigando;
    public bool EnSecuenciaAtrapar => enSecuenciaAtrapar;
    public bool TieneInmunidad => Time.time < tiempoFinInmunidad;
    public float TiempoRestanteCartelAtrapar => Mathf.Max(0f, tiempoCartelAtrapar - Time.time);

    /// <summary>
    /// Actualiza el punto seguro donde reaparece el jugador tras perder una vida (checkpoint de fase).
    /// </summary>
    public void ActualizarPuntoRespawnSeguro(Vector3 nuevaPos, Quaternion nuevaRot)
    {
        posicionInicialJugador = nuevaPos;
        rotacionInicialJugador = nuevaRot;
    }

    /// <summary>
    /// Reubica al monstruo en la zona de la fase activa y ajusta su agresividad
    /// (Fase 2: cauteloso y más lento; Fase 3: rápido, alerta y agresivo).
    /// </summary>
    public void ConfigurarFaseMonstruo(int fase, Vector3 puntoPatrullaInicial, bool agresivo)
    {
        faseActualMonstruo = fase;
        modoAgresivoActivo = agresivo;
        posicionInicialMonstruo = puntoPatrullaInicial;

        if (!agresivo)
        {
            // FASE 2: Presente en la Galería Central, pero menos agresivo y más lento
            velocidadTranquilo = 1.15f;
            velocidadCorriendo = 2.10f;
            tiempoInvestigando = 2.0f;
            radioPatrulla = 14.0f;
            distanciaAudicionMaxima = 19.5f;
            retrasoReaccionAgua = 0.50f;
            intensidadLuzPatrulla = 0.55f;
            intensidadLuzPersecucion = 1.45f;
        }
        else
        {
            // FASE 3: Agresivo, veloz y con oído en toda la Arena del Monstruo
            velocidadTranquilo = 1.85f;
            velocidadCorriendo = 4.10f;
            tiempoInvestigando = 4.5f;
            radioPatrulla = 20.0f;
            distanciaAudicionMaxima = 999f;
            retrasoReaccionAgua = 0.0f;
            intensidadLuzPatrulla = 0.72f;
            intensidadLuzPersecucion = 2.15f;
        }

        persiguiendo = false;
        investigando = false;
        tiempoEnAguaContinuo = 0f;
        tiempoFinInvestigacion = 0f;
        tiempoFinDesvio = 0f;

        if (agente != null && agente.isOnNavMesh)
        {
            agente.speed = velocidadTranquilo;
            agente.isStopped = false;
            Vector3 destinoValido = PuntoValido(puntoPatrullaInicial);
            agente.Warp(destinoValido);
            ultimaPosicionSinPared = transform.position;
            ultimaPosicionMonstruo = transform.position;
            GenerarNuevoPuntoPatrulla();
        }
        else
        {
            transform.position = puntoPatrullaInicial;
            ultimaPosicionSinPared = transform.position;
            ultimaPosicionMonstruo = transform.position;
        }

        AjustarAlturaMonstruoSobreSuelo();
        Debug.Log("[MonsterAI] Monstruo configurado para Fase " + fase + " (Agresivo=" + agresivo + ", velCorrer=" + velocidadCorriendo + ")");
    }

    /// <summary>
    /// Aplica pérdida de 1 vida por caída al agua ácida de la Fase 1 y devuelve al jugador a la última plataforma segura.
    /// </summary>
    public bool AplicarDanoPorAcido()
    {
        if (juegoTerminado || enSecuenciaAtrapar || Time.time < tiempoFinInmunidad) return false;
        if (jugador == null) return false;

        vidasActuales = Mathf.Max(0, vidasActuales - 1);

        // Si llevaba basura en la mano al caer al ácido, devolverla a su plataforma de origen para evitar bloquear la fase
        if (playerPickup != null && playerPickup.basuraEnMano != null)
        {
            TrashFlee fleeBasura = playerPickup.basuraEnMano.GetComponent<TrashFlee>();
            playerPickup.SoltarBasura();
            if (fleeBasura != null)
            {
                fleeBasura.RegresarAPosicionInicial();
            }
        }

        SneakyRecycling.UI.VidasHUDController.MostrarFlashAcido(vidasActuales <= 0 ? 0.92f : 0.72f);

        if (vidasActuales <= 0)
        {
            GameManager.AsegurarInstancia().CongelarTiempoPorDerrota();
            juegoTerminado = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
            Debug.Log("¡GAME OVER! Caíste al agua ácida y perdiste tu última vida.");
            return true;
        }

        // Devolver al jugador a la plataforma segura / checkpoint actual
        if (playerController != null) playerController.enabled = false;
        jugador.position = posicionInicialJugador + Vector3.up * 0.22f;
        jugador.rotation = rotacionInicialJugador;
        Physics.SyncTransforms();
        if (playerController != null) playerController.enabled = true;

        if (playerControllerScript != null)
        {
            playerControllerScript.ResetearRotacionCamara();
            playerControllerScript.enabled = true;
        }
        if (playerPickup != null)
        {
            playerPickup.enabled = true;
        }

        if (detectorAgua != null) detectorAgua.estaEnAgua = false;
        persiguiendo = false;
        investigando = false;
        tiempoFinInmunidad = Time.time + tiempoInmunidadRespawn;

        SneakyRecycling.UI.VidasHUDController.MostrarAvisoAcido(vidasActuales);
        Debug.Log("¡Caíste al agua ácida! Vidas restantes: " + vidasActuales);
        return true;
    }

    // Texturas generadas para los efectos de pantalla (viñeta roja y corte del screamer)
    private Texture2D texVinetaRoja;
    private Texture2D texFondoHUD;

    // Componentes del Aura de Pesadilla 3D
    private Light luzAura;
    private ParticleSystem sistemaHumo;
    private ParticleSystem sistemaBrasas;
    private ParticleSystem sistemaPulsoAura;
    private Renderer rendererMonstruo;
    private Color colorBaseOriginalMonstruo = Color.white;
    private float tiempoSiguientePulsoAura = 0f;

    void Start()
    {
        Time.timeScale = 1f;
        vidasActuales = vidasMaximas;
        posicionInicialMonstruo = transform.position;

        agente = GetComponent<NavMeshAgent>();
        agente.speed = velocidadTranquilo;
        agente.radius = 0.42f;
        agente.height = 1.65f;
        agente.autoRepath = true;
        agente.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        radioPatrulla = Mathf.Max(radioPatrulla, 18.0f);
        distanciaAtrapar = Mathf.Max(distanciaAtrapar, 1.85f);
        ultimaPosicionMonstruo = transform.position;
        ultimaPosicionSinPared = transform.position;

        SphereCollider colMonstruo = GetComponent<SphereCollider>();
        if (colMonstruo != null)
        {
            colMonstruo.radius = 0.45f;
        }

        AplicarEscalaImponenteMonstruo();
        ActualizarNavMeshMapaCompleto();
        AjustarAlturaMonstruoSobreSuelo();

        // Buscar referencias si no se asignaron en el Inspector
        if (jugador == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                jugador = playerObj.transform;
                detectorAgua = playerObj.GetComponent<DetectorAgua>();
            }
        }

        if (jugador != null)
        {
            posicionInicialJugador = jugador.position;
            rotacionInicialJugador = jugador.rotation;
            playerPickup = jugador.GetComponent<PlayerPickup>();
            playerController = jugador.GetComponent<CharacterController>();
            playerControllerScript = jugador.GetComponent<PlayerController>();

            if (playerControllerScript != null && playerControllerScript.camaraTransform != null)
            {
                camaraJugador = playerControllerScript.camaraTransform;
            }
            else if (Camera.main != null)
            {
                camaraJugador = Camera.main.transform;
            }

            if (camaraJugador != null)
            {
                posLocalOriginalCamara = camaraJugador.localPosition;
                rotLocalOriginalCamara = camaraJugador.localRotation;
                camaraComp = camaraJugador.GetComponent<Camera>();
                if (camaraComp != null) fovOriginalCamara = camaraComp.fieldOfView;
                camaraInicializada = true;
            }
        }

        monsterSonido = GetComponent<MonsterSonido>();
        duracionSusto = Mathf.Max(duracionSusto, 1.25f);
        intensidadLuzPatrulla = Mathf.Min(intensidadLuzPatrulla, 0.70f);
        intensidadLuzPersecucion = Mathf.Min(intensidadLuzPersecucion, 2.0f);
        CrearTexturasEfectos();
        CrearAuraPesadilla();
        GameManager.AsegurarInstancia();
        SneakyRecycling.UI.VidasHUDController.AsegurarInstancia(this);
        GenerarNuevoPuntoPatrulla();
    }

    void Update()
    {
        // Si perdió todas las vidas, permitir reiniciar con R o Espacio (si no lo maneja una UI externa)
        if (juegoTerminado)
        {
            if (!UsarGameOverExterno && (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Space)))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        if (jugador == null || detectorAgua == null) return;
        if (!agente.isOnNavMesh) return;

        // Revalidar altura real sobre el agua una vez que el rig procedural terminó de inicializar
        if (!alturaReajustadaEnLateStart)
        {
            alturaReajustadaEnLateStart = true;
            AjustarAlturaMonstruoSobreSuelo();
        }

        // Si el jugador está leyendo un pergamino, no perseguir ni atrapar mientras lee
        if (PergaminoInteractivo.HayPergaminoAbierto)
        {
            if (agente.isOnNavMesh) agente.velocity = Vector3.zero;
            return;
        }

        // Desvanecer suavemente el flash rojo de susto
        if (intensidadFlashRojo > 0f)
        {
            intensidadFlashRojo = Mathf.MoveTowards(intensidadFlashRojo, 0f, Time.deltaTime * 0.75f);
        }

        // Si está en plena secuencia de screamer/atrapado, ejecutar la animación cinematográfica de cámara + monstruo
        if (enSecuenciaAtrapar)
        {
            ActualizarSecuenciaScreamer();

            if (Time.time >= tiempoFinSecuenciaAtrapar)
            {
                FinalizarSecuenciaAtrapar();
            }
            return;
        }

        // Si el nivel ya se completó, detener persecución
        if (GameManager.Instance != null && GameManager.Instance.NivelCompletado)
        {
            if (agente.isOnNavMesh)
            {
                agente.isStopped = true;
                agente.velocity = Vector3.zero;
            }
            return;
        }

        // Comprobar si el monstruo alcanza al jugador (SOLO puede atraparte si estás dentro del agua, nunca en una plataforma)
        float distanciaAlJugador = Vector3.Distance(transform.position, jugador.position);
        bool tieneInmunidad = Time.time < tiempoFinInmunidad;
        bool enAguaNoAcida = detectorAgua.estaEnAgua && !ZonaAguaAcida.EstaEnZonaAcida(jugador.position);

        if (enAguaNoAcida)
        {
            tiempoEnAguaContinuo += Time.deltaTime;
        }
        else
        {
            tiempoEnAguaContinuo = 0f;
        }

        bool escuchoAlJugador = enAguaNoAcida
            && !tieneInmunidad
            && distanciaAlJugador <= distanciaAudicionMaxima
            && (persiguiendo || tiempoEnAguaContinuo >= retrasoReaccionAgua);

        if (!tieneInmunidad && enAguaNoAcida && persiguiendo && distanciaAlJugador <= distanciaAtrapar)
        {
            IniciarSecuenciaAtrapar();
            return;
        }

        // ESTADO 1: El jugador pisó el AGUA dentro del alcance auditivo del monstruo
        if (escuchoAlJugador)
        {
            if (!persiguiendo)
            {
                persiguiendo = true;
                investigando = false;
                agente.speed = velocidadCorriendo;
            }
            else if (Mathf.Abs(agente.speed - velocidadCorriendo) > 0.05f)
            {
                agente.speed = velocidadCorriendo;
            }

            puntoRuido = jugador.position;

            // Actualizamos el destino buscando siempre la mejor calle o camino completo hacia el jugador
            if (Time.time >= proximaActualizacionDestino)
            {
                proximaActualizacionDestino = Time.time + 0.25f;

                if (Time.time < tiempoFinDesvio)
                {
                    if (Vector3.Distance(transform.position, puntoDesvioTemporal) <= 1.2f)
                    {
                        tiempoFinDesvio = 0f;
                        agente.SetDestination(ObtenerMejorDestinoAlcanzable(puntoRuido));
                    }
                    else
                    {
                        agente.SetDestination(puntoDesvioTemporal);
                    }
                }
                else
                {
                    agente.SetDestination(ObtenerMejorDestinoAlcanzable(puntoRuido));
                }
            }

            // Si una calle está bloqueada o el monstruo se frena contra una esquina/obstáculo, buscar ruta por otra calle
            VerificarYBuscarOtraCalle(puntoRuido);
        }
        // ESTADO 2: El jugador está a salvo
        else
        {
            if (persiguiendo)
            {
                // Dejó de oír ruido: va al último punto donde lo oyó a investigar por la mejor ruta disponible
                persiguiendo = false;
                investigando = true;
                agente.speed = velocidadTranquilo;
                tiempoFinInvestigacion = 0f;
                tiempoFinDesvio = 0f;
                agente.SetDestination(ObtenerMejorDestinoAlcanzable(puntoRuido));
            }

            if (investigando)
            {
                Investigar();
            }
            else
            {
                PatrullarLentamente();
            }
        }

        // Seguridad anti-traspaso de paredes: si en algún frame cruzó un muro sólido, regresar y rodearlo
        VerificarAntiTraspasoParedes();

        // Si el monstruo se está moviendo por el agua, genera ondas y salpicaduras
        if (agente.velocity.sqrMagnitude > 0.1f && Time.time >= tiempoSiguienteSalpicadura)
        {
            float intervalo = persiguiendo ? 0.18f : 0.42f;
            tiempoSiguienteSalpicadura = Time.time + intervalo;
            detectorAgua.EmitirSalpicaduraExterna(transform.position, persiguiendo);
        }

        ActualizarAuraPesadilla();
    }

    void LateUpdate()
    {
        if (!camaraInicializada || camaraJugador == null) return;

        // Screamer cinematográfico: giro forzado a la cara del monstruo + zoom FOV + sacudida + inclinación Dutch-angle
        if (enSecuenciaAtrapar && !juegoTerminado)
        {
            float dur = Mathf.Max(0.1f, duracionSusto);
            float p = Mathf.Clamp01((Time.time - tiempoInicioScreamer) / dur);

            // Punto exacto de la cara/pecho del monstruo frente al jugador
            Vector3 objetivoCara = transform.position + Vector3.up * alturaCaraMonstruo;
            Vector3 dirACara = objetivoCara - camaraJugador.position;
            if (dirACara.sqrMagnitude > 0.001f)
            {
                Quaternion rotMirar = Quaternion.LookRotation(dirACara.normalized, Vector3.up);
                // Oscilación agresiva en roll (inclinación lateral) y cabeceo tipo película de terror
                float roll = Mathf.Sin(Time.time * 34f) * inclinacionMaxScreamer * (1f - p * 0.25f);
                float pitchExtra = Mathf.Cos(Time.time * 42f) * 3.8f;
                Quaternion rotScreamer = rotMirar * Quaternion.Euler(pitchExtra, 0f, roll);
                camaraJugador.rotation = Quaternion.Slerp(camaraJugador.rotation, rotScreamer, Mathf.Clamp01(Time.deltaTime * 28f));
            }

            // Sacudida visceral multi-eje (más violenta al inicio y en el clímax)
            float fuerza = intensidadSacudidaCamara * (0.65f + 0.55f * Mathf.Sin(p * Mathf.PI));
            Vector3 sacudida = new Vector3(
                Mathf.Sin(Time.time * 68f) * fuerza,
                Mathf.Cos(Time.time * 82f) * fuerza * 0.85f,
                Mathf.Sin(Time.time * 54f) * fuerza * 0.35f
            );
            camaraJugador.localPosition = posLocalOriginalCamara + sacudida;

            // Zoom agresivo de FOV (acercamiento rápido a la cara del monstruo)
            if (camaraComp != null)
            {
                float zoomCurve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p * 3.2f));
                float pulsoFov = Mathf.Sin(Time.time * 45f) * 2.4f;
                float fovObjetivo = Mathf.Max(30f, fovOriginalCamara - zoomFovScreamer * zoomCurve + pulsoFov);
                camaraComp.fieldOfView = Mathf.Lerp(camaraComp.fieldOfView, fovObjetivo, Time.deltaTime * 24f);
            }
        }
        else if (!juegoTerminado)
        {
            camaraJugador.localPosition = Vector3.Lerp(camaraJugador.localPosition, posLocalOriginalCamara, Time.deltaTime * 15f);
            if (camaraComp != null && Mathf.Abs(camaraComp.fieldOfView - fovOriginalCamara) > 0.05f)
            {
                camaraComp.fieldOfView = Mathf.Lerp(camaraComp.fieldOfView, fovOriginalCamara, Time.deltaTime * 12f);
            }
        }
    }

    private void ActualizarSecuenciaScreamer()
    {
        ActualizarAuraPesadilla();

        float dur = Mathf.Max(0.1f, duracionSusto);
        float p = Mathf.Clamp01((Time.time - tiempoInicioScreamer) / dur);

        // Embestida del monstruo directamente hacia la cámara adaptada a su tamaño real para llenar la pantalla sin atravesar la lente
        float esc = Mathf.Max(1f, factorEscalaMonstruo);
        float distInicio = 1.55f + esc * 0.55f;
        float distFin = 0.72f + esc * 0.48f;
        float distFrente = Mathf.Lerp(distInicio, distFin, 1f - Mathf.Pow(1f - Mathf.Clamp01(p * 2.2f), 3f));
        float temblorLat = Mathf.Sin(Time.time * 46f) * 0.09f;
        float saltoFuria = Mathf.Abs(Mathf.Sin(Time.time * 24f)) * 0.14f;

        Vector3 lateral = Vector3.Cross(Vector3.up, direccionScreamerXZ).normalized;
        Vector3 posOjos = camaraJugador != null ? camaraJugador.position : (jugador.position + Vector3.up * 1.35f);
        float baseY = posOjos.y - alturaCaraMonstruo - 0.08f + saltoFuria;

        transform.position = new Vector3(
            posOjos.x + direccionScreamerXZ.x * distFrente + lateral.x * temblorLat,
            baseY,
            posOjos.z + direccionScreamerXZ.z * distFrente + lateral.z * temblorLat
        );

        Vector3 dirAlJugador = posOjos - transform.position;
        dirAlJugador.y = 0f;
        if (dirAlJugador.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(dirAlJugador.normalized, Vector3.up);
        }

        // Iluminación estroboscópica carmesí directa sobre la cara del monstruo durante el screamer
        if (luzAura != null)
        {
            float estrobo = 0.5f + 0.5f * Mathf.Sin(Time.time * 52f);
            luzAura.color = Color.Lerp(colorAuraPersecucion, new Color(1f, 0.72f, 0.65f, 1f), estrobo * 0.35f);
            luzAura.intensity = Mathf.Lerp(3.8f, 6.8f, estrobo);
            luzAura.range = 8.5f;
        }

        // Pulso de flash rojo y corte brusco a negro en los últimos 0.20s
        intensidadFlashRojo = Mathf.Lerp(0.85f, 0.45f, p) + 0.25f * Mathf.Abs(Mathf.Sin(Time.time * 36f));
        if (p > 0.82f)
        {
            alphaNegroScreamer = Mathf.Clamp01((p - 0.82f) / 0.16f);
        }
        else
        {
            alphaNegroScreamer = 0f;
        }
    }

    private void IniciarSecuenciaAtrapar()
    {
        enSecuenciaAtrapar = true;
        tiempoInicioScreamer = Time.time;
        tiempoFinSecuenciaAtrapar = Time.time + duracionSusto;
        vidasActuales = Mathf.Max(0, vidasActuales - 1);
        intensidadFlashRojo = 1.0f;
        alphaNegroScreamer = 0f;
        tiempoCartelAtrapar = vidasActuales > 0 ? (Time.time + duracionSusto + 2.8f) : 0f;

        // Bloquear controles del jugador durante el screamer para que la cámara haga el giro dramático limpio
        if (playerControllerScript != null) playerControllerScript.enabled = false;
        if (playerPickup != null)
        {
            if (playerPickup.basuraEnMano != null)
            {
                playerPickup.SoltarBasura();
            }
            playerPickup.enabled = false;
        }

        // Mantener la altura real medida de la cara del monstruo (sin el inflado 1.6x del SkinnedMeshRenderer)
        if (alturaCaraMonstruo <= 0.1f && rendererMonstruo != null)
        {
            Bounds b = rendererMonstruo.bounds;
            alturaCaraMonstruo = Mathf.Clamp((b.max.y - transform.position.y) * 0.65f, 0.30f, 1.85f);
        }

        // Dirección horizontal del screamer (desde el jugador hacia donde llegó el monstruo)
        Vector3 dir = transform.position - jugador.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = jugador.forward;
        direccionScreamerXZ = dir.normalized;

        // Girar el cuerpo del jugador hacia el monstruo para que el giro de cámara sea natural
        jugador.rotation = Quaternion.LookRotation(direccionScreamerXZ, Vector3.up);

        if (agente.isOnNavMesh)
        {
            agente.isStopped = true;
            agente.velocity = Vector3.zero;
        }
        agente.updatePosition = false;
        agente.updateRotation = false;

        // Disparar audio 2D del screamer a máximo impacto
        if (monsterSonido != null)
        {
            monsterSonido.ReproducirScreamer();
        }

        // Gran salpicadura al momento del ataque
        if (detectorAgua != null)
        {
            detectorAgua.EmitirSalpicaduraExterna(jugador.position, true);
            detectorAgua.EmitirSalpicaduraExterna(transform.position, true);
        }

        Debug.Log("¡SCREAMER! El monstruo te atrapó. Vidas restantes: " + vidasActuales);
    }

    private void FinalizarSecuenciaAtrapar()
    {
        enSecuenciaAtrapar = false;
        alphaNegroScreamer = 0f;
        intensidadFlashRojo = 0f;

        // Restaurar cámara limpia (posición, rotación y FOV originales)
        if (camaraInicializada && camaraJugador != null)
        {
            camaraJugador.localPosition = posLocalOriginalCamara;
            camaraJugador.localRotation = rotLocalOriginalCamara;
            if (camaraComp != null) camaraComp.fieldOfView = fovOriginalCamara;
        }

        // Restaurar control del NavMeshAgent y devolver al monstruo sobre el NavMesh
        agente.updatePosition = true;
        agente.updateRotation = true;
        agente.Warp(PuntoValido(posicionInicialMonstruo));
        ultimaPosicionSinPared = transform.position;

        // Si se quedó sin vidas (perdió las 3 vidas), activar Game Over elaborado
        if (vidasActuales <= 0)
        {
            GameManager.AsegurarInstancia().CongelarTiempoPorDerrota();
            juegoTerminado = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
            return;
        }

        // Teletransportar al jugador de regreso a la plataforma segura inicial
        if (playerController != null) playerController.enabled = false;
        jugador.position = posicionInicialJugador + Vector3.up * 0.15f;
        jugador.rotation = rotacionInicialJugador;
        if (playerController != null) playerController.enabled = true;

        if (playerControllerScript != null)
        {
            playerControllerScript.ResetearRotacionCamara();
            playerControllerScript.enabled = true;
        }
        if (playerPickup != null)
        {
            playerPickup.enabled = true;
        }

        detectorAgua.estaEnAgua = false;
        persiguiendo = false;
        investigando = false;
        tiempoFinInmunidad = Time.time + tiempoInmunidadRespawn;

        if (agente.isOnNavMesh)
        {
            agente.isStopped = false;
            agente.speed = velocidadTranquilo;
            GenerarNuevoPuntoPatrulla();
        }
    }

    // El monstruo llega al último ruido, espera unos segundos y luego vuelve a patrullar
    void Investigar()
    {
        bool llego = !agente.pathPending && agente.remainingDistance <= 0.5f;

        if (llego && tiempoFinInvestigacion == 0f)
        {
            tiempoFinInvestigacion = Time.time + tiempoInvestigando;
        }

        if (tiempoFinInvestigacion > 0f && Time.time >= tiempoFinInvestigacion)
        {
            investigando = false;
            GenerarNuevoPuntoPatrulla();
        }
    }

    void PatrullarLentamente()
    {
        bool llegoAlPunto = !agente.pathPending && agente.remainingDistance <= 0.5f;

        // Si llegó al punto o pasó el tiempo (por si se atasca), elige otro
        if (llegoAlPunto || Time.time > tiempoSiguientePunto)
        {
            GenerarNuevoPuntoPatrulla();
        }
    }

    void GenerarNuevoPuntoPatrulla()
    {
        if (!agente.isOnNavMesh) return;

        // En Fase 2 centramos la patrulla entre la Gran Galería Central y el Hall Medio-Oeste (jamás entrar al ácido de Fase 1)
        Vector3 centroPatrulla = (faseActualMonstruo == 2) ? posicionInicialMonstruo : transform.position;
        float radioActual = (faseActualMonstruo == 2) ? Mathf.Max(radioPatrulla, 18.0f) : radioPatrulla;

        // Probamos varias veces hasta encontrar un punto válido y fuera del agua ácida
        for (int i = 0; i < 16; i++)
        {
            Vector3 offset = Random.insideUnitSphere * radioActual;
            offset.y = 0f;
            Vector3 candidato = centroPatrulla + offset;
            candidato.y = 0.85f;

            NavMeshHit hit;
            if (!NavMesh.SamplePosition(candidato, out hit, 2.5f, NavMesh.AllAreas)) continue;
            if (ZonaAguaAcida.EstaEnZonaAcida(hit.position)) continue;
            if (faseActualMonstruo == 2 && (hit.position.x > 21.5f && hit.position.z > 23.5f)) continue;

            agente.SetDestination(hit.position);
            break;
        }

        // Tiempo antes de cambiar de punto si se queda atascado
        tiempoSiguientePunto = Time.time + 5.0f;
    }

    // Ajusta un punto al lugar más cercano donde el monstruo sí puede caminar en todo el mapa
    Vector3 PuntoValido(Vector3 punto)
    {
        Vector3 puntoAgua = new Vector3(punto.x, 0.85f, punto.z);
        NavMeshHit hit;
        if (NavMesh.SamplePosition(puntoAgua, out hit, 10.0f, NavMesh.AllAreas))
        {
            return hit.position;
        }
        return puntoAgua;
    }

    // Reconstruye automáticamente el NavMesh sobre todo el plano de agua ampliado y registra TODOS los muros y obstáculos del escenario
    private void ActualizarNavMeshMapaCompleto()
    {
        // Incluir Paredes, Recolectores y Tachos_Fases además de Columnas, CasasCirculares y Plataformas para que jamás atraviese muros
        string[] contenedoresObstaculos = { "Paredes", "Columnas", "CasasCirculares", "Plataformas", "Recolectores", "Tachos_Fases" };
        foreach (string nombre in contenedoresObstaculos)
        {
            GameObject grupo = GameObject.Find(nombre);
            if (grupo == null) continue;

            bool esPared = (nombre == "Paredes");
            Collider[] cols = grupo.GetComponentsInChildren<Collider>();
            foreach (Collider c in cols)
            {
                if (c == null || c.isTrigger) continue;

                NavMeshObstacle obs = c.GetComponent<NavMeshObstacle>();
                if (obs == null)
                {
                    obs = c.gameObject.AddComponent<NavMeshObstacle>();
                }

                obs.carving = true;
                obs.carveOnlyStationary = true;

                // En paredes delgadas garantizamos un grosor mínimo en mundo para evitar grietas en el NavMesh
                BoxCollider box = c as BoxCollider;
                if (box != null)
                {
                    obs.shape = NavMeshObstacleShape.Box;
                    obs.center = box.center;

                    Vector3 size = box.size;
                    if (esPared)
                    {
                        Vector3 lossy = c.transform.lossyScale;
                        float sx = Mathf.Max(0.01f, Mathf.Abs(lossy.x));
                        float sz = Mathf.Max(0.01f, Mathf.Abs(lossy.z));
                        float grosorMinMundo = 0.65f;
                        if (size.x * sx < grosorMinMundo) size.x = grosorMinMundo / sx;
                        if (size.z * sz < grosorMinMundo) size.z = grosorMinMundo / sz;
                    }
                    obs.size = size;
                }
            }
        }

        NavMeshSurface superficie = FindFirstObjectByType<NavMeshSurface>();
        if (superficie != null)
        {
            superficie.collectObjects = CollectObjects.Children;
            superficie.BuildNavMesh();
        }
    }

    // Escala el modelo 3D hijo del monstruo para que se vea imponente frente al niño conservando el NavMeshAgent en escala 1:1
    private void AplicarEscalaImponenteMonstruo()
    {
        if (escalaVisualAplicada) return;
        escalaVisualAplicada = true;

        float mult = Mathf.Clamp(factorEscalaMonstruo, 1.0f, 4.0f);
        if (Mathf.Abs(mult - 1.0f) < 0.01f) return;

        ProceduralBodyRig rig = GetComponentInChildren<ProceduralBodyRig>(true);
        if (rig != null && rig.transform != transform)
        {
            rig.transform.localScale *= mult;
            Vector3 lp = rig.transform.localPosition;
            rig.transform.localPosition = new Vector3(lp.x * mult, lp.y * mult, lp.z * mult);
        }
        else if (transform.childCount > 0)
        {
            Transform hijo = transform.GetChild(0);
            hijo.localScale *= mult;
            hijo.localPosition *= mult;
        }
    }

    // Alinea la base real de la malla del monstruo justo al ras del suelo/agua (sin usar el bounds 1.6x del SkinnedMeshRenderer que lo hacía levitar)
    private void AjustarAlturaMonstruoSobreSuelo()
    {
        if (agente == null) return;

        float minRealY = float.MaxValue;
        float maxRealY = float.MinValue;
        bool encontroMalla = false;

        // 1. Medir los vértices reales desde MeshFilter.sharedMesh.bounds (precisión exacta sin inflado de frustum culling)
        ProceduralBodyRig[] rigs = GetComponentsInChildren<ProceduralBodyRig>(true);
        for (int i = 0; i < rigs.Length; i++)
        {
            if (rigs[i] == null) continue;
            MeshFilter mf = rigs[i].GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            Bounds lb = mf.sharedMesh.bounds;
            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            for (int ix = 0; ix < 2; ix++)
            for (int iy = 0; iy < 2; iy++)
            for (int iz = 0; iz < 2; iz++)
            {
                Vector3 p = new Vector3(
                    ix == 0 ? lb.min.x : lb.max.x,
                    iy == 0 ? lb.min.y : lb.max.y,
                    iz == 0 ? lb.min.z : lb.max.z
                );
                float wy = l2w.MultiplyPoint3x4(p).y;
                if (wy < minRealY) minRealY = wy;
                if (wy > maxRealY) maxRealY = wy;
                encontroMalla = true;
            }
        }

        // 2. Respaldo si no tiene ProceduralBodyRig
        if (!encontroMalla)
        {
            Renderer[] all = GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].enabled || all[i] is ParticleSystemRenderer) continue;
                if (all[i].bounds.min.y < minRealY) minRealY = all[i].bounds.min.y;
                if (all[i].bounds.max.y > maxRealY) maxRealY = all[i].bounds.max.y;
                encontroMalla = true;
            }
        }

        if (encontroMalla)
        {
            float superficieAgua = 0.85f;
            GameObject objAgua = GameObject.FindGameObjectWithTag("Agua");
            if (objAgua != null) superficieAgua = objAgua.transform.position.y;

            // Medir la altura real del NavMesh bajo el monstruo (cálculo 100% idempotente, nunca acumula error)
            float navMeshY = superficieAgua;
            if (NavMesh.SamplePosition(new Vector3(transform.position.x, superficieAgua, transform.position.z), out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
            {
                navMeshY = navHit.position.y;
            }

            // Distancia constante desde el pivote del GameObject Monstruo hasta la base real de sus pies
            float offsetPiesRespectoAlPivote = minRealY - transform.position.y;

            // Apoyar la base 6 cm sumergida en la superficie del agua/suelo para compensar el rebote al caminar y que jamás levite
            float yObjetivoPies = superficieAgua - 0.06f;
            float baseOffsetExacto = yObjetivoPies - navMeshY - offsetPiesRespectoAlPivote;
            agente.baseOffset = Mathf.Clamp(baseOffsetExacto, -1.5f, 1.8f);

            float alturaCuerpo = Mathf.Clamp(maxRealY - minRealY, 0.35f, 3.5f);
            alturaCaraMonstruo = Mathf.Clamp((minRealY + alturaCuerpo * 0.78f) - transform.position.y, 0.25f, 2.0f);
        }
    }

    // Barrera física adicional: impide que el monstruo atraviese una pared sólida hacia otra zona
    private void VerificarAntiTraspasoParedes()
    {
        if (agente == null || !agente.isOnNavMesh) return;

        Vector3 actual = transform.position;
        Vector3 delta = actual - ultimaPosicionSinPared;
        delta.y = 0f;
        float dist = delta.magnitude;

        if (dist < 0.02f) return;

        // Si hubo un Warp legítimo muy grande, actualizar referencia
        if (dist > 4.5f)
        {
            ultimaPosicionSinPared = actual;
            return;
        }

        Vector3 origen = ultimaPosicionSinPared + Vector3.up * 0.65f;
        Vector3 destino = actual + Vector3.up * 0.65f;
        RaycastHit[] hits = Physics.RaycastAll(origen, (destino - origen).normalized, dist + 0.15f, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.CompareTag("Player") || c.CompareTag("Agua") || c.CompareTag("Basura")) continue;
            if (hits[i].normal.y > 0.65f) continue;

            // Detectó cruce de muro vertical: devolver al lado válido y recalcular ruta alrededor
            Vector3 puntoSeguro = ultimaPosicionSinPared + hits[i].normal * 0.25f;
            puntoSeguro.y = ultimaPosicionSinPared.y;
            agente.Warp(PuntoValido(puntoSeguro));
            ultimaPosicionSinPared = transform.position;

            if (persiguiendo)
            {
                tiempoAtascado = 0.5f;
                VerificarYBuscarOtraCalle(puntoRuido);
            }
            else
            {
                GenerarNuevoPuntoPatrulla();
            }
            return;
        }

        ultimaPosicionSinPared = actual;
    }

    // Evalúa múltiples puntos alrededor del objetivo y elige el camino que tenga una ruta abierta completa (sin cruzar paredes)
    private Vector3 ObtenerMejorDestinoAlcanzable(Vector3 objetivo)
    {
        Vector3 baseAgua = new Vector3(objetivo.x, 0.85f, objetivo.z);
        NavMeshPath mejorCamino = new NavMeshPath();
        Vector3 mejorPunto = PuntoValido(baseAgua);
        float mejorPuntaje = float.MaxValue;
        bool encontroCaminoCompleto = false;

        // Probamos el punto central y 12 puntos radiales alrededor (para no elegir el lado equivocado de una pared delgada)
        int totalCandidatos = 13;
        for (int i = 0; i < totalCandidatos; i++)
        {
            Vector3 offset = Vector3.zero;
            if (i > 0)
            {
                float angulo = (i - 1) * (360f / 12f) * Mathf.Deg2Rad;
                float radio = (i <= 6) ? 1.1f : 2.3f;
                offset = new Vector3(Mathf.Cos(angulo) * radio, 0f, Mathf.Sin(angulo) * radio);
            }

            Vector3 intento = baseAgua + offset;
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(intento, out hit, 4.0f, NavMesh.AllAreas)) continue;

            // Verificar que no haya una pared entre el punto candidato y el jugador
            Vector3 origenRayo = hit.position + Vector3.up * 0.5f;
            Vector3 destinoRayo = new Vector3(objetivo.x, hit.position.y + 0.5f, objetivo.z);
            bool hayParedEnMedio = Physics.Linecast(origenRayo, destinoRayo, out RaycastHit rayHit)
                && rayHit.transform != jugador && !rayHit.collider.CompareTag("Agua") && !rayHit.collider.CompareTag("Basura");

            NavMeshPath camino = new NavMeshPath();
            if (agente.CalculatePath(hit.position, camino) && camino.corners.Length > 0)
            {
                bool esCompleto = (camino.status == NavMeshPathStatus.PathComplete);
                float longitud = CalcularLongitudCamino(camino);
                float distFinalAlObjetivo = Vector3.Distance(camino.corners[camino.corners.Length - 1], baseAgua);

                // Priorizar rutas completas donde el monstruo puede llegar caminando por las calles sin bloqueos
                float penalizacionPared = hayParedEnMedio ? 25f : 0f;
                float penalizacionIncompleto = esCompleto ? 0f : (80f + distFinalAlObjetivo * 10f);
                float puntaje = longitud + distFinalAlObjetivo * 2f + penalizacionPared + penalizacionIncompleto;

                if (esCompleto && !encontroCaminoCompleto)
                {
                    encontroCaminoCompleto = true;
                    mejorPuntaje = puntaje;
                    mejorPunto = hit.position;
                }
                else if ((esCompleto == encontroCaminoCompleto) && puntaje < mejorPuntaje)
                {
                    mejorPuntaje = puntaje;
                    mejorPunto = hit.position;
                }
            }
        }

        return mejorPunto;
    }

    // Si una calle está cerrada o el monstruo se atasca, busca una calle alternativa (flanqueo izquierdo/derecho) para rodear el obstáculo
    private void VerificarYBuscarOtraCalle(Vector3 objetivo)
    {
        float avance = Vector3.Distance(transform.position, ultimaPosicionMonstruo);
        ultimaPosicionMonstruo = transform.position;

        bool avanzaMuyLento = avance < (agente.speed * Time.deltaTime * 0.22f);
        bool caminoIncompleto = !agente.pathPending && agente.pathStatus == NavMeshPathStatus.PathPartial && agente.remainingDistance <= 1.6f;

        if (avanzaMuyLento || caminoIncompleto)
        {
            tiempoAtascado += Time.deltaTime;
        }
        else
        {
            tiempoAtascado = Mathf.Max(0f, tiempoAtascado - Time.deltaTime * 2f);
        }

        if (tiempoAtascado < 0.45f && !caminoIncompleto) return;

        tiempoAtascado = 0f;
        Vector3 dirAlJugador = (objetivo - transform.position);
        dirAlJugador.y = 0f;
        if (dirAlJugador.sqrMagnitude < 0.1f) dirAlJugador = transform.forward;
        dirAlJugador.Normalize();

        // Probar calles laterales en distintos ángulos y distancias para rodear el bloqueo y llegar al jugador
        float[] angulosDesvio = { 45f, -45f, 80f, -80f, 115f, -115f, 150f, -150f };
        float[] distanciasDesvio = { 4.5f, 8.0f, 12.0f };

        Vector3 mejorDesvio = Vector3.zero;
        float mejorCosto = float.MaxValue;
        bool halloDesvio = false;

        foreach (float dist in distanciasDesvio)
        {
            foreach (float ang in angulosDesvio)
            {
                Vector3 dirDesvio = Quaternion.Euler(0f, ang, 0f) * dirAlJugador;
                Vector3 candidato = transform.position + dirDesvio * dist;
                candidato.y = 0.85f;

                NavMeshHit hit;
                if (!NavMesh.SamplePosition(candidato, out hit, 2.5f, NavMesh.AllAreas)) continue;

                NavMeshPath caminoAlDesvio = new NavMeshPath();
                if (!agente.CalculatePath(hit.position, caminoAlDesvio) || caminoAlDesvio.status != NavMeshPathStatus.PathComplete)
                    continue;

                // Comprobar qué tan bien conecta ese desvío con el jugador
                NavMeshPath caminoDesdeDesvio = new NavMeshPath();
                Vector3 destinoJugador = PuntoValido(objetivo);
                bool conecta = NavMesh.CalculatePath(hit.position, destinoJugador, NavMesh.AllAreas, caminoDesdeDesvio);

                float distFinal = (conecta && caminoDesdeDesvio.corners.Length > 0)
                    ? Vector3.Distance(caminoDesdeDesvio.corners[caminoDesdeDesvio.corners.Length - 1], destinoJugador)
                    : Vector3.Distance(hit.position, destinoJugador);

                float costo = CalcularLongitudCamino(caminoAlDesvio)
                    + (conecta ? CalcularLongitudCamino(caminoDesdeDesvio) : Vector3.Distance(hit.position, destinoJugador) * 1.5f)
                    + distFinal * 4f;

                if (costo < mejorCosto)
                {
                    mejorCosto = costo;
                    mejorDesvio = hit.position;
                    halloDesvio = true;
                }
            }
        }

        if (halloDesvio)
        {
            puntoDesvioTemporal = mejorDesvio;
            tiempoFinDesvio = Time.time + 1.8f;
            agente.SetDestination(puntoDesvioTemporal);
        }
    }

    private float CalcularLongitudCamino(NavMeshPath camino)
    {
        if (camino == null || camino.corners.Length < 2) return 0f;
        float total = 0f;
        for (int i = 1; i < camino.corners.Length; i++)
        {
            total += Vector3.Distance(camino.corners[i - 1], camino.corners[i]);
        }
        return total;
    }

    private void OnGUI()
    {
        // No dibujar overlays OnGUI tras Game Over (evita destellos durante el reinicio o regreso al menú principal)
        if (jugador == null || juegoTerminado) return;

        // 1. Efecto de Viñeta Roja (cuando te persigue de cerca o cuando te atrapa)
        float alphaVineta = intensidadFlashRojo;
        if (persiguiendo)
        {
            float dist = Vector3.Distance(transform.position, jugador.position);
            float factorCercania = Mathf.Clamp01(1f - (dist / 8.0f));
            float latido = 0.5f + 0.5f * Mathf.Sin(Time.time * (5f + factorCercania * 8f));
            alphaVineta = Mathf.Max(alphaVineta, factorCercania * (0.25f + 0.35f * latido));
        }

        if (alphaVineta > 0.01f && texVinetaRoja != null)
        {
            Color prev = GUI.color;
            GUI.color = new Color(1f, 0.08f, 0.08f, Mathf.Clamp01(alphaVineta));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), texVinetaRoja, ScaleMode.StretchToFill);
            GUI.color = prev;
        }

        // Corte dramático a negro al final del screamer antes del respawn o pantalla de Game Over
        if (alphaNegroScreamer > 0.01f && texFondoHUD != null)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.02f, 0.01f, 0.01f, Mathf.Clamp01(alphaNegroScreamer));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), texFondoHUD);
            GUI.color = prev;
        }
    }

    private void CrearTexturasEfectos()
    {
        texFondoHUD = new Texture2D(1, 1);
        texFondoHUD.SetPixel(0, 0, Color.white);
        texFondoHUD.Apply();

        // Textura de viñeta roja (transparente al centro, intensa en los bordes)
        int res = 128;
        texVinetaRoja = new Texture2D(res, res, TextureFormat.RGBA32, false);
        texVinetaRoja.wrapMode = TextureWrapMode.Clamp;

        float centro = (res - 1) * 0.5f;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float dx = (x - centro) / centro;
                float dy = (y - centro) / centro;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float v = Mathf.Clamp01((d - 0.45f) / 0.65f);
                v = v * v;
                texVinetaRoja.SetPixel(x, y, new Color(1f, 1f, 1f, v));
            }
        }
        texVinetaRoja.Apply();
    }

    // Construye el Aura de Pesadilla 3D del monstruo: Luz dinámica, humo sombrío, brasas flotantes y pulsos de energía
    private void CrearAuraPesadilla()
    {
        ProceduralBodyRig rigMonstruo = GetComponentInChildren<ProceduralBodyRig>();
        if (rigMonstruo != null && rigMonstruo.RendererActivo != null)
        {
            rendererMonstruo = rigMonstruo.RendererActivo;
        }
        else
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null && r.enabled && !(r is ParticleSystemRenderer))
                {
                    rendererMonstruo = r;
                    break;
                }
            }
        }

        if (rendererMonstruo != null && rendererMonstruo.material != null)
        {
            if (rendererMonstruo.material.HasProperty("_BaseColor"))
                colorBaseOriginalMonstruo = rendererMonstruo.material.GetColor("_BaseColor");
            else if (rendererMonstruo.material.HasProperty("_Color"))
                colorBaseOriginalMonstruo = rendererMonstruo.material.color;

            rendererMonstruo.material.EnableKeyword("_EMISSION");
        }

        GameObject contenedorAura = new GameObject("AuraPesadilla_Monstruo");
        contenedorAura.transform.SetParent(transform, false);
        contenedorAura.transform.localPosition = Vector3.zero;

        // 1. Luz 3D Dinámica que tiñe la niebla y el agua alrededor del monstruo
        GameObject objLuz = new GameObject("LuzAuraMonstruo");
        objLuz.transform.SetParent(contenedorAura.transform, false);
        objLuz.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        luzAura = objLuz.AddComponent<Light>();
        luzAura.type = LightType.Point;
        luzAura.range = 7.5f;
        luzAura.intensity = intensidadLuzPatrulla;
        luzAura.color = colorAuraPatrulla;
        luzAura.shadows = LightShadows.None;

        Shader shaderParticulas = Shader.Find("Sprites/Default");
        if (shaderParticulas == null)
        {
            shaderParticulas = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        }

        // 2. Sistema de Miasma / Humo Oscuro que se desprende del cuerpo del monstruo
        GameObject objHumo = new GameObject("ParticulasHumoOscuro");
        objHumo.transform.SetParent(contenedorAura.transform, false);
        objHumo.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        sistemaHumo = objHumo.AddComponent<ParticleSystem>();
        sistemaHumo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mainHumo = sistemaHumo.main;
        mainHumo.playOnAwake = false;
        mainHumo.loop = true;
        mainHumo.simulationSpace = ParticleSystemSimulationSpace.World;
        mainHumo.scalingMode = ParticleSystemScalingMode.Local;
        mainHumo.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        mainHumo.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
        mainHumo.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
        mainHumo.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        mainHumo.gravityModifier = -0.15f; // Sube como humo denso
        mainHumo.startColor = new Color(0.05f, 0.08f, 0.14f, 0.55f);
        mainHumo.maxParticles = 200;

        var emisionHumo = sistemaHumo.emission;
        emisionHumo.enabled = true;
        emisionHumo.rateOverTime = 16f;

        var formaHumo = sistemaHumo.shape;
        formaHumo.enabled = true;
        formaHumo.shapeType = ParticleSystemShapeType.Sphere;
        formaHumo.radius = 0.85f;

        var ruidoHumo = sistemaHumo.noise;
        ruidoHumo.enabled = true;
        ruidoHumo.strength = 0.35f;
        ruidoHumo.frequency = 0.5f;
        ruidoHumo.scrollSpeed = 0.3f;
        ruidoHumo.damping = true;

        var tamHumo = sistemaHumo.sizeOverLifetime;
        tamHumo.enabled = true;
        AnimationCurve curvaTamHumo = new AnimationCurve();
        curvaTamHumo.AddKey(0.0f, 0.4f);
        curvaTamHumo.AddKey(0.5f, 1.0f);
        curvaTamHumo.AddKey(1.0f, 1.45f);
        tamHumo.size = new ParticleSystem.MinMaxCurve(1f, curvaTamHumo);

        var colorHumo = sistemaHumo.colorOverLifetime;
        colorHumo.enabled = true;
        Gradient gradHumo = new Gradient();
        gradHumo.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.42f, 0.25f),
                new GradientAlphaKey(0.24f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorHumo.color = gradHumo;

        var renderHumo = objHumo.GetComponent<ParticleSystemRenderer>();
        renderHumo.renderMode = ParticleSystemRenderMode.Billboard;
        Material matHumo = new Material(shaderParticulas);
        matHumo.mainTexture = CrearTexturaHumoSuave();
        renderHumo.material = matHumo;
        sistemaHumo.Play();

        // 3. Sistema de Brasas / Chispas Flotantes de Furia
        GameObject objBrasas = new GameObject("ParticulasBrasasPesadilla");
        objBrasas.transform.SetParent(contenedorAura.transform, false);
        objBrasas.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        sistemaBrasas = objBrasas.AddComponent<ParticleSystem>();
        sistemaBrasas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mainBrasas = sistemaBrasas.main;
        mainBrasas.playOnAwake = false;
        mainBrasas.loop = true;
        mainBrasas.simulationSpace = ParticleSystemSimulationSpace.World;
        mainBrasas.scalingMode = ParticleSystemScalingMode.Local;
        mainBrasas.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        mainBrasas.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        mainBrasas.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.082f);
        mainBrasas.gravityModifier = -0.30f; // Ascienden como chispas sutiles
        mainBrasas.startColor = colorAuraPatrulla;
        mainBrasas.maxParticles = 140;

        var emisionBrasas = sistemaBrasas.emission;
        emisionBrasas.enabled = true;
        emisionBrasas.rateOverTime = 8f;

        var formaBrasas = sistemaBrasas.shape;
        formaBrasas.enabled = true;
        formaBrasas.shapeType = ParticleSystemShapeType.Sphere;
        formaBrasas.radius = 1.05f;

        var ruidoBrasas = sistemaBrasas.noise;
        ruidoBrasas.enabled = true;
        ruidoBrasas.strength = 0.55f;
        ruidoBrasas.frequency = 0.8f;
        ruidoBrasas.scrollSpeed = 0.5f;
        ruidoBrasas.damping = true;

        var tamBrasas = sistemaBrasas.sizeOverLifetime;
        tamBrasas.enabled = true;
        AnimationCurve curvaTamBrasas = new AnimationCurve();
        curvaTamBrasas.AddKey(0.0f, 0.5f);
        curvaTamBrasas.AddKey(0.3f, 1.0f);
        curvaTamBrasas.AddKey(1.0f, 0.0f);
        tamBrasas.size = new ParticleSystem.MinMaxCurve(1f, curvaTamBrasas);

        var colorBrasas = sistemaBrasas.colorOverLifetime;
        colorBrasas.enabled = true;
        Gradient gradBrasas = new Gradient();
        gradBrasas.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.52f, 0.15f),
                new GradientAlphaKey(0.42f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorBrasas.color = gradBrasas;

        var renderBrasas = objBrasas.GetComponent<ParticleSystemRenderer>();
        renderBrasas.renderMode = ParticleSystemRenderMode.Billboard;
        Material matBrasas = new Material(shaderParticulas);
        matBrasas.mainTexture = CrearTexturaChispaBrillante();
        renderBrasas.material = matBrasas;
        sistemaBrasas.Play();

        // 4. Sistema de Anillo de Pulso en el Suelo/Agua alrededor del monstruo
        GameObject objPulso = new GameObject("ParticulasPulsoTerror");
        objPulso.transform.SetParent(contenedorAura.transform, false);
        objPulso.transform.localPosition = Vector3.zero;
        sistemaPulsoAura = objPulso.AddComponent<ParticleSystem>();
        sistemaPulsoAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mainPulso = sistemaPulsoAura.main;
        mainPulso.playOnAwake = false;
        mainPulso.loop = false;
        mainPulso.simulationSpace = ParticleSystemSimulationSpace.World;
        mainPulso.scalingMode = ParticleSystemScalingMode.Local;
        mainPulso.startLifetime = 0.9f;
        mainPulso.startSpeed = 0f;
        mainPulso.startSize = 2.4f;
        mainPulso.gravityModifier = 0f;
        mainPulso.startColor = colorAuraPatrulla;
        mainPulso.maxParticles = 40;

        var emisionPulso = sistemaPulsoAura.emission;
        emisionPulso.enabled = false;

        var formaPulso = sistemaPulsoAura.shape;
        formaPulso.enabled = false;

        var tamPulso = sistemaPulsoAura.sizeOverLifetime;
        tamPulso.enabled = true;
        AnimationCurve curvaTamPulso = new AnimationCurve();
        curvaTamPulso.AddKey(0.0f, 0.18f);
        curvaTamPulso.AddKey(0.6f, 0.75f);
        curvaTamPulso.AddKey(1.0f, 1.0f);
        tamPulso.size = new ParticleSystem.MinMaxCurve(1f, curvaTamPulso);

        var colorPulso = sistemaPulsoAura.colorOverLifetime;
        colorPulso.enabled = true;
        Gradient gradPulso = new Gradient();
        gradPulso.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.48f, 0.15f),
                new GradientAlphaKey(0.20f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorPulso.color = gradPulso;

        var renderPulso = objPulso.GetComponent<ParticleSystemRenderer>();
        renderPulso.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        Material matPulso = new Material(shaderParticulas);
        matPulso.mainTexture = CrearTexturaAnilloAura();
        renderPulso.material = matPulso;
    }

    // Actualiza en tiempo real la luz, el humo, las brasas y los anillos de energía según el estado del monstruo
    private void ActualizarAuraPesadilla()
    {
        bool modoFuria = persiguiendo || enSecuenciaAtrapar;

        Color colorPersecucionActual = modoAgresivoActivo
            ? colorAuraPersecucion
            : Color.Lerp(colorAuraInvestigando, colorAuraPersecucion, 0.35f);

        Color colorObjetivo = modoFuria
            ? colorPersecucionActual
            : (investigando ? colorAuraInvestigando : colorAuraPatrulla);

        // 1. Actualizar Luz 3D atmosférica (suave para no quemar ni ocultar el modelo 3D)
        if (luzAura != null)
        {
            luzAura.color = Color.Lerp(luzAura.color, colorObjetivo, Time.deltaTime * 6f);

            float frecLatido = modoFuria ? 9f : (investigando ? 4.5f : 2.0f);
            float onda = 0.5f + 0.5f * Mathf.Sin(Time.time * frecLatido);
            float intBase = modoFuria ? intensidadLuzPersecucion : (investigando ? 1.15f : intensidadLuzPatrulla);
            float intExtra = modoFuria ? 0.48f * onda : 0.18f * onda;

            luzAura.intensity = Mathf.Lerp(luzAura.intensity, intBase + intExtra, Time.deltaTime * 8f);
            luzAura.range = Mathf.Lerp(luzAura.range, modoFuria ? 7.5f : 5.5f, Time.deltaTime * 4f);
        }

        // 2. Brillo Emisivo muy sutil en el cuerpo para preservar todos los detalles y sombras del monstruo
        if (rendererMonstruo != null && rendererMonstruo.material != null)
        {
            Color colorCuerpo = modoFuria
                ? Color.Lerp(colorBaseOriginalMonstruo, new Color(0.85f, 0.18f, 0.18f), 0.18f)
                : (investigando ? Color.Lerp(colorBaseOriginalMonstruo, colorAuraInvestigando, 0.10f) : colorBaseOriginalMonstruo);

            if (rendererMonstruo.material.HasProperty("_BaseColor"))
                rendererMonstruo.material.SetColor("_BaseColor", colorCuerpo);
            else if (rendererMonstruo.material.HasProperty("_Color"))
                rendererMonstruo.material.color = colorCuerpo;

            if (rendererMonstruo.material.HasProperty("_EmissionColor"))
            {
                float fuerzaEmision = modoFuria ? 0.24f : (investigando ? 0.12f : 0.04f);
                rendererMonstruo.material.SetColor("_EmissionColor", colorObjetivo * fuerzaEmision);
            }
        }

        // 3. Actualizar Humo Oscuro / Miasma (discreto para no tapar la silueta)
        if (sistemaHumo != null)
        {
            var mainHumo = sistemaHumo.main;
            mainHumo.startColor = modoFuria
                ? new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.02f, 0.03f, 0.48f), new Color(0.36f, 0.04f, 0.06f, 0.42f))
                : (investigando
                    ? new ParticleSystem.MinMaxGradient(new Color(0.18f, 0.10f, 0.03f, 0.36f), new Color(0.10f, 0.07f, 0.04f, 0.32f))
                    : new ParticleSystem.MinMaxGradient(new Color(0.05f, 0.09f, 0.14f, 0.32f), new Color(0.08f, 0.15f, 0.20f, 0.28f)));

            var emisionHumo = sistemaHumo.emission;
            emisionHumo.rateOverTime = modoFuria ? 22f : (investigando ? 14f : 9f);
        }

        // 4. Actualizar Brasas / Chispas de Furia (más finas y menos cegadoras)
        if (sistemaBrasas != null)
        {
            var mainBrasas = sistemaBrasas.main;
            if (modoFuria)
            {
                mainBrasas.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.92f, 0.16f, 0.16f, 0.70f),
                    new Color(0.95f, 0.55f, 0.18f, 0.65f)
                );
                mainBrasas.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            }
            else if (investigando)
            {
                mainBrasas.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(colorAuraInvestigando.r, colorAuraInvestigando.g, colorAuraInvestigando.b, 0.62f),
                    new Color(0.95f, 0.78f, 0.30f, 0.55f)
                );
                mainBrasas.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            }
            else
            {
                mainBrasas.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(colorAuraPatrulla.r, colorAuraPatrulla.g, colorAuraPatrulla.b, 0.55f),
                    new Color(0.55f, 0.82f, 0.92f, 0.50f)
                );
                mainBrasas.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            }

            var emisionBrasas = sistemaBrasas.emission;
            emisionBrasas.rateOverTime = modoFuria ? 26f : (investigando ? 14f : 8f);
        }

        // 5. Emitir Anillos de Pulso sutiles en el Suelo/Agua bajo el monstruo
        if (sistemaPulsoAura != null && Time.time >= tiempoSiguientePulsoAura)
        {
            float intervaloPulso = modoFuria ? 0.45f : (investigando ? 0.85f : 1.40f);
            tiempoSiguientePulsoAura = Time.time + intervaloPulso;

            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(transform.position.x, 0.875f, transform.position.z),
                startSize = modoFuria ? 3.9f : (investigando ? 3.1f : 2.5f),
                startLifetime = modoFuria ? 0.75f : 1.05f,
                startColor = new Color(colorObjetivo.r, colorObjetivo.g, colorObjetivo.b, modoFuria ? 0.44f : 0.28f)
            };
            sistemaPulsoAura.Emit(ep, 1);
        }
    }

    private Texture2D CrearTexturaHumoSuave()
    {
        int res = 128;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float centro = (res - 1) * 0.5f;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float dx = (x - centro) / centro;
                float dy = (y - centro) / centro;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float f = 1f - (d * d);
                float alpha = f * f * f * 0.75f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private Texture2D CrearTexturaChispaBrillante()
    {
        int res = 64;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float centro = (res - 1) * 0.5f;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float dx = (x - centro) / centro;
                float dy = (y - centro) / centro;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float nucleo = Mathf.Exp(-d * d * 8f);
                float halo = Mathf.Pow(1f - d, 2.2f);
                float alpha = Mathf.Clamp01(nucleo + halo * 0.65f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private Texture2D CrearTexturaAnilloAura()
    {
        int res = 128;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float centro = (res - 1) * 0.5f;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float dx = (x - centro) / centro;
                float dy = (y - centro) / centro;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d >= 1f)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                float anillo = Mathf.Exp(-Mathf.Pow((d - 0.80f) / 0.08f, 2f));
                float haloInterno = 0.35f * Mathf.Exp(-Mathf.Pow((d - 0.52f) / 0.12f, 2f));
                float borde = Mathf.Clamp01((1f - d) * 8f);
                float alpha = Mathf.Clamp01((anillo + haloInterno) * borde);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }
}