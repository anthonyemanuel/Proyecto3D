using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SneakyRecycling.UI
{
    /// <summary>
    /// Muestra un aviso superior no invasivo cuando el jugador pisa el agua
    /// o mientras el monstruo investiga el último ruido generado.
    /// Se oculta automáticamente en pausa, secuencia de atrapado, Game Over o victoria.
    /// </summary>
    public class WaterAlertHUDController : MonoBehaviour
    {
        [Header("Referencias UI")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image outlineImage;
        [SerializeField] private Image leftBarImage;
        [SerializeField] private Image pulseDotImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;

        [Header("Paleta de Estados")]
        [SerializeField] private Color dangerBgColor = new Color(0.102f, 0.047f, 0.043f, 0.93f);
        [SerializeField] private Color dangerAccentColor = new Color(0.851f, 0.239f, 0.212f, 1.0f);
        [SerializeField] private Color dangerBrightColor = new Color(0.949f, 0.408f, 0.357f, 1.0f);

        [SerializeField] private Color searchBgColor = new Color(0.102f, 0.078f, 0.051f, 0.90f);
        [SerializeField] private Color searchAccentColor = new Color(0.847f, 0.659f, 0.357f, 1.0f);
        [SerializeField] private Color searchBrightColor = new Color(0.949f, 0.808f, 0.518f, 1.0f);

        [SerializeField] private Color textPrimaryColor = new Color(0.937f, 0.902f, 0.835f, 1.0f);

        [Header("Transiciones")]
        [SerializeField] private float fadeInSpeed = 8.0f;
        [SerializeField] private float fadeOutSpeed = 4.5f;
        [SerializeField] private float closeMonsterDistance = 10.0f;

        private DetectorAgua detectorAgua;
        private MonsterAI monsterAI;
        private float nextLookupTime;
        private int lastVisualMode = -1;

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
        }

        private void Start()
        {
            FindSceneReferences();
        }

        private void Update()
        {
            if (canvasGroup == null) return;

            if ((detectorAgua == null || monsterAI == null) && Time.unscaledTime >= nextLookupTime)
            {
                nextLookupTime = Time.unscaledTime + 0.5f;
                FindSceneReferences();
            }

            bool hiddenByOverlay = Time.timeScale <= 0.01f
                || (monsterAI != null && (monsterAI.JuegoTerminado || monsterAI.EnSecuenciaAtrapar));

            int desiredMode = 0;
            bool monsterVeryClose = false;

            if (!hiddenByOverlay)
            {
                bool inWater = detectorAgua != null && detectorAgua.estaEnAgua;
                bool investigating = monsterAI != null && monsterAI.EstaInvestigando;

                if (inWater)
                {
                    desiredMode = 1;
                    if (monsterAI != null && detectorAgua != null)
                    {
                        float dist = Vector3.Distance(monsterAI.transform.position, detectorAgua.transform.position);
                        monsterVeryClose = dist < closeMonsterDistance;
                    }
                }
                else if (investigating)
                {
                    desiredMode = 2;
                }
            }

            float targetAlpha = desiredMode > 0 ? 1f : 0f;
            float speed = desiredMode > 0 ? fadeInSpeed : (hiddenByOverlay ? 12f : fadeOutSpeed);
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * speed);

            if (desiredMode > 0)
            {
                ApplyVisualContent(desiredMode, monsterVeryClose);
                UpdatePulseEffect(desiredMode, monsterVeryClose);
            }
            else if (canvasGroup.alpha <= 0.001f)
            {
                lastVisualMode = 0;
            }
        }

        /// <summary>
        /// Permite previsualizar estados en el Editor sin ejecutar la partida (0 = oculto, 1 = agua, 2 = investigando).
        /// </summary>
        public void AplicarVistaPrevia(int estado)
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) return;

            if (estado <= 0)
            {
                canvasGroup.alpha = 0f;
                lastVisualMode = 0;
                return;
            }

            lastVisualMode = -1;
            ApplyVisualContent(estado, false);
            canvasGroup.alpha = 1f;
        }

        private void FindSceneReferences()
        {
            if (detectorAgua == null) detectorAgua = FindFirstObjectByType<DetectorAgua>();
            if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();
        }

        private void ApplyVisualContent(int mode, bool monsterVeryClose)
        {
            int stateKey = mode == 1 && monsterVeryClose ? 11 : mode;
            if (lastVisualMode == stateKey) return;
            lastVisualMode = stateKey;

            bool isDanger = mode == 1;
            Color bg = isDanger ? dangerBgColor : searchBgColor;
            Color accent = isDanger ? dangerAccentColor : searchAccentColor;
            Color bright = isDanger ? dangerBrightColor : searchBrightColor;

            if (backgroundImage != null) backgroundImage.color = bg;
            if (outlineImage != null)
            {
                Color oc = accent;
                oc.a = 0.85f;
                outlineImage.color = oc;
            }
            if (leftBarImage != null) leftBarImage.color = accent;
            if (pulseDotImage != null) pulseDotImage.color = bright;

            if (titleText != null)
            {
                titleText.color = bright;
                titleText.text = isDanger ? "¡ESTÁS EN EL AGUA!" : "¡MANTÉN EL SIGILO!";
            }

            if (subtitleText != null)
            {
                subtitleText.color = textPrimaryColor;
                if (isDanger)
                {
                    subtitleText.text = monsterVeryClose
                        ? "¡Sube a una plataforma segura! El monstruo está muy cerca..."
                        : "El monstruo escuchó el ruido y te está buscando...";
                }
                else
                {
                    subtitleText.text = "El monstruo está buscando el último ruido...";
                }
            }
        }

        private void UpdatePulseEffect(int mode, bool monsterVeryClose)
        {
            float freq = mode == 1 ? (monsterVeryClose ? 7.5f : 4.8f) : 2.6f;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * freq);

            Color accent = mode == 1 ? dangerAccentColor : searchAccentColor;
            Color bright = mode == 1 ? dangerBrightColor : searchBrightColor;

            if (outlineImage != null)
            {
                Color oc = Color.Lerp(accent, bright, wave * 0.65f);
                oc.a = Mathf.Lerp(0.55f, 0.96f, wave);
                outlineImage.color = oc;
            }

            if (pulseDotImage != null)
            {
                float s = Mathf.Lerp(0.86f, 1.18f, wave);
                pulseDotImage.rectTransform.localScale = new Vector3(s, s, 1f);
                Color dc = Color.Lerp(accent, bright, wave);
                dc.a = Mathf.Lerp(0.70f, 1.0f, wave);
                pulseDotImage.color = dc;
            }
        }
    }
}
