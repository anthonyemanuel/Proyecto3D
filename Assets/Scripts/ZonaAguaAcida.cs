using UnityEngine;

/// <summary>
/// Convierte toda el agua de la Fase 1 (Corredor Oeste de inicio + Pasillo Superior Norte hasta Barrera 1)
/// en agua ácida tóxica con shader burbujeante, vapor químico, burbujas 3D, iluminación verde y daño de 1 vida al caer.
/// </summary>
public class ZonaAguaAcida : MonoBehaviour
{
    public static ZonaAguaAcida Instance { get; private set; }

    private struct RectZona
    {
        public float minX, maxX, minZ, maxZ;
        public RectZona(float x0, float x1, float z0, float z1)
        {
            minX = x0; maxX = x1; minZ = z0; maxZ = z1;
        }
        public bool Contiene(float x, float z)
        {
            return x >= minX && x <= maxX && z >= minZ && z <= maxZ;
        }
    }

    // 3 sectores exactos que cubren todo el agua de la Fase 1 sin filtrarse a Fase 2 ni Fase 3
    private static readonly RectZona[] SectoresAcido = new RectZona[]
    {
        new RectZona(-33.44f, -22.78f, -33.48f, 33.80f), // Corredor Oeste + borde oeste Cube (41)
        new RectZona(-22.78f, -19.78f,   9.50f, 33.80f), // Franja este bajo Cube (41) hasta Cube (8)
        new RectZona(-19.78f,  18.22f,  26.48f, 33.80f)  // Pasillo Superior Norte hasta Barrera 1
    };

    private float alturaAgua = 0.85f;
    private Transform jugador;
    private DetectorAgua detectorAgua;
    private MonsterAI monsterAI;

    private Material matAcido;
    private ParticleSystem particulasBurbujas;
    private ParticleSystem particulasVapor;
    private ParticleSystem particulasSalpicadura;
    private AudioSource audioFuente;
    private static AudioClip clipQuemaAcido;
    private static Texture2D texVapor;

    private float proximaBurbuja = 0f;
    private float proximoVapor = 0f;
    private float proximoDanoPermitido = 0f;
    private bool inicializado = false;

    public static bool EstaEnZonaAcida(Vector3 posMundo)
    {
        for (int i = 0; i < SectoresAcido.Length; i++)
        {
            if (SectoresAcido[i].Contiene(posMundo.x, posMundo.z)) return true;
        }
        return false;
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
        Inicializar();
    }

    private void OnDestroy()
    {
        if (matAcido != null) Destroy(matAcido);
        if (Instance == this) Instance = null;
    }

    public void Inicializar()
    {
        if (inicializado) return;
        inicializado = true;

        GameObject objAgua = GameObject.FindGameObjectWithTag("Agua");
        if (objAgua != null) alturaAgua = objAgua.transform.position.y;

        GameObject objJugador = GameObject.FindGameObjectWithTag("Player");
        if (objJugador != null)
        {
            jugador = objJugador.transform;
            detectorAgua = objJugador.GetComponent<DetectorAgua>();
        }
        monsterAI = FindFirstObjectByType<MonsterAI>();

        if (clipQuemaAcido == null) clipQuemaAcido = SintetizarClipQuemaAcido();

        ConstruirSuperficiesAcidas();
        CrearLucesToxicas();
        CrearParticulasAcido();

        audioFuente = gameObject.AddComponent<AudioSource>();
        audioFuente.playOnAwake = false;
        audioFuente.spatialBlend = 0f;
    }

    private void Update()
    {
        if (!inicializado) return;

        if (jugador == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                jugador = p.transform;
                detectorAgua = p.GetComponent<DetectorAgua>();
            }
            if (jugador == null) return;
        }

        if (monsterAI == null) monsterAI = FindFirstObjectByType<MonsterAI>();

        bool cercaDeFase1 = EstaEnZonaAcida(jugador.position)
            || (jugador.position.x < 22f && jugador.position.z > 20f)
            || (jugador.position.x < -18f);

        // Emitir burbujas y vapor tóxico en el área visible alrededor del jugador mientras está en Fase 1
        if (cercaDeFase1)
        {
            EmitirAmbienteAcidoAlrededorJugador();
        }

