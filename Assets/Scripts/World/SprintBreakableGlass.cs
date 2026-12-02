using UnityEngine;

[DisallowMultipleComponent]
public sealed class SprintBreakableGlass : MonoBehaviour
{
    [SerializeField] private Mesh[] shards;
    [SerializeField] private float breakSpeed = 7f;
    private Renderer surface;
    private float frameIntrusion;
    private readonly System.Collections.Generic.List<GameObject> debris = new();
    internal bool Broken { get; private set; }

    internal float DistanceTo(Vector3 point)
    {
        if (!surface) surface = GetComponent<Renderer>();
        return Broken || !surface || !surface.enabled || !gameObject.activeInHierarchy ? float.PositiveInfinity :
            Mathf.Sqrt(surface.bounds.SqrDistance(point));
    }

    internal bool Strike(Vector3 point, Vector3 inward, float approach, float deltaSpeed, Rigidbody vehicle)
    {
        float distance = DistanceTo(point);
        if (shards == null || shards.Length == 0 || distance > .20f + Mathf.Min(.78f,deltaSpeed*.026f) ||
            approach < breakSpeed + distance*14f || deltaSpeed < 1.4f + distance*6f)
            return false;

        return Break(point,inward,Mathf.Min(5f,approach*.12f),vehicle);
    }

    internal void StructuralLoad(Vector3 point,Vector3 inward,float force,float displacement,Rigidbody vehicle)
    {
        float distance=DistanceTo(point);
        if(displacement<=0f || force<18000f || distance>.73f || shards==null || shards.Length==0)return;
        frameIntrusion+=displacement*(1f-Mathf.InverseLerp(.10f,.73f,distance));
        float limit=breakSpeed>8f?.040f:.022f;
        if(frameIntrusion>=limit) Break(point,inward,.38f,vehicle);
    }

    private bool Break(Vector3 point,Vector3 inward,float releaseSpeed,Rigidbody vehicle)
    {
        surface.enabled = false;
        Broken = true;
        if (vehicle.TryGetComponent<SprintVehicleAudio>(out var sound))
            sound.PlayGlass(point, releaseSpeed);
        var ownerColliders = vehicle.TryGetComponent<SprintVehicle>(out var car) ? car.ContactShapes() : vehicle.GetComponentsInChildren<Collider>();
        var fragmentColliders = new Collider[shards.Length];
        var scale = transform.lossyScale;
        for (int i=0;i<shards.Length;i++)
        {
            var mesh = shards[i];
            var fragment = new GameObject("Broken glass",typeof(BoxCollider),typeof(Rigidbody));
            Vector3 center = transform.TransformPoint(mesh.bounds.center);
            fragment.transform.SetPositionAndRotation(center,transform.rotation);
            // Keep shard meshes authored in pane space while centering each physical body.
            var child = new GameObject("Glass surface",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            child.SetParent(fragment.transform,false);
            child.localPosition = -Vector3.Scale(mesh.bounds.center,scale);
            child.localScale = scale;
            child.GetComponent<MeshFilter>().sharedMesh = mesh;
            child.GetComponent<MeshRenderer>().sharedMaterial = surface.sharedMaterial;
            var collider = fragment.GetComponent<BoxCollider>();
            collider.size = Vector3.Max(Vector3.Scale(mesh.bounds.size,scale),Vector3.one*.008f) * .80f;
            foreach (var obstacle in ownerColliders)
                if (obstacle && obstacle.enabled) Physics.IgnoreCollision(collider,obstacle);
            for (int other=0;other<i;other++)
                if (fragmentColliders[other]) Physics.IgnoreCollision(collider,fragmentColliders[other]);
            fragmentColliders[i] = collider;
            var body = fragment.GetComponent<Rigidbody>();
            body.mass = Mathf.Max(.03f,Mathf.Max(collider.size.x,collider.size.z)*collider.size.y*3.2f);
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Vector3 scatter = Vector3.ClampMagnitude((center-point)*2.5f,2.5f);
            body.linearVelocity = vehicle.GetPointVelocity(center) + inward*releaseSpeed + scatter;
            body.angularVelocity = Vector3.Cross(inward,scatter)*4f;
            debris.Add(fragment);
            Destroy(fragment,10f);
        }
        return true;
    }

    internal void Repair()
    {
        foreach (var fragment in debris)
            if (fragment) Destroy(fragment);
        debris.Clear();
        if (Broken && surface) surface.enabled = true;
        Broken = false;
        frameIntrusion = 0f;
    }

    private void OnDestroy() => Repair();
}


