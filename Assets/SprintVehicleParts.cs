using System.Collections.Generic;
using UnityEngine;

internal sealed class SprintVehicleParts
{
    private sealed class Part
    {
        public SprintBreakawayPart.Kind Type;
        public Transform Model;
        public Collider[] Colliders;
        public WheelCollider Wheel;
        public Bounds Bounds;
        public Bounds HubBounds;
        public bool Detached;
        public SprintLampCircuit Circuit;
        public float MassOverride, PlasticStroke;
        public float MaterialStrength=1f, MountingStrength=1f;
        public SprintDamageMaterial Material;
        public Attachment[] Mounts;
        public float LoadShare, PlasticStep;
    }

    private sealed class Attachment
    {
        public Vector3 Point, Axis;
        public float Strength, Failure;
    }

    private readonly List<Part> parts = new();
    private readonly Dictionary<SprintBreakawayPart,Part> authoredParts = new();
    private readonly MeshCollider[] wheelContacts;
    private readonly WheelCollider[] wheels;
    private readonly List<GameObject> debris = new();
    private readonly Collider[] ownerColliders;
    private readonly Rigidbody body;
    private readonly PhysicsMaterial material;
    private readonly float intactMass;
    private readonly Vector3 intactCenter;
    private readonly SprintVehicle vehicle;
    public float FrontDriveIntegrity { get; private set; } = 1f;
    public float RearDriveIntegrity { get; private set; } = 1f;

    public int FailedMountCount
    {
        get
        {
            int count=0;
            foreach(var part in parts)
                foreach(var mount in part.Mounts)
                    if(mount.Failure>=1f) count++;
            return count;
        }
    }

    public int DetachedCount
    {
        get
        {
            int count = 0;
            foreach (var part in parts)
                if (part.Detached) count++;
            return count;
        }
    }

    public SprintVehicleParts(Transform model, Rigidbody body, Transform[] wheelModels, WheelCollider[] wheels,
        SprintDeformableChassis chassis)
    {
        this.body = body;
        vehicle = body.GetComponent<SprintVehicle>();
        this.wheels = wheels;
        intactMass = body.mass;
        intactCenter = body.centerOfMass;
        wheelContacts = new MeshCollider[wheels.Length];
        material = body.GetComponent<BoxCollider>()?.sharedMaterial;
        foreach (var marker in model.GetComponentsInChildren<SprintBreakawayPart>())
        {
            var outline = ShapePoints(marker);
            if (outline.Count == 0) continue;
            Bounds bounds = BoundsOf(outline);
            var shapes = marker.ProvidesContactShape ? FitPanel(marker,bounds,outline,chassis) : System.Array.Empty<Collider>();
            var part = new Part { Type = marker.Type, Model = marker.transform, Colliders = shapes, Bounds = bounds,
                Circuit = marker.GetComponent<SprintLampCircuit>(), MassOverride = marker.MassOverride,
                MaterialStrength = marker.MaterialStrength, MountingStrength = marker.MountingStrength,
                Mounts = MakeMounts(marker.transform,bounds,marker.Type,marker.Mounts) };
            parts.Add(part);
            authoredParts.Add(marker,part);
        }

        for (int i = 0; i < wheels.Length; i++)
        {
            if (!wheelModels[i]) continue;
            var wheel = wheels[i];
            var bounds = ModelBounds(wheelModels[i]);
            var knuckle = new GameObject("Wheel side impact collider").transform;
            knuckle.SetParent(body.transform,false);
            knuckle.localPosition = body.transform.InverseTransformPoint(wheelModels[i].position);
            // The suspension ray supports the tyre vertically. This smaller hull provides
            // solid side contact and stays clear of flat ground through normal travel.
            float radius = wheel.radius * .64f;
            float width = Mathf.Clamp(bounds.size.x * .91f,.18f,.29f);
            var shape = knuckle.gameObject.AddComponent<MeshCollider>();
            shape.convex = true;
            shape.sharedMesh = MakeWheelContactHull(radius,width);
            shape.sharedMaterial = material;
            wheelContacts[i] = shape;
            parts.Add(new Part { Type = SprintBreakawayPart.Kind.Wheel,Model = wheelModels[i],Colliders = new Collider[] { shape },
                Wheel = wheel,Bounds = bounds,HubBounds = new Bounds(Vector3.zero,new Vector3(width,radius*2f,radius*2f)),
                Mounts = MakeMounts(wheelModels[i],bounds,SprintBreakawayPart.Kind.Wheel,null) });
        }
        foreach(var part in parts) part.Material = SprintDamageMaterial.For(part.Type);
        ownerColliders = body.GetComponentsInChildren<Collider>();
    }

