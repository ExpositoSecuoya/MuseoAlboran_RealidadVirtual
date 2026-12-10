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
            BubbleMovement
        }

        [System.Serializable]
        public struct SineAxisSettings
        {
            public float amplitude;
            public float frequency;
            public float phaseOffset;
        }
        [TextArea(3, 12)]
        [SerializeField] private string comment = "Añade aquí tu texto";
        [Header("Spawn")]
        [SerializeField] private List<GameObject> sourceObjects = new List<GameObject>();
        [Tooltip("Spawn objects Onstart. Otherwise, StartSpawningObjects must be called.")]
        [SerializeField] private bool spawnOnAwake = true;
        [Tooltip("True: Spawnea objetos continuamente usando spawnRate. False: Spawnea spawnCount número de objetos de golpe.")]
        [SerializeField] private bool constantSpawn = true;
        [Tooltip("Used when Constant Spawn is false (batch spawn count).")]
        [SerializeField] private int spawnCount = 120;
        [Tooltip("Objects spawned per second when Constant Spawn is true.")]
        [SerializeField] private float spawnRate = 20f;
        [Tooltip("Optional cap when Constant Spawn is true (0 = unlimited while active).")]
        [SerializeField] private int maxActiveItems = 0;
        [SerializeField] private Vector3 spawnBoundsExtents = new Vector3(1.5f, 0.8f, 1.5f);        
        [SerializeField] private float colliderRadius = 0.08f;

        [Header("Collisions & Deceleration")]
        [SerializeField] private List<Transform> trackedHands = new List<Transform>();
        [SerializeField] private float repulsionRadius = 0.15f;
        [SerializeField] private float referenceHandSpeed = 1.5f;
        [SerializeField] private float minPushSpeed = 0.6f;
        [SerializeField] private float maxPushSpeed = 5.0f;
        [SerializeField] private float deceleration = 3.5f;
        [SerializeField] private float stopSpeedThreshold = 0.01f;
        [SerializeField] private bool useTriggerCollider = true;

        [Header("Opacity")]
        [Tooltip("Seconds an item stays alive before starting fade-out when Constant Spawn is true (0 = never expires by time).")]
        [SerializeField] private float lifetime = 6f;
        [Tooltip("Seconds to fade _FadeAlpha from 0 to 1 on spawn.")]
        [SerializeField] private float fadeInDuration = 0.5f;
        [Tooltip("Seconds to fade _FadeAlpha from 1 to 0 on despawn.")]
        [SerializeField] private float fadeOutDuration = 0.5f;
        [Tooltip("Debug helper: forces _FadeAlpha to 1 to verify material/shader visibility.")]
        [SerializeField] private bool forceFullAlpha = false;

        [Header("Scale")]
        [SerializeField] private float minScale = 0.7f;
        [SerializeField] private float maxScale = 1.4f;

        [Header("Movement Pattern")]
        [SerializeField] private MovementMode movementMode = MovementMode.SineMovement;
        [TextArea(3, 12)]
        [SerializeField] private string MovementPattern = "Añade aquí tu texto";

        [Tooltip("Linear rise speed along the Y axis (units/sec) used in BubbleMovement.")]
        [SerializeField] private float bubbleRiseSpeed = 0.35f;
        [SerializeField] private SineAxisSettings xWave = new SineAxisSettings { amplitude = 0.06f, frequency = 1.2f, phaseOffset = 0.5f };
        [SerializeField] private SineAxisSettings yWave = new SineAxisSettings { amplitude = 0.12f, frequency = 1.6f, phaseOffset = 0.0f };
        [SerializeField] private SineAxisSettings zWave = new SineAxisSettings { amplitude = 0.06f, frequency = 1.1f, phaseOffset = 1.1f };
        [SerializeField] private bool randomizePerItem = true;


        private sealed class FloatingItemData
        {
            public Transform transform;
            public Renderer[] renderers;
            public Vector3 basePosition;
            public Vector3 pushVelocity;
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

        public void StopRateSpawning()
        {
            _isSpawningActive = false;
            _spawnAccumulator = 0f;
        }

        public void DeSpawnObjects()
        {
            _isSpawningActive = false;
            _spawnAccumulator = 0f;

            for (int i = 0; i < _items.Count; i++)
            {
                BeginFadeOut(_items[i]);
            }
        }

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

            Vector3 offset = new Vector3(
                Random.Range(-spawnBoundsExtents.x, spawnBoundsExtents.x),
                Random.Range(-spawnBoundsExtents.y, spawnBoundsExtents.y),
                Random.Range(-spawnBoundsExtents.z, spawnBoundsExtents.z)
            );

            Vector3 spawnPos = transform.position + offset;
            GameObject instance = Instantiate(template, spawnPos, Quaternion.identity, transform);
            instance.name = $"{template.name}_Float_{_items.Count}";

            float uniformScale = Random.Range(minScale, maxScale);
            instance.transform.localScale = Vector3.one * uniformScale;

            SphereCollider sphere = instance.GetComponent<SphereCollider>();
            if (sphere == null)
            {
                sphere = instance.AddComponent<SphereCollider>();
            }
            sphere.radius = colliderRadius / Mathf.Max(0.0001f, uniformScale);
            sphere.isTrigger = useTriggerCollider;

            bool hasFadeIn = fadeInDuration > 0.0001f;
            float initialAlpha = hasFadeIn ? 0f : 1f;

            FloatingItemData data = new FloatingItemData
            {
                transform = instance.transform,
                renderers = instance.GetComponentsInChildren<Renderer>(includeInactive: true),
                basePosition = spawnPos,
                pushVelocity = Vector3.zero,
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
                    item.basePosition += item.pushVelocity * dt;
                    item.pushVelocity = Vector3.MoveTowards(item.pushVelocity, Vector3.zero, deceleration * dt);

                    if (item.pushVelocity.sqrMagnitude <= stopSpeedThreshold * stopSpeedThreshold)
                    {
                        item.pushVelocity = Vector3.zero;
                    }
                }

                Vector3 moveOffset = ComputeMovementOffset(item, time);
                Vector3 currentPos = item.basePosition + moveOffset;

                for (int h = 0; h < handCount; h++)
                {
                    Transform hand = trackedHands[h];
                    if (hand == null)
                    {
                        continue;
                    }

                    Vector3 awayDir = currentPos - hand.position;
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

                        float scaledSpeed = ComputePushSpeed(_handSpeeds[h]);
                        item.pushVelocity = awayDir * scaledSpeed;
                        break;
                    }
                }

                item.transform.position = currentPos;
                ApplyFadeAlpha(item);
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
        }
    }
}