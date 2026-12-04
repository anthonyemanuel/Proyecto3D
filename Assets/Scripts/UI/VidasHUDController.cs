using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SneakyRecycling.UI
{
    /// <summary>
    /// HUD superior derecho de vidas diseñado con la misma estética del menú y de WaterAlertHUDController
    /// (tarjeta oscura cálida obsidiana, borde bronce antiguo, barra de acento izquierda, fuente Barlow
    /// y corazones vectoriales esculpidos en alta definición con animaciones suaves de daño y latido).
    /// No muestra advertencias duplicadas de agua/monstruo (gestionadas por WaterAlertHUDController).
    /// </summary>
    public class VidasHUDController : MonoBehaviour
    {
        public static VidasHUDController Instance { get; private set; }

        // Paleta oficial del menú y WaterAlertHUDController (obsidiana cálida, bronce antiguo y carmesí)
        private static readonly Color BgNormalColor = new Color(0.086f, 0.075f, 0.063f, 0.90f);
        private static readonly Color BgDangerColor = new Color(0.114f, 0.047f, 0.043f, 0.93f);
        private static readonly Color OutlineBronzeColor = new Color(0.549f, 0.427f, 0.275f, 0.72f);
        private static readonly Color AccentGoldColor = new Color(0.847f, 0.659f, 0.357f, 1.0f);
        private static readonly Color AccentGoldBrightColor = new Color(0.949f, 0.808f, 0.518f, 1.0f);
        private static readonly Color DangerAccentColor = new Color(0.851f, 0.239f, 0.212f, 1.0f);
        private static readonly Color DangerBrightColor = new Color(0.949f, 0.408f, 0.357f, 1.0f);
        private static readonly Color SuccessBgColor = new Color(0.055f, 0.102f, 0.076f, 0.93f);
        private static readonly Color SuccessAccentColor = new Color(0.243f, 0.788f, 0.486f, 1.0f);
        private static readonly Color SuccessBrightColor = new Color(0.451f, 0.945f, 0.659f, 1.0f);
        private static readonly Color WarnBgColor = new Color(0.102f, 0.078f, 0.051f, 0.93f);
        private static readonly Color PhaseBgColor = new Color(0.066f, 0.086f, 0.074f, 0.95f);
        private static readonly Color PhaseFinalBgColor = new Color(0.102f, 0.082f, 0.048f, 0.96f);
        private static readonly Color TextPrimaryColor = new Color(0.937f, 0.902f, 0.835f, 1.0f);
        private static readonly Color TextMutedColor = new Color(0.780f, 0.690f, 0.560f, 0.92f);

        private MonsterAI monsterAI;
        private PlayerController playerController;
        private CanvasGroup vidasGroup;
        private RectTransform vidasPanelRect;
        private Image vidasBgImage;
        private Image vidasOutlineImage;
        private Image vidasLeftBarImage;
        private TMP_Text vidasLabelText;
        private TMP_Text vidasCountText;
        private Image[] heartImages;
        private RectTransform[] heartRects;
        private Vector2 vidasBasePos;

        // Aviso breve y cohesivo únicamente cuando el monstruo atrapa al jugador o al caer al ácido
        private CanvasGroup atrapadoGroup;
        private Image atrapadoOutlineImage;
        private TMP_Text atrapadoSubText;

        // Flash tóxico verde breve en pantalla cuando el jugador cae al agua ácida de Fase 1
        private Image acidFlashImage;
        private float intensidadFlashAcido = 0f;

        // Tarjeta cohesiva inferior al depositar basura en un tacho (reemplaza el antiguo OnGUI de BinController)
        private CanvasGroup reciclajeGroup;
        private RectTransform reciclajeRect;
        private Image reciclajeBgImage;
        private Image reciclajeOutlineImage;
        private Image reciclajeLeftBarImage;
        private TMP_Text reciclajeTitleText;
        private TMP_Text reciclajeSubText;
        private float tiempoFinReciclaje = -10f;
        private float tiempoInicioReciclaje = -10f;
        private int reciclajeModoColor = 1; // 1 = éxito verde, 0 = error rojo, 2 = barrera sellada ámbar-bronce

        // Banner cinematográfico superior con el diseño de César al habilitar una nueva fase
        private CanvasGroup faseBannerGroup;
        private RectTransform faseBannerRect;
        private Image faseBannerBgImage;
        private Image faseBannerOutlineImage;
        private Image faseBannerLeftBarImage;
        private Image faseBannerRightBarImage;
        private Image faseBannerPulseDot;
        private TMP_Text faseBannerEyebrowText;
        private TMP_Text faseBannerTitleText;
        private TMP_Text faseBannerSubText;
        private float tiempoInicioFaseBanner = -10f;
        private float tiempoFinFaseBanner = -10f;
        private bool faseBannerEsFinal = false;

        // Tarjeta compacta de objetivo de la fase actual debajo del HUD de vidas
        private CanvasGroup objetivoGroup;
        private Image objetivoOutlineImage;
        private Image objetivoLeftBarImage;
        private TMP_Text objetivoLabelText;
        private TMP_Text objetivoCountText;
        private int recicladosPrevios = -1;
        private int fasePrevia = -1;

        // Tarjeta compacta de resistencia/estamina debajo del objetivo (diseño oficial de César)
        private CanvasGroup estaminaGroup;
        private Image estaminaBgImage;
        private Image estaminaOutlineImage;
        private Image estaminaLeftBarImage;
        private Image estaminaFillImage;
        private RectTransform estaminaFillRect;
        private TMP_Text estaminaPercentText;
        private float estaminaVisual = 1f;
        private float anchoBarraEstaminaMax = 216f;

        // Prompt flotante "[ E ] Leer Pergamino" y Modal ilustrado de Pergamino Antiguo
        private CanvasGroup promptPergaminoGroup;
        private TMP_Text promptPergaminoText;
        private CanvasGroup modalPergaminoGroup;
        private RectTransform modalPergaminoCardRect;
        private TMP_Text modalPergaminoCejaText;
        private TMP_Text modalPergaminoTituloText;
        private TMP_Text modalPergaminoMensajeText;
        private TMP_Text modalPergaminoObjetivoText;
        private bool modalPergaminoVisible = false;
        private float tiempoAperturaPergamino = -10f;
        private Sprite spritePergaminoPapel;

        // Ventana de victoria de respaldo si una escena no tuviera UI_MenuJuego
        private GameObject fallbackWinRoot;
        private TMP_Text fallbackWinStatsText;

        private Sprite spriteTarjeta;
        private Sprite spriteBorde;
        private Sprite spriteCorazonLleno;
        private Sprite spriteCorazonVacio;
        private TMP_FontAsset fuenteMenu;
        private bool texturaTarjetaPropia;
        private bool texturaBordePropia;

        private int vidasPrevias = -1;
        private float tiempoUltimoGolpe = -10f;
        private float[] tiempoPerdidaCorazon;

        public static VidasHUDController AsegurarInstancia(MonsterAI ai)
        {
            if (Instance != null)
            {
                if (ai != null) Instance.monsterAI = ai;
                return Instance;
            }

            VidasHUDController existente = FindFirstObjectByType<VidasHUDController>();
            if (existente != null)
            {
                if (ai != null) existente.monsterAI = ai;
                return existente;
            }

            GameObject go = new GameObject("HUD_Vidas_Controller");
            VidasHUDController ctrl = go.AddComponent<VidasHUDController>();
            ctrl.monsterAI = ai;
            return ctrl;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            ResolverEstiloDelMenu();
            ConstruirSpritesCorazones();
            spritePergaminoPapel = CrearSpritePergaminoAntiguo();
            ConstruirInterfaz();
            SincronizarVidas(inmediato: true);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            DestruirSpritePropio(spriteCorazonLleno);
            DestruirSpritePropio(spriteCorazonVacio);
            DestruirSpritePropio(spritePergaminoPapel);
            if (texturaTarjetaPropia) DestruirSpritePropio(spriteTarjeta);
            if (texturaBordePropia) DestruirSpritePropio(spriteBorde);
        }

        private static void DestruirSpritePropio(Sprite sp)
        {
            if (sp == null) return;
            Texture2D tex = sp.texture;
            Destroy(sp);
            if (tex != null) Destroy(tex);
        }

        private void Update()
        {
            if (monsterAI == null)
            {
                monsterAI = FindFirstObjectByType<MonsterAI>();
                if (monsterAI == null) return;
            }

            bool ocultarHUD = Time.timeScale <= 0.01f
                || monsterAI.JuegoTerminado
                || monsterAI.EnSecuenciaAtrapar;

            if (vidasGroup != null)
            {
                float objetivoAlpha = ocultarHUD ? 0f : 1f;
                vidasGroup.alpha = Mathf.MoveTowards(vidasGroup.alpha, objetivoAlpha, Time.unscaledDeltaTime * 10f);
            }
            if (objetivoGroup != null)
            {
                float objetivoAlpha = ocultarHUD ? 0f : 1f;
                objetivoGroup.alpha = Mathf.MoveTowards(objetivoGroup.alpha, objetivoAlpha, Time.unscaledDeltaTime * 10f);
            }
            if (estaminaGroup != null)
            {
                float objetivoAlpha = ocultarHUD ? 0f : 1f;
                estaminaGroup.alpha = Mathf.MoveTowards(estaminaGroup.alpha, objetivoAlpha, Time.unscaledDeltaTime * 10f);
            }

            SincronizarVidas(inmediato: false);
            ActualizarObjetivoReciclaje();
            ActualizarBarraEstamina();
            ActualizarAnimacionesVidas();
            ActualizarAvisoAtrapar(ocultarHUD);
            ActualizarAvisoReciclaje(ocultarHUD);
            ActualizarBannerFase(ocultarHUD);
            ActualizarFlashAcido();
            ActualizarInterfazPergamino(ocultarHUD);
        }

        private void ActualizarBarraEstamina()
        {
            if (estaminaFillRect == null) return;
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            if (playerController == null) return;

            float objetivo = playerController.EstaminaNormalizada;
            bool agotado = playerController.EstaminaAgotada;
            bool corriendo = playerController.EstaCorriendo;

            estaminaVisual = Mathf.MoveTowards(estaminaVisual, objetivo, Time.unscaledDeltaTime * 5.5f);
            estaminaFillRect.sizeDelta = new Vector2(anchoBarraEstaminaMax * estaminaVisual, estaminaFillRect.sizeDelta.y);

            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (agotado ? 7.5f : 3.2f));
            Color barColor;
            Color acentoColor;
            Color bgObjetivo;

            if (agotado)
            {
                barColor = Color.Lerp(DangerAccentColor, DangerBrightColor, wave * 0.75f);
                acentoColor = barColor;
                bgObjetivo = BgDangerColor;
            }
            else if (estaminaVisual < 0.30f)
            {
                barColor = Color.Lerp(DangerAccentColor, AccentGoldColor, estaminaVisual / 0.30f);
                acentoColor = barColor;
                bgObjetivo = BgNormalColor;
            }
            else
            {
                barColor = corriendo
                    ? Color.Lerp(AccentGoldColor, AccentGoldBrightColor, 0.55f + wave * 0.35f)
                    : AccentGoldColor;
                acentoColor = AccentGoldColor;
                bgObjetivo = BgNormalColor;
            }

            if (estaminaFillImage != null) estaminaFillImage.color = barColor;
            if (estaminaLeftBarImage != null) estaminaLeftBarImage.color = Color.Lerp(estaminaLeftBarImage.color, acentoColor, Time.unscaledDeltaTime * 10f);
            if (estaminaBgImage != null) estaminaBgImage.color = Color.Lerp(estaminaBgImage.color, bgObjetivo, Time.unscaledDeltaTime * 8f);
            if (estaminaOutlineImage != null)
            {
                Color oc = agotado ? Color.Lerp(DangerAccentColor, DangerBrightColor, wave * 0.6f) : OutlineBronzeColor;
                oc.a = agotado ? Mathf.Lerp(0.65f, 0.96f, wave) : 0.72f;
                estaminaOutlineImage.color = Color.Lerp(estaminaOutlineImage.color, oc, Time.unscaledDeltaTime * 10f);
            }

            if (estaminaPercentText != null)
            {
                if (agotado)
                {
                    estaminaPercentText.text = "AGOTADO";
                    estaminaPercentText.color = DangerBrightColor;
                }
                else
                {
                    int pct = Mathf.RoundToInt(objetivo * 100f);
                    estaminaPercentText.text = pct + "%";
                    estaminaPercentText.color = corriendo ? AccentGoldBrightColor : AccentGoldColor;
                }
            }
        }

        // ==================== API INTERFAZ DE PERGAMINOS ====================

        public static void ActualizarPromptPergamino(bool visible, string etiqueta = "")
        {
            VidasHUDController ctrl = Instance;
            if (ctrl == null) return;
            ctrl.SetPromptPergamino(visible, etiqueta);
        }

        public static void AbrirModalPergamino(string ceja, string titulo, string mensaje, string objetivo)
        {
            VidasHUDController ctrl = AsegurarInstancia(FindFirstObjectByType<MonsterAI>());
            if (ctrl == null) return;
            ctrl.MostrarPergamino(ceja, titulo, mensaje, objetivo);
        }

        public static void CerrarModalPergamino()
        {
            if (Instance != null) Instance.OcultarPergamino();
        }

        private bool promptPergaminoActivo = false;

        private void SetPromptPergamino(bool visible, string etiqueta)
        {
            promptPergaminoActivo = visible && !modalPergaminoVisible;
            if (promptPergaminoText != null && !string.IsNullOrEmpty(etiqueta))
            {
                promptPergaminoText.text = etiqueta;
            }
        }

        private void MostrarPergamino(string ceja, string titulo, string mensaje, string objetivo)
        {
            modalPergaminoVisible = true;
            promptPergaminoActivo = false;
            tiempoAperturaPergamino = Time.unscaledTime;

            if (modalPergaminoCejaText != null) modalPergaminoCejaText.text = ceja;
            if (modalPergaminoTituloText != null) modalPergaminoTituloText.text = titulo;
            if (modalPergaminoMensajeText != null) modalPergaminoMensajeText.text = mensaje;
            if (modalPergaminoObjetivoText != null) modalPergaminoObjetivoText.text = objetivo;
        }

        private void OcultarPergamino()
        {
            modalPergaminoVisible = false;
        }

        private void ActualizarInterfazPergamino(bool ocultarHUD)
        {
            if (promptPergaminoGroup != null)
            {
                float target = (!ocultarHUD && promptPergaminoActivo && !modalPergaminoVisible) ? 1f : 0f;
                promptPergaminoGroup.alpha = Mathf.MoveTowards(promptPergaminoGroup.alpha, target, Time.unscaledDeltaTime * 11f);
            }

            if (modalPergaminoGroup != null)
            {
                bool mostrar = modalPergaminoVisible && Time.timeScale > 0.01f;
                float target = mostrar ? 1f : 0f;
                modalPergaminoGroup.alpha = Mathf.MoveTowards(modalPergaminoGroup.alpha, target, Time.unscaledDeltaTime * (mostrar ? 9f : 11f));

                if (modalPergaminoCardRect != null && modalPergaminoGroup.alpha > 0.005f)
                {
                    float dt = Mathf.Clamp01((Time.unscaledTime - tiempoAperturaPergamino) / 0.24f);
                    float ease = 1f - Mathf.Pow(1f - dt, 3f);
                    float sc = mostrar ? Mathf.Lerp(0.90f, 1.0f, ease) : 0.95f;
                    modalPergaminoCardRect.localScale = new Vector3(sc, sc, 1f);
                }
            }
        }

        private void ActualizarObjetivoReciclaje()
        {
            if (objetivoCountText == null) return;

            GameManager gm = GameManager.Instance;
            bool usaFases = gm != null && gm.UsarProgresionFases;
            int faseAct = usaFases ? gm.FaseActual : 1;
            int reciclados = usaFases ? gm.BasurasRecicladasFase : (gm != null ? gm.BasurasRecicladas : 0);
            int meta = usaFases ? gm.BasurasMetaFase : (gm != null ? gm.BasurasMetaNivel : 2);
            bool enFinal = usaFases && gm.EnFaseFinal;

            if (reciclados == recicladosPrevios && faseAct == fasePrevia) return;
            recicladosPrevios = reciclados;
            fasePrevia = faseAct;

            if (enFinal)
            {
                if (objetivoLabelText != null) objetivoLabelText.text = "FASE FINAL · 4° NIVEL";
                objetivoCountText.text = "PORTAL";
                objetivoCountText.color = SuccessBrightColor;
                if (objetivoLeftBarImage != null) objetivoLeftBarImage.color = SuccessAccentColor;
                if (objetivoOutlineImage != null)
                    objetivoOutlineImage.color = new Color(SuccessAccentColor.r, SuccessAccentColor.g, SuccessAccentColor.b, 0.88f);
                return;
            }

            if (objetivoLabelText != null)
            {
                objetivoLabelText.text = usaFases ? ("FASE " + faseAct + " · RESIDUOS") : "RESIDUOS NIVEL 1";
            }

            bool cumplido = meta > 0 && reciclados >= meta;
            objetivoCountText.text = reciclados + " / " + meta;
            objetivoCountText.color = cumplido ? SuccessBrightColor : AccentGoldColor;

            if (objetivoLeftBarImage != null)
                objetivoLeftBarImage.color = cumplido ? SuccessAccentColor : AccentGoldColor;
            if (objetivoOutlineImage != null)
                objetivoOutlineImage.color = cumplido ? new Color(SuccessAccentColor.r, SuccessAccentColor.g, SuccessAccentColor.b, 0.85f) : OutlineBronzeColor;
        }

        /// <summary>
        /// Muestra una pantalla estilizada de Nivel 1 Completado si no existe MenuPausaJuegoController en la escena.
        /// </summary>
        public static void MostrarFallbackNivelCompletado(int puntaje)
        {
            VidasHUDController ctrl = AsegurarInstancia(FindFirstObjectByType<MonsterAI>());
            if (ctrl != null) ctrl.ActivarFallbackVictoria(puntaje);
        }

        private void ActivarFallbackVictoria(int puntaje)
        {
            if (fallbackWinRoot == null) return;

            GameManager gm = GameManager.Instance;
            int lives = monsterAI != null ? monsterAI.VidasActuales : 3;
            int maxLives = monsterAI != null ? monsterAI.vidasMaximas : 3;
            int rec = gm != null ? gm.BasurasRecicladas : 2;
            int meta = gm != null ? gm.BasurasMetaNivel : 2;
            string tiempo = gm != null ? GameManager.FormatearTiempo(gm.TiempoPartida) : "00:00";
            string rango = GameManager.ObtenerRango(lives, maxLives);

            if (fallbackWinStatsText != null)
            {
                fallbackWinStatsText.text =
                    "Residuos: <color=#73F1A8><b>" + rec + " / " + meta + "</b></color>  ·  Puntaje: <color=#E6BC73><b>" + puntaje + " pts</b></color>\n" +
                    "Vidas: <color=#E6BC73><b>" + lives + " / " + maxLives + "</b></color>  ·  Tiempo: <b>" + tiempo + "</b>  ·  <color=#5CEAD8><b>RANGO " + rango + "</b></color>";
            }

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            fallbackWinRoot.SetActive(true);
        }

        /// <summary>
        /// Muestra una tarjeta estilizada con el diseño del menú al depositar o fallar un residuo en un tacho.
        /// </summary>
        public static void MostrarAvisoReciclaje(string titulo, string subtitulo, bool correcto, float duracion = 2.8f)
        {
            VidasHUDController ctrl = AsegurarInstancia(FindFirstObjectByType<MonsterAI>());
            if (ctrl != null)
            {
                ctrl.ActivarAvisoReciclaje(titulo, subtitulo, correcto ? 1 : 0, duracion);
            }
        }

        /// <summary>
        /// Muestra una tarjeta en paleta bronce-ámbar estilo César cuando el jugador se acerca a una barrera sellada.
        /// </summary>
        public static void MostrarAvisoBarreraSellada(string titulo, string subtitulo, float duracion = 2.9f)
        {
            VidasHUDController ctrl = AsegurarInstancia(FindFirstObjectByType<MonsterAI>());
            if (ctrl != null)
            {
                ctrl.ActivarAvisoReciclaje(titulo, subtitulo, 2, duracion);
            }
        }

        /// <summary>
        /// Muestra un destello verde tóxico breve al caer en el agua ácida de la Fase 1.
        /// </summary>
        public static void MostrarFlashAcido(float intensidad = 0.75f)
        {
            VidasHUDController ctrl = AsegurarInstancia(FindFirstObjectByType<MonsterAI>());
            if (ctrl != null)
            {
                ctrl.intensidadFlashAcido = Mathf.Clamp01(intensidad);
            }
        }

        /// <summary>
        /// Muestra el aviso estilizado al perder 1 vida por caída al agua ácida.
        /// </summary>
        public static void MostrarAvisoAcido(int vidasRestantes)
        {
            VidasHUDController ctrl = AsegurarInstancia(FindFirstObjectByType<MonsterAI>());
            if (ctrl != null)
            {
                ctrl.ActivarAvisoReciclaje(
                    "¡CAÍSTE EN EL AGUA ÁCIDA!  -1 VIDA",
                    "Volviste a la plataforma segura  ·  Vidas restantes: <b>" + vidasRestantes + "</b>",
                    0,
                    3.2f
                );
            }
        }

        private void ActualizarFlashAcido()
        {
            if (acidFlashImage == null) return;
            if (intensidadFlashAcido > 0.001f)
            {
                intensidadFlashAcido = Mathf.MoveTowards(intensidadFlashAcido, 0f, Time.unscaledDeltaTime * 1.45f);
            }
            acidFlashImage.color = new Color(0.24f, 0.94f, 0.20f, intensidadFlashAcido * 0.42f);
        }

        /// <summary>
        /// Muestra el banner cinematográfico con el diseño de César al habilitar una nueva fase del mapa.
        /// </summary>
        public static void MostrarBannerFaseDesbloqueada(string ceja, string titulo, string subtitulo, bool esFaseFinal = false, float duracion = 5.0f)
        {
            VidasHUDController ctrl = AsegurarInstancia(FindFirstObjectByType<MonsterAI>());
            if (ctrl != null)
            {
                ctrl.ActivarBannerFase(ceja, titulo, subtitulo, esFaseFinal, duracion);
            }
        }

        private void ActivarAvisoReciclaje(string titulo, string subtitulo, int modoColor, float duracion)
        {
            if (reciclajeGroup == null) return;

            reciclajeModoColor = modoColor;
            tiempoInicioReciclaje = Time.unscaledTime;
            tiempoFinReciclaje = Time.unscaledTime + duracion;

            Color bg = modoColor == 1 ? SuccessBgColor : (modoColor == 2 ? WarnBgColor : BgDangerColor);
            Color accent = modoColor == 1 ? SuccessAccentColor : (modoColor == 2 ? AccentGoldColor : DangerAccentColor);
            Color bright = modoColor == 1 ? SuccessBrightColor : (modoColor == 2 ? AccentGoldBrightColor : DangerBrightColor);

            if (reciclajeBgImage != null) reciclajeBgImage.color = bg;
            if (reciclajeOutlineImage != null)
            {
                Color oc = accent;
                oc.a = 0.85f;
                reciclajeOutlineImage.color = oc;
            }
            if (reciclajeLeftBarImage != null) reciclajeLeftBarImage.color = accent;
            if (reciclajeTitleText != null)
            {
                reciclajeTitleText.text = titulo;
                reciclajeTitleText.color = bright;
            }
            if (reciclajeSubText != null)
            {
                reciclajeSubText.text = subtitulo;
                reciclajeSubText.color = TextPrimaryColor;
            }
        }

        private void ActualizarAvisoReciclaje(bool ocultarHUD)
        {
            if (reciclajeGroup == null) return;

            float restante = tiempoFinReciclaje - Time.unscaledTime;
            bool mostrar = !ocultarHUD && restante > 0.01f;
            float objetivoAlpha = mostrar ? Mathf.Clamp01(restante * 1.6f) : 0f;
            reciclajeGroup.alpha = Mathf.MoveTowards(reciclajeGroup.alpha, objetivoAlpha, Time.unscaledDeltaTime * (mostrar ? 10f : 6f));

            if (reciclajeRect != null)
            {
                float dtEntrada = Mathf.Clamp01((Time.unscaledTime - tiempoInicioReciclaje) / 0.22f);
                float ease = 1f - Mathf.Pow(1f - dtEntrada, 3f);
                float yPos = mostrar ? Mathf.Lerp(26f, 44f, ease) : 34f;
                reciclajeRect.anchoredPosition = new Vector2(0f, yPos);
            }

            if (mostrar && reciclajeOutlineImage != null)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                Color accent = reciclajeModoColor == 1 ? SuccessAccentColor : (reciclajeModoColor == 2 ? AccentGoldColor : DangerAccentColor);
                Color bright = reciclajeModoColor == 1 ? SuccessBrightColor : (reciclajeModoColor == 2 ? AccentGoldBrightColor : DangerBrightColor);
                Color oc = Color.Lerp(accent, bright, wave * 0.55f);
                oc.a = Mathf.Lerp(0.62f, 0.94f, wave);
                reciclajeOutlineImage.color = oc;
            }
        }

        private void ActivarBannerFase(string ceja, string titulo, string subtitulo, bool esFaseFinal, float duracion)
        {
            if (faseBannerGroup == null) return;

            faseBannerEsFinal = esFaseFinal;
            tiempoInicioFaseBanner = Time.unscaledTime;
            tiempoFinFaseBanner = Time.unscaledTime + Mathf.Max(2.2f, duracion);

            Color bg = esFaseFinal ? PhaseFinalBgColor : PhaseBgColor;
            Color accent = esFaseFinal ? AccentGoldColor : SuccessAccentColor;
            Color bright = esFaseFinal ? AccentGoldBrightColor : SuccessBrightColor;

            if (faseBannerBgImage != null) faseBannerBgImage.color = bg;
            if (faseBannerLeftBarImage != null) faseBannerLeftBarImage.color = accent;
            if (faseBannerRightBarImage != null) faseBannerRightBarImage.color = accent;
            if (faseBannerPulseDot != null) faseBannerPulseDot.color = bright;

            if (faseBannerOutlineImage != null)
            {
                Color oc = accent;
                oc.a = 0.88f;
                faseBannerOutlineImage.color = oc;
            }
            if (faseBannerEyebrowText != null)
            {
                faseBannerEyebrowText.text = ceja;
                faseBannerEyebrowText.color = AccentGoldColor;
            }
            if (faseBannerTitleText != null)
            {
                faseBannerTitleText.text = titulo;
                faseBannerTitleText.color = bright;
            }
            if (faseBannerSubText != null)
            {
                faseBannerSubText.text = subtitulo;
                faseBannerSubText.color = TextPrimaryColor;
            }
        }

        private void ActualizarBannerFase(bool ocultarHUD)
        {
            if (faseBannerGroup == null) return;

            float restante = tiempoFinFaseBanner - Time.unscaledTime;
            bool mostrar = !ocultarHUD && restante > 0.01f;
            float objetivoAlpha = mostrar ? Mathf.Clamp01(restante * 1.35f) : 0f;
            faseBannerGroup.alpha = Mathf.MoveTowards(faseBannerGroup.alpha, objetivoAlpha, Time.unscaledDeltaTime * (mostrar ? 8.5f : 4.5f));

            if (faseBannerRect != null)
            {
                float dt = Mathf.Clamp01((Time.unscaledTime - tiempoInicioFaseBanner) / 0.34f);
                float ease = 1f - Mathf.Pow(1f - dt, 3f);
                float yPos = mostrar ? Mathf.Lerp(-74f, -114f, ease) : -96f;
                faseBannerRect.anchoredPosition = new Vector2(0f, yPos);
                float sc = mostrar ? Mathf.Lerp(0.94f, 1.0f, ease) : 0.97f;
                faseBannerRect.localScale = new Vector3(sc, sc, 1f);
            }

            if (mostrar)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
                Color accent = faseBannerEsFinal ? AccentGoldColor : SuccessAccentColor;
                Color bright = faseBannerEsFinal ? AccentGoldBrightColor : SuccessBrightColor;

                if (faseBannerOutlineImage != null)
                {
                    Color oc = Color.Lerp(accent, bright, wave * 0.6f);
                    oc.a = Mathf.Lerp(0.64f, 0.96f, wave);
                    faseBannerOutlineImage.color = oc;
                }
                if (faseBannerPulseDot != null)
                {
                    float s = Mathf.Lerp(0.86f, 1.22f, wave);
                    faseBannerPulseDot.rectTransform.localScale = new Vector3(s, s, 1f);
                }
            }
        }

        private void SincronizarVidas(bool inmediato)
        {
            if (monsterAI == null || heartImages == null) return;

            int actuales = Mathf.Clamp(monsterAI.VidasActuales, 0, heartImages.Length);
            if (actuales == vidasPrevias) return;

            if (!inmediato && vidasPrevias > actuales)
            {
                tiempoUltimoGolpe = Time.unscaledTime;
                for (int i = actuales; i < Mathf.Min(vidasPrevias, tiempoPerdidaCorazon.Length); i++)
                {
                    tiempoPerdidaCorazon[i] = Time.unscaledTime;
                }
            }

            vidasPrevias = actuales;

            for (int i = 0; i < heartImages.Length; i++)
            {
                bool activo = i < actuales;
                heartImages[i].sprite = activo ? spriteCorazonLleno : spriteCorazonVacio;
                heartImages[i].color = Color.white;
            }

            if (vidasCountText != null)
            {
                vidasCountText.text = actuales + " / " + heartImages.Length;
                vidasCountText.color = actuales <= 1 ? DangerBrightColor : AccentGoldColor;
            }
        }

        private void ActualizarAnimacionesVidas()
        {
            if (monsterAI == null || heartRects == null) return;

            float t = Time.unscaledTime;
            int actuales = Mathf.Clamp(monsterAI.VidasActuales, 0, heartRects.Length);
            bool vidaCritica = actuales == 1;
            bool inmune = monsterAI.TieneInmunidad;
            float tiempoDesdeGolpe = t - tiempoUltimoGolpe;
            bool sacudidaGolpe = tiempoDesdeGolpe >= 0f && tiempoDesdeGolpe < 0.42f;

            // Micro-sacudida elegante al perder una vida
            if (vidasPanelRect != null)
            {
                if (sacudidaGolpe)
                {
                    float decaimiento = 1f - (tiempoDesdeGolpe / 0.42f);
                    float dx = Mathf.Sin(t * 58f) * 6.5f * decaimiento;
                    float dy = Mathf.Cos(t * 46f) * 2.5f * decaimiento;
                    vidasPanelRect.anchoredPosition = vidasBasePos + new Vector2(dx, dy);
                }
                else
                {
                    vidasPanelRect.anchoredPosition = Vector2.Lerp(vidasPanelRect.anchoredPosition, vidasBasePos, Time.unscaledDeltaTime * 14f);
                }
            }

            // Colores suaves del marco según estado de salud (sin textos invasivos)
            Color bgObjetivo = (vidaCritica || sacudidaGolpe) ? BgDangerColor : BgNormalColor;
            if (vidasBgImage != null)
            {
                vidasBgImage.color = Color.Lerp(vidasBgImage.color, bgObjetivo, Time.unscaledDeltaTime * 7f);
            }

            float pulsoCritico = 0.5f + 0.5f * Mathf.Sin(t * 5.2f);
            Color acentoObjetivo = vidaCritica
                ? Color.Lerp(DangerAccentColor, DangerBrightColor, pulsoCritico * 0.7f)
                : (inmune ? AccentGoldBrightColor : AccentGoldColor);

            if (vidasLeftBarImage != null)
            {
                vidasLeftBarImage.color = Color.Lerp(vidasLeftBarImage.color, acentoObjetivo, Time.unscaledDeltaTime * 8f);
            }

            if (vidasOutlineImage != null)
            {
                Color bordeObjetivo = sacudidaGolpe
                    ? DangerBrightColor
                    : (vidaCritica
                        ? Color.Lerp(DangerAccentColor, DangerBrightColor, pulsoCritico * 0.6f)
                        : (inmune ? new Color(0.949f, 0.808f, 0.518f, 0.85f) : OutlineBronzeColor));

                if (vidaCritica && !sacudidaGolpe)
                {
                    bordeObjetivo.a = Mathf.Lerp(0.55f, 0.94f, pulsoCritico);
                }
                vidasOutlineImage.color = Color.Lerp(vidasOutlineImage.color, bordeObjetivo, Time.unscaledDeltaTime * 8f);
            }

            // Animación individual de los corazones
            for (int i = 0; i < heartRects.Length; i++)
            {
                bool activo = i < actuales;
                float escala = 1f;

                if (activo)
                {
                    if (vidaCritica)
                    {
                        // Latido realista "lub-dub" en la última vida
                        float ciclo = (t * 1.35f) % 1f;
                        float latido1 = Mathf.Exp(-Mathf.Pow((ciclo - 0.14f) / 0.07f, 2f));
                        float latido2 = 0.68f * Mathf.Exp(-Mathf.Pow((ciclo - 0.30f) / 0.06f, 2f));
                        escala = 1f + 0.17f * (latido1 + latido2);
                    }
                    else
                    {
                        float resp = Mathf.Sin(t * 2.1f + i * 0.75f);
                        escala = 1f + 0.035f * resp;
                    }

                    if (inmune)
                    {
                        float brillo = 0.5f + 0.5f * Mathf.Sin(t * 8f + i * 0.5f);
                        heartImages[i].color = Color.Lerp(Color.white, AccentGoldBrightColor, brillo * 0.45f);
                    }
                    else
                    {
                        heartImages[i].color = Color.white;
                    }
                }
                else
                {
                    // Rebote breve cuando un corazón acaba de apagarse
                    float dtPerdida = t - tiempoPerdidaCorazon[i];
                    if (dtPerdida >= 0f && dtPerdida < 0.35f)
                    {
                        float k = dtPerdida / 0.35f;
                        escala = Mathf.Lerp(1.25f, 0.90f, k);
                    }
                    else
                    {
                        escala = 0.90f;
                    }
                    heartImages[i].color = new Color(1f, 1f, 1f, 0.85f);
                }

                heartRects[i].localScale = Vector3.Lerp(heartRects[i].localScale, Vector3.one * escala, Time.unscaledDeltaTime * 16f);
            }
        }

        private void ActualizarAvisoAtrapar(bool ocultarHUD)
        {
            if (atrapadoGroup == null || monsterAI == null) return;

            float restante = monsterAI.TiempoRestanteCartelAtrapar;
            bool mostrar = !ocultarHUD && restante > 0.01f;
            float objetivoAlpha = mostrar ? Mathf.Clamp01(restante * 1.4f) : 0f;
            atrapadoGroup.alpha = Mathf.MoveTowards(atrapadoGroup.alpha, objetivoAlpha, Time.unscaledDeltaTime * 8f);

            if (mostrar)
            {
                if (atrapadoSubText != null)
                {
                    atrapadoSubText.text = "Volviste a la zona segura  ·  Vidas restantes: <b>" + monsterAI.VidasActuales + "</b>";
                }
                if (atrapadoOutlineImage != null)
                {
                    float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                    Color oc = Color.Lerp(DangerAccentColor, DangerBrightColor, wave * 0.6f);
                    oc.a = Mathf.Lerp(0.65f, 0.95f, wave);
                    atrapadoOutlineImage.color = oc;
                }
            }
        }

        // ==================== DETECCIÓN DEL ESTILO DEL MENÚ ====================

        private void ResolverEstiloDelMenu()
        {
            // Toma directamente los sprites (UI_CardRounded / UI_CardOutline) y la fuente (Barlow)
            // usados por el menú y por WaterAlertHUDController para un encaje visual idéntico.
            WaterAlertHUDController waterAlert = FindFirstObjectByType<WaterAlertHUDController>();
            Transform raizBusqueda = waterAlert != null ? waterAlert.transform.root : null;

            if (raizBusqueda == null && MenuPausaJuegoController.Instance != null)
            {
                raizBusqueda = MenuPausaJuegoController.Instance.transform.root;
            }

            if (raizBusqueda != null)
            {
                Image[] imgs = raizBusqueda.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < imgs.Length; i++)
                {
                    if (imgs[i] == null || imgs[i].sprite == null) continue;
                    string n = imgs[i].sprite.name;
                    if (spriteTarjeta == null && n.IndexOf("CardRounded", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        spriteTarjeta = imgs[i].sprite;
                    if (spriteBorde == null && n.IndexOf("CardOutline", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        spriteBorde = imgs[i].sprite;
                }

                TMP_Text[] textos = raizBusqueda.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < textos.Length; i++)
                {
                    if (textos[i] == null || textos[i].font == null) continue;
                    string fn = textos[i].font.name;
                    if (fn.IndexOf("Barlow", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                        fn.IndexOf("Bold", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        fuenteMenu = textos[i].font;
                        break;
                    }
                    if (fuenteMenu == null) fuenteMenu = textos[i].font;
                }
            }

            if (spriteTarjeta == null)
            {
                spriteTarjeta = CrearSpriteRectRedondeado(false);
                texturaTarjetaPropia = true;
            }
            if (spriteBorde == null)
            {
                spriteBorde = CrearSpriteRectRedondeado(true);
                texturaBordePropia = true;
            }
        }

        // ==================== CONSTRUCCIÓN DEL HUD ====================

        private void ConstruirInterfaz()
        {
            Transform parentCanvas = ObtenerOCrearCanvasHUD();
            int maxVidas = monsterAI != null ? Mathf.Max(1, monsterAI.vidasMaximas) : 3;
            tiempoPerdidaCorazon = new float[maxVidas];
            for (int i = 0; i < maxVidas; i++) tiempoPerdidaCorazon[i] = -10f;

            // --- 0. OVERLAY DE FLASH VERDE TÓXICO (CAÍDA AL AGUA ÁCIDA) ---
            GameObject flashObj = new GameObject("HUD_AcidFlash");
            flashObj.transform.SetParent(parentCanvas, false);
            RectTransform flashRt = flashObj.AddComponent<RectTransform>();
            flashRt.anchorMin = Vector2.zero;
            flashRt.anchorMax = Vector2.one;
            flashRt.offsetMin = Vector2.zero;
            flashRt.offsetMax = Vector2.zero;
            acidFlashImage = flashObj.AddComponent<Image>();
            acidFlashImage.color = new Color(0.24f, 0.94f, 0.20f, 0f);
            acidFlashImage.raycastTarget = false;

            // --- 1. TARJETA SUPERIOR DERECHA DE VIDAS (espejo de HUD_CornerHint en top-left) ---
            float anchoCorazones = maxVidas * 38f + Mathf.Max(0, maxVidas - 1) * 8f;
            float anchoPanel = Mathf.Max(238f, 118f + anchoCorazones + 22f);
            float altoPanel = 64f;

            GameObject panelObj = new GameObject("HUD_Vidas");
            panelObj.transform.SetParent(parentCanvas, false);

            vidasPanelRect = panelObj.AddComponent<RectTransform>();
            vidasPanelRect.anchorMin = new Vector2(1f, 1f);
            vidasPanelRect.anchorMax = new Vector2(1f, 1f);
            vidasPanelRect.pivot = new Vector2(1f, 1f);
            vidasBasePos = new Vector2(-28f, -24f);
            vidasPanelRect.anchoredPosition = vidasBasePos;
            vidasPanelRect.sizeDelta = new Vector2(anchoPanel, altoPanel);

            vidasGroup = panelObj.AddComponent<CanvasGroup>();
            vidasGroup.interactable = false;
            vidasGroup.blocksRaycasts = false;

            vidasBgImage = panelObj.AddComponent<Image>();
            vidasBgImage.sprite = spriteTarjeta;
            vidasBgImage.type = Image.Type.Sliced;
            vidasBgImage.color = BgNormalColor;
            vidasBgImage.raycastTarget = false;

            // Contorno fino estilo bronce antiguo (igual a HUD_WaterAlert / menús)
            GameObject outlineObj = new GameObject("Outline");
            outlineObj.transform.SetParent(panelObj.transform, false);
            RectTransform outRt = outlineObj.AddComponent<RectTransform>();
            outRt.anchorMin = Vector2.zero;
            outRt.anchorMax = Vector2.one;
            outRt.offsetMin = Vector2.zero;
            outRt.offsetMax = Vector2.zero;
            vidasOutlineImage = outlineObj.AddComponent<Image>();
            vidasOutlineImage.sprite = spriteBorde;
            vidasOutlineImage.type = Image.Type.Sliced;
            vidasOutlineImage.color = OutlineBronzeColor;
            vidasOutlineImage.raycastTarget = false;

            // Barra de acento vertical izquierda (firma visual del menú y WaterAlertHUD)
            GameObject leftBarObj = new GameObject("LeftBar");
            leftBarObj.transform.SetParent(panelObj.transform, false);
            RectTransform barRt = leftBarObj.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0.5f);
            barRt.anchorMax = new Vector2(0f, 0.5f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = new Vector2(14f, 0f);
            barRt.sizeDelta = new Vector2(4.5f, 38f);
            vidasLeftBarImage = leftBarObj.AddComponent<Image>();
            vidasLeftBarImage.color = AccentGoldColor;
            vidasLeftBarImage.raycastTarget = false;

            // Etiqueta compacta "VIDAS" + contador numérico sutil "3 / 3"
            vidasLabelText = CrearTextoTMP("LabelVidas", panelObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, 10f), new Vector2(78f, 22f),
                "VIDAS", 13.5f, FontStyles.Bold, TextPrimaryColor, TextAlignmentOptions.Left);
            vidasLabelText.characterSpacing = 3.5f;

            vidasCountText = CrearTextoTMP("CountVidas", panelObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, -10f), new Vector2(78f, 20f),
                maxVidas + " / " + maxVidas, 13f, FontStyles.Bold, AccentGoldColor, TextAlignmentOptions.Left);

            // Separador vertical muy tenue entre etiqueta y corazones
            GameObject sepObj = new GameObject("Sep");
            sepObj.transform.SetParent(panelObj.transform, false);
            RectTransform sepRt = sepObj.AddComponent<RectTransform>();
            sepRt.anchorMin = new Vector2(0f, 0.5f);
            sepRt.anchorMax = new Vector2(0f, 0.5f);
            sepRt.pivot = new Vector2(0.5f, 0.5f);
            sepRt.anchoredPosition = new Vector2(102f, 0f);
            sepRt.sizeDelta = new Vector2(1.5f, 34f);
            Image sepImg = sepObj.AddComponent<Image>();
            sepImg.color = new Color(0.549f, 0.427f, 0.275f, 0.35f);
            sepImg.raycastTarget = false;

            // Contenedor de los corazones esculpidos
            heartImages = new Image[maxVidas];
            heartRects = new RectTransform[maxVidas];
            float inicioX = 118f;
            float tamCorazon = 36f;
            float pasoX = 44f;

            for (int i = 0; i < maxVidas; i++)
            {
                GameObject hObj = new GameObject("Corazon_" + (i + 1));
                hObj.transform.SetParent(panelObj.transform, false);
                RectTransform hRt = hObj.AddComponent<RectTransform>();
                hRt.anchorMin = new Vector2(0f, 0.5f);
                hRt.anchorMax = new Vector2(0f, 0.5f);
                hRt.pivot = new Vector2(0.5f, 0.5f);
                hRt.anchoredPosition = new Vector2(inicioX + i * pasoX + tamCorazon * 0.5f, 0f);
                hRt.sizeDelta = new Vector2(tamCorazon, tamCorazon);

                Image hImg = hObj.AddComponent<Image>();
                hImg.sprite = spriteCorazonLleno;
                hImg.preserveAspect = true;
                hImg.raycastTarget = false;

                heartRects[i] = hRt;
                heartImages[i] = hImg;
            }

            // --- 2. TARJETA COHESIVA DE AVISO AL SER ATRAPADO (reemplaza el cartel antiguo de OnGUI) ---
            GameObject atrObj = new GameObject("HUD_AtrapadoNotice");
            atrObj.transform.SetParent(parentCanvas, false);
            RectTransform atrRt = atrObj.AddComponent<RectTransform>();
            atrRt.anchorMin = new Vector2(0.5f, 1f);
            atrRt.anchorMax = new Vector2(0.5f, 1f);
            atrRt.pivot = new Vector2(0.5f, 1f);
            atrRt.anchoredPosition = new Vector2(0f, -104f);
            atrRt.sizeDelta = new Vector2(510f, 74f);

            atrapadoGroup = atrObj.AddComponent<CanvasGroup>();
            atrapadoGroup.alpha = 0f;
            atrapadoGroup.interactable = false;
            atrapadoGroup.blocksRaycasts = false;

            Image atrBg = atrObj.AddComponent<Image>();
            atrBg.sprite = spriteTarjeta;
            atrBg.type = Image.Type.Sliced;
            atrBg.color = BgDangerColor;
            atrBg.raycastTarget = false;

            GameObject atrOut = new GameObject("Outline");
            atrOut.transform.SetParent(atrObj.transform, false);
            RectTransform atrOutRt = atrOut.AddComponent<RectTransform>();
            atrOutRt.anchorMin = Vector2.zero;
            atrOutRt.anchorMax = Vector2.one;
            atrOutRt.offsetMin = Vector2.zero;
            atrOutRt.offsetMax = Vector2.zero;
            atrapadoOutlineImage = atrOut.AddComponent<Image>();
            atrapadoOutlineImage.sprite = spriteBorde;
            atrapadoOutlineImage.type = Image.Type.Sliced;
            atrapadoOutlineImage.color = DangerAccentColor;
            atrapadoOutlineImage.raycastTarget = false;

            GameObject atrBar = new GameObject("LeftBar");
            atrBar.transform.SetParent(atrObj.transform, false);
            RectTransform atrBarRt = atrBar.AddComponent<RectTransform>();
            atrBarRt.anchorMin = new Vector2(0f, 0.5f);
            atrBarRt.anchorMax = new Vector2(0f, 0.5f);
            atrBarRt.pivot = new Vector2(0.5f, 0.5f);
            atrBarRt.anchoredPosition = new Vector2(14f, 0f);
            atrBarRt.sizeDelta = new Vector2(5f, 44f);
            Image atrBarImg = atrBar.AddComponent<Image>();
            atrBarImg.color = DangerAccentColor;
            atrBarImg.raycastTarget = false;

            TMP_Text atrTit = CrearTextoTMP("Title", atrObj.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(10f, 14f), new Vector2(-48f, 28f),
                "¡EL MONSTRUO TE ATRAPÓ!", 20f, FontStyles.Bold, DangerBrightColor, TextAlignmentOptions.Center);
            atrTit.characterSpacing = 1.6f;

            atrapadoSubText = CrearTextoTMP("Subtitle", atrObj.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(10f, -14f), new Vector2(-48f, 24f),
                "Volviste a la zona segura  ·  Vidas restantes: 2", 14.5f, FontStyles.Normal, TextPrimaryColor, TextAlignmentOptions.Center);

            // --- 3. TARJETA COHESIVA INFERIOR AL DEPOSITAR BASURA EN UN TACHO ---
            GameObject recObj = new GameObject("HUD_ReciclajeNotice");
            recObj.transform.SetParent(parentCanvas, false);
            reciclajeRect = recObj.AddComponent<RectTransform>();
            reciclajeRect.anchorMin = new Vector2(0.5f, 0f);
            reciclajeRect.anchorMax = new Vector2(0.5f, 0f);
            reciclajeRect.pivot = new Vector2(0.5f, 0f);
            reciclajeRect.anchoredPosition = new Vector2(0f, 44f);
            reciclajeRect.sizeDelta = new Vector2(540f, 70f);

            reciclajeGroup = recObj.AddComponent<CanvasGroup>();
            reciclajeGroup.alpha = 0f;
            reciclajeGroup.interactable = false;
            reciclajeGroup.blocksRaycasts = false;

            reciclajeBgImage = recObj.AddComponent<Image>();
            reciclajeBgImage.sprite = spriteTarjeta;
            reciclajeBgImage.type = Image.Type.Sliced;
            reciclajeBgImage.color = SuccessBgColor;
            reciclajeBgImage.raycastTarget = false;

            GameObject recOut = new GameObject("Outline");
            recOut.transform.SetParent(recObj.transform, false);
            RectTransform recOutRt = recOut.AddComponent<RectTransform>();
            recOutRt.anchorMin = Vector2.zero;
            recOutRt.anchorMax = Vector2.one;
            recOutRt.offsetMin = Vector2.zero;
            recOutRt.offsetMax = Vector2.zero;
            reciclajeOutlineImage = recOut.AddComponent<Image>();
            reciclajeOutlineImage.sprite = spriteBorde;
            reciclajeOutlineImage.type = Image.Type.Sliced;
            reciclajeOutlineImage.color = SuccessAccentColor;
            reciclajeOutlineImage.raycastTarget = false;

            GameObject recBar = new GameObject("LeftBar");
            recBar.transform.SetParent(recObj.transform, false);
            RectTransform recBarRt = recBar.AddComponent<RectTransform>();
            recBarRt.anchorMin = new Vector2(0f, 0.5f);
            recBarRt.anchorMax = new Vector2(0f, 0.5f);
            recBarRt.pivot = new Vector2(0.5f, 0.5f);
            recBarRt.anchoredPosition = new Vector2(14f, 0f);
            recBarRt.sizeDelta = new Vector2(5f, 42f);
            reciclajeLeftBarImage = recBar.AddComponent<Image>();
            reciclajeLeftBarImage.color = SuccessAccentColor;
            reciclajeLeftBarImage.raycastTarget = false;

            reciclajeTitleText = CrearTextoTMP("Title", recObj.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(12f, 13f), new Vector2(-56f, 26f),
                "¡RECICLAJE CORRECTO!", 18.5f, FontStyles.Bold, SuccessBrightColor, TextAlignmentOptions.Left);
            reciclajeTitleText.characterSpacing = 1.4f;

            reciclajeSubText = CrearTextoTMP("Subtitle", recObj.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(12f, -13f), new Vector2(-56f, 24f),
                "Residuo clasificado correctamente  ·  +10 puntos", 14.5f, FontStyles.Normal, TextPrimaryColor, TextAlignmentOptions.Left);

            // --- 4. PÍLDORA COMPACTA DE OBJETIVO DE LA FASE ACTUAL BAJO EL HUD DE VIDAS ---
            float anchoObjetivo = Mathf.Max(anchoPanel, 268f);
            GameObject objCard = new GameObject("HUD_ObjetivoReciclaje");
            objCard.transform.SetParent(parentCanvas, false);
            RectTransform objRt = objCard.AddComponent<RectTransform>();
            objRt.anchorMin = new Vector2(1f, 1f);
            objRt.anchorMax = new Vector2(1f, 1f);
            objRt.pivot = new Vector2(1f, 1f);
            objRt.anchoredPosition = new Vector2(-28f, -96f);
            objRt.sizeDelta = new Vector2(anchoObjetivo, 42f);

            objetivoGroup = objCard.AddComponent<CanvasGroup>();
            objetivoGroup.interactable = false;
            objetivoGroup.blocksRaycasts = false;

            Image objBg = objCard.AddComponent<Image>();
            objBg.sprite = spriteTarjeta;
            objBg.type = Image.Type.Sliced;
            objBg.color = BgNormalColor;
            objBg.raycastTarget = false;

            GameObject objOut = new GameObject("Outline");
            objOut.transform.SetParent(objCard.transform, false);
            RectTransform objOutRt = objOut.AddComponent<RectTransform>();
            objOutRt.anchorMin = Vector2.zero;
            objOutRt.anchorMax = Vector2.one;
            objOutRt.offsetMin = Vector2.zero;
            objOutRt.offsetMax = Vector2.zero;
            objetivoOutlineImage = objOut.AddComponent<Image>();
            objetivoOutlineImage.sprite = spriteBorde;
            objetivoOutlineImage.type = Image.Type.Sliced;
            objetivoOutlineImage.color = OutlineBronzeColor;
            objetivoOutlineImage.raycastTarget = false;

            GameObject objBar = new GameObject("LeftBar");
            objBar.transform.SetParent(objCard.transform, false);
            RectTransform objBarRt = objBar.AddComponent<RectTransform>();
            objBarRt.anchorMin = new Vector2(0f, 0.5f);
            objBarRt.anchorMax = new Vector2(0f, 0.5f);
            objBarRt.pivot = new Vector2(0.5f, 0.5f);
            objBarRt.anchoredPosition = new Vector2(14f, 0f);
            objBarRt.sizeDelta = new Vector2(4.5f, 24f);
            objetivoLeftBarImage = objBar.AddComponent<Image>();
            objetivoLeftBarImage.color = AccentGoldColor;
            objetivoLeftBarImage.raycastTarget = false;

            objetivoLabelText = CrearTextoTMP("LabelResiduos", objCard.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(174f, 24f),
                "FASE 1 · RESIDUOS", 12.2f, FontStyles.Bold, TextPrimaryColor, TextAlignmentOptions.Left);
            objetivoLabelText.characterSpacing = 1.9f;

            int metaInicial = GameManager.Instance != null ? GameManager.Instance.BasurasMetaFase : 2;
            objetivoCountText = CrearTextoTMP("CountResiduos", objCard.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-16f, 0f), new Vector2(76f, 24f),
                "0 / " + metaInicial, 15.0f, FontStyles.Bold, AccentGoldColor, TextAlignmentOptions.Right);

            // --- 4A. TARJETA COMPACTA DE RESISTENCIA / ESTAMINA BAJO EL OBJETIVO (ESTILO CÉSAR) ---
            GameObject estCard = new GameObject("HUD_Estamina");
            estCard.transform.SetParent(parentCanvas, false);
            RectTransform estRt = estCard.AddComponent<RectTransform>();
            estRt.anchorMin = new Vector2(1f, 1f);
            estRt.anchorMax = new Vector2(1f, 1f);
            estRt.pivot = new Vector2(1f, 1f);
            estRt.anchoredPosition = new Vector2(-28f, -146f);
            estRt.sizeDelta = new Vector2(anchoObjetivo, 48f);

            estaminaGroup = estCard.AddComponent<CanvasGroup>();
            estaminaGroup.interactable = false;
            estaminaGroup.blocksRaycasts = false;

            estaminaBgImage = estCard.AddComponent<Image>();
            estaminaBgImage.sprite = spriteTarjeta;
            estaminaBgImage.type = Image.Type.Sliced;
            estaminaBgImage.color = BgNormalColor;
            estaminaBgImage.raycastTarget = false;

            GameObject estOut = new GameObject("Outline");
            estOut.transform.SetParent(estCard.transform, false);
            RectTransform estOutRt = estOut.AddComponent<RectTransform>();
            estOutRt.anchorMin = Vector2.zero;
            estOutRt.anchorMax = Vector2.one;
            estOutRt.offsetMin = Vector2.zero;
            estOutRt.offsetMax = Vector2.zero;
            estaminaOutlineImage = estOut.AddComponent<Image>();
            estaminaOutlineImage.sprite = spriteBorde;
            estaminaOutlineImage.type = Image.Type.Sliced;
            estaminaOutlineImage.color = OutlineBronzeColor;
            estaminaOutlineImage.raycastTarget = false;

            GameObject estBar = new GameObject("LeftBar");
            estBar.transform.SetParent(estCard.transform, false);
            RectTransform estBarRt = estBar.AddComponent<RectTransform>();
            estBarRt.anchorMin = new Vector2(0f, 0.5f);
            estBarRt.anchorMax = new Vector2(0f, 0.5f);
            estBarRt.pivot = new Vector2(0.5f, 0.5f);
            estBarRt.anchoredPosition = new Vector2(14f, 0f);
            estBarRt.sizeDelta = new Vector2(4.5f, 28f);
            estaminaLeftBarImage = estBar.AddComponent<Image>();
            estaminaLeftBarImage.color = AccentGoldColor;
            estaminaLeftBarImage.raycastTarget = false;

            TMP_Text estLbl = CrearTextoTMP("LabelEstamina", estCard.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -7f), new Vector2(145f, 18f),
                "RESISTENCIA", 11.2f, FontStyles.Bold, TextPrimaryColor, TextAlignmentOptions.Left);
            estLbl.characterSpacing = 2.4f;

            estaminaPercentText = CrearTextoTMP("PctEstamina", estCard.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -7f), new Vector2(88f, 18f),
                "100%", 11.5f, FontStyles.Bold, AccentGoldColor, TextAlignmentOptions.Right);

            anchoBarraEstaminaMax = anchoObjetivo - 44f;

            // Carril oscuro tallado de la barra de estamina
            GameObject trackObj = new GameObject("TrackEstamina");
            trackObj.transform.SetParent(estCard.transform, false);
            RectTransform trackRt = trackObj.AddComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0f, 0f);
            trackRt.anchorMax = new Vector2(0f, 0f);
            trackRt.pivot = new Vector2(0f, 0f);
            trackRt.anchoredPosition = new Vector2(28f, 10f);
            trackRt.sizeDelta = new Vector2(anchoBarraEstaminaMax, 8.5f);
            Image trackBg = trackObj.AddComponent<Image>();
            trackBg.color = new Color(0.045f, 0.038f, 0.032f, 0.95f);
            trackBg.raycastTarget = false;

            // Contorno fino del carril
            GameObject trackBorder = new GameObject("TrackBorder");
            trackBorder.transform.SetParent(trackObj.transform, false);
            RectTransform tbRt = trackBorder.AddComponent<RectTransform>();
            tbRt.anchorMin = Vector2.zero;
            tbRt.anchorMax = Vector2.one;
            tbRt.offsetMin = new Vector2(-1f, -1f);
            tbRt.offsetMax = new Vector2(1f, 1f);
            Image tbImg = trackBorder.AddComponent<Image>();
            tbImg.sprite = spriteBorde;
            tbImg.type = Image.Type.Sliced;
            tbImg.color = new Color(0.549f, 0.427f, 0.275f, 0.48f);
            tbImg.raycastTarget = false;

            // Relleno dorado de la barra de estamina
            GameObject fillObj = new GameObject("FillEstamina");
            fillObj.transform.SetParent(trackObj.transform, false);
            estaminaFillRect = fillObj.AddComponent<RectTransform>();
            estaminaFillRect.anchorMin = new Vector2(0f, 0f);
            estaminaFillRect.anchorMax = new Vector2(0f, 1f);
            estaminaFillRect.pivot = new Vector2(0f, 0.5f);
            estaminaFillRect.anchoredPosition = Vector2.zero;
            estaminaFillRect.sizeDelta = new Vector2(anchoBarraEstaminaMax, 0f);
            estaminaFillImage = fillObj.AddComponent<Image>();
            estaminaFillImage.color = AccentGoldColor;
            estaminaFillImage.raycastTarget = false;

            // --- 4C. PROMPT FLOTANTE DE INTERACCIÓN CON PERGAMINO ("[ E ] Leer Pergamino") ---
            GameObject prObj = new GameObject("HUD_PromptPergamino");
            prObj.transform.SetParent(parentCanvas, false);
            RectTransform prRt = prObj.AddComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0.5f, 0f);
            prRt.anchorMax = new Vector2(0.5f, 0f);
            prRt.pivot = new Vector2(0.5f, 0f);
            prRt.anchoredPosition = new Vector2(0f, 128f);
            prRt.sizeDelta = new Vector2(330f, 46f);

            promptPergaminoGroup = prObj.AddComponent<CanvasGroup>();
            promptPergaminoGroup.alpha = 0f;
            promptPergaminoGroup.interactable = false;
            promptPergaminoGroup.blocksRaycasts = false;

            Image prBg = prObj.AddComponent<Image>();
            prBg.sprite = spriteTarjeta;
            prBg.type = Image.Type.Sliced;
            prBg.color = BgNormalColor;
            prBg.raycastTarget = false;

            GameObject prOut = new GameObject("Outline");
            prOut.transform.SetParent(prObj.transform, false);
            RectTransform prOutRt = prOut.AddComponent<RectTransform>();
            prOutRt.anchorMin = Vector2.zero;
            prOutRt.anchorMax = Vector2.one;
            prOutRt.offsetMin = Vector2.zero;
            prOutRt.offsetMax = Vector2.zero;
            Image prOutImg = prOut.AddComponent<Image>();
            prOutImg.sprite = spriteBorde;
            prOutImg.type = Image.Type.Sliced;
            prOutImg.color = new Color(AccentGoldColor.r, AccentGoldColor.g, AccentGoldColor.b, 0.85f);
            prOutImg.raycastTarget = false;

            GameObject prBar = new GameObject("LeftBar");
            prBar.transform.SetParent(prObj.transform, false);
            RectTransform prBarRt = prBar.AddComponent<RectTransform>();
            prBarRt.anchorMin = new Vector2(0f, 0.5f);
            prBarRt.anchorMax = new Vector2(0f, 0.5f);
            prBarRt.pivot = new Vector2(0.5f, 0.5f);
            prBarRt.anchoredPosition = new Vector2(13f, 0f);
            prBarRt.sizeDelta = new Vector2(4.5f, 26f);
            Image prBarImg = prBar.AddComponent<Image>();
            prBarImg.color = AccentGoldBrightColor;
            prBarImg.raycastTarget = false;

            promptPergaminoText = CrearTextoTMP("LabelPrompt", prObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(8f, 0f), new Vector2(-36f, 0f),
                "[ E ]  LEER PERGAMINO", 14.5f, FontStyles.Bold, TextPrimaryColor, TextAlignmentOptions.Center);
            promptPergaminoText.characterSpacing = 1.6f;

            // --- 4D. MODAL ILUSTRADO DE LECTURA DE PERGAMINO ANTIGUO ---
            GameObject mpRoot = new GameObject("HUD_LectorPergamino");
            mpRoot.transform.SetParent(parentCanvas, false);
            RectTransform mpRt = mpRoot.AddComponent<RectTransform>();
            mpRt.anchorMin = Vector2.zero;
            mpRt.anchorMax = Vector2.one;
            mpRt.offsetMin = Vector2.zero;
            mpRt.offsetMax = Vector2.zero;

            modalPergaminoGroup = mpRoot.AddComponent<CanvasGroup>();
            modalPergaminoGroup.alpha = 0f;
            modalPergaminoGroup.interactable = false;
            modalPergaminoGroup.blocksRaycasts = false;

            Image mpDim = mpRoot.AddComponent<Image>();
            mpDim.color = new Color(0.03f, 0.024f, 0.018f, 0.72f);
            mpDim.raycastTarget = false;

            // Hoja del pergamino centrada con rodillos de madera superior e inferior
            GameObject mpCard = new GameObject("HojaPergamino");
            mpCard.transform.SetParent(mpRoot.transform, false);
            modalPergaminoCardRect = mpCard.AddComponent<RectTransform>();
            modalPergaminoCardRect.anchorMin = new Vector2(0.5f, 0.5f);
            modalPergaminoCardRect.anchorMax = new Vector2(0.5f, 0.5f);
            modalPergaminoCardRect.sizeDelta = new Vector2(640f, 520f);

            Image mpPaper = mpCard.AddComponent<Image>();
            mpPaper.sprite = spritePergaminoPapel;
            mpPaper.color = Color.white;
            mpPaper.raycastTarget = false;

            // Rodillo superior de madera oscura + remates de bronce
            CrearRodilloPergaminoUI("RodilloSuperior", mpCard.transform, new Vector2(0f, 260f), 684f, 26f);
            CrearRodilloPergaminoUI("RodilloInferior", mpCard.transform, new Vector2(0f, -260f), 684f, 26f);

            Color tintaOscura = new Color(0.18f, 0.11f, 0.06f, 1f);
            Color tintaCarmesi = new Color(0.56f, 0.16f, 0.11f, 1f);
            Color tintaMedia = new Color(0.28f, 0.19f, 0.11f, 0.96f);

            modalPergaminoCejaText = CrearTextoTMP("CejaPergamino", mpCard.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -46f), new Vector2(520f, 24f),
                "REGISTRO DEL MUSEO  ·  FASE 01", 13.5f, FontStyles.Bold, tintaCarmesi, TextAlignmentOptions.Center);
            modalPergaminoCejaText.characterSpacing = 3.2f;

            modalPergaminoTituloText = CrearTextoTMP("TituloPergamino", mpCard.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -78f), new Vector2(540f, 44f),
                "EL CORREDOR DEL ÁCIDO", 28f, FontStyles.Bold, tintaOscura, TextAlignmentOptions.Center);
            modalPergaminoTituloText.characterSpacing = 1.6f;

            // Línea divisoria ornamental tinta/bronce
            GameObject mpDiv = new GameObject("DivisorTinta");
            mpDiv.transform.SetParent(mpCard.transform, false);
            RectTransform mpDivRt = mpDiv.AddComponent<RectTransform>();
            mpDivRt.anchorMin = new Vector2(0.5f, 1f);
            mpDivRt.anchorMax = new Vector2(0.5f, 1f);
            mpDivRt.pivot = new Vector2(0.5f, 0.5f);
            mpDivRt.anchoredPosition = new Vector2(0f, -132f);
            mpDivRt.sizeDelta = new Vector2(400f, 2f);
            Image mpDivImg = mpDiv.AddComponent<Image>();
            mpDivImg.color = new Color(0.45f, 0.30f, 0.16f, 0.65f);
            mpDivImg.raycastTarget = false;

            modalPergaminoMensajeText = CrearTextoTMP("MensajePergamino", mpCard.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(520f, 136f),
                "", 16.5f, FontStyles.Italic, tintaMedia, TextAlignmentOptions.Top);
            modalPergaminoMensajeText.textWrappingMode = TextWrappingModes.Normal;

            // Caja interior sutil de misión / instrucciones claras
            GameObject mpObjBox = new GameObject("CajaObjetivo");
            mpObjBox.transform.SetParent(mpCard.transform, false);
            RectTransform mpObjBoxRt = mpObjBox.AddComponent<RectTransform>();
            mpObjBoxRt.anchorMin = new Vector2(0.5f, 0f);
            mpObjBoxRt.anchorMax = new Vector2(0.5f, 0f);
            mpObjBoxRt.pivot = new Vector2(0.5f, 0f);
            mpObjBoxRt.anchoredPosition = new Vector2(0f, 94f);
            mpObjBoxRt.sizeDelta = new Vector2(526f, 126f);
            Image mpObjBoxBg = mpObjBox.AddComponent<Image>();
            mpObjBoxBg.sprite = spriteTarjeta;
            mpObjBoxBg.type = Image.Type.Sliced;
            mpObjBoxBg.color = new Color(0.32f, 0.22f, 0.12f, 0.16f);
            mpObjBoxBg.raycastTarget = false;

            modalPergaminoObjetivoText = CrearTextoTMP("ObjetivoPergamino", mpObjBox.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(-34f, -18f),
                "", 15.5f, FontStyles.Bold, tintaOscura, TextAlignmentOptions.Left);
            modalPergaminoObjetivoText.textWrappingMode = TextWrappingModes.Normal;

            // Píldora inferior de cierre con el estilo obsidiana-bronce de César
            GameObject mpFoot = new GameObject("PieCerrarPergamino");
            mpFoot.transform.SetParent(mpCard.transform, false);
            RectTransform mpFootRt = mpFoot.AddComponent<RectTransform>();
            mpFootRt.anchorMin = new Vector2(0.5f, 0f);
            mpFootRt.anchorMax = new Vector2(0.5f, 0f);
            mpFootRt.pivot = new Vector2(0.5f, 0f);
            mpFootRt.anchoredPosition = new Vector2(0f, 32f);
            mpFootRt.sizeDelta = new Vector2(390f, 38f);
            Image mpFootBg = mpFoot.AddComponent<Image>();
            mpFootBg.sprite = spriteTarjeta;
            mpFootBg.type = Image.Type.Sliced;
            mpFootBg.color = BgNormalColor;
            mpFootBg.raycastTarget = false;

            TMP_Text mpFootTxt = CrearTextoTMP("TxtCerrar", mpFoot.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, 0f),
                "Pulsa  <color=#F2CE84><b>[ E ]</b></color>  o  <color=#F2CE84><b>[ ESC ]</b></color>  para cerrar",
                14f, FontStyles.Normal, TextPrimaryColor, TextAlignmentOptions.Center);

            // --- 4B. BANNER CINEMATOGRÁFICO DE FASE HABILITADA (ESTILO OFICIAL DE CÉSAR) ---
            GameObject fbObj = new GameObject("HUD_FaseDesbloqueada");
            fbObj.transform.SetParent(parentCanvas, false);
            faseBannerRect = fbObj.AddComponent<RectTransform>();
            faseBannerRect.anchorMin = new Vector2(0.5f, 1f);
            faseBannerRect.anchorMax = new Vector2(0.5f, 1f);
            faseBannerRect.pivot = new Vector2(0.5f, 1f);
            faseBannerRect.anchoredPosition = new Vector2(0f, -114f);
            faseBannerRect.sizeDelta = new Vector2(640f, 114f);

            faseBannerGroup = fbObj.AddComponent<CanvasGroup>();
            faseBannerGroup.alpha = 0f;
            faseBannerGroup.interactable = false;
            faseBannerGroup.blocksRaycasts = false;

            faseBannerBgImage = fbObj.AddComponent<Image>();
            faseBannerBgImage.sprite = spriteTarjeta;
            faseBannerBgImage.type = Image.Type.Sliced;
            faseBannerBgImage.color = PhaseBgColor;
            faseBannerBgImage.raycastTarget = false;

            GameObject fbOut = new GameObject("Outline");
            fbOut.transform.SetParent(fbObj.transform, false);
            RectTransform fbOutRt = fbOut.AddComponent<RectTransform>();
            fbOutRt.anchorMin = Vector2.zero;
            fbOutRt.anchorMax = Vector2.one;
            fbOutRt.offsetMin = Vector2.zero;
            fbOutRt.offsetMax = Vector2.zero;
            faseBannerOutlineImage = fbOut.AddComponent<Image>();
            faseBannerOutlineImage.sprite = spriteBorde;
            faseBannerOutlineImage.type = Image.Type.Sliced;
            faseBannerOutlineImage.color = SuccessAccentColor;
            faseBannerOutlineImage.raycastTarget = false;

            GameObject fbLBar = new GameObject("LeftBar");
            fbLBar.transform.SetParent(fbObj.transform, false);
            RectTransform fbLBarRt = fbLBar.AddComponent<RectTransform>();
            fbLBarRt.anchorMin = new Vector2(0f, 0.5f);
            fbLBarRt.anchorMax = new Vector2(0f, 0.5f);
            fbLBarRt.pivot = new Vector2(0.5f, 0.5f);
            fbLBarRt.anchoredPosition = new Vector2(15f, 0f);
            fbLBarRt.sizeDelta = new Vector2(5.5f, 76f);
            faseBannerLeftBarImage = fbLBar.AddComponent<Image>();
            faseBannerLeftBarImage.color = SuccessAccentColor;
            faseBannerLeftBarImage.raycastTarget = false;

            GameObject fbRBar = new GameObject("RightBar");
            fbRBar.transform.SetParent(fbObj.transform, false);
            RectTransform fbRBarRt = fbRBar.AddComponent<RectTransform>();
            fbRBarRt.anchorMin = new Vector2(1f, 0.5f);
            fbRBarRt.anchorMax = new Vector2(1f, 0.5f);
            fbRBarRt.pivot = new Vector2(0.5f, 0.5f);
            fbRBarRt.anchoredPosition = new Vector2(-15f, 0f);
            fbRBarRt.sizeDelta = new Vector2(3.0f, 62f);
            faseBannerRightBarImage = fbRBar.AddComponent<Image>();
            faseBannerRightBarImage.color = SuccessAccentColor;
            faseBannerRightBarImage.raycastTarget = false;

            // Punto pulsante ceremonial estilo WaterAlertHUDController
            GameObject fbDot = new GameObject("PulseDot");
            fbDot.transform.SetParent(fbObj.transform, false);
            RectTransform fbDotRt = fbDot.AddComponent<RectTransform>();
            fbDotRt.anchorMin = new Vector2(0f, 1f);
            fbDotRt.anchorMax = new Vector2(0f, 1f);
            fbDotRt.pivot = new Vector2(0.5f, 0.5f);
            fbDotRt.anchoredPosition = new Vector2(36f, -24f);
            fbDotRt.sizeDelta = new Vector2(9f, 9f);
            fbDotRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            faseBannerPulseDot = fbDot.AddComponent<Image>();
            faseBannerPulseDot.color = SuccessBrightColor;
            faseBannerPulseDot.raycastTarget = false;

            faseBannerEyebrowText = CrearTextoTMP("Eyebrow", fbObj.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -13f), new Vector2(-96f, 22f),
                "PROGRESO DEL MUSEO  ·  BARRERA DESACTIVADA", 12f, FontStyles.Bold, AccentGoldColor, TextAlignmentOptions.Center);
            faseBannerEyebrowText.characterSpacing = 3.0f;

            faseBannerTitleText = CrearTextoTMP("Title", fbObj.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 5f), new Vector2(-72f, 36f),
                "¡FASE 2 HABILITADA!", 26f, FontStyles.Bold, SuccessBrightColor, TextAlignmentOptions.Center);
            faseBannerTitleText.characterSpacing = 2.0f;

            // Línea divisoria dorada sutil
            GameObject fbDiv = new GameObject("Divider");
            fbDiv.transform.SetParent(fbObj.transform, false);
            RectTransform fbDivRt = fbDiv.AddComponent<RectTransform>();
            fbDivRt.anchorMin = new Vector2(0.5f, 0.5f);
            fbDivRt.anchorMax = new Vector2(0.5f, 0.5f);
            fbDivRt.pivot = new Vector2(0.5f, 0.5f);
            fbDivRt.anchoredPosition = new Vector2(0f, -16f);
            fbDivRt.sizeDelta = new Vector2(380f, 1.2f);
            Image fbDivImg = fbDiv.AddComponent<Image>();
            fbDivImg.color = new Color(0.847f, 0.659f, 0.357f, 0.40f);
            fbDivImg.raycastTarget = false;

            faseBannerSubText = CrearTextoTMP("Subtitle", fbObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 11f), new Vector2(-72f, 26f),
                "Paso hacia la nueva zona abierto · Continúa reciclando", 14.2f, FontStyles.Normal, TextPrimaryColor, TextAlignmentOptions.Center);

            // --- 5. VENTANA DE VICTORIA DE RESPALDO (solo si la escena no tiene MenuPausaJuegoController) ---
            fallbackWinRoot = new GameObject("HUD_VictoriaFallback");
            fallbackWinRoot.transform.SetParent(parentCanvas, false);
            RectTransform fwRt = fallbackWinRoot.AddComponent<RectTransform>();
            fwRt.anchorMin = Vector2.zero;
            fwRt.anchorMax = Vector2.one;
            fwRt.offsetMin = Vector2.zero;
            fwRt.offsetMax = Vector2.zero;
            Image fwDim = fallbackWinRoot.AddComponent<Image>();
            fwDim.color = new Color(0.03f, 0.025f, 0.02f, 0.84f);

            GameObject fwCard = new GameObject("Card");
            fwCard.transform.SetParent(fallbackWinRoot.transform, false);
            RectTransform fwcRt = fwCard.AddComponent<RectTransform>();
            fwcRt.anchorMin = new Vector2(0.5f, 0.5f);
            fwcRt.anchorMax = new Vector2(0.5f, 0.5f);
            fwcRt.sizeDelta = new Vector2(680f, 340f);
            Image fwcBg = fwCard.AddComponent<Image>();
            fwcBg.sprite = spriteTarjeta;
            fwcBg.type = Image.Type.Sliced;
            fwcBg.color = BgNormalColor;

            GameObject fwOut = new GameObject("Outline");
            fwOut.transform.SetParent(fwCard.transform, false);
            RectTransform fwoRt = fwOut.AddComponent<RectTransform>();
            fwoRt.anchorMin = Vector2.zero;
            fwoRt.anchorMax = Vector2.one;
            fwoRt.offsetMin = Vector2.zero;
            fwoRt.offsetMax = Vector2.zero;
            Image fwoImg = fwOut.AddComponent<Image>();
            fwoImg.sprite = spriteBorde;
            fwoImg.type = Image.Type.Sliced;
            fwoImg.color = AccentGoldColor;

            CrearTextoTMP("Eyebrow", fwCard.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(560f, 24f),
                "MISIÓN CUMPLIDA  ·  NIVEL 01 COMPLETADO", 14f, FontStyles.Bold, AccentGoldColor, TextAlignmentOptions.Center);

            CrearTextoTMP("Title", fwCard.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -74f), new Vector2(580f, 48f),
                "¡NIVEL 1 COMPLETADO!", 36f, FontStyles.Bold, SuccessBrightColor, TextAlignmentOptions.Center);

            fallbackWinStatsText = CrearTextoTMP("Stats", fwCard.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(580f, 92f),
                "", 18f, FontStyles.Normal, TextPrimaryColor, TextAlignmentOptions.Center);

            fallbackWinRoot.SetActive(false);
        }

        private Transform ObtenerOCrearCanvasHUD()
        {
            // Coloca el HUD en el mismo Canvas de WaterAlertHUDController / MenuPausaJuegoController
            // para compartir resolución de referencia (1920x1080) y quedar debajo del menú de pausa.
            WaterAlertHUDController waterAlert = FindFirstObjectByType<WaterAlertHUDController>();
            if (waterAlert != null && waterAlert.transform.parent != null)
            {
                return waterAlert.transform.parent;
            }

            GameObject canvasObj = new GameObject("Canvas_VidasHUD");
            canvasObj.transform.SetParent(transform, false);
            Canvas c = canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 40;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvasObj.transform;
        }

        private TMP_Text CrearTextoTMP(
            string nombre,
            Transform padre,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            string contenido,
            float fontSize,
            FontStyles estilo,
            Color color,
            TextAlignmentOptions alineacion)
        {
            GameObject go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (fuenteMenu != null) tmp.font = fuenteMenu;
            tmp.text = contenido;
            tmp.fontSize = fontSize;
            tmp.fontStyle = estilo;
            tmp.color = color;
            tmp.alignment = alineacion;
            tmp.raycastTarget = false;
            return tmp;
        }

        // ==================== GENERACIÓN PROCEDURAL DE CORAZONES 128x128 ====================

        private void ConstruirSpritesCorazones()
        {
            spriteCorazonLleno = CrearSpriteCorazon(lleno: true);
            spriteCorazonVacio = CrearSpriteCorazon(lleno: false);
        }

        /// <summary>
        /// Genera un icono de corazón de alta definición (128x128) mediante curva SDF suave,
        /// con degradado carmesí rubí, reflejo especular superior y fileteado bronce antiguo.
        /// </summary>
        private static Sprite CrearSpriteCorazon(bool lleno)
        {
            const int res = 128;
            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color cTop = new Color(0.95f, 0.27f, 0.24f, 1f);
            Color cBot = new Color(0.56f, 0.08f, 0.11f, 1f);
            Color cRimGold = new Color(0.89f, 0.71f, 0.42f, 1f);
            Color cSpec = new Color(1.0f, 0.86f, 0.80f, 1f);
            Color cGlow = new Color(0.92f, 0.22f, 0.19f, 0.34f);

            Color cVacioCentro = new Color(0.11f, 0.085f, 0.07f, 0.62f);
            Color cVacioBorde = new Color(0.50f, 0.39f, 0.26f, 0.82f);

            for (int py = 0; py < res; py++)
            {
                for (int px = 0; px < res; px++)
                {
                    // Coordenadas normalizadas centradas exactamente en el corazón (ocupa ~75% con halo limpio)
                    float u = ((px + 0.5f) / res) * 2f - 1f;
                    float v = ((py + 0.5f) / res) * 2f - 1f;

                    float d = DistanciaCorazonSDF(u * 0.78f, v * 0.78f + 0.552f);

                    if (lleno)
                    {
                        if (d < 0.012f)
                        {
                            // Antialiasing en el borde exterior
                            float alpha = Mathf.Clamp01((0.012f - d) / 0.026f);

                            // Degradado vertical rubí -> carmesí
                            float tGrad = Mathf.Clamp01((v + 0.72f) / 1.42f);
                            Color col = Color.Lerp(cBot, cTop, tGrad);

                            // Profundidad sutil en el borde interior
                            float bordeOscuro = Mathf.Clamp01((-d) / 0.12f);
                            col = Color.Lerp(col * 0.72f, col, bordeOscuro);

                            // Fileteado metálico bronce/oro sutil en el contorno
                            float rimMask = Mathf.Exp(-Mathf.Pow((d + 0.026f) / 0.022f, 2f));
                            col = Color.Lerp(col, cRimGold, rimMask * 0.56f);

                            // Reflejo especular suave en el lóbulo superior izquierdo
                            float dxS = (u + 0.34f) * 2.0f;
                            float dyS = (v - 0.30f) * 2.5f;
                            float spec = Mathf.Exp(-(dxS * dxS + dyS * dyS) * 2.3f);
                            col = Color.Lerp(col, cSpec, spec * 0.65f);

                            // Micro-brillo secundario en el lóbulo derecho
                            float dxS2 = (u - 0.36f) * 2.6f;
                            float dyS2 = (v - 0.28f) * 2.8f;
                            float spec2 = Mathf.Exp(-(dxS2 * dxS2 + dyS2 * dyS2) * 3.0f);
                            col = Color.Lerp(col, cSpec, spec2 * 0.24f);

                            col.a = alpha;
                            tex.SetPixel(px, py, col);
                        }
                        else
                        {
                            // Halo exterior cálido sutil
                            float halo = Mathf.Exp(-Mathf.Pow((d - 0.012f) / 0.11f, 2f));
                            Color g = cGlow;
                            g.a *= halo;
                            tex.SetPixel(px, py, g);
                        }
                    }
                    else
                    {
                        // Corazón perdido: cavidad oscura tallada con contorno bronce
                        if (d < 0.014f)
                        {
                            float alphaOut = Mathf.Clamp01((0.014f - d) / 0.026f);
                            float enBorde = Mathf.Clamp01((d + 0.095f) / 0.032f);
                            Color col = Color.Lerp(cVacioCentro, cVacioBorde, enBorde);
                            col.a *= alphaOut;
                            tex.SetPixel(px, py, col);
                        }
                        else
                        {
                            tex.SetPixel(px, py, Color.clear);
                        }
                    }
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Campo de distancia firmado (SDF) exacto de un corazón simétrico estilizado (y en [0..1.10]).
        /// Negativo = interior del corazón, positivo = exterior.
        /// </summary>
        private static float DistanciaCorazonSDF(float x, float y)
        {
            x = Mathf.Abs(x);

            if (y + x > 1.0f)
            {
                float dx = x - 0.25f;
                float dy = y - 0.75f;
                return Mathf.Sqrt(dx * dx + dy * dy) - 0.35355339f; // sqrt(2)/4
            }

            float d1x = x;
            float d1y = y - 1.0f;
            float d1 = d1x * d1x + d1y * d1y;

            float m = 0.5f * Mathf.Max(x + y, 0f);
            float d2x = x - m;
            float d2y = y - m;
            float d2 = d2x * d2x + d2y * d2y;

            return Mathf.Sqrt(Mathf.Min(d1, d2)) * Mathf.Sign(x - y);
        }

        private void CrearRodilloPergaminoUI(string nombre, Transform padre, Vector2 pos, float ancho, float alto)
        {
            GameObject rod = new GameObject(nombre);
            rod.transform.SetParent(padre, false);
            RectTransform rt = rod.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(ancho, alto);
            Image img = rod.AddComponent<Image>();
            img.sprite = spriteTarjeta;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.24f, 0.14f, 0.08f, 1f);
            img.raycastTarget = false;

            // Remates dorados de bronce en ambos extremos del rodillo
            for (int lado = -1; lado <= 1; lado += 2)
            {
                GameObject cap = new GameObject("Remate_" + lado);
                cap.transform.SetParent(rod.transform, false);
                RectTransform crt = cap.AddComponent<RectTransform>();
                crt.anchorMin = new Vector2(lado < 0 ? 0f : 1f, 0.5f);
                crt.anchorMax = new Vector2(lado < 0 ? 0f : 1f, 0.5f);
                crt.anchoredPosition = new Vector2(lado * 6f, 0f);
                crt.sizeDelta = new Vector2(22f, alto + 8f);
                Image cimg = cap.AddComponent<Image>();
                cimg.sprite = spriteTarjeta;
                cimg.type = Image.Type.Sliced;
                cimg.color = AccentGoldColor;
                cimg.raycastTarget = false;
            }
        }

        /// <summary>
        /// Genera una textura de pergamino envejecido (256x256) con grano de papel antiguo,
        /// bordes tostados, doble marco ornamental de tinta y sello de lacre carmesí con emblema dorado.
        /// </summary>
        private static Sprite CrearSpritePergaminoAntiguo()
        {
            const int w = 256;
            const int h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color cCentro = new Color(0.94f, 0.88f, 0.72f, 1f);
            Color cBorde = new Color(0.75f, 0.61f, 0.39f, 1f);
            Color cQuemado = new Color(0.42f, 0.28f, 0.14f, 1f);
            Color cMarco = new Color(0.45f, 0.29f, 0.14f, 0.78f);
            Color cLacre = new Color(0.66f, 0.13f, 0.12f, 1f);
            Color cLacreBrillo = new Color(0.86f, 0.28f, 0.22f, 1f);
            Color cOro = new Color(0.92f, 0.75f, 0.36f, 1f);

            for (int py = 0; py < h; py++)
            {
                float v = (py + 0.5f) / h;
                for (int px = 0; px < w; px++)
                {
                    float u = (px + 0.5f) / w;

                    // Ruido orgánico multicapa de fibra de pergamino
                    float n1 = Mathf.PerlinNoise(u * 6.5f + 2.1f, v * 6.5f + 4.3f);
                    float n2 = Mathf.PerlinNoise(u * 22.0f + 9.7f, v * 22.0f + 1.5f);
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    float rad = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 0.78f);

                    Color col = Color.Lerp(cCentro, cBorde, Mathf.Clamp01(rad * 0.82f + (n1 - 0.5f) * 0.28f));
                    col *= (0.94f + n2 * 0.10f);

                    // Oscurecimiento suave en los bordes quemados del pergamino
                    float quemado = Mathf.SmoothStep(0.88f, 1.0f, edge);
                    col = Color.Lerp(col, cQuemado, quemado * 0.68f);

                    // Doble marco ornamental de tinta fina
                    bool marcoExt = (Mathf.Abs(Mathf.Abs(dx) - 0.89f) < 0.009f && Mathf.Abs(dy) <= 0.895f)
                                 || (Mathf.Abs(Mathf.Abs(dy) - 0.89f) < 0.009f && Mathf.Abs(dx) <= 0.895f);
                    bool marcoInt = (Mathf.Abs(Mathf.Abs(dx) - 0.855f) < 0.005f && Mathf.Abs(dy) <= 0.86f)
                                 || (Mathf.Abs(Mathf.Abs(dy) - 0.855f) < 0.005f && Mathf.Abs(dx) <= 0.86f);
                    if (marcoExt || marcoInt)
                    {
                        col = Color.Lerp(col, cMarco, 0.75f);
                    }

                    // Florituras cuadradas doradas en las 4 esquinas del marco
                    if (Mathf.Abs(Mathf.Abs(dx) - 0.872f) < 0.022f && Mathf.Abs(Mathf.Abs(dy) - 0.872f) < 0.022f)
                    {
                        col = Color.Lerp(col, cOro, 0.70f);
                    }

                    // Sello de lacre rojo carmesí estampado en la esquina inferior derecha
                    float sx = (u - 0.84f) * 10.5f;
                    float sy = (v - 0.13f) * 10.5f;
                    float sr = Mathf.Sqrt(sx * sx + sy * sy);
                    float ondaLacre = 0.88f + 0.08f * Mathf.Sin(Mathf.Atan2(sy, sx) * 7f);
                    if (sr < ondaLacre)
                    {
                        float aa = Mathf.Clamp01((ondaLacre - sr) / 0.10f);
                        Color cl = sr < 0.56f ? cLacreBrillo : cLacre;
                        if (Mathf.Abs(sr - 0.56f) < 0.08f) cl = Color.Lerp(cl, cOro, 0.75f);
                        if (sr < 0.24f) cl = Color.Lerp(cl, cOro, 0.65f);
                        col = Color.Lerp(col, cl, aa);
                    }

                    col.a = 1f;
                    tex.SetPixel(px, py, col);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CrearSpriteRectRedondeado(bool soloBorde)
        {
            const int res = 64;
            const float radio = 10f;
            const float grosor = 2.5f;
            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            float mitad = res * 0.5f;
            float halfBox = mitad - radio - 1f;

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - mitad) - halfBox;
                    float dy = Mathf.Abs(y + 0.5f - mitad) - halfBox;
                    float qx = Mathf.Max(dx, 0f);
                    float qy = Mathf.Max(dy, 0f);
                    float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radio;

                    float alpha;
                    if (soloBorde)
                    {
                        float outA = Mathf.Clamp01(0.5f - dist);
                        float inA = Mathf.Clamp01(dist + grosor + 0.5f);
                        alpha = outA * inA;
                    }
                    else
                    {
                        alpha = Mathf.Clamp01(0.5f - dist);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
        }
    }
}
