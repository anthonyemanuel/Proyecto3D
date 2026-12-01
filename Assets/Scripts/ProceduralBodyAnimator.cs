using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Anima proceduralmente todas las partes del cuerpo generadas por ProceduralBodyRig:
/// Idle con respiración/mirada orgánica, caminata, carrera, salto en el aire y persecución intensa.
/// </summary>
[RequireComponent(typeof(ProceduralBodyRig))]
public class ProceduralBodyAnimator : MonoBehaviour
{
    [Header("Control de Movimiento")]
    [Tooltip("Mantiene la animación de caminata activa aunque el objeto no tenga NavMeshAgent ni Rigidbody.")]
    public bool caminarEnElSitio = true;

    [Tooltip("Si existe NavMeshAgent, CharacterController o Rigidbody (en este objeto o su padre), adapta la animación a su velocidad real.")]
    public bool usarVelocidadRealSiExiste = true;

    [Tooltip("Velocidad de referencia para alcanzar la amplitud máxima de caminata.")]
    public float velocidadReferencia = 2.5f;

    [Range(0f, 2f)]
    [Tooltip("Multiplicador global de intensidad de la animación.")]
    public float intensidadGlobal = 1.0f;

    [Header("Respiración y Vida Orgánica (Idle)")]
    public float frecuenciaRespiracion = 1.6f;
    public float amplitudRespiracion = 2.2f;
    public float velocidadMiradaOrganica = 0.45f;

    private ProceduralBodyRig rig;
    private NavMeshAgent navAgent;
    private CharacterController charController;
    private Rigidbody rb;
    private MonsterAI monsterAI;
    private TrashItem trashItem;
    private Transform rootMovimiento;

    private Vector3 pelvisBaseLocalPos;
    private Vector3 ultimaPosRoot;
    private float velocidadSuavizada;
    private float walkPhase;
    private float breathPhase;
    private float noiseSeed;
    private float intensidadActual;
    private float airBlend;
    private float tiempoEnAire;
    private bool baseCapturada;

    private void Start()
    {
        rig = GetComponent<ProceduralBodyRig>();
        navAgent = GetComponentInParent<NavMeshAgent>();
        charController = GetComponentInParent<CharacterController>();
        rb = GetComponentInParent<Rigidbody>();
        monsterAI = GetComponentInParent<MonsterAI>();
        trashItem = GetComponentInParent<TrashItem>();

        if (charController != null) rootMovimiento = charController.transform;
        else if (navAgent != null) rootMovimiento = navAgent.transform;
        else if (rb != null) rootMovimiento = rb.transform;
        else if (trashItem != null) rootMovimiento = trashItem.transform;
        else rootMovimiento = transform.parent != null ? transform.parent : transform;

        ultimaPosRoot = rootMovimiento.position;

        // Desfase único por instancia para evitar que todos caminen sincronizados como robots
        float seed = Mathf.Abs(GetInstanceID() * 0.137f + transform.position.x * 0.71f + transform.position.z * 0.37f);
        walkPhase = seed % (Mathf.PI * 2f);
        breathPhase = (seed * 1.7f) % (Mathf.PI * 2f);
        noiseSeed = seed % 100f;

        CapturarPosesBase();
    }

    private void CapturarPosesBase()
    {
        if (rig != null && rig.rigPelvis != null)
        {
            pelvisBaseLocalPos = rig.rigPelvis.localPosition;
            baseCapturada = true;
        }
    }

    private void LateUpdate()
    {
        if (rig == null || !rig.estaInicializado || rig.perfil == null) return;
        if (!baseCapturada) CapturarPosesBase();

        ProceduralRigProfile p = rig.perfil;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool enFuriaMonstruo = monsterAI != null && (monsterAI.EstaPersiguiendo || monsterAI.EnSecuenciaAtrapar);
        bool enMano = trashItem != null && rb != null && rb.isKinematic;
        bool enAire = DetectarEnAire(dt);

        float factorObjetivo = CalcularFactorMovimiento(dt, enFuriaMonstruo, enMano);
        float factorSuave = enAire ? factorObjetivo * 0.25f : factorObjetivo;
        intensidadActual = Mathf.Lerp(intensidadActual, factorSuave * intensidadGlobal, 1f - Mathf.Exp(-10f * dt));
        airBlend = Mathf.Lerp(airBlend, enAire ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));

        // Modulación orgánica sutil para que el ritmo nunca sea completamente mecánico
        float microVar = 0.94f + 0.12f * Mathf.PerlinNoise(noiseSeed, Time.time * 0.35f);
        float escalaFreq = Mathf.Lerp(0.45f, 1.32f, Mathf.Clamp(intensidadActual, 0f, 1.4f)) * (enMano ? 1.35f : 1.0f);
        float freqActual = p.frecuenciaCaminata * escalaFreq * microVar;

