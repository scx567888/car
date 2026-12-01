#ifndef COASTLINE_ABYSSAL_WATER_INCLUDED
#define COASTLINE_ABYSSAL_WATER_INCLUDED

half3 AbyssalHorizon(float3 ray, float time)
{
    float upper = saturate(ray.y);
    float3 sunDir = normalize(float3(-.53,.82,.22));
    float facing = saturate(dot(ray,sunDir));
    float sunGlow = pow(facing,8) * smoothstep(-.06,.4,ray.y);
    float phase = atan2(ray.x+ray.y*.55,ray.z-ray.y*.16);
    float rays = saturate(sin(phase*18+sin(phase*4)*3+time*.17)*.50+
                          sin(phase*37-time*.13)*.29-.17);
    float2 surface = ray.xz/max(ray.y,.075);
    float ripple = sin(surface.x*12+surface.y*3+sin(surface.y*7+time*.55)) *
                   sin(surface.y*17-surface.x*4-time*.78);
    float shine = pow(saturate(ripple),6) * smoothstep(.23,.82,upper);
    half3 color = lerp(half3(.014,.090,.130),half3(.045,.25,.36),smoothstep(-.22,.55,ray.y));
    return color + half3(.10,.44,.42) * (sunGlow*.75 + rays*smoothstep(.02,.62,upper)*.55 + shine*.25);
}

#endif
