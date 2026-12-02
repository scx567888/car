using System;
using System.Collections.Generic;
using UnityEngine;
using static SprintMechanicalMounts;

internal sealed class SprintMechanicalSuspension : IDisposable
{
    private readonly struct Strength
    {
        internal readonly float Mass, Yield, Inboard, Outboard;
        internal Strength(float mass, float yield, float inboard, float outboard) =>
            (Mass, Yield, Inboard, Outboard) = (mass, yield, inboard, outboard);
    }

    private sealed class Arm
    {
        internal Rigidbody Body;
        internal ConfigurableJoint Inboard, Outboard;
        internal SprintBmwLinkVisual View;
        internal Vector3 RestPosition, ViewPosition, ViewScale, OuterAnchor;
        internal Quaternion RestRotation, ViewRotation;
        internal float Length, Yield, Plastic, FilteredAxialLoad;
        internal bool Damper, LoadArm;
        internal bool Connected => Inboard && Outboard;
        internal int Failed => (Inboard ? 0 : 1) + (Outboard ? 0 : 1);
    }

    private readonly Rigidbody chassis, upright, carrier;
    private readonly Transform group;
    private readonly float staticToe;
    private readonly List<Arm> arms = new();
    private readonly float staticLoad, spring, damping, travel;
    private readonly Arm springArm, toeLink;
    private readonly SprintBmwLinkVisual rearSpring;
    private readonly Vector3 springTop, springBottom, rearSpringScale;
    private readonly Quaternion rearSpringRotation;
    private readonly float springRest;
    private readonly SprintStrut frontStrut;
    private readonly Rigidbody sleeve, piston;
    private readonly ConfigurableJoint topMount, guide;
    private readonly FixedJoint clamp;
    private readonly Vector3 sleeveRest, pistonRest;
    private readonly Quaternion strutRest;
    internal float Mass { get; }

    internal bool Attached
    {
        get
        {
            if (clamp && guide && topMount) return true;
            foreach (var arm in arms)
                if (arm.Connected) return true;
            return false;
        }
    }

    internal int FailedMounts
    {
        get
        {
            int count = frontStrut ? (clamp ? 0 : 1) + (guide ? 0 : 1) + (topMount ? 0 : 1) : 0;
            foreach (var arm in arms) count += arm.Failed;
            return count;
        }
    }

    internal bool AlignmentDamaged
    {
        get
        {
            if (FailedMounts > 0) return true;
            foreach (var arm in arms)
                if (Mathf.Abs(arm.Plastic) > .002f) return true;
            return false;
        }
    }

    internal static SprintMechanicalSuspension TryBuild(Rigidbody chassis, Rigidbody carrier, Rigidbody upright, Transform wheel, bool front,
        float staticLoad, float spring, float damping, float travel, SprintMechanicalMounts mounts,
        Transform group, SprintBmwLinkVisual[] links, SprintStrut[] struts)
    {
        var views = Array.FindAll(links, link => link.Wheel == wheel &&
            link.TryGetComponent<SprintAssemblyPart>(out var part) && Profile(part.DisplayName).Mass > 0f);
        var strut = front ? Array.Find(struts, item => item.wheel == wheel) : null;
        var coil = front ? null : Array.Find(links, link => link.Wheel == wheel &&
            link.TryGetComponent<SprintAssemblyPart>(out var part) && part.DisplayName.EndsWith("后独立弹簧"));
        if (front ? views.Length != 2 || !strut : views.Length != 6 || !coil) return null;
        return new SprintMechanicalSuspension(chassis, carrier, upright, staticLoad, spring, damping, travel, mounts, group, views, strut, coil);
    }

