using System.Collections;
using UnityEngine;
using TMPro;
using SneakyRecycling.UI;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("UI y Puntuación")]
    public TextMeshProUGUI textoPuntajeUI;

    [Header("Objetivo del Nivel 1")]
    [Tooltip("Cantidad de basuras recicladas correctamente para completar el Nivel 1.")]
    public int basurasMetaNivel = 2;
    [Tooltip("Breve pausa tras el último depósito para apreciar las partículas antes de abrir la ventana de victoria.")]
    public float retrasoVentanaVictoria = 0.95f;

    private int puntajeActual = 0;
    private int basurasRecicladas = 0;
    private float tiempoInicioPartida = 0f;
    private float tiempoFinPartida = -1f;
    private bool nivelCompletado = false;

    public int PuntajeActual => puntajeActual;
    public int BasurasRecicladas => basurasRecicladas;
    public int BasurasMetaNivel => Mathf.Max(1, basurasMetaNivel);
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

    public void SumarPuntos(int cantidad)
    {
        puntajeActual += cantidad;
        ActualizarTextoUI();
        Debug.Log("¡Puntaje actual: " + puntajeActual + "!");
    }

    /// <summary>
    /// Registra una basura depositada correctamente, suma puntos y dispara la victoria
    /// al alcanzar la meta del Nivel 1 (por defecto las 2 basuras).
    /// </summary>
    public void RegistrarBasuraReciclada(int puntos = 10)
    {
        SumarPuntos(puntos);
        basurasRecicladas++;

        if (!nivelCompletado && basurasRecicladas >= BasurasMetaNivel)
        {
            nivelCompletado = true;
            tiempoFinPartida = Mathf.Max(0f, Time.time - tiempoInicioPartida);
            StartCoroutine(MostrarVictoriaTrasCelebracion());
        }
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
