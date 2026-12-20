using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Unity.Mathematics;
using R3;
using VitalRouter;
using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using CycloneGames.RPGFoundation.Interaction.Core;
using CycloneGames.UnityObjectIdentity;

namespace CycloneGames.RPGFoundation.Interaction.Runtime
{
    public enum DetectionMode : byte
    {
        Physics3D = 0,
        Physics2D = 1,
        SpatialHash = 2
    }

    [DisallowMultipleComponent]
    public class InteractionDetector : MonoBehaviour, IInteractionDetector
    {
        private static readonly LogChannel Log = RpgInteractionLog.Channel;

        [Header("Detection")]
        [SerializeField] private DetectionMode detectionMode = DetectionMode.Physics3D;
        [SerializeField] private float detectionRadius = 3f;
        [SerializeField] private LayerMask interactableLayer;
        [SerializeField] private LayerMask obstructionLayer = 1;
        [SerializeField] private Vector3 detectionOffset = new(0, 1.5f, 0);
        [SerializeField] private int maxInteractables = 64;

        [Header("Channel Filter")]
        [SerializeField] private InteractionChannel channelMask = InteractionChannel.All;

        [Header("Scoring Weights")]
        [SerializeField] private float distanceWeight = 1f;
        [SerializeField] private float angleWeight = 2f;
        [Tooltip("Multiplier for Priority in the scoring formula. Higher = Priority dominates over angle/distance.")]
        [SerializeField] private float priorityWeight = 100f;

        [Header("Nearby List")]
        [Tooltip("Maximum number of candidates to track in the nearby interactables list.")]
        [SerializeField] private int maxNearbyCandidates = 16;

        [Header("Auto Interact")]
        [Tooltip("Minimum time between automatic interaction attempts against the same target. Prevents instant interactions from being re-triggered every detection cycle.")]
        [SerializeField] private float autoInteractMinIntervalMs = 250f;

        [Header("LOD Settings (Time-Based)")]
        [SerializeField] private float nearDistance = 5f;
        [SerializeField] private float farDistance = 15f;
        [SerializeField] private float disableDistance = 50f;

        [Tooltip("Detection interval when target is near (milliseconds)")]
        [SerializeField] private float nearIntervalMs = 33f;
        [Tooltip("Detection interval when target is far (milliseconds)")]
        [SerializeField] private float farIntervalMs = 150f;
        [Tooltip("Detection interval when target is very far (milliseconds)")]
        [SerializeField] private float veryFarIntervalMs = 300f;
        [Tooltip("Detection interval in sleep mode (milliseconds)")]
        [SerializeField] private float sleepIntervalMs = 500f;
        [Tooltip("Time without target before entering sleep mode (milliseconds)")]
        [SerializeField] private float sleepEnterMs = 1000f;

        [Header("LOS Optimization")]
        [Tooltip("Maximum LOS raycasts per detection cycle. 0 = unlimited.")]
        [SerializeField] private int maxLosChecksPerFrame = 32;
        [Tooltip("If true, targets skipped because the LOS budget is exhausted are treated as blocked.")]
        [SerializeField] private bool blockWhenLosBudgetExceeded = true;
        [Tooltip("Cache LOS results for stationary objects across frames.")]
        [SerializeField] private bool useLosSpatialCache = true;

        [Header("References")]
        [SerializeField] private InteractionSystem interactionSystem;
        [SerializeField] private Transform detectionOrigin;

        private Collider[] _colliderBuffer3D;
        private Collider2D[] _colliderBuffer2D;
        private RaycastHit[] _raycastHits3D;
        private RaycastHit2D[] _raycastHits2D;
        private ContactFilter2D _filter2D;
        private bool _detectionEnabled = true;
        private float _lastDetectionTime;
        private float _noTargetStartTime;
        private IInteractionSystem _system;
        private bool _awaitingSystemRegistration;
        private Action<InteractionSystem> _systemRegisteredHandler;
        private GameObjectInstigator _cachedInstigator;

        private readonly ReactiveProperty<IInteractable> _currentInteractable = new(null);
        public ReadOnlyReactiveProperty<IInteractable> CurrentInteractable => _currentInteractable;
        public DetectionMode DetectionMode { get => detectionMode; set => detectionMode = value; }
        public InteractionChannel ChannelMask { get => channelMask; set => channelMask = value; }

        // Nearby candidates are preallocated and sorted by score descending.
        private readonly List<InteractionCandidate> _nearbyCandidates = new(16);
        private InteractionCandidate[] _nearbySortBuffer = new InteractionCandidate[16];
        private int[] _slotQueryBuffer = new int[16];
        private int[] _tierScratch = new int[16];
        private int _nearbyCount;
        private int _cycleIndex;
        private ulong _cycleAnchoredIdentity;

        /// <summary>
        /// Candidate buffer is wider than the scoring cap so a single grid walk almost never
        /// saturates; saturating is what forces the slower per-tier fallback.
        /// </summary>
        private const int CandidateOverscan = 4;