    private SprintMechanicalSuspension(Rigidbody chassis, Rigidbody carrier, Rigidbody upright, float staticLoad, float spring, float damping,
        float travel, SprintMechanicalMounts mounts, Transform group, SprintBmwLinkVisual[] views, SprintStrut strut, SprintBmwLinkVisual coil)
    {
        this.chassis = chassis;
        this.carrier = carrier;
        this.group = group;
        staticToe = -Mathf.Sign(Vector3.Dot(upright.position - chassis.position, chassis.rotation * Vector3.right)) * .16f * Mathf.Deg2Rad;
        this.upright = upright;
        this.staticLoad = staticLoad;
        this.spring = spring;
        this.damping = damping;
        this.travel = travel;
        foreach (var view in views)
        {
            string name = view.GetComponent<SprintAssemblyPart>().DisplayName;
            var arm = BuildArm(mounts, view, name, Profile(name));
            arms.Add(arm);
            Mass += arm.Body.mass;
            if (arm.LoadArm) springArm = arm;
            if (name.EndsWith("后前束拉杆")) toeLink = arm;
        }

        if (strut)
        {
            frontStrut = strut;
            Vector3 top = strut.transform.position;
            Vector3 bottom = upright.position + strut.transform.parent.TransformVector(strut.hubOffset);
            var rotation = Quaternion.FromToRotation(chassis.rotation * Vector3.up, (top - bottom).normalized) * chassis.rotation;
            sleeve = mounts.Body(group, strut.GetComponent<SprintAssemblyPart>().DisplayName + " · 筒身", bottom, rotation, 5.2f, Vector3.one * .095f);
            piston = mounts.Body(group, strut.GetComponent<SprintAssemblyPart>().DisplayName + " · 活塞", top, rotation, 2.4f, Vector3.one * .04f);
            var shape = sleeve.gameObject.AddComponent<CapsuleCollider>();
            shape.radius = .052f;
            shape.height = .32f;
            shape.center = Vector3.up * .12f;
            mounts.AddShape(shape);
            clamp = sleeve.gameObject.AddComponent<FixedJoint>();
            clamp.connectedBody = upright;
            clamp.breakForce = 105000f;
            clamp.breakTorque = 15400f;
            guide = At(piston, sleeve, top, 82000f, 7900f);
            guide.axis = Vector3.up;
            guide.secondaryAxis = Vector3.right;
            guide.angularXMotion = guide.angularYMotion = guide.angularZMotion = ConfigurableJointMotion.Locked;
            guide.xMotion = ConfigurableJointMotion.Limited;
            guide.linearLimit = new SoftJointLimit { limit = travel * 1.12f, contactDistance = .010f };
            guide.xDrive = new JointDrive { positionDamper = damping, maximumForce = 15500f };
            topMount = At(piston, chassis, top, 60500f);
            sleeveRest = LocalPoint(chassis, bottom);
            pistonRest = LocalPoint(chassis, top);
            strutRest = Quaternion.Inverse(chassis.rotation) * rotation;
            springRest = Vector3.Distance(top, bottom);
            frontStrut.enabled = false;
            Mass += sleeve.mass + piston.mass;
        }
        else
        {
            rearSpring = coil;
            rearSpringScale = coil.transform.localScale;
            rearSpringRotation = coil.transform.localRotation;
            springTop = LocalPoint(chassis, coil.transform.position);
            springBottom = LocalPoint(springArm.Body, upright.position + chassis.rotation * coil.WheelPickup);
            springRest = Vector3.Distance(Point(chassis, springTop), Point(springArm.Body, springBottom));
            rearSpring.enabled = false;
        }
    }

    private Arm BuildArm(SprintMechanicalMounts mounts, SprintBmwLinkVisual view, string name, Strength profile)
    {
        Vector3 inner = view.transform.position;
        Vector3 outer = upright.position + upright.rotation * view.WheelPickup;
        Vector3 delta = outer - inner;
        float length = delta.magnitude;
        Quaternion rotation = Quaternion.FromToRotation(chassis.rotation * Vector3.up, delta.normalized) * chassis.rotation;
        var part = mounts.Body(group, name, (outer + inner) * .5f, rotation, profile.Mass, new Vector3(.085f, .036f, .085f));
        var shape = part.gameObject.AddComponent<CapsuleCollider>();
        shape.radius = name.EndsWith("承簧控制臂") ? .048f : .025f;
        shape.height = length + 2f * shape.radius;
        mounts.AddShape(shape);
        var arm = new Arm
        {
            Body = part, View = view, Length = length, Yield = profile.Yield,
            LoadArm = name.EndsWith("承簧控制臂"), Damper = name.EndsWith("独立减振器"),
            RestPosition = LocalPoint(chassis, part.position), RestRotation = Quaternion.Inverse(chassis.rotation) * rotation,
            ViewPosition = view.transform.localPosition, ViewRotation = view.transform.localRotation, ViewScale = view.transform.localScale,
            Inboard = At(part, name.EndsWith("独立减振器") ? chassis : carrier, inner, profile.Inboard),
            Outboard = At(part, upright, outer, profile.Outboard)
        };
        arm.OuterAnchor = arm.Outboard.anchor;
        if (!arm.Damper)
        {
            // Refine the coupled hard points without changing either side's effective mass.
            part.solverIterations = 64;
            part.solverVelocityIterations = 18;
        }
        if (arm.LoadArm)
        {
            // The lower spring seat sits off the arm's ball-centre line. Its inner rubber bush
            // restrains roll about that line so the loaded seat cannot flip under the spring.
            arm.Inboard.axis = Vector3.up;
            arm.Inboard.secondaryAxis = Vector3.right;
            arm.Inboard.angularXMotion = ConfigurableJointMotion.Limited;
            arm.Inboard.lowAngularXLimit = new SoftJointLimit { limit = -8f, contactDistance = 1f };
            arm.Inboard.highAngularXLimit = new SoftJointLimit { limit = 8f, contactDistance = 1f };
            arm.Inboard.angularXLimitSpring = new SoftJointLimitSpring { spring = 17500f, damper = 1200f };
            arm.Inboard.breakTorque = 4500f;
        }
        arm.Outboard.axis = Vector3.up;
        arm.Outboard.secondaryAxis = Vector3.right;
        if (arm.Damper)
        {
            arm.Outboard.xMotion = ConfigurableJointMotion.Limited;
            arm.Outboard.linearLimit = new SoftJointLimit { limit = travel * 1.36f, contactDistance = .01f };
            arm.Outboard.xDrive = new JointDrive { positionDamper = damping * 1.18f, maximumForce = 17000f };
        }
        view.enabled = false;
        return arm;
    }

