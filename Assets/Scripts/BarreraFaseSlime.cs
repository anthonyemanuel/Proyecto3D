using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Barrera energética interactiva inspirada en las puertas/zonas selladas de Slime Rancher:
/// - Prácticamente invisible de lejos; al acercarse el jugador emerge con transición hexagonal celular fluida.
/// - Reacciona a la cercanía del jugador desplazando su emblema holográfico y emitiendo ondas de impacto al chocar.
/// - Bloquea tanto al jugador (BoxCollider) como a la IA (NavMeshObstacle con carving) hasta completar la fase.
/// - Al desbloquearse reproduce una disolución radial por hexágonos, estallido de partículas y acorde cristalino.
/// </summary>
public class BarreraFaseSlime : MonoBehaviour
{
    [Header("Identidad y Progresión")]
    public int faseRequeridaParaAbrir = 1;
    public int faseQueDesbloquea = 2;
    public string nombreZonaDestino = "Galería Central";

    [Header("Dimensiones del Portal (en metros)")]
    public float ancho = 6.4f;
    public float alto = 5.4f;
    public float grosorColision = 0.55f;
    public float alturaExtraColision = 9.0f;

    [Header("Proximidad estilo Slime Rancher")]
    public float radioAparicion = 10.5f;
    public float radioVisibilidadPlena = 2.6f;
    public float distanciaRechazo = 1.65f;
    public float densidadHexagonos = 2.25f;

    [Header("Paleta Visual de la Barrera")]
    public Color colorPrincipal = new Color(0.16f, 0.84f, 0.96f, 1f);
    public Color colorAcento = new Color(0.95f, 0.79f, 0.40f, 1f);
    public Color colorRechazo = new Color(1.0f, 0.34f, 0.22f, 1f);
    public Color colorDesbloqueo = new Color(0.28f, 0.95f, 0.62f, 1f);

    public bool EstaDesbloqueada => desbloqueada;

    private Transform jugador;
    private BoxCollider colisionSolida;
    private NavMeshObstacle obstaculoNav;
    private Material matBarrera;
    private MeshRenderer rendBarrera;
    private Light luzPortal;
    private ParticleSystem particulasAmbiente;
    private ParticleSystem particulasApertura;

    // Pilares laterales y emblema central holográfico
    private Material matCristalIzq;
    private Material matCristalDer;
    private Transform emblemaCentral;
    private Transform anilloExterior;
    private Transform anilloInterior;
    private Transform nucleoRombo;
    private Material matEmblema;

    // Audio sintetizado (sin requerir archivos externos)
    private AudioSource audioFuente;
    private static AudioClip clipRechazo;
    private static AudioClip clipDesbloqueo;
    private static Texture2D texHexFallback;

    private bool construida = false;
    private bool desbloqueada = false;
    private bool enAnimacionDesbloqueo = false;
    private float progresoOnda = 1.5f;
    private float proximoRechazoPermitido = 0f;
    private float proximidadSuavizada = 0f;

    private static readonly int IdPlayerPos = Shader.PropertyToID("_PlayerPos");
    private static readonly int IdWallSize = Shader.PropertyToID("_WallSize");
    private static readonly int IdHexScale = Shader.PropertyToID("_HexScale");
    private static readonly int IdRevealRadius = Shader.PropertyToID("_RevealRadius");
    private static readonly int IdFullRevealRadius = Shader.PropertyToID("_FullRevealRadius");
    private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
    private static readonly int IdLockedFlashColor = Shader.PropertyToID("_LockedFlashColor");
    private static readonly int IdRippleOrigin = Shader.PropertyToID("_RippleOrigin");
    private static readonly int IdRippleTime = Shader.PropertyToID("_RippleTime");
    private static readonly int IdDissolve = Shader.PropertyToID("_Dissolve");
    private static readonly int IdUnlockGlow = Shader.PropertyToID("_UnlockGlow");

    public void ConfigurarYConstruir(
        int faseRequerida,
        int faseDestino,
        string nombreDestino,
        float anchoPortal,
        float altoPortal,
        Color colorBase,
        Color colorSecundario)
    {
        faseRequeridaParaAbrir = faseRequerida;
        faseQueDesbloquea = faseDestino;
        nombreZonaDestino = nombreDestino;
        ancho = Mathf.Max(1.6f, anchoPortal);
        alto = Mathf.Max(2.8f, altoPortal);
        colorPrincipal = colorBase;
        colorAcento = colorSecundario;

        if (!construida)
        {
            ConstruirBarrera();
        }
    }

