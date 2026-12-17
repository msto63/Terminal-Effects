// ============================================================================
//  crt.hlsl  -  CRT (cathode-ray tube) effect for Windows Terminal
//
//  A pixel shader that Windows Terminal runs for every pixel of the window. It
//  takes the rendered text (shaderTexture) as input and makes it look like a CRT
//  monitor. The steps are numbered in main().
//
//  The program reads and writes the values of the "static const" lines below, so
//  keep their form. The formulas are repeated in src/Program/CrtEffect.cs, which
//  draws the header of the window.
//
//  Screen curvature is reproduced with a radial fisheye mapping; raising
//  FISHEYE_STRENGTH makes the center bulge out more like a sphere.
//
//  Usage: "Terminal Effects" installs and adjusts this shader. By hand,
//  add it to a profile in settings.json:
//      "experimental.pixelShaderPath": "C:\\path\\to\\crt.hlsl"
//
//  Based on wt-crt-effect by hanachiru, https://github.com/hanachiru/wt-crt-effect
//  Copyright (c) 2026 wt-crt-effect contributors
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

// Constant buffer that Windows Terminal fills in every frame.
// This layout and these names are fixed (cannot be changed).
cbuffer PixelShaderSettings : register(b0)
{
    float  Time;        // Seconds since the shader was loaded
    float  Scale;       // Display scale
    float2 Resolution;  // Size of the complete characters in pixels; the texture is a bit larger
    float4 Background;   // Background color (RGBA)
};

Texture2D    shaderTexture : register(t0);
SamplerState samplerState  : register(s0);

// ----------------------------------------------------------------------------
//  Tunable parameters — edit these to taste
// ----------------------------------------------------------------------------
// Font and its size in points for all profiles with this effect. Not used here; "" and 0 = as set in each profile
// CRT_FONT = ""
static const float  CRT_FONT_SIZE     = 0.00;
static const float  FISHEYE_STRENGTH  = 0.06;   // Fisheye bulge. 0 = flat, ~0.5 = strong sphere
static const float  ZOOM              = 1.00;   // Shrink to compensate for edge clipping (0.85-1.0). Higher = narrower bezel
static const float  CRT_MARGIN        = 2.1;    // Distance of the picture from the window edge in mm. Not used here, it is the "padding" of the profiles
static const float  SCANLINE_STRENGTH = 0.80;   // Scanline intensity 0..1 (higher = more pronounced)
static const float  SCANLINE_DENSITY  = 1.00;    // Scanline density (smaller = thicker, more visible)
static const float  SCANLINE_DRIFT    = 0.020;  // Time-varying scanline frequency; makes the moire rings drift/breathe. 0 = static
static const float  SCANLINE_DRIFT_SPEED = 0.04;// Speed of the breathing wobble. Lower = slower
static const float  SCANLINE_FADE     = 0.00;   // Weaker gaps on bright text, so it stays bright and readable. 0 = the same everywhere
static const float  SCANLINE_ALIGN    = 0;      // 1 = the same number of scanlines in each line of text. Needs CRT_FONT_SIZE and LINE_HEIGHT, no drift
static const float  LINE_HEIGHT       = 0.0000; // Height of a line of text relative to the font size, set by the program. 0 = unknown
static const float  SATURATION        = 1.65;   // Saturation. 1 = unchanged, >1 = more vivid
static const float  MASK_STRENGTH     = 0.28;   // Aperture-grille (RGB stripe) strength 0..1
static const float  CHROMA_OFFSET     = 0.0018; // Chromatic aberration (RGB shift)
static const float  BLUR_AMOUNT       = 0.50;   // Soft focus. 0 = sharp, 1 = fully blurred
static const float  BLUR_RADIUS       = 1.1;    // Blur kernel radius, in pixels
static const float  VIGNETTE_POWER    = 0.22;   // Vignette strength
static const float  VIGNETTE_MIN      = 0.70;   // Floor brightness at the edges (higher = brighter)
static const float  FLICKER_AMOUNT    = 0.03;   // Brightness flicker
static const float  GRAIN_AMOUNT      = 0.06;   // Film noise amount
static const float  GLOW_LINE         = 0.00;   // Bright line that moves down the screen again and again, 0..1
static const float  JITTER            = 0.00;   // Trembling of the lines to the left and right, 0..1
static const float  SYNC_LOSS         = 0.00;   // Now and then the picture is distorted sideways, as with a bad signal. Higher = stronger and more often
static const float  BLOOM_AMOUNT      = 0.45;   // Bloom strength: bright parts (text) glow into their surroundings in their own color
static const float  BLOOM_RADIUS      = 6.0;    // Bloom spread, in logical pixels (scaled by display DPI). Larger = wider halo
static const float  BLOOM_THRESHOLD   = 0.30;   // Brightness above which pixels start to bloom (0 = everything glows, 1 = nothing)
static const float  BLOOM_BALANCE     = 0.50;   // Evens out the glow of thin vs. bold glyphs. 0 = physical (bold glows much more), 1 = nearly equal
static const float  BRIGHTNESS        = 1.32;   // Overall brightness compensation (offsets the losses above)
static const float  SCREEN_GRAY       = 0.05;   // Screen black level. 0 = pure black background, higher = grayer
static const float  MONO_AMOUNT       = 0.00;   // Monochrome phosphor. 0 = full color, 1 = single-color screen
static const float3 MONO_TINT         = float3(0.200, 1.000, 0.400); // Phosphor color: green P1 ~ (0.20, 1.00, 0.40), amber P3 ~ (1.00, 0.69, 0.00)

