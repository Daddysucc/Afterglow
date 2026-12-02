using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Afterglow.PlatformInterop;

/// <summary>
/// 16-byte-aligned constant buffer (128 bytes) matching cbuffer SkyUniforms in Shaders/Sky.hlsl.
/// Stores 6 linear-light vertical sky stops, linear glow color/strength, and viewport/azimuth geometry.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 16)]
public struct SkyUniforms : IEquatable<SkyUniforms>
{
    public Vector4 Stop0; // Zenith linear RGB (y = 0.00)
    public Vector4 Stop1; // Upper linear RGB (y = 0.22)
    public Vector4 Stop2; // Mid linear RGB (y = 0.45)
    public Vector4 Stop3; // Lower linear RGB (y = 0.68)
    public Vector4 Stop4; // NearHorizon linear RGB (y = 0.86)
    public Vector4 Stop5; // Horizon linear RGB (y = 1.00)
    public Vector4 GlowColor; // Glow linear RGB, w = GlowStrength
    public Vector4 ViewportAndSun; // (Width, Height, SunHorizontalPosition, GlowSpread)

    public bool Equals(SkyUniforms other) =>
        NearlyEqual(Stop0, other.Stop0)
        && NearlyEqual(Stop1, other.Stop1)
        && NearlyEqual(Stop2, other.Stop2)
        && NearlyEqual(Stop3, other.Stop3)
        && NearlyEqual(Stop4, other.Stop4)
        && NearlyEqual(Stop5, other.Stop5)
        && NearlyEqual(GlowColor, other.GlowColor)
        && NearlyEqual(ViewportAndSun, other.ViewportAndSun);

    public override bool Equals(object? obj) => obj is SkyUniforms other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Stop0);
        hash.Add(Stop1);
        hash.Add(Stop2);
        hash.Add(Stop3);
        hash.Add(Stop4);
        hash.Add(Stop5);
        hash.Add(GlowColor);
        hash.Add(ViewportAndSun);
        return hash.ToHashCode();
    }

    private static bool NearlyEqual(Vector4 a, Vector4 b) =>
        MathF.Abs(a.X - b.X) < 1e-5f
        && MathF.Abs(a.Y - b.Y) < 1e-5f
        && MathF.Abs(a.Z - b.Z) < 1e-5f
        && MathF.Abs(a.W - b.W) < 1e-5f;
}