    private void Start()
    {
        if (!construida)
        {
            ConstruirBarrera();
        }
        BuscarJugador();
    }

    private void OnDestroy()
    {
        if (matBarrera != null) Destroy(matBarrera);
        if (matCristalIzq != null) Destroy(matCristalIzq);
        if (matCristalDer != null) Destroy(matCristalDer);
        if (matEmblema != null) Destroy(matEmblema);
    }

    private void BuscarJugador()
    {
        if (jugador != null) return;
        GameObject obj = GameObject.FindGameObjectWithTag("Player");
        if (obj != null) jugador = obj.transform;
    }

    private void Update()
    {
        if (!construida) return;
        if (jugador == null) BuscarJugador();
        if (jugador == null) return;

        Vector3 posJugadorCentro = jugador.position + Vector3.up * 0.95f;

        // Punto más cercano al jugador sobre el plano real de la barrera (en espacio local)
        Vector3 localJ = transform.InverseTransformPoint(posJugadorCentro);
        float halfW = ancho * 0.5f;
        float clampedX = Mathf.Clamp(localJ.x, -halfW, halfW);
        float clampedY = Mathf.Clamp(localJ.y, 0.25f, alto - 0.25f);
        Vector3 puntoLocalCercano = new Vector3(clampedX, clampedY, 0f);
        Vector3 puntoMundoCercano = transform.TransformPoint(puntoLocalCercano);

        float distReal = Vector3.Distance(posJugadorCentro, puntoMundoCercano);
        float proxObjetivo = desbloqueada
            ? 0f
            : 1f - Mathf.SmoothStep(radioVisibilidadPlena, radioAparicion, distReal);

        proximidadSuavizada = Mathf.MoveTowards(proximidadSuavizada, proxObjetivo, Time.deltaTime * 3.8f);

        // Avanzar onda expansiva de impacto
        if (progresoOnda < 1.5f)
        {
            progresoOnda += Time.deltaTime * 1.45f;
        }

        // Actualizar shader de la superficie holográfica
        if (matBarrera != null && !desbloqueada)
        {
            if (matBarrera.HasProperty(IdPlayerPos))
            {
                matBarrera.SetVector(IdPlayerPos, new Vector4(posJugadorCentro.x, posJugadorCentro.y, posJugadorCentro.z, 1f));
                matBarrera.SetFloat(IdRippleTime, progresoOnda);
            }
            else
            {
                // Fallback para shader estándar/Sprites si el shader custom no estuviera presente
                Color c = colorPrincipal;
                c.a = proximidadSuavizada * 0.55f;
                matBarrera.color = c;
            }
        }

        // Emblema holográfico central: invisible de lejos, emerge al acercarte y sigue suavemente al jugador
        if (emblemaCentral != null && !desbloqueada && !enAnimacionDesbloqueo)
        {
            float margenSello = Mathf.Min(0.85f, halfW * 0.45f);
            float xEmblema = Mathf.Clamp(localJ.x, -(halfW - margenSello), halfW - margenSello);
            float yEmblema = Mathf.Clamp(localJ.y + 0.15f, 1.35f, Mathf.Min(alto - 1.0f, 2.75f));

            Vector3 destinoLocal = new Vector3(xEmblema, yEmblema, 0f);
            emblemaCentral.localPosition = Vector3.Lerp(emblemaCentral.localPosition, destinoLocal, Time.deltaTime * 6.0f);

            float escalaVis = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((proximidadSuavizada - 0.08f) / 0.72f));
            emblemaCentral.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.0f, escalaVis);
            emblemaCentral.gameObject.SetActive(escalaVis > 0.01f);

            if (anilloExterior != null) anilloExterior.Rotate(0f, 0f, 26f * Time.deltaTime, Space.Self);
            if (anilloInterior != null) anilloInterior.Rotate(0f, 0f, -42f * Time.deltaTime, Space.Self);
            if (nucleoRombo != null) nucleoRombo.Rotate(0f, 55f * Time.deltaTime, 0f, Space.Self);

