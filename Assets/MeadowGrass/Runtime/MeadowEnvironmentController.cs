using UnityEngine;
#if VRC_SDK_VRCSDK3
using UdonSharp;
using VRC.SDKBase;
using VRC.SDK3.Rendering;
#endif

namespace MeadowGrass
{
    // One controller owns up to 16 world-wide actor + wake slots and Top-8 streaming scene gust zones.
    // No planting data is modified.
#if VRC_SDK_VRCSDK3
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class MeadowEnvironmentController : UdonSharpBehaviour
#else
    public class MeadowEnvironmentController : MonoBehaviour
#endif
    {
        [Tooltip("Enable or disable player-grass bending interaction across all active actor slots.")]
        public bool interactionEnabled = true;
        [Tooltip("VRChat uses the local player's feet for slot 0. Standalone uses primaryActor.")]
        public bool followLocalPlayer = true;
        [Tooltip("Automatically assign unassigned actor slots to the nearest remote VRChat players (up to 15 remote + 1 local = 16).")]
        public bool trackNearbyPlayers = true;
        [Tooltip("Maximum simultaneous actor interaction slots (4..16). Unused 4-slot groups are skipped on GPU via UNITY_BRANCH.")]
        [Range(4, 16)] public int maxInteractionSlots = 16;
        [Tooltip("Force all Meadow materials in the world to hide geometric grass in VRChat mirrors.")]
        public bool cullInMirrors;
        public Transform primaryActor;
        public Transform actor1, actor2, actor3;
        [Tooltip("Optional manual transforms for slots 4..15 (up to 12 extra actors/props/NPCs).")]
        public Transform[] extraActors;
        [Range(0.1f, 5)] public float radius = 0.9f;
        [Range(4f, 64f)] public float remotePlayerRange = 28f;
        [Tooltip("Body center smoothing time (0 = instant zero-lag contact for fast movement).")]
        [Range(0f, 1f)] public float responseTime = 0f;
        [Tooltip("Trailing grass recovery wake behind moving actors (seconds, 0 = off).")]
        [Range(0f, 1.5f)] public float wakeTrailTime = 0.28f;
        [Tooltip("Update rate cap (0 = every frame in LateUpdate for zero stutter on 90/120Hz PCVR).")]
        [Range(0f, 120f)] public float updatesPerSecond = 0f;
        [Range(0, 2)] public int startingQuality = 2;

        [Header("Unlimited Scene Gust Zones (Top-8 Nearest Streaming)")]
        [Tooltip("Automatically collect all MeadowGustZone objects in the scene during editing/saving.")]
        public bool autoCollectSceneGustZones = true;
        public Transform[] gustZoneTransforms;
        [Tooltip("Per-zone (radius, strength, swirl, pulseSpeed). Auto-populated from MeadowGustZone components.")]
        public Vector4[] gustZoneParams;
        [Tooltip("Per-zone (dirX, dirZ, pulseAmount, useTransformForward). Auto-populated from MeadowGustZone components.")]
        public Vector4[] gustZoneExtra;

        private const int OwnerNone = 0;
        private const int OwnerLocal = 1;
        private const int OwnerTransform = 2;
        private const int OwnerRemote = 3;
        private const int MaxActors = 16;
        private const int MaxRemoteSlots = 15;
        private const int MaxActiveGusts = 8;

        private int[] actorIds, wakeIds;
        private int actorCountId, qualityId, mirrorCullId, gustCountId;
        private int[] gustRegionIds, gustFlowIds, gustPulseIds;
        private Vector4[] actorStates, wakeStates, targetStates;
        private Vector4[] writtenActors, writtenWakes;
        private Vector4[] writtenGustRegions, writtenGustFlows, writtenGustPulses;
        private float writtenActorCount, writtenGustCount, writtenMirrorCull;
        private bool interactionGlobalsReady, gustGlobalsReady, mirrorCullReady;
        private int[] targetOwnerKinds, targetOwnerPlayerIds;
        private Transform[] targetOwnerTransforms;
        private bool[] slotManualMask;
        private float nextUpdate, lastUpdate, nextGustScan;
        private bool initialized, propertyIdsReady, hasLateUpdateRun;

        private int[] topGustIndices;
        private float[] topGustScores;
        private int activeGustCount;

        private int[] prevOwnerKind;
        private Transform[] prevOwnerTransform;
        private int[] prevOwnerPlayerId;
        private int[] assignedSlotIds;
        private Vector3[] assignedSlotPositions;
        private bool[] candidateUsed;
#if VRC_SDK_VRCSDK3
        private VRCPlayerApi[] playersBuffer;
        private VRCPlayerApi[] assignedSlotPlayers;
        private int[] scanCandidateIds;
        private Vector3[] scanCandidatePositions;
        private VRCPlayerApi[] scanCandidatePlayers;
        private float[] scanCandidateDistSq;
        private int scanCandidateCount;
        private int lastFreeSlots = -1;
        private float nextPlayerScan;
#endif

        private void Start()
        {
            hasLateUpdateRun = false;
            interactionGlobalsReady = false;
            gustGlobalsReady = false;
            mirrorCullReady = false;
            Initialize();
            SetQuality(startingQuality);
            float mc = cullInMirrors ? 1f : 0f;
            WriteFloat(mirrorCullId, mc);
            writtenMirrorCull = mc;
            mirrorCullReady = true;
            if (!interactionEnabled) ClearInteractionState();
            nextGustScan = 0f;
            UpdateSceneGustZones(ResolveReferenceCenter(), true);
        }

        private void EnsurePropertyIds()
        {
            if (propertyIdsReady) return;
            actorIds = new int[MaxActors];
            wakeIds = new int[MaxActors];
            for (int i = 0; i < MaxActors; i++)
            {
                actorIds[i] = Property("_UdonMeadowActor" + i);
                wakeIds[i] = Property("_UdonMeadowWake" + i);
            }
            actorCountId = Property("_UdonMeadowActorCount");
            qualityId = Property("_UdonMeadowQuality");
            mirrorCullId = Property("_UdonMeadowMirrorCull");
            gustCountId = Property("_UdonMeadowGustCount");
            gustRegionIds = new int[MaxActiveGusts];
            gustFlowIds = new int[MaxActiveGusts];
            gustPulseIds = new int[MaxActiveGusts];
            for (int i = 0; i < MaxActiveGusts; i++)
            {
                gustRegionIds[i] = Property("_UdonMeadowGustRegion" + i);
                gustFlowIds[i] = Property("_UdonMeadowGustFlow" + i);
                gustPulseIds[i] = Property("_UdonMeadowGustPulse" + i);
            }
            propertyIdsReady = true;
        }

        private void EnsureSlotArrays()
        {
            if (actorStates == null) actorStates = new Vector4[MaxActors];
            if (wakeStates == null) wakeStates = new Vector4[MaxActors];
            if (targetStates == null) targetStates = new Vector4[MaxActors];
            if (writtenActors == null) writtenActors = new Vector4[MaxActors];
            if (writtenWakes == null) writtenWakes = new Vector4[MaxActors];
            if (writtenGustRegions == null) writtenGustRegions = new Vector4[MaxActiveGusts];
            if (writtenGustFlows == null) writtenGustFlows = new Vector4[MaxActiveGusts];
            if (writtenGustPulses == null) writtenGustPulses = new Vector4[MaxActiveGusts];
            if (targetOwnerKinds == null) targetOwnerKinds = new int[MaxActors];
            if (targetOwnerTransforms == null) targetOwnerTransforms = new Transform[MaxActors];
            if (targetOwnerPlayerIds == null)
            {
                targetOwnerPlayerIds = new int[MaxActors];
                for (int i = 0; i < MaxActors; i++) targetOwnerPlayerIds[i] = -1;
            }
            if (slotManualMask == null) slotManualMask = new bool[MaxRemoteSlots];

            if (prevOwnerKind == null) prevOwnerKind = new int[MaxActors];
            if (prevOwnerTransform == null) prevOwnerTransform = new Transform[MaxActors];
            if (prevOwnerPlayerId == null)
            {
                prevOwnerPlayerId = new int[MaxActors];
                for (int i = 0; i < MaxActors; i++) prevOwnerPlayerId[i] = -1;
            }
            if (assignedSlotIds == null)
            {
                assignedSlotIds = new int[MaxRemoteSlots];
                for (int i = 0; i < MaxRemoteSlots; i++) assignedSlotIds[i] = -1;
            }
            if (assignedSlotPositions == null) assignedSlotPositions = new Vector3[MaxRemoteSlots];
            if (candidateUsed == null) candidateUsed = new bool[MaxRemoteSlots];
            if (topGustIndices == null)
            {
                topGustIndices = new int[MaxActiveGusts];
                for (int i = 0; i < MaxActiveGusts; i++) topGustIndices[i] = -1;
            }
            if (topGustScores == null) topGustScores = new float[MaxActiveGusts];
#if VRC_SDK_VRCSDK3
            if (assignedSlotPlayers == null) assignedSlotPlayers = new VRCPlayerApi[MaxRemoteSlots];
            if (scanCandidateIds == null)
            {
                scanCandidateIds = new int[MaxRemoteSlots];
                for (int i = 0; i < MaxRemoteSlots; i++) scanCandidateIds[i] = -1;
            }
            if (scanCandidatePositions == null) scanCandidatePositions = new Vector3[MaxRemoteSlots];
            if (scanCandidatePlayers == null) scanCandidatePlayers = new VRCPlayerApi[MaxRemoteSlots];
            if (scanCandidateDistSq == null) scanCandidateDistSq = new float[MaxRemoteSlots];
#endif
        }

        private void Initialize()
        {
            EnsurePropertyIds();
            EnsureSlotArrays();
            if (initialized) return;
            initialized = true;
            lastUpdate = Time.time;
        }

        private int Property(string name)
        {
#if VRC_SDK_VRCSDK3
            return VRCShader.PropertyToID(name);
#else
            return Shader.PropertyToID(name);
#endif
        }
        private void Write(int id, Vector4 value)
        {
#if VRC_SDK_VRCSDK3
            VRCShader.SetGlobalVector(id, value);
#else
            Shader.SetGlobalVector(id, value);
#endif
        }
        private void WriteFloat(int id, float value)
        {
#if VRC_SDK_VRCSDK3
            VRCShader.SetGlobalFloat(id, value);
#else
            Shader.SetGlobalFloat(id, value);
#endif
        }
        private bool VecChanged(Vector4 a, Vector4 b)
        {
            return a.x != b.x || a.y != b.y || a.z != b.z || a.w != b.w;
        }

        private Vector4 Target(Transform actor, float effectiveRadius)
        {
            if (effectiveRadius <= 0f || actor == null || !actor.gameObject.activeInHierarchy) return Vector4.zero;
            Vector3 p = actor.position;
            return new Vector4(p.x, p.y, p.z, effectiveRadius);
        }

        private Vector3 ResolveReferenceCenter()
        {
#if VRC_SDK_VRCSDK3
            if (followLocalPlayer && Utilities.IsValid(Networking.LocalPlayer))
                return Networking.LocalPlayer.GetPosition();
#endif
            if (primaryActor != null && primaryActor.gameObject.activeInHierarchy)
                return primaryActor.position;
            return transform.position;
        }

        private void ClearRemoteSlotAssignments()
        {
            EnsureSlotArrays();
            for (int s = 0; s < MaxRemoteSlots; s++)
            {
                assignedSlotIds[s] = -1;
                assignedSlotPositions[s] = Vector3.zero;
#if VRC_SDK_VRCSDK3
                assignedSlotPlayers[s] = null;
#endif
            }
        }

        private void ClearSlotTracking()
        {
            EnsureSlotArrays();
            for (int i = 0; i < MaxActors; i++)
            {
                prevOwnerKind[i] = OwnerNone;
                prevOwnerTransform[i] = null;
                prevOwnerPlayerId[i] = -1;
            }
            ClearRemoteSlotAssignments();
            for (int s = 0; s < MaxRemoteSlots; s++)
            {
                candidateUsed[s] = false;
#if VRC_SDK_VRCSDK3
                scanCandidateIds[s] = -1;
                scanCandidatePositions[s] = Vector3.zero;
                scanCandidatePlayers[s] = null;
                scanCandidateDistSq[s] = 0f;
#endif
            }
#if VRC_SDK_VRCSDK3
            scanCandidateCount = 0;
            lastFreeSlots = -1;
#endif
        }

        private void ClearInteractionState()
        {
            EnsurePropertyIds();
            EnsureSlotArrays();
            WriteFloat(actorCountId, 0f);
            writtenActorCount = 0f;
            for (int i = 0; i < MaxActors; i++)
            {
                Write(actorIds[i], Vector4.zero);
                Write(wakeIds[i], Vector4.zero);
                actorStates[i] = Vector4.zero;
                wakeStates[i] = Vector4.zero;
                writtenActors[i] = Vector4.zero;
                writtenWakes[i] = Vector4.zero;
            }
            interactionGlobalsReady = true;
            ClearSlotTracking();
        }

        private void ClearGustGlobals()
        {
            EnsurePropertyIds();
            EnsureSlotArrays();
            WriteFloat(gustCountId, 0f);
            writtenGustCount = 0f;
            for (int i = 0; i < MaxActiveGusts; i++)
            {
                Write(gustRegionIds[i], Vector4.zero);
                Write(gustFlowIds[i], Vector4.zero);
                Write(gustPulseIds[i], Vector4.zero);
                writtenGustRegions[i] = Vector4.zero;
                writtenGustFlows[i] = Vector4.zero;
                writtenGustPulses[i] = Vector4.zero;
            }
            activeGustCount = 0;
            gustGlobalsReady = true;
        }

        private void UpdateSceneGustZones(Vector3 center, bool forceScan)
        {
            EnsurePropertyIds();
            EnsureSlotArrays();
            if (gustZoneTransforms == null || gustZoneParams == null || gustZoneExtra == null)
            {
                if (!gustGlobalsReady || activeGustCount > 0 || writtenGustCount != 0f) ClearGustGlobals();
                return;
            }

            int total = gustZoneTransforms.Length;
            if (gustZoneParams.Length < total) total = gustZoneParams.Length;
            if (gustZoneExtra.Length < total) total = gustZoneExtra.Length;
            if (total <= 0)
            {
                if (!gustGlobalsReady || activeGustCount > 0 || writtenGustCount != 0f) ClearGustGlobals();
                return;
            }

            if (forceScan || Time.time >= nextGustScan || activeGustCount == 0)
            {
                nextGustScan = Time.time + 0.25f;
                int found = 0;
                for (int k = 0; k < MaxActiveGusts; k++)
                {
                    topGustIndices[k] = -1;
                    topGustScores[k] = 1e20f;
                }

                for (int i = 0; i < total; i++)
                {
                    Transform zt = gustZoneTransforms[i];
                    if (zt == null || !zt.gameObject.activeInHierarchy) continue;
                    Vector4 zp = gustZoneParams[i];
                    if (zp.x <= 0.001f) continue;
                    if (Mathf.Abs(zp.y) <= 0.0001f && Mathf.Abs(zp.z) <= 0.0001f) continue;
                    Vector3 pos = zt.position;
                    float dx = pos.x - center.x, dy = pos.y - center.y, dz = pos.z - center.z;
                    float score = Mathf.Sqrt(dx * dx + dy * dy + dz * dz) - zp.x;

                    int insertAt = -1;
                    int limit = found < MaxActiveGusts ? found + 1 : MaxActiveGusts;
                    for (int k = 0; k < limit; k++)
                    {
                        if (k >= found || score < topGustScores[k])
                        {
                            insertAt = k;
                            break;
                        }
                    }
                    if (insertAt >= 0)
                    {
                        int shiftEnd = found < MaxActiveGusts ? found : MaxActiveGusts - 1;
                        for (int k = shiftEnd; k > insertAt; k--)
                        {
                            topGustIndices[k] = topGustIndices[k - 1];
                            topGustScores[k] = topGustScores[k - 1];
                        }
                        topGustIndices[insertAt] = i;
                        topGustScores[insertAt] = score;
                        if (found < MaxActiveGusts) found++;
                    }
                }
                activeGustCount = found;
            }

            int emitted = 0;
            for (int k = 0; k < activeGustCount; k++)
            {
                int idx = topGustIndices[k];
                if (idx < 0 || idx >= total) continue;
                Transform zt = gustZoneTransforms[idx];
                if (zt == null || !zt.gameObject.activeInHierarchy) continue;
                Vector4 zp = gustZoneParams[idx];
                Vector4 ze = gustZoneExtra[idx];
                if (zp.x <= 0.001f) continue;

                Vector3 pos = zt.position;
                float dirX = ze.x;
                float dirZ = ze.y;
                if (ze.w > 0.5f)
                {
                    Vector3 fwd = zt.forward;
                    float lenSq = fwd.x * fwd.x + fwd.z * fwd.z;
                    if (lenSq > 1e-6f)
                    {
                        float invLen = 1f / Mathf.Sqrt(lenSq);
                        dirX = fwd.x * invLen;
                        dirZ = fwd.z * invLen;
                    }
                }

                Vector4 reg = new Vector4(pos.x, pos.y, pos.z, zp.x);
                Vector4 flow = new Vector4(dirX, dirZ, zp.y, zp.z);
                Vector4 pulse = new Vector4(zp.w, ze.z, 0f, 0f);
                if (!gustGlobalsReady || VecChanged(reg, writtenGustRegions[emitted]))
                {
                    Write(gustRegionIds[emitted], reg);
                    writtenGustRegions[emitted] = reg;
                }
                if (!gustGlobalsReady || VecChanged(flow, writtenGustFlows[emitted]))
                {
                    Write(gustFlowIds[emitted], flow);
                    writtenGustFlows[emitted] = flow;
                }
                if (!gustGlobalsReady || VecChanged(pulse, writtenGustPulses[emitted]))
                {
                    Write(gustPulseIds[emitted], pulse);
                    writtenGustPulses[emitted] = pulse;
                }
                emitted++;
            }

            for (int k = emitted; k < MaxActiveGusts; k++)
            {
                if (!gustGlobalsReady || VecChanged(Vector4.zero, writtenGustRegions[k]))
                {
                    Write(gustRegionIds[k], Vector4.zero);
                    writtenGustRegions[k] = Vector4.zero;
                }
                if (!gustGlobalsReady || VecChanged(Vector4.zero, writtenGustFlows[k]))
                {
                    Write(gustFlowIds[k], Vector4.zero);
                    writtenGustFlows[k] = Vector4.zero;
                }
                if (!gustGlobalsReady || VecChanged(Vector4.zero, writtenGustPulses[k]))
                {
                    Write(gustPulseIds[k], Vector4.zero);
                    writtenGustPulses[k] = Vector4.zero;
                }
            }
            if (!gustGlobalsReady || emitted != writtenGustCount)
            {
                WriteFloat(gustCountId, emitted);
                writtenGustCount = emitted;
            }
            gustGlobalsReady = true;
        }

        // Legacy 3-slot entry point kept intact for SDK regression compatibility.
        private void AssignRemoteSlots(int[] candidateIds, Vector3[] candidatePositions, int candidateCount, bool manual1, bool manual2, bool manual3)
        {
            EnsureSlotArrays();
            slotManualMask[0] = manual1;
            slotManualMask[1] = manual2;
            slotManualMask[2] = manual3;
            for (int s = 3; s < MaxRemoteSlots; s++) slotManualMask[s] = true;
            AssignRemoteSlotsRange(candidateIds, candidatePositions, candidateCount, 3);
        }

        private void AssignRemoteSlotsRange(int[] candidateIds, Vector3[] candidatePositions, int candidateCount, int activeRemoteSlots)
        {
            EnsureSlotArrays();
            int slotLimit = activeRemoteSlots;
            if (slotLimit > MaxRemoteSlots) slotLimit = MaxRemoteSlots;
            if (slotLimit < 0) slotLimit = 0;

            int freeSlots = 0;
            for (int s = 0; s < MaxRemoteSlots; s++)
            {
                if (s >= slotLimit || slotManualMask[s])
                {
                    assignedSlotIds[s] = -1;
                }
                else
                {
                    freeSlots++;
                }
            }

            if (candidateIds == null || candidatePositions == null || candidateCount <= 0 || freeSlots <= 0)
            {
                for (int s = 0; s < MaxRemoteSlots; s++) assignedSlotIds[s] = -1;
                return;
            }

            int usableCount = candidateCount;
            if (usableCount > freeSlots) usableCount = freeSlots;
            if (usableCount > candidateIds.Length) usableCount = candidateIds.Length;
            if (usableCount > candidatePositions.Length) usableCount = candidatePositions.Length;
            if (usableCount > MaxRemoteSlots) usableCount = MaxRemoteSlots;

            for (int j = 0; j < usableCount; j++) candidateUsed[j] = false;

            // Pass 1: Affinity retention so distance-rank swaps keep players in the same slots.
            for (int s = 0; s < slotLimit; s++)
            {
                if (slotManualMask[s]) continue;
                int existingId = assignedSlotIds[s];
                if (existingId < 0) continue;
                bool retained = false;
                for (int j = 0; j < usableCount; j++)
                {
                    if (candidateUsed[j]) continue;
                    if (candidateIds[j] == existingId)
                    {
                        candidateUsed[j] = true;
                        assignedSlotPositions[s] = candidatePositions[j];
                        retained = true;
                        break;
                    }
                }
                if (!retained) assignedSlotIds[s] = -1;
            }

            // Pass 2: Sequentially fill remaining unassigned slots from closest unused candidates.
            for (int s = 0; s < slotLimit; s++)
            {
                if (slotManualMask[s] || assignedSlotIds[s] >= 0) continue;
                for (int j = 0; j < usableCount; j++)
                {
                    if (candidateUsed[j] || candidateIds[j] < 0) continue;
                    candidateUsed[j] = true;
                    assignedSlotIds[s] = candidateIds[j];
                    assignedSlotPositions[s] = candidatePositions[j];
                    break;
                }
            }
        }

#if VRC_SDK_VRCSDK3
        private void ScanNearbyPlayers(Vector3 center, int maxCandidates)
        {
            EnsureSlotArrays();
            scanCandidateCount = 0;
            int cap = maxCandidates;
            if (cap > MaxRemoteSlots) cap = MaxRemoteSlots;
            for (int j = 0; j < MaxRemoteSlots; j++)
            {
                scanCandidateIds[j] = -1;
                scanCandidatePositions[j] = Vector3.zero;
                scanCandidatePlayers[j] = null;
                scanCandidateDistSq[j] = 1e20f;
            }
            if (cap <= 0 || remotePlayerRange <= 0f) return;

            int count = VRCPlayerApi.GetPlayerCount();
            if (count <= 0) return;
            if (playersBuffer == null) playersBuffer = new VRCPlayerApi[32];
            while (playersBuffer.Length < count)
                playersBuffer = new VRCPlayerApi[playersBuffer.Length * 2];
            VRCPlayerApi.GetPlayers(playersBuffer);

            float maxDistSq = remotePlayerRange * remotePlayerRange;
            int found = 0;
            for (int i = 0; i < count; i++)
            {
                VRCPlayerApi player = playersBuffer[i];
                if (!Utilities.IsValid(player) || player.isLocal) continue;
                int pid = player.playerId;
                if (pid < 0) continue;
                Vector3 pos = player.GetPosition();
                float dx = pos.x - center.x, dy = pos.y - center.y, dz = pos.z - center.z;
                float distSq = dx * dx + dy * dy + dz * dz;
                if (distSq >= maxDistSq) continue;

                int insertAt = -1;
                int limit = found < cap ? found + 1 : cap;
                for (int k = 0; k < limit; k++)
                {
                    if (k >= found || distSq < scanCandidateDistSq[k])
                    {
                        insertAt = k;
                        break;
                    }
                }
                if (insertAt >= 0)
                {
                    int shiftEnd = found < cap ? found : cap - 1;
                    for (int k = shiftEnd; k > insertAt; k--)
                    {
                        scanCandidateIds[k] = scanCandidateIds[k - 1];
                        scanCandidatePositions[k] = scanCandidatePositions[k - 1];
                        scanCandidatePlayers[k] = scanCandidatePlayers[k - 1];
                        scanCandidateDistSq[k] = scanCandidateDistSq[k - 1];
                    }
                    scanCandidateIds[insertAt] = pid;
                    scanCandidatePositions[insertAt] = pos;
                    scanCandidatePlayers[insertAt] = player;
                    scanCandidateDistSq[insertAt] = distSq;
                    if (found < cap) found++;
                }
            }
            for (int i = 0; i < playersBuffer.Length; i++) playersBuffer[i] = null;
            scanCandidateCount = found;
        }

        private void SyncAssignedPlayersFromScan(int activeRemoteSlots)
        {
            for (int s = 0; s < MaxRemoteSlots; s++)
            {
                if (s >= activeRemoteSlots)
                {
                    assignedSlotIds[s] = -1;
                    assignedSlotPlayers[s] = null;
                    continue;
                }
                int id = assignedSlotIds[s];
                VRCPlayerApi matched = null;
                if (id >= 0)
                {
                    for (int j = 0; j < scanCandidateCount; j++)
                    {
                        if (scanCandidateIds[j] == id)
                        {
                            matched = scanCandidatePlayers[j];
                            break;
                        }
                    }
                }
                assignedSlotPlayers[s] = matched;
                if (matched == null) assignedSlotIds[s] = -1;
            }
            for (int j = 0; j < MaxRemoteSlots; j++) scanCandidatePlayers[j] = null;
        }

        private void RefreshAssignedPlayerPositions(int activeRemoteSlots)
        {
            for (int s = 0; s < MaxRemoteSlots; s++)
            {
                if (s >= activeRemoteSlots || slotManualMask[s])
                {
                    assignedSlotIds[s] = -1;
                    assignedSlotPlayers[s] = null;
                    continue;
                }
                VRCPlayerApi slotPlayer = assignedSlotPlayers[s];
                if (slotPlayer != null)
                {
                    if (Utilities.IsValid(slotPlayer))
                    {
                        assignedSlotPositions[s] = slotPlayer.GetPosition();
                    }
                    else
                    {
                        assignedSlotIds[s] = -1;
                        assignedSlotPlayers[s] = null;
                        nextPlayerScan = 0f;
                    }
                }
            }
        }
#endif

        private Vector4 FollowSlot(int slotIndex, Vector4 current, Vector4 target, float blend, int ownerKind, Transform ownerTransform, int ownerPlayerId)
        {
            EnsureSlotArrays();
            if (target.w <= 0.001f)
            {
                current.w = Mathf.Lerp(current.w, 0f, blend);
                if (current.w <= 0.001f)
                {
                    prevOwnerKind[slotIndex] = OwnerNone;
                    prevOwnerTransform[slotIndex] = null;
                    prevOwnerPlayerId[slotIndex] = -1;
                    return Vector4.zero;
                }
                return current;
            }

            bool ownerChanged = ownerKind != prevOwnerKind[slotIndex]
                || ownerTransform != prevOwnerTransform[slotIndex]
                || ownerPlayerId != prevOwnerPlayerId[slotIndex];
            prevOwnerKind[slotIndex] = ownerKind;
            prevOwnerTransform[slotIndex] = ownerTransform;
            prevOwnerPlayerId[slotIndex] = ownerPlayerId;

            if (ownerChanged || current.w < 0.001f)
            {
                return target;
            }

            float snapRadius = Mathf.Max(0.25f, target.w);
            Vector3 delta = new Vector3(target.x - current.x, target.y - current.y, target.z - current.z);
            if (delta.sqrMagnitude > snapRadius * snapRadius * 16f)
            {
                return target;
            }
            return Vector4.Lerp(current, target, blend);
        }

        private Vector4 FollowWake(Vector4 prevWake, Vector4 actorState, float wakeBlend, bool snappedOrReset)
        {
            if (actorState.w <= 0.001f || wakeTrailTime <= 0.001f)
            {
                return Vector4.zero;
            }
            if (snappedOrReset || (prevWake.w <= 0.0001f && prevWake.x == 0f && prevWake.y == 0f && prevWake.z == 0f))
            {
                return new Vector4(actorState.x, actorState.y, actorState.z, 0f);
            }

            float maxTrail = Mathf.Max(2.5f, actorState.w * 2.8f);
            float dx = prevWake.x - actorState.x;
            float dy = prevWake.y - actorState.y;
            float dz = prevWake.z - actorState.z;
            float distSq = dx * dx + dy * dy + dz * dz;
            if (distSq > maxTrail * maxTrail * 4f)
            {
                return new Vector4(actorState.x, actorState.y, actorState.z, 0f);
            }

            float nx = Mathf.Lerp(prevWake.x, actorState.x, wakeBlend);
            float ny = Mathf.Lerp(prevWake.y, actorState.y, wakeBlend);
            float nz = Mathf.Lerp(prevWake.z, actorState.z, wakeBlend);
            float tdx = nx - actorState.x;
            float tdy = ny - actorState.y;
            float tdz = nz - actorState.z;
            float trailDist = Mathf.Sqrt(tdx * tdx + tdy * tdy + tdz * tdz);
            if (trailDist > maxTrail)
            {
                float scale = maxTrail / trailDist;
                nx = actorState.x + tdx * scale;
                ny = actorState.y + tdy * scale;
                nz = actorState.z + tdz * scale;
                trailDist = maxTrail;
            }
            float strength = Mathf.Clamp01(trailDist / Mathf.Max(0.15f, actorState.w * 0.45f));
            return new Vector4(nx, ny, nz, strength);
        }

        private Transform ResolveManualSlotTransform(int slotIndex)
        {
            if (slotIndex == 0) return primaryActor;
            if (slotIndex == 1) return actor1;
            if (slotIndex == 2) return actor2;
            if (slotIndex == 3) return actor3;
            int extraIdx = slotIndex - 4;
            if (extraActors != null && extraIdx >= 0 && extraIdx < extraActors.Length)
                return extraActors[extraIdx];
            return null;
        }

        private void Update()
        {
            if (hasLateUpdateRun) return;
            TickEnvironment();
        }

        private void LateUpdate()
        {
            hasLateUpdateRun = true;
            TickEnvironment();
        }

        private void TickEnvironment()
        {
            if (updatesPerSecond > 0f && Time.time < nextUpdate) return;
            Initialize();
            float delta = Mathf.Max(0.001f, Time.time - lastUpdate);
            lastUpdate = Time.time;
            nextUpdate = updatesPerSecond > 0f ? Time.time + 1f / updatesPerSecond : 0f;
            float blend = responseTime <= 0.001f ? 1f : 1f - Mathf.Exp(-delta / responseTime);
            float wakeBlend = wakeTrailTime <= 0.001f ? 1f : 1f - Mathf.Exp(-delta / wakeTrailTime);

            float mc = cullInMirrors ? 1f : 0f;
            if (!mirrorCullReady || mc != writtenMirrorCull)
            {
                WriteFloat(mirrorCullId, mc);
                writtenMirrorCull = mc;
                mirrorCullReady = true;
            }
            Vector3 gustCenter = ResolveReferenceCenter();
            UpdateSceneGustZones(gustCenter, false);

            if (!interactionEnabled)
            {
                if (!interactionGlobalsReady || writtenActorCount > 0f) ClearInteractionState();
                return;
            }

            int slotLimit = maxInteractionSlots;
            if (slotLimit < 4) slotLimit = 4;
            if (slotLimit > MaxActors) slotLimit = MaxActors;
            int activeRemoteSlots = slotLimit - 1;
            float effectiveRadius = radius > 0.001f ? radius : 0f;

            // Populate manual Transform targets for all slots 0..15.
            int freeSlots = 0;
            for (int i = 0; i < MaxActors; i++)
            {
                Transform manual = i < slotLimit ? ResolveManualSlotTransform(i) : null;
                if (i >= 1)
                {
                    bool isManual = manual != null;
                    slotManualMask[i - 1] = isManual || i >= slotLimit;
                    if (!slotManualMask[i - 1]) freeSlots++;
                }

                Vector4 t = i < slotLimit ? Target(manual, effectiveRadius) : Vector4.zero;
                targetStates[i] = t;
                targetOwnerKinds[i] = t.w > 0.001f ? OwnerTransform : OwnerNone;
                targetOwnerTransforms[i] = t.w > 0.001f ? manual : null;
                targetOwnerPlayerIds[i] = -1;
            }

#if VRC_SDK_VRCSDK3
            Vector3 referenceCenter = transform.position;
            if (followLocalPlayer && Utilities.IsValid(Networking.LocalPlayer))
            {
                referenceCenter = Networking.LocalPlayer.GetPosition();
                if (effectiveRadius > 0f)
                {
                    targetStates[0] = new Vector4(referenceCenter.x, referenceCenter.y, referenceCenter.z, effectiveRadius);
                    targetOwnerKinds[0] = OwnerLocal;
                    targetOwnerTransforms[0] = null;
                    targetOwnerPlayerIds[0] = -1;
                }
                else
                {
                    targetStates[0] = Vector4.zero;
                    targetOwnerKinds[0] = OwnerNone;
                    targetOwnerTransforms[0] = null;
                    targetOwnerPlayerIds[0] = -1;
                }
            }
            else if (targetStates[0].w > 0.001f)
            {
                referenceCenter = new Vector3(targetStates[0].x, targetStates[0].y, targetStates[0].z);
            }

            if (trackNearbyPlayers && freeSlots > 0)
            {
                if (freeSlots != lastFreeSlots)
                {
                    lastFreeSlots = freeSlots;
                    nextPlayerScan = 0f;
                }
                if (Time.time >= nextPlayerScan)
                {
                    nextPlayerScan = Time.time + 0.5f;
                    ScanNearbyPlayers(referenceCenter, freeSlots);
                    AssignRemoteSlotsRange(scanCandidateIds, scanCandidatePositions, scanCandidateCount, activeRemoteSlots);
                    SyncAssignedPlayersFromScan(activeRemoteSlots);
                }
                else
                {
                    RefreshAssignedPlayerPositions(activeRemoteSlots);
                }
            }
            else
            {
                lastFreeSlots = -1;
                ClearRemoteSlotAssignments();
            }
#else
            if (!trackNearbyPlayers)
            {
                ClearRemoteSlotAssignments();
            }
            else
            {
                for (int s = 0; s < MaxRemoteSlots; s++)
                {
                    if (s >= activeRemoteSlots || slotManualMask[s]) assignedSlotIds[s] = -1;
                }
            }
#endif

            if (trackNearbyPlayers)
            {
                for (int s = 0; s < activeRemoteSlots; s++)
                {
                    if (slotManualMask[s] || assignedSlotIds[s] < 0) continue;
                    int slotIdx = s + 1;
                    if (effectiveRadius > 0f)
                    {
                        Vector3 rp = assignedSlotPositions[s];
                        targetStates[slotIdx] = new Vector4(rp.x, rp.y, rp.z, effectiveRadius);
                        targetOwnerKinds[slotIdx] = OwnerRemote;
                        targetOwnerTransforms[slotIdx] = null;
                        targetOwnerPlayerIds[slotIdx] = assignedSlotIds[s];
                    }
                    else
                    {
                        targetStates[slotIdx] = Vector4.zero;
                        targetOwnerKinds[slotIdx] = OwnerNone;
                        targetOwnerTransforms[slotIdx] = null;
                        targetOwnerPlayerIds[slotIdx] = -1;
                    }
                }
            }

            int highestActiveCount = 0;
            for (int i = 0; i < MaxActors; i++)
            {
                bool reset = actorStates[i].w < 0.001f
                    || targetOwnerKinds[i] != prevOwnerKind[i]
                    || targetOwnerTransforms[i] != prevOwnerTransform[i]
                    || targetOwnerPlayerIds[i] != prevOwnerPlayerId[i];

                actorStates[i] = FollowSlot(i, actorStates[i], targetStates[i], blend,
                    targetOwnerKinds[i], targetOwnerTransforms[i], targetOwnerPlayerIds[i]);
                wakeStates[i] = FollowWake(wakeStates[i], actorStates[i], wakeBlend, reset);

                if (!interactionGlobalsReady || VecChanged(actorStates[i], writtenActors[i]))
                {
                    Write(actorIds[i], actorStates[i]);
                    writtenActors[i] = actorStates[i];
                }
                if (!interactionGlobalsReady || VecChanged(wakeStates[i], writtenWakes[i]))
                {
                    Write(wakeIds[i], wakeStates[i]);
                    writtenWakes[i] = wakeStates[i];
                }
                if (actorStates[i].w > 0.001f) highestActiveCount = i + 1;
            }
            if (!interactionGlobalsReady || highestActiveCount != writtenActorCount)
            {
                WriteFloat(actorCountId, highestActiveCount);
                writtenActorCount = highestActiveCount;
            }
            interactionGlobalsReady = true;
        }

        public void EnableInteraction()
        {
            interactionEnabled = true;
            nextUpdate = 0f;
#if VRC_SDK_VRCSDK3
            nextPlayerScan = 0f;
#endif
        }

        public void DisableInteraction()
        {
            interactionEnabled = false;
            ClearInteractionState();
        }

        public void QualityPerformance() { SetQuality(0); }
        public void QualityBalanced() { SetQuality(1); }
        public void QualityHigh() { SetQuality(2); }
        public void SetQuality(int level)
        {
            Initialize();
            Write(qualityId, level <= 0 ? new Vector4(0.5f, 0.65f, 0.5f, 1)
                : level == 1 ? new Vector4(0.75f, 0.82f, 0.75f, 1) : new Vector4(1, 1, 1, 1));
        }

#if VRC_SDK_VRCSDK3
        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            bool leavingValid = Utilities.IsValid(player);
            int leavingId = leavingValid ? player.playerId : -1;
            if (assignedSlotPlayers != null)
            {
                for (int i = 0; i < MaxRemoteSlots; i++)
                {
                    VRCPlayerApi slotPlayer = assignedSlotPlayers[i];
                    bool matchById = leavingId >= 0 && assignedSlotIds != null && assignedSlotIds[i] == leavingId;
                    bool matchByRef = slotPlayer != null && (slotPlayer == player || !Utilities.IsValid(slotPlayer));
                    if (matchById || matchByRef)
                    {
                        assignedSlotPlayers[i] = null;
                        if (assignedSlotIds != null) assignedSlotIds[i] = -1;
                    }
                }
            }
            else if (leavingId >= 0 && assignedSlotIds != null)
            {
                for (int i = 0; i < MaxRemoteSlots; i++)
                {
                    if (assignedSlotIds[i] == leavingId) assignedSlotIds[i] = -1;
                }
            }
            nextPlayerScan = 0f;
        }
#endif