        walkPhase += dt * freqActual;
        breathPhase += dt * ((enFuriaMonstruo || enMano) ? frecuenciaRespiracion * 1.6f : frecuenciaRespiracion);

        AplicarAnimacionCuerpo(p, intensidadActual, airBlend, enFuriaMonstruo, enMano);
    }

    private bool DetectarEnAire(float dt)
    {
        if (charController == null || !charController.enabled)
        {
            tiempoEnAire = 0f;
            return false;
        }

        if (!charController.isGrounded)
        {
            tiempoEnAire += dt;
            return tiempoEnAire > 0.08f;
        }

        tiempoEnAire = 0f;
        return false;
    }

    private float CalcularFactorMovimiento(float dt, bool enFuriaMonstruo, bool enMano)
    {
        Vector3 posActual = rootMovimiento != null ? rootMovimiento.position : transform.position;
        Vector3 delta = posActual - ultimaPosRoot;
        ultimaPosRoot = posActual;
        delta.y = 0f;
        float velXZ = dt > 1e-5f ? delta.magnitude / dt : 0f;

        if (enMano)
        {
            return 1.15f; // Pataleo y forcejeo juguetón al ser levantado por el jugador
        }

        if (usarVelocidadRealSiExiste)
        {
            if (charController != null && charController.enabled)
            {
                float inX = Mathf.Abs(Input.GetAxisRaw("Horizontal"));
                float inZ = Mathf.Abs(Input.GetAxisRaw("Vertical"));
                // Evita animar caminata si el jugador está quieto sobre una plataforma móvil
                float velJugador = (inX <= 0.05f && inZ <= 0.05f) ? 0f : velXZ;
                velocidadSuavizada = Mathf.Lerp(velocidadSuavizada, velJugador, 1f - Mathf.Exp(-14f * dt));
                return Mathf.Clamp(velocidadSuavizada / Mathf.Max(0.1f, velocidadReferencia), 0f, 1.38f);
            }

            if (navAgent != null && navAgent.enabled)
            {
                float speed = Mathf.Max(navAgent.velocity.magnitude, velXZ);
                float maxFactor = enFuriaMonstruo ? 1.35f : 1.0f;
                return Mathf.Clamp(speed / Mathf.Max(0.1f, velocidadReferencia), 0f, maxFactor);
            }

            if (rb != null && !rb.isKinematic)
            {
                Vector3 vel = rb.linearVelocity;
                vel.y = 0f;
                float speed = Mathf.Max(vel.magnitude, velXZ);
                velocidadSuavizada = Mathf.Lerp(velocidadSuavizada, speed, 1f - Mathf.Exp(-14f * dt));
                return Mathf.Clamp(velocidadSuavizada / Mathf.Max(0.1f, velocidadReferencia), 0f, 1.35f);
            }
        }

        return caminarEnElSitio ? 1.0f : 0.0f;
    }

    private void AplicarAnimacionCuerpo(ProceduralRigProfile p, float walkAmp, float jumpBlend, bool enFuriaMonstruo, bool enMano)
    {
        float groundMask = 1f - jumpBlend;
        float w = walkAmp * groundMask;

        float sinP = Mathf.Sin(walkPhase);
        float cosP = Mathf.Cos(walkPhase);
        float doubleBob = -Mathf.Cos(walkPhase * 2f); // Rebote vertical doble por cada ciclo completo
        float breath = Mathf.Sin(breathPhase);

        // Desfase secundario para brazos (follow-through natural)
        float armSwing = Mathf.Sin(walkPhase - 0.28f);
        float armTwist = Mathf.Cos(walkPhase - 0.45f);

        float meshH = rig.meshBounds.size.y;
        float meshW = rig.meshBounds.size.x;
        float furiaMult = enFuriaMonstruo ? 1.28f : 1.0f;
        float offsetHandMult = enMano ? 0.45f : 1.0f;

        // 1. PELVIS / CUERPO COMPLETO: rebote vertical, vaivén lateral e inclinación de cadera
        if (rig.rigPelvis != null)
        {
            float bobY = (doubleBob * p.amplitudReboteY * w * offsetHandMult + breath * 0.0045f + jumpBlend * 0.04f) * meshH;
            float swayX = sinP * p.amplitudBalanceoX * w * offsetHandMult * meshW;
            rig.rigPelvis.localPosition = pelvisBaseLocalPos + new Vector3(swayX, bobY, 0f);

            float hipRollZ = cosP * p.inclinacionCadera * w;
            float hipYawY = sinP * (p.inclinacionCadera * 0.85f) * w;
            rig.rigPelvis.localRotation = Quaternion.Euler(jumpBlend * -4f, hipYawY, hipRollZ);
        }

        // 2. TORSO / PECHO: contra-rotación respecto a la cadera + respiración + inclinación al caminar/correr/saltar
        if (rig.rigTorso != null)
        {
            float torsoPitchX = p.inclinacionAdelanteTorso * w * furiaMult + breath * amplitudRespiracion + jumpBlend * 9f;
            float torsoCounterYawY = -sinP * p.torsionTorso * w;
            float torsoCounterRollZ = -cosP * (p.inclinacionCadera * 0.45f) * w;
            rig.rigTorso.localRotation = Quaternion.Euler(torsoPitchX, torsoCounterYawY, torsoCounterRollZ);
        }

        // 3. CABEZA: estabilización de zancada + mirada orgánica con ruido Perlin
        if (rig.rigHead != null)
        {
            float tNoise = Time.time * (enFuriaMonstruo ? velocidadMiradaOrganica * 1.8f : velocidadMiradaOrganica);
            float lookYaw = (Mathf.PerlinNoise(noiseSeed + 11f, tNoise) - 0.5f) * 2f * p.movimientoCabeza * 1.4f;
            float lookPitch = (Mathf.PerlinNoise(noiseSeed + 23f, tNoise * 0.8f) - 0.5f) * 2f * p.movimientoCabeza * 0.8f;
            float headNod = doubleBob * (p.movimientoCabeza * 0.45f) * w - breath * (amplitudRespiracion * 0.5f) - jumpBlend * 6f;
            float headTilt = sinP * (p.movimientoCabeza * 0.3f) * w;

            rig.rigHead.localRotation = Quaternion.Euler(headNod + lookPitch, lookYaw, headTilt);
        }

        // 4. BRAZOS: balanceo pendular opuesto a las piernas en tierra + equilibrio abierto en salto
        if (rig.rigArmL != null)
        {
            float swingWalk = armSwing * p.balanceoBrazosX * w + p.offsetBrazoIzqX + breath * 1.4f;
            float swingX = Mathf.Lerp(swingWalk, -22f, jumpBlend);
            float flareZ = Mathf.Lerp(p.aperturaBrazosZ + Mathf.Abs(armSwing) * (p.aperturaBrazosZ * 0.35f) * w, p.aperturaBrazosZ + 18f, jumpBlend);
            float twistY = armTwist * 7.5f * w;
            rig.rigArmL.localRotation = Quaternion.Euler(swingX, twistY, flareZ);
        }

        if (rig.rigArmR != null)
        {
            float swingWalk = -armSwing * p.balanceoBrazosX * w + p.offsetBrazoDerX + breath * 1.4f;
            float swingX = Mathf.Lerp(swingWalk, 14f, jumpBlend);
            float flareZ = -Mathf.Lerp(p.aperturaBrazosZ + Mathf.Abs(armSwing) * (p.aperturaBrazosZ * 0.35f) * w, p.aperturaBrazosZ + 18f, jumpBlend);
            float twistY = -armTwist * 7.5f * w;
            rig.rigArmR.localRotation = Quaternion.Euler(swingX, twistY, flareZ);
        }

        // 5. PIERNAS: zancada alterna en tierra + postura dinámica recogida en salto
        if (rig.rigLegL != null)
        {
            float strideX = Mathf.Lerp(-sinP * p.zancadaPiernasX * w, -24f, jumpBlend);
            float stepRollZ = Mathf.Max(0f, cosP) * 4.0f * w;
            rig.rigLegL.localRotation = Quaternion.Euler(strideX, 0f, stepRollZ);
        }

        if (rig.rigLegR != null)
        {
            float strideX = Mathf.Lerp(sinP * p.zancadaPiernasX * w, 18f, jumpBlend);
            float stepRollZ = -Mathf.Max(0f, -cosP) * 4.0f * w;
            rig.rigLegR.localRotation = Quaternion.Euler(strideX, 0f, stepRollZ);
        }

        // 6. ALAS Y COLA (para Monstruo cuadrúpedo)
        if (p.usarAlasYCola)
        {
            float wingBase = Mathf.Max(0.28f, w) * furiaMult;
            float wingFlap = Mathf.Sin(walkPhase - 0.5f) * p.amplitudAlasYCola * wingBase + breath * 3.5f;
            if (rig.rigWingL != null)
            {
                rig.rigWingL.localRotation = Quaternion.Euler(wingFlap * 0.35f, 0f, wingFlap);
            }
            if (rig.rigWingR != null)
            {
                rig.rigWingR.localRotation = Quaternion.Euler(wingFlap * 0.35f, 0f, -wingFlap);
            }
            if (rig.rigTail != null)
            {
                float tailBase = Mathf.Max(0.35f, w) * furiaMult;
                float tailYaw = Mathf.Sin(walkPhase - 0.9f) * (p.amplitudAlasYCola * 1.15f) * tailBase;
                float tailPitch = Mathf.Cos(walkPhase * 2f - 0.6f) * (p.amplitudAlasYCola * 0.35f) * furiaMult;
                rig.rigTail.localRotation = Quaternion.Euler(tailPitch, tailYaw, 0f);
            }
        }
    }
}
