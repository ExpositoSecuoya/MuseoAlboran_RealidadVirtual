using UnityEngine;

namespace QuestFloatingItems
{
    public class FloatingItemRelay : MonoBehaviour
    {
        private FloatingItemsManager _manager;
        private int _index;

        public void Initialize(FloatingItemsManager manager, int index)
        {
            _manager = manager;
            _index = index;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_manager == null || other == null)
            {
                return;
            }

            Vector3 hitPoint = other.ClosestPoint(transform.position);
            _manager.NotifyHit(_index, hitPoint);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_manager == null || collision == null)
            {
                return;
            }

            Vector3 hitPoint = collision.contactCount > 0
                ? collision.GetContact(0).point
                : collision.transform.position;

            _manager.NotifyHit(_index, hitPoint);
        }
    }
}