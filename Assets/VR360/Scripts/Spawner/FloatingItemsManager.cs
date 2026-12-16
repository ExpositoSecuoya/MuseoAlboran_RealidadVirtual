using System.Collections.Generic;
using UnityEngine;

namespace QuestFloatingItems
{
    public class FloatingItemsManager : MonoBehaviour
    {
        private enum ItemLifecycleState
        {
            FadingIn,
            Active,
            FadingOut
        }

        public enum MovementMode
        {
            SineMovement,
            BubbleMovement,
            BoidMovement
        }

        [System.Serializable]
        public struct SineAxisSettings
        {
            public float amplitude;
            public float frequency;
            public float phaseOffset;
        }
        //Los headers se gestionan desde Scripts/Editor/FloatinItemsManagerEditor

        [TextArea(3, 5)]
        [SerializeField] private string info = "";
        [Tooltip("Source GameObjects/prefabs chosen in the Inspector.")]
        [SerializeField] private List<GameObject> sourceObjects = new List<GameObject>();
        [Tooltip("True: spawn progressively using SpawnSingleItem() and spawnRate. False: spawn spawnCount items at once.")]
        [SerializeField] private bool constantSpawn = true;
        [Tooltip("Used when Constant Spawn is false (batch spawn count).")]
        [SerializeField] private int spawnCount = 120;
        [Tooltip("Objects spawned per second when Constant Spawn is true.")]
        [SerializeField] private float spawnRate = 20f;
        [Tooltip("Optional cap when Constant Spawn is true (0 = unlimited while active).")]
        [SerializeField] private int maxActiveItems = 0;
        [Tooltip("Seconds an item stays alive before starting fade-out when Constant Spawn is true (0 = never expires by time).")]
        [SerializeField] private float lifetime = 6f;
        [SerializeField] private bool spawnOnAwake = true;
        [SerializeField] private Vector3 spawnBoundsExtents = new Vector3(1.5f, 0.8f, 1.5f);

        [Tooltip("Seconds to fade _FadeAlpha from 0 to 1 on spawn.")]
        [SerializeField] private float fadeInDuration = 0.5f;
        [Tooltip("Seconds to fade _FadeAlpha from 1 to 0 on despawn.")]
        [SerializeField] private float fadeOutDuration = 0.5f;
        [Tooltip("Debug helper: forces _FadeAlpha to 1 to verify material/shader visibility.")]
        [SerializeField] private bool forceFullAlpha = false;

        [SerializeField] private float minScale = 0.7f;
        [SerializeField] private float maxScale = 1.4f;

        [Tooltip("Selects how spawned objects move over time.")]
        [SerializeField] private MovementMode movementMode = MovementMode.SineMovement;
        [Tooltip("Linear rise speed along the Y axis (units/sec) used in BubbleMovement.")]
        [SerializeField] private float bubbleRiseSpeed = 0.35f;

        [Tooltip("Radius in meters used to find neighboring boids.")]
        [SerializeField] private float boidNeighborRadius = 0.45f;
        [Tooltip("Minimum distance in meters before separation pushes neighbors apart.")]
        [SerializeField] private float boidSeparationRadius = 0.16f;
        [SerializeField] private float boidSeparationWeight = 1.8f;
        [SerializeField] private float boidAlignmentWeight = 1.0f;
        [SerializeField] private float boidCohesionWeight = 1.0f;
        [Tooltip("Pull weight back inside spawnBoundsExtents.")]
        [SerializeField] private float boidBoundsPullWeight = 2.0f;
        [Tooltip("Base cruise speed (m/s) for boids.")]
        [SerializeField] private float boidCruiseSpeed = 0.7f;
        [Tooltip("Maximum speed (m/s) for boids (including hand push).")]
        [SerializeField] private float boidMaxSpeed = 3.5f;
        [Tooltip("How fast boids rotate toward their movement direction (deg/sec).")]
        [SerializeField] private float boidTurnSpeed = 360f;
        [Tooltip("Maximum allowed upward/downward pitch angle in degrees for boid movement (prevents straight up/down travel).")]
        [Range(0f, 89f)]
        [SerializeField] private float boidMaxPitchAngle = 30f;

