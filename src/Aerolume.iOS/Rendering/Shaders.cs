namespace Aerolume.iOS.Rendering;

/// <summary>Metal Shading Language source, compiled at runtime by the device.</summary>
static class Shaders
{
    public const string Source = """
#include <metal_stdlib>
using namespace metal;

struct Frame {
    float4x4 viewProj;
    float4x4 invViewProj;
    float4x4 shadowViewProj;
    float4 cameraPos;
    float4 cameraRight;
    float4 cameraUp;
    float4 sunDir;        // xyz toward sun, w = intensity
    float4 sunColor;
    float4 skyAmbient;
    float4 groundAmbient;
    float4 fogColor;      // w = fog density
    float4 params;        // x time, y exposure, z night factor, w spot count
    float4 horizonColor;
    float4 zenithColor;
    float4 spotPos[8];    // w = range
    float4 spotDir[8];    // w = cos(outer)
    float4 spotColor[8];  // w = cos(inner)
};

struct Object {
    float4x4 model;
    float4 tint;
    float4 emissive;
    float4 material;      // x specular, y shininess, z use texture, w receive shadow
};

struct VIn {
    float3 pos [[attribute(0)]];
    float3 nrm [[attribute(1)]];
    float2 uv  [[attribute(2)]];
    float4 col [[attribute(3)]];
};

struct VOut {
    float4 position [[position]];
    float3 world;
    float3 normal;
    float2 uv;
    float4 color;
    float4 shadowPos;
};

static float3 aces(float3 x) {
    const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
    return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
}

static float3 applyFog(float3 color, float3 world, constant Frame& f) {
    float3 d = world - f.cameraPos.xyz;
    float dist = length(d);
    // denser haze near the ground
    float heightFactor = exp(-max(min(world.y, f.cameraPos.y), 0.0) * 0.00012);
    float fog = 1.0 - exp(-dist * f.fogColor.w * heightFactor);
    return mix(color, f.fogColor.rgb, saturate(fog));
}

vertex VOut vs_lit(VIn in [[stage_in]], constant Frame& f [[buffer(1)]], constant Object& o [[buffer(2)]]) {
    VOut out;
    float4 w = o.model * float4(in.pos, 1.0);
    out.world = w.xyz;
    out.position = f.viewProj * w;
    out.normal = normalize((o.model * float4(in.nrm, 0.0)).xyz);
    out.uv = in.uv;
    out.color = in.col * o.tint;
    out.shadowPos = f.shadowViewProj * w;
    return out;
}

static float shadowAt(depth2d<float> sm, sampler s, float4 sp) {
    float3 p = sp.xyz / sp.w;
    float2 uv = p.xy * float2(0.5, -0.5) + 0.5;
    if (any(uv < 0.0) || any(uv > 1.0) || p.z > 1.0 || p.z < 0.0) return 1.0;
    float2 texel = 1.0 / float2(sm.get_width(), sm.get_height());
    float lit = 0.0;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++) {
            float d = sm.sample(s, uv + float2(x, y) * texel * 1.5);
            lit += (p.z - 0.0008 <= d) ? 1.0 : 0.0;
        }
    return lit / 9.0;
}

fragment float4 fs_lit(VOut in [[stage_in]],
                       constant Frame& f [[buffer(1)]],
                       constant Object& o [[buffer(2)]],
                       texture2d<float> tex [[texture(0)]],
                       depth2d<float> shadowMap [[texture(1)]],
                       sampler s [[sampler(0)]],
                       sampler ss [[sampler(1)]]) {
    float3 V = normalize(f.cameraPos.xyz - in.world);
    float3 N = normalize(in.normal);
    if (dot(N, V) < 0.0) N = -N;                       // two-sided lighting

    float4 base = in.color;
    base.rgb *= base.rgb;                              // vertex colours are authored in sRGB-ish space
    if (o.material.z > 0.5) base.rgb *= tex.sample(s, in.uv).rgb;

    float3 L = normalize(f.sunDir.xyz);
    float nl = max(dot(N, L), 0.0);
    float sh = o.material.w > 0.5 ? shadowAt(shadowMap, ss, in.shadowPos) : 1.0;
    float3 sun = f.sunColor.rgb * f.sunDir.w * nl * sh;
    float3 amb = mix(f.groundAmbient.rgb, f.skyAmbient.rgb, N.y * 0.5 + 0.5);
    float3 H = normalize(L + V);
    float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(N, V)), 5.0);
    float spec = pow(max(dot(N, H), 0.0), o.material.y) * o.material.x * sh * f.sunDir.w * (0.3 + fres);

    float3 local = 0.0;
    float3 localSpec = 0.0;
    int count = int(f.params.w);
    for (int i = 0; i < count; i++) {
        float3 d = f.spotPos[i].xyz - in.world;
        float dist = length(d);
        float3 Ld = d / max(dist, 0.001);
        float range = f.spotPos[i].w;
        float falloff = saturate(1.0 - pow(dist / range, 4.0));
        float att = falloff * falloff * (900.0 / (900.0 + dist * dist));
        float cone = smoothstep(f.spotDir[i].w, f.spotColor[i].w, dot(-Ld, f.spotDir[i].xyz));
        float lnl = max(dot(N, Ld), 0.0);
        local += f.spotColor[i].rgb * att * cone * lnl;
        float3 Hl = normalize(Ld + V);
        localSpec += f.spotColor[i].rgb * att * cone * pow(max(dot(N, Hl), 0.0), 32.0) * o.material.x * 1.5;
    }

    float3 color = base.rgb * (sun + amb + local) + spec * f.sunColor.rgb + localSpec + o.emissive.rgb;
    color = applyFog(color, in.world, f);
    color = aces(color * f.params.y);
    return float4(color, 1.0);
}

// --- shadow map (depth only)
vertex float4 vs_shadow(VIn in [[stage_in]], constant Frame& f [[buffer(1)]], constant Object& o [[buffer(2)]]) {
    return f.shadowViewProj * (o.model * float4(in.pos, 1.0));
}

// --- sky
struct SkyOut { float4 position [[position]]; float2 ndc; };

vertex SkyOut vs_sky(uint vid [[vertex_id]]) {
    float2 p = float2((vid << 1) & 2, vid & 2) * 2.0 - 1.0;
    SkyOut o; o.position = float4(p, 0.0, 1.0); o.ndc = p; return o;
}

static float hash3(float3 p) {
    p = fract(p * 0.3183099 + 0.1);
    p *= 17.0;
    return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

fragment float4 fs_sky(SkyOut in [[stage_in]], constant Frame& f [[buffer(1)]]) {
    float4 wp = f.invViewProj * float4(in.ndc, 1.0, 1.0);
    float3 dir = normalize(wp.xyz / wp.w - f.cameraPos.xyz);
    float h = dir.y;
    float3 sunD = normalize(f.sunDir.xyz);
    float3 sky = mix(f.horizonColor.rgb, f.zenithColor.rgb, pow(saturate(h), 0.42));
    float sd = max(dot(dir, sunD), 0.0);
    float day = 1.0 - f.params.z;
    // Mie-ish glow around the sun and a crisp disk
    sky += f.sunColor.rgb * (pow(sd, 10.0) * 0.30 + pow(sd, 64.0) * 0.6) * (0.25 + 0.75 * day) * saturate(f.sunDir.w);
    sky += f.sunColor.rgb * smoothstep(0.9993, 0.9997, sd) * 25.0 * saturate(f.sunDir.w);
    // below the horizon: haze to the fog colour
    sky = mix(sky, f.fogColor.rgb, saturate(-h * 6.0 + 0.04));
    // stars at night
    if (f.params.z > 0.5 && h > 0.0) {
        float3 cell = floor(dir * 420.0);
        float star = step(0.9975, hash3(cell));
        sky += star * (0.4 + hash3(cell + 7.0)) * f.params.z * saturate(h * 6.0) * 0.9;
    }
    float3 c = aces(sky * f.params.y);
    return float4(c, 1.0);
}

// --- light glows (instanced billboards, additive)
struct LampInstance { float4 posSize; float4 color; };
struct GlowOut { float4 position [[position]]; float2 uv; float3 color; };

vertex GlowOut vs_glow(uint vid [[vertex_id]], uint iid [[instance_id]],
                       const device LampInstance* lamps [[buffer(0)]],
                       constant Frame& f [[buffer(1)]]) {
    LampInstance L = lamps[iid];
    float2 corner = float2((vid & 1) ? 1.0 : -1.0, (vid & 2) ? 1.0 : -1.0);
    float3 toCam = f.cameraPos.xyz - L.posSize.xyz;
    float dist = length(toCam);
    float night = f.params.z;
    float size = max(L.posSize.w * mix(0.8, 1.6, night), dist * mix(0.0016, 0.0032, night));
    float3 p = L.posSize.xyz + normalize(toCam) * 0.8 + (f.cameraRight.xyz * corner.x + f.cameraUp.xyz * corner.y) * size;
    GlowOut o;
    o.position = f.viewProj * float4(p, 1.0);
    o.uv = corner;
    float vis = exp(-dist * f.fogColor.w * 0.6);
    o.color = L.color.rgb * L.color.w * mix(0.55, 1.5, night) * vis;
    return o;
}

fragment float4 fs_glow(GlowOut in [[stage_in]]) {
    float r = length(in.uv);
    if (r > 1.0) discard_fragment();
    float core = pow(saturate(1.0 - r), 2.2);
    float hot = smoothstep(0.35, 0.0, r);
    float3 c = in.color * (core * 0.9 + hot * 0.8);
    return float4(c, 1.0);
}
""";
}
