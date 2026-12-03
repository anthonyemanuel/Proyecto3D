using UnityEngine;

[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(AudioLowPassFilter))]
public class MonsterSonido : MonoBehaviour
{
    [Header("Sonidos")]
    public AudioClip sonidoRugido;    // Cuando patrulla
    public AudioClip sonidoGrito;     // Cuando te persigue
    public AudioClip sonidoAtrapar;   // Cuando te atrapa
    [Range(0f, 1f)] public float volumen = 0.8f;
    [Range(0f, 1f)] public float volumenGrito = 1f;
    [Range(0f, 1f)] public float volumenAtrapar = 1f;

    [Header("Rugido al patrullar (segundos, al azar entre estos dos valores)")]
    public float tiempoMinimo = 6f;
    public float tiempoMaximo = 15f;

    [Header("Grito al perseguir (segundos, al azar entre estos dos valores)")]
    public float tiempoMinimoGrito = 2f;
    public float tiempoMaximoGrito = 4f;

    [Header("Cuando te atrapa")]
    [Tooltip("Si el monstruo está a menos de esta distancia mientras te persigue, cuenta como atrapado")]
    public float distanciaAtrapar = 1.5f;

    [Header("Realismo del sonido 3D")]
    public float distanciaMinima = 2.5f;
    public float distanciaMaxima = 22f;
    [Tooltip("Curvatura de caída progresiva del sonido (1 = lineal, 1.8 = progresivo natural hasta silencio total en distanciaMaxima)")]
    [Range(1f, 3.5f)] public float exponenteCaida = 1.8f;
    [Range(0f, 1f)] public float efectoDoppler = 0f;

    [Header("Oclusión Acústica por Paredes")]
    public bool activarOclusionParedes = true;
    public LayerMask capasParedes = ~0;
    public float alturaOido = 1.35f;
    [Range(0f, 1f)] public float volumenUnaPared = 0.32f;
    [Range(0f, 1f)] public float volumenVariasParedes = 0.10f;
    public float frecuenciaDespejada = 22000f;
    public float frecuenciaUnaPared = 720f;
    public float frecuenciaVariasParedes = 360f;
    public float velocidadTransicionOclusion = 6.5f;

    public float FactorProximidadActual { get; private set; }
    public int ParedesEntreMedio { get; private set; }

    private AudioSource fuente;
    private AudioSource fuenteScreamer;
    private AudioLowPassFilter filtroPasoBajo;
    private Transform jugador;
    private DetectorAgua detectorAgua;
    private bool enPersecucion = false;
    private bool yaAtrapo = false;
    private float tiempoSiguiente;
    private float proximoCheckOclusion;
    private float objetivoVolumenOclusion = 1f;
    private float objetivoFrecuenciaOclusion = 22000f;
    private readonly RaycastHit[] hitsBuffer = new RaycastHit[16];
    private readonly Collider[] collidersContados = new Collider[16];

    void Awake()
    {
        fuente = GetComponent<AudioSource>();
        filtroPasoBajo = GetComponent<AudioLowPassFilter>();
        if (filtroPasoBajo == null) filtroPasoBajo = gameObject.AddComponent<AudioLowPassFilter>();

        if (fuente != null)
        {
            fuente.Stop();
            fuente.playOnAwake = false;
            fuente.loop = false;
            fuente.clip = null;
        }

        // Fuente 2D exclusiva para el impacto del screamer (sin atenuación ni oclusión por paredes)
        fuenteScreamer = gameObject.AddComponent<AudioSource>();
        fuenteScreamer.playOnAwake = false;
        fuenteScreamer.loop = false;
        fuenteScreamer.spatialBlend = 0f;
        fuenteScreamer.bypassEffects = true;
        fuenteScreamer.bypassListenerEffects = true;
        fuenteScreamer.volume = 1f;

        ConfigurarAudio3D();
    }

    void OnValidate()
    {
        if (fuente == null) fuente = GetComponent<AudioSource>();
        if (filtroPasoBajo == null) filtroPasoBajo = GetComponent<AudioLowPassFilter>();
        ConfigurarAudio3D();
    }

    void Start()
    {
        if (fuente == null) fuente = GetComponent<AudioSource>();
        if (filtroPasoBajo == null) filtroPasoBajo = GetComponent<AudioLowPassFilter>();
        ConfigurarAudio3D();

        GameObject objJugador = GameObject.FindGameObjectWithTag("Player");
        if (objJugador != null)
        {
            jugador = objJugador.transform;
            detectorAgua = objJugador.GetComponent<DetectorAgua>();
        }

        ElegirSiguienteSonido();
    }

