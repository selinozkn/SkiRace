using UnityEngine;

public class SkiFollowCamera : MonoBehaviour
{
    [Header("Takip Ayarları")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 5.5f, -10f);
    [SerializeField] private float positionSmooth = 10f;
    [SerializeField] private float rotationSmooth = 12f;
    [SerializeField] private float lookAheadZ = 14f;

    private Transform target;
    private bool targetEliminated;
    private Vector3 lockedDeadPos;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        targetEliminated = false;

        if (target != null)
        {
            transform.position = target.position + offset;
            transform.LookAt(target.position + Vector3.forward * lookAheadZ);
        }
    }

    public void NotifyTargetEliminated()
    {
        if (targetEliminated) return;
        targetEliminated = true;
        lockedDeadPos = transform.position;
    }

    private void LateUpdate()
    {
        if (target == null) return;

        if (targetEliminated)
        {
            transform.position = Vector3.Lerp(transform.position, lockedDeadPos, positionSmooth * Time.deltaTime);
            return;
        }

        Vector3 desiredPos = new Vector3(
            target.position.x + offset.x,
            target.position.y + offset.y,
            target.position.z + offset.z
        );

        transform.position = Vector3.Lerp(transform.position, desiredPos, positionSmooth * Time.deltaTime);

        Vector3 lookTarget = new Vector3(target.position.x, target.position.y + 1.2f, target.position.z + lookAheadZ);
        Quaternion targetRot = Quaternion.LookRotation(lookTarget - transform.position);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSmooth * Time.deltaTime);
    }
}