    public void UpdateWheelContact(int index, float extension)
    {
        var collider = wheelContacts[index];
        if (!collider || !collider.enabled) return;
        var wheel = wheels[index];
        Vector3 center = wheel.transform.localPosition +
            wheel.transform.localRotation * (wheel.center - Vector3.up * (extension * wheel.suspensionDistance));
        var parent = wheel.transform.parent;
        Matrix4x4 relative = body.transform.worldToLocalMatrix * parent.localToWorldMatrix;
        collider.transform.localPosition = relative.MultiplyPoint3x4(center);
        collider.transform.localRotation = Quaternion.Inverse(body.transform.rotation) * wheel.transform.rotation *
            Quaternion.Euler(0,wheel.steerAngle,0);
    }

    internal void SetWheelContactEnabled(bool enabled)
    {
        foreach(var contact in wheelContacts)
            if(contact) contact.enabled=enabled;
    }

    private Attachment[] MakeMounts(Transform model,Bounds bounds,SprintBreakawayPart.Kind kind,
        SprintBreakawayPart.Mount[] custom)
    {
        if(custom != null && custom.Length>0)
        {
            var authored=new Attachment[custom.Length];
            for(int i=0;i<authored.Length;i++) authored[i]=new Attachment
            {
                Point=custom[i].localPosition,Axis=custom[i].pullAxis.normalized,Strength=Mathf.Max(.1f,custom[i].strength)
            };
            return authored;
        }

        Vector3 center=body.transform.InverseTransformPoint(model.TransformPoint(bounds.center));
        float side=center.x<0f?-1f:1f;
        float end=center.z<0f?-1f:1f;
        var frame=body.transform.worldToLocalMatrix*model.localToWorldMatrix;
        var extents=Vector3.Max(Vector3.one*.04f,new Vector3(
            Mathf.Abs(frame.MultiplyVector(Vector3.right*bounds.extents.x).x)+Mathf.Abs(frame.MultiplyVector(Vector3.up*bounds.extents.y).x)+Mathf.Abs(frame.MultiplyVector(Vector3.forward*bounds.extents.z).x),
            Mathf.Abs(frame.MultiplyVector(Vector3.right*bounds.extents.x).y)+Mathf.Abs(frame.MultiplyVector(Vector3.up*bounds.extents.y).y)+Mathf.Abs(frame.MultiplyVector(Vector3.forward*bounds.extents.z).y),
            Mathf.Abs(frame.MultiplyVector(Vector3.right*bounds.extents.x).z)+Mathf.Abs(frame.MultiplyVector(Vector3.up*bounds.extents.y).z)+Mathf.Abs(frame.MultiplyVector(Vector3.forward*bounds.extents.z).z)));
        Attachment At(Vector3 relative,Vector3 pull,float strength) => new Attachment
        {
            Point=model.InverseTransformPoint(body.transform.TransformPoint(center+Vector3.Scale(relative,extents))),
            Axis=model.InverseTransformDirection(body.transform.TransformDirection(pull)),
            Strength=strength
        };
        Vector3 transverse=Vector3.right*side, longitudinal=Vector3.forward*end;
        return kind switch
        {
            SprintBreakawayPart.Kind.Door => new[]
            {
                At(new Vector3(-side*.30f,.13f,.84f),transverse,1.22f),
                At(new Vector3(-side*.30f,-.62f,.84f),transverse,1.24f),
                At(new Vector3(-side*.22f,-.15f,-.89f),transverse,.86f)
            },
            SprintBreakawayPart.Kind.Hood or SprintBreakawayPart.Kind.Hatch => new[]
            {
                At(new Vector3(-.72f,-.12f,-end*.85f),Vector3.up,1.13f),
                At(new Vector3(.72f,-.12f,-end*.85f),Vector3.up,1.13f),
                At(new Vector3(0,-.28f,end*.85f),Vector3.up,.82f)
            },
            SprintBreakawayPart.Kind.Bumper or SprintBreakawayPart.Kind.Reinforcement => new[]
            {
                At(new Vector3(-.70f,0,-end*.53f),longitudinal,1f),
                At(new Vector3(.70f,0,-end*.53f),longitudinal,1f)
            },
            SprintBreakawayPart.Kind.Suspension => new[]
            {
                At(new Vector3(-side*.78f,0,.55f),transverse,1.10f),
                At(new Vector3(-side*.78f,0,-.55f),transverse,1.10f),
                At(new Vector3(side*.68f,-.1f,0),Vector3.down,.95f)
            },
            SprintBreakawayPart.Kind.Wheel => new[] { At(Vector3.zero,transverse,1.38f) },
            SprintBreakawayPart.Kind.DriveUnit or SprintBreakawayPart.Kind.Underfloor => new[]
            {
                At(new Vector3(-.70f,-.5f,.60f),Vector3.down,1.18f),
                At(new Vector3(.70f,-.5f,.60f),Vector3.down,1.18f),
                At(new Vector3(0,-.5f,-.70f),Vector3.down,1.22f)
            },
            _ => new[]
            {
                At(new Vector3(-side*.34f,-.35f,.62f),transverse,.92f),
                At(new Vector3(-side*.32f,-.35f,-.62f),transverse,1f)
            }
        };
    }