            if (matEmblema != null)
            {
                float pulso = 0.80f + 0.20f * Mathf.Sin(Time.time * 3.4f);
                Color cEmb = Color.Lerp(colorPrincipal, colorAcento, 0.42f);
                cEmb.a = escalaVis * 0.88f * pulso;
                matEmblema.color = cEmb;
            }
        }

        // Luz puntual reactiva en el punto más cercano al jugador
        if (luzPortal != null && !enAnimacionDesbloqueo)
        {
            if (desbloqueada)
            {
                luzPortal.intensity = Mathf.Lerp(luzPortal.intensity, 0.35f, Time.deltaTime * 3f);
            }
            else
            {
                luzPortal.transform.position = Vector3.Lerp(
                    luzPortal.transform.position,
                    puntoMundoCercano + transform.forward * (localJ.z >= 0f ? 0.55f : -0.55f),
                    Time.deltaTime * 8f
                );
                float pulsoLuz = 0.85f + 0.15f * Mathf.Sin(Time.time * 3.1f);
                float extraOnda = progresoOnda < 0.7f ? (1f - progresoOnda / 0.7f) * 3.0f : 0f;
                luzPortal.intensity = Mathf.Lerp(0.15f, 2.4f, proximidadSuavizada) * pulsoLuz + extraOnda;
                luzPortal.color = extraOnda > 0.2f
                    ? Color.Lerp(colorPrincipal, colorRechazo, 0.65f)
                    : colorPrincipal;
            }
        }

        // Emisión suave de motas cuando el jugador está cerca de la barrera sellada
        if (particulasAmbiente != null && !desbloqueada && !enAnimacionDesbloqueo)
        {
            var em = particulasAmbiente.emission;
            em.rateOverTime = Mathf.Lerp(0f, 16f, proximidadSuavizada);
        }

        // Detectar acercamiento/choque frontal contra la barrera sellada -> onda de rechazo + aviso estilo César
        if (!desbloqueada && !enAnimacionDesbloqueo)
        {
            bool dentroAncho = Mathf.Abs(localJ.x) <= halfW + 0.35f;
            bool dentroAlto = localJ.y >= -0.4f && localJ.y <= alto + 0.8f;
            bool muyCercaZ = Mathf.Abs(localJ.z) <= distanciaRechazo;

            if (dentroAncho && dentroAlto && muyCercaZ && Time.time >= proximoRechazoPermitido)
            {
                proximoRechazoPermitido = Time.time + 2.1f;
                DispararOndaRechazo(puntoMundoCercano);
            }
        }
    }

    private void DispararOndaRechazo(Vector3 origenMundo)
    {
        progresoOnda = 0f;
        if (matBarrera != null && matBarrera.HasProperty(IdRippleOrigin))
        {
            matBarrera.SetVector(IdRippleOrigin, new Vector4(origenMundo.x, origenMundo.y, origenMundo.z, 1f));
            matBarrera.SetFloat(IdRippleTime, 0f);
        }

        if (audioFuente != null && clipRechazo != null)
        {
            audioFuente.spatialBlend = 0.65f;
            audioFuente.pitch = Random.Range(0.95f, 1.06f);
            audioFuente.PlayOneShot(clipRechazo, 0.55f);
        }

        GameManager gm = GameManager.Instance;
        string titulo = "BARRERA DE FASE " + faseQueDesbloquea + " SELLADA";
        string subtitulo;
        if (gm != null && gm.FaseActual == faseRequeridaParaAbrir)
        {
            int rec = gm.BasurasRecicladasFase;
            int meta = gm.BasurasMetaFase;
            int faltan = Mathf.Max(0, meta - rec);
            string palabra = faltan == 1 ? "residuo" : "residuos";
            subtitulo = "Recicla " + faltan + " " + palabra + " más en la Fase " + faseRequeridaParaAbrir +
                        " (" + rec + " / " + meta + ") para habilitar " + nombreZonaDestino + ".";
        }
        else
        {
            subtitulo = "Completa primero la Fase " + faseRequeridaParaAbrir + " para desactivar este campo energético.";
        }

        SneakyRecycling.UI.VidasHUDController.MostrarAvisoBarreraSellada(titulo, subtitulo, 2.9f);
    }

    /// <summary>
    /// Inicia la secuencia cinematográfica de desbloqueo y apertura de la barrera.
    /// </summary>
    public void Desbloquear()
    {
        if (desbloqueada || enAnimacionDesbloqueo) return;
        StartCoroutine(SecuenciaDesbloqueo());
    }

    private IEnumerator SecuenciaDesbloqueo()
    {
        enAnimacionDesbloqueo = true;

        // Sonido cristalino de desbloqueo audible desde toda la zona
        if (audioFuente != null && clipDesbloqueo != null)
        {
            audioFuente.spatialBlend = 0f;
            audioFuente.pitch = 1.0f;
            audioFuente.PlayOneShot(clipDesbloqueo, 0.68f);
        }

        // Cambiar color de la barrera y pilares a esmeralda/dorado de apertura
        if (matBarrera != null && matBarrera.HasProperty(IdBaseColor))
        {
            matBarrera.SetColor(IdBaseColor, colorDesbloqueo);
            matBarrera.SetColor(IdAccentColor, new Color(1.0f, 0.90f, 0.55f, 1f));
        }

        ActualizarColorCristalesPilares(colorDesbloqueo, 2.4f);

        if (luzPortal != null)
        {
            luzPortal.color = colorDesbloqueo;
            luzPortal.transform.localPosition = new Vector3(0f, alto * 0.45f, 0f);
        }

        // Fase 1 (0.35s): pico energético luminoso
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.35f);
            if (matBarrera != null && matBarrera.HasProperty(IdUnlockGlow))
            {
                matBarrera.SetFloat(IdUnlockGlow, k * 1.45f);
            }
            if (luzPortal != null)
            {
                luzPortal.intensity = Mathf.Lerp(2.0f, 6.2f, k);
            }
            if (emblemaCentral != null)
            {
                emblemaCentral.gameObject.SetActive(true);
                emblemaCentral.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.45f, k);
                if (anilloExterior != null) anilloExterior.Rotate(0f, 0f, 240f * Time.deltaTime, Space.Self);
                if (anilloInterior != null) anilloInterior.Rotate(0f, 0f, -320f * Time.deltaTime, Space.Self);
            }
            yield return null;
        }

        // Desactivar colisiones y NavMeshObstacle para abrir el paso inmediatamente
        if (colisionSolida != null) colisionSolida.enabled = false;
        if (obstaculoNav != null) obstaculoNav.enabled = false;

        // Explosión de partículas luminosas a lo largo del portal
        if (particulasApertura != null)
        {
            particulasApertura.Emit(85);
        }
        if (particulasAmbiente != null)
        {
            var em = particulasAmbiente.emission;
            em.rateOverTime = 0f;
        }

        // Fase 2 (1.65s): disolución radial hexágono por hexágono
        t = 0f;
        float duracionDisolucion = 1.65f;
        while (t < duracionDisolucion)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duracionDisolucion);
            float ease = 1f - Mathf.Pow(1f - k, 2.2f);

            if (matBarrera != null)
            {
                if (matBarrera.HasProperty(IdDissolve))
                {
                    matBarrera.SetFloat(IdDissolve, ease);
                    matBarrera.SetFloat(IdUnlockGlow, Mathf.Lerp(1.45f, 0f, k));
                }
                else
                {
                    Color c = colorDesbloqueo;
                    c.a = (1f - ease) * 0.65f;
                    matBarrera.color = c;
                }
            }

            if (emblemaCentral != null)
            {
                emblemaCentral.localScale = Vector3.one * Mathf.Lerp(1.45f, 0.01f, ease);
                if (matEmblema != null)
                {
                    Color ce = colorDesbloqueo;
                    ce.a = (1f - ease) * 0.9f;
                    matEmblema.color = ce;
                }
            }

            if (luzPortal != null)
            {
                luzPortal.intensity = Mathf.Lerp(6.2f, 0.35f, ease);
            }

            yield return null;
        }

        if (rendBarrera != null) rendBarrera.enabled = false;
        if (emblemaCentral != null) emblemaCentral.gameObject.SetActive(false);
        ActualizarColorCristalesPilares(colorDesbloqueo, 0.55f);

        desbloqueada = true;
        enAnimacionDesbloqueo = false;
    }

    // ==================== CONSTRUCCIÓN PROCEDURAL DE LA BARRERA ====================

    private void ConstruirBarrera()
    {
        construida = true;

        if (clipRechazo == null) clipRechazo = SintetizarClipRechazo();
        if (clipDesbloqueo == null) clipDesbloqueo = SintetizarClipDesbloqueo();

        // 1. Colisionador físico sólido (altura extendida para impedir saltos por encima)
        colisionSolida = gameObject.AddComponent<BoxCollider>();
        float alturaTotalCol = alto + alturaExtraColision;
        colisionSolida.size = new Vector3(ancho, alturaTotalCol, grosorColision);
        colisionSolida.center = new Vector3(0f, alturaTotalCol * 0.5f, 0f);

        // 2. NavMeshObstacle con carving para que el monstruo y las basuras respeten la barrera
        obstaculoNav = gameObject.AddComponent<NavMeshObstacle>();
        obstaculoNav.shape = NavMeshObstacleShape.Box;
        obstaculoNav.size = new Vector3(ancho + 0.25f, alto, grosorColision + 0.35f);
        obstaculoNav.center = new Vector3(0f, alto * 0.5f, 0f);
        obstaculoNav.carving = true;
        obstaculoNav.carveOnlyStationary = true;

        // 3. Superficie holográfica hexagonal con Shader custom estilo Slime Rancher
        GameObject objMalla = GameObject.CreatePrimitive(PrimitiveType.Quad);
        objMalla.name = "CampoHexagonal";
        objMalla.transform.SetParent(transform, false);
        objMalla.transform.localPosition = new Vector3(0f, alto * 0.5f, 0f);
        objMalla.transform.localScale = new Vector3(ancho, alto, 1f);
        Destroy(objMalla.GetComponent<Collider>());

        rendBarrera = objMalla.GetComponent<MeshRenderer>();
        rendBarrera.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rendBarrera.receiveShadows = false;
        matBarrera = CrearMaterialBarrera();
        rendBarrera.sharedMaterial = matBarrera;

        // 4. Pilares emisores laterales estilo museo obsidiana + bronce antiguo
        ConstruirPilarEmisor("PilarEmisor_Izq", -ancho * 0.5f, out matCristalIzq);
        ConstruirPilarEmisor("PilarEmisor_Der", ancho * 0.5f, out matCristalDer);

        // 5. Emblema holográfico central contrarrotante (aparece con proximidad)
        ConstruirEmblemaHolografico();

        // 6. Luz puntual reactiva
        GameObject objLuz = new GameObject("LuzCampoBarrera");
        objLuz.transform.SetParent(transform, false);
        objLuz.transform.localPosition = new Vector3(0f, alto * 0.4f, 0f);
        luzPortal = objLuz.AddComponent<Light>();
        luzPortal.type = LightType.Point;
        luzPortal.color = colorPrincipal;
        luzPortal.range = Mathf.Max(7.5f, ancho * 1.4f);
        luzPortal.intensity = 0.15f;
        luzPortal.shadows = LightShadows.None;

        // 7. Sistemas de partículas (motas por proximidad + explosión de apertura)
        CrearSistemasParticulas();

        // 8. Fuente de audio
        audioFuente = gameObject.AddComponent<AudioSource>();
        audioFuente.playOnAwake = false;
        audioFuente.minDistance = 2.0f;
        audioFuente.maxDistance = 22.0f;
    }

    private Material CrearMaterialBarrera()
    {
        Shader shader = Resources.Load<Shader>("Shaders/BarreraFaseHolografica");
        if (shader == null) shader = Shader.Find("SneakyRecycling/BarreraFaseHolografica");

        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.SetColor(IdBaseColor, colorPrincipal);
            mat.SetColor(IdAccentColor, colorAcento);
            mat.SetColor(IdLockedFlashColor, colorRechazo);
            mat.SetVector(IdWallSize, new Vector4(ancho, alto, 0f, 0f));
            mat.SetFloat(IdHexScale, densidadHexagonos);
            mat.SetFloat(IdRevealRadius, radioAparicion);
            mat.SetFloat(IdFullRevealRadius, radioVisibilidadPlena);
            mat.SetFloat(IdRippleTime, 1.5f);
            mat.SetFloat(IdDissolve, 0f);
            mat.SetFloat(IdUnlockGlow, 0f);
            return mat;
        }

        // Fallback seguro si el shader no estuviera compilado todavía
        Shader fb = Shader.Find("Sprites/Default");
        if (fb == null) fb = Shader.Find("Universal Render Pipeline/Unlit");
        Material mFb = new Material(fb);
        if (texHexFallback == null) texHexFallback = CrearTexturaHexFallback();
        mFb.mainTexture = texHexFallback;
        mFb.color = new Color(colorPrincipal.r, colorPrincipal.g, colorPrincipal.b, 0f);
        return mFb;
    }

    private void ConstruirPilarEmisor(string nombre, float posX, out Material matCristal)
    {
        Shader shaderLit = Shader.Find("Universal Render Pipeline/Lit");
        if (shaderLit == null) shaderLit = Shader.Find("Standard");

        Material matObsidiana = new Material(shaderLit);
        Color colObs = new Color(0.10f, 0.09f, 0.08f, 1f);
        if (matObsidiana.HasProperty("_BaseColor")) matObsidiana.SetColor("_BaseColor", colObs);
        else matObsidiana.color = colObs;
        if (matObsidiana.HasProperty("_Metallic")) matObsidiana.SetFloat("_Metallic", 0.65f);
        if (matObsidiana.HasProperty("_Smoothness")) matObsidiana.SetFloat("_Smoothness", 0.45f);

        Material matBronce = new Material(shaderLit);
        Color colBro = new Color(0.56f, 0.43f, 0.26f, 1f);
        if (matBronce.HasProperty("_BaseColor")) matBronce.SetColor("_BaseColor", colBro);
        else matBronce.color = colBro;
        if (matBronce.HasProperty("_Metallic")) matBronce.SetFloat("_Metallic", 0.82f);
        if (matBronce.HasProperty("_Smoothness")) matBronce.SetFloat("_Smoothness", 0.62f);

        matCristal = new Material(shaderLit);
        matCristal.EnableKeyword("_EMISSION");
        if (matCristal.HasProperty("_BaseColor")) matCristal.SetColor("_BaseColor", colorPrincipal);
        else matCristal.color = colorPrincipal;
        if (matCristal.HasProperty("_EmissionColor")) matCristal.SetColor("_EmissionColor", colorPrincipal * 1.25f);

        GameObject pilar = new GameObject(nombre);
        pilar.transform.SetParent(transform, false);
        pilar.transform.localPosition = new Vector3(posX, 0f, 0f);

        float altoPilar = Mathf.Min(alto, 4.4f);

        // Pedestal base
        CrearPiezaPilar(pilar.transform, "Base", PrimitiveType.Cube,
            new Vector3(0f, 0.16f, 0f), new Vector3(0.42f, 0.32f, 0.42f), matObsidiana);

        // Cuerpo principal octogonal/cilíndrico
        CrearPiezaPilar(pilar.transform, "Columna", PrimitiveType.Cube,
            new Vector3(0f, altoPilar * 0.5f, 0f), new Vector3(0.26f, altoPilar, 0.28f), matObsidiana);

        // Anillos metálicos bronce antiguo
        CrearPiezaPilar(pilar.transform, "AnilloInf", PrimitiveType.Cube,
            new Vector3(0f, 0.48f, 0f), new Vector3(0.34f, 0.10f, 0.34f), matBronce);
        CrearPiezaPilar(pilar.transform, "AnilloMed", PrimitiveType.Cube,
            new Vector3(0f, altoPilar * 0.52f, 0f), new Vector3(0.32f, 0.08f, 0.32f), matBronce);
        CrearPiezaPilar(pilar.transform, "Capitel", PrimitiveType.Cube,
            new Vector3(0f, altoPilar + 0.08f, 0f), new Vector3(0.38f, 0.18f, 0.38f), matBronce);

        // Ranura emisora vertical mirando hacia el centro del portal
        float haciaCentro = posX < 0f ? 0.135f : -0.135f;
        CrearPiezaPilar(pilar.transform, "CristalEmisor", PrimitiveType.Cube,
            new Vector3(haciaCentro, altoPilar * 0.52f, 0f), new Vector3(0.055f, altoPilar * 0.78f, 0.11f), matCristal);
    }

    private static void CrearPiezaPilar(Transform padre, string nombre, PrimitiveType tipo, Vector3 pos, Vector3 escala, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        g.name = nombre;
        g.transform.SetParent(padre, false);
        g.transform.localPosition = pos;
        g.transform.localScale = escala;
        Destroy(g.GetComponent<Collider>());
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void ActualizarColorCristalesPilares(Color color, float intensidad)
    {
        AplicarColorCristal(matCristalIzq, color, intensidad);
        AplicarColorCristal(matCristalDer, color, intensidad);
    }

    private static void AplicarColorCristal(Material mat, Color color, float intensidad)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        else mat.color = color;
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensidad);
    }

    private void ConstruirEmblemaHolografico()
    {
        Shader shaderSprite = Shader.Find("Sprites/Default");
        if (shaderSprite == null) shaderSprite = Shader.Find("Universal Render Pipeline/Unlit");

        matEmblema = new Material(shaderSprite);
        matEmblema.color = new Color(colorPrincipal.r, colorPrincipal.g, colorPrincipal.b, 0f);

        GameObject rootEmb = new GameObject("EmblemaHolografico");
        rootEmb.transform.SetParent(transform, false);
        rootEmb.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        emblemaCentral = rootEmb.transform;

        // Anillo exterior hexagonal (6 lados)
        anilloExterior = CrearAnilloProcedural("AnilloHexExterior", emblemaCentral, 0.72f, 0.63f, 6, matEmblema);
        // Anillo interior circular-octogonal contrarrotante
        anilloInterior = CrearAnilloProcedural("AnilloInterior", emblemaCentral, 0.46f, 0.39f, 12, matEmblema);

        // Núcleo diamante giratorio (símbolo de sello energético)
        GameObject rombo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rombo.name = "NucleoSello";
        rombo.transform.SetParent(emblemaCentral, false);
        rombo.transform.localPosition = Vector3.zero;
        rombo.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        rombo.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
        Destroy(rombo.GetComponent<Collider>());
        MeshRenderer mrRombo = rombo.GetComponent<MeshRenderer>();
        mrRombo.sharedMaterial = matEmblema;
        mrRombo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        nucleoRombo = rombo.transform;

        emblemaCentral.gameObject.SetActive(false);
    }

    private static Transform CrearAnilloProcedural(string nombre, Transform padre, float radioExt, float radioInt, int segmentos, Material mat)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);

        MeshFilter mf = obj.AddComponent<MeshFilter>();
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Mesh mesh = new Mesh();
        mesh.name = nombre + "_Mesh";

        int vertCount = segmentos * 2;
        Vector3[] verts = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] tris = new int[segmentos * 12]; // doble cara para verse desde ambos lados

        for (int i = 0; i < segmentos; i++)
        {
            float ang = (i / (float)segmentos) * Mathf.PI * 2f;
            float cos = Mathf.Cos(ang);
            float sin = Mathf.Sin(ang);
            verts[i * 2] = new Vector3(cos * radioExt, sin * radioExt, 0f);
            verts[i * 2 + 1] = new Vector3(cos * radioInt, sin * radioInt, 0f);
            uvs[i * 2] = new Vector2(i / (float)segmentos, 1f);
            uvs[i * 2 + 1] = new Vector2(i / (float)segmentos, 0f);

            int next = (i + 1) % segmentos;
            int a = i * 2;
            int b = i * 2 + 1;
            int c = next * 2;
            int d = next * 2 + 1;

            int ti = i * 12;
            // Cara frontal
            tris[ti + 0] = a; tris[ti + 1] = c; tris[ti + 2] = b;
            tris[ti + 3] = b; tris[ti + 4] = c; tris[ti + 5] = d;
            // Cara trasera
            tris[ti + 6] = a; tris[ti + 7] = b; tris[ti + 8] = c;
            tris[ti + 9] = b; tris[ti + 10] = d; tris[ti + 11] = c;
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;

        return obj.transform;
    }

    private void CrearSistemasParticulas()
    {
        Shader shaderPart = Shader.Find("Sprites/Default");
        if (shaderPart == null) shaderPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        Material matChispa = new Material(shaderPart);
        matChispa.mainTexture = TrashItem.CrearTexturaChispa();

        // 1. Motas energéticas sutiles cuando el jugador está cerca
        GameObject objAmb = new GameObject("ParticulasProximidad");
        objAmb.transform.SetParent(transform, false);
        objAmb.transform.localPosition = new Vector3(0f, alto * 0.45f, 0f);
        particulasAmbiente = objAmb.AddComponent<ParticleSystem>();
        particulasAmbiente.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mAmb = particulasAmbiente.main;
        mAmb.playOnAwake = false;
        mAmb.loop = true;
        mAmb.simulationSpace = ParticleSystemSimulationSpace.World;
        mAmb.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        mAmb.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
        mAmb.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        mAmb.gravityModifier = -0.18f;
        mAmb.startColor = new ParticleSystem.MinMaxGradient(colorPrincipal, colorAcento);
        mAmb.maxParticles = 80;

        var eAmb = particulasAmbiente.emission;
        eAmb.enabled = true;
        eAmb.rateOverTime = 0f;

        var sAmb = particulasAmbiente.shape;
        sAmb.enabled = true;
        sAmb.shapeType = ParticleSystemShapeType.Box;
        sAmb.scale = new Vector3(ancho * 0.92f, alto * 0.75f, 0.25f);

        var rAmb = objAmb.GetComponent<ParticleSystemRenderer>();
        rAmb.renderMode = ParticleSystemRenderMode.Billboard;
        rAmb.material = matChispa;
        particulasAmbiente.Play();

        // 2. Explosión luminosa al desbloquearse la barrera
        GameObject objAp = new GameObject("ParticulasDesbloqueo");
        objAp.transform.SetParent(transform, false);
        objAp.transform.localPosition = new Vector3(0f, alto * 0.48f, 0f);
        particulasApertura = objAp.AddComponent<ParticleSystem>();
        particulasApertura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mAp = particulasApertura.main;
        mAp.playOnAwake = false;
        mAp.loop = false;
        mAp.simulationSpace = ParticleSystemSimulationSpace.World;
        mAp.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
        mAp.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
        mAp.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
        mAp.gravityModifier = -0.25f;
        mAp.startColor = new ParticleSystem.MinMaxGradient(colorDesbloqueo, new Color(1.0f, 0.90f, 0.50f, 1f));
        mAp.maxParticles = 140;

        var eAp = particulasApertura.emission;
        eAp.enabled = false;

        var sAp = particulasApertura.shape;
        sAp.enabled = true;
        sAp.shapeType = ParticleSystemShapeType.Box;
        sAp.scale = new Vector3(ancho * 0.96f, alto * 0.85f, 0.35f);

        var szAp = particulasApertura.sizeOverLifetime;
        szAp.enabled = true;
        AnimationCurve cSz = new AnimationCurve();
        cSz.AddKey(0f, 1f);
        cSz.AddKey(0.65f, 0.75f);
        cSz.AddKey(1f, 0f);
        szAp.size = new ParticleSystem.MinMaxCurve(1f, cSz);

        var rAp = objAp.GetComponent<ParticleSystemRenderer>();
        rAp.renderMode = ParticleSystemRenderMode.Billboard;
        rAp.material = matChispa;
    }

    // ==================== AUDIO SINTETIZADO ====================

    private static AudioClip SintetizarClipRechazo()
    {
        int frec = 22050;
        float dur = 0.42f;
        int n = Mathf.FloorToInt(frec * dur);
        float[] data = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / frec;
            float env = Mathf.Exp(-t * 7.5f) * Mathf.Clamp01(t * 90f);
            float f1 = Mathf.Lerp(260f, 135f, t / dur);
            float f2 = Mathf.Lerp(520f, 290f, t / dur);
            float wave = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f
                       + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.30f
                       + Mathf.Sin(2f * Mathf.PI * 820f * t) * 0.15f * Mathf.Exp(-t * 16f);
            data[i] = Mathf.Clamp(wave * env * 0.85f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("BarreraRechazoSFX", n, 1, frec, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip SintetizarClipDesbloqueo()
    {
        int frec = 22050;
        float dur = 1.85f;
        int n = Mathf.FloorToInt(frec * dur);
        float[] data = new float[n];

        // Acorde cristalino ascendente (C5, E5, G5, B5, C6) con brillo etéreo
        float[] notas = new float[] { 523.25f, 659.25f, 783.99f, 987.77f, 1046.50f };
        float[] inicios = new float[] { 0.00f, 0.11f, 0.22f, 0.34f, 0.48f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / frec;
            float muestra = 0f;

            // Pulso grave inicial de desactivación del campo
            float envSub = Mathf.Exp(-t * 3.8f) * Mathf.Clamp01(t * 40f);
            muestra += Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 90f, Mathf.Clamp01(t * 1.4f)) * t) * 0.26f * envSub;

            for (int k = 0; k < notas.Length; k++)
            {
                float dt = t - inicios[k];
                if (dt < 0f) continue;
                float env = Mathf.Clamp01(dt * 45f) * Mathf.Exp(-dt * 2.15f);
                float tono = Mathf.Sin(2f * Mathf.PI * notas[k] * dt) * 0.65f
                           + Mathf.Sin(2f * Mathf.PI * (notas[k] * 2f) * dt) * 0.22f * Mathf.Exp(-dt * 3.5f);
                muestra += tono * env * 0.22f;
            }

            data[i] = Mathf.Clamp(muestra * 0.9f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("BarreraDesbloqueoSFX", n, 1, frec, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static Texture2D CrearTexturaHexFallback()
    {
        int res = 128;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float u = (x / (float)res) * 4f;
                float v = (y / (float)res) * 4f;
                float grid = Mathf.Abs(Mathf.Sin(u * Mathf.PI)) * Mathf.Abs(Mathf.Sin(v * Mathf.PI));
                float borde = grid < 0.12f ? 0.9f : 0.22f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, borde));
            }
        }
        tex.Apply();
        return tex;
    }
}
