using UnityEngine;
using TMPro;

public class BinController : MonoBehaviour
{
    public enum TipoTacho { Papel, Plastico, Organico }
    public TipoTacho tipoAceptado;

    [Header("Progresión por Fases")]
    public int faseTacho = 1;

    [Header("Sonidos")]
    public AudioClip sonidoDepositar;

    [Header("Faro Luminoso y Efectos del Tacho")]
    public float intensidadLuzTacho = 2.0f;
    public float rangoLuzTacho = 5.2f;

    private Light luzTacho;
    private ParticleSystem sistemaExplosion;
    private ParticleSystem sistemaOndasTacho;
    private Color colorTacho;
    private float destelloExtraLuz = 0f;
    private float tiempoSiguienteOnda = 0f;
    private bool baseAjustadaEnFixed = false;
    private float alturaBaseLocalCompensada = 0f;

    // Texturas vectoriales compartidas 256x256 por tipo de residuo (una sola generación en memoria)
    private static Texture2D texIconoPapel;
    private static Texture2D texIconoPlastico;
    private static Texture2D texIconoOrganico;
    private static TMP_FontAsset fuenteCompartida;

    void Start()
    {
        GameManager.AsegurarInstancia();
        colorTacho = ObtenerColorTacho(tipoAceptado);

        ConstruirModelo3DTachoElaborado();
        AjustarBaseSobrePlataforma();
        CrearEfectosVisualesTacho();
    }

    void FixedUpdate()
    {
        // Revalidación única tras el primer frame para garantizar apoyo 100% firme sobre cualquier plataforma
        if (!baseAjustadaEnFixed)
        {
            baseAjustadaEnFixed = true;
            AjustarBaseSobrePlataforma();
        }
    }

    void Update()
    {
        if (destelloExtraLuz > 0f)
        {
            destelloExtraLuz = Mathf.MoveTowards(destelloExtraLuz, 0f, Time.deltaTime * 8f);
        }

        if (luzTacho != null)
        {
            float pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.8f + GetInstanceID());
            luzTacho.intensity = intensidadLuzTacho + pulso * 0.45f + destelloExtraLuz;
        }