    internal void ApplyLoad(ContactPoint contact,float force,float work,float spread,float crushTravel,bool pressure,bool mechanical)
    {
        float sum=0f;
        Vector3 point=contact.point;
        Vector3 direction=contact.normal;
        foreach(var part in parts)
        {
            part.LoadShare=0f;
            part.PlasticStep=0f;
            if(part.Detached || !part.Model.gameObject.activeInHierarchy) continue;
            if(mechanical && part.Type is (SprintBreakawayPart.Kind.Wheel or SprintBreakawayPart.Kind.Suspension)) continue;
            if(vehicle.HasPhysicalDriveline && part.Type == SprintBreakawayPart.Kind.DriveUnit) continue;
            if(vehicle.HasPhysicalCarriers && part.Type == SprintBreakawayPart.Kind.Reinforcement &&
                part.Model.TryGetComponent<SprintAssemblyPart>(out var axle) && axle.DisplayName.EndsWith("桥副车架")) continue;
            bool direct=System.Array.IndexOf(part.Colliders,contact.thisCollider)>=0;
            float distance;
            if(part.Wheel)
                distance=Mathf.Sqrt(part.HubBounds.SqrDistance(part.Colliders[0].transform.InverseTransformPoint(point)));
            else
                distance=Vector3.Distance(part.Model.TransformPoint(part.Bounds.ClosestPoint(part.Model.InverseTransformPoint(point))),point);
            float weight=1f-Mathf.InverseLerp(.04f,spread,distance);
            weight*=weight;
            if(direct) weight=1.65f;
            if(part.Type is SprintBreakawayPart.Kind.DriveUnit or SprintBreakawayPart.Kind.Reinforcement && !direct)
                weight*=Mathf.Lerp(.08f,.85f,Mathf.InverseLerp(.07f,.52f,crushTravel));
            if(pressure && distance>.13f && part.Type==SprintBreakawayPart.Kind.Wheel) weight*=.16f;
            part.LoadShare=weight;
            sum+=weight;
        }

        float denominator=Mathf.Max(1.15f,sum);
        foreach(var part in parts)
        {
            if(part.LoadShare<=0f || part.Detached || !part.Model.gameObject.activeInHierarchy)continue;
            float share=part.LoadShare/denominator;
            float localForce=force*share,localWork=work*share;
            var material=part.Material;
            float resistance=material.YieldForce*part.MaterialStrength*(1f+.95f*part.PlasticStroke/material.PlasticStroke);
            if(localForce>resistance)
            {
                part.PlasticStep=Mathf.Min(material.PlasticStroke-part.PlasticStroke,localWork/resistance);
                part.PlasticStroke+=part.PlasticStep;
            }
            if(part.Circuit && (localForce>resistance || localWork>material.MountWork))
                part.Circuit.Break();

            int intact=0;
            foreach(var mount in part.Mounts) if(mount.Failure<1f) intact++;
            if(intact==0)continue;
            foreach(var mount in part.Mounts)
            {
                if(mount.Failure>=1f)continue;
                Vector3 joint=part.Model.TransformPoint(mount.Point);
                Vector3 axis=part.Model.TransformDirection(mount.Axis);
                float opening=Vector3.Dot(direction,axis);
                float shear=Mathf.Sqrt(Mathf.Max(0f,1f-opening*opening));
                float lever=Vector3.Cross(point-joint,direction).magnitude;
                float leverage=1f+Mathf.Min(1.5f,lever*1.7f);
                float demand=(localForce/intact)*(shear*.74f+Mathf.Max(0f,opening)+Mathf.Max(0f,-opening)*.32f)*leverage;
                float strength=material.MountStrength*part.MountingStrength*mount.Strength*
                    (1f-.33f*part.PlasticStroke/material.PlasticStroke);
                float overload=demand/Mathf.Max(1f,strength)-1f;
                if(overload<=0f)continue;
                float perJointWork=localWork/(intact*material.MountWork);
                mount.Failure+=overload*Mathf.Min(.85f,perJointWork)*.68f;
                if(!pressure && overload>2.2f)
                    mount.Failure+=Mathf.Min(1.6f,(overload-2.2f)*.42f);
            }
            bool retained=false;
            foreach(var mount in part.Mounts) retained|=mount.Failure<1f;
            if(!retained) Detach(part);
        }
    }