        /// <summary>Cache ceiling as a multiple of maxInteractables; the cache is acceleration only.</summary>
        private const int ComponentCacheOverscan = 4;
        public IReadOnlyList<InteractionCandidate> NearbyInteractables => _nearbyCandidates;
        public event Action<IReadOnlyList<InteractionCandidate>> OnNearbyInteractablesChanged;

        // Per-detector component cache (replaces static Copy-on-Write to eliminate GC at scale)
        private Dictionary<ulong, IInteractable> _componentCache;

        // LOS optimization
        private struct LosCacheEntry
        {
            public bool IsObstructed;
            public Vector3 CachedPosition;
            public Vector3 CachedOrigin;
            public float CachedTime;
        }
        private Dictionary<ulong, LosCacheEntry> _losCache;
        private Dictionary<ulong, float> _autoInteractTimes;
        private int _losCheckCount;

#if DEBUG
        private int _debugCandidateCount;
        private float _debugBestScore;
        [Header("Debug")]
        [SerializeField] private bool showDebugGUI;
#endif

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsValidInteractable(IInteractable interactable)
        {
            if (interactable == null) return false;
            if (interactable is UnityEngine.Object obj && obj == null) return false;
            return true;
        }

        private void Awake()
        {
            if (detectionOrigin == null) detectionOrigin = transform;
            NormalizeSettings();

            _colliderBuffer3D = new Collider[maxInteractables];
            _colliderBuffer2D = new Collider2D[maxInteractables];
            _raycastHits3D = new RaycastHit[16];
            _raycastHits2D = new RaycastHit2D[16];
            // Layer masks are assigned per query. useTriggers follows Physics2D.queriesHitTriggers,
            // which is what the non-alloc 2D queries honour.
            _filter2D = new ContactFilter2D
            {
                useTriggers = Physics2D.queriesHitTriggers,
                useLayerMask = true,
                layerMask = 0
            };
            _componentCache = new Dictionary<ulong, IInteractable>(maxInteractables);
            _losCache = new Dictionary<ulong, LosCacheEntry>(maxInteractables);
            _autoInteractTimes = new Dictionary<ulong, float>(maxInteractables);
            _nearbyCandidates.Capacity = Mathf.Max(_nearbyCandidates.Capacity, maxNearbyCandidates);
            int sorted = maxInteractables * CandidateOverscan;
            _nearbySortBuffer = new InteractionCandidate[sorted];
            _slotQueryBuffer = new int[sorted];
            _tierScratch = new int[sorted];
            _noTargetStartTime = Time.time;
            _cachedInstigator = new GameObjectInstigator(gameObject);
        }

        private void OnValidate()
        {
            NormalizeSettings();
        }

        private void NormalizeSettings()
        {
            detectionRadius = Mathf.Max(0.01f, detectionRadius);
            maxInteractables = Mathf.Max(1, maxInteractables);
            maxNearbyCandidates = Mathf.Max(1, maxNearbyCandidates);
            nearDistance = Mathf.Max(0.01f, nearDistance);
            farDistance = Mathf.Max(nearDistance, farDistance);
            disableDistance = Mathf.Max(farDistance, disableDistance);
            nearIntervalMs = Mathf.Max(1f, nearIntervalMs);
            farIntervalMs = Mathf.Max(nearIntervalMs, farIntervalMs);
            veryFarIntervalMs = Mathf.Max(farIntervalMs, veryFarIntervalMs);
            sleepIntervalMs = Mathf.Max(nearIntervalMs, sleepIntervalMs);
            sleepEnterMs = Mathf.Max(0f, sleepEnterMs);
            maxLosChecksPerFrame = Mathf.Max(0, maxLosChecksPerFrame);
            autoInteractMinIntervalMs = Mathf.Max(0f, autoInteractMinIntervalMs);
        }

        private void Start()
        {
            ResolveOrDeferSystemBinding();
        }

        private void OnDisable()
        {
            EndAwaitingSystemRegistration();
        }

        private void Update()
        {
            if (!_detectionEnabled) return;

            float currentTime = Time.time;
            float requiredInterval = CalculateUpdateInterval(currentTime);

            if (currentTime - _lastDetectionTime < requiredInterval) return;

            _lastDetectionTime = currentTime;

            PerformDetection();
        }

        private void OnDestroy()
        {
            EndAwaitingSystemRegistration();
            _currentInteractable?.Dispose();
            _componentCache?.Clear();
            _componentCache = null;
            _losCache?.Clear();
            _losCache = null;
            _autoInteractTimes?.Clear();
            _autoInteractTimes = null;
            OnNearbyInteractablesChanged = null;
        }