    /// <summary>
    /// Configura el AudioSource en modo 3D CustomRolloff con caída progresiva hasta 0 exacto en distanciaMaxima
    /// y deja el filtro paso-bajo de oclusión en estado base limpio.
    /// </summary>
    public void ConfigurarAudio3D()
    {
        if (fuente == null) return;

        distanciaMinima = Mathf.Max(0.5f, distanciaMinima);
        distanciaMaxima = Mathf.Max(distanciaMinima + 1f, distanciaMaxima);

        fuente.playOnAwake = false;
        fuente.loop = false;
        fuente.clip = null;
        fuente.volume = 1f;
        fuente.spatialBlend = 1f;
        fuente.spread = 0f;
        fuente.dopplerLevel = efectoDoppler;
        fuente.minDistance = distanciaMinima;
        fuente.maxDistance = distanciaMaxima;
        fuente.rolloffMode = AudioRolloffMode.Custom;
        fuente.SetCustomCurve(AudioSourceCurveType.CustomRolloff, ConstruirCurvaProgresiva());

        if (filtroPasoBajo != null)
        {
            filtroPasoBajo.cutoffFrequency = frecuenciaDespejada;
            filtroPasoBajo.lowpassResonanceQ = 1f;
        }
    }

    private AnimationCurve ConstruirCurvaProgresiva()
    {
        float tMin = Mathf.Clamp(distanciaMinima / distanciaMaxima, 0.01f, 0.9f);
        const int segmentos = 10;
        Keyframe[] keys = new Keyframe[segmentos + 2];

        keys[0] = new Keyframe(0f, 1f, 0f, 0f);
        keys[1] = new Keyframe(tMin, 1f, 0f, 0f);

        for (int i = 1; i <= segmentos; i++)
        {
            float u = (float)i / segmentos;
            float t = Mathf.Lerp(tMin, 1f, u);
            float val = (i == segmentos) ? 0f : Mathf.Pow(1f - u, exponenteCaida);
            keys[i + 1] = new Keyframe(t, val);
        }

        AnimationCurve curva = new AnimationCurve(keys);
        for (int i = 2; i < keys.Length - 1; i++)
        {
            curva.SmoothTangents(i, 0f);
        }

        Keyframe last = curva[curva.length - 1];
        last.value = 0f;
        last.outTangent = 0f;
        curva.MoveKey(curva.length - 1, last);
        return curva;
    }

    /// <summary>
    /// Dispara el golpe sonoro 2D del screamer cuando el monstruo atrapa al jugador.
    /// Evita duplicar el sonido normal de atrapado en el mismo ataque.
    /// </summary>
    public void ReproducirScreamer()
    {
        yaAtrapo = true;
        if (fuente != null) fuente.Stop();

        if (fuenteScreamer != null)
        {
            fuenteScreamer.Stop();
            fuenteScreamer.pitch = 1.0f;
            if (sonidoAtrapar != null)
            {
                fuenteScreamer.PlayOneShot(sonidoAtrapar, Mathf.Clamp01(volumenAtrapar));
            }
            if (sonidoGrito != null)
            {
                fuenteScreamer.pitch = 1.08f;
                fuenteScreamer.PlayOneShot(sonidoGrito, Mathf.Clamp01(volumenGrito * 0.65f));
            }
            else if (sonidoRugido != null)
            {
                fuenteScreamer.pitch = 1.12f;
                fuenteScreamer.PlayOneShot(sonidoRugido, Mathf.Clamp01(volumen * 0.65f));
            }
        }
        else if (fuente != null && sonidoAtrapar != null)
        {
            fuente.PlayOneShot(sonidoAtrapar, volumenAtrapar);
        }

        ElegirSiguienteSonido();
    }

    public float CalcularFactorDistancia(float distancia)
    {
        if (distancia <= distanciaMinima) return 1f;
        if (distancia >= distanciaMaxima) return 0f;
        float t = Mathf.InverseLerp(distanciaMinima, distanciaMaxima, distancia);
        return Mathf.Pow(1f - t, exponenteCaida);
    }

    void Update()
    {
        if (detectorAgua == null || jugador == null || fuente == null) return;

        float distancia = Vector3.Distance(transform.position, jugador.position);
        FactorProximidadActual = CalcularFactorDistancia(distancia);
        ActualizarOclusionParedes(distancia);

        bool bloqueadoLejos = activarOclusionParedes && ParedesEntreMedio >= 2 && distancia > distanciaMaxima * 0.72f;
        bool persiguiendo = detectorAgua.estaEnAgua;
        float rangoAudibleGrito = distanciaMaxima * 1.1f;

        // Si cambió el estado (empieza o termina la persecución)
        if (persiguiendo != enPersecucion)
        {
            enPersecucion = persiguiendo;
            yaAtrapo = false;
            fuente.Stop(); // Corta el sonido anterior

            if (enPersecucion)
            {
                if (!bloqueadoLejos && distancia <= rangoAudibleGrito)
                {
                    ReproducirGrito();   // Grita apenas empieza a perseguir si está en rango audible
                    ElegirSiguienteSonido();
                }
                else
                {
                    tiempoSiguiente = Time.time + 0.6f; // Espera a acercarse al umbral audible
                }
            }
            else
            {
                ElegirSiguienteSonido();
            }
            return;
        }

        // Sonido de atrapar: una sola vez cada vez que te alcanza
        if (enPersecucion)
        {
            if (!yaAtrapo && distancia <= distanciaAtrapar)
            {
                yaAtrapo = true;
                fuente.Stop();
                if (sonidoAtrapar != null)
                {
                    fuente.PlayOneShot(sonidoAtrapar, volumenAtrapar);
                }
                ElegirSiguienteSonido();
                return;
            }
            else if (yaAtrapo && distancia > distanciaAtrapar * 2f)
            {
                yaAtrapo = false; // Se alejó: puede volver a atraparte
            }
        }

        // Si ya pasó el tiempo, suena solo si está dentro del rango audible
        if (Time.time >= tiempoSiguiente)
        {
            if (enPersecucion)
            {
                if (!yaAtrapo)
                {
                    if (!bloqueadoLejos && distancia <= rangoAudibleGrito)
                    {
                        ReproducirGrito();
                        ElegirSiguienteSonido();
                    }
                    else
                    {
                        tiempoSiguiente = Time.time + 0.6f;
                    }
                }
                else
                {
                    ElegirSiguienteSonido();
                }
            }
            else
            {
                if (sonidoRugido != null && !bloqueadoLejos && distancia < distanciaMaxima)
                {
                    fuente.PlayOneShot(sonidoRugido, volumen);
                }
                ElegirSiguienteSonido();
            }
        }
    }

