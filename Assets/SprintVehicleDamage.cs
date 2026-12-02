using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public sealed class SprintVehicleDamage : MonoBehaviour
{
    private sealed class Panel
    {
        public MeshFilter Filter;
        public Mesh Original, Deformed;
        public Vector3[] Rest, Vertices;
        public Color32[] Finish;
        public SprintBreakawayPart Owner;
    }

    private readonly List<Panel> panels = new();
    private readonly List<Light> headlights = new();
    private SprintBreakableGlass[] glazing;
    private readonly SprintCrashStructure structure = new();
    private readonly SprintDeformableChassis chassis = new();
    private SprintVehicleParts breakaway;
    private Rigidbody body;
    private SprintVehicle vehicle;
    private SprintVehicleLighting lighting;
    private ParticleSystem sparks;
    private float length;
    private float lastHit = float.NegativeInfinity;
    private float lastPress = float.NegativeInfinity;
    private float pressWork, pressTravel, pressPeak;
    private Rigidbody pressingMachine;
    private float lastScrape = float.NegativeInfinity;
    private float powerLoss;
    private readonly float[] bodyZones = new float[6];
    private readonly Transform[] roofRails = new Transform[2];
    private float roofRestHeight;
    private bool[] lampStates;
    private Vector3 impactVector;
    private float impactAt = float.NegativeInfinity;
    internal float EngineIntegrity => 1f - powerLoss * .82f;
    public float PowerMultiplier => EngineIntegrity *
        Mathf.Lerp(AxleIntegrity(false),AxleIntegrity(true),vehicle ? vehicle.Tuning.frontDrive : 0f);
    internal float AxleIntegrity(bool front) => breakaway == null ? 1f :
        front ? breakaway.FrontDriveIntegrity : breakaway.RearDriveIntegrity;
    public float CabinIntrusion => structure.CabinIntrusion;
    public int FailedMountCount => (breakaway?.FailedMountCount ?? 0) + (vehicle ? vehicle.MechanicalFailedMountCount : 0);
    public int DetachedCount => breakaway?.DetachedCount ?? 0;
    public float LastImpactDeltaSpeed { get; private set; }
    public float BodyCondition(int zone) => bodyZones[zone];
    public int BrokenGlassCount
    {
        get
        {
            int count = 0;
            foreach (var pane in glazing)
                if (pane.Broken) count++;
            return count;
        }
    }
    internal void UpdateWheelContact(int index, float extension) => breakaway.UpdateWheelContact(index,extension);
    internal void SetWheelContactEnabled(bool value) => breakaway.SetWheelContactEnabled(value);
    public Vector3 ImpactKick => impactVector * Mathf.Exp(-11f * (Time.time - impactAt));

    public void Bind(Transform bodywork, Transform[] wheelModels, WheelCollider[] wheels, SprintVehicleLighting lights)
    {
        body = GetComponent<Rigidbody>();
        vehicle = GetComponent<SprintVehicle>();
        lighting = lights;
        float rear = 0f, front = 0f;
        bool hasDoors = bodywork.GetComponentInChildren<SprintBreakawayPart>();
        foreach (var box in GetComponents<BoxCollider>())
        {
            if (hasDoors && box.size.z > 2f)
            {
                var size = box.size;
                size.x *= .85f;
                box.size = size;
            }
            chassis.Add(box);
            rear = Mathf.Min(rear, box.center.z - box.size.z * .5f);
            front = Mathf.Max(front, box.center.z + box.size.z * .5f);
        }
        length = Mathf.Max(front - rear, 3.8f);
        foreach (var sphere in GetComponents<SphereCollider>()) chassis.Add(sphere);
        AddRoofRails(bodywork);
        breakaway = new SprintVehicleParts(bodywork, body, wheelModels, wheels, chassis);
        glazing = bodywork.GetComponentsInChildren<SprintBreakableGlass>();
        foreach (var filter in bodywork.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.sharedMesh || !filter.sharedMesh.isReadable || filter.GetComponent<SprintBreakableGlass>()) continue;
            panels.Add(new Panel { Filter = filter, Original = filter.sharedMesh, Owner = filter.GetComponentInParent<SprintBreakawayPart>() });
        }
        foreach (var lamp in GetComponentsInChildren<Light>())
            if (lamp.transform.parent == transform && lamp.transform.localPosition.z > .6f && lamp.type == LightType.Spot)
                headlights.Add(lamp);
        lampStates = new bool[headlights.Count];
        for (int i = 0; i < headlights.Count; i++) lampStates[i] = headlights[i].enabled;
    }

    private void AddRoofRails(Transform bodywork)
    {
        float extent=vehicle.Tuning.electricDrive?.62f:.56f;
        roofRestHeight=vehicle.Tuning.electricDrive?1.34f:1.33f;
        var material=GetComponent<BoxCollider>()?.sharedMaterial;
        for(int side=-1;side<=1;side+=2)
        {
            var rail=new GameObject(side<0?"Left roof rail":"Right roof rail").transform;
            rail.SetParent(bodywork,false);
            rail.localPosition=new Vector3(side*extent,roofRestHeight,-.19f);
            roofRails[(side+1)/2]=rail;
            var shape=rail.gameObject.AddComponent<BoxCollider>();
            shape.size=new Vector3(.16f,.093f,1.24f);
            shape.sharedMaterial=material;
            chassis.Add(shape);
        }
    }

    private void UpdateRoofRails()
    {
        for(int i=0;i<roofRails.Length;i++)
        {
            var rail=roofRails[i];
            if(!rail)continue;
            var position=rail.localPosition;
            position.y=roofRestHeight-structure.RoofIntrusion(i);
            rail.localPosition=position;
        }
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (!vehicle || panels.Count == 0 || hit.contactCount == 0 || Time.fixedTime-lastHit < .035f) return;
        if (hit.rigidbody && hit.rigidbody.TryGetComponent<SprintTestMachine>(out var platen) && platen.CanCrush)
        {
            MeasurePress(hit,platen);
            return;
        }

        float strongest=0f;
        ContactPoint peak=default, secondary=default;
        bool hasSecondary=false;
        for (int i=0;i<hit.contactCount;i++)
        {
            var sample=hit.GetContact(i);
            if(IsUnderside(sample))continue;
            float approach=Mathf.Abs(Vector3.Dot(hit.relativeVelocity,sample.normal));
            if(approach<=strongest)continue;
            peak=sample;
            strongest=approach;
        }
        if(strongest<2.4f)return;
        float impulse=Mathf.Abs(Vector3.Dot(hit.impulse,peak.normal));
        float deltaSpeed=impulse/Mathf.Max(body.mass,1f);
        if(deltaSpeed<.32f)return;

        lastHit=Time.fixedTime;
        LastImpactDeltaSpeed=deltaSpeed;
        float energy=.5f*impulse*strongest;
        // The rigid-body solver reports impulse. The contact pulse spreads that
        // impulse over the estimated time occupied by crush, not a whole frame.
        float force=impulse/Mathf.Lerp(.022f,.075f,Mathf.InverseLerp(6f,52f,strongest));
        for(int i=0;i<hit.contactCount;i++)
        {
            var sample=hit.GetContact(i);
            if(IsUnderside(sample) || (sample.point-peak.point).sqrMagnitude<.46f ||
                Vector3.Dot(peak.normal,sample.normal)<.80f)continue;
            secondary=sample;
            hasSecondary=true;
            break;
        }
        float primaryShare=hasSecondary?.69f:1f;
        Respond(peak,force*primaryShare,energy*primaryShare,1.6f,strongest,deltaSpeed,false);
        if(hasSecondary)
            Respond(secondary,force*.31f,energy*.31f,1.6f,strongest,deltaSpeed*.55f,false);

        float severity=Mathf.InverseLerp(900f,95000f,energy);
        impactVector=peak.normal*(.20f*severity)+Vector3.up*(.045f*severity);
        impactAt=Time.time;
        if(severity>.12f) EmitSparks(peak,Vector3.ProjectOnPlane(hit.relativeVelocity,peak.normal),
            Mathf.RoundToInt(9+severity*19));
    }

    private void OnCollisionStay(Collision hit)
    {
        if (!vehicle || panels.Count == 0 || hit.contactCount == 0) return;
        if (hit.rigidbody && hit.rigidbody.TryGetComponent<SprintTestMachine>(out var machine) && machine.CanCrush)
        {
            MeasurePress(hit,machine);
            return;
        }
        if (Time.fixedTime-lastScrape<.14f || hit.impulse.magnitude<body.mass*.09f) return;
        for(int i=0;i<hit.contactCount;i++)
        {
            var c=hit.GetContact(i);
            if(IsUnderside(c) || Mathf.Abs(Vector3.Dot(c.normal,transform.right))<.60f)continue;
            Vector3 tangent=Vector3.ProjectOnPlane(hit.relativeVelocity,c.normal);
            if(tangent.sqrMagnitude<52f)continue;
            lastScrape=Time.fixedTime;
            Vector3 along=transform.InverseTransformDirection(tangent.normalized);
            float force=Mathf.Abs(Vector3.Dot(hit.impulse,c.normal))/Time.fixedDeltaTime;
            // Sliding transfers very little work into normal plastic deformation.
            float depth=Mathf.Min(.024f,Mathf.Max(0f,force-4200f)/850000f);
            Deform(transform.InverseTransformPoint(c.point),transform.InverseTransformDirection(c.normal),
                along,.34f,depth);
            if(depth>0f)chassis.Dent(c.point,c.normal,.34f,depth);
            EmitSparks(c,tangent,7);
            break;
        }
    }

    private void MeasurePress(Collision hit,SprintTestMachine machine)
    {
        var contact=hit.GetContact(0);
        float dt=Time.fixedDeltaTime;
        float force=Mathf.Abs(Vector3.Dot(hit.impulse,contact.normal))/dt;
        float closing=Vector3.Dot(machine.VelocityAt(contact.point)-body.GetPointVelocity(contact.point),contact.normal);
        if(vehicle.Grounded)
            closing=Mathf.Max(closing,Vector3.Dot(machine.VelocityAt(contact.point),contact.normal)*.53f);
        if(pressingMachine!=hit.rigidbody || Time.fixedTime-lastPress>.22f)
        {
            pressingMachine=hit.rigidbody;
            pressTravel=pressWork=pressPeak=0f;
            lastPress=Time.fixedTime;
        }

        if(force>body.mass*9.81f*.48f && closing>.012f)
        {
            pressPeak=Mathf.Max(pressPeak,force);
            pressTravel+=closing*dt;
            pressWork+=force*closing*dt;
        }
        if(Time.fixedTime-lastPress<.065f)return;
        Respond(contact,pressPeak,pressWork,pressTravel,closing,0f,true);
        pressTravel=pressWork=pressPeak=0f;
        lastPress=Time.fixedTime;
    }

    private bool IsUnderside(ContactPoint contact)
    {
        Vector3 local=transform.InverseTransformPoint(contact.point);
        return local.y<.37f && Mathf.Abs(Vector3.Dot(contact.normal,transform.up))>.62f;
    }

    private void Respond(ContactPoint contact,float force,float work,float travel,float speed,float delta,bool pressure)
    {
        if(work<4f || force<2600f)return;
        Vector3 point=transform.InverseTransformPoint(contact.point);
        Vector3 normal=transform.InverseTransformDirection(contact.normal);
        float structureStroke=structure.Load(point,normal,force,work,travel,body.mass*9.81f,out float cellStroke);
        float contactSheet=force>7500f?Mathf.Min(pressure?travel:.16f,Mathf.Max(0f,work-270f)/83000f):0f;
        float depth=Mathf.Min(travel,structureStroke+contactSheet*.55f);
        float reach=Mathf.Lerp(.38f,1.46f,Mathf.InverseLerp(700f,140000f,work));
        if(pressure || structureStroke>.08f)reach=Mathf.Max(reach,pressure?.92f:1.20f);
        breakaway.ApplyLoad(contact,force,work,reach,structureStroke+structure.CabinIntrusion,pressure,vehicle.UsesMechanicalChassis);

        foreach(var pane in glazing)
        {
            if(pressure) pane.StructuralLoad(contact.point,contact.normal,force,structureStroke,body);
            else pane.Strike(contact.point,contact.normal,speed,delta,body);
        }
        if(depth<=.0005f)return;

        int row=point.z>.70f?0:point.z<-.76f?2:1;
        int side=point.x>0f?1:0;
        int zone=row*2+side;
        bodyZones[zone]=Mathf.Clamp01(bodyZones[zone]+depth/(row==1?.38f:.58f));
        if(Mathf.Abs(point.x)<.35f || depth>.45f)
            bodyZones[row*2+1-side]=Mathf.Clamp01(bodyZones[row*2+1-side]+depth*.57f);
        if(cellStroke>.001f)bodyZones[2+side]=Mathf.Clamp01(bodyZones[2+side]+cellStroke*2f);

        Deform(point,normal,Vector3.zero,reach,depth);
        chassis.Dent(contact.point,contact.normal,reach,depth);
        UpdateRoofRails();
        vehicle.BendSuspension(contact.point,contact.normal,Mathf.InverseLerp(32000f,305000f,force)*Mathf.InverseLerp(.04f,.27f,depth));
        if(point.z>length*.24f || depth>.28f && Mathf.Abs(point.z)>length*.25f)
            powerLoss=Mathf.Clamp01(powerLoss+depth*.93f);
        if(point.z>length*.26f && depth>.25f && lighting) lighting.DamageHeadlamps(point.x,depth>.47f);
    }

    private void Deform(Vector3 center,Vector3 inward,Vector3 along,float radius,float depth)
    {
        bool scraping=along.sqrMagnitude>.5f;
        Vector3 hinge=Vector3.Cross(inward,Vector3.up);
        if(hinge.sqrMagnitude<.08f)hinge=Vector3.Cross(inward,Vector3.forward);
        hinge.Normalize();
        foreach(var part in panels)
        {
            if(!part.Filter.gameObject.activeInHierarchy)continue;
            Matrix4x4 toCar=transform.worldToLocalMatrix*part.Filter.transform.localToWorldMatrix;
            Matrix4x4 toMesh=toCar.inverse;
            Vector3 boundsPoint=part.Original.bounds.ClosestPoint(toMesh.MultiplyPoint3x4(center));
            Vector3 delta=toCar.MultiplyPoint3x4(boundsPoint)-center;
            if(delta.sqrMagnitude>radius*radius*(scraping?3.4f:1.25f))continue;

            float travel=breakaway.PanelTravel(part.Owner,depth,scraping);
            if(travel<=.0001f && !scraping)continue;
            part.Rest ??= part.Original.vertices;
            part.Vertices ??= (Vector3[])part.Rest.Clone();
            part.Finish ??= new Color32[part.Rest.Length];
            bool changed=false;
            for(int i=0;i<part.Rest.Length;i++)
            {
                Vector3 prior=toCar.MultiplyVector(part.Vertices[i]-part.Rest[i]);
                Vector3 vertex=toCar.MultiplyPoint3x4(part.Vertices[i]);
                Vector3 offset=vertex-center;
                float normalDistance=Vector3.Dot(offset,inward);
                Vector3 planar=offset-inward*normalDistance;
                planar-=along*(Vector3.Dot(planar,along)*.58f);
                float r=planar.magnitude/radius;
                if(r>=1f || Mathf.Abs(normalDistance)>radius*.84f)continue;

                float radial=1f-r*r;
                float coverage=radial*radial*(1f-Mathf.InverseLerp(radius*.34f,radius*.84f,Mathf.Abs(normalDistance)));
                // A compressed sheet forms a hinge at the edge of the dent. The
                // shoulder moves out slightly while the center is drawn inward.
                float fold=0f;
                if(!scraping)
                {
                    float rim=1f-Mathf.Clamp01(Mathf.Abs(r-.72f)/.19f);
                    fold=rim*rim*.115f*travel;
                }
                float hardening=1f/(1f+prior.magnitude*1.6f);
                Vector3 move=inward*(travel*coverage-fold)*hardening;
                if(!scraping)
                    move-=Vector3.Project(planar,hinge)*(.19f*coverage*travel/Mathf.Max(.25f,radius));
                var permanent=Vector3.ClampMagnitude(prior+move,1.10f);
                part.Vertices[i]=part.Rest[i]+toMesh.MultiplyVector(permanent);
                var finish=part.Finish[i];
                finish.r=(byte)Mathf.Max(finish.r,Mathf.RoundToInt(Mathf.Clamp01((scraping?.95f:travel*2.2f)*coverage)*255f));
                finish.g=(byte)Mathf.Max(finish.g,Mathf.RoundToInt(Mathf.Clamp01(permanent.magnitude*2.5f)*255f));
                part.Finish[i]=finish;
                changed=true;
            }

            if(!changed)continue;
            if(!part.Deformed)
            {
                part.Deformed=Instantiate(part.Original);
                part.Deformed.name=part.Original.name+" (plastic deformation)";
                part.Deformed.MarkDynamic();
                part.Filter.sharedMesh=part.Deformed;
            }
            part.Deformed.SetVertices(part.Vertices);
            part.Deformed.SetColors(part.Finish);
            part.Deformed.RecalculateBounds();
            part.Deformed.RecalculateNormals();
        }
    }

    public void Repair()
    {
        LastImpactDeltaSpeed = 0f;
        structure.Repair();
        UpdateRoofRails();
        pressWork=pressTravel=pressPeak=0f;
        pressingMachine=null;
        lastPress=float.NegativeInfinity;
        System.Array.Clear(bodyZones, 0, bodyZones.Length);
        if (lampStates == null) return;
        foreach (var pane in glazing) pane.Repair();
        breakaway.Repair();
        chassis.Repair();
        foreach (var part in panels)
        {
            if (!part.Deformed) continue;
            part.Filter.sharedMesh = part.Original;
            Destroy(part.Deformed);
            part.Deformed = null;
            part.Vertices = null;
            part.Finish = null;
        }
        for (int i = 0; i < headlights.Count; i++) headlights[i].enabled = lampStates[i];
        if (lighting) lighting.RepairHeadlamps();
        if (sparks) sparks.Clear();
        powerLoss = 0f;
        impactVector = Vector3.zero;
        impactAt = float.NegativeInfinity;
        lastHit = lastScrape = float.NegativeInfinity;
    }

    private void EmitSparks(ContactPoint contact, Vector3 tangent, int count)
    {
        if (!sparks)
        {
            var sparkMaterial = Resources.Load<Material>("SprintImpactSparks");
            if (!sparkMaterial) return;
            var effect = new GameObject("Impact sparks");
            effect.SetActive(false);
            effect.transform.SetParent(transform, false);
            sparks = effect.AddComponent<ParticleSystem>();
            var settings = sparks.main;
            settings.playOnAwake = false;
            settings.loop = false;
            settings.duration = .6f;
            settings.maxParticles = 64;
            settings.gravityModifier = .82f;
            settings.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = sparks.shape;
            shape.enabled = false;
            var emission = sparks.emission;
            emission.enabled = false;
            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2.4f;
            renderer.velocityScale = .105f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            effect.SetActive(true);
        }

        Vector3 direction = tangent.normalized;
        float drag = Mathf.Min(tangent.magnitude * .22f, 8f);
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            emit.position = contact.point + contact.normal * .045f;
            emit.velocity = direction * drag + contact.normal * Random.Range(.5f, 2.6f) +
                Random.insideUnitSphere * 3.2f + Vector3.up * Random.Range(.8f, 4.3f);
            emit.startLifetime = Random.Range(.17f, .48f);
            emit.startSize = Random.Range(.035f, .069f);
            emit.startColor = Color.Lerp(new Color(.99f,.36f,.07f), new Color(1f,.90f,.38f), Random.value);
            sparks.Emit(emit, 1);
        }
    }

    private void OnDestroy()
    {
        breakaway?.Dispose();
        foreach (var part in panels)
            if (part.Deformed) Destroy(part.Deformed);
    }
}