        private void OnDisable()
        {
            hasLateUpdateRun = false;
            ClearInteractionState();
            ClearGustGlobals();
            Write(qualityId, Vector4.zero);
            WriteFloat(mirrorCullId, 0f);
            interactionGlobalsReady = false;
            gustGlobalsReady = false;
            mirrorCullReady = false;
            nextUpdate = 0f;
            nextGustScan = 0f;
#if VRC_SDK_VRCSDK3
            nextPlayerScan = 0f;
            if (playersBuffer != null)
            {
                for (int i = 0; i < playersBuffer.Length; i++) playersBuffer[i] = null;
            }
#endif
        }

        private void OnEnable()
        {
            if (initialized)
            {
                hasLateUpdateRun = false;
                interactionGlobalsReady = false;
                gustGlobalsReady = false;
                mirrorCullReady = false;
                nextUpdate = 0f;
                nextGustScan = 0f;
                lastUpdate = Time.time;
#if VRC_SDK_VRCSDK3
                nextPlayerScan = 0f;
#endif
                SetQuality(startingQuality);
                float mc = cullInMirrors ? 1f : 0f;
                WriteFloat(mirrorCullId, mc);
                writtenMirrorCull = mc;
                mirrorCullReady = true;
                if (!interactionEnabled) ClearInteractionState();
            }
        }
    }
}
