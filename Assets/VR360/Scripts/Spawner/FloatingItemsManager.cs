using System.Collections.Generic;
using UnityEngine;

namespace QuestFloatingItems
{
    public class FloatingItemsManager : MonoBehaviour
    {
        [System.Serializable]
        public struct SineAxisSettings
        {
            public float amplitude;
            public float frequency;
            public float phaseOffset;
        }

        [Header("Spawning")]
        [Tooltip("Source GameObjects/prefabs chosen in the Inspector.")]
        [SerializeField] private List<GameObject> sourceObjects = new List<GameObject>();
        [SerializeField] private int spawnCount = 120;
        [SerializeField] private Vector3 spawnBoundsExtents = new Vector3(1.5f, 0.8f, 1.5f);
        [SerializeField] private float colliderRadius = 0.08f;
        [SerializeField] private bool useTriggerCollider = true;

        [Header("Floating Sine Animation")]
        [SerializeField] private SineAxisSettings xWave = new SineAxisSettings { amplitude = 0.06f, frequency = 1.2f, phaseOffset = 0.5f };
        [SerializeField] private SineAxisSettings yWave = new SineAxisSettings { amplitude = 0.12f, frequency = 1.6f, phaseOffset = 0.0f };
        [SerializeField] private SineAxisSettings zWave = new SineAxisSettings { amplitude = 0.06f, frequency = 1.1f, phaseOffset = 1.1f };
        [SerializeField] private bool randomizePerItem = true;

        [Header("Hand / Target Push & Deceleration")]
        [Tooltip("Assign left and right hand/controller Transforms here.")]
        [SerializeField] private List<Transform> trackedHands = new List<Transform>();
        [Tooltip("Distance in meters from a hand/target that pushes an item away.")]
        [SerializeField] private float repulsionRadius = 0.15f;
        [Tooltip("Hand speed (m/s) that corresponds to a 1x push multiplier.")]
        [SerializeField] private float referenceHandSpeed = 1.5f;
        [Tooltip("Minimum push speed even when the hand moves very slowly.")]
        [SerializeField] private float minPushSpeed = 0.6f;
        [Tooltip("Maximum push speed cap for fast hand swipes.")]
        [SerializeField] private float maxPushSpeed = 5.0f;
        [Tooltip("Higher values slow the item down faster after being pushed.")]
        [SerializeField] private float deceleration = 3.5f;
        [Tooltip("Minimum speed before push velocity snaps to zero.")]
        [SerializeField] private float stopSpeedThreshold = 0.01f;

        [Header("Optional Instanced Tint (Requires GPU Instancing on Material)")]
        [SerializeField] private bool applyInstancedTint = true;
        [SerializeField] private Gradient tintGradient;

        private sealed class FloatingItemData
        {
            public Transform transform;
            public Renderer renderer;
            public Vector3 basePosition;
            public Vector3 pushVelocity;
            public float ampX, freqX, phaseX;
            public float ampY, freqY, phaseY;
            public float ampZ, freqZ, phaseZ;
            public Color tint;
        }

        private readonly List<FloatingItemData> _items = new List<FloatingItemData>(256);
        private readonly List<Vector3> _prevHandPositions = new List<Vector3>(8);
        private readonly List<float> _handSpeeds = new List<float>(8);
        private readonly List<bool> _handInitialized = new List<bool>(8);

        private MaterialPropertyBlock _propertyBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            SpawnItems();
        }

        public void SpawnItems()
        {
            ClearItems();

            if (sourceObjects == null || sourceObjects.Count == 0 || spawnCount <= 0)
            {
                return;
            }

            Vector3 origin = transform.position;

            for (int i = 0; i < spawnCount; i++)
            {
                GameObject template = sourceObjects[i % sourceObjects.Count];
                if (template == null)
                {
                    continue;
                }

                Vector3 offset = new Vector3(
                    Random.Range(-spawnBoundsExtents.x, spawnBoundsExtents.x),
                    Random.Range(-spawnBoundsExtents.y, spawnBoundsExtents.y),
                    Random.Range(-spawnBoundsExtents.z, spawnBoundsExtents.z)
                );

                Vector3 spawnPos = origin + offset;
                GameObject instance = Instantiate(template, spawnPos, Quaternion.identity, transform);
                instance.name = $"{template.name}_Float_{i}";

                SphereCollider sphere = instance.GetComponent<SphereCollider>();
                if (sphere == null)
                {
                    sphere = instance.AddComponent<SphereCollider>();
                }
                sphere.radius = colliderRadius;
                sphere.isTrigger = useTriggerCollider;

                FloatingItemData data = new FloatingItemData
                {
                    transform = instance.transform,
                    renderer = instance.GetComponent<Renderer>(),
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
                    tint = tintGradient != null && tintGradient.colorKeys.Length > 0
                        ? tintGradient.Evaluate(Random.value)
                        : Color.white
                };

                _items.Add(data);
            }
        }

        public void ClearItems()
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (_items[i].transform != null)
                {
                    Destroy(_items[i].transform.gameObject);
                }
            }

            _items.Clear();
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

            int count = _items.Count;
            float radiusSq = repulsionRadius * repulsionRadius;
            int handCount = trackedHands != null ? trackedHands.Count : 0;

            for (int i = 0; i < count; i++)
            {
                FloatingItemData item = _items[i];
                if (item.transform == null)
                {
                    continue;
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

                float sx = Mathf.Sin(time * item.freqX + item.phaseX) * item.ampX;
                float sy = Mathf.Sin(time * item.freqY + item.phaseY) * item.ampY;
                float sz = Mathf.Sin(time * item.freqZ + item.phaseZ) * item.ampZ;

                Vector3 currentPos = new Vector3(
                    item.basePosition.x + sx,
                    item.basePosition.y + sy,
                    item.basePosition.z + sz
                );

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

                if (applyInstancedTint && item.renderer != null)
                {
                    item.renderer.GetPropertyBlock(_propertyBlock);
                    _propertyBlock.SetColor(BaseColorId, item.tint);
                    _propertyBlock.SetColor(ColorId, item.tint);
                    item.renderer.SetPropertyBlock(_propertyBlock);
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
        }
    }
}