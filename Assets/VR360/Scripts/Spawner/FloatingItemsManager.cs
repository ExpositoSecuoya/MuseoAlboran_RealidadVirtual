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
        [Tooltip("Optional hand or target transforms to also check by proximity or collider.")]
        [SerializeField] private List<Transform> trackedHands = new List<Transform>();
        [SerializeField] private float pushSpeed = 2.2f;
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
            public Vector3 basePosition;
            public Vector3 pushVelocity;
            public float ampX, freqX, phaseX;
            public float ampY, freqY, phaseY;
            public float ampZ, freqZ, phaseZ;
            public Color tint;
        }

        private readonly List<FloatingItemData> _items = new List<FloatingItemData>(256);
        private readonly Dictionary<int, int> _instanceIdToIndex = new Dictionary<int, int>(256);
        private MaterialPropertyBlock _propertyBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            SpawnItems();
        }

        private void OnEnable()
        {
            // Keep transforms strictly aligned in position; no rotation or physics forces used.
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

                FloatingItemRelay relay = instance.GetComponent<FloatingItemRelay>();
                if (relay == null)
                {
                    relay = instance.AddComponent<FloatingItemRelay>();
                }

                int index = _items.Count;
                relay.Initialize(this, index);
                _instanceIdToIndex[instance.GetInstanceID()] = index;

                FloatingItemData data = new FloatingItemData
                {
                    transform = instance.transform,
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
            _instanceIdToIndex.Clear();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time;
            int count = _items.Count;

            for (int i = 0; i < count; i++)
            {
                FloatingItemData item = _items[i];
                if (item.transform == null)
                {
                    continue;
                }

                // Move floating anchor and decelerate push velocity smoothly
                if (item.pushVelocity.sqrMagnitude > 0.000001f)
                {
                    item.basePosition += item.pushVelocity * dt;
                    item.pushVelocity = Vector3.MoveTowards(item.pushVelocity, Vector3.zero, deceleration * dt);

                    if (item.pushVelocity.sqrMagnitude <= stopSpeedThreshold * stopSpeedThreshold)
                    {
                        item.pushVelocity = Vector3.zero;
                    }
                }

                // Pure position sine wave; no rotation or physics forces
                float sx = Mathf.Sin(time * item.freqX + item.phaseX) * item.ampX;
                float sy = Mathf.Sin(time * item.freqY + item.phaseY) * item.ampY;
                float sz = Mathf.Sin(time * item.freqZ + item.phaseZ) * item.ampZ;

                item.transform.position = new Vector3(
                    item.basePosition.x + sx,
                    item.basePosition.y + sy,
                    item.basePosition.z + sz
                );
            }

            if (applyInstancedTint && count > 0)
            {
                ApplyTints();
            }
        }

        private void ApplyTints()
        {
            int count = _items.Count;
            for (int i = 0; i < count; i++)
            {
                FloatingItemData item = _items[i];
                if (item.transform == null)
                {
                    continue;
                }

                Renderer rend = item.transform.GetComponent<Renderer>();
                if (rend == null)
                {
                    continue;
                }

                rend.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, item.tint);
                _propertyBlock.SetColor(ColorId, item.tint);
                rend.SetPropertyBlock(_propertyBlock);
            }
        }

        internal void NotifyHit(int itemIndex, Vector3 impactOrigin)
        {
            if (itemIndex < 0 || itemIndex >= _items.Count)
            {
                return;
            }

            FloatingItemData item = _items[itemIndex];
            if (item.transform == null)
            {
                return;
            }

            Vector3 awayDir = item.transform.position - impactOrigin;
            if (awayDir.sqrMagnitude < 0.000001f)
            {
                awayDir = item.transform.position - transform.position;
                if (awayDir.sqrMagnitude < 0.000001f)
                {
                    awayDir = Vector3.up;
                }
            }

            awayDir.Normalize();
            item.pushVelocity = awayDir * pushSpeed;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.25f);
            Gizmos.DrawWireCube(transform.position, spawnBoundsExtents * 2f);
        }
    }
}