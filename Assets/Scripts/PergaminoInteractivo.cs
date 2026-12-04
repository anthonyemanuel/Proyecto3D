using System.Collections.Generic;
using UnityEngine;
using SneakyRecycling.UI;

/// <summary>
/// Pergamino antiguo 3D elaborado (con rodillos de madera, remates de bronce, textura manuscrita con sello de lacre,
/// atril de plataforma o soporte de pared, aura cálida y sonido de papel) interactuable con la tecla E.
/// </summary>
public class PergaminoInteractivo : MonoBehaviour
{
    [Header("Contenido del Pergamino")]
    public string cejaFase = "REGISTRO DEL MUSEO  ·  FASE 01";
    public string tituloPergamino = "EL CORREDOR DEL ÁCIDO";
    [TextArea(2, 5)]
    public string mensajeNarrativo = "";
    [TextArea(2, 5)]
    public string objetivoFase = "";
    public string etiquetaPrompt = "[ E ]  LEER PERGAMINO · FASE 1";

    [Header("Montaje e Interacción")]
    public bool montarEnAtril = false;
    public float radioInteraccion = 3.4f;

    private static readonly List<PergaminoInteractivo> Todos = new List<PergaminoInteractivo>();
    private static PergaminoInteractivo pergaminoAbierto = null;
    private static PergaminoInteractivo pergaminoEnRango = null;
    private static int frameUltimoEvaluo = -1;
    private static int frameUltimoCierre = -1;

    public static bool HayPergaminoAbierto => pergaminoAbierto != null;
    public static bool CerradoEnEsteFrame => Time.frameCount == frameUltimoCierre;
    public static bool JugadorCercaDePergamino => pergaminoEnRango != null;

    private static Texture2D texPergamino3D;
    private static AudioClip clipPapel;

    private Transform jugador;
    private Transform pivoteFlotante;
    private Light luzCalida;
    private AudioSource audioFuente;
    private bool construido = false;
    private Vector3 posBaseFlotante;

    public void ConfigurarYConstruir(
        string ceja,
        string titulo,
        string mensaje,
        string objetivo,
        string prompt,
        bool enAtril,
        float radio = 3.4f)
    {
        cejaFase = ceja;
        tituloPergamino = titulo;
        mensajeNarrativo = mensaje;
        objetivoFase = objetivo;
        etiquetaPrompt = prompt;
        montarEnAtril = enAtril;
        radioInteraccion = radio;

        if (!construido)
        {
            ConstruirModelo3D();
        }
    }

    private void OnEnable()
    {
        if (!Todos.Contains(this)) Todos.Add(this);
    }

    private void OnDisable()
    {
        Todos.Remove(this);
        if (pergaminoAbierto == this)
        {
            pergaminoAbierto = null;
            VidasHUDController.CerrarModalPergamino();
        }
        if (pergaminoEnRango == this)
        {
            pergaminoEnRango = null;
            VidasHUDController.ActualizarPromptPergamino(false);
        }
    }

