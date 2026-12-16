using UnityEditor;
using UnityEngine;

namespace QuestFloatingItems
{
    [CustomEditor(typeof(FloatingItemsManager))]
    public class FloatingItemsManagerEditor : Editor
    {
        private SerializedProperty _info;

        private SerializedProperty _sourceObjects;
        private SerializedProperty _constantSpawn;
        private SerializedProperty _spawnCount;
        private SerializedProperty _spawnRate;
        private SerializedProperty _maxActiveItems;
        private SerializedProperty _lifetime;
        private SerializedProperty _spawnOnAwake;
        private SerializedProperty _spawnBoundsExtents;

        private SerializedProperty _fadeInDuration;
        private SerializedProperty _fadeOutDuration;
        private SerializedProperty _forceFullAlpha;

        private SerializedProperty _minScale;
        private SerializedProperty _maxScale;

        private SerializedProperty _movementMode;
        private SerializedProperty _bubbleRiseSpeed;

        private SerializedProperty _boidNeighborRadius;
        private SerializedProperty _boidSeparationRadius;
        private SerializedProperty _boidSeparationWeight;
        private SerializedProperty _boidAlignmentWeight;
        private SerializedProperty _boidCohesionWeight;
        private SerializedProperty _boidBoundsPullWeight;
        private SerializedProperty _boidCruiseSpeed;
        private SerializedProperty _boidMaxSpeed;
        private SerializedProperty _boidTurnSpeed;
        private SerializedProperty _boidMaxPitchAngle;

        private SerializedProperty _xWave;
        private SerializedProperty _yWave;
        private SerializedProperty _zWave;
        private SerializedProperty _randomizePerItem;

        private SerializedProperty _trackedHands;
        private SerializedProperty _repulsionRadius;
        private SerializedProperty _referenceHandSpeed;
        private SerializedProperty _minPushSpeed;
        private SerializedProperty _maxPushSpeed;
        private SerializedProperty _deceleration;
        private SerializedProperty _stopSpeedThreshold;

        private SerializedProperty _repellers;
        private SerializedProperty _repellerRadius;
        private SerializedProperty _repellerExtent;
        private SerializedProperty _repellerPushSpeed;