    private void ActualizarOclusionParedes(float distanciaHorizontal)
    {
        if (!activarOclusionParedes || distanciaHorizontal > distanciaMaxima * 1.25f)
        {
            ParedesEntreMedio = 0;
            objetivoVolumenOclusion = 1f;
            objetivoFrecuenciaOclusion = frecuenciaDespejada;
        }
        else if (Time.time >= proximoCheckOclusion)
        {
            proximoCheckOclusion = Time.time + 0.08f;
            ParedesEntreMedio = EvaluarParedesEntre(transform.position, jugador.position);

            if (ParedesEntreMedio <= 0)
            {
                objetivoVolumenOclusion = 1f;
                objetivoFrecuenciaOclusion = frecuenciaDespejada;
            }
            else if (ParedesEntreMedio == 1)
            {
                objetivoVolumenOclusion = volumenUnaPared;
                objetivoFrecuenciaOclusion = frecuenciaUnaPared;
            }
            else
            {
                objetivoVolumenOclusion = volumenVariasParedes;
                objetivoFrecuenciaOclusion = frecuenciaVariasParedes;
            }
        }

        float dt = Time.deltaTime * velocidadTransicionOclusion;
        fuente.volume = Mathf.Lerp(fuente.volume, objetivoVolumenOclusion, dt);
        if (filtroPasoBajo != null)
        {
            filtroPasoBajo.cutoffFrequency = Mathf.Lerp(filtroPasoBajo.cutoffFrequency, objetivoFrecuenciaOclusion, dt);
        }
    }

    /// <summary>
    /// Cuenta cuántas paredes u obstáculos sólidos hay entre dos puntos sin contar agua, plataformas ni basura.
    /// </summary>
    public int EvaluarParedesEntre(Vector3 posOrigen, Vector3 posDestino)
    {
        Vector3 inicio = posOrigen + Vector3.up * alturaOido;
        Vector3 fin = posDestino + Vector3.up * alturaOido;
        Vector3 delta = fin - inicio;
        float dist = delta.magnitude;
        if (dist <= 0.25f) return 0;

        Vector3 dir = delta / dist;
        int hitCount = Physics.RaycastNonAlloc(inicio, dir, hitsBuffer, dist, capasParedes, QueryTriggerInteraction.Ignore);
        int uniqCount = 0;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = hitsBuffer[i].collider;
            if (col == null) continue;
            if (col.transform.IsChildOf(transform)) continue;
            if (jugador != null && col.transform.IsChildOf(jugador)) continue;
            if (col.CompareTag("Agua") || col.CompareTag("SueloSeguro") || col.CompareTag("Basura") || col.CompareTag("Player")) continue;
            if (col.GetComponentInParent<TrashItem>() != null || col.GetComponentInParent<BinController>() != null || col.GetComponentInParent<PlataformaMovil>() != null) continue;

            bool repetido = false;
            for (int c = 0; c < uniqCount; c++)
            {
                if (collidersContados[c] == col)
                {
                    repetido = true;
                    break;
                }
            }
            if (!repetido && uniqCount < collidersContados.Length)
            {
                collidersContados[uniqCount] = col;
                uniqCount++;
            }
        }

        return uniqCount;
    }

    void ReproducirGrito()
    {
        if (sonidoGrito != null && fuente != null)
        {
            fuente.PlayOneShot(sonidoGrito, volumenGrito);
        }
    }

    void ElegirSiguienteSonido()
    {
        if (enPersecucion)
        {
            tiempoSiguiente = Time.time + Random.Range(tiempoMinimoGrito, tiempoMaximoGrito);
        }
        else
        {
            tiempoSiguiente = Time.time + Random.Range(tiempoMinimo, tiempoMaximo);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.90f, 0.70f, 0.35f, 0.45f);
        Gizmos.DrawWireSphere(transform.position, distanciaMaxima);
        Gizmos.color = new Color(0.85f, 0.25f, 0.20f, 0.65f);
        Gizmos.DrawWireSphere(transform.position, distanciaMinima);
    }
}