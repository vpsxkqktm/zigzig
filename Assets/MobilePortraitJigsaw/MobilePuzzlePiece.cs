using UnityEngine;

public class MobilePuzzlePiece : MonoBehaviour
{
    public int index;
    public Vector3 targetPosition;
    public float targetRotation;
    public bool placed;
    public Material assembledMaterial;

    public SpriteRenderer spriteRenderer { get; private set; }
    public SpriteRenderer shadowRenderer { get; private set; }

    public void Init(SpriteRenderer renderer, SpriteRenderer shadow, Vector3 targetPos, float targetRot)
    {
        spriteRenderer = renderer;
        shadowRenderer = shadow;
        targetPosition = targetPos;
        targetRotation = targetRot;
    }

    public Bounds GetBounds()
    {
        return spriteRenderer ? spriteRenderer.bounds : new Bounds(transform.position, Vector3.zero);
    }

    public void SetSortingOrder(int order)
    {
        if (spriteRenderer) spriteRenderer.sortingOrder = order;
        if (shadowRenderer) shadowRenderer.sortingOrder = order - 1;
    }

    public bool TrySnap(float distance, float angle)
    {
        float posDelta = Vector2.Distance(transform.position, targetPosition);
        float rotDelta = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.z, targetRotation));
        if (posDelta <= distance && rotDelta <= angle)
        {
            transform.position = targetPosition;
            transform.rotation = Quaternion.Euler(0f, 0f, targetRotation);
            placed = true;
            if (assembledMaterial && spriteRenderer) spriteRenderer.material = assembledMaterial;
            return true;
        }

        return false;
    }
}