    private static Strength Profile(string name)
    {
        if (name.EndsWith("前横向控制臂")) return new(2.8f, 29000f, 68500f, 57000f);
        if (name.EndsWith("前推力杆")) return new(3.4f, 34500f, 78000f, 64000f);
        if (name.EndsWith("后承簧控制臂")) return new(4.6f, 38500f, 81000f, 73000f);
        if (name.EndsWith("后牵引连杆")) return new(2.1f, 24500f, 58000f, 49000f);
        if (name.EndsWith("后外倾连杆")) return new(2.25f, 25500f, 63000f, 55000f);
        if (name.EndsWith("后半拖曳臂")) return new(3.2f, 33000f, 74500f, 63500f);
        if (name.EndsWith("后前束拉杆")) return new(1.45f, 16500f, 40500f, 34600f);
        if (name.EndsWith("后独立减振器")) return new(3.5f, 42000f, 49000f, 62000f);
        return default;
    }

    internal void Step(float dt)
    {
        float loadBlend = 1f - Mathf.Exp(-dt / .025f);
        foreach (var arm in arms)
        {
            if (!arm.Connected || arm.Damper) continue;
            Vector3 axis = arm.Body.rotation * Vector3.up;
            float axialLoad = Vector3.Dot(arm.Outboard.currentForce, axis);
            arm.FilteredAxialLoad = Mathf.Lerp(arm.FilteredAxialLoad, axialLoad, loadBlend);
            float yield = arm.Yield * (1f + 8f * Mathf.Abs(arm.Plastic));
            // A brief load can still buckle a link if it exceeds the short-pulse yield limit.
            float damagingLoad = Mathf.Abs(axialLoad) > 2.4f * yield ? axialLoad : arm.FilteredAxialLoad;
            float overload = Mathf.Abs(damagingLoad) - yield;
            if (overload <= 0f) continue;
            arm.Plastic = Mathf.Clamp(arm.Plastic + Mathf.Sign(damagingLoad) * overload / 115000f * dt, -.13f, .075f);
            arm.Outboard.anchor = arm.OuterAnchor + Vector3.up * arm.Plastic;
        }

        if (frontStrut)
        {
            if (clamp && guide && topMount)
                SpringBetween(piston, piston.position, sleeve, sleeve.position, springRest, staticLoad, spring);
            return;
        }

        // The separate spring bears on the lower arm, so its motion ratio falls out of the pickup positions.
        if (springArm.Inboard || springArm.Outboard)
        {
            const float motionRatio = .60f;
            SpringBetween(chassis, Point(chassis, springTop), springArm.Body, Point(springArm.Body, springBottom),
                springRest, staticLoad / motionRatio, spring / (motionRatio * motionRatio));
        }
        ApplyRearBushing(dt);
    }

