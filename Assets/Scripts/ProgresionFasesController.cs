using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Conecta todo el mapa del Museo Inundado en una progresión unificada de 4 fases:
///   - Fase 1 (Corredor Oeste y Pasillo Norte): 2 residuos + 2 tachos dispersos -> abre Barrera 1 (Slime Rancher)
///   - Fase 2 (Sala Noreste, Gran Galería Central y Hall Medio-Oeste): 3 residuos + 3 tachos dispersos -> abre Barrera 2
///   - Fase 3 (Arena del Monstruo): 3 residuos + 3 tachos dispersos en esquinas opuestas -> abre Barrera 3 (Rampa 4.º Nivel)
///   - Fase Final (Ascenso al 4.º Nivel y Balcón Final): sube hasta el Portal de Escape para ganar la partida.
/// </summary>
public class ProgresionFasesController : MonoBehaviour
{
    public static ProgresionFasesController Instance { get; private set; }

    private bool inicializado = false;
    private Transform contenedorFases;
    private Transform jugador;
    private MonsterAI monsterAI;

    private readonly Dictionary<int, BarreraFaseSlime> barrerasPorFaseDestino = new Dictionary<int, BarreraFaseSlime>();

    // Portal final en la cima del 4.º Nivel (Paredes/Cube 26)
    private GameObject portalFinalRoot;
    private Transform portalAnillo1;
    private Transform portalAnillo2;
    private ParticleSystem portalParticulas;
    private Light portalLuz;
    private bool portalFinalActivo = false;
    private bool portalFinalAlcanzado = false;
    private readonly Vector3 posPortalFinal = new Vector3(28.0f, 10.80f, -30.8f);

    // Checkpoints de respawn por fase
    private bool checkpointCube41Activado = false;
    private bool checkpointFase2Activado = false;
    private bool checkpointFase3Activado = false;

    public static ProgresionFasesController AsegurarEnEscena()
    {
        if (Instance != null) return Instance;

        ProgresionFasesController existente = FindFirstObjectByType<ProgresionFasesController>();
        if (existente != null)
        {
            existente.InicializarSiFalta();
            return existente;
        }

        // Solo activar en escenas que contengan el mapa del museo
        if (GameObject.Find("Paredes") == null) return null;

        GameObject go = new GameObject("ProgresionFases_Controller");
        ProgresionFasesController ctrl = go.AddComponent<ProgresionFasesController>();
        ctrl.InicializarSiFalta();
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
        InicializarSiFalta();
    }