// Fixed values, not changed by the program
static const float  PI = 3.14159265;
static const int    BLOOM_SAMPLES = 48;          // Bloom quality vs. GPU cost (taps per pixel, outer halo)
static const int    BLOOM_CORE_SAMPLES = 16;     // Extra taps on a tight ring right around the glyph (inner glow)
static const float  BLOOM_CORE_RADIUS  = 1.5;    // Radius of that ring, in logical pixels
static const float  BLOOM_CORE_WEIGHT  = 0.6;    // Weight of each inner tap relative to the halo's center taps

// ----------------------------------------------------------------------------
//  Utilities
// ----------------------------------------------------------------------------

// Radial fisheye distortion: reproduces the curved glass of a CRT.
// The center (r=0) is 1:1; the edges bulge more, so the surface appears
// to push toward the viewer.
float2 curveUV(float2 uv)
{
    float2 c = (uv * 2.0 - 1.0) / ZOOM;   // 0..1 -> -1..1 (slightly pulled back)
    float r2 = dot(c, c);                 // Squared distance from center
    c *= 1.0 + FISHEYE_STRENGTH * r2;     // Push outward more the farther out we are
    return c * 0.5 + 0.5;                 // -1..1 -> 0..1
}

// Pseudo-random number 0..1 (for noise and flicker). Whole numbers instead of the
// usual sin(), whose result for large values differs between graphics cards.
// The mixing steps are those of MurmurHash3, which is in the public domain.
float rand(float2 pixel, float time)
{
    uint h = uint(pixel.x) * 0x9E3779B1u ^ uint(pixel.y) * 0x85EBCA77u ^ asuint(time);
    h ^= h >> 16; h *= 0x85EBCA6Bu;
    h ^= h >> 13; h *= 0xC2B2AE35u;
    h ^= h >> 16;
    return (h >> 8) / 16777216.0;
}

// Moves the lines of the picture sideways: faults of the signal, not of the tube.
// Scanlines, mask and vignette therefore stay where they are.
float2 disturb(float2 uv, float2 px)
{
    if (SYNC_LOSS > 0.0)
    {
        // A random value that changes smoothly. Only its peaks disturb the picture.
        float t = Time * 1.5, i = floor(t);
        float n = lerp(rand(float2(1.0, 0.0), i), rand(float2(1.0, 0.0), i + 1.0), smoothstep(0.0, 1.0, t - i));
        float amount = smoothstep(1.0 - 0.7 * SYNC_LOSS, 1.0, n) * SYNC_LOSS * 0.03;
        uv.x += (0.6 * sin(uv.y * 9.0 + Time * 13.0) + 0.4 * sin(uv.y * 37.0 - Time * 23.0)) * amount;
    }
    if (JITTER > 0.0)
    {
        // Two logical pixels per line, 30 times per second at any refresh rate
        float s = max(Scale, 1.0), row = floor(uv.y / (px.y * 2.0 * s));
        uv.x += (rand(float2(row, 2.0), floor(Time * 30.0)) - 0.5) * JITTER * 4.0 * s * px.x;
    }
    return uv;
}

