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
    float4 cameraPos;     // w = time (s)
    float4 cameraRight;
    float4 cameraUp;
    float4 sunDir;        // xyz toward sun, w = intensity
    float4 sunColor;
    float4 skyAmbient;
    float4 groundAmbient;
    float4 fogColor;      // w = fog density
    float4 params;        // x unused, y exposure, z night factor, w spot count
    float4 horizonColor;
    float4 zenithColor;
    float4 clouds;        // x base altitude, y coverage 0..1, z thickness, w wind offset
    float4 cabin;         // xyz aircraft forward (world), w interior skylight gain
    float4 spotPos[8];    // w = range
    float4 spotDir[8];    // w = cos(outer)
    float4 spotColor[8];  // w = cos(inner)
};

struct Object {
    float4x4 model;
    float4 tint;
    float4 emissive;      // w = self-lit texture strength (cockpit displays)
    float4 material;      // x specular, y gloss (0..1), z use texture, w receive shadow
    float4 extra;         // x wing flex (m at tip), y wing root |x|, z wing tip |x|, w surface kind (1 = terrain, 2 = cockpit interior)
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

// ---------------------------------------------------------------- helpers

static float3 aces(float3 x) {
    const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
    return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
}

static float3 grade(float3 c) {
    // gentle saturation lift after tone mapping
    float l = dot(c, float3(0.2126, 0.7152, 0.0722));
    return saturate(mix(float3(l), c, 1.12));
}

static float hash2(float2 p) {
    p = fract(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

static float vnoise(float2 p) {
    float2 i = floor(p), f = fract(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = hash2(i), b = hash2(i + float2(1, 0)), c = hash2(i + float2(0, 1)), d = hash2(i + float2(1, 1));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

static float fbm(float2 p, int octaves) {
    float s = 0.0, a = 0.5, n = 0.0;
    for (int i = 0; i < octaves; i++) {
        s += vnoise(p) * a; n += a;
        p = p * 2.03 + float2(17.1, 9.2);
        a *= 0.5;
    }
    return s / n;
}

static float hash3(float3 p) {
    p = fract(p * 0.3183099 + 0.1);
    p *= 17.0;
    return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

/// Analytic sky used for the background and for reflections.
static float3 skyColor(float3 dir, constant Frame& f, bool withSun) {
    float h = dir.y;
    float3 sunD = normalize(f.sunDir.xyz);
    float night = f.params.z;
    float day = 1.0 - night;
    // Rayleigh-like gradient: deeper blue overhead, bright hazy horizon
    float3 sky = mix(f.horizonColor.rgb, f.zenithColor.rgb, pow(saturate(h), 0.38));
    sky += f.horizonColor.rgb * 0.18 * exp(-abs(h) * 18.0) * day;              // horizon brightening
    float sd = max(dot(dir, sunD), 0.0);
    float sunUp = saturate(sunD.y * 6.0 + 0.4);
    sky += f.sunColor.rgb * (pow(sd, 8.0) * 0.32 + pow(sd, 48.0) * 0.55) * (0.3 + 0.7 * day) * saturate(f.sunDir.w) * sunUp;
    if (withSun) sky += f.sunColor.rgb * smoothstep(0.99935, 0.9997, sd) * 30.0 * saturate(f.sunDir.w);
    // below the horizon: ground haze
    float3 ground = mix(f.fogColor.rgb, f.groundAmbient.rgb * 2.0, saturate(-h * 3.0));
    sky = mix(sky, ground, smoothstep(0.0, -0.08, h));
    return sky;
}

static float3 applyFog(float3 color, float3 world, constant Frame& f) {
    float3 d = world - f.cameraPos.xyz;
    float dist = length(d);
    float heightFactor = exp(-max(min(world.y, f.cameraPos.y), 0.0) * 0.00011);
    float fog = 1.0 - exp(-dist * f.fogColor.w * heightFactor);
    // haze picks up sun colour when looking toward the sun
    float sunward = pow(max(dot(normalize(d), normalize(f.sunDir.xyz)), 0.0), 6.0);
    float3 fogCol = f.fogColor.rgb + f.sunColor.rgb * sunward * 0.25 * (1.0 - f.params.z);
    return mix(color, fogCol, saturate(fog));
}

// ---------------------------------------------------------------- lit geometry

vertex VOut vs_lit(VIn in [[stage_in]], constant Frame& f [[buffer(1)]], constant Object& o [[buffer(2)]]) {
    VOut out;
    float3 p = in.pos;
    // Wing bending: quadratic deflection outboard of the root, scaled by load factor (set per frame).
    if (o.extra.x != 0.0) {
        float ax = abs(p.x);
        if (ax > o.extra.y) {
            float t = saturate((ax - o.extra.y) / (o.extra.z - o.extra.y));
            p.y += o.extra.x * t * t;
        }
    }
    float4 w = o.model * float4(p, 1.0);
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
    for (int y = -2; y <= 2; y++)
        for (int x = -2; x <= 2; x++) {
            float d = sm.sample(s, uv + float2(x, y) * texel * 1.2);
            lit += (p.z - 0.0006 <= d) ? 1.0 : 0.0;
        }
    return lit / 25.0;
}

// GGX / Smith / Schlick
static float D_GGX(float nh, float a) { float a2 = a * a; float d = nh * nh * (a2 - 1.0) + 1.0; return a2 / (M_PI_F * d * d + 1e-5); }
static float V_Smith(float nv, float nl, float a) {
    float k = a * 0.5;
    return 0.25 / ((nv * (1.0 - k) + k) * (nl * (1.0 - k) + k) + 1e-5);
}
static float F_Schlick(float vh, float f0) { return f0 + (1.0 - f0) * pow(1.0 - vh, 5.0); }

fragment float4 fs_lit(VOut in [[stage_in]],
                       constant Frame& f [[buffer(1)]],
                       constant Object& o [[buffer(2)]],
                       texture2d<float> tex [[texture(0)]],
                       depth2d<float> shadowMap [[texture(1)]],
                       sampler s [[sampler(0)]],
                       sampler ss [[sampler(1)]]) {
    float3 V = normalize(f.cameraPos.xyz - in.world);
    float3 N = normalize(in.normal);
    if (dot(N, V) < 0.0) N = -N;

    float4 base = in.color;
    base.rgb *= base.rgb;                              // authored colours are roughly sRGB
    float ao = in.color.a;                             // baked ambient occlusion (1 = open) for imported interiors
    float aoI = 1.0 - 0.85 * (1.0 - ao), aoD = 1.0 - 0.25 * (1.0 - ao);
    float4 texel = o.material.z > 0.5 ? tex.sample(s, in.uv) : float4(1.0);
    if (o.material.z > 0.5) base.rgb *= texel.rgb;
    bool interior = o.extra.w > 1.5;                   // cockpit: not lit by exterior lights or sky reflections
    if (o.emissive.w > 0.0) base.rgb *= 1.0 - 0.94 * texel.a;   // display glass: dark, it emits its own light

    // Terrain: large-scale variation so the detail texture never visibly repeats
    if (o.extra.w > 0.5) {
        float macro = fbm(in.world.xz * 0.0011, 4);
        float micro = fbm(in.world.xz * 0.045, 3);
        base.rgb *= mix(0.78, 1.2, macro) * mix(0.9, 1.08, micro);
    }

    float gloss = o.material.y;
    float rough = clamp(1.0 - gloss, 0.06, 1.0);
    float a = rough * rough;
    float specW = o.material.x;

    float3 L = normalize(f.sunDir.xyz);
    float nl = saturate(dot(N, L));
    float nv = saturate(dot(N, V)) + 1e-3;
    float3 H = normalize(L + V);
    float nh = saturate(dot(N, H)), vh = saturate(dot(V, H));
    float sh = o.material.w > 0.5 ? shadowAt(shadowMap, ss, in.shadowPos) : 1.0;

    float3 sunRad = f.sunColor.rgb * f.sunDir.w;
    float F = F_Schlick(vh, 0.04);
    float spec = D_GGX(nh, a) * V_Smith(nv, nl, a) * F * specW;
    float3 diffuse = base.rgb * (1.0 - F * specW) / M_PI_F;
    float3 color = (diffuse * M_PI_F + spec) * sunRad * nl * sh * aoD;

    // Ambient: hemisphere + sky reflection (image-based-lighting stand-in)
    float3 amb = mix(f.groundAmbient.rgb, f.skyAmbient.rgb, N.y * 0.5 + 0.5);
    if (interior) {
        // enclosed flight deck: skylight arrives through the windshield (forward and up), warmer after bouncing
        float w = max(0.25, 0.55 + 0.25 * N.y + 0.35 * dot(N, f.cabin.xyz));
        amb = (f.skyAmbient.rgb * 0.7 + f.groundAmbient.rgb * 0.3) * float3(1.0, 0.95, 0.88) * w * f.cabin.w;
    }
    color += base.rgb * amb * aoI;
    float3 R = reflect(-V, N);
    float3 env = skyColor(R, f, false) * (1.0 - rough * 0.85);
    float Fe = F_Schlick(nv, 0.04);
    color += env * Fe * specW * mix(1.0, 0.35, rough) * mix(1.0, 0.6, 1.0 - sh) * (interior ? 0.2 : 1.4) * aoI;

    // Local spot lights (landing/taxi lights, apron floods)
    int count = interior ? 0 : int(f.params.w);
    for (int i = 0; i < count; i++) {
        float3 d = f.spotPos[i].xyz - in.world;
        float dist = length(d);
        float3 Ld = d / max(dist, 0.001);
        float range = f.spotPos[i].w;
        float falloff = saturate(1.0 - pow(dist / range, 4.0));
        float att = falloff * falloff * (900.0 / (900.0 + dist * dist));
        float cone = smoothstep(f.spotDir[i].w, f.spotColor[i].w, dot(-Ld, f.spotDir[i].xyz));
        float lnl = saturate(dot(N, Ld));
        float3 Hl = normalize(Ld + V);
        float ls = D_GGX(saturate(dot(N, Hl)), max(a, 0.08)) * V_Smith(nv, lnl, max(a, 0.08)) * F_Schlick(saturate(dot(V, Hl)), 0.04) * max(specW, 0.15);
        color += (base.rgb + ls) * f.spotColor[i].rgb * att * cone * lnl;
    }

    color += o.emissive.rgb;
    if (interior) color += base.rgb * 0.05 * f.params.z;    // dim panel flood lighting at night
    // Self-lit display texels (alpha marks the live display area)
    if (o.emissive.w > 0.0) color += texel.rgb * texel.a * o.emissive.w;
    color = applyFog(color, in.world, f);
    color = grade(aces(color * f.params.y));
    return float4(color, 1.0);
}

// ---------------------------------------------------------------- shadow map

vertex float4 vs_shadow(VIn in [[stage_in]], constant Frame& f [[buffer(1)]], constant Object& o [[buffer(2)]]) {
    float3 p = in.pos;
    if (o.extra.x != 0.0) {
        float ax = abs(p.x);
        if (ax > o.extra.y) { float t = saturate((ax - o.extra.y) / (o.extra.z - o.extra.y)); p.y += o.extra.x * t * t; }
    }
    return f.shadowViewProj * (o.model * float4(p, 1.0));
}

// ---------------------------------------------------------------- sky

struct SkyOut { float4 position [[position]]; float2 ndc; };

vertex SkyOut vs_sky(uint vid [[vertex_id]]) {
    float2 p = float2((vid << 1) & 2, vid & 2) * 2.0 - 1.0;
    SkyOut o; o.position = float4(p, 0.0, 1.0); o.ndc = p; return o;
}

fragment float4 fs_sky(SkyOut in [[stage_in]], constant Frame& f [[buffer(1)]]) {
    float4 wp = f.invViewProj * float4(in.ndc, 1.0, 1.0);
    float3 dir = normalize(wp.xyz / wp.w - f.cameraPos.xyz);
    float3 sky = skyColor(dir, f, true);
    if (f.params.z > 0.5 && dir.y > 0.0) {
        float3 cell = floor(dir * 420.0);
        float star = step(0.9975, hash3(cell));
        sky += star * (0.4 + hash3(cell + 7.0)) * f.params.z * saturate(dir.y * 6.0) * 0.9;
        // faint Milky Way band
        float band = exp(-pow(dot(dir, normalize(float3(0.3, 0.55, -0.78))) * 3.2, 2.0));
        sky += float3(0.03, 0.035, 0.05) * band * f.params.z * fbm(dir.xz * 9.0, 4);
    }
    return float4(grade(aces(sky * f.params.y)), 1.0);
}

// ---------------------------------------------------------------- cloud layer

struct CloudOut { float4 position [[position]]; float3 world; };

vertex CloudOut vs_cloud(uint vid [[vertex_id]], constant Frame& f [[buffer(1)]]) {
    // A large horizontal quad centred under the camera, at the cloud base.
    float2 c = float2((vid & 1) ? 1.0 : -1.0, (vid & 2) ? 1.0 : -1.0) * 60000.0;
    float3 p = float3(f.cameraPos.x + c.x, f.clouds.x, f.cameraPos.z + c.y);
    CloudOut o; o.position = f.viewProj * float4(p, 1.0); o.world = p; return o;
}

fragment float4 fs_cloud(CloudOut in [[stage_in]], constant Frame& f [[buffer(1)]]) {
    float2 q = in.world.xz * 0.00022 + float2(f.clouds.w, f.clouds.w * 0.3);
    float n = fbm(q, 6);
    float detail = fbm(q * 7.0, 3);
    float cover = f.clouds.y;
    float dens = smoothstep(1.0 - cover, 1.0 - cover + 0.22, n * 0.85 + detail * 0.15);
    if (dens < 0.01) discard_fragment();
    float3 toCam = f.cameraPos.xyz - in.world;
    float dist = length(toCam);
    bool below = f.cameraPos.y < f.clouds.x;
    float3 sunD = normalize(f.sunDir.xyz);
    // Thicker cores are darker underneath and brighter on top
    float thick = saturate((n - (1.0 - cover)) * 2.4);
    float3 lit = f.sunColor.rgb * f.sunDir.w * (below ? mix(0.55, 0.22, thick) : mix(0.75, 1.05, thick)) * saturate(sunD.y * 3.0 + 0.25);
    float silver = pow(max(dot(normalize(-toCam), sunD), 0.0), 8.0) * (1.0 - thick) * 0.8;
    float3 col = lit + f.skyAmbient.rgb * (below ? 0.65 : 1.0) + f.sunColor.rgb * silver * f.sunDir.w * 0.3;
    col = mix(col, col * 0.08 + float3(0.01, 0.012, 0.02), f.params.z * 0.85);
    float fade = exp(-dist * f.fogColor.w * 0.55);
    col = mix(f.fogColor.rgb, col, fade);
    float alpha = dens * mix(0.55, 0.92, thick) * saturate(fade * 1.4 + 0.15);
    return float4(grade(aces(col * f.params.y)) * alpha, alpha);
}

// ---------------------------------------------------------------- light glows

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
    return float4(in.color * (core * 0.9 + hot * 0.8), 1.0);
}

// ---------------------------------------------------------------- cockpit displays (gauge canvases)

struct DisplayVertex { packed_float2 pos; packed_float4 color; };
struct DisplayOut { float4 position [[position]]; float4 color; };

vertex DisplayOut vs_display(uint vid [[vertex_id]],
                             const device DisplayVertex* v [[buffer(0)]],
                             constant float2& size [[buffer(1)]]) {
    DisplayOut o;
    float2 p = float2(v[vid].pos) / size * 2.0 - 1.0;   // gauge mm (y up) -> NDC
    o.position = float4(p, 0.0, 1.0);
    o.color = float4(v[vid].color);
    return o;
}

fragment float4 fs_display(DisplayOut in [[stage_in]]) {
    // gauge colours are sRGB values; the target is an sRGB texture, so write linear
    return float4(pow(in.color.rgb, float3(2.2)), in.color.a);
}

struct BlitOut { float4 position [[position]]; float2 uv; };

vertex BlitOut vs_blit(uint vid [[vertex_id]]) {
    float2 uv = float2((vid << 1) & 2, vid & 2);
    BlitOut o; o.position = float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, 0.0, 1.0); o.uv = uv; return o;
}

// same, for a sub-rectangle of the texture (x, y, width, height in uv) drawn into the current viewport
vertex BlitOut vs_blit_rect(uint vid [[vertex_id]], constant float4& rect [[buffer(0)]]) {
    float2 uv = float2((vid << 1) & 2, vid & 2);
    BlitOut o; o.position = float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, 0.0, 1.0); o.uv = rect.xy + uv * rect.zw; return o;
}

// copies a cockpit texture with alpha 0 (not self-lit) as the base the live displays are drawn over
fragment float4 fs_blit_base(BlitOut in [[stage_in]], texture2d<float> tex [[texture(0)]], sampler s [[sampler(0)]]) {
    return float4(tex.sample(s, in.uv).rgb, 0.0);
}
""";
}