    internal float PanelTravel(SprintBreakawayPart marker,float bodyTravel,bool scraping)
    {
        if(!marker || !authoredParts.TryGetValue(marker,out var part)) return bodyTravel;
        if(scraping) return Mathf.Min(bodyTravel,part.Material.PlasticStroke*.035f);
        return Mathf.Min(bodyTravel,part.PlasticStep);
    }

    private void Detach(Part part)
    {
        Vector3 center = part.Model.TransformPoint(part.Bounds.center);
        var loose = new GameObject("Detached " + part.Model.name,typeof(Rigidbody),typeof(SprintLooseVehiclePart));
        loose.transform.SetPositionAndRotation(center,part.Model.rotation);
        var visual = Object.Instantiate(part.Model.gameObject,loose.transform,false);
        foreach (var strut in visual.GetComponentsInChildren<SprintStrut>()) strut.enabled = false;
        foreach (var link in visual.GetComponentsInChildren<SprintBmwLinkVisual>()) link.enabled = false;
        foreach (var hub in visual.GetComponentsInChildren<SprintBmwHubVisual>()) hub.enabled = false;
        // Indexed paint overrides belong to the renderer instance. Preserve the chosen finish on debris.
        var sourceRenderers = part.Model.GetComponentsInChildren<MeshRenderer>(true);
        var looseRenderers = visual.GetComponentsInChildren<MeshRenderer>(true);
        var paint = new MaterialPropertyBlock();
        for (int r = 0; r < sourceRenderers.Length; r++)
        {
            if (!sourceRenderers[r].HasPropertyBlock()) continue;
            int slots = sourceRenderers[r].sharedMaterials.Length;
            for (int slot = 0; slot < slots; slot++)
            {
                sourceRenderers[r].GetPropertyBlock(paint,slot);
                if (!paint.isEmpty) looseRenderers[r].SetPropertyBlock(paint,slot);
            }
        }
        if (part.Type == SprintBreakawayPart.Kind.Lamp)
        {
            foreach (var light in visual.GetComponentsInChildren<Light>()) light.enabled = false;
            paint.Clear();
            paint.SetFloat("_LampOutput",0f);
            foreach (var renderer in looseRenderers) renderer.SetPropertyBlock(paint);
        }
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = part.Model.lossyScale;
        visual.transform.localPosition = -Vector3.Scale(part.Bounds.center,visual.transform.localScale);

        Mesh looseTyre = null;
        if (part.Wheel)
        {
            float radius = part.Wheel.radius;
            float width = Mathf.Clamp(part.Bounds.size.x * Mathf.Abs(visual.transform.localScale.x),.16f,.39f);
            var contour = loose.AddComponent<MeshCollider>();
            contour.convex = true;
            looseTyre = MakeWheelContactHull(radius,width);
            contour.sharedMesh = looseTyre;
            contour.sharedMaterial = material;
        }
        else if (part.Colliders.Length == 0)
        {
            // Separate dress panels use the chassis for initial contact, and gain a
            // collision shape only after the clips or mounts have failed.
            var shape = loose.AddComponent<BoxCollider>();
            shape.size = Vector3.Max(Vector3.Scale(part.Bounds.size,visual.transform.localScale)*.75f,Vector3.one*.035f);
            shape.sharedMaterial = material;
        }

        Collider[] shapes = loose.GetComponentsInChildren<Collider>();
        var rigid = loose.GetComponent<Rigidbody>();
        rigid.useGravity = true;
        rigid.mass = part.MassOverride > 0f ? part.MassOverride : part.Type switch
        {
            SprintBreakawayPart.Kind.Wheel => 22f,
            SprintBreakawayPart.Kind.Door => 27f,
            SprintBreakawayPart.Kind.Hood => 15f,
            SprintBreakawayPart.Kind.Hatch => 19f,
            SprintBreakawayPart.Kind.Bumper => 8f,
            SprintBreakawayPart.Kind.Fender => 4.8f,
            SprintBreakawayPart.Kind.Sill => 3.5f,
            SprintBreakawayPart.Kind.UnderbodyTrim => 2.2f,
            SprintBreakawayPart.Kind.Exhaust => 12f,
            _ => 2.4f
        };
        rigid.collisionDetectionMode = part.Wheel ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.ContinuousDynamic;
        rigid.maxDepenetrationVelocity = 2.6f;
        rigid.interpolation = RigidbodyInterpolation.Interpolate;
        rigid.angularDamping = .10f;
        rigid.maxAngularVelocity = 240f;
        rigid.linearVelocity = body.GetPointVelocity(center);
        rigid.angularVelocity = body.angularVelocity +
            (part.Wheel ? part.Model.right * Mathf.Clamp(part.Wheel.rpm * (Mathf.PI / 30f),-225f,225f) : Vector3.zero);

        part.Detached = true;
        foreach (var collider in part.Colliders) collider.enabled = false;
        part.Model.gameObject.SetActive(false);
        if (part.Wheel)
        {
            part.Wheel.motorTorque = part.Wheel.brakeTorque = 0f;
            part.Wheel.enabled = false;
        }
        float oldMass = body.mass;
        float remaining = Mathf.Max(intactMass*.75f - vehicle.MechanicalSeparatedMass,oldMass - rigid.mass);
        Vector3 offset = body.transform.InverseTransformPoint(center);
        if (part.Type == SprintBreakawayPart.Kind.DriveUnit)
        {
            if (vehicle.Tuning.electricDrive && offset.z > 0f) FrontDriveIntegrity = 0f;
            else RearDriveIntegrity = 0f;
        }
        if (part.Type == SprintBreakawayPart.Kind.Suspension)
            vehicle.BendSuspension(center,-Mathf.Sign(offset.x)*body.transform.right,.85f);
        body.centerOfMass = (body.centerOfMass*oldMass - offset*(oldMass-remaining)) / remaining;
        body.mass = remaining;
        body.ResetInertiaTensor();
        loose.GetComponent<SprintLooseVehiclePart>().Release(shapes,ownerColliders,looseTyre);
        debris.Add(loose);
    }

