using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintLooseVehiclePart : MonoBehaviour
{
    private readonly List<(Collider Piece,Collider Car)> nearby = new();
    private Mesh ownedMesh;
    private float checkAt;

    internal void Release(Collider[] piece,Collider[] car,Mesh mesh)
    {
        ownedMesh = mesh;
        checkAt = Time.fixedTime + .10f;
        foreach (var a in piece)
        foreach (var b in car)
        {
            if (!a || !a.enabled || !b || !b.enabled || b is WheelCollider) continue;
            Physics.IgnoreCollision(a,b);
            nearby.Add((a,b));
        }
    }

    private void FixedUpdate()
    {
        if (Time.fixedTime < checkAt) return;
        checkAt = Time.fixedTime + .08f;
        for (int i = nearby.Count - 1; i >= 0; i--)
        {
            var (a,b) = nearby[i];
            if (a && b && a.enabled && b.enabled)
            {
                if (Physics.ComputePenetration(a,a.transform.position,a.transform.rotation,
                    b,b.transform.position,b.transform.rotation,out _,out _)) continue;
                Physics.IgnoreCollision(a,b,false);
            }
            nearby.RemoveAt(i);
        }
        if (nearby.Count == 0) enabled = false;
    }

    private void OnDestroy()
    {
        if (ownedMesh) Destroy(ownedMesh);
    }
}
