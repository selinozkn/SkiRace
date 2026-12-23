using UnityEngine;

// FinishLine objesinde durur. Box Collider "Is Trigger" işaretli olmalı.
public class FinishTrigger : MonoBehaviour
{
    [SerializeField] private RaceManager raceManager;

    private void OnTriggerEnter(Collider other)
    {
        if (raceManager == null) raceManager = RaceManager.Instance;
        if (raceManager == null) return;

        // Collider root'ta olmayabilir; Rigidbody'nin bulunduğu objeyi (root) kullan
        GameObject racer = other.attachedRigidbody != null
            ? other.attachedRigidbody.gameObject
            : other.gameObject;

        raceManager.RacerFinished(racer);
    }
}