        public void SetDetectionEnabled(bool enabled)
        {
            _detectionEnabled = enabled;
            if (!enabled && IsValidInteractable(_currentInteractable.Value))
            {
                _currentInteractable.Value.OnDefocus();
                _currentInteractable.Value = null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float CalculateUpdateInterval(float currentTime)
        {
            const float msToSec = 0.001f;
            IInteractable current = _currentInteractable.Value;

            if (!IsValidInteractable(current))
            {
                if (current != null) _currentInteractable.Value = null;

                float noTargetDuration = currentTime - _noTargetStartTime;
                if (noTargetDuration >= sleepEnterMs * msToSec)
                    return sleepIntervalMs * msToSec;
                return nearIntervalMs * msToSec;
            }

            _noTargetStartTime = currentTime;

            float distSqr = (current.Position - detectionOrigin.position).sqrMagnitude;
            float nearSqr = nearDistance * nearDistance;
            float farSqr = farDistance * farDistance;
            float disableSqr = disableDistance * disableDistance;

            if (distSqr > disableSqr)
            {
                _currentInteractable.Value.OnDefocus();
                _currentInteractable.Value = null;
                return sleepIntervalMs * msToSec;
            }

            if (distSqr <= nearSqr) return nearIntervalMs * msToSec;
            if (distSqr <= farSqr) return farIntervalMs * msToSec;
            return veryFarIntervalMs * msToSec;
        }

        private void PerformDetection()
        {
            // Lazy self-heal: re-resolve when the bound system died or none was found at Start
            // (script execution order, late spawn, additive scene still loading).
            if (!HasAliveSystem()) ResolveOrDeferSystemBinding();

            _losCheckCount = 0;
            if (detectionMode == DetectionMode.SpatialHash && _system?.SpatialGrid != null)
                PerformSpatialHashDetection();
            else if (detectionMode == DetectionMode.Physics2D)
                PerformPhysics2DDetection();
            else
                PerformPhysics3DDetection();
        }

        /// <summary>
        /// True when <see cref="_system"/> references a live system. A destroyed system is treated
        /// as unbound so the next resolve can pick a replacement instead of querying stale state.
        /// Main thread only (Unity object lifetime checks).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool HasAliveSystem()
        {
            if (_system == null) return false;
            if (_system is UnityEngine.Object systemObject && systemObject == null)
            {
                _system = null;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Resolves the system from the serialized reference, then the explicit static registry
        /// never scans the scene. Defers to <see cref="InteractionSystem.SystemRegistered"/>
        /// when no system exists yet. Main thread only.
        /// </summary>
        private void ResolveOrDeferSystemBinding()
        {
            if (HasAliveSystem()) return;

            _system = interactionSystem != null ? interactionSystem : InteractionSystem.ResolveDefault();
            if (HasAliveSystem()) return;

            if (!_awaitingSystemRegistration)
            {
                if (_systemRegisteredHandler == null)
                    _systemRegisteredHandler = HandleSystemRegisteredForBinding;
                _awaitingSystemRegistration = true;
                InteractionSystem.SystemRegistered += _systemRegisteredHandler;
            }
        }

        private void EndAwaitingSystemRegistration()
        {
            if (!_awaitingSystemRegistration) return;
            _awaitingSystemRegistration = false;
            InteractionSystem.SystemRegistered -= _systemRegisteredHandler;
        }

        private void HandleSystemRegisteredForBinding(InteractionSystem system)
        {
            EndAwaitingSystemRegistration();
            if (HasAliveSystem()) return;
            ResolveOrDeferSystemBinding();
        }

        private void PerformSpatialHashDetection()
        {
            bool is2D = _system.Is2DMode;
            Vector3 originPos = detectionOrigin.position + detectionOrigin.TransformDirection(detectionOffset);
            Vector3 originFwd = is2D ? (Vector3)((Vector2)detectionOrigin.right) : detectionOrigin.forward;

            int count = CollectCandidates(originPos);

            _nearbyCount = 0;

            for (int i = 0; i < count; i++)
            {
                IInteractable interactable = _system.GetInteractable(_slotQueryBuffer[i]);
                if (!IsValidInteractable(interactable)) continue;
                if (!interactable.CanInteract(_cachedInstigator)) continue;
                if ((interactable.Channel & channelMask) == 0) continue;

                Vector3 targetPos = interactable.Position;
                Vector3 diff = targetPos - originPos;
                float distSqr = is2D
                    ? diff.x * diff.x + diff.y * diff.y
                    : diff.sqrMagnitude;

                if (interactable.AutoInteract)
                {
                    TryAutoInteract(interactable, distSqr);
                    continue;
                }

                float interactDistSqr = interactable.InteractionDistance * interactable.InteractionDistance;
                if (distSqr > interactDistSqr) continue;

                float dist = math.sqrt(distSqr);
                Vector3 dir = dist > 0.001f ? diff / dist : originFwd;

                MonoBehaviour mb = interactable as MonoBehaviour;
                Transform targetTransform = mb != null ? mb.transform : null;
                if (is2D
                    ? CheckLos2D(new Vector2(originPos.x, originPos.y), new Vector2(dir.x, dir.y), dist, targetTransform, interactable)
                    : CheckLos3D(originPos, dir, dist, targetTransform, interactable))
                    continue;

                float dot = Vector3.Dot(originFwd, dir);
                float score = interactable.Priority * priorityWeight + dot * angleWeight - (dist / detectionRadius) * distanceWeight;

                if (_nearbyCount < _nearbySortBuffer.Length)
                    _nearbySortBuffer[_nearbyCount++] = new InteractionCandidate(interactable, score, distSqr);
            }

            SortCandidatesByScore();
            ApplyNearbyAndBest();
        }

        /// <summary>
        /// Ranks scored candidates in place, best first. Shared by the detection paths so the
        /// visibility pass always sees a deterministic order.
        /// </summary>
        private void SortCandidatesByScore()
        {
            if (_nearbyCount > 32)
            {
                QuickSortByScore(_nearbySortBuffer, 0, _nearbyCount - 1);
                return;
            }

            for (int i = 1; i < _nearbyCount; i++)
            {
                InteractionCandidate key = _nearbySortBuffer[i];
                int j = i - 1;
                while (j >= 0 && _nearbySortBuffer[j].Score < key.Score)
                {
                    _nearbySortBuffer[j + 1] = _nearbySortBuffer[j];
                    j--;
                }

                _nearbySortBuffer[j + 1] = key;
            }
        }

        /// <summary>
        /// Fills the slot buffer in one grid walk. A single walk is the fastest option and is exact
        /// while the result fits: traversal order cannot drop a target if nothing is dropped at all.
        /// Only a saturated buffer falls back to a per-tier walk, where each tier costs another pass
        /// over the same cells but guarantees the highest priority band is collected first.
        /// </summary>
        private int CollectCandidates(Vector3 origin)
        {
            int capacity = _slotQueryBuffer.Length;
            int count = _system.QuerySlots(origin, detectionRadius, _slotQueryBuffer, capacity, uint.MaxValue);
            if (count < capacity)
            {
                return count;
            }

            int written = 0;
            uint pending = _system.OccupiedTiers;
            while (pending != 0 && written < capacity)
            {
                uint layer = HighestTierLayer(pending);
                pending &= ~layer;

                int budget = capacity - written;
                int got = _system.QuerySlots(origin, detectionRadius, _tierScratch, budget, layer);
                if (got <= 0)
                {
                    continue;
                }

                Array.Copy(_tierScratch, 0, _slotQueryBuffer, written, got);
                written += got;
            }

            return written;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint HighestTierLayer(uint mask)
        {
            int tier = InteractionSystem.PriorityTierCount - 1;
            while ((mask & (1u << tier)) == 0)
            {
                tier--;
            }

            return 1u << tier;
        }

        private void PerformPhysics3DDetection()
        {
            Vector3 originPos = detectionOrigin.position + detectionOrigin.TransformDirection(detectionOffset);
            int count = Physics.OverlapSphereNonAlloc(
                originPos, detectionRadius, _colliderBuffer3D, interactableLayer);


            _nearbyCount = 0;
            EnsureSortBufferCapacity(count);

            Vector3 originFwd = detectionOrigin.forward;
            float radiusSqr = detectionRadius * detectionRadius;

            for (int i = 0; i < count; i++)
            {
                Collider col = _colliderBuffer3D[i];
                if (col == null) continue;

                IInteractable interactable = GetCachedInteractable3D(col);
                if (!IsValidInteractable(interactable)) continue;
                if (!interactable.CanInteract(_cachedInstigator)) continue;
                if ((interactable.Channel & channelMask) == 0) continue;

                Vector3 targetPos = interactable.Position;
                Vector3 diff = targetPos - originPos;
                float distSqr = diff.sqrMagnitude;

                if (interactable.AutoInteract)
                {
                    TryAutoInteract(interactable, distSqr);
                    continue;
                }

                if (distSqr > radiusSqr) continue;

                float interactDistSqr = interactable.InteractionDistance * interactable.InteractionDistance;
                if (distSqr > interactDistSqr) continue;

                float dist = math.sqrt(distSqr);
                Vector3 dir = dist > 0.001f ? diff / dist : originFwd;

                if (CheckLos3D(originPos, dir, dist, col.transform, interactable))
                {
                    continue;
                }

                float dot = Vector3.Dot(originFwd, dir);
                float score = interactable.Priority * priorityWeight + dot * angleWeight - (dist / detectionRadius) * distanceWeight;


                if (_nearbyCount < _nearbySortBuffer.Length)
                    _nearbySortBuffer[_nearbyCount++] = new InteractionCandidate(interactable, score, distSqr);
            }

            SortCandidatesByScore();
            ApplyNearbyAndBest();
        }

        private void PerformPhysics2DDetection()
        {
            Vector2 origin2D = detectionOrigin.position + detectionOrigin.TransformDirection(detectionOffset);
            _filter2D.layerMask = interactableLayer;
            int count = Physics2D.OverlapCircle(origin2D, detectionRadius, _filter2D, _colliderBuffer2D);


            _nearbyCount = 0;
            EnsureSortBufferCapacity(count);

            Vector2 originFwd = detectionOrigin.right; // 2D typically uses right as forward
            float radiusSqr = detectionRadius * detectionRadius;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = _colliderBuffer2D[i];
                if (col == null) continue;

                IInteractable interactable = GetCachedInteractable2D(col);
                if (!IsValidInteractable(interactable)) continue;
                if (!interactable.CanInteract(_cachedInstigator)) continue;
                if ((interactable.Channel & channelMask) == 0) continue;

                Vector2 targetPos = interactable.Position;
                Vector2 diff = targetPos - origin2D;
                float distSqr = diff.sqrMagnitude;

                if (interactable.AutoInteract)
                {
                    TryAutoInteract(interactable, distSqr);
                    continue;
                }

                if (distSqr > radiusSqr) continue;

                float interactDistSqr = interactable.InteractionDistance * interactable.InteractionDistance;
                if (distSqr > interactDistSqr) continue;

                float dist = math.sqrt(distSqr);
                Vector2 dir = dist > 0.001f ? diff / dist : originFwd;

                if (CheckLos2D(origin2D, dir, dist, col.transform, interactable))
                {
                    continue;
                }

                float dot = Vector2.Dot(originFwd, dir);
                float score = interactable.Priority * priorityWeight + dot * angleWeight - (dist / detectionRadius) * distanceWeight;


                if (_nearbyCount < _nearbySortBuffer.Length)
                    _nearbySortBuffer[_nearbyCount++] = new InteractionCandidate(interactable, score, distSqr);
            }

            SortCandidatesByScore();
            ApplyNearbyAndBest();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EnsureSortBufferCapacity(int candidateCount)
        {
            if (candidateCount > maxInteractables) candidateCount = maxInteractables;
            if (_nearbySortBuffer.Length < candidateCount)
                _nearbySortBuffer = new InteractionCandidate[candidateCount];
            if (_slotQueryBuffer.Length < candidateCount)
                _slotQueryBuffer = new int[candidateCount];
        }

        private void ApplyNearbyAndBest()
        {
            // Candidates arrive already ranked by SortCandidatesByScore and filtered by
            // SortCandidatesByScore, so this only fills the exposed list and picks the focused target.

            // Populate nearby list (capped at maxNearbyCandidates)
            _nearbyCandidates.Clear();
            int cap = _nearbyCount < maxNearbyCandidates ? _nearbyCount : maxNearbyCandidates;
            for (int i = 0; i < cap; i++)
                _nearbyCandidates.Add(_nearbySortBuffer[i]);

            // Clamp cycle index
            if (_cycleIndex >= _nearbyCandidates.Count)
                _cycleIndex = 0;

            // The candidate array is rebuilt every cycle, so a bare index can point at a different
            // object than the one the player cycled to. Re-anchor by identity before reusing it.
            if (_cycleIndex > 0 && _cycleAnchoredIdentity != 0UL)
            {
                for (int i = 0; i < _nearbyCandidates.Count; i++)
                {
                    if (IdentityOf(_nearbyCandidates[i].Interactable) == _cycleAnchoredIdentity)
                    {
                        _cycleIndex = i;
                        break;
                    }
                }
            }

            // Best candidate is either the cycled target (if valid) or top scored
            IInteractable bestCandidate = _nearbyCandidates.Count > 0
                ? _nearbyCandidates[_cycleIndex].Interactable
                : null;

            _cycleAnchoredIdentity = IdentityOf(bestCandidate);
#if DEBUG
            _debugCandidateCount = _nearbyCandidates.Count;
            _debugBestScore = _nearbyCandidates.Count > 0 ? _nearbyCandidates[0].Score : 0f;
#endif

            if (_currentInteractable.Value != bestCandidate)
            {
                _currentInteractable.Value?.OnDefocus();
                _currentInteractable.Value = bestCandidate;
                bestCandidate?.OnFocus();
            }

            OnNearbyInteractablesChanged?.Invoke(_nearbyCandidates);
        }

        private static ulong IdentityOf(IInteractable item)
        {
            if (item == null) return 0UL;
            if (item is IInteractionStableIdentity identity && identity.HasStableId) return identity.StableIdHash;
            if (item is UnityEngine.Object unityObject) return UnityObjectId.Of(unityObject);
            return 0UL;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool IsObstructed3D(Vector3 origin, Vector3 dir, float dist, Transform targetTransform)
        {
            int hitCount = Physics.RaycastNonAlloc(origin, dir, _raycastHits3D, dist, obstructionLayer, QueryTriggerInteraction.Collide);

            for (int h = 0; h < hitCount; h++)
            {
                Transform hit = _raycastHits3D[h].transform;
                if (hit.IsChildOf(detectionOrigin)) continue;
                if (targetTransform != null && (hit == targetTransform || hit.IsChildOf(targetTransform))) continue;
                return true;
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool IsObstructed2D(Vector2 origin, Vector2 dir, float dist, Transform targetTransform)
        {
            _filter2D.layerMask = obstructionLayer;
            int hitCount = Physics2D.Raycast(origin, dir, _filter2D, _raycastHits2D, dist);

            for (int h = 0; h < hitCount; h++)
            {
                Transform hit = _raycastHits2D[h].transform;
                if (hit.IsChildOf(detectionOrigin)) continue;
                if (targetTransform != null && (hit == targetTransform || hit.IsChildOf(targetTransform))) continue;
                return true;
            }
            return false;
        }

        private bool CheckLos3D(Vector3 origin, Vector3 dir, float dist, Transform targetTransform, IInteractable interactable)
        {
            if (maxLosChecksPerFrame > 0 && _losCheckCount >= maxLosChecksPerFrame)
                return blockWhenLosBudgetExceeded;

            if (useLosSpatialCache && interactable is MonoBehaviour mb)
            {
                ulong key = UnityObjectId.Of(mb);
                if (_losCache.TryGetValue(key, out var entry))
                {
                    if ((entry.CachedPosition - interactable.Position).sqrMagnitude < 0.0001f
                        && (entry.CachedOrigin - origin).sqrMagnitude < 0.0001f
                        && Time.time - entry.CachedTime < 0.5f)
                        return entry.IsObstructed;
                }
            }

            _losCheckCount++;
            bool obstructed = IsObstructed3D(origin, dir, dist, targetTransform);

            if (useLosSpatialCache && interactable is MonoBehaviour mb2)
            {
                ulong key = UnityObjectId.Of(mb2);
                StoreLosCache(key, obstructed, interactable.Position, origin);
            }

            return obstructed;
        }

        private bool CheckLos2D(Vector2 origin, Vector2 dir, float dist, Transform targetTransform, IInteractable interactable)
        {
            if (maxLosChecksPerFrame > 0 && _losCheckCount >= maxLosChecksPerFrame)
                return blockWhenLosBudgetExceeded;

            if (useLosSpatialCache && interactable is MonoBehaviour mb)
            {
                ulong key = UnityObjectId.Of(mb);
                if (_losCache.TryGetValue(key, out var entry))
                {
                    if ((entry.CachedPosition - (Vector3)interactable.Position).sqrMagnitude < 0.0001f
                        && (entry.CachedOrigin - (Vector3)origin).sqrMagnitude < 0.0001f
                        && Time.time - entry.CachedTime < 0.5f)
                        return entry.IsObstructed;
                }
            }

            _losCheckCount++;
            bool obstructed = IsObstructed2D(origin, dir, dist, targetTransform);

            if (useLosSpatialCache && interactable is MonoBehaviour mb2)
            {
                ulong key = UnityObjectId.Of(mb2);
                StoreLosCache(key, obstructed, interactable.Position, origin);
            }

            return obstructed;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void StoreLosCache(ulong key, bool obstructed, Vector3 position, Vector3 origin)
        {
            if (!_losCache.ContainsKey(key) && _losCache.Count >= maxInteractables)
                return;

            _losCache[key] = new LosCacheEntry
            {
                IsObstructed = obstructed,
                CachedPosition = position,
                CachedOrigin = origin,
                CachedTime = Time.time
            };
        }

        private void TryAutoInteract(IInteractable interactable, float distSqr)
        {
            float autoDistSqr = interactable.InteractionDistance * interactable.InteractionDistance;
            if (distSqr > autoDistSqr)
            {
                return;
            }

            ulong key = GetInteractableCacheKey(interactable);
            if (key != 0 && autoInteractMinIntervalMs > 0f)
            {
                float currentTime = Time.time;
                if (_autoInteractTimes.TryGetValue(key, out float lastTime)
                    && currentTime - lastTime < autoInteractMinIntervalMs * 0.001f)
                {
                    return;
                }

                if (_autoInteractTimes.Count < maxInteractables || _autoInteractTimes.ContainsKey(key))
                {
                    _autoInteractTimes[key] = currentTime;
                }
            }

            TryAutoInteractAsync(interactable).Forget();
        }

        private async UniTask TryAutoInteractAsync(IInteractable interactable)
        {
            try
            {
                await interactable.TryInteractAsync(_cachedInstigator, null, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Log.Error(
                    ex,
                    $"[InteractionDetector] Interaction failed on '{name}'.");
            }
        }

        private static ulong GetInteractableCacheKey(IInteractable interactable)
        {
            if (interactable is MonoBehaviour mb && mb != null)
            {
                return UnityObjectId.Of(mb);
            }

            return unchecked((ulong)(interactable?.GetHashCode() ?? 0));
        }

        private static void QuickSortByScore(InteractionCandidate[] arr, int left, int right)
        {
            if (left >= right) return;
            int mid = (left + right) / 2;
            if (arr[left].Score < arr[mid].Score) { var t = arr[left]; arr[left] = arr[mid]; arr[mid] = t; }
            if (arr[left].Score < arr[right].Score) { var t = arr[left]; arr[left] = arr[right]; arr[right] = t; }
            if (arr[mid].Score < arr[right].Score) { var t = arr[mid]; arr[mid] = arr[right]; arr[right] = t; }
            float pivot = arr[right].Score;
            int i = left - 1;
            for (int j = left; j < right; j++)
            {
                if (arr[j].Score >= pivot) { i++; var t = arr[i]; arr[i] = arr[j]; arr[j] = t; }
            }
            var ts = arr[i + 1]; arr[i + 1] = arr[right]; arr[right] = ts;
            int partition = i + 1;
            QuickSortByScore(arr, left, partition - 1);
            QuickSortByScore(arr, partition + 1, right);
        }

        /// <summary>
        /// Bounded insert for the collider-to-interactable cache. The cache only accelerates
        /// GetComponent lookups, so dropping it under pressure is always safe; keeping it unbounded
        /// is not, because a player streaming through an open world would grow it without limit.
        /// </summary>
        private void StoreComponentCache(ulong id, IInteractable interactable)
        {
            if (_componentCache.Count >= maxInteractables * ComponentCacheOverscan)
            {
                _componentCache.Clear();
            }

            _componentCache[id] = interactable;
        }

        private IInteractable GetCachedInteractable3D(Collider col)
        {
            ulong id = UnityObjectId.Of(col);
            if (_componentCache.TryGetValue(id, out IInteractable cached))
            {
                if (cached is UnityEngine.Object obj && obj == null)
                {
                    _componentCache.Remove(id);
                    return null;
                }
                return cached;
            }
            IInteractable interactable = col.GetComponent<IInteractable>();
            if (interactable != null)
            {
                StoreComponentCache(id, interactable);
            }

            return interactable;
        }

        private IInteractable GetCachedInteractable2D(Collider2D col)
        {
            ulong id = UnityObjectId.Of(col);
            if (_componentCache.TryGetValue(id, out IInteractable cached))
            {
                if (cached is UnityEngine.Object obj && obj == null)
                {
                    _componentCache.Remove(id);
                    return null;
                }
                return cached;
            }
            IInteractable interactable = col.GetComponent<IInteractable>();
            if (interactable != null)
            {
                StoreComponentCache(id, interactable);
            }

            return interactable;
        }

        public void TryInteract()
        {
            IInteractable target = _currentInteractable.Value;
            if (!IsValidInteractable(target)) return;
            if (target.IsInteractable)
                PublishInteractionCommandAsync(new InteractionCommand(target, instigator: _cachedInstigator, worldId: _system?.WorldId ?? 0)).Forget();
        }

        public void TryInteract(string actionId)
        {
            IInteractable target = _currentInteractable.Value;
            if (!IsValidInteractable(target)) return;
            if (target.IsInteractable)
                PublishInteractionCommandAsync(new InteractionCommand(target, actionId, _cachedInstigator, _system?.WorldId ?? 0)).Forget();
        }

        public void TryInteractAll()
        {
            for (int i = 0; i < _nearbyCandidates.Count; i++)
            {
                var interactable = _nearbyCandidates[i].Interactable;
                if (IsValidInteractable(interactable) && interactable.IsInteractable)
                    PublishInteractionCommandAsync(new InteractionCommand(interactable, instigator: _cachedInstigator, worldId: _system?.WorldId ?? 0)).Forget();
            }
        }

        public void TryInteractAll(string actionId)
        {
            for (int i = 0; i < _nearbyCandidates.Count; i++)
            {
                var interactable = _nearbyCandidates[i].Interactable;
                if (IsValidInteractable(interactable) && interactable.IsInteractable)
                    PublishInteractionCommandAsync(new InteractionCommand(interactable, actionId, _cachedInstigator, _system?.WorldId ?? 0)).Forget();
            }
        }

        private async UniTask PublishInteractionCommandAsync(InteractionCommand command)
        {
            try
            {
                await Router.Default.PublishAsync(command).AsUniTask();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Log.Error(
                    ex,
                    $"[InteractionDetector] Target selection failed on '{name}'.");
            }
        }

        public void CycleTarget(int direction)
        {
            if (_nearbyCandidates.Count <= 1) return;

            _currentInteractable.Value?.OnDefocus();

            _cycleIndex = ((_cycleIndex + direction) % _nearbyCandidates.Count + _nearbyCandidates.Count) % _nearbyCandidates.Count;

            var next = _nearbyCandidates[_cycleIndex].Interactable;
            _currentInteractable.Value = next;
            next?.OnFocus();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (detectionOrigin == null) return;

            Vector3 center = detectionOrigin.position + detectionOrigin.TransformDirection(detectionOffset);
            Gizmos.color = new Color(0, 1, 0, 0.3f);
            Gizmos.DrawWireSphere(center, detectionRadius);

            IInteractable current = _currentInteractable.Value;
            if (IsValidInteractable(current))
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(center, current.Position);
            }
        }
#endif

#if DEBUG
        private static readonly GUIContent s_windowTitle = new("Interaction Debug");
        private static GUIStyle s_boxStyle;
        private static GUIStyle s_labelStyle;
        private static GUIStyle s_targetLabelStyle;
        private static bool s_stylesInitialized;
        private Rect _guiRect = new(10, 10, 380, 450);

        private static void InitStyles()
        {
            if (s_stylesInitialized) return;

            s_boxStyle = new GUIStyle(GUI.skin.window)
            {
                padding = new RectOffset(8, 8, 20, 8)
            };

            s_labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true
            };

            s_targetLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.3f, 1f, 0.5f) }
            };

            s_stylesInitialized = true;
        }

        private void OnGUI()
        {
            if (!showDebugGUI) return;

            InitStyles();

            _guiRect = GUI.Window(unchecked((int)UnityObjectId.Of(this)), _guiRect, DrawDebugWindow, s_windowTitle, s_boxStyle);
        }

        private void DrawDebugWindow(int windowId)
        {
            IInteractable target = _currentInteractable.Value;
            string targetName = target is MonoBehaviour targetBehaviour ? targetBehaviour.name : target?.ToString() ?? "None";
            string targetPrompt = target?.InteractionPrompt ?? "-";

            GUILayout.BeginHorizontal();
            GUILayout.Label("Target: ", s_labelStyle, GUILayout.Width(50));
            GUILayout.Label(targetName, s_targetLabelStyle);
            GUILayout.EndHorizontal();

            if (target != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Prompt: ", s_labelStyle, GUILayout.Width(50));
                GUILayout.Label(targetPrompt, s_labelStyle);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("State: ", s_labelStyle, GUILayout.Width(50));
                GUILayout.Label(target.CurrentState.ToString(), s_labelStyle);
                GUILayout.Label(" | Can Interact: ", s_labelStyle);
                GUILayout.Label(target.IsInteractable ? "Yes" : "No", s_labelStyle);
                GUILayout.EndHorizontal();

                if (target.InteractionProgress > 0f)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Progress: ", s_labelStyle, GUILayout.Width(50));
                    GUILayout.Label(target.InteractionProgress.ToString("P0"), s_labelStyle);
                    GUILayout.EndHorizontal();
                }

                var actions = target.Actions;
                if (actions.Count > 0)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Actions: ", s_labelStyle, GUILayout.Width(50));
                    for (int i = 0; i < actions.Count; i++)
                    {
                        if (i > 0) GUILayout.Label(" | ", s_labelStyle);
                        var a = actions[i];
                        GUILayout.Label(string.IsNullOrEmpty(a.InputHint) ? a.DisplayText : $"{a.InputHint}: {a.DisplayText}", s_labelStyle);
                    }
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Mode: ", s_labelStyle, GUILayout.Width(50));
            GUILayout.Label(detectionMode.ToString(), s_labelStyle);
            GUILayout.Label(" | Channel: ", s_labelStyle);
            GUILayout.Label(channelMask.ToString(), s_labelStyle);
            GUILayout.EndHorizontal();

            // Nearby candidates
            if (_nearbyCandidates.Count > 0)
            {
                GUILayout.Space(4);
                GUILayout.Label($"Nearby ({_nearbyCandidates.Count}):", s_labelStyle);
                int displayCount = _nearbyCandidates.Count < 8 ? _nearbyCandidates.Count : 8;
                for (int i = 0; i < displayCount; i++)
                {
                    var c = _nearbyCandidates[i];
                    string name = c.Interactable is MonoBehaviour mb ? mb.name : "?";
                    string marker = i == _cycleIndex ? " >" : "  ";
                    GUILayout.Label($"{marker} {name}  (Score: {c.Score:F1})", s_labelStyle);
                }
                if (_nearbyCandidates.Count > 8)
                    GUILayout.Label($"  ... +{_nearbyCandidates.Count - 8} more", s_labelStyle);
            }

            GUILayout.Space(8);
            GUILayout.Label("Detection Log:", s_labelStyle);
            GUILayout.Label("Candidates: " + _debugCandidateCount, s_labelStyle);
            GUILayout.Label("Best score: " + _debugBestScore.ToString("F1"), s_labelStyle);
            GUILayout.Label("Cycle index: " + _cycleIndex, s_labelStyle);

            GUI.DragWindow(new Rect(0, 0, 380, 20));
        }
#endif
    }
}