        // Comprobar caída del jugador al agua ácida -> pérdida de 1 vida + reaparición en plataforma segura
        if (Time.timeScale <= 0.01f) return;
        if (GameManager.Instance != null && GameManager.Instance.NivelCompletado) return;
        if (monsterAI != null && (monsterAI.JuegoTerminado || monsterAI.EnSecuenciaAtrapar || monsterAI.TieneInmunidad)) return;
        if (Time.time < proximoDanoPermitido) return;

        if (EstaEnZonaAcida(jugador.position))
        {
            bool tocandoAcido = (detectorAgua != null && detectorAgua.estaEnAgua)
                || (jugador.position.y <= alturaAgua + 0.14f);

            if (tocandoAcido)
            {
                proximoDanoPermitido = Time.time + 1.2f;
                DispararSalpicaduraAcida(new Vector3(jugador.position.x, alturaAgua + 0.05f, jugador.position.z));

                if (audioFuente != null && clipQuemaAcido != null)
                {
                    audioFuente.pitch = Random.Range(0.94f, 1.06f);
                    audioFuente.PlayOneShot(clipQuemaAcido, 0.72f);
                }

                if (monsterAI != null)
                {
                    monsterAI.AplicarDanoPorAcido();
                }
            }
        }
    }

    private void EmitirAmbienteAcidoAlrededorJugador()
    {
        // 1. Burbujas brillantes saltando de la superficie ácida
        if (particulasBurbujas != null && Time.time >= proximaBurbuja)
        {
            proximaBurbuja = Time.time + 0.075f;
            for (int intento = 0; intento < 4; intento++)
            {
                Vector2 off = Random.insideUnitCircle * 13.5f;
                float px = jugador.position.x + off.x;
                float pz = jugador.position.z + off.y;
                if (!EstaEnZonaAcida(new Vector3(px, alturaAgua, pz))) continue;

                // Evitar emitir burbujas encima de la gran plataforma Cube (41)
                if (px >= -32.8f && px <= -20.5f && pz >= 10.5f && pz <= 32.9f) continue;

                ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(px, alturaAgua + 0.04f, pz),
                    velocity = new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(0.75f, 1.65f), Random.Range(-0.18f, 0.18f)),
                    startSize = Random.Range(0.055f, 0.14f),
                    startLifetime = Random.Range(0.55f, 1.15f),
                    startColor = Color.Lerp(
                        new Color(0.28f, 0.96f, 0.24f, 0.92f),
                        new Color(0.86f, 1.00f, 0.30f, 0.96f),
                        Random.value
                    )
                };
                particulasBurbujas.Emit(ep, 1);
                break;
            }
        }

        // 2. Nubes sutiles de vapor ácido elevándose sobre el líquido
        if (particulasVapor != null && Time.time >= proximoVapor)
        {
            proximoVapor = Time.time + 0.18f;
            for (int intento = 0; intento < 4; intento++)
            {
                Vector2 off = Random.insideUnitCircle * 15.0f;
                float px = jugador.position.x + off.x;
                float pz = jugador.position.z + off.y;
                if (!EstaEnZonaAcida(new Vector3(px, alturaAgua, pz))) continue;
                if (px >= -32.8f && px <= -20.5f && pz >= 10.5f && pz <= 32.9f) continue;

                ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(px, alturaAgua + 0.18f, pz),
                    velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.32f, 0.68f), Random.Range(-0.15f, 0.15f)),
                    startSize = Random.Range(1.1f, 2.2f),
                    startLifetime = Random.Range(2.4f, 4.0f),
                    startColor = new Color(0.42f, 0.96f, 0.26f, 0.16f)
                };
                particulasVapor.Emit(ep, 1);
                break;
            }
        }
    }

    private void DispararSalpicaduraAcida(Vector3 pos)
    {
        if (particulasSalpicadura == null) return;
        particulasSalpicadura.transform.position = pos;
        particulasSalpicadura.Emit(48);
    }

    // ==================== CONSTRUCCIÓN DE SUPERFICIE, LUCES Y PARTÍCULAS ====================

    private void ConstruirSuperficiesAcidas()
    {
        Shader shaderAcido = Resources.Load<Shader>("Shaders/AguaAcidaToxica");
        if (shaderAcido == null) shaderAcido = Shader.Find("SneakyRecycling/AguaAcidaToxica");

        if (shaderAcido != null)
        {
            matAcido = new Material(shaderAcido);
        }
        else
        {
            Shader fb = Shader.Find("Universal Render Pipeline/Unlit");
            if (fb == null) fb = Shader.Find("Sprites/Default");
            matAcido = new Material(fb);
            matAcido.color = new Color(0.24f, 0.88f, 0.18f, 0.92f);
        }

        float ySup = alturaAgua + 0.028f;
        CrearMallaSuperficie("SuperficieAcida_Oeste", SectoresAcido[0], ySup, 10, 42);
        CrearMallaSuperficie("SuperficieAcida_Noroeste", SectoresAcido[1], ySup, 4, 16);
        CrearMallaSuperficie("SuperficieAcida_Norte", SectoresAcido[2], ySup, 26, 6);
    }

    private void CrearMallaSuperficie(string nombre, RectZona r, float yPos, int segX, int segZ)
    {
        GameObject obj = new GameObject(nombre);
        obj.transform.SetParent(transform, false);
        obj.transform.position = new Vector3((r.minX + r.maxX) * 0.5f, yPos, (r.minZ + r.maxZ) * 0.5f);

        float ancho = r.maxX - r.minX;
        float largo = r.maxZ - r.minZ;

        Mesh mesh = new Mesh();
        mesh.name = nombre + "_Mesh";

        int vx = segX + 1;
        int vz = segZ + 1;
        Vector3[] verts = new Vector3[vx * vz];
        Vector2[] uvs = new Vector2[vx * vz];
        int[] tris = new int[segX * segZ * 6];

        for (int z = 0; z < vz; z++)
        {
            float tz = (float)z / segZ;
            for (int x = 0; x < vx; x++)
            {
                float tx = (float)x / segX;
                int idx = z * vx + x;
                verts[idx] = new Vector3((tx - 0.5f) * ancho, 0f, (tz - 0.5f) * largo);
                uvs[idx] = new Vector2(tx, tz);
            }
        }

        int ti = 0;
        for (int z = 0; z < segZ; z++)
        {
            for (int x = 0; x < segX; x++)
            {
                int bl = z * vx + x;
                int br = bl + 1;
                int tl = bl + vx;
                int tr = tl + 1;

                tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
            }
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        MeshFilter mf = obj.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matAcido;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    private void CrearLucesToxicas()
    {
        Vector3[] posiciones = new Vector3[]
        {
            new Vector3(-28.0f, alturaAgua + 0.75f, -26.0f),
            new Vector3(-28.0f, alturaAgua + 0.75f, -14.0f),
            new Vector3(-31.2f, alturaAgua + 0.75f,   0.0f),
            new Vector3(-10.0f, alturaAgua + 0.75f,  30.0f),
            new Vector3(  2.0f, alturaAgua + 0.75f,  30.0f),
            new Vector3( 12.5f, alturaAgua + 0.75f,  30.0f)
        };

        Color colAcido = new Color(0.32f, 1.00f, 0.24f, 1f);
        for (int i = 0; i < posiciones.Length; i++)
        {
            GameObject go = new GameObject("LuzAcida_" + (i + 1));
            go.transform.SetParent(transform, false);
            go.transform.position = posiciones[i];

            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colAcido;
            l.range = 10.5f;
            l.intensity = 1.75f;
            l.shadows = LightShadows.None;
        }
    }

    private void CrearParticulasAcido()
    {
        Shader shaderPart = Shader.Find("Sprites/Default");
        if (shaderPart == null) shaderPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        Material matChispa = new Material(shaderPart);
        matChispa.mainTexture = TrashItem.CrearTexturaChispa();

        if (texVapor == null) texVapor = CrearTexturaVaporSuave();
        Material matVapor = new Material(shaderPart);
        matVapor.mainTexture = texVapor;

        // 1. Burbujas brillantes ascendentes
        GameObject objBurb = new GameObject("ParticulasBurbujasAcido");
        objBurb.transform.SetParent(transform, false);
        particulasBurbujas = objBurb.AddComponent<ParticleSystem>();
        particulasBurbujas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mB = particulasBurbujas.main;
        mB.playOnAwake = false;
        mB.loop = false;
        mB.simulationSpace = ParticleSystemSimulationSpace.World;
        mB.gravityModifier = 0.35f;
        mB.maxParticles = 180;
        var eB = particulasBurbujas.emission;
        eB.enabled = false;
        var szB = particulasBurbujas.sizeOverLifetime;
        szB.enabled = true;
        AnimationCurve cB = new AnimationCurve();
        cB.AddKey(0f, 0.35f);
        cB.AddKey(0.6f, 1.0f);
        cB.AddKey(1f, 0.0f);
        szB.size = new ParticleSystem.MinMaxCurve(1f, cB);
        var rB = objBurb.GetComponent<ParticleSystemRenderer>();
        rB.renderMode = ParticleSystemRenderMode.Billboard;
        rB.material = matChispa;

        // 2. Vapor tóxico flotante
        GameObject objVap = new GameObject("ParticulasVaporAcido");
        objVap.transform.SetParent(transform, false);
        particulasVapor = objVap.AddComponent<ParticleSystem>();
        particulasVapor.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mV = particulasVapor.main;
        mV.playOnAwake = false;
        mV.loop = false;
        mV.simulationSpace = ParticleSystemSimulationSpace.World;
        mV.gravityModifier = 0f;
        mV.maxParticles = 120;
        var eV = particulasVapor.emission;
        eV.enabled = false;
        var colV = particulasVapor.colorOverLifetime;
        colV.enabled = true;
        Gradient gV = new Gradient();
        gV.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(0.38f, 0.98f, 0.25f), 0f),
                new GradientColorKey(new Color(0.75f, 1.00f, 0.35f), 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.25f),
                new GradientAlphaKey(0.60f, 0.72f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colV.color = gV;
        var rV = objVap.GetComponent<ParticleSystemRenderer>();
        rV.renderMode = ParticleSystemRenderMode.Billboard;
        rV.material = matVapor;

        // 3. Salpicadura intensa al caer al ácido
        GameObject objSalp = new GameObject("ParticulasSalpicaduraAcido");
        objSalp.transform.SetParent(transform, false);
        particulasSalpicadura = objSalp.AddComponent<ParticleSystem>();
        particulasSalpicadura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mS = particulasSalpicadura.main;
        mS.playOnAwake = false;
        mS.loop = false;
        mS.simulationSpace = ParticleSystemSimulationSpace.World;
        mS.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        mS.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
        mS.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
        mS.gravityModifier = 1.1f;
        mS.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.26f, 0.96f, 0.22f, 1f),
            new Color(0.88f, 1.00f, 0.30f, 1f)
        );
        mS.maxParticles = 120;
        var eS = particulasSalpicadura.emission;
        eS.enabled = false;
        var shS = particulasSalpicadura.shape;
        shS.enabled = true;
        shS.shapeType = ParticleSystemShapeType.Cone;
        shS.angle = 45f;
        shS.radius = 0.25f;
        shS.rotation = new Vector3(-90f, 0f, 0f);
        var rS = objSalp.GetComponent<ParticleSystemRenderer>();
        rS.renderMode = ParticleSystemRenderMode.Billboard;
        rS.material = matChispa;
    }

    private static Texture2D CrearTexturaVaporSuave()
    {
        const int res = 64;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = (res - 1) * 0.5f;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d * d, 3f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private static AudioClip SintetizarClipQuemaAcido()
    {
        int frec = 22050;
        float dur = 0.85f;
        int n = Mathf.FloorToInt(frec * dur);
        float[] data = new float[n];
        System.Random rng = new System.Random(1337);

        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / frec;
            float env = Mathf.Clamp01(t * 45f) * Mathf.Exp(-t * 3.1f);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.22f * (white - lp);
            float sizzle = (white - lp) * 0.72f; // chisporroteo químico agudo
            float burbuja = Mathf.Sin(2f * Mathf.PI * (145f + 75f * Mathf.Sin(t * 28f)) * t) * 0.28f;
            data[i] = Mathf.Clamp((sizzle + burbuja) * env * 0.95f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("AcidoSizzleSFX", n, 1, frec, false);
        clip.SetData(data, 0);
        return clip;
    }
}
