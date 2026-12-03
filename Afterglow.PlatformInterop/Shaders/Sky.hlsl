cbuffer SkyUniforms : register(b0)
{
    float4 Stop0;          // Zenith linear RGB (y = 0.00)
    float4 Stop1;          // Upper linear RGB (y = 0.22)
    float4 Stop2;          // Mid linear RGB (y = 0.45)
    float4 Stop3;          // Lower linear RGB (y = 0.68)
    float4 Stop4;          // NearHorizon linear RGB (y = 0.86)
    float4 Stop5;          // Horizon linear RGB (y = 1.00)
    float4 GlowColor;      // Glow linear RGB, w = GlowStrength
    float4 ViewportAndSun; // (Width, Height, SunHorizontalPosition, GlowSpread)
};

struct VSOutput
{
    float4 Position : SV_POSITION;
    float2 UV       : TEXCOORD0;
};

VSOutput VSMain(uint vertexId : SV_VertexID)
{
    VSOutput output;
    float2 tex = float2((vertexId << 1) & 2, vertexId & 2);
    output.UV = tex;
    output.Position = float4(tex.x * 2.0 - 1.0, 1.0 - tex.y * 2.0, 0.0, 1.0);
    return output;
}

float InterleavedGradientNoise(float2 pixelPos)
{
    float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
    return frac(magic.z * frac(dot(pixelPos, magic.xy)));
}

float3 LinearToSrgb(float3 c)
{
    float3 clamped = saturate(c);
    float3 low = clamped * 12.92;
    float3 high = 1.055 * pow(max(clamped, 1e-6), 1.0 / 2.4) - 0.055;
    return lerp(low, high, step(0.0031308, clamped));
}

float3 MonotoneSlope(float3 d0, float3 d1)
{
    float3 signMatch = (d0 * d1 > 0.0) ? float3(1.0, 1.0, 1.0) : float3(0.0, 0.0, 0.0);
    float3 avg = 0.5 * (d0 + d1);
    float3 sum = d0 + d1;
    float3 valid = step(1e-5, abs(sum));
    float3 safeSum = lerp(float3(1.0, 1.0, 1.0), sum, valid);
    float3 harm = ((2.0 * d0 * d1) / safeSum) * valid;
    return lerp(float3(0.0, 0.0, 0.0), lerp(avg, harm, 0.5), signMatch);
}

float3 EvaluateSegment(float x0, float3 y0, float x1, float3 y1, float3 m0, float3 m1, float x)
{
    float h = max(1e-5, x1 - x0);
    float t = saturate((x - x0) / h);
    float t2 = t * t;
    float t3 = t2 * t;
    float h00 = 2.0 * t3 - 3.0 * t2 + 1.0;
    float h10 = t3 - 2.0 * t2 + t;
    float h01 = -2.0 * t3 + 3.0 * t2;
    float h11 = t3 - t2;
    return max(0.0, h00 * y0 + h10 * h * m0 + h01 * y1 + h11 * h * m1);
}

float3 EvaluateSixStopGradient(float y)
{
    static const float pos[6] = { 0.00, 0.22, 0.45, 0.68, 0.86, 1.00 };
    float3 col[6] = { Stop0.rgb, Stop1.rgb, Stop2.rgb, Stop3.rgb, Stop4.rgb, Stop5.rgb };

    float3 d[5];
    [unroll]
    for (int i = 0; i < 5; i++)
    {
        d[i] = (col[i + 1] - col[i]) / max(1e-4, pos[i + 1] - pos[i]);
    }

    float3 m[6];
    m[0] = d[0];
    m[5] = d[4];
    [unroll]
    for (int k = 1; k < 5; k++)
    {
        m[k] = MonotoneSlope(d[k - 1], d[k]);
    }

    if (y <= pos[1])
        return EvaluateSegment(pos[0], col[0], pos[1], col[1], m[0], m[1], y);
    if (y <= pos[2])
        return EvaluateSegment(pos[1], col[1], pos[2], col[2], m[1], m[2], y);
    if (y <= pos[3])
        return EvaluateSegment(pos[2], col[2], pos[3], col[3], m[2], m[3], y);
    if (y <= pos[4])
        return EvaluateSegment(pos[3], col[3], pos[4], col[4], m[3], m[4], y);

    return EvaluateSegment(pos[4], col[4], pos[5], col[5], m[4], m[5], y);
}

float4 PSMain(VSOutput input) : SV_TARGET
{
    float2 uv = input.UV;
    float y = saturate(uv.y);

    float3 linearSky = EvaluateSixStopGradient(y);

    float glowStrength = GlowColor.w;
    if (glowStrength > 0.001)
    {
        float aspect = ViewportAndSun.x / max(1.0, ViewportAndSun.y);
        float sunX = ViewportAndSun.z;
        float spread = max(0.5, ViewportAndSun.w);

        float2 glowDelta = float2((uv.x - sunX) * aspect * (0.55 / spread), (y - 0.98) * (1.35 / spread));
        float dist = length(glowDelta);

        float radialGlow = exp(-dist * 2.65) * glowStrength;
        float horizonGlow = exp(-abs(1.0 - y) * (4.2 / spread)) * glowStrength * 0.40;
        float blendMask = saturate(radialGlow * 0.65 + horizonGlow * 0.35);

        linearSky = lerp(linearSky, GlowColor.rgb, blendMask);
    }

    float3 srgb = LinearToSrgb(linearSky);
    float dither = (InterleavedGradientNoise(input.Position.xy) - 0.5) / 255.0;
    srgb = saturate(srgb + dither);

    return float4(srgb, 1.0);
}
