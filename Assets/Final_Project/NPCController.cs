// Simpan dengan nama: NPCController.cs
using UnityEngine;
using UnityEngine.AI;

public class NPCController : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public NavMeshAgent agent;
    public Renderer indicatorRenderer;   // untuk visualisasi warna

    [Header("Colors")]
    public Color idleColor = Color.white;
    public Color patrolColor = Color.green;
    public Color chaseColor = new Color(1f, 0.5f, 0f); // Oranye
    public Color attackColor = Color.red;
    public Color ignoreColor = Color.magenta;

    [Header("Distances")]
    public float viewDistance = 10f;
    public float attackDistance = 2f;
    public float ignoreTime = 2f;

    [Header("Patrol")]
    public Transform[] patrolPoints;
    private int currentPatrolIndex = 0;

    [Header("Probabilities (0-1)")]
    [Range(0, 1)] public float Ignorechance = 0.3f;

    [Header("Debug Info")]
    public NPCState currentState = NPCState.Idle;
    public NPCState desiredState = NPCState.Idle;

    [Header("Timers")]
    public float idleAtPatrolPointTime = 2f;
    private float idleTimer = 0f;
    private float ignoreTimer = 0f;

    // Behaviour Tree root
    private BTNode behaviourTreeRoot;

    private void Start()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();

        BuildBehaviourTree();

        // Init State
        currentState = (patrolPoints != null && patrolPoints.Length > 0) ? NPCState.Patrol : NPCState.Idle;
        desiredState = currentState;
        ChangeState(currentState);
    }

    private void Update()
    {
        if (player == null) return;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);
        bool canSeePlayer = distanceToPlayer <= viewDistance; 

        // 1. REFLEX AGENT (Prioritas Tertinggi)
        if (ReflexCheck(distanceToPlayer))
        {
            HandleState(Time.deltaTime, distanceToPlayer, canSeePlayer);
            return;
        }

        // 2. BEHAVIOUR TREE (Logic penentu keputusan)
        if (behaviourTreeRoot != null)
        {
            behaviourTreeRoot.Evaluate();
        }

        // 3. TRANSISI FSM
        if (currentState != desiredState)
        {
            ChangeState(desiredState);
        }

        // 4. JALANKAN STATE SAAT INI
        HandleState(Time.deltaTime, distanceToPlayer, canSeePlayer);
    }

    // ---------------- LOGIC UTAMA ----------------

    private void BuildBehaviourTree()
    {
        // Node 1: Cek apakah melihat player (sama seperti sebelumnya)
        ConditionNode canSeePlayerNode = new ConditionNode(() =>
        {
            float dist = Vector3.Distance(transform.position, player.position);
            if (dist > viewDistance) return false;

            // Hanya bereaksi jika NPC sedang Idle atau Patrol
            return currentState == NPCState.Idle || currentState == NPCState.Patrol;
        });

        // Node 2: Tentukan reaksi (Chase atau Ignore)
        ActionNode decideOnSeePlayer = new ActionNode(() =>
        {
            DecideReactionOnSeePlayer();
            return BTState.Success;
        });

        // Node 3: Default Behaviour (FIX DISINI)
        ActionNode defaultBehaviour = new ActionNode(() =>
        {
            // 1. Jika sedang sibuk (Chase/Attack/Ignore), jangan ganggu.
            if (currentState == NPCState.Chase || 
                currentState == NPCState.Attack || 
                currentState == NPCState.Ignore)
            {
                return BTState.Success;
            }

            // 2. FIX BARU: Jika NPC sudah berada di state Idle atau Patrol,
            // JANGAN ubah desiredState lagi. Biarkan method HandlePatrol & HandleIdleAtPatrol
            // yang mengatur kapan harus berhenti dan kapan harus jalan.
            if (currentState == NPCState.Idle || currentState == NPCState.Patrol)
            {
                return BTState.Success; 
            }

            // 3. Fallback: Hanya jalankan ini jika NPC baru spawn atau selesai dari state lain (misal habis Chase)
            // dan perlu dikembalikan ke rutinitas normal.
            if (patrolPoints != null && patrolPoints.Length > 0)
                desiredState = NPCState.Patrol;
            else
                desiredState = NPCState.Idle;

            return BTState.Success;
        });

        behaviourTreeRoot = new SelectorNode(
            new SequenceNode(canSeePlayerNode, decideOnSeePlayer),
            defaultBehaviour
        );
    }

    public void DecideReactionOnSeePlayer()
    {
        float r = Random.value;
        if (r < Ignorechance)
        {
            desiredState = NPCState.Ignore; // Cuek
        }
        else
        {
            desiredState = NPCState.Chase; // Kejar
        }
    }

    // ---------------- STATE MACHINE HANDLER ----------------

    private void ChangeState(NPCState newState)
    {
        // Exit Logic
        if (currentState == NPCState.Ignore)
        {
            ignoreTimer = 0f;
            SetIndicatorBlink(false);
        }
        if (currentState == NPCState.Attack)
        {
            SetIndicatorBlink(false);
        }

        currentState = newState;

        // Enter Logic
        switch (currentState)
        {
            case NPCState.Idle:
                agent.isStopped = true;
                idleTimer = 0f;
                SetColor(idleColor);
                break;

            case NPCState.Patrol:
                agent.isStopped = false;
                SetColor(patrolColor);
                // Hanya cari point baru jika belum punya path
                if (!agent.hasPath) ChooseRandomPatrolPointAndMove();
                break;

            case NPCState.Chase:
                agent.isStopped = false;
                SetColor(chaseColor);
                break;

            case NPCState.Attack:
                agent.isStopped = true;
                SetColor(attackColor);
                SetIndicatorBlink(true);
                break;

            case NPCState.Ignore:
                agent.isStopped = false;
                ignoreTimer = 0f;
                SetColor(ignoreColor); // Beri warna beda biar tau lagi mode ignore
                break;
        }
    }

    private void HandleState(float deltaTime, float distanceToPlayer, bool canSeePlayer)
    {
        switch (currentState)
        {
            case NPCState.Idle:
                HandleIdleAtPatrol(deltaTime);
                break;

            case NPCState.Patrol:
                HandlePatrol();
                break;

            case NPCState.Chase:
                HandleChase();
                // Transisi ke Attack
                if (distanceToPlayer <= attackDistance)
                    desiredState = NPCState.Attack;
                break;

            case NPCState.Attack:
                HandleAttack();
                // Kalau player lari, balik Chase
                if (!canSeePlayer || distanceToPlayer > attackDistance * 1.5f)
                    desiredState = NPCState.Chase;
                break;

            case NPCState.Ignore:
                HandleIgnore(deltaTime);
                break;
        }
    }

    // ---------------- ACTION METHODS ----------------

    private void HandlePatrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;

        // Cek sudah sampai belum
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            desiredState = NPCState.Idle; // Sampai di titik -> Idle sebentar
        }
    }

    private void HandleIdleAtPatrol(float deltaTime)
    {
        idleTimer += deltaTime;
        if (idleTimer >= idleAtPatrolPointTime)
        {
            // Selesai nunggu, cari titik baru
            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                ChooseRandomPatrolPointAndMove(); // Pilih titik baru dulu
                desiredState = NPCState.Patrol;   // Baru ganti state
            }
        }
    }

    private void ChooseRandomPatrolPointAndMove()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        currentPatrolIndex = Random.Range(0, patrolPoints.Length);
        agent.SetDestination(patrolPoints[currentPatrolIndex].position);
    }

    private void HandleChase()
    {
        agent.destination = player.position;

        // FIX: Kalau player terlalu jauh, berhenti mengejar
        if (Vector3.Distance(transform.position, player.position) > viewDistance * 1.5f)
        {
            desiredState = NPCState.Patrol;
        }
    }

    private void HandleIgnore(float deltaTime)
    {
        // FIX: Saat ignore, NPC harus tetap jalan patroli (pura-pura sibuk)
        // Kita panggil logika patrol di sini tapi tanpa mengubah state ke Idle/Patrol dulu
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
             ChooseRandomPatrolPointAndMove();
        }

        ignoreTimer += deltaTime;
        if (ignoreTimer >= ignoreTime)
        {
            // Selesai cuek, kembali normal
            desiredState = (patrolPoints != null && patrolPoints.Length > 0) ? NPCState.Patrol : NPCState.Idle;
        }
    }

    private void HandleAttack()
    {
        // Face player
        Vector3 dir = (player.position - transform.position);
        dir.y = 0;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion lookRot = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.deltaTime * 10f);
        }
        // Logic damage disini...
    }

    private bool ReflexCheck(float distanceToPlayer)
    {
        // Kalau SANGAT dekat, langsung serang (override BT)
        if (distanceToPlayer <= attackDistance * 0.7f)
        {
            if (currentState != NPCState.Attack)
            {
                desiredState = NPCState.Attack;
                ChangeState(NPCState.Attack);
            }
            return true;
        }
        return false;
    }

    // ---------------- VISUALS ----------------

    private void SetColor(Color c)
    {
        if (indicatorRenderer != null)
        {
            indicatorRenderer.material.color = c;
            indicatorRenderer.material.SetColor("_EmissionColor", c);
        }
    }

    private void SetIndicatorBlink(bool active)
    {
        if (indicatorRenderer != null)
        {
            if (active) indicatorRenderer.material.EnableKeyword("_EMISSION");
            else indicatorRenderer.material.DisableKeyword("_EMISSION");
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, viewDistance);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackDistance);
    }
}