        [SerializeField] private SineAxisSettings xWave = new SineAxisSettings { amplitude = 0.06f, frequency = 1.2f, phaseOffset = 0.5f };
        [SerializeField] private SineAxisSettings yWave = new SineAxisSettings { amplitude = 0.12f, frequency = 1.6f, phaseOffset = 0.0f };
        [SerializeField] private SineAxisSettings zWave = new SineAxisSettings { amplitude = 0.06f, frequency = 1.1f, phaseOffset = 1.1f };
        [SerializeField] private bool randomizePerItem = true;

        [SerializeField] private List<Transform> trackedHands = new List<Transform>();
        [SerializeField] private float repulsionRadius = 0.15f;
        [SerializeField] private float referenceHandSpeed = 1.5f;
        [SerializeField] private float minPushSpeed = 0.6f;
        [SerializeField] private float maxPushSpeed = 5.0f;
        [SerializeField] private float deceleration = 3.5f;
        [SerializeField] private float stopSpeedThreshold = 0.01f;

        [Tooltip("Transforms acting as repeller points in world space.")]
        [SerializeField] private List<Transform> repellers = new List<Transform>();
        [Tooltip("Distance from a repeller where repulsion is strongest and items will not spawn.")]
        [SerializeField] private float repellerRadius = 0.35f;
        [Tooltip("Additional distance extending beyond Repulsion Radius over which repeller push gradually fades to zero.")]
        [SerializeField] private float repellerExtent = 0.65f;
        [Tooltip("Push speed (m/s) applied at full repeller strength.")]
        [SerializeField] private float repellerPushSpeed = 2.0f;

        private sealed class FloatingItemData
        {
            public Transform transform;
            public Renderer[] renderers;
            public Collider[] colliders;
            public Vector3 basePosition;
            public Vector3 pushVelocity;
            public Vector3 boidVelocity;
            public float ampX, freqX, phaseX;
            public float ampY, freqY, phaseY;
            public float ampZ, freqZ, phaseZ;
            public float bubbleSpeed;
            public float alpha;
            public float lastAppliedAlpha;
            public float age;
            public float fadeTimer;
            public ItemLifecycleState state;
        }

        private readonly List<FloatingItemData> _items = new List<FloatingItemData>(256);
        private readonly List<Vector3> _prevHandPositions = new List<Vector3>(8);
        private readonly List<float> _handSpeeds = new List<float>(8);
        private readonly List<bool> _handInitialized = new List<bool>(8);

        private MaterialPropertyBlock _propertyBlock;
        private bool _isSpawningActive;
        private float _spawnAccumulator;
        private int _nextTemplateIndex;

        private static readonly int FadeAlphaId = Shader.PropertyToID("_FadeAlpha");

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();

            if (spawnOnAwake)
            {
                StartSpawningObjects();
            }
        }

        [ContextMenu("Start Spawning Objects")]
        public void StartSpawningObjects()
        {
            if (sourceObjects == null || sourceObjects.Count == 0)
            {
                return;
            }

            _spawnAccumulator = 0f;

            if (constantSpawn)
            {
                _isSpawningActive = true;
            }
            else
            {
                _isSpawningActive = false;
                int toSpawn = Mathf.Max(0, spawnCount);
                for (int i = 0; i < toSpawn; i++)
                {
                    SpawnSingleItem();
                }
            }
        }

        [ContextMenu("Stop Spawning Objects")]
        public void StopRateSpawning()
        {
            _isSpawningActive = false;
            _spawnAccumulator = 0f;
        }

        [ContextMenu("Despawn Objects")]
        public void DeSpawnObjects()
        {
            _isSpawningActive = false;
            _spawnAccumulator = 0f;

            for (int i = 0; i < _items.Count; i++)
            {
                BeginFadeOut(_items[i]);
            }
        }