    private void ApplyRearBushing(float dt)
    {
        if (toeLink?.Connected != true) return;
        Vector3 axis = carrier.rotation * Vector3.up;
        Vector3 neutral = carrier.rotation * Vector3.forward;
        Vector3 direction = Vector3.ProjectOnPlane(upright.rotation * Vector3.forward, axis);
        float yaw = Vector3.SignedAngle(neutral, direction, axis) * Mathf.Deg2Rad - staticToe;
        // Loaded rubber develops a restoring moment before it reaches the travel stop.
        // Plastic elongation opens up play, and a disconnected link carries no moment.
        float play = .22f * Mathf.Deg2Rad + Mathf.Abs(toeLink.Plastic) * 9.5f;
        float deflection = Mathf.Max(0f, Mathf.Abs(yaw) - play) * Mathf.Sign(yaw);
        float rate = Vector3.Dot(upright.angularVelocity - carrier.angularVelocity, axis);
        float stiffness = Mathf.Lerp(34000f, 85000f, Mathf.InverseLerp(.9f, 3.2f, Mathf.Abs(yaw) * Mathf.Rad2Deg));
        const float damping = 310f;
        // The bearing locks wheel yaw to the upright, so the tyre and rotor contribute inertia.
        float inverseInertia = 1f / (upright.inertiaTensor.y + .65f) + 1f / carrier.inertiaTensor.y;
        float implicitDamping = damping + stiffness * dt;
        float moment = -(stiffness * deflection + implicitDamping * rate) / (1f + dt * inverseInertia * implicitDamping);
        moment = Mathf.Clamp(moment, -2800f, 2800f);
        upright.AddTorque(axis * moment);
        carrier.AddTorque(-axis * moment);
    }

    private void SpringBetween(Rigidbody upper, Vector3 top, Rigidbody lower, Vector3 bottom,
        float rest, float preload, float rate)
    {
        Vector3 delta = top - bottom;
        float length = delta.magnitude;
        if (length < .001f) return;
        Vector3 axis = delta / length;
        float compression = rest - length;
        float motion = frontStrut ? 1f : .60f;
        float bump = Mathf.InverseLerp(travel * .62f * motion, travel * 1.03f * motion, compression);
        float load = Mathf.Max(0f, preload + rate * compression) + 5500f * bump * bump;
        Vector3 force = axis * Mathf.Min(load, staticLoad * 6f);
        upper.AddForceAtPosition(force, top);
        lower.AddForceAtPosition(-force, bottom);
    }

    internal void UpdateVisuals()
    {
        foreach (var arm in arms)
        {
            Transform part = arm.Body.transform;
            Vector3 origin = part.position - part.up * (arm.Length * .5f);
            Vector3 end = part.position + part.up * (arm.Length * .5f + arm.Plastic);
            if (arm.Damper && arm.Outboard) end = Point(upright, arm.Outboard.connectedAnchor);
            SetLink(arm.View.transform, arm.ViewScale, arm.Length, origin, end);
        }
        if (frontStrut)
            frontStrut.SetWorldEnds(piston.transform.position, sleeve.transform.position);
        else
            SetLink(rearSpring.transform, rearSpringScale, springRest, Point(chassis, springTop), Point(springArm.Body, springBottom));
    }

    private static void SetLink(Transform view, Vector3 scale, float rest, Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        if (delta.sqrMagnitude < .00001f) return;
        view.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, delta));
        view.localScale = new Vector3(scale.x, scale.y * delta.magnitude / rest, scale.z);
    }

    internal void ResetPose()
    {
        foreach (var arm in arms)
        {
            arm.FilteredAxialLoad = 0f;
            if (arm.Inboard || arm.Outboard)
                Place(arm.Body, Point(chassis, arm.RestPosition), chassis.rotation * arm.RestRotation);
        }
        if (!frontStrut) return;
        if (clamp || guide) Place(sleeve, Point(chassis, sleeveRest), chassis.rotation * strutRest);
        if (topMount || guide) Place(piston, Point(chassis, pistonRest), chassis.rotation * strutRest);
    }

    public void Dispose()
    {
        foreach (var arm in arms)
        {
            if (arm.View)
            {
                arm.View.transform.SetLocalPositionAndRotation(arm.ViewPosition, arm.ViewRotation);
                arm.View.transform.localScale = arm.ViewScale;
                arm.View.enabled = true;
            }
            Remove(arm.Body);
        }
        if (frontStrut)
        {
            frontStrut.RestoreWorldEnds();
            frontStrut.enabled = true;
        }
        if (rearSpring)
        {
            rearSpring.transform.localScale = rearSpringScale;
            rearSpring.transform.localRotation = rearSpringRotation;
            rearSpring.enabled = true;
        }
        Remove(sleeve);
        Remove(piston);
    }
}