    private void Start()
    {
        if (!construido) ConstruirModelo3D();
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) jugador = p.transform;
    }

    private void Update()
    {
        if (jugador == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) jugador = p.transform;
        }

        // Animación sutil del resplandor cálido y micro-respiración en pared
        if (luzCalida != null)
        {
            float pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.6f + GetInstanceID());
            bool esCercano = pergaminoEnRango == this;
            luzCalida.intensity = (esCercano ? 1.85f : 1.15f) + pulso * 0.35f;
        }

        if (pivoteFlotante != null && !montarEnAtril)
        {
            float osc = Mathf.Sin(Time.time * 1.9f + GetInstanceID()) * 0.015f;
            pivoteFlotante.localPosition = posBaseFlotante + new Vector3(0f, osc, 0f);
        }

        // Evaluar el pergamino más cercano y la tecla E una sola vez por frame para todos los pergaminos
        if (frameUltimoEvaluo != Time.frameCount)
        {
            frameUltimoEvaluo = Time.frameCount;
            EvaluarInteraccionGlobal(jugador);
        }
    }

    private static void EvaluarInteraccionGlobal(Transform refJugador)
    {
        if (Time.timeScale <= 0.01f)
        {
            if (pergaminoAbierto != null)
            {
                pergaminoAbierto = null;
                VidasHUDController.CerrarModalPergamino();
            }
            return;
        }

        // Si hay un pergamino abierto, cerrar con E o ESC
        if (pergaminoAbierto != null)
        {
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape))
            {
                pergaminoAbierto.ReproducirSonidoPapel(0.92f);
                pergaminoAbierto = null;
                frameUltimoCierre = Time.frameCount;
                VidasHUDController.CerrarModalPergamino();
            }
            return;
        }

        if (refJugador == null)
        {
            pergaminoEnRango = null;
            VidasHUDController.ActualizarPromptPergamino(false);
            return;
        }

        MonsterAI ai = FindFirstObjectByType<MonsterAI>();
        if (ai != null && (ai.JuegoTerminado || ai.EnSecuenciaAtrapar))
        {
            pergaminoEnRango = null;
            VidasHUDController.ActualizarPromptPergamino(false);
            return;
        }

        // Buscar el pergamino más cercano dentro de su radio de interacción
        PergaminoInteractivo mejor = null;
        float menorDist = float.MaxValue;
        for (int i = 0; i < Todos.Count; i++)
        {
            PergaminoInteractivo p = Todos[i];
            if (p == null || !p.gameObject.activeInHierarchy) continue;

            float d = Vector3.Distance(refJugador.position + Vector3.up * 0.5f, p.transform.position + Vector3.up * (p.montarEnAtril ? 0.9f : 0f));
            if (d <= p.radioInteraccion && d < menorDist)
            {
                menorDist = d;
                mejor = p;
            }
        }

        pergaminoEnRango = mejor;

        if (mejor != null)
        {
            VidasHUDController.ActualizarPromptPergamino(true, mejor.etiquetaPrompt);

            if (Input.GetKeyDown(KeyCode.E))
            {
                pergaminoAbierto = mejor;
                mejor.ReproducirSonidoPapel(1.06f);
                VidasHUDController.AbrirModalPergamino(
                    mejor.cejaFase,
                    mejor.tituloPergamino,
                    mejor.mensajeNarrativo,
                    mejor.objetivoFase
                );
            }
        }
        else
        {
            VidasHUDController.ActualizarPromptPergamino(false);
        }
    }

    private void ReproducirSonidoPapel(float pitch)
    {
        if (audioFuente == null || clipPapel == null) return;
        audioFuente.pitch = pitch;
        audioFuente.PlayOneShot(clipPapel, 0.70f);
    }

    // ==================== CONSTRUCCIÓN DEL MODELO 3D ARTESANAL ====================

    private void ConstruirModelo3D()
    {
        construido = true;

        if (texPergamino3D == null) texPergamino3D = CrearTexturaPergamino3D();
        if (clipPapel == null) clipPapel = SintetizarClipPapel();

        Shader shaderLit = Shader.Find("Universal Render Pipeline/Lit");
        if (shaderLit == null) shaderLit = Shader.Find("Standard");
        Shader shaderUnlit = Shader.Find("Sprites/Default");
        if (shaderUnlit == null) shaderUnlit = Shader.Find("Universal Render Pipeline/Unlit");

        Material matMadera = CrearMatLit(shaderLit, new Color(0.24f, 0.13f, 0.07f, 1f), 0.15f, 0.35f, Color.black);
        Material matObsidiana = CrearMatLit(shaderLit, new Color(0.10f, 0.09f, 0.08f, 1f), 0.62f, 0.45f, Color.black);
        Material matBronce = CrearMatLit(shaderLit, new Color(0.72f, 0.56f, 0.30f, 1f), 0.85f, 0.65f, new Color(0.22f, 0.16f, 0.06f, 1f));
        Material matLacre = CrearMatLit(shaderLit, new Color(0.72f, 0.12f, 0.10f, 1f), 0.10f, 0.52f, new Color(0.25f, 0.03f, 0.02f, 1f));
        Material matPapelBase = CrearMatLit(shaderLit, new Color(0.88f, 0.79f, 0.58f, 1f), 0.05f, 0.25f, new Color(0.20f, 0.16f, 0.09f, 1f));

        Material matHojaFrente = new Material(shaderUnlit);
        matHojaFrente.mainTexture = texPergamino3D;
        matHojaFrente.color = Color.white;

        GameObject hojaRoot = new GameObject("Pergamino3D_Cuerpo");
        hojaRoot.transform.SetParent(transform, false);
        pivoteFlotante = hojaRoot.transform;

        if (montarEnAtril)
        {
            // --- MONTAJE EN ATRIL DE MUSEO SOBRE PLATAFORMA (FASE 1) ---
            // Pedestal obsidiana + ribete bronce + fuste + bandeja inclinada
            CrearPieza(transform, "BaseAtril", PrimitiveType.Cube,
                new Vector3(0f, 0.05f, 0f), new Vector3(0.56f, 0.10f, 0.56f), Vector3.zero, matObsidiana);
            CrearPieza(transform, "RibeteAtril", PrimitiveType.Cube,
                new Vector3(0f, 0.115f, 0f), new Vector3(0.46f, 0.03f, 0.46f), Vector3.zero, matBronce);
            CrearPieza(transform, "ColumnaAtril", PrimitiveType.Cylinder,
                new Vector3(0f, 0.54f, 0f), new Vector3(0.12f, 0.43f, 0.12f), Vector3.zero, matObsidiana);
            CrearPieza(transform, "AnilloColumna", PrimitiveType.Cylinder,
                new Vector3(0f, 0.54f, 0f), new Vector3(0.16f, 0.03f, 0.16f), Vector3.zero, matBronce);
            CrearPieza(transform, "BandejaAtril", PrimitiveType.Cube,
                new Vector3(0f, 0.96f, 0.02f), new Vector3(0.68f, 0.04f, 0.54f), new Vector3(38f, 0f, 0f), matMadera);
            CrearPieza(transform, "BordeBandeja", PrimitiveType.Cube,
                new Vector3(0f, 0.80f, 0.23f), new Vector3(0.68f, 0.05f, 0.04f), new Vector3(38f, 0f, 0f), matBronce);

            // Colocar el pergamino recostado sobre la bandeja inclinada mirando hacia +Z (hacia el jugador)
            hojaRoot.transform.localPosition = new Vector3(0f, 1.00f, 0.05f);
            hojaRoot.transform.localRotation = Quaternion.Euler(-52f, 0f, 0f);
            hojaRoot.transform.localScale = Vector3.one * 0.78f;
        }
        else
        {
            // --- MONTAJE COLGADO EN PARED (FASES 2, 3 Y FINAL) ---
            // Clavo / gancho metálico bronce fijado al muro + cordón dorado en V
            CrearPieza(transform, "ClavoPared", PrimitiveType.Cylinder,
                new Vector3(0f, 0.56f, 0.03f), new Vector3(0.06f, 0.04f, 0.06f), new Vector3(90f, 0f, 0f), matBronce);
            CrearPieza(transform, "CordonIzq", PrimitiveType.Cube,
                new Vector3(-0.14f, 0.46f, 0.045f), new Vector3(0.018f, 0.34f, 0.018f), new Vector3(0f, 0f, -52f), matBronce);
            CrearPieza(transform, "CordonDer", PrimitiveType.Cube,
                new Vector3( 0.14f, 0.46f, 0.045f), new Vector3(0.018f, 0.34f, 0.018f), new Vector3(0f, 0f,  52f), matBronce);

            hojaRoot.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            hojaRoot.transform.localRotation = Quaternion.identity;
            hojaRoot.transform.localScale = Vector3.one * 1.05f;
        }

        posBaseFlotante = hojaRoot.transform.localPosition;

        // 1. Cuerpo grueso del pergamino (da volumen 3D real al mirarlo de lado)
        CrearPieza(hojaRoot.transform, "VolumenHoja", PrimitiveType.Cube,
            new Vector3(0f, 0f, 0f), new Vector3(0.58f, 0.74f, 0.016f), Vector3.zero, matPapelBase);

        // 2. Cara frontal ilustrada con textura HD de pergamino envejecido, caligrafía y sello
        GameObject quadFrente = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quadFrente.name = "CaraIlustrada";
        quadFrente.transform.SetParent(hojaRoot.transform, false);
        quadFrente.transform.localPosition = new Vector3(0f, 0f, 0.010f);
        quadFrente.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // mira hacia +Z
        quadFrente.transform.localScale = new Vector3(0.58f, 0.74f, 1f);
        Destroy(quadFrente.GetComponent<Collider>());
        MeshRenderer mrQ = quadFrente.GetComponent<MeshRenderer>();
        mrQ.sharedMaterial = matHojaFrente;
        mrQ.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 3. Rodillos superior e inferior de madera torneada + remates de bronce dorado
        ConstruirRodillo3D(hojaRoot.transform, "RodilloSup", 0.38f, matMadera, matBronce);
        ConstruirRodillo3D(hojaRoot.transform, "RodilloInf", -0.38f, matMadera, matBronce);

        // 4. Sello de lacre rojo 3D en relieve en la esquina inferior derecha + listón carmesí
        CrearPieza(hojaRoot.transform, "SelloLacre3D", PrimitiveType.Cylinder,
            new Vector3(0.18f, -0.24f, 0.018f), new Vector3(0.105f, 0.012f, 0.105f), new Vector3(90f, 0f, 0f), matLacre);
        CrearPieza(hojaRoot.transform, "EmblemaOroLacre", PrimitiveType.Cylinder,
            new Vector3(0.18f, -0.24f, 0.025f), new Vector3(0.055f, 0.008f, 0.055f), new Vector3(90f, 0f, 0f), matBronce);
        CrearPieza(hojaRoot.transform, "CintaLacreA", PrimitiveType.Cube,
            new Vector3(0.155f, -0.31f, 0.012f), new Vector3(0.028f, 0.09f, 0.006f), new Vector3(0f, 0f, 16f), matLacre);
        CrearPieza(hojaRoot.transform, "CintaLacreB", PrimitiveType.Cube,
            new Vector3(0.205f, -0.31f, 0.012f), new Vector3(0.028f, 0.09f, 0.006f), new Vector3(0f, 0f, -16f), matLacre);

        // 5. Luz puntual cálida ámbar para que el pergamino destaque con elegancia en la oscuridad
        GameObject objLuz = new GameObject("LuzCalidaPergamino");
        objLuz.transform.SetParent(transform, false);
        objLuz.transform.localPosition = montarEnAtril ? new Vector3(0f, 1.38f, 0.32f) : new Vector3(0f, 0.05f, 0.42f);
        luzCalida = objLuz.AddComponent<Light>();
        luzCalida.type = LightType.Point;
        luzCalida.color = new Color(1.0f, 0.82f, 0.46f, 1f);
        luzCalida.range = 4.0f;
        luzCalida.intensity = 1.25f;
        luzCalida.shadows = LightShadows.None;

        // 6. Chispas doradas muy tenues para señalar interactividad
        GameObject objPart = new GameObject("ParticulasDoradasPergamino");
        objPart.transform.SetParent(transform, false);
        objPart.transform.localPosition = montarEnAtril ? new Vector3(0f, 1.05f, 0.05f) : new Vector3(0f, 0f, 0.14f);
        ParticleSystem ps = objPart.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.playOnAwake = false;
        m.loop = true;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.42f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.048f);
        m.gravityModifier = -0.10f;
        m.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.98f, 0.84f, 0.42f, 0.85f),
            new Color(1.0f, 0.95f, 0.72f, 0.70f)
        );
        m.maxParticles = 24;
        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 5f;
        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(0.45f, 0.55f, 0.15f);
        var rend = objPart.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        Material matChispa = new Material(shaderUnlit);
        matChispa.mainTexture = TrashItem.CrearTexturaChispa();
        rend.material = matChispa;
        ps.Play();

        // 7. Audio
        audioFuente = gameObject.AddComponent<AudioSource>();
        audioFuente.playOnAwake = false;
        audioFuente.spatialBlend = 0f;
    }

    private static void ConstruirRodillo3D(Transform padre, string nombre, float localY, Material matMadera, Material matBronce)
    {
        CrearPieza(padre, nombre + "_Madera", PrimitiveType.Cylinder,
            new Vector3(0f, localY, 0.008f), new Vector3(0.062f, 0.34f, 0.062f), new Vector3(0f, 0f, 90f), matMadera);
        CrearPieza(padre, nombre + "_TapaIzq", PrimitiveType.Cylinder,
            new Vector3(-0.355f, localY, 0.008f), new Vector3(0.082f, 0.032f, 0.082f), new Vector3(0f, 0f, 90f), matBronce);
        CrearPieza(padre, nombre + "_TapaDer", PrimitiveType.Cylinder,
            new Vector3( 0.355f, localY, 0.008f), new Vector3(0.082f, 0.032f, 0.082f), new Vector3(0f, 0f, 90f), matBronce);
    }

    private static void CrearPieza(Transform padre, string nombre, PrimitiveType tipo, Vector3 pos, Vector3 escala, Vector3 euler, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        g.name = nombre;
        g.transform.SetParent(padre, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = escala;
        Destroy(g.GetComponent<Collider>());
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Material CrearMatLit(Shader shader, Color baseColor, float metallic, float smoothness, Color emission)
    {
        Material m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
        else m.color = baseColor;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0.001f)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
        }
        return m;
    }

    /// <summary>
    /// Genera una textura 256x320 de pergamino antiguo con marco ornamental y líneas de caligrafía manuscrita.
    /// </summary>
    private static Texture2D CrearTexturaPergamino3D()
    {
        const int w = 256;
        const int h = 320;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color cPapel = new Color(0.95f, 0.88f, 0.71f, 1f);
        Color cBorde = new Color(0.72f, 0.56f, 0.34f, 1f);
        Color cTinta = new Color(0.24f, 0.14f, 0.07f, 1f);
        Color cRojo = new Color(0.62f, 0.15f, 0.11f, 1f);
        Color cOro = new Color(0.84f, 0.65f, 0.28f, 1f);

        for (int py = 0; py < h; py++)
        {
            float v = (py + 0.5f) / h;
            for (int px = 0; px < w; px++)
            {
                float u = (px + 0.5f) / w;

                float n1 = Mathf.PerlinNoise(u * 7f + 3.1f, v * 9f + 1.7f);
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));

                Color col = Color.Lerp(cPapel, cBorde, Mathf.Clamp01(edge * 0.65f + (n1 - 0.5f) * 0.25f));

                // Doble borde ornamental
                bool bExt = (Mathf.Abs(Mathf.Abs(dx) - 0.86f) < 0.015f && Mathf.Abs(dy) <= 0.88f)
                         || (Mathf.Abs(Mathf.Abs(dy) - 0.88f) < 0.015f && Mathf.Abs(dx) <= 0.86f);
                if (bExt) col = Color.Lerp(col, cTinta, 0.65f);

                // Encabezado rojo ornamental arriba
                if (v > 0.78f && v < 0.82f && u > 0.22f && u < 0.78f)
                {
                    col = Color.Lerp(col, cRojo, 0.82f);
                }
                // Separador dorado
                if (Mathf.Abs(v - 0.73f) < 0.007f && u > 0.18f && u < 0.82f)
                {
                    col = Color.Lerp(col, cOro, 0.85f);
                }

                // Renglones orgánicos simulando escritura manuscrita en tinta sepia
                if (v > 0.22f && v < 0.69f && u > 0.16f && u < 0.84f)
                {
                    float fila = (v - 0.22f) / 0.055f;
                    float fracFila = fila - Mathf.Floor(fila);
                    int idxFila = Mathf.FloorToInt(fila);
                    float maxU = (idxFila % 3 == 0) ? 0.66f : 0.82f;
                    if (u < maxU && fracFila > 0.32f && fracFila < 0.58f)
                    {
                        float trazo = Mathf.PerlinNoise(u * 38f + idxFila * 4.3f, v * 28f);
                        if (trazo > 0.34f)
                        {
                            col = Color.Lerp(col, cTinta, (trazo - 0.34f) * 1.15f);
                        }
                    }
                }

                col.a = 1f;
                tex.SetPixel(px, py, col);
            }
        }

        tex.Apply();
        return tex;
    }

    private static AudioClip SintetizarClipPapel()
    {
        int frec = 22050;
        float dur = 0.36f;
        int n = Mathf.FloorToInt(frec * dur);
        float[] data = new float[n];
        System.Random rng = new System.Random(404);

        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / frec;
            float env = Mathf.Clamp01(t * 35f) * Mathf.Exp(-t * 6.5f);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += 0.35f * (white - lp1);
            lp2 += 0.08f * (lp1 - lp2);
            float rustle = (lp1 - lp2) * 1.15f; // roce suave de pergamino
            float chime = Mathf.Sin(2f * Mathf.PI * 740f * t) * 0.12f * Mathf.Exp(-t * 9f);
            data[i] = Mathf.Clamp((rustle + chime) * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("PergaminoPapelSFX", n, 1, frec, false);
        clip.SetData(data, 0);
        return clip;
    }
}