    private void Start()
    {
        GameObject objJugador = GameObject.FindGameObjectWithTag("Player");
        if (objJugador != null) jugador = objJugador.transform;
        monsterAI = FindFirstObjectByType<MonsterAI>();
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnFaseDesbloqueada -= ManejarFaseDesbloqueada;
        }
        if (Instance == this) Instance = null;
    }

    public void InicializarSiFalta()
    {
        if (inicializado) return;
        if (GameObject.Find("Paredes") == null) return;
        inicializado = true;

        contenedorFases = new GameObject("SistemaProgresionFases").transform;

        // 1. Registrar las 3 fases de reciclaje + fase final de escape en GameManager
        GameManager gm = GameManager.AsegurarInstancia();
        gm.ConfigurarProgresionFases(new int[] { 2, 3, 3 }, conPortalFinal: true);
        gm.OnFaseDesbloqueada -= ManejarFaseDesbloqueada;
        gm.OnFaseDesbloqueada += ManejarFaseDesbloqueada;

        // 2. Mantener intacta la pared Paredes/Cube (25) de Anthony y su pasaje estrecho lateral;
        // la Barrera 1 se coloca un poco antes cerrando todo el pasillo de pared a pared.

        // 3. Crear plataformas de apoyo seguras donde se ubican los nuevos tachos y conexiones
        CrearPlataformasApoyoFases();

        // 3B. Reforzar colisionadores de plataformas muy delgadas (0.05m-0.08m) para evitar que el jugador las atraviese
        ReforzarColisionPlataformasDelgadas();

        // 3C. Crear zona de Agua Ácida tóxica en toda la Fase 1 (Corredor Oeste + Pasillo Norte)
        CrearZonaAguaAcidaFase1();

        // 4. Construir las 3 Barreras Holográficas estilo Slime Rancher entre fases
        CrearBarrerasDeFases();

        // 5. Dispersar tachos existentes y crear tachos dedicados por fase
        ConfigurarTachosDispersosPorFase();

        // 6. Configurar residuos originales y clonar residuos adicionales por fase
        ConfigurarBasurasPorFase();

        // 7. Preparar el Portal de Escape en el balcón superior del 4.º Nivel (se ilumina al abrir Fase Final)
        ConstruirPortalEscapeFinal();

        // 8. Colocar los 4 pergaminos interactivos elaborados (Fase 1 en plataforma; Fases 2, 3 y Final en pared)
        CrearPergaminosPorFase();
    }

    private void Update()
    {
        if (!inicializado) return;
        if (jugador == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) jugador = p.transform;
        }
        if (jugador == null) return;

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // Checkpoint intermedio de Fase 1 al llegar a la gran plataforma Cube (41)
        if (!checkpointCube41Activado && jugador.position.x < -20.5f && jugador.position.z > 10.8f && jugador.position.y > 1.12f)
        {
            checkpointCube41Activado = true;
            if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();
            if (monsterAI != null)
            {
                monsterAI.ActualizarPuntoRespawnSeguro(new Vector3(-26.5f, 1.48f, 29.0f), Quaternion.Euler(0f, 90f, 0f));
            }
        }

        // Actualizar checkpoint seguro automáticamente cuando el jugador entra a una nueva zona desbloqueada
        if (!checkpointFase2Activado && gm.FaseActual >= 2 && jugador.position.x > 20.0f && jugador.position.z > 19.0f)
        {
            checkpointFase2Activado = true;
            if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();
            if (monsterAI != null)
            {
                monsterAI.ActualizarPuntoRespawnSeguro(new Vector3(25.0f, 1.45f, 28.6f), Quaternion.Euler(0f, 180f, 0f));
            }
        }

        if (!checkpointFase3Activado && gm.FaseActual >= 3 && jugador.position.x > -5.5f && jugador.position.z < -20.0f)
        {
            checkpointFase3Activado = true;
            if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();
            if (monsterAI != null)
            {
                monsterAI.ActualizarPuntoRespawnSeguro(new Vector3(-4.0f, 1.45f, -29.8f), Quaternion.Euler(0f, 35f, 0f));
            }
        }

        // Animar y comprobar llegada al Portal Final del 4.º Nivel
        if (portalFinalActivo && !portalFinalAlcanzado && portalFinalRoot != null)
        {
            if (portalAnillo1 != null) portalAnillo1.Rotate(0f, 48f * Time.deltaTime, 18f * Time.deltaTime, Space.Self);
            if (portalAnillo2 != null) portalAnillo2.Rotate(22f * Time.deltaTime, -64f * Time.deltaTime, 0f, Space.Self);
            if (portalLuz != null)
            {
                portalLuz.intensity = 4.2f + 1.1f * Mathf.Sin(Time.time * 3.4f);
            }

            float distXZ = Vector2.Distance(
                new Vector2(jugador.position.x, jugador.position.z),
                new Vector2(posPortalFinal.x, posPortalFinal.z)
            );
            float distY = Mathf.Abs(jugador.position.y - posPortalFinal.y);

            if (distXZ <= 2.35f && distY <= 2.8f && !gm.NivelCompletado)
            {
                portalFinalAlcanzado = true;
                if (portalParticulas != null) portalParticulas.Emit(90);
                SneakyRecycling.UI.VidasHUDController.MostrarBannerFaseDesbloqueada(
                    "MUSEO RESTAURADO  ·  ESCAPE COMPLETADO",
                    "¡MUSEO COMPLETADO!",
                    "Superaste todas las fases y alcanzaste la cima del 4.º Nivel (+50 pts).",
                    esFaseFinal: true,
                    duracion: 3.0f
                );
                gm.CompletarJuegoPorMetaFinal(50);
            }
        }
    }

    private void ManejarFaseDesbloqueada(int nuevaFase)
    {
        // Abrir la barrera correspondiente a la fase recién habilitada
        if (barrerasPorFaseDestino.TryGetValue(nuevaFase, out BarreraFaseSlime barrera) && barrera != null)
        {
            barrera.Desbloquear();
        }

        // Mostrar la notificación cinematográfica con el diseño oficial de César
        if (nuevaFase == 2)
        {
            // Trasladar al monstruo a la Gran Galería Central en modo cauteloso (menos agresivo y más lento)
            if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();
            if (monsterAI != null)
            {
                monsterAI.ConfigurarFaseMonstruo(2, new Vector3(5.2f, 0.85f, 20.2f), agresivo: false);
            }

            SneakyRecycling.UI.VidasHUDController.MostrarBannerFaseDesbloqueada(
                "PROGRESO DEL MUSEO  ·  BARRERA 01 DESACTIVADA",
                "¡FASE 2 HABILITADA!",
                "Paso hacia la Galería Central abierto · El guardián merodea con calma: recicla 3 residuos.",
                esFaseFinal: false,
                duracion: 5.0f
            );
        }
        else if (nuevaFase == 3)
        {
            // Trasladar al monstruo a la Arena en modo AGRESIVO (rápido, oído total y persecución intensa)
            if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();
            if (monsterAI != null)
            {
                monsterAI.ConfigurarFaseMonstruo(3, new Vector3(7.74f, 0.85f, -3.96f), agresivo: true);
            }

            SneakyRecycling.UI.VidasHUDController.MostrarBannerFaseDesbloqueada(
                "PROGRESO DEL MUSEO  ·  BARRERA 02 DESACTIVADA",
                "¡FASE 3 HABILITADA!",
                "Arena del Monstruo abierta · ¡El guardián ahora está furioso y veloz! Evita el agua.",
                esFaseFinal: false,
                duracion: 5.2f
            );
        }
        else if (nuevaFase >= 4)
        {
            ActivarPortalEscapeFinal();
            SneakyRecycling.UI.VidasHUDController.MostrarBannerFaseDesbloqueada(
                "TODAS LAS BASURAS RECICLADAS  ·  BARRERA FINAL ABIERTA",
                "¡FASE FINAL HABILITADA!",
                "Sube por la rampa del 4.º Nivel y el elevador hasta el Portal de Escape en la cima.",
                esFaseFinal: true,
                duracion: 5.6f
            );
        }
    }

    // ==================== 1. PLATAFORMAS DE APOYO ====================

    private void CrearPlataformasApoyoFases()
    {
        Material matBase = null;
        GameObject grupoPlat = GameObject.Find("Plataformas");
        if (grupoPlat != null)
        {
            Renderer r = grupoPlat.GetComponentInChildren<Renderer>();
            if (r != null) matBase = r.sharedMaterial;
        }

        Transform cont = new GameObject("PlataformasApoyo_Fases").transform;
        cont.SetParent(contenedorFases, false);

        // Fase 1: pedestal lateral junto a Cube (25) para el Pergamino de Fase 1 (sin tapar el salto hacia Cube 26)
        CrearPlataformaSegura(cont, "PlatPergamino_F1", new Vector3(-23.62f, 1.13f, -31.35f), new Vector3(0.92f, 0.08f, 0.92f), matBase);

        // Fase 1: muelle limpio frente a la Barrera 1 (llega hasta Z=33.1 alineado con la abertura izquierda)
        CrearPlataformaSegura(cont, "PlatTacho_F1_Papel", new Vector3(16.4f, 1.10f, 30.3f), new Vector3(2.2f, 0.16f, 5.6f), matBase);

        // Fase 2: acceso limpio a la Sala Sur-Oeste por puerta Cube (22) (X=-17.48, Z=-21.1) para atrapar Plástico
        CrearPlataformaSegura(cont, "PlatSalaSO_Puerta", new Vector3(-17.48f, 1.06f, -21.4f), new Vector3(1.65f, 0.16f, 4.2f), matBase);
        CrearPlataformaSegura(cont, "PlatSalaSO_Plastico", new Vector3(-16.5f, 1.06f, -27.2f), new Vector3(4.4f, 0.16f, 4.4f), matBase);

        // Fase 2 -> 3: aterrizaje ordenado DESPUÉS de Barrera 2 conectando limpiamente con Cube (42) y Cube (77) sin solaparse
        CrearPlataformaSegura(cont, "PlatEntradaArena_1", new Vector3(-4.0f, 1.08f, -29.8f), new Vector3(3.0f, 0.16f, 2.8f), matBase);
        CrearPlataformaSegura(cont, "PlatEntradaArena_2", new Vector3(-2.8f, 1.06f, -25.2f), new Vector3(2.4f, 0.16f, 2.4f), matBase);
        CrearPlataformaSegura(cont, "PlatConexion_Cube77", new Vector3(-2.8f, 1.04f, -20.8f), new Vector3(1.8f, 0.16f, 2.2f), matBase);
    }

    /// <summary>
    /// Extiende ligeramente hacia abajo el BoxCollider de plataformas ultra-delgadas (0.05m-0.12m)
    /// conservando intacta su cara superior (+0.5 localY) para hacer físicamente imposible atravesarlas al caer.
    /// </summary>
    private void ReforzarColisionPlataformasDelgadas()
    {
        GameObject grupoPlat = GameObject.Find("Plataformas");
        if (grupoPlat == null) return;

        BoxCollider[] cajas = grupoPlat.GetComponentsInChildren<BoxCollider>(true);
        const float grosorMinimoMundo = 0.24f;

        for (int i = 0; i < cajas.Length; i++)
        {
            BoxCollider bc = cajas[i];
            if (bc == null || bc.isTrigger) continue;

            float escalaY = Mathf.Abs(bc.transform.lossyScale.y);
            if (escalaY <= 0.001f) continue;

            float grosorActual = bc.size.y * escalaY;
            if (grosorActual >= grosorMinimoMundo) continue;

            // Mantener exactamente la misma cara superior (topLocalY) y engrosar solo hacia abajo
            float topLocalY = bc.center.y + bc.size.y * 0.5f;
            float nuevaSizeY = grosorMinimoMundo / escalaY;
            float nuevoCenterY = topLocalY - nuevaSizeY * 0.5f;

            bc.size = new Vector3(bc.size.x, nuevaSizeY, bc.size.z);
            bc.center = new Vector3(bc.center.x, nuevoCenterY, bc.center.z);
        }

        Physics.SyncTransforms();
    }

    private void CrearZonaAguaAcidaFase1()
    {
        if (ZonaAguaAcida.Instance != null) return;
        GameObject obj = new GameObject("ZonaAguaAcida_Fase1");
        obj.transform.SetParent(contenedorFases, false);
        obj.AddComponent<ZonaAguaAcida>();
    }

    private static void CrearPlataformaSegura(Transform padre, string nombre, Vector3 pos, Vector3 escala, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = nombre;
        obj.tag = "SueloSeguro";
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        obj.transform.localScale = escala;
        if (mat != null) obj.GetComponent<Renderer>().sharedMaterial = mat;

        NavMeshObstacle obs = obj.AddComponent<NavMeshObstacle>();
        obs.carving = true;
        obs.carveOnlyStationary = true;
    }

    // ==================== 3. BARRERAS ESTILO SLIME RANCHER ====================

    private void CrearBarrerasDeFases()
    {
        Transform cont = new GameObject("Barreras_SlimeRancher").transform;
        cont.SetParent(contenedorFases, false);

        // BARRERA 1: Fase 1 -> Fase 2 (un poco antes de Paredes/Cube 25 en X=18.25, cerrando todo el pasillo
        // de pared a pared Z=26.46..33.82 incluido el pasaje estrecho del lado izquierdo)
        BarreraFaseSlime b1 = CrearUnaBarrera(
            cont,
            "Barrera_Fase1_a_Fase2",
            new Vector3(18.25f, 0.85f, 30.14f),
            Quaternion.Euler(0f, 90f, 0f),
            faseReq: 1,
            faseDest: 2,
            nombreDestino: "la Galería Central",
            ancho: 7.35f,
            alto: 5.8f,
            colorBase: new Color(0.16f, 0.85f, 0.96f, 1f),     // Cian cristalino Slime Rancher
            colorAcento: new Color(0.95f, 0.80f, 0.42f, 1f)    // Dorado museo
        );
        barrerasPorFaseDestino[2] = b1;

        // BARRERA 2: Fase 2 -> Fase 3 (Corredor Sur hacia la Arena del Monstruo en X=-6.27, Z=-33.48..-25.78)
        BarreraFaseSlime b2 = CrearUnaBarrera(
            cont,
            "Barrera_Fase2_a_Fase3",
            new Vector3(-6.27f, 0.85f, -29.63f),
            Quaternion.Euler(0f, 90f, 0f),
            faseReq: 2,
            faseDest: 3,
            nombreDestino: "la Arena del Monstruo",
            ancho: 7.70f,
            alto: 5.8f,
            colorBase: new Color(0.42f, 0.46f, 1.00f, 1f),     // Índigo-violeta energético
            colorAcento: new Color(0.96f, 0.78f, 0.38f, 1f)
        );
        barrerasPorFaseDestino[3] = b2;

        // BARRERA 3: Fase 3 -> Fase Final (Arranque de la rampa ascendente al 4.º Nivel entre Cube 42 y Cube 43)
        BarreraFaseSlime b3 = CrearUnaBarrera(
            cont,
            "Barrera_Fase3_a_Final",
            new Vector3(-5.05f, 1.05f, -17.85f),
            Quaternion.identity,
            faseReq: 3,
            faseDest: 4,
            nombreDestino: "el Ascenso al 4.º Nivel",
            ancho: 2.55f,
            alto: 4.6f,
            colorBase: new Color(0.96f, 0.68f, 0.18f, 1f),     // Ámbar dorado real
            colorAcento: new Color(0.32f, 0.96f, 0.64f, 1f)    // Esmeralda de salida
        );
        barrerasPorFaseDestino[4] = b3;
    }

    private static BarreraFaseSlime CrearUnaBarrera(
        Transform padre,
        string nombre,
        Vector3 pos,
        Quaternion rot,
        int faseReq,
        int faseDest,
        string nombreDestino,
        float ancho,
        float alto,
        Color colorBase,
        Color colorAcento)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        obj.transform.rotation = rot;

        BarreraFaseSlime barrera = obj.AddComponent<BarreraFaseSlime>();
        barrera.ConfigurarYConstruir(faseReq, faseDest, nombreDestino, ancho, alto, colorBase, colorAcento);
        return barrera;
    }

    // ==================== 4. TACHOS DISPERSOS POR FASE ====================

    private void ConfigurarTachosDispersosPorFase()
    {
        BinController[] existentes = FindObjectsByType<BinController>(FindObjectsSortMode.None);
        BinController plantillaPapel = null;
        BinController plantillaPlastico = null;
        BinController plantillaOrganico = null;

        for (int i = 0; i < existentes.Length; i++)
        {
            BinController b = existentes[i];
            if (b == null) continue;
            if (b.tipoAceptado == BinController.TipoTacho.Papel && plantillaPapel == null) plantillaPapel = b;
            else if (b.tipoAceptado == BinController.TipoTacho.Plastico && plantillaPlastico == null) plantillaPlastico = b;
            else if (b.tipoAceptado == BinController.TipoTacho.Organico && plantillaOrganico == null) plantillaOrganico = b;
        }

        Transform contClones = new GameObject("Tachos_Fases").transform;
        contClones.SetParent(contenedorFases, false);

        // --- FASE 1: 2 tachos bien separados (Orgánico al norte de Cube 41, Papel al final del Pasillo Norte) ---
        if (plantillaOrganico != null)
        {
            ClonarTacho(plantillaOrganico, contClones, "Tacho_Organico_Fase1", new Vector3(-22.0f, 1.18f, 30.6f), 1);
        }
        if (plantillaPapel != null)
        {
            ClonarTacho(plantillaPapel, contClones, "Tacho_Papel_Fase1", new Vector3(16.4f, 1.24f, 28.2f), 1);
        }

        // --- FASE 2: Reubicamos los 3 tachos originales para que estén DISPERSOS en distintas salas ---
        if (plantillaOrganico != null)
        {
            plantillaOrganico.transform.position = new Vector3(9.5f, 1.22f, 22.0f);   // IslaGaleria_NorteEste
            plantillaOrganico.faseTacho = 2;
        }
        if (plantillaPapel != null)
        {
            plantillaPapel.transform.position = new Vector3(-16.6f, 1.22f, 14.8f);    // IslaGaleria_Oeste
            plantillaPapel.faseTacho = 2;
        }
        if (plantillaPlastico != null)
        {
            plantillaPlastico.transform.position = new Vector3(-18.88f, 1.06f, -11.61f); // Cube (1) Hall Medio-Oeste
            plantillaPlastico.faseTacho = 2;
        }

        // --- FASE 3: 3 tachos dispersos en esquinas opuestas de la Arena del Monstruo ---
        if (plantillaPapel != null)
        {
            ClonarTacho(plantillaPapel, contClones, "Tacho_Papel_Fase3", new Vector3(0.79f, 1.08f, -20.34f), 3);    // Cube (77) SO
        }
        if (plantillaPlastico != null)
        {
            ClonarTacho(plantillaPlastico, contClones, "Tacho_Plastico_Fase3", new Vector3(0.67f, 1.02f, 6.71f), 3); // Cube (61) NO
        }
        if (plantillaOrganico != null)
        {
            ClonarTacho(plantillaOrganico, contClones, "Tacho_Organico_Fase3", new Vector3(18.40f, 1.20f, -19.43f), 3); // Cube (58) SE
        }
    }

    private static BinController ClonarTacho(BinController plantilla, Transform padre, string nombre, Vector3 posMundo, int fase)
    {
        GameObject clon = Instantiate(plantilla.gameObject, posMundo, plantilla.transform.rotation, padre);
        clon.name = nombre;
        clon.transform.position = posMundo;

        // Conservar la escala mundial real del tacho original
        Vector3 escalaOrig = plantilla.transform.lossyScale;
        clon.transform.localScale = escalaOrig;

        // Si la plantilla ya hubiera ejecutado Start(), limpiamos efectos y modelo duplicados antes de que el clon ejecute su Start()
        Transform fxPrevio = clon.transform.Find("EfectosLuminosos_Tacho");
        if (fxPrevio != null) Destroy(fxPrevio.gameObject);
        Transform modPrevio = clon.transform.Find("Modelo3D_Tacho");
        if (modPrevio != null) Destroy(modPrevio.gameObject);

        BinController bin = clon.GetComponent<BinController>();
        if (bin != null)
        {
            bin.faseTacho = fase;
        }
        return bin;
    }

    // ==================== 5. BASURAS POR FASE ====================

    private void ConfigurarBasurasPorFase()
    {
        TrashItem[] existentes = FindObjectsByType<TrashItem>(FindObjectsSortMode.None);
        TrashItem plantillaOrg = null;
        TrashItem plantillaPla = null;
        TrashItem plantillaPap = null;

        for (int i = 0; i < existentes.Length; i++)
        {
            TrashItem t = existentes[i];
            if (t == null) continue;
            if (t.tipoResiduo == TrashItem.TipoBasura.Organico && plantillaOrg == null) plantillaOrg = t;
            else if (t.tipoResiduo == TrashItem.TipoBasura.Plastico && plantillaPla == null) plantillaPla = t;
            else if (t.tipoResiduo == TrashItem.TipoBasura.Papel && plantillaPap == null) plantillaPap = t;
        }

        Transform contClones = new GameObject("Basuras_Fases").transform;
        contClones.SetParent(contenedorFases, false);

        // --- FASE 1 (2 residuos: Orgánico en Cube 41 + Papel en DeckNorte_Centro) ---
        if (plantillaOrg != null)
        {
            plantillaOrg.fasePerteneciente = 1;
            AjustarZonaTrashFlee(plantillaOrg.gameObject, 5.0f);
        }
        if (plantillaPap != null)
        {
            ClonarBasura(plantillaPap, contClones, "Papel_Fase1", new Vector3(0.0f, 1.80f, 30.0f), 1, 1.05f);
        }

        // --- FASE 2 (3 residuos: Orgánico en Sala Noreste + Papel en Galería Central + Plástico en Sala Sur-Oeste) ---
        if (plantillaOrg != null)
        {
            ClonarBasura(plantillaOrg, contClones, "Organico_Fase2", new Vector3(25.0f, 1.85f, 28.6f), 2, 1.25f);
        }
        if (plantillaPap != null)
        {
            ClonarBasura(plantillaPap, contClones, "Papel_Fase2", new Vector3(0.5f, 1.80f, 16.0f), 2, 1.20f);
        }
        if (plantillaPla != null)
        {
            // Mover Plástico original desde la pared sur (-33.41) hacia la plataforma segura dentro de la Sala Sur-Oeste
            plantillaPla.transform.position = new Vector3(-16.5f, 1.80f, -27.2f);
            Rigidbody rb = plantillaPla.GetComponent<Rigidbody>();
            if (rb != null) rb.position = plantillaPla.transform.position;
            plantillaPla.fasePerteneciente = 2;
            AjustarZonaTrashFlee(plantillaPla.gameObject, 1.50f);
        }

        // --- FASE 3 (3 residuos dentro de la Arena del Monstruo) ---
        if (plantillaPap != null)
        {
            // Papel original ya se encuentra en Cube (67) (19.41, 1.29, 6.07)
            plantillaPap.fasePerteneciente = 3;
            AjustarZonaTrashFlee(plantillaPap.gameObject, 1.10f);
        }
        if (plantillaPla != null)
        {
            ClonarBasura(plantillaPla, contClones, "Plastico_Fase3", new Vector3(10.27f, 1.80f, -17.00f), 3, 1.25f);
        }
        if (plantillaOrg != null)
        {
            ClonarBasura(plantillaOrg, contClones, "Organico_Fase3", new Vector3(4.62f, 1.85f, 1.62f), 3, 1.10f);
        }
    }

    private static TrashItem ClonarBasura(TrashItem plantilla, Transform padre, string nombre, Vector3 posMundo, int fase, float radioZona)
    {
        GameObject clon = Instantiate(plantilla.gameObject, posMundo, Quaternion.identity, padre);
        clon.name = nombre;
        clon.tag = "Basura";
        clon.transform.position = posMundo;
        clon.transform.localScale = plantilla.transform.lossyScale;

        // Evitar auras duplicadas si la plantilla ya ejecutó Start()
        Transform auraPrevia = clon.transform.Find("AuraLuminosa_Basura");
        if (auraPrevia != null) Destroy(auraPrevia.gameObject);

        Rigidbody rb = clon.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.position = posMundo;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        TrashItem item = clon.GetComponent<TrashItem>();
        if (item != null)
        {
            item.fasePerteneciente = fase;
        }

        AjustarZonaTrashFlee(clon, radioZona);
        return item;
    }

    private static void AjustarZonaTrashFlee(GameObject go, float radioMax)
    {
        TrashFlee flee = go.GetComponent<TrashFlee>();
        if (flee != null)
        {
            flee.radioMaximoZona = radioMax;
        }
    }

    // ==================== 6. PORTAL DE ESCAPE EN EL 4.º NIVEL ====================

    private void ConstruirPortalEscapeFinal()
    {
        portalFinalRoot = new GameObject("PortalEscape_Final");
        portalFinalRoot.transform.SetParent(contenedorFases, false);
        portalFinalRoot.transform.position = posPortalFinal;

        Shader shaderLit = Shader.Find("Universal Render Pipeline/Lit");
        if (shaderLit == null) shaderLit = Shader.Find("Standard");
        Shader shaderSprite = Shader.Find("Sprites/Default");
        if (shaderSprite == null) shaderSprite = Shader.Find("Universal Render Pipeline/Unlit");

        // Pedestal bronce-obsidiana
        Material matBase = new Material(shaderLit);
        Color colBase = new Color(0.11f, 0.10f, 0.09f, 1f);
        if (matBase.HasProperty("_BaseColor")) matBase.SetColor("_BaseColor", colBase);
        else matBase.color = colBase;

        GameObject baseDisco = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        baseDisco.name = "PedestalPortal";
        baseDisco.transform.SetParent(portalFinalRoot.transform, false);
        baseDisco.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        baseDisco.transform.localScale = new Vector3(2.8f, 0.08f, 2.8f);
        Destroy(baseDisco.GetComponent<Collider>());
        baseDisco.GetComponent<Renderer>().sharedMaterial = matBase;

        // Haz vertical luminoso esmeralda-dorado visible mientras subes el 4.º Nivel
        Material matHaz = new Material(shaderSprite);
        matHaz.color = new Color(0.32f, 0.96f, 0.66f, 0.28f);

        GameObject haz = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        haz.name = "HazEscape";
        haz.transform.SetParent(portalFinalRoot.transform, false);
        haz.transform.localPosition = new Vector3(0f, 4.8f, 0f);
        haz.transform.localScale = new Vector3(1.55f, 4.8f, 1.55f);
        Destroy(haz.GetComponent<Collider>());
        MeshRenderer mrHaz = haz.GetComponent<MeshRenderer>();
        mrHaz.sharedMaterial = matHaz;
        mrHaz.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Dos anillos giratorios dorados
        Material matAnillo = new Material(shaderSprite);
        matAnillo.color = new Color(0.96f, 0.84f, 0.44f, 0.90f);

        GameObject a1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        a1.name = "AnilloPortal_1";
        a1.transform.SetParent(portalFinalRoot.transform, false);
        a1.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        a1.transform.localScale = new Vector3(2.15f, 0.04f, 2.15f);
        Destroy(a1.GetComponent<Collider>());
        a1.GetComponent<Renderer>().sharedMaterial = matAnillo;
        portalAnillo1 = a1.transform;

        GameObject a2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        a2.name = "AnilloPortal_2";
        a2.transform.SetParent(portalFinalRoot.transform, false);
        a2.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        a2.transform.localScale = new Vector3(1.45f, 0.04f, 1.45f);
        Destroy(a2.GetComponent<Collider>());
        a2.GetComponent<Renderer>().sharedMaterial = matAnillo;
        portalAnillo2 = a2.transform;

        // Luz puntual esmeralda
        GameObject objLuz = new GameObject("LuzPortalFinal");
        objLuz.transform.SetParent(portalFinalRoot.transform, false);
        objLuz.transform.localPosition = new Vector3(0f, 2.0f, 0f);
        portalLuz = objLuz.AddComponent<Light>();
        portalLuz.type = LightType.Point;
        portalLuz.color = new Color(0.32f, 0.96f, 0.66f, 1f);
        portalLuz.range = 14f;
        portalLuz.intensity = 4.2f;
        portalLuz.shadows = LightShadows.None;

        // Partículas ascendentes doradas y esmeralda
        GameObject objPart = new GameObject("ParticulasPortalFinal");
        objPart.transform.SetParent(portalFinalRoot.transform, false);
        objPart.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        portalParticulas = objPart.AddComponent<ParticleSystem>();
        portalParticulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var m = portalParticulas.main;
        m.playOnAwake = false;
        m.loop = true;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        m.gravityModifier = -0.35f;
        m.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.35f, 0.98f, 0.68f, 1f),
            new Color(0.98f, 0.86f, 0.44f, 1f)
        );
        m.maxParticles = 160;

        var em = portalParticulas.emission;
        em.enabled = true;
        em.rateOverTime = 24f;

        var sh = portalParticulas.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 1.25f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var r = objPart.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        Material matChispa = new Material(shaderSprite);
        matChispa.mainTexture = TrashItem.CrearTexturaChispa();
        r.material = matChispa;

        // Permanece apagado hasta habilitar la Fase Final
        portalFinalRoot.SetActive(false);
    }

    private void ActivarPortalEscapeFinal()
    {
        portalFinalActivo = true;
        if (portalFinalRoot != null)
        {
            portalFinalRoot.SetActive(true);
            if (portalParticulas != null) portalParticulas.Play();
        }
    }

    // ==================== 7. PERGAMINOS INTERACTIVOS POR FASE ====================

    private void CrearPergaminosPorFase()
    {
        Transform cont = new GameObject("Pergaminos_Fases").transform;
        cont.SetParent(contenedorFases, false);

        // FASE 1: En atril sobre la plataforma inicial junto a Cube (25), mirando directo al jugador (-X)
        CrearUnPergamino(
            cont,
            "Pergamino_Fase1",
            new Vector3(-23.62f, 1.17f, -31.35f),
            Quaternion.Euler(0f, -90f, 0f),
            "REGISTRO DEL MUSEO  ·  FASE 01",
            "EL CORREDOR DEL ÁCIDO",
            "La tormenta fracturó los depósitos químicos del ala oeste. El líquido verde bajo las plataformas es ácido corrosivo: caer en él te costará una vida. Administra tu resistencia al correr (Shift) y calcula cada salto.",
            "QUÉ DEBES HACER:\n• Salta por las plataformas aéreas hasta llegar a la gran plataforma norte.\n• Atrapa y deposita 2 residuos (Orgánico y Papel) en sus tachos usando [ E ].\n• Al completarlos, desactivarás la Barrera 1 para abrir la Fase 2.",
            "[ E ]  LEER PERGAMINO · FASE 1",
            montarEnAtril: true,
            radio: 3.1f
        );

        // FASE 2: Colgado en la pared Paredes/Cube (13) de la Sala Noreste frente a PuenteNoreste_1 (+X)
        CrearUnPergamino(
            cont,
            "Pergamino_Fase2",
            new Vector3(19.46f, 2.25f, 24.20f),
            Quaternion.Euler(0f, 90f, 0f),
            "REGISTRO DEL MUSEO  ·  FASE 02",
            "LA GRAN GALERÍA INUNDADA",
            "Has dejado atrás el ácido, pero el guardián ya merodea por la Galería Central. Aquí todavía es menos agresivo y más lento: solo oye salpicaduras cercanas y podrás escapar a una plataforma usando tu resistencia (Shift).",
            "QUÉ DEBES HACER:\n• Recolecta 3 residuos (Orgánico, Papel y Plástico) entre la Sala Noreste, la Galería y la Sala Sur-Oeste.\n• Los 3 tachos están dispersos: fíjate en su símbolo luminoso.\n• Al completar los 3, caerá la Barrera 2 hacia la Arena del Monstruo.",
            "[ E ]  LEER PERGAMINO · FASE 2",
            montarEnAtril: false,
            radio: 3.6f
        );

        // FASE 3: Colgado en la pared Paredes/Cube (23) justo frente a la entrada de la Arena tras Barrera 2 (-X)
        CrearUnPergamino(
            cont,
            "Pergamino_Fase3",
            new Vector3(-1.24f, 2.25f, -29.60f),
            Quaternion.Euler(0f, -90f, 0f),
            "REGISTRO DEL MUSEO  ·  FASE 03",
            "LA ARENA DEL GUARDIÁN",
            "¡ALERTA MÁXIMA! En esta cámara el monstruo entra en estado muy agresivo y veloz: escucha cualquier paso en el agua desde toda la sala y corre más rápido que tú. No bajes al agua si está cerca y usa las plataformas con sigilo.",
            "QUÉ DEBES HACER:\n• Recicla los 3 residuos de la Arena (Papel, Plástico y Orgánico).\n• Sus tachos están en esquinas opuestas para poner a prueba tu sigilo.\n• Al completar los 3, caerá la Barrera Final hacia el 4.º Nivel.",
            "[ E ]  LEER PERGAMINO · FASE 3",
            montarEnAtril: false,
            radio: 4.0f
        );

        // FASE FINAL: Colgado en la pared Paredes/Cube (20) sobre la rampa Cube (43) justo después de Barrera 3 (+X)
        CrearUnPergamino(
            cont,
            "Pergamino_FaseFinal",
            new Vector3(-6.14f, 2.85f, -15.40f),
            Quaternion.Euler(0f, 90f, 0f),
            "REGISTRO DEL MUSEO  ·  FASE FINAL",
            "EL ASCENSO DEL 4.º NIVEL",
            "¡Todos los residuos del museo han sido reciclados! El Portal de Escape ya brilla en lo más alto de la tormenta. Sube con cuidado por las cornisas perimetrales sin resbalar.",
            "QUÉ DEBES HACER:\n• Recorre toda la rampa ascendente bordeando los muros de la Arena.\n• Súbete a la plataforma elevadora al final de la esquina sureste.\n• Cruza el balcón superior y entra en el Portal de Escape para ganar.",
            "[ E ]  LEER PERGAMINO · FASE FINAL",
            montarEnAtril: false,
            radio: 3.5f
        );
    }

    private static void CrearUnPergamino(
        Transform padre,
        string nombre,
        Vector3 pos,
        Quaternion rot,
        string ceja,
        string titulo,
        string mensaje,
        string objetivo,
        string prompt,
        bool montarEnAtril,
        float radio)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        obj.transform.position = pos;
        obj.transform.rotation = rot;

        PergaminoInteractivo p = obj.AddComponent<PergaminoInteractivo>();
        p.ConfigurarYConstruir(ceja, titulo, mensaje, objetivo, prompt, montarEnAtril, radio);
    }
}
