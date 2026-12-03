using UnityEngine;

public class ControlMusica : MonoBehaviour
{
    [Header("Referencias")]
    public AudioSource fuenteMusica;
    public AudioClip musicaAmbiente;
    public AudioClip musicaTension;
    public DetectorAgua detectorAgua;

    [Header("Transición Suave de Tensión")]
    [Tooltip("Distancia máxima del monstruo para activar la música de tensión al estar en el agua")]
    public float distanciaTension = 16f;
    [Range(0f, 1f)] public float volumenMaxTension = 0.24f;
    public float velocidadFadeEntrada = 1.6f;
    public float velocidadFadeSalida = 0.9f;

    private AudioSource fuenteTension;
    private Transform monstruoTransform;
    private float volumenBaseAmbiente = 0.4f;
    private float factorTension = 0f;

    void Start()
    {
        if (fuenteMusica == null)
        {
            fuenteMusica = GetComponent<AudioSource>();
        }

        if (fuenteMusica != null)
        {
            volumenBaseAmbiente = fuenteMusica.volume > 0.01f ? fuenteMusica.volume : 0.4f;
            if (musicaAmbiente != null && fuenteMusica.clip != musicaAmbiente)
            {
                fuenteMusica.clip = musicaAmbiente;
                fuenteMusica.loop = true;
                if (!fuenteMusica.isPlaying) fuenteMusica.Play();
            }
        }

        if (detectorAgua == null)
        {
            GameObject jugador = GameObject.FindGameObjectWithTag("Player");
            if (jugador != null)
            {
                detectorAgua = jugador.GetComponent<DetectorAgua>();
            }
        }

        MonsterAI ai = FindFirstObjectByType<MonsterAI>();
        if (ai != null)
        {
            monstruoTransform = ai.transform;
        }

        if (musicaTension != null)
        {
            GameObject objTension = new GameObject("AudioMusicaTension");
            objTension.transform.SetParent(transform, false);
            fuenteTension = objTension.AddComponent<AudioSource>();
            fuenteTension.clip = musicaTension;
            fuenteTension.loop = true;
            fuenteTension.playOnAwake = false;
            fuenteTension.spatialBlend = 0f;
            fuenteTension.volume = 0f;
        }
    }

    void Update()
    {
        if (detectorAgua == null || fuenteMusica == null) return;

        float cercania = 0f;
        if (detectorAgua.estaEnAgua && monstruoTransform != null)
        {
            float dist = Vector3.Distance(monstruoTransform.position, detectorAgua.transform.position);
            if (dist <= distanciaTension)
            {
                cercania = Mathf.Clamp01(1f - (dist / Mathf.Max(1f, distanciaTension)) * 0.55f);
            }
        }
        else if (detectorAgua.estaEnAgua && monstruoTransform == null)
        {
            cercania = 0.7f;
        }

        float objetivo = cercania;
        float velocidad = objetivo > factorTension ? velocidadFadeEntrada : velocidadFadeSalida;
        factorTension = Mathf.MoveTowards(factorTension, objetivo, Time.deltaTime * velocidad);

        // Atenúa suavemente la música ambiente sin cortarla ni reiniciar clips de golpe
        fuenteMusica.volume = Mathf.Lerp(volumenBaseAmbiente, volumenBaseAmbiente * 0.35f, factorTension);

        if (fuenteTension != null)
        {
            if (factorTension > 0.005f)
            {
                if (!fuenteTension.isPlaying) fuenteTension.Play();
                fuenteTension.volume = volumenMaxTension * factorTension;
            }
            else
            {
                fuenteTension.volume = 0f;
                if (fuenteTension.isPlaying) fuenteTension.Pause();
            }
        }
    }
}