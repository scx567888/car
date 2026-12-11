using System;
using System.Collections.Generic;
using UnityEngine;

internal interface ISprintChassis : IDisposable
{
    int Gear { get; }
    float EngineRpm { get; }
    float IndicatedSpeed { get; }
    float Torque { get; }
    float Slip { get; }
    float RoughRoadAudio { get; }
    bool HasFlat { get; }
    bool Grounded { get; }
    float Throttle { get; }
    float BrakePressure { get; }
    float BrakePedalTravel { get; }
    float AcceleratorTravel { get; }
    float ColumnDegrees { get; }
    int FailedMountCount { get; }
    bool DriveInterrupted { get; }
    Vector2 RearOutputTorque { get; }
    bool HasPhysicalCarriers { get; }
    float SeparatedMass { get; }
    bool CanSelectDirection { get; }
    IReadOnlyList<Collider> ContactShapes { get; }

    int WheelCondition(int index);
    bool TryGetGround(int index, out SprintMechanicalChassis.GroundContact contact);
    void Step(float dt, float accelerator, bool brake, bool reverse, bool clutchPedal, bool lineLock,
        float steer, float maximum, float engineIntegrity, float frontIntegrity, float rearIntegrity);
    void UpdateVisuals();
    void ResetPose();
}
