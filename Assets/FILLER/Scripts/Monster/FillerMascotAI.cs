#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Filler.Audio;
using Filler.Core;
using Filler.Gameplay;
using Filler.Network;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Monster
{
    /// <summary>
    /// FILLER - Lemur Land's broken mascot. Still smiling.
    ///
    /// Runs on the master client. It finds you three ways:
    ///  - HEARS your voice chat (louder = from further away)
    ///  - HEARS your movement (slamming walls, fixing fuses)
    ///  - SEES your flashlight (and you, if you're close and in front of it)
    ///
    /// Everyone else just sees its synced position. A detuned music box plays from it so you can hear it coming.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class FillerMascotAI : MonoBehaviourPun, IPunObservable
    {
        public enum State : byte { Dormant, Wander, Investigate, Chase, Cooldown }

        [Header("Speeds (m/s) - players top out around 6.5")]
        public float wanderSpeed = 2.2f;
        public float investigateSpeed = 3.6f;
        public float chaseSpeed = 5.6f;
        [Tooltip("Speed multiplier when the host turns on Lantern Night Light.")]
        public float lanternSpeedMultiplier = 0.6f;

        [Header("Senses")]
        public Transform eyes;
        public float closeSightRange = 6f;
        public float flashlightSightRange = 30f;
        public float sightAngle = 120f;
        public float loseTargetAfter = 4f;
        public float catchDistance = 1.1f;
        public LayerMask sightBlockers = Layers.ClimbMask;

        [Header("Wander")]
        public Transform[] wanderPoints;

        [Header("Audio")]
        public AudioSource musicBox;
        public AudioSource stingSource;

        public State Current { get; private set; } = State.Dormant;
        public bool Active { get; set; }

        NavMeshAgent agent;
        Vector3 investigateTarget;
        float investigateLoudness;
        NetworkPlayer chaseTarget;
        float lastSeenTime, stateTimer;
        Vector3 netPos, spawnPos;
        Quaternion netRot, spawnRot;
        float growlCooldown;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            spawnPos = netPos = transform.position;
            spawnRot = netRot = transform.rotation;
        }

        void OnEnable() => NoiseSystem.Heard += OnHeard;
        void OnDisable() => NoiseSystem.Heard -= OnHeard;

        void Start()
        {
            if (musicBox)
            {
                musicBox.clip = ProceduralAudio.MusicBox();
                musicBox.loop = true;
                musicBox.spatialBlend = 1f;
                musicBox.rolloffMode = AudioRolloffMode.Linear;
                musicBox.maxDistance = 28f;
                musicBox.Play();
            }
        }

        bool IsSim => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        float SpeedScale => LanternMode.RoomLantern ? lanternSpeedMultiplier : 1f;

        // ---------------- master: brain ----------------

        void Update()
        {
            agent.enabled = IsSim;
            if (!IsSim)
            {
                float t = 1f - Mathf.Exp(-12f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, netPos, t);
                transform.rotation = Quaternion.Slerp(transform.rotation, netRot, t);
                UpdateAudio();
                return;
            }

            if (!Active)
            {
                if (Current != State.Dormant) GoDormant();
                UpdateAudio();
                return;
            }
            if (!agent.isOnNavMesh) { UpdateAudio(); return; }
            if (Current == State.Dormant) SetState(State.Wander);

            stateTimer += Time.deltaTime;
            Look();

            switch (Current)
            {
                case State.Wander:
                    agent.speed = wanderSpeed * SpeedScale;
                    if (!agent.hasPath || agent.remainingDistance < 1f) PickWanderPoint();
                    break;

                case State.Investigate:
                    agent.speed = investigateSpeed * SpeedScale;
                    agent.SetDestination(investigateTarget);
                    if (agent.remainingDistance < 1.2f && !agent.pathPending)
                    {
                        if (stateTimer > 0.5f) { investigateLoudness = 0f; SetState(State.Wander); }
                    }
                    if (stateTimer > 15f) SetState(State.Wander);
                    break;

                case State.Chase:
                    agent.speed = chaseSpeed * SpeedScale;
                    if (!chaseTarget || !chaseTarget.CanBeHunted) { SetState(State.Wander); break; }
                    agent.SetDestination(chaseTarget.head.position);
                    if (chaseTarget.DistanceTo(eyes.position) < catchDistance + 0.6f || Flat(chaseTarget.head.position) < catchDistance)
                        Catch(chaseTarget);
                    else if (Time.time - lastSeenTime > loseTargetAfter)
                    {
                        investigateTarget = chaseTarget.head.position;
                        chaseTarget = null;
                        SetState(State.Investigate);
                    }
                    break;

                case State.Cooldown:
                    agent.speed = 0f;
                    if (stateTimer > 3f) SetState(State.Wander);
                    break;
            }

            // anyone who wanders right into it gets caught
            if (Current != State.Cooldown)
                foreach (var p in NetworkPlayer.All)
                    if (p.CanBeHunted && Flat(p.head.position) < catchDistance && Mathf.Abs(p.head.position.y - eyes.position.y) < 2f)
                    { Catch(p); break; }

            UpdateAudio();
        }

        float Flat(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        void Look()
        {
            if (!eyes || Current == State.Cooldown) return;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p.CanBeHunted) continue;
                Vector3 target = p.head.position;
                Vector3 to = target - eyes.position;
                float dist = to.magnitude;
                float angle = Vector3.Angle(eyes.forward, to);

                bool seen = false;
                // you, up close, in front of it
                if (dist < closeSightRange && angle < sightAngle * 0.5f && Clear(target)) seen = true;
                // your flashlight, from far away
                if (!seen && p.LightOn && dist < flashlightSightRange)
                {
                    Vector3 lightPos = p.rightHand.position;
                    float lightAngle = Vector3.Angle(eyes.forward, lightPos - eyes.position);
                    // it notices a light pointed roughly at it from anywhere, or any light in its field of view
                    bool pointedAtIt = Vector3.Angle(p.rightHand.forward, eyes.position - lightPos) < 25f;
                    if ((lightAngle < sightAngle * 0.5f || pointedAtIt) && Clear(lightPos)) seen = true;
                }

                if (!seen) continue;
                lastSeenTime = Time.time;
                if (Current != State.Chase || chaseTarget == null ||
                    Vector3.Distance(eyes.position, chaseTarget.head.position) > dist + 2f)
                {
                    if (Current != State.Chase) Growl();
                    chaseTarget = p;
                    SetState(State.Chase);
                }
            }
        }

        bool Clear(Vector3 target)
        {
            Vector3 to = target - eyes.position;
            return !Physics.Raycast(eyes.position, to.normalized, to.magnitude - 0.3f, sightBlockers, QueryTriggerInteraction.Ignore);
        }

        void OnHeard(Noise n)
        {
            if (!IsSim || !Active || Current == State.Chase || Current == State.Cooldown) return;
            var who = NetworkPlayer.Find(n.actor);
            if (who && !who.CanBeHunted) return; // spectators can talk freely
            float dist = Vector3.Distance(transform.position, n.position);
            if (dist > n.radius) return;
            float loudness = n.radius - dist;
            if (Current == State.Investigate && loudness < investigateLoudness) return;
            investigateLoudness = loudness;
            investigateTarget = n.position;
            if (Current != State.Investigate) SetState(State.Investigate);
            else stateTimer = 0f;
        }

        void PickWanderPoint()
        {
            Vector3 dest;
            if (wanderPoints != null && wanderPoints.Length > 0)
                dest = wanderPoints[Random.Range(0, wanderPoints.Length)].position;
            else
                dest = transform.position + Random.insideUnitSphere * 15f;
            if (NavMesh.SamplePosition(dest, out var hit, 6f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        void Catch(NetworkPlayer p)
        {
            if (!p || p.Owner == null) return;
            p.Owner.SetCustomProperties(new Hashtable { { Props.Caught, true } });
            photonView.RPC(nameof(RpcJumpscare), p.Owner);
            chaseTarget = null;
            SetState(State.Cooldown);
        }

        [PunRPC]
        void RpcJumpscare()
        {
            if (Jumpscare.Instance) Jumpscare.Instance.Play();
        }

        void Growl()
        {
            if (growlCooldown > Time.time) return;
            growlCooldown = Time.time + 6f;
            photonView.RPC(nameof(RpcGrowl), RpcTarget.All);
        }

        [PunRPC]
        void RpcGrowl()
        {
            if (stingSource && !LanternMode.Active) stingSource.PlayOneShot(ProceduralAudio.Stinger(), 0.5f);
        }

        void SetState(State s)
        {
            Current = s;
            stateTimer = 0f;
        }

        void GoDormant()
        {
            SetState(State.Dormant);
            chaseTarget = null;
            if (agent.isOnNavMesh) agent.Warp(spawnPos);
            transform.rotation = spawnRot;
        }

        /// <summary>Master: put it back in its closet for the next round.</summary>
        public void ResetToSpawn() => GoDormant();

        void UpdateAudio()
        {
            if (!musicBox) return;
            bool hunting = Current == State.Chase;
            float targetPitch = hunting ? 1.25f : (Current == State.Dormant ? 0.8f : 1f);
            musicBox.pitch = Mathf.MoveTowards(musicBox.pitch, targetPitch, Time.deltaTime);
            float vol = Current == State.Dormant ? 0f : (hunting ? 1f : 0.7f);
            if (LanternMode.Active) vol *= 0.5f;
            musicBox.volume = Mathf.MoveTowards(musicBox.volume, vol, Time.deltaTime);
        }

        public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
        {
            if (stream.IsWriting)
            {
                stream.SendNext(transform.position);
                stream.SendNext(transform.rotation);
                stream.SendNext((byte)Current);
            }
            else
            {
                netPos = (Vector3)stream.ReceiveNext();
                netRot = (Quaternion)stream.ReceiveNext();
                Current = (State)(byte)stream.ReceiveNext();
            }
        }
    }
}
#endif