        private void OnEnable()
        {
            _info = serializedObject.FindProperty("info");

            _sourceObjects = serializedObject.FindProperty("sourceObjects");
            _constantSpawn = serializedObject.FindProperty("constantSpawn");
            _spawnCount = serializedObject.FindProperty("spawnCount");
            _spawnRate = serializedObject.FindProperty("spawnRate");
            _maxActiveItems = serializedObject.FindProperty("maxActiveItems");
            _lifetime = serializedObject.FindProperty("lifetime");
            _spawnOnAwake = serializedObject.FindProperty("spawnOnAwake");
            _spawnBoundsExtents = serializedObject.FindProperty("spawnBoundsExtents");

            _fadeInDuration = serializedObject.FindProperty("fadeInDuration");
            _fadeOutDuration = serializedObject.FindProperty("fadeOutDuration");
            _forceFullAlpha = serializedObject.FindProperty("forceFullAlpha");

            _minScale = serializedObject.FindProperty("minScale");
            _maxScale = serializedObject.FindProperty("maxScale");

            _movementMode = serializedObject.FindProperty("movementMode");
            _bubbleRiseSpeed = serializedObject.FindProperty("bubbleRiseSpeed");

            _boidNeighborRadius = serializedObject.FindProperty("boidNeighborRadius");
            _boidSeparationRadius = serializedObject.FindProperty("boidSeparationRadius");
            _boidSeparationWeight = serializedObject.FindProperty("boidSeparationWeight");
            _boidAlignmentWeight = serializedObject.FindProperty("boidAlignmentWeight");
            _boidCohesionWeight = serializedObject.FindProperty("boidCohesionWeight");
            _boidBoundsPullWeight = serializedObject.FindProperty("boidBoundsPullWeight");
            _boidCruiseSpeed = serializedObject.FindProperty("boidCruiseSpeed");
            _boidMaxSpeed = serializedObject.FindProperty("boidMaxSpeed");
            _boidTurnSpeed = serializedObject.FindProperty("boidTurnSpeed");
            _boidMaxPitchAngle = serializedObject.FindProperty("boidMaxPitchAngle");

            _xWave = serializedObject.FindProperty("xWave");
            _yWave = serializedObject.FindProperty("yWave");
            _zWave = serializedObject.FindProperty("zWave");
            _randomizePerItem = serializedObject.FindProperty("randomizePerItem");

            _trackedHands = serializedObject.FindProperty("trackedHands");
            _repulsionRadius = serializedObject.FindProperty("repulsionRadius");
            _referenceHandSpeed = serializedObject.FindProperty("referenceHandSpeed");
            _minPushSpeed = serializedObject.FindProperty("minPushSpeed");
            _maxPushSpeed = serializedObject.FindProperty("maxPushSpeed");
            _deceleration = serializedObject.FindProperty("deceleration");
            _stopSpeedThreshold = serializedObject.FindProperty("stopSpeedThreshold");

            _repellers = serializedObject.FindProperty("repellers");
            _repellerRadius = serializedObject.FindProperty("repellerRadius");
            _repellerExtent = serializedObject.FindProperty("repellerExtent");
            _repellerPushSpeed = serializedObject.FindProperty("repellerPushSpeed");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField("Info", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_info, GUIContent.none);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Spawning & Mode", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_sourceObjects);
            EditorGUILayout.PropertyField(_constantSpawn);

            if (_constantSpawn.boolValue)
            {
                EditorGUILayout.PropertyField(_spawnRate);
                EditorGUILayout.PropertyField(_maxActiveItems);
                EditorGUILayout.PropertyField(_lifetime);
            }
            else
            {
                EditorGUILayout.PropertyField(_spawnCount);
            }

            EditorGUILayout.PropertyField(_spawnOnAwake);
            EditorGUILayout.PropertyField(_spawnBoundsExtents);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Opacity / _FadeAlpha Fade", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_fadeInDuration);
            EditorGUILayout.PropertyField(_fadeOutDuration);
            EditorGUILayout.PropertyField(_forceFullAlpha);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Scale", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_minScale);
            EditorGUILayout.PropertyField(_maxScale);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Movement Pattern", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_movementMode);

            var mode = (FloatingItemsManager.MovementMode)_movementMode.enumValueIndex;
            switch (mode)
            {
                case FloatingItemsManager.MovementMode.BubbleMovement:
                    EditorGUILayout.PropertyField(_bubbleRiseSpeed);
                    EditorGUILayout.PropertyField(_xWave);
                    EditorGUILayout.PropertyField(_zWave);
                    EditorGUILayout.PropertyField(_randomizePerItem);
                    break;

                case FloatingItemsManager.MovementMode.BoidMovement:
                    EditorGUILayout.PropertyField(_boidNeighborRadius);
                    EditorGUILayout.PropertyField(_boidSeparationRadius);
                    EditorGUILayout.PropertyField(_boidSeparationWeight);
                    EditorGUILayout.PropertyField(_boidAlignmentWeight);
                    EditorGUILayout.PropertyField(_boidCohesionWeight);
                    EditorGUILayout.PropertyField(_boidBoundsPullWeight);
                    EditorGUILayout.PropertyField(_boidCruiseSpeed);
                    EditorGUILayout.PropertyField(_boidMaxSpeed);
                    EditorGUILayout.PropertyField(_boidTurnSpeed);
                    EditorGUILayout.PropertyField(_boidMaxPitchAngle);
                    break;

                case FloatingItemsManager.MovementMode.SineMovement:
                default:
                    EditorGUILayout.PropertyField(_xWave);
                    EditorGUILayout.PropertyField(_yWave);
                    EditorGUILayout.PropertyField(_zWave);
                    EditorGUILayout.PropertyField(_randomizePerItem);
                    break;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Hand / Target Push & Deceleration", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_trackedHands);
            EditorGUILayout.PropertyField(_repulsionRadius);
            EditorGUILayout.PropertyField(_referenceHandSpeed);
            EditorGUILayout.PropertyField(_minPushSpeed);
            EditorGUILayout.PropertyField(_maxPushSpeed);
            EditorGUILayout.PropertyField(_deceleration);
            EditorGUILayout.PropertyField(_stopSpeedThreshold);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Repellers", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_repellers);
            EditorGUILayout.PropertyField(_repellerRadius);
            EditorGUILayout.PropertyField(_repellerExtent);
            EditorGUILayout.PropertyField(_repellerPushSpeed);

            serializedObject.ApplyModifiedProperties();
        }
    }
}