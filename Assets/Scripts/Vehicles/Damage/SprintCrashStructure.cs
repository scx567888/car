using UnityEngine;

// Lumped force and work capacities, calibrated for the game in SI units.
internal readonly struct SprintDamageMaterial
{
    internal readonly float YieldForce, PlasticStroke, MountStrength, MountWork;

    private SprintDamageMaterial(float yieldKn,float stroke,float mountKn,float mountKj)
    {
        YieldForce=yieldKn*1000f;
        PlasticStroke=stroke;
        MountStrength=mountKn*1000f;
        MountWork=mountKj*1000f;
    }

    internal static SprintDamageMaterial For(SprintBreakawayPart.Kind kind) => kind switch
    {
        SprintBreakawayPart.Kind.Mirror => new(3,.045f,3.8f,.20f),
        SprintBreakawayPart.Kind.Lamp => new(5,.035f,5.5f,.34f),
        SprintBreakawayPart.Kind.Bumper => new(12,.22f,9f,.75f),
        SprintBreakawayPart.Kind.Fender => new(11,.24f,15f,1.4f),
        SprintBreakawayPart.Kind.Sill => new(22,.26f,26f,2.2f),
        SprintBreakawayPart.Kind.Hood => new(13,.42f,18f,2.4f),
        SprintBreakawayPart.Kind.Hatch => new(20,.40f,23f,3.6f),
        SprintBreakawayPart.Kind.Door => new(29,.34f,32f,4.8f),
        SprintBreakawayPart.Kind.Wheel => new(66,.12f,69f,7.8f),
        SprintBreakawayPart.Kind.Suspension => new(54,.16f,58f,5.5f),
        SprintBreakawayPart.Kind.Reinforcement => new(83,.50f,82f,10.5f),
        SprintBreakawayPart.Kind.DriveUnit => new(108,.09f,78f,10f),
        SprintBreakawayPart.Kind.Underfloor => new(74,.15f,76f,8f),
        SprintBreakawayPart.Kind.Cooling => new(9,.14f,13f,1.25f),
        SprintBreakawayPart.Kind.Exhaust => new(18,.20f,8f,1.5f),
        _ => new(8,.10f,8f,.75f)
    };
}

internal sealed class SprintCrashStructure
{
    private readonly float[] stroke = new float[8];
    internal float CabinIntrusion => Mathf.Max(Mathf.Max(stroke[2],stroke[3]),Mathf.Max(stroke[6],stroke[7]));
    internal float RoofIntrusion(int side) => stroke[6+side];

    // Frontal and rear loads use the two longitudinal paths. Side and roof loads
    // enter the cell at the nearest sill or roof rail.
    internal float Load(Vector3 point,Vector3 inward,float force,float work,float travel,float weight,out float cellIncrement)
    {
        int side=point.x<0 ? 0 : 1;
        float stiffnessScale=Mathf.Lerp(.83f,1.22f,Mathf.InverseLerp(12000f,24000f,weight));
        cellIncrement=0f;
        float divided=Mathf.InverseLerp(.54f,.02f,Mathf.Abs(point.x))*.45f;
        if (Mathf.Abs(inward.z)>.57f && Mathf.Abs(point.z)>.76f)
        {
            bool front=point.z>0;
            int rail=front?side:4+side;
            int other=rail^1;
            float railYield=(front?105000f:88500f)*stiffnessScale;
            float limit=front?.74f:.60f;
            float local=Compress(rail,force*(1f-divided),work*(1f-divided),travel,railYield,limit,out float residual);
            float across=Compress(other,force*divided,work*divided,travel,railYield,limit,out float otherResidual);
            int cell=2+side;
            // Load that reaches the bulkhead is only a share of the remaining
            // work. The rest goes into the subframe, opposing structure and rotation.
            cellIncrement=Compress(cell,force*.53f,(residual+otherResidual)*.12f,
                travel,235000f*stiffnessScale,.29f,out _);
            return local + across*.25f + cellIncrement;
        }

        bool roof=inward.y<-.61f && point.y>.68f;
        int path=(roof?6:2)+side;
        float yield=(roof?52000f:91000f)*stiffnessScale;
        float max=roof?.56f:.37f;
        float primary=Compress(path,force*(1f-divided),work*(1f-divided),travel,yield,max,out _);
        float opposite=Compress(path^1,force*divided,work*divided,travel,yield,max,out _);
        cellIncrement=primary+opposite*.45f;
        return cellIncrement;
    }

    private float Compress(int index,float force,float work,float travel,float yield,float maximum,out float residual)
    {
        float previous=stroke[index];
        float fraction=previous/maximum;
        // Initial fold, then material resistance rises when the member compacts.
        float resistance=yield*(.78f+.22f*Mathf.Exp(-fraction*12f)+.83f*fraction*fraction);
        residual=0f;
        if (force<=resistance||work<=0f) return 0f;
        float available=maximum-previous;
        float needed=work/resistance;
        float advance=Mathf.Min(available,needed,travel);
        stroke[index]+=advance;
        if (available<=advance+.0001f) residual=Mathf.Max(0f,work-advance*resistance);
        return advance;
    }

    internal void Repair() => System.Array.Clear(stroke,0,stroke.Length);
}
