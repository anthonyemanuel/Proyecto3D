using UnityEngine;

[RequireComponent(typeof(AudioSource))]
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

    public float FactorProximidadActual { get; private set; }

    private AudioSource fuente;
    private Transform jugador;
    private DetectorAgua detectorAgua;
    private bool enPersecucion = false;
    private bool yaAtrapo = false;
    private float tiempoSiguiente;

    void Awake()
    {
        fuente = GetComponent<AudioSource>();
        if (fuente != null)
        {
            fuente.Stop();
            fuente.playOnAwake = false;
            fuente.loop = false;
            fuente.clip = null;
        }
        ConfigurarAudio3D();
    }

    void OnValidate()
    {
        if (fuente == null) fuente = GetComponent<AudioSource>();
        ConfigurarAudio3D();
    }

    void Start()
    {
        if (fuente == null) fuente = GetComponent<AudioSource>();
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
    /// Configura el AudioSource en modo 3D CustomRolloff con caída progresiva hasta 0 exacto en distanciaMaxima.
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
                if (distancia <= rangoAudibleGrito)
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
                    if (distancia <= rangoAudibleGrito)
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
                if (sonidoRugido != null && distancia < distanciaMaxima)
                {
                    fuente.PlayOneShot(sonidoRugido, volumen);
                }
                ElegirSiguienteSonido();
            }
        }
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