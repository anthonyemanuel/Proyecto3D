using System;
using System.Collections;
using UnityEngine;
using TMPro;
using SneakyRecycling.UI;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("UI y Puntuación")]
    public TextMeshProUGUI textoPuntajeUI;

    [Header("Objetivo del Nivel")]
    [Tooltip("Meta por defecto si la escena no configura fases múltiples.")]
    public int basurasMetaNivel = 2;
    [Tooltip("Breve pausa tras el último objetivo para apreciar las partículas antes de abrir la ventana de victoria.")]
    public float retrasoVentanaVictoria = 0.95f;

    // Progresión por fases conectadas (configurada automáticamente por ProgresionFasesController)
    private bool usarProgresionFases = false;
    private bool requierePortalFinal = true;
    private int[] metasPorFase = new int[] { 2 };
    private int[] recicladasPorFase = new int[] { 0 };
    private int faseActual = 1;

    private int puntajeActual = 0;
    private int basurasRecicladas = 0;
    private float tiempoInicioPartida = 0f;
    private float tiempoFinPartida = -1f;
    private bool nivelCompletado = false;

    public event Action<int> OnFaseDesbloqueada;

    public int PuntajeActual => puntajeActual;
    public int BasurasRecicladas => basurasRecicladas;
    public int BasurasMetaNivel => usarProgresionFases ? ObtenerMetaTotalFases() : Mathf.Max(1, basurasMetaNivel);
    public bool UsarProgresionFases => usarProgresionFases;
    public int FaseActual => faseActual;
    public int TotalFasesReciclaje => metasPorFase != null ? metasPorFase.Length : 1;
    public bool EnFaseFinal => usarProgresionFases && faseActual > TotalFasesReciclaje;

    public int BasurasRecicladasFase
    {
        get
        {
            if (!usarProgresionFases) return basurasRecicladas;
            int idx = faseActual - 1;
            if (idx < 0 || idx >= recicladasPorFase.Length) return BasurasRecicladas;
            return recicladasPorFase[idx];
        }
    }

    public int BasurasMetaFase
    {
        get
        {
            if (!usarProgresionFases) return Mathf.Max(1, basurasMetaNivel);
            int idx = faseActual - 1;
            if (idx < 0 || idx >= metasPorFase.Length) return 0;
            return metasPorFase[idx];
        }
    }

    public bool NivelCompletado => nivelCompletado;
    public float TiempoPartida => tiempoFinPartida >= 0f
        ? tiempoFinPartida
        : Mathf.Max(0f, Time.time - tiempoInicioPartida);

    public static GameManager AsegurarInstancia()
    {
        if (Instance != null) return Instance;

        GameManager existente = FindFirstObjectByType<GameManager>();
        if (existente != null) return existente;

        GameObject go = new GameObject("GameManager");
        return go.AddComponent<GameManager>();
    }

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        tiempoInicioPartida = Time.time;
        tiempoFinPartida = -1f;
        nivelCompletado = false;
    }

    void Start()
    {
        ActualizarTextoUI();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// Activa el modo de progresión conectada por fases (ej: Fase 1 = 2, Fase 2 = 3, Fase 3 = 3, luego Portal Final).
    /// </summary>
    public void ConfigurarProgresionFases(int[] metasFases, bool conPortalFinal = true)
    {
        if (metasFases == null || metasFases.Length == 0) return;

        usarProgresionFases = true;
        requierePortalFinal = conPortalFinal;
        metasPorFase = new int[metasFases.Length];
        recicladasPorFase = new int[metasFases.Length];
        for (int i = 0; i < metasFases.Length; i++)
        {
            metasPorFase[i] = Mathf.Max(1, metasFases[i]);
            recicladasPorFase[i] = 0;
        }

        faseActual = 1;
        basurasMetaNivel = ObtenerMetaTotalFases();
    }

    public int ObtenerRecicladasDeFase(int numeroFase)
    {
        int idx = numeroFase - 1;
        if (idx < 0 || recicladasPorFase == null || idx >= recicladasPorFase.Length) return 0;
        return recicladasPorFase[idx];
    }

    public int ObtenerMetaDeFase(int numeroFase)
    {
        int idx = numeroFase - 1;
        if (idx < 0 || metasPorFase == null || idx >= metasPorFase.Length) return 0;
        return metasPorFase[idx];
    }

    private int ObtenerMetaTotalFases()
    {
        int suma = 0;
        if (metasPorFase != null)
        {
            for (int i = 0; i < metasPorFase.Length; i++) suma += metasPorFase[i];
        }
        return Mathf.Max(1, suma);
    }

    public void SumarPuntos(int cantidad)
    {
        puntajeActual += cantidad;
        ActualizarTextoUI();
        Debug.Log("¡Puntaje actual: " + puntajeActual + "!");
    }

    /// <summary>
    /// Registra una basura reciclada asociándola a su fase y desbloquea automáticamente la siguiente fase al completar la meta.
    /// Devuelve true si este depósito desbloqueó una nueva fase.
    /// </summary>
    public bool RegistrarBasuraReciclada(TrashItem item, int puntos = 10)
    {
        SumarPuntos(puntos);
        basurasRecicladas++;

        if (!usarProgresionFases)
        {
            if (!nivelCompletado && basurasRecicladas >= Mathf.Max(1, basurasMetaNivel))
            {
                nivelCompletado = true;
                tiempoFinPartida = Mathf.Max(0f, Time.time - tiempoInicioPartida);
                StartCoroutine(MostrarVictoriaTrasCelebracion());
            }
            return false;
        }

        int faseItem = item != null ? Mathf.Clamp(item.fasePerteneciente, 1, metasPorFase.Length) : Mathf.Clamp(faseActual, 1, metasPorFase.Length);
        int idxFase = faseItem - 1;
        recicladasPorFase[idxFase]++;

        bool desbloqueoAlgo = false;

        // Revisar si la fase actual (y posibles fases ya completas en cadena) quedó lista para habilitar la siguiente
        while (faseActual <= metasPorFase.Length && recicladasPorFase[faseActual - 1] >= metasPorFase[faseActual - 1])
        {
            int nuevaFase = faseActual + 1;
            faseActual = nuevaFase;
            desbloqueoAlgo = true;

            // Bonus de puntos por completar la fase
            SumarPuntos(25);

            OnFaseDesbloqueada?.Invoke(nuevaFase);

            // Si no se requiere portal final y completamos la última fase, disparar victoria
            if (!requierePortalFinal && faseActual > metasPorFase.Length && !nivelCompletado)
            {
                nivelCompletado = true;
                tiempoFinPartida = Mathf.Max(0f, Time.time - tiempoInicioPartida);
                StartCoroutine(MostrarVictoriaTrasCelebracion());
                break;
            }
        }

        return desbloqueoAlgo;
    }

    /// <summary>
    /// Sobrecarga compatible con scripts previos.
    /// </summary>
    public void RegistrarBasuraReciclada(int puntos = 10)
    {
        RegistrarBasuraReciclada(null, puntos);
    }

    /// <summary>
    /// Dispara la victoria completa del juego cuando el jugador alcanza el Portal de Escape del 4.º Nivel.
    /// </summary>
    public void CompletarJuegoPorMetaFinal(int bonusPuntos = 50)
    {
        if (nivelCompletado) return;
        nivelCompletado = true;
        if (bonusPuntos > 0) SumarPuntos(bonusPuntos);
        tiempoFinPartida = Mathf.Max(0f, Time.time - tiempoInicioPartida);
        StartCoroutine(MostrarVictoriaTrasCelebracion());
    }

    public void CongelarTiempoPorDerrota()
    {
        if (tiempoFinPartida < 0f)
        {
            tiempoFinPartida = Mathf.Max(0f, Time.time - tiempoInicioPartida);
        }
    }

    public static string FormatearTiempo(float segundos)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(segundos));
        int min = total / 60;
        int seg = total % 60;
        return min.ToString("00") + ":" + seg.ToString("00");
    }

    public static string ObtenerRango(int vidasRestantes, int vidasMaximas)
    {
        if (vidasRestantes >= vidasMaximas) return "S";
        if (vidasRestantes == vidasMaximas - 1) return "A";
        return "B";
    }

    private IEnumerator MostrarVictoriaTrasCelebracion()
    {
        float espera = Mathf.Max(0.2f, retrasoVentanaVictoria);
        float fin = Time.unscaledTime + espera;
        while (Time.unscaledTime < fin)
        {
            yield return null;
        }

        // Si el jugador perdió justo en ese instante, no superponer victoria sobre Game Over
        MonsterAI ai = FindFirstObjectByType<MonsterAI>();
        if (ai != null && ai.JuegoTerminado) yield break;

        if (MenuPausaJuegoController.Instance != null)
        {
            MenuPausaJuegoController.MostrarNivelCompletado(puntajeActual);
        }
        else
        {
            VidasHUDController.MostrarFallbackNivelCompletado(puntajeActual);
        }
    }

    void ActualizarTextoUI()
    {
        if (textoPuntajeUI != null)
        {
            textoPuntajeUI.text = "Puntaje: " + puntajeActual;
        }
    }
}