// Saturation adjustment. Scales the difference from luma (gray) by s.
// s > 1 makes colors more vivid.
float3 applySaturation(float3 c, float s)
{
    float luma = dot(c, float3(0.299, 0.587, 0.114));
    return lerp(float3(luma, luma, luma), c, s);
}

// How much a color glows: 0 up to BLOOM_THRESHOLD, then rising to 1.
// knee is the distance between the threshold and full brightness.
float bloomWeight(float3 c, float knee)
{
    float l = max(c.r, max(c.g, c.b));
    return saturate((l - BLOOM_THRESHOLD) / knee);
}

// Bloom: a brightness-dependent glow. Only pixels brighter than
// BLOOM_THRESHOLD contribute (bright-pass), and they are spread with a
// Gaussian falloff over BLOOM_RADIUS, so characters "bloom" outward in their
// own color while the dark background stays untouched.
//
// The taps lie on a golden-angle (Vogel) spiral covering the disk evenly.
// The spiral is rotated per pixel (interleaved gradient noise) so the sparse
// taps don't show up as ghost copies of the glyphs, just as a soft halo.
//
// Thin strokes cover only a small part of a wide disk and are easily missed
// by the sparse spiral, so they glowed much less than bold ones. Two things
// even that out:
//  - a tight inner ring of taps right next to the glyph, which reliably
//    catches 1-px strokes and gives every glyph a glow hugging its outline
//    (real bloom kernels are peaked like this: bright core, long soft tail);
//  - BLOOM_BALANCE, a compression curve on the bloom brightness that lifts
//    weak glow (thin glyphs) and tames strong glow (bold glyphs), hue kept.
float3 bloom(float2 uv, float2 px, float2 pos)
{
    float  scale  = max(Scale, 1.0);
    float  radius = BLOOM_RADIUS * scale;
    float  rot    = 2.0 * PI * frac(52.9829189 * frac(dot(pos, float2(0.06711056, 0.00583715))));
    float  sn, cs;
    sincos(rot, sn, cs);
    // Turns the taps by rot and converts pixels to uv. The taps themselves are constants.
    float2x2 turn = float2x2(cs * px.x, sn * px.y, -sn * px.x, cs * px.y);
    float  knee   = max(1.0 - BLOOM_THRESHOLD, 0.001);
    float3 sum    = 0.0;
    float  wsum   = 0.0;

    // Outer halo: golden-angle spiral with Gaussian falloff
    [unroll] for (int i = 0; i < BLOOM_SAMPLES; i++)
    {
        float  t = (i + 0.5) / BLOOM_SAMPLES;        // = (r / radius)^2, uniform over the disk
        float  a = i * 2.39996323;                   // golden angle
        float2 o = float2(cos(a), sin(a)) * sqrt(t);
        float3 c = shaderTexture.Sample(samplerState, uv + mul(o, turn) * radius).rgb;
        float  w = exp(-3.0 * t);                    // Gaussian falloff toward the rim
        sum  += c * bloomWeight(c, knee) * w;
        wsum += w;
    }

    // Inner core: evenly spaced ring close to the glyph (never wider than half the halo)
    float coreR = min(BLOOM_CORE_RADIUS * scale, 0.5 * radius);
    [unroll] for (int j = 0; j < BLOOM_CORE_SAMPLES; j++)
    {
        float  a = (j + 0.5) * (2.0 * PI / BLOOM_CORE_SAMPLES);
        float2 o = float2(cos(a), sin(a));
        float3 c = shaderTexture.Sample(samplerState, uv + mul(o, turn) * coreR).rgb;
        sum  += c * bloomWeight(c, knee) * BLOOM_CORE_WEIGHT;
        wsum += BLOOM_CORE_WEIGHT;
    }

    float3 b = sum / wsum;

    // Balance: L' = ref * (L / ref)^g. Below ref (thin glyphs) the glow is
    // lifted, above it (bold glyphs) it is compressed; the color is kept.
    float l = max(b.r, max(b.g, b.b));
    float g = 1.0 - 0.6 * BLOOM_BALANCE;
    const float ref = 0.2;
    if (l > 1e-5)
        b *= ref * pow(max(l / ref, 1e-6), g) / l;
    return b;
}