    public void Repair()
    {
        FrontDriveIntegrity = RearDriveIntegrity = 1f;
        ClearDebris();
        bool changed = false;
        foreach (var part in parts)
        {
            part.PlasticStroke=0f;
            part.PlasticStep=0f;
            foreach(var mount in part.Mounts) mount.Failure=0f;
            if (part.Circuit) part.Circuit.Restore();
            if (!part.Detached) continue;
            part.Model.gameObject.SetActive(true);
            foreach (var collider in part.Colliders) collider.enabled = true;
            if (part.Wheel) part.Wheel.enabled = true;
            part.Detached = false;
            changed = true;
        }
        if (!changed) return;
        body.mass = intactMass;
        body.centerOfMass = intactCenter;
        body.ResetInertiaTensor();
    }

    public void Dispose()
    {
        ClearDebris();
        foreach (var contact in wheelContacts)
            if (contact && contact.sharedMesh) Object.Destroy(contact.sharedMesh);
    }

    private void ClearDebris()
    {
        foreach (var item in debris)
        {
            if (!item) continue;
            item.SetActive(false);
            Object.Destroy(item);
        }
        debris.Clear();
    }

    private Collider[] FitPanel(SprintBreakawayPart marker,Bounds bounds,List<Vector3> outline,SprintDeformableChassis chassis)
    {
        bool door = marker.Type == SprintBreakawayPart.Kind.Door;
        bool lid = marker.Type == SprintBreakawayPart.Kind.Hood || marker.Type == SprintBreakawayPart.Kind.Hatch;
        int bands = door || lid ? 3 : 1;
        int axis = door ? 2 : 0;
        var extents = new Bounds[bands];
        var filled = new bool[bands];
        foreach (Vector3 point in outline)
        {
            int slice = Mathf.Min(bands-1,Mathf.FloorToInt(bands * Mathf.InverseLerp(bounds.min[axis],bounds.max[axis],point[axis])));
            if (!filled[slice]) { extents[slice] = new Bounds(point,Vector3.zero); filled[slice] = true; }
            else extents[slice].Encapsulate(point);
        }

        var shapes = new List<Collider>(bands);
        for (int i = 0; i < bands; i++)
        {
            if (!filled[i]) continue;
            var box = marker.gameObject.AddComponent<BoxCollider>();
            box.center = extents[i].center;
            Vector3 size = extents[i].size;
            if (door) size.x = Mathf.Min(size.x,.18f);
            if (lid) size.y = Mathf.Min(size.y,.19f);
            if (bands > 1) size[axis] = Mathf.Max(size[axis],bounds.size[axis] / bands) + .012f;
            box.size = Vector3.Max(size,Vector3.one*.035f);
            box.sharedMaterial = material;
            chassis.Add(box);
            shapes.Add(box);
        }
        return shapes.ToArray();
    }

