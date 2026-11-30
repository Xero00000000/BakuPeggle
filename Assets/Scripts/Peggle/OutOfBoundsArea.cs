using UnityEngine;

public class OutOfBoundsArea : MonoBehaviour
{
    [SerializeField] private TurnManager manager;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Only dynamic bodies count (balls), not pegs or walls
        var rb = other.attachedRigidbody;
        if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;

        manager.BallOutOfBounds(other);
    }
}