        [ContextMenu("Clear Objects")]
        public void ClearItemsImmediate()
        {
            _isSpawningActive = false;
            _spawnAccumulator = 0f;

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (_items[i].transform != null)
                {
                    Destroy(_items[i].transform.gameObject);
                }
            }

            _items.Clear();
        }

        private void BeginFadeOut(FloatingItemData item)
        {
            if (item == null || item.state == ItemLifecycleState.FadingOut)
            {
                return;
            }

            item.state = ItemLifecycleState.FadingOut;
            item.fadeTimer = 0f;
        }

        private bool IsInsideAnyRepellerRadius(Vector3 worldPos)
        {
            if (repellers == null || repellers.Count == 0 || repellerRadius <= 0f)
            {
                return false;
            }

            float innerRadiusSq = repellerRadius * repellerRadius;
            for (int r = 0; r < repellers.Count; r++)
            {
                Transform repeller = repellers[r];
                if (repeller == null)
                {
                    continue;
                }

                if ((worldPos - repeller.position).sqrMagnitude < innerRadiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryFindValidSpawnPosition(out Vector3 spawnPos)
        {
            const int maxAttempts = 16;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                Vector3 offset = new Vector3(
                    Random.Range(-spawnBoundsExtents.x, spawnBoundsExtents.x),
                    Random.Range(-spawnBoundsExtents.y, spawnBoundsExtents.y),
                    Random.Range(-spawnBoundsExtents.z, spawnBoundsExtents.z)
                );

                Vector3 candidate = transform.position + offset;
                if (!IsInsideAnyRepellerRadius(candidate))
                {
                    spawnPos = candidate;
                    return true;
                }
            }

            spawnPos = transform.position;
            return false;
        }

        private Vector3 ComputeRepellerPush(Vector3 itemPos)
        {
            if (repellers == null || repellers.Count == 0 || repellerPushSpeed <= 0f)
            {
                return Vector3.zero;
            }

            float innerRadius = Mathf.Max(0f, repellerRadius);
            float extent = Mathf.Max(0f, repellerExtent);
            float outerRadius = innerRadius + extent;
            if (outerRadius <= 0.0001f)
            {
                return Vector3.zero;
            }

            float outerRadiusSq = outerRadius * outerRadius;
            Vector3 totalPush = Vector3.zero;

            for (int r = 0; r < repellers.Count; r++)
            {
                Transform repeller = repellers[r];
                if (repeller == null)
                {
                    continue;
                }

                Vector3 away = itemPos - repeller.position;
                float distSq = away.sqrMagnitude;
                if (distSq > outerRadiusSq)
                {
                    continue;
                }

                float dist = Mathf.Sqrt(distSq);
                Vector3 dir = dist > 0.0001f ? away / dist : Vector3.up;

                float strength;
                if (dist <= innerRadius || extent <= 0.0001f)
                {
                    strength = 1f;
                }
                else
                {
                    float normalizedIntoExtent = Mathf.Clamp01((dist - innerRadius) / extent);
                    strength = 1f - normalizedIntoExtent;
                }

                totalPush += dir * (repellerPushSpeed * strength);
            }

            return totalPush;
        }

        public void SpawnSingleItem()
        {
            if (sourceObjects == null || sourceObjects.Count == 0)
            {
                return;
            }

            if (constantSpawn && maxActiveItems > 0 && _items.Count >= maxActiveItems)
            {
                return;
            }

            if (!TryFindValidSpawnPosition(out Vector3 spawnPos))
            {
                return;
            }

            GameObject template = null;
            int templateCount = sourceObjects.Count;
            for (int attempt = 0; attempt < templateCount; attempt++)
            {
                int idx = (_nextTemplateIndex + attempt) % templateCount;
                if (sourceObjects[idx] != null)
                {
                    template = sourceObjects[idx];
                    _nextTemplateIndex = (idx + 1) % templateCount;
                    break;
                }
            }

            if (template == null)
            {
                return;
            }

            GameObject instance = Instantiate(template, spawnPos, Quaternion.identity, transform);
            instance.name = $"{template.name}_Float_{_items.Count}";

            float uniformScale = Random.Range(minScale, maxScale);
            instance.transform.localScale = Vector3.one * uniformScale;

            // Ensure physics transforms/colliders reflect the newly spawned position and scale immediately.
            Physics.SyncTransforms();

            bool hasFadeIn = fadeInDuration > 0.0001f;
            float initialAlpha = hasFadeIn ? 0f : 1f;

            Vector3 initialDir = Random.onUnitSphere;
            if (initialDir.sqrMagnitude < 0.0001f)
            {
                initialDir = Vector3.forward;
            }

            FloatingItemData data = new FloatingItemData
            {
                transform = instance.transform,
                renderers = instance.GetComponentsInChildren<Renderer>(includeInactive: true),
                colliders = instance.GetComponentsInChildren<Collider>(includeInactive: false),
                basePosition = spawnPos,
                pushVelocity = Vector3.zero,
                boidVelocity = initialDir * Mathf.Max(0.05f, boidCruiseSpeed),
                ampX = randomizePerItem ? xWave.amplitude * Random.Range(0.75f, 1.25f) : xWave.amplitude,
                freqX = randomizePerItem ? xWave.frequency * Random.Range(0.75f, 1.25f) : xWave.frequency,
                phaseX = randomizePerItem ? Random.Range(0f, Mathf.PI * 2f) : xWave.phaseOffset,
                ampY = randomizePerItem ? yWave.amplitude * Random.Range(0.75f, 1.25f) : yWave.amplitude,
                freqY = randomizePerItem ? yWave.frequency * Random.Range(0.75f, 1.25f) : yWave.frequency,
                phaseY = randomizePerItem ? Random.Range(0f, Mathf.PI * 2f) : yWave.phaseOffset,
                ampZ = randomizePerItem ? zWave.amplitude * Random.Range(0.75f, 1.25f) : zWave.amplitude,
                freqZ = randomizePerItem ? zWave.frequency * Random.Range(0.75f, 1.25f) : zWave.frequency,
                phaseZ = randomizePerItem ? Random.Range(0f, Mathf.PI * 2f) : zWave.phaseOffset,
                bubbleSpeed = randomizePerItem ? bubbleRiseSpeed * Random.Range(0.75f, 1.25f) : bubbleRiseSpeed,
                alpha = initialAlpha,
                lastAppliedAlpha = -1f,
                age = 0f,
                fadeTimer = 0f,
                state = hasFadeIn ? ItemLifecycleState.FadingIn : ItemLifecycleState.Active
            };

            ApplyFadeAlpha(data, force: true);
            _items.Add(data);
        }

        private static bool TryGetClosestPoint(Collider col, Vector3 point, out Vector3 closestPoint)
        {
            if (col == null || !col.enabled)
            {
                closestPoint = point;
                return false;
            }

            // Collider.ClosestPoint supports Box, Sphere, Capsule, and convex MeshColliders.
            if (col is MeshCollider meshCol && !meshCol.convex)
            {
                closestPoint = col.ClosestPointOnBounds(point);
                return true;
            }

            closestPoint = col.ClosestPoint(point);
            return true;
        }

        private bool TryCheckHandCollision(FloatingItemData item, Vector3 currentPos, Vector3 handPos, float radiusSq, out Vector3 awayDir)
        {
            if (item.colliders != null && item.colliders.Length > 0)
            {
                bool foundCloser = false;
                float bestDistSq = float.MaxValue;
                Vector3 bestClosestPt = currentPos;

                for (int c = 0; c < item.colliders.Length; c++)
                {
                    if (!TryGetClosestPoint(item.colliders[c], handPos, out Vector3 closestPt))
                    {
                        continue;
                    }

                    float distSq = (closestPt - handPos).sqrMagnitude;
                    if (distSq <= radiusSq && distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestClosestPt = closestPt;
                        foundCloser = true;
                    }
                }

                if (foundCloser)
                {
                    awayDir = bestClosestPt - handPos;
                    if (awayDir.sqrMagnitude < 0.000001f)
                    {
                        awayDir = currentPos - handPos;
                    }

                    if (awayDir.sqrMagnitude < 0.000001f)
                    {
                        awayDir = Vector3.up;
                    }
                    else
                    {
                        awayDir.Normalize();
                    }

                    return true;
                }

                awayDir = Vector3.zero;
                return false;
            }

            // Fallback if the prefab has no Collider component attached
            awayDir = currentPos - handPos;
            if (awayDir.sqrMagnitude <= radiusSq)
            {
                if (awayDir.sqrMagnitude < 0.000001f)
                {
                    awayDir = Vector3.up;
                }
                else
                {
                    awayDir.Normalize();
                }

                return true;
            }

            awayDir = Vector3.zero;
            return false;
        }

        private Vector3 ComputeMovementOffset(FloatingItemData item, float time)
        {
            switch (movementMode)
            {
                case MovementMode.BubbleMovement:
                {
                    float sx = Mathf.Sin(time * item.freqX + item.phaseX) * item.ampX;
                    float sy = item.age * item.bubbleSpeed;
                    float sz = Mathf.Sin(time * item.freqZ + item.phaseZ) * item.ampZ;
                    return new Vector3(sx, sy, sz);
                }

                case MovementMode.BoidMovement:
                    return Vector3.zero;

                case MovementMode.SineMovement:
                default:
                {
                    float sx = Mathf.Sin(time * item.freqX + item.phaseX) * item.ampX;
                    float sy = Mathf.Sin(time * item.freqY + item.phaseY) * item.ampY;
                    float sz = Mathf.Sin(time * item.freqZ + item.phaseZ) * item.ampZ;
                    return new Vector3(sx, sy, sz);
                }
            }
        }

        private void StepBoids(float dt)
        {
            int count = _items.Count;
            if (count == 0)
            {
                return;
            }

            float neighborRadius = Mathf.Max(0.01f, boidNeighborRadius);
            float neighborRadiusSq = neighborRadius * neighborRadius;
            float sepRadius = Mathf.Clamp(boidSeparationRadius, 0.005f, neighborRadius);
            float sepRadiusSq = sepRadius * sepRadius;

            Vector3 center = transform.position;
            Vector3 boundsMin = center - spawnBoundsExtents;
            Vector3 boundsMax = center + spawnBoundsExtents;

            for (int i = 0; i < count; i++)
            {
                FloatingItemData self = _items[i];
                if (self.transform == null)
                {
                    continue;
                }

                Vector3 selfPos = self.transform.position;
                Vector3 sepSum = Vector3.zero;
                Vector3 alignSum = Vector3.zero;
                Vector3 cohSum = Vector3.zero;
                int neighborCount = 0;

                for (int j = 0; j < count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    FloatingItemData other = _items[j];
                    if (other.transform == null)
                    {
                        continue;
                    }

                    Vector3 toOther = other.transform.position - selfPos;
                    float distSq = toOther.sqrMagnitude;
                    if (distSq > neighborRadiusSq || distSq < 0.000001f)
                    {
                        continue;
                    }

                    neighborCount++;
                    alignSum += other.boidVelocity;
                    cohSum += other.transform.position;

                    if (distSq < sepRadiusSq)
                    {
                        float invDist = 1f / Mathf.Sqrt(distSq);
                        Vector3 awayFromNeighbor = (-toOther) * invDist;
                        sepSum += awayFromNeighbor * (1f - (1f / (invDist * sepRadius)));
                    }
                }

                Vector3 steering = Vector3.zero;
                if (neighborCount > 0)
                {
                    float invNeighbors = 1f / neighborCount;
                    Vector3 avgHeading = (alignSum * invNeighbors).normalized;
                    Vector3 avgCenter = cohSum * invNeighbors;
                    Vector3 toCenterDir = (avgCenter - selfPos).normalized;

                    steering += sepSum.normalized * boidSeparationWeight;
                    steering += avgHeading * boidAlignmentWeight;
                    steering += toCenterDir * boidCohesionWeight;
                }

                Vector3 boundsPull = Vector3.zero;
                if (selfPos.x < boundsMin.x) boundsPull.x = boundsMin.x - selfPos.x;
                else if (selfPos.x > boundsMax.x) boundsPull.x = boundsMax.x - selfPos.x;

                if (selfPos.y < boundsMin.y) boundsPull.y = boundsMin.y - selfPos.y;
                else if (selfPos.y > boundsMax.y) boundsPull.y = boundsMax.y - selfPos.y;

                if (selfPos.z < boundsMin.z) boundsPull.z = boundsMin.z - selfPos.z;
                else if (selfPos.z > boundsMax.z) boundsPull.z = boundsMax.z - selfPos.z;

                steering += boundsPull * boidBoundsPullWeight;

                Vector3 desiredVel = self.boidVelocity + steering * dt;
                if (desiredVel.sqrMagnitude < 0.0001f)
                {
                    desiredVel = self.transform.forward * Mathf.Max(0.05f, boidCruiseSpeed);
                }

                desiredVel = ClampVerticalAngle(desiredVel, boidMaxPitchAngle);

                float targetSpeed = Mathf.Clamp(desiredVel.magnitude, 0.05f, Mathf.Max(0.1f, boidCruiseSpeed * 1.4f));
                self.boidVelocity = Vector3.Lerp(self.boidVelocity, desiredVel.normalized * targetSpeed, Mathf.Clamp01(dt * 5f));

                Vector3 combinedVel = self.boidVelocity + self.pushVelocity;
                float maxSpd = Mathf.Max(0.1f, boidMaxSpeed);
                if (combinedVel.sqrMagnitude > maxSpd * maxSpd)
                {
                    combinedVel = combinedVel.normalized * maxSpd;
                }

                self.basePosition += combinedVel * dt;

                // Ease rotation start/stop with speed and angular distance so turning feels natural.
                float combinedSpeedSq = combinedVel.sqrMagnitude;
                const float minTurnSpeed = 0.04f;
                const float fullTurnSpeed = 0.25f;

                if (combinedSpeedSq > minTurnSpeed * minTurnSpeed)
                {
                    float speed = Mathf.Sqrt(combinedSpeedSq);
                    float speedFactor = Mathf.Clamp01((speed - minTurnSpeed) / Mathf.Max(0.01f, fullTurnSpeed - minTurnSpeed));
                    Quaternion targetRot = Quaternion.LookRotation(combinedVel / speed, Vector3.up);
                    float angleRemaining = Quaternion.Angle(self.transform.rotation, targetRot);
                    float angleEase = Mathf.Clamp01(angleRemaining / 35f);
                    float stepDeg = boidTurnSpeed * speedFactor * Mathf.Max(0.15f, angleEase) * dt;

                    self.transform.rotation = Quaternion.RotateTowards(
                        self.transform.rotation,
                        targetRot,
                        stepDeg
                    );
                }
            }
        }

        private void ApplyFadeAlpha(FloatingItemData item, bool force = false)
        {
            if (item.renderers == null || item.renderers.Length == 0)
            {
                return;
            }

            float clampedAlpha = forceFullAlpha ? 1f : Mathf.Clamp01(item.alpha);
            if (!force && Mathf.Abs(clampedAlpha - item.lastAppliedAlpha) < 0.0005f)
            {
                return;
            }

            item.lastAppliedAlpha = clampedAlpha;
            for (int r = 0; r < item.renderers.Length; r++)
            {
                Renderer rend = item.renderers[r];
                if (rend == null)
                {
                    continue;
                }

                rend.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetFloat(FadeAlphaId, clampedAlpha);
                rend.SetPropertyBlock(_propertyBlock);
            }
        }

        private void UpdateHandVelocities(float dt)
        {
            int handCount = trackedHands != null ? trackedHands.Count : 0;

            while (_prevHandPositions.Count < handCount)
            {
                _prevHandPositions.Add(Vector3.zero);
                _handSpeeds.Add(0f);
                _handInitialized.Add(false);
            }

            for (int h = 0; h < handCount; h++)
            {
                Transform hand = trackedHands[h];
                if (hand == null)
                {
                    _handSpeeds[h] = 0f;
                    _handInitialized[h] = false;
                    continue;
                }

                Vector3 currentPos = hand.position;
                if (!_handInitialized[h])
                {
                    _prevHandPositions[h] = currentPos;
                    _handSpeeds[h] = 0f;
                    _handInitialized[h] = true;
                    continue;
                }

                if (dt > 0.0001f)
                {
                    float dist = (currentPos - _prevHandPositions[h]).magnitude;
                    _handSpeeds[h] = dist / dt;
                }

                _prevHandPositions[h] = currentPos;
            }
        }

        private float ComputePushSpeed(float handSpeed)
        {
            float safeRefSpeed = Mathf.Max(0.01f, referenceHandSpeed);
            float proportionalSpeed = (handSpeed / safeRefSpeed) * minPushSpeed;
            float low = Mathf.Min(minPushSpeed, maxPushSpeed);
            float high = Mathf.Max(minPushSpeed, maxPushSpeed);
            return Mathf.Clamp(proportionalSpeed, low, high);
        }

        private Vector3 ClampVerticalAngle(Vector3 velocity, float maxPitchDegrees)
        {
            float sqrMag = velocity.sqrMagnitude;
            if (sqrMag < 0.000001f)
            {
                return velocity;
            }

            float maxAngleRad = Mathf.Clamp(maxPitchDegrees, 0f, 89f) * Mathf.Deg2Rad;
            float maxYRatio = Mathf.Sin(maxAngleRad);

            float mag = Mathf.Sqrt(sqrMag);
            Vector3 dir = velocity / mag;

            if (Mathf.Abs(dir.y) > maxYRatio)
            {
                float signY = Mathf.Sign(dir.y);
                float horizontalLen = Mathf.Sqrt(Mathf.Max(0f, 1f - maxYRatio * maxYRatio));
                Vector2 horiz = new Vector2(dir.x, dir.z);

                if (horiz.sqrMagnitude < 0.000001f)
                {
                    horiz = Vector2.right;
                }
                else
                {
                    horiz.Normalize();
                }

                dir = new Vector3(
                    horiz.x * horizontalLen,
                    signY * maxYRatio,
                    horiz.y * horizontalLen
                ).normalized;
            }

            return dir * mag;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time;

            UpdateHandVelocities(dt);

            if (constantSpawn && _isSpawningActive && spawnRate > 0f)
            {
                _spawnAccumulator += spawnRate * dt;
                int itemsToSpawn = Mathf.FloorToInt(_spawnAccumulator);
                if (itemsToSpawn > 0)
                {
                    _spawnAccumulator -= itemsToSpawn;
                    for (int s = 0; s < itemsToSpawn; s++)
                    {
                        SpawnSingleItem();
                    }
                }
            }

            float radiusSq = repulsionRadius * repulsionRadius;
            int handCount = trackedHands != null ? trackedHands.Count : 0;

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                FloatingItemData item = _items[i];
                if (item.transform == null)
                {
                    _items.RemoveAt(i);
                    continue;
                }

                item.age += dt;

                if (item.state == ItemLifecycleState.FadingIn)
                {
                    item.fadeTimer += dt;
                    float t = fadeInDuration > 0.0001f ? Mathf.Clamp01(item.fadeTimer / fadeInDuration) : 1f;
                    item.alpha = t;
                    if (t >= 1f)
                    {
                        item.state = ItemLifecycleState.Active;
                    }
                }
                else if (item.state == ItemLifecycleState.Active)
                {
                    item.alpha = 1f;
                    if (constantSpawn && lifetime > 0f && item.age >= lifetime)
                    {
                        BeginFadeOut(item);
                    }
                }

                if (item.state == ItemLifecycleState.FadingOut)
                {
                    item.fadeTimer += dt;
                    float t = fadeOutDuration > 0.0001f ? Mathf.Clamp01(item.fadeTimer / fadeOutDuration) : 1f;
                    item.alpha = 1f - t;
                    if (t >= 1f)
                    {
                        ApplyFadeAlpha(item, force: true);
                        Destroy(item.transform.gameObject);
                        _items.RemoveAt(i);
                        continue;
                    }
                }

                if (item.pushVelocity.sqrMagnitude > 0.000001f)
                {
                    if (movementMode != MovementMode.BoidMovement)
                    {
                        item.basePosition += item.pushVelocity * dt;
                    }
                    item.pushVelocity = Vector3.MoveTowards(item.pushVelocity, Vector3.zero, deceleration * dt);

                    if (item.pushVelocity.sqrMagnitude <= stopSpeedThreshold * stopSpeedThreshold)
                    {
                        item.pushVelocity = Vector3.zero;
                    }
                }

                if (movementMode != MovementMode.BoidMovement)
                {
                    item.transform.rotation = Quaternion.Slerp(
                        item.transform.rotation,
                        Quaternion.identity,
                        Mathf.Clamp01(dt * 8f)
                    );
                }

                Vector3 moveOffset = ComputeMovementOffset(item, time);
                Vector3 currentPos = item.basePosition + moveOffset;
                item.transform.position = currentPos;

                Vector3 repellerPush = ComputeRepellerPush(currentPos);
                if (repellerPush.sqrMagnitude > 0.000001f)
                {
                    if (movementMode == MovementMode.BoidMovement)
                    {
                        item.pushVelocity += repellerPush * dt;
                    }
                    else
                    {
                        item.basePosition += repellerPush * dt;
                        currentPos = item.basePosition + moveOffset;
                        item.transform.position = currentPos;
                    }
                }

                for (int h = 0; h < handCount; h++)
                {
                    Transform hand = trackedHands[h];
                    if (hand == null)
                    {
                        continue;
                    }

                    if (TryCheckHandCollision(item, currentPos, hand.position, radiusSq, out Vector3 awayDir))
                    {
                        float scaledSpeed = ComputePushSpeed(_handSpeeds[h]);
                        item.pushVelocity = awayDir * scaledSpeed;
                        break;
                    }
                }

                ApplyFadeAlpha(item);
            }

            if (movementMode == MovementMode.BoidMovement)
            {
                StepBoids(dt);
                for (int i = 0; i < _items.Count; i++)
                {
                    FloatingItemData item = _items[i];
                    if (item.transform != null)
                    {
                        item.transform.position = item.basePosition;
                    }
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.25f);
            Gizmos.DrawWireCube(transform.position, spawnBoundsExtents * 2f);

            if (trackedHands != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.4f);
                for (int i = 0; i < trackedHands.Count; i++)
                {
                    if (trackedHands[i] != null)
                    {
                        Gizmos.DrawWireSphere(trackedHands[i].position, repulsionRadius);
                    }
                }
            }

            if (repellers != null)
            {
                float innerRadius = Mathf.Max(0f, repellerRadius);
                float outerRadius = innerRadius + Mathf.Max(0f, repellerExtent);

                for (int i = 0; i < repellers.Count; i++)
                {
                    if (repellers[i] == null)
                    {
                        continue;
                    }

                    Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.55f);
                    Gizmos.DrawWireSphere(repellers[i].position, innerRadius);

                    Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.3f);
                    Gizmos.DrawWireSphere(repellers[i].position, outerRadius);
                }
            }
        }
    }
}