    private static List<Vector3> ShapePoints(SprintBreakawayPart marker)
    {
        var part = marker.transform;
        bool authored = marker.CollisionSources != null && marker.CollisionSources.Length > 0;
        var sources = authored ? marker.CollisionSources : part.GetComponentsInChildren<MeshFilter>();
        var outline = new List<Vector3>();
        foreach (var filter in sources)
        {
            if (!filter || filter.GetComponentInParent<SprintBreakawayPart>() != marker) continue;
            var mesh = filter.sharedMesh;
            if (!mesh) continue;
            var local = part.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            if (mesh.isReadable)
            {
                foreach (Vector3 point in mesh.vertices) outline.Add(local.MultiplyPoint3x4(point));
            }
            else AddBoundsCorners(mesh.bounds,local,outline);
        }
        return outline;
    }

    private static Bounds ModelBounds(Transform part)
    {
        var outline = new List<Vector3>();
        foreach (var filter in part.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.sharedMesh) continue;
            AddBoundsCorners(filter.sharedMesh.bounds,part.worldToLocalMatrix*filter.transform.localToWorldMatrix,outline);
        }
        return outline.Count == 0 ? new Bounds(Vector3.zero,Vector3.one*.2f) : BoundsOf(outline);
    }

    private static Bounds BoundsOf(List<Vector3> outline)
    {
        var bounds = new Bounds(outline[0],Vector3.zero);
        for (int i=1;i<outline.Count;i++) bounds.Encapsulate(outline[i]);
        return bounds;
    }

    private static void AddBoundsCorners(Bounds bounds,Matrix4x4 local,List<Vector3> output)
    {
        for (int x=-1;x<=1;x+=2)
        for (int y=-1;y<=1;y+=2)
        for (int z=-1;z<=1;z+=2)
            output.Add(local.MultiplyPoint3x4(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z))));
    }

    private static Mesh MakeWheelContactHull(float radius, float width)
    {
        const int segments = 12;
        var points = new Vector3[segments * 4];
        var faces = new List<int>();
        for (int ring = 0; ring < 4; ring++)
        {
            float x = width * (ring == 0 ? -.5f : ring == 1 ? -.39f : ring == 2 ? .39f : .5f);
            float section = (ring == 0 || ring == 3) ? radius * .84f : radius;
            int start = ring * segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                points[start + i] = new Vector3(x,Mathf.Cos(angle) * section,Mathf.Sin(angle) * section);
                if (ring == 0) continue;
                int next = (i + 1) % segments;
                faces.AddRange(new[] { start+i-segments,start+next-segments,start+i,start+next-segments,start+next,start+i });
            }
        }
        for (int i = 1; i < segments - 1; i++)
            faces.AddRange(new[] { 0,i+1,i,segments*3,segments*3+i,segments*3+i+1 });
        return new Mesh { name = "Sprung tire sidewall hull", vertices = points, triangles = faces.ToArray() };
    }
}
