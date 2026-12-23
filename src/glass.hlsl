// A plate of glass with a rounded rim: bends and frosts the picture behind it, darkens it, lights the edge.
// Lengths are in DIPs. Output is premultiplied.
sampler2D src : register(s0);
float2 size : register(c0);
float radius : register(c1);

static const float Rim = 24;      // width of the curved part
static const float Bend = 34;     // how far the outermost ray is thrown inwards
static const float Frost = 15;    // blur radius
static const float Tint = 0.63;   // white text over a white page keeps about 6:1, the fainter placeholder 4.5:1. The rim is clearer, so keep text 16 off the edge
static const float3 TintColor = float3(0.008, 0.012, 0.035);
static const float2 Light = float2(-0.6, -0.8);

static const float2 Taps[16] = {
    float2(0.18, 0.00), float2(-0.23, 0.21), float2(0.03, -0.39), float2(0.28, 0.37),
    float2(-0.52, -0.09), float2(0.49, -0.31), float2(-0.17, 0.62), float2(-0.32, -0.61),
    float2(0.68, 0.25), float2(-0.71, 0.29), float2(0.34, -0.73), float2(0.25, 0.81),
    float2(-0.76, -0.44), float2(0.90, -0.20), float2(-0.55, 0.78), float2(-0.13, -0.98) };

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 p = (uv - 0.5) * size;
    float2 q = abs(p) - size * 0.5 + radius;
    float2 o = max(q, 0);
    float d = length(o) + min(max(q.x, q.y), 0) - radius;
    float2 n = sign(p) * (o.x + o.y > 0 ? o / max(length(o), 0.001) : (q.x > q.y ? float2(1, 0) : float2(0, 1)));

    float t = 1 - saturate(-d / Rim);                 // 1 at the edge, 0 where the plate is flat
    float2 shift = -n * Bend * (1 - sqrt(1 - t * t)); // the slope of a quarter-circle rim
    float frost = Frost * (1 - 0.85 * t);

    float3 c = 0;
    for (int i = 0; i < 16; i++)
    {
        float2 at = p + Taps[i] * frost;
        c.r += tex2Dlod(src, float4((at + shift * 0.90) / size + 0.5, 0, 0)).r;
        c.g += tex2Dlod(src, float4((at + shift) / size + 0.5, 0, 0)).g;
        c.b += tex2Dlod(src, float4((at + shift * 1.10) / size + 0.5, 0, 0)).b;
    }
    c /= 16;
    c = saturate(lerp(dot(c, float3(0.2126, 0.7152, 0.0722)), c, 1.35));
    c = lerp(c, TintColor, Tint * lerp(0.6, 1, smoothstep(0, 15, -d)));

    float facing = dot(n, Light);
    float near = saturate(1 + d / 15);
    float top = saturate(1 - (p.y + size.y * 0.5) / 15);
    c += 0.10 * top * top;
    c += near * near * (0.26 * facing * facing * abs(facing) - 0.05);
    c += saturate(1 + d / 1.8) * (0.12 + 0.85 * pow(abs(facing), 4));

    float a = saturate(0.5 - d / max(fwidth(d), 0.001));
    return float4(saturate(c) * a, a);
}