        // Emitir halo constante alrededor de la base del tacho como faro guía en la tormenta
        if (sistemaOndasTacho != null && Time.time >= tiempoSiguienteOnda)
        {
            tiempoSiguienteOnda = Time.time + 1.35f;
            Vector3 posBase = transform.position - Vector3.up * alturaBaseLocalCompensada;
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                position = posBase + Vector3.up * 0.06f,
                startSize = 1.65f,
                startLifetime = 1.15f,
                startColor = new Color(colorTacho.r, colorTacho.g, colorTacho.b, 0.58f)
            };
            sistemaOndasTacho.Emit(ep, 1);
        }
    }

    /// <summary>
    /// Apoya la base real del modelo 3D del tacho exactamente encima de la superficie de su plataforma
    /// (jamás flotando ni hundido).
    /// </summary>
    private void AjustarBaseSobrePlataforma()
    {
        Physics.SyncTransforms();

        // Buscar solo la superficie firme inmediatamente por debajo del rango razonable del tacho
        float yInicio = transform.position.y + 1.15f;
        Vector3 origen = new Vector3(transform.position.x, yInicio, transform.position.z);
        RaycastHit[] hits = Physics.RaycastAll(origen, Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);

        float mejorY = float.MinValue;
        float techoMaxAceptado = transform.position.y + 0.45f;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || !c.enabled || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.CompareTag("Player") || c.CompareTag("Basura")) continue;
            if (c.GetComponentInParent<BinController>() != null) continue;
            if (c.GetComponentInParent<BarreraFaseSlime>() != null) continue;
            if (hits[i].normal.y < 0.7f) continue;
            if (hits[i].point.y > techoMaxAceptado) continue;

            if (hits[i].point.y > mejorY)
            {
                mejorY = hits[i].point.y;
            }
        }

        if (mejorY > float.MinValue)
        {
            transform.position = new Vector3(transform.position.x, mejorY + alturaBaseLocalCompensada + 0.005f, transform.position.z);
            Physics.SyncTransforms();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            PlayerPickup pickup = other.GetComponent<PlayerPickup>();

            if (pickup != null && pickup.basuraEnMano != null)
            {
                TrashItem itemBasura = pickup.basuraEnMano.GetComponent<TrashItem>();

                if (itemBasura != null)
                {
                    if (itemBasura.tipoResiduo.ToString() == tipoAceptado.ToString())
                    {
                        Debug.Log("¡Correcto! Entregaste " + itemBasura.tipoResiduo + " en el tacho " + tipoAceptado);

                        if (sonidoDepositar != null)
                        {
                            AudioSource.PlayClipAtPoint(sonidoDepositar, transform.position);
                        }

                        GameManager gm = GameManager.AsegurarInstancia();
                        int faseAntes = gm.FaseActual;
                        bool desbloqueoNuevaFase = gm.RegistrarBasuraReciclada(itemBasura, 10);

                        DispararEfectoDeposito(true);
                        if (!desbloqueoNuevaFase)
                        {
                            string progresoTexto;
                            if (gm.UsarProgresionFases)
                            {
                                progresoTexto = "Depositaste " + NombreTipoAmigable(itemBasura.tipoResiduo.ToString())
                                    + "  ·  Fase " + faseAntes + ": " + gm.BasurasRecicladasFase + " / " + gm.BasurasMetaFase + ".";
                            }
                            else
                            {
                                progresoTexto = gm.BasurasRecicladas >= gm.BasurasMetaNivel
                                    ? "¡Meta alcanzada (" + gm.BasurasRecicladas + " / " + gm.BasurasMetaNivel + ")! Completando Nivel..."
                                    : "Depositaste " + NombreTipoAmigable(itemBasura.tipoResiduo.ToString()) + "  ·  Progreso: " + gm.BasurasRecicladas + " / " + gm.BasurasMetaNivel + ".";
                            }

                            SneakyRecycling.UI.VidasHUDController.MostrarAvisoReciclaje(
                                "¡RECICLAJE CORRECTO!  +10 PTS",
                                progresoTexto,
                                true
                            );
                        }
                        else
                        {
                            SneakyRecycling.UI.VidasHUDController.MostrarAvisoReciclaje(
                                "¡FASE " + faseAntes + " COMPLETADA!  +35 PTS",
                                "Depositaste " + NombreTipoAmigable(itemBasura.tipoResiduo.ToString()) + "  ·  Nueva zona desbloqueada.",
                                true,
                                2.4f
                            );
                        }

                        Destroy(pickup.basuraEnMano);
                        pickup.basuraEnMano = null;
                    }
                    else
                    {
                        Debug.Log("¡Error! Este tacho es para " + tipoAceptado + ", no para " + itemBasura.tipoResiduo);
                        DispararEfectoDeposito(false);
                        SneakyRecycling.UI.VidasHUDController.MostrarAvisoReciclaje(
                            "TACHO INCORRECTO",
                            "Este tacho es para " + NombreTipoAmigable(tipoAceptado.ToString()) + "  ·  Llevas " + NombreTipoAmigable(itemBasura.tipoResiduo.ToString()) + ".",
                            false
                        );
                    }
                }
            }
        }
    }

    // ==================== CONSTRUCCIÓN 3D ELABORADA DE CADA TACHO ====================

    /// <summary>
    /// Reemplaza visualmente la cápsula/cilindro genérico por una estación de reciclaje 3D detallada:
    /// pedestal obsidiana-bronce, cuerpo reforzado con nervaduras y asas, tapa especializada por tipo
    /// de residuo y 4 placas de señalética con icono vectorial HD (256x256) + etiqueta 3D TMP.
    /// </summary>
    private void ConstruirModelo3DTachoElaborado()
    {
        if (transform.Find("Modelo3D_Tacho") != null) return;

        // Ocultar la malla primitiva (cápsula/cilindro) conservando intacto el Trigger Collider y NavMeshObstacle
        MeshRenderer mrOrig = GetComponent<MeshRenderer>();
        if (mrOrig != null) mrOrig.enabled = false;

        // Ajustar el trigger para que sea amplio y cómodo alrededor del nuevo tacho
        CapsuleCollider colTrigger = GetComponent<CapsuleCollider>();
        if (colTrigger != null && colTrigger.isTrigger)
        {
            colTrigger.radius = 1.15f;
            colTrigger.height = 2.6f;
            colTrigger.center = new Vector3(0f, 0.9f, 0f);
        }

        UnityEngine.AI.NavMeshObstacle navObs = GetComponent<UnityEngine.AI.NavMeshObstacle>();
        if (navObs != null)
        {
            navObs.center = new Vector3(0f, 0.9f, 0f);
        }

        // La base del tacho queda exactamente en localY = 0 del pivote del GameObject
        alturaBaseLocalCompensada = 0f;

        GameObject rootModelo = new GameObject("Modelo3D_Tacho");
        rootModelo.transform.SetParent(transform, false);
        rootModelo.transform.localPosition = Vector3.zero;

        // Compensar la escala del objeto padre (0.6766) para construir el modelo en metros reales 1:1
        Vector3 s = transform.lossyScale;
        rootModelo.transform.localScale = new Vector3(
            Mathf.Abs(s.x) > 0.0001f ? 1f / s.x : 1f,
            Mathf.Abs(s.y) > 0.0001f ? 1f / s.y : 1f,
            Mathf.Abs(s.z) > 0.0001f ? 1f / s.z : 1f
        );

        Shader shaderLit = Shader.Find("Universal Render Pipeline/Lit");
        if (shaderLit == null) shaderLit = Shader.Find("Standard");
        Shader shaderUnlit = Shader.Find("Sprites/Default");
        if (shaderUnlit == null) shaderUnlit = Shader.Find("Universal Render Pipeline/Unlit");

        // Paleta PBR personalizada por tipo de residuo
        Color colCuerpo, colTapa, colAcento;
        string etiquetaTipo;
        ObtenerPaletaTacho(tipoAceptado, out colCuerpo, out colTapa, out colAcento, out etiquetaTipo);

        Material matObsidiana = CrearMatLit(shaderLit, new Color(0.11f, 0.11f, 0.12f, 1f), 0.55f, 0.42f, Color.black);
        Material matBronce = CrearMatLit(shaderLit, new Color(0.56f, 0.44f, 0.27f, 1f), 0.80f, 0.58f, Color.black);
        Material matInteriorOscuro = CrearMatLit(shaderLit, new Color(0.03f, 0.03f, 0.04f, 1f), 0.10f, 0.15f, Color.black);
        Material matCuerpo = CrearMatLit(shaderLit, colCuerpo, 0.22f, 0.56f, colAcento * 0.05f);
        Material matTapa = CrearMatLit(shaderLit, colTapa, 0.28f, 0.62f, colAcento * 0.10f);
        Material matEmisivo = CrearMatLit(shaderLit, colAcento, 0.2f, 0.7f, colAcento * 1.45f);

        // 1. PEDESTAL BASE REFORZADO (Y: 0.00 -> 0.12m)
        CrearPieza(rootModelo.transform, "BasePedestal", PrimitiveType.Cube,
            new Vector3(0f, 0.045f, 0f), new Vector3(0.76f, 0.09f, 0.76f), Vector3.zero, matObsidiana);
        CrearPieza(rootModelo.transform, "RibeteBaseBronce", PrimitiveType.Cube,
            new Vector3(0f, 0.10f, 0f), new Vector3(0.71f, 0.03f, 0.71f), Vector3.zero, matBronce);

        // 2. CUERPO PRINCIPAL DEL CONTENEDOR (Y: 0.11 -> 0.96m)
        CrearPieza(rootModelo.transform, "CuerpoContenedor", PrimitiveType.Cube,
            new Vector3(0f, 0.535f, 0f), new Vector3(0.64f, 0.85f, 0.64f), Vector3.zero, matCuerpo);

        // 4 esquineros / pilares verticales metálicos de refuerzo
        float esq = 0.315f;
        Vector3[] esquinas = new Vector3[]
        {
            new Vector3(-esq, 0.535f, -esq),
            new Vector3( esq, 0.535f, -esq),
            new Vector3(-esq, 0.535f,  esq),
            new Vector3( esq, 0.535f,  esq)
        };
        for (int i = 0; i < esquinas.Length; i++)
        {
            CrearPieza(rootModelo.transform, "Esquinero_" + i, PrimitiveType.Cube,
                esquinas[i], new Vector3(0.065f, 0.87f, 0.065f), Vector3.zero, matObsidiana);
        }

        // Franja luminosa identificadora horizontal cerca de la parte superior
        CrearPieza(rootModelo.transform, "BandaLuminosa", PrimitiveType.Cube,
            new Vector3(0f, 0.92f, 0f), new Vector3(0.675f, 0.042f, 0.675f), Vector3.zero, matEmisivo);

        // Cuello / collar superior de ajuste entre cuerpo y tapa
        CrearPieza(rootModelo.transform, "CollarSuperior", PrimitiveType.Cube,
            new Vector3(0f, 0.985f, 0f), new Vector3(0.70f, 0.075f, 0.70f), Vector3.zero, matObsidiana);

        // Asas laterales metálicas (izquierda y derecha)
        for (int lado = -1; lado <= 1; lado += 2)
        {
            float xAsa = lado * 0.365f;
            CrearPieza(rootModelo.transform, "AsaBarra_" + lado, PrimitiveType.Cube,
                new Vector3(xAsa, 0.72f, 0f), new Vector3(0.032f, 0.032f, 0.22f), Vector3.zero, matBronce);
            CrearPieza(rootModelo.transform, "AsaSoporteA_" + lado, PrimitiveType.Cube,
                new Vector3(lado * 0.34f, 0.72f, 0.095f), new Vector3(0.055f, 0.032f, 0.032f), Vector3.zero, matBronce);
            CrearPieza(rootModelo.transform, "AsaSoporteB_" + lado, PrimitiveType.Cube,
                new Vector3(lado * 0.34f, 0.72f, -0.095f), new Vector3(0.055f, 0.032f, 0.032f), Vector3.zero, matBronce);
        }

        // 3. TAPA ESPECIALIZADA POR TIPO DE RESIDUO (Y: 1.02 -> 1.28m)
        ConstruirTapaEspecializada(rootModelo.transform, matTapa, matObsidiana, matBronce, matInteriorOscuro, matEmisivo);

        // 4. SEÑALÉTICA EN LAS 4 CARAS: PLACA CON SÍMBOLO VECTORIAL 256x256 + ETIQUETA 3D TMP
        Texture2D texSimbolo = ObtenerTexturaSimbolo(tipoAceptado);
        Material matPlacaIcono = new Material(shaderUnlit);
        matPlacaIcono.mainTexture = texSimbolo;
        matPlacaIcono.color = Color.white;

        TMP_FontAsset fuente = ObtenerFuenteTMP();

        // Frente (+Z), Atrás (-Z), Derecha (+X), Izquierda (-X)
        float[] angulosY = new float[] { 0f, 180f, 90f, -90f };
        for (int i = 0; i < angulosY.Length; i++)
        {
            GameObject cara = new GameObject("PanelSimbolo_" + i);
            cara.transform.SetParent(rootModelo.transform, false);
            cara.transform.localPosition = new Vector3(0f, 0.54f, 0f);
            cara.transform.localRotation = Quaternion.Euler(0f, angulosY[i], 0f);

            // Marco metálico oscuro sobresaliente
            CrearPieza(cara.transform, "MarcoPlaca", PrimitiveType.Cube,
                new Vector3(0f, 0f, 0.326f), new Vector3(0.47f, 0.54f, 0.018f), Vector3.zero, matObsidiana);

            // Filete bronce alrededor del panel
            CrearPieza(cara.transform, "BordeBronce", PrimitiveType.Cube,
                new Vector3(0f, 0f, 0.322f), new Vector3(0.495f, 0.565f, 0.012f), Vector3.zero, matBronce);

            // Quad con el símbolo vectorial de alta definición (Hoja / Botella / Manzana + flechas)
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "IconoSimbolo";
            quad.transform.SetParent(cara.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.055f, 0.338f);
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Quad mira hacia -Z; rotado 180° mira hacia afuera (+Z)
            quad.transform.localScale = new Vector3(0.36f, 0.36f, 1f);
            Destroy(quad.GetComponent<Collider>());
            MeshRenderer mrQuad = quad.GetComponent<MeshRenderer>();
            mrQuad.sharedMaterial = matPlacaIcono;
            mrQuad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Etiqueta 3D nítida debajo del símbolo (PAPEL / PLÁSTICO / ORGÁNICO)
            GameObject lblObj = new GameObject("EtiquetaTipo");
            lblObj.transform.SetParent(cara.transform, false);
            lblObj.transform.localPosition = new Vector3(0f, -0.185f, 0.339f);
            lblObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            TextMeshPro tmp = lblObj.AddComponent<TextMeshPro>();
            if (fuente != null) tmp.font = fuente;
            tmp.text = etiquetaTipo;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.35f;
            tmp.fontSizeMax = 0.72f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.Lerp(colAcento, Color.white, 0.45f);
            tmp.characterSpacing = 3.5f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform rt = tmp.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0.43f, 0.13f);
        }
    }

    private void ConstruirTapaEspecializada(
        Transform padre,
        Material matTapa,
        Material matObsidiana,
        Material matBronce,
        Material matInterior,
        Material matEmisivo)
    {
        if (tipoAceptado == TipoTacho.Papel)
        {
            // Tapa estilo buzón con techo inclinado y ranura horizontal de papel
            CrearPieza(padre, "TapaBasePapel", PrimitiveType.Cube,
                new Vector3(0f, 1.07f, 0f), new Vector3(0.68f, 0.11f, 0.68f), Vector3.zero, matTapa);
            CrearPieza(padre, "CapuchaPapel", PrimitiveType.Cube,
                new Vector3(0f, 1.16f, 0f), new Vector3(0.62f, 0.12f, 0.62f), Vector3.zero, matTapa);
            // Ranura horizontal en frente y atrás
            CrearPieza(padre, "RanuraFrente", PrimitiveType.Cube,
                new Vector3(0f, 1.16f, 0.312f), new Vector3(0.44f, 0.048f, 0.02f), Vector3.zero, matInterior);
            CrearPieza(padre, "RanuraAtras", PrimitiveType.Cube,
                new Vector3(0f, 1.16f, -0.312f), new Vector3(0.44f, 0.048f, 0.02f), Vector3.zero, matInterior);
            CrearPieza(padre, "AroSuperiorPapel", PrimitiveType.Cube,
                new Vector3(0f, 1.23f, 0f), new Vector3(0.50f, 0.024f, 0.50f), Vector3.zero, matEmisivo);
        }
        else if (tipoAceptado == TipoTacho.Plastico)
        {
            // Tapa abovedada con boca circular para botellas plásticas
            CrearPieza(padre, "TapaBasePlastico", PrimitiveType.Cube,
                new Vector3(0f, 1.06f, 0f), new Vector3(0.68f, 0.09f, 0.68f), Vector3.zero, matTapa);
            CrearPieza(padre, "CupulaPlastico", PrimitiveType.Cylinder,
                new Vector3(0f, 1.15f, 0f), new Vector3(0.56f, 0.08f, 0.56f), Vector3.zero, matTapa);
            // Aro luminoso amarillo + boca circular oscura superior
            CrearPieza(padre, "AroBocaBotella", PrimitiveType.Cylinder,
                new Vector3(0f, 1.23f, 0f), new Vector3(0.32f, 0.025f, 0.32f), Vector3.zero, matEmisivo);
            CrearPieza(padre, "BocaOscuraBotella", PrimitiveType.Cylinder,
                new Vector3(0f, 1.242f, 0f), new Vector3(0.24f, 0.020f, 0.24f), Vector3.zero, matInterior);
        }
        else
        {
            // Orgánico: tapa abatible inclinada con visera verde y manija metálica superior
            CrearPieza(padre, "TapaBaseOrganico", PrimitiveType.Cube,
                new Vector3(0f, 1.06f, 0f), new Vector3(0.68f, 0.09f, 0.68f), Vector3.zero, matTapa);
            CrearPieza(padre, "TapaInclinadaOrg", PrimitiveType.Cube,
                new Vector3(0f, 1.15f, -0.02f), new Vector3(0.60f, 0.07f, 0.60f), new Vector3(-12f, 0f, 0f), matTapa);
            // Cavidad frontal de depósito
            CrearPieza(padre, "BocaOrganico", PrimitiveType.Cube,
                new Vector3(0f, 1.11f, 0.28f), new Vector3(0.46f, 0.08f, 0.08f), Vector3.zero, matInterior);
            // Manija metálica bronce superior
            CrearPieza(padre, "ManijaOrg", PrimitiveType.Cube,
                new Vector3(0f, 1.23f, -0.04f), new Vector3(0.24f, 0.03f, 0.04f), Vector3.zero, matBronce);
            CrearPieza(padre, "ManijaSopL", PrimitiveType.Cube,
                new Vector3(-0.10f, 1.19f, -0.04f), new Vector3(0.03f, 0.07f, 0.035f), Vector3.zero, matObsidiana);
            CrearPieza(padre, "ManijaSopR", PrimitiveType.Cube,
                new Vector3(0.10f, 1.19f, -0.04f), new Vector3(0.03f, 0.07f, 0.035f), Vector3.zero, matObsidiana);
        }
    }

    private static void CrearPieza(Transform padre, string nombre, PrimitiveType tipo, Vector3 localPos, Vector3 localScale, Vector3 euler, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        g.name = nombre;
        g.transform.SetParent(padre, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = localScale;
        Destroy(g.GetComponent<Collider>());
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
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

    private static void ObtenerPaletaTacho(TipoTacho tipo, out Color cuerpo, out Color tapa, out Color acento, out string etiqueta)
    {
        switch (tipo)
        {
            case TipoTacho.Papel:
                cuerpo = new Color(0.11f, 0.36f, 0.74f, 1f);   // Azul reciclaje profundo
                tapa = new Color(0.16f, 0.48f, 0.88f, 1f);
                acento = new Color(0.24f, 0.76f, 1.00f, 1f);
                etiqueta = "PAPEL";
                break;
            case TipoTacho.Plastico:
                cuerpo = new Color(0.84f, 0.82f, 0.76f, 1f);   // Blanco perla museo
                tapa = new Color(0.95f, 0.74f, 0.12f, 1f);     // Tapa amarilla brillante (plástico)
                acento = new Color(1.00f, 0.86f, 0.22f, 1f);
                etiqueta = "PLÁSTICO";
                break;
            default:
                cuerpo = new Color(0.35f, 0.22f, 0.13f, 1f);   // Marrón orgánico elegante
                tapa = new Color(0.16f, 0.56f, 0.29f, 1f);     // Tapa verde hoja ecológica
                acento = new Color(0.28f, 0.94f, 0.50f, 1f);
                etiqueta = "ORGÁNICO";
                break;
        }
    }

    private static TMP_FontAsset ObtenerFuenteTMP()
    {
        if (fuenteCompartida != null) return fuenteCompartida;

        TMP_Text[] textos = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < textos.Length; i++)
        {
            if (textos[i] == null || textos[i].font == null) continue;
            if (textos[i].font.name.IndexOf("Barlow", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fuenteCompartida = textos[i].font;
                return fuenteCompartida;
            }
            if (fuenteCompartida == null) fuenteCompartida = textos[i].font;
        }
        return fuenteCompartida;
    }

    // ==================== GENERACIÓN VECTORIAL 256x256 DE SÍMBOLOS DE RECICLAJE ====================

    private static Texture2D ObtenerTexturaSimbolo(TipoTacho tipo)
    {
        switch (tipo)
        {
            case TipoTacho.Papel:
                if (texIconoPapel == null) texIconoPapel = GenerarTexturaSimbolo(TipoTacho.Papel);
                return texIconoPapel;
            case TipoTacho.Plastico:
                if (texIconoPlastico == null) texIconoPlastico = GenerarTexturaSimbolo(TipoTacho.Plastico);
                return texIconoPlastico;
            default:
                if (texIconoOrganico == null) texIconoOrganico = GenerarTexturaSimbolo(TipoTacho.Organico);
                return texIconoOrganico;
        }
    }

    private static Texture2D GenerarTexturaSimbolo(TipoTacho tipo)
    {
        const int res = 256;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color fondoOscuro = new Color(0.08f, 0.075f, 0.07f, 1f);
        Color colorSimbolo;
        Color colorBrillo;
        switch (tipo)
        {
            case TipoTacho.Papel:
                colorSimbolo = new Color(0.28f, 0.78f, 1.00f, 1f);
                colorBrillo = new Color(0.84f, 0.96f, 1.00f, 1f);
                break;
            case TipoTacho.Plastico:
                colorSimbolo = new Color(1.00f, 0.84f, 0.20f, 1f);
                colorBrillo = new Color(1.00f, 0.97f, 0.80f, 1f);
                break;
            default:
                colorSimbolo = new Color(0.30f, 0.94f, 0.50f, 1f);
                colorBrillo = new Color(0.84f, 1.00f, 0.88f, 1f);
                break;
        }

        for (int py = 0; py < res; py++)
        {
            for (int px = 0; px < res; px++)
            {
                // Coordenadas normalizadas [-1 .. +1]
                float u = ((px + 0.5f) / res) * 2f - 1f;
                float v = ((py + 0.5f) / res) * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);

                // Fondo oscuro cálido con halo radial sutil
                float haloFondo = Mathf.Clamp01(1f - r * 0.95f);
                Color col = Color.Lerp(fondoOscuro, Color.Lerp(fondoOscuro, colorSimbolo, 0.22f), haloFondo * haloFondo);

                // Anillo circular exterior estilo insignia de reciclaje con 3 cortes (símbolo de ciclo)
                float ang = Mathf.Atan2(v, u); // -PI..PI
                float sector = Mathf.Repeat((ang + Mathf.PI) / (2f * Mathf.PI) * 3f, 1f);
                bool enHueco = sector < 0.14f;
                float dAnillo = Mathf.Abs(r - 0.84f);
                if (!enHueco && dAnillo < 0.052f)
                {
                    float aa = Mathf.Clamp01((0.052f - dAnillo) / 0.014f);
                    col = Color.Lerp(col, colorSimbolo, aa * 0.90f);
                }

                // Pequeñas puntas de flecha al final de cada uno de los 3 arcos del anillo de reciclaje
                for (int k = 0; k < 3; k++)
                {
                    float aFlecha = -Mathf.PI + (k + 0.14f) * (2f * Mathf.PI / 3f);
                    float fx = Mathf.Cos(aFlecha) * 0.84f;
                    float fy = Mathf.Sin(aFlecha) * 0.84f;
                    float df = Mathf.Sqrt((u - fx) * (u - fx) + (v - fy) * (v - fy));
                    if (df < 0.085f)
                    {
                        float aa = Mathf.Clamp01((0.085f - df) / 0.018f);
                        col = Color.Lerp(col, colorBrillo, aa * 0.85f);
                    }
                }

                // Símbolo central específico por tipo de residuo
                float maskIcono = 0f;
                float maskDetalle = 0f;

                if (tipo == TipoTacho.Papel)
                {
                    // Hoja de documento con esquina superior derecha doblada + 3 líneas horizontales
                    bool dentroHoja = u >= -0.38f && u <= 0.38f && v >= -0.48f && v <= 0.48f;
                    bool corteEsquina = (u + v) > 0.62f;
                    if (dentroHoja && !corteEsquina)
                    {
                        maskIcono = 1f;
                        // Esquina doblada resaltada
                        if (u >= 0.14f && v >= 0.24f) maskDetalle = 0.55f;
                        // 3 líneas oscuras de texto en la hoja
                        bool linea1 = u >= -0.24f && u <= 0.08f && Mathf.Abs(v - 0.12f) < 0.036f;
                        bool linea2 = u >= -0.24f && u <= 0.24f && Mathf.Abs(v + 0.06f) < 0.036f;
                        bool linea3 = u >= -0.24f && u <= 0.18f && Mathf.Abs(v + 0.24f) < 0.036f;
                        if (linea1 || linea2 || linea3) maskIcono = 0.18f;
                    }
                }
                else if (tipo == TipoTacho.Plastico)
                {
                    // Botella plástica nítida: tapa, cuello, hombros redondeados, cuerpo y etiqueta central
                    bool tapaBot = Mathf.Abs(u) <= 0.13f && v >= 0.40f && v <= 0.54f;
                    bool cuello = Mathf.Abs(u) <= 0.095f && v >= 0.26f && v <= 0.41f;
                    bool hombro = v >= 0.10f && v <= 0.27f && Mathf.Abs(u) <= Mathf.Lerp(0.28f, 0.10f, (v - 0.10f) / 0.17f);
                    bool cuerpoBot = Mathf.Abs(u) <= 0.28f && v >= -0.52f && v <= 0.12f;

                    if (tapaBot || cuello || hombro || cuerpoBot)
                    {
                        maskIcono = 1f;
                        if (tapaBot) maskDetalle = 0.7f;
                        // Franja de etiqueta en el centro de la botella
                        if (Mathf.Abs(u) <= 0.25f && v >= -0.24f && v <= -0.02f)
                        {
                            maskIcono = 0.22f;
                        }
                        // Reflejo vertical sutil en el borde izquierdo de la botella
                        if (u >= -0.21f && u <= -0.14f && v >= -0.44f && v <= 0.08f && !(v >= -0.24f && v <= -0.02f))
                        {
                            maskDetalle = 0.65f;
                        }
                    }
                }
                else
                {
                    // Manzana orgánica con dos lóbulos + tallo + hojita ecológica
                    float dLobL = Mathf.Sqrt((u + 0.17f) * (u + 0.17f) / (0.28f * 0.28f) + (v + 0.07f) * (v + 0.07f) / (0.37f * 0.37f));
                    float dLobR = Mathf.Sqrt((u - 0.17f) * (u - 0.17f) / (0.28f * 0.28f) + (v + 0.07f) * (v + 0.07f) / (0.37f * 0.37f));
                    float dManz = Mathf.Min(dLobL, dLobR);

                    if (dManz <= 1.0f)
                    {
                        maskIcono = Mathf.Clamp01((1.0f - dManz) / 0.06f);
                        // Pequeño mordisco orgánico en el lado derecho para hacerla súper reconocible
                        float dMord = Mathf.Sqrt((u - 0.44f) * (u - 0.44f) + (v + 0.02f) * (v + 0.02f));
                        if (dMord < 0.18f) maskIcono = 0f;
                        // Reflejo brillante izquierdo
                        float dRef = Mathf.Sqrt((u + 0.25f) * (u + 0.25f) + (v - 0.04f) * (v - 0.04f));
                        if (dRef < 0.09f) maskDetalle = 0.65f;
                    }

                    // Tallo curvo superior
                    bool tallo = Mathf.Abs(u - (v - 0.25f) * 0.22f) < 0.038f && v >= 0.24f && v <= 0.50f;
                    if (tallo)
                    {
                        maskIcono = 1f;
                        maskDetalle = 0.35f;
                    }

                    // Hojita orgánica a la derecha del tallo
                    float hu = (u - 0.20f) * 0.85f + (v - 0.42f) * 0.52f;
                    float hv = -(u - 0.20f) * 0.52f + (v - 0.42f) * 0.85f;
                    float dHoja = (hu * hu) / (0.18f * 0.18f) + (hv * hv) / (0.085f * 0.085f);
                    if (dHoja <= 1.0f)
                    {
                        maskIcono = 1f;
                        maskDetalle = 0.85f;
                    }
                }

                if (maskIcono > 0.01f)
                {
                    Color cIco = Color.Lerp(colorSimbolo, colorBrillo, maskDetalle);
                    col = Color.Lerp(col, cIco, maskIcono);
                }

                col.a = 1f;
                tex.SetPixel(px, py, col);
            }
        }

        tex.Apply();
        return tex;
    }

    // ==================== COLORES Y EFECTOS LUMINOSOS ====================

    private Color ObtenerColorTacho(TipoTacho tipo)
    {
        switch (tipo)
        {
            case TipoTacho.Papel:
                return new Color(0.20f, 0.70f, 1.0f, 1f);
            case TipoTacho.Plastico:
                return new Color(1.0f, 0.85f, 0.15f, 1f);
            case TipoTacho.Organico:
                return new Color(0.22f, 1.0f, 0.45f, 1f);
            default:
                return Color.white;
        }
    }

    private void DispararEfectoDeposito(bool correcto)
    {
        destelloExtraLuz = correcto ? 6.5f : 3.5f;

        if (sistemaExplosion != null)
        {
            var main = sistemaExplosion.main;
            if (correcto)
            {
                main.startColor = new ParticleSystem.MinMaxGradient(
                    colorTacho,
                    new Color(1f, 1f, 0.85f, 1f)
                );
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
                sistemaExplosion.Emit(48);
            }
            else
            {
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1f, 0.18f, 0.18f, 1f),
                    new Color(1f, 0.55f, 0.15f, 1f)
                );
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
                sistemaExplosion.Emit(24);
            }
        }

        if (sistemaOndasTacho != null)
        {
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                position = transform.position + Vector3.up * 0.25f,
                startSize = correcto ? 2.8f : 2.0f,
                startLifetime = 0.85f,
                startColor = correcto ? new Color(colorTacho.r, colorTacho.g, colorTacho.b, 0.95f) : new Color(1f, 0.2f, 0.2f, 0.9f)
            };
            sistemaOndasTacho.Emit(ep, 1);
        }
    }

    private static string NombreTipoAmigable(string tipo)
    {
        switch (tipo)
        {
            case "Papel": return "Papel";
            case "Plastico": return "Plástico";
            case "Organico": return "Orgánico";
            default: return tipo;
        }
    }

    private void CrearEfectosVisualesTacho()
    {
        GameObject contenedor = new GameObject("EfectosLuminosos_Tacho");
        contenedor.transform.SetParent(transform, false);
        contenedor.transform.localPosition = Vector3.zero;

        Vector3 s = transform.lossyScale;
        contenedor.transform.localScale = new Vector3(
            Mathf.Abs(s.x) > 0.0001f ? 1f / s.x : 1f,
            Mathf.Abs(s.y) > 0.0001f ? 1f / s.y : 1f,
            Mathf.Abs(s.z) > 0.0001f ? 1f / s.z : 1f
        );

        // 1. Luz Faro sobre la tapa del Tacho
        GameObject objLuz = new GameObject("LuzFaroTacho");
        objLuz.transform.SetParent(contenedor.transform, false);
        objLuz.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        luzTacho = objLuz.AddComponent<Light>();
        luzTacho.type = LightType.Point;
        luzTacho.color = colorTacho;
        luzTacho.range = rangoLuzTacho;
        luzTacho.intensity = intensidadLuzTacho;
        luzTacho.shadows = LightShadows.None;

        Shader shaderParticulas = Shader.Find("Sprites/Default");
        if (shaderParticulas == null)
        {
            shaderParticulas = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        }

        // 2. Sistema de Explosión de Chispas al Reciclar
        GameObject objExp = new GameObject("ParticulasExplosionTacho");
        objExp.transform.SetParent(contenedor.transform, false);
        objExp.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        sistemaExplosion = objExp.AddComponent<ParticleSystem>();
        sistemaExplosion.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mainExp = sistemaExplosion.main;
        mainExp.playOnAwake = false;
        mainExp.loop = false;
        mainExp.simulationSpace = ParticleSystemSimulationSpace.World;
        mainExp.scalingMode = ParticleSystemScalingMode.Local;
        mainExp.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        mainExp.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
        mainExp.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        mainExp.gravityModifier = 0.85f;
        mainExp.startColor = colorTacho;
        mainExp.maxParticles = 150;

        var emisionExp = sistemaExplosion.emission;
        emisionExp.enabled = false;

        var formaExp = sistemaExplosion.shape;
        formaExp.enabled = true;
        formaExp.shapeType = ParticleSystemShapeType.Cone;
        formaExp.angle = 42f;
        formaExp.radius = 0.25f;
        formaExp.rotation = new Vector3(-90f, 0f, 0f);

        var tamExp = sistemaExplosion.sizeOverLifetime;
        tamExp.enabled = true;
        AnimationCurve curvaExp = new AnimationCurve();
        curvaExp.AddKey(0.0f, 1.0f);
        curvaExp.AddKey(1.0f, 0.0f);
        tamExp.size = new ParticleSystem.MinMaxCurve(1f, curvaExp);

        var renderExp = objExp.GetComponent<ParticleSystemRenderer>();
        renderExp.renderMode = ParticleSystemRenderMode.Billboard;
        Material matExp = new Material(shaderParticulas);
        matExp.mainTexture = TrashItem.CrearTexturaChispa();
        renderExp.material = matExp;

        // 3. Sistema de Halo / Ondas del Tacho en la base
        GameObject objOndas = new GameObject("ParticulasHaloTacho");
        objOndas.transform.SetParent(contenedor.transform, false);
        objOndas.transform.localPosition = Vector3.zero;
        sistemaOndasTacho = objOndas.AddComponent<ParticleSystem>();
        sistemaOndasTacho.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mainOndas = sistemaOndasTacho.main;
        mainOndas.playOnAwake = false;
        mainOndas.loop = false;
        mainOndas.simulationSpace = ParticleSystemSimulationSpace.World;
        mainOndas.scalingMode = ParticleSystemScalingMode.Local;
        mainOndas.startLifetime = 1.1f;
        mainOndas.startSpeed = 0f;
        mainOndas.startSize = 1.65f;
        mainOndas.gravityModifier = 0f;
        mainOndas.startColor = colorTacho;
        mainOndas.maxParticles = 25;

        var emisionOndas = sistemaOndasTacho.emission;
        emisionOndas.enabled = false;

        var formaOndas = sistemaOndasTacho.shape;
        formaOndas.enabled = false;

        var tamOndas = sistemaOndasTacho.sizeOverLifetime;
        tamOndas.enabled = true;
        AnimationCurve curvaOndas = new AnimationCurve();
        curvaOndas.AddKey(0.0f, 0.35f);
        curvaOndas.AddKey(1.0f, 1.0f);
        tamOndas.size = new ParticleSystem.MinMaxCurve(1f, curvaOndas);

        var colOndas = sistemaOndasTacho.colorOverLifetime;
        colOndas.enabled = true;
        Gradient gradOndas = new Gradient();
        gradOndas.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.8f, 0.2f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colOndas.color = gradOndas;

        var renderOndas = objOndas.GetComponent<ParticleSystemRenderer>();
        renderOndas.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        Material matOndas = new Material(shaderParticulas);
        matOndas.mainTexture = TrashItem.CrearTexturaHalo();
        renderOndas.material = matOndas;
    }
}