// ----------------------------------------------------------------------------
//  Main: the color of one pixel of the window
// ----------------------------------------------------------------------------
float4 main(float4 pos : SV_POSITION, float2 tex : TEXCOORD) : SV_TARGET
{
    // 1. Apply screen curvature (fisheye)
    float2 uv = curveUV(tex);

    // Regions pushed off-screen by the curvature become a black bezel
    // (a pixel on the border gets a part of the picture, so the edge is smooth)
    float2 size;                          // of the texture in pixels, not the same as Resolution
    shaderTexture.GetDimensions(size.x, size.y);
    float2 inside = min(uv, 1.0 - uv) / max(fwidth(uv), 1e-6) + 0.5;
    float edge = saturate(min(inside.x, inside.y));
    if (edge <= 0.0)
        return float4(0.0, 0.0, 0.0, 1.0);

    float2 px = 1.0 / size;
    float2 screen = uv;                   // position on the tube
    uv = disturb(uv, px);                 // position in the picture

    // 2. Chromatic aberration — sample R/G/B with slight offsets
    float2 ca = (uv - 0.5) * CHROMA_OFFSET;
    float3 color;
    color.r = shaderTexture.Sample(samplerState, uv + ca).r;
    color.g = shaderTexture.Sample(samplerState, uv).g;
    color.b = shaderTexture.Sample(samplerState, uv - ca).b;

    // 3. Soft focus — blend the sharp color with a 3x3 box blur so the text
    //    edges look slightly out of focus, like a real CRT
    if (BLUR_AMOUNT > 0.0)
    {
        float2 b = px * BLUR_RADIUS;
        float3 blur = 0.0;
        [unroll] for (int by = -1; by <= 1; by++)
            [unroll] for (int bx = -1; bx <= 1; bx++)
                blur += shaderTexture.Sample(samplerState, uv + float2(bx, by) * b).rgb;
        color = lerp(color, blur / 9.0, BLUR_AMOUNT);
    }

    // 4. Boost saturation (lift it before scanlines/mask dull the colors)
    color = applySaturation(color, SATURATION);

    // 5. Bloom — bright text glows outward in its own color. Added before
    //    scanlines/mono so the halo picks those up like real phosphor light
    //    would. (Skipped entirely by the compiler when 0.)
    if (BLOOM_AMOUNT > 0.0)
    {
        float3 halo = bloom(uv, px, pos.xy) * BLOOM_AMOUNT * 2.0;
        // A higher saturation also makes colors brighter, pure red more than four
        // times at 6. The halo only gets the color, otherwise it would be as bright
        // as the text and fill the gaps in colored characters. In monochrome mode
        // only the brightness counts, which the saturation does not change.
        float3 vivid = max(applySaturation(halo, SATURATION), 0.0);
        float  peak  = max(halo.r, max(halo.g, halo.b));
        vivid *= min(1.0, peak / max(max(vivid.r, max(vivid.g, vivid.b)), 1e-5));
        color += lerp(vivid, halo, MONO_AMOUNT);
    }

    // 5a. Glow line — a soft band with a bright lower edge that needs six
    //     seconds per round. Also lights up the empty background.
    if (GLOW_LINE > 0.0)
    {
        float d = frac(Time / 6.0 - screen.y * 0.8);
        float band = saturate(1.0 - d * 4.0);
        band = band * band + saturate((d - 0.985) / 0.015);
        color = color * (1.0 + 0.6 * GLOW_LINE * band) + 0.08 * GLOW_LINE * band;
    }

    // 5b. Lift the black level so the screen background is gray, not pure
    //     black (0 -> SCREEN_GRAY, 1 -> 1). Done before scanlines/mask so the
    //     gray background still picks up their texture.
    color = SCREEN_GRAY + color * (1.0 - SCREEN_GRAY);

    // 5c. Monochrome phosphor — collapse to luma and tint it, like a green or
    //     amber terminal. Done after the black-level lift so the background
    //     glows faintly in the phosphor color too.
    float monoLuma = dot(color, float3(0.299, 0.587, 0.114));
    color = lerp(color, monoLuma * MONO_TINT, MONO_AMOUNT);

    // 6. Scanlines (horizontal light/dark bands) — pow tightens the dark
    //    bands so the lines stand out more. SCANLINE_DRIFT wobbles the
    //    frequency back and forth (sin), so the concentric moire rings (from
    //    the curved uv beating against the pixel grid) slowly drift and
    //    breathe over time.
    //    The position is in pixels of the texture: with Resolution the lines
    //    would not fit the pixel grid and beat against it even on a flat screen.
    float density = SCANLINE_DENSITY;
    if (SCANLINE_ALIGN > 0.5 && LINE_HEIGHT > 0.0 && CRT_FONT_SIZE > 0.0)
    {
        // Height of a character cell, rounded to pixels like Terminal does it. The
        // text starts at the top, so a whole number of scanlines per cell is enough.
        float cell = max(floor(LINE_HEIGHT * CRT_FONT_SIZE * Scale * 96.0 / 72.0 + 0.5), 1.0);
        density = 2.0 * max(floor(cell * density * 0.5 + 0.5), 1.0) / cell;
    }
    else if (SCANLINE_DRIFT != 0.0 && SCANLINE_DRIFT_SPEED != 0.0)
        density *= 1.0 + SCANLINE_DRIFT * sin(Time * SCANLINE_DRIFT_SPEED);
    float scan = sin(screen.y * size.y * density * PI) * 0.5 + 0.5;
    //    The spot of a real tube grows with its brightness, so bright lines touch
    //    each other and only dark ones show gaps. SCANLINE_FADE does the same: it
    //    fills the gaps and widens the lines, depending on the brightness here.
    float spot = SCANLINE_FADE * saturate(monoLuma);
    scan = 1.0 - (1.0 - scan) * (1.0 - 0.4 * spot);
    scan = pow(saturate(scan), 2.2 - 1.2 * spot);
    color *= lerp(1.0, scan, SCANLINE_STRENGTH);

    // 7. Aperture grille — vertical RGB triad mask
    float m = fmod(floor(pos.x), 3.0);
    float3 mask = float3(1.0 - MASK_STRENGTH, 1.0 - MASK_STRENGTH, 1.0 - MASK_STRENGTH);
    if (m < 1.0)       mask.r = 1.0;
    else if (m < 2.0)  mask.g = 1.0;
    else               mask.b = 1.0;
    color *= mask;

    // 8. Vignette — keep a brightness floor so edge text stays readable
    float2 vig = screen * (1.0 - screen.yx);
    float v = pow(saturate(vig.x * vig.y * 15.0), VIGNETTE_POWER);
    v = lerp(VIGNETTE_MIN, 1.0, v);
    color *= v;

    // Windows Terminal redraws all the time as soon as a shader uses Time. The
    // conditions make sure that it is not used if nothing moves.

    // 9. Brightness flicker (mimics power fluctuation)
    if (FLICKER_AMOUNT > 0.0)
        color *= 1.0 - FLICKER_AMOUNT * rand(float2(0.0, 0.0), Time);

    // 10. Film noise
    //     (tinted in monochrome mode so the noise doesn't look gray)
    if (GRAIN_AMOUNT > 0.0)
        color += (rand(pos.xy, Time) - 0.5) * GRAIN_AMOUNT * lerp(float3(1.0, 1.0, 1.0), MONO_TINT, MONO_AMOUNT);

    // 11. Brightness compensation
    color *= BRIGHTNESS;

    return float4(saturate(color) * edge, 1.0);
}
