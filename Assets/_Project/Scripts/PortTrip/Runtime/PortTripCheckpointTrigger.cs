using Game.PortTrip.Core;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public sealed class PortTripCheckpointTrigger : MonoBehaviour
    {
        public CheckpointId Checkpoint;
        public System.Action<CheckpointId> OnTruckEntered;

        void OnTriggerEnter(Collider other)
        {
            if (other.attachedRigidbody == null) return;
            if (other.attachedRigidbody.GetComponent<PortTripTruckController>() == null) return;
            OnTruckEntered?.Invoke(Checkpoint);
        }
    }
}
