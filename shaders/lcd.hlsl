// ============================================================================
//  lcd.hlsl  -  Reflective LCD effect for Windows Terminal
//
//  Makes the terminal look like the dot-matrix LCD of a 1980s pocket computer
//  (modelled on a photo of a Sharp PC-1403H): dark blue-gray dots on gray-green
//  glass, faintly visible unlit dots, a soft shadow under the lit ones and the
//  shade of the bezel along the top and left edges.
//
//  Meant to be used with the "WT LCD" fonts (see fonts/), which draw each
//  character as separate dots. "Terminal Effects" sets up both.
//
//  The shader does not use Time, so Windows Terminal only runs it when the
//  screen content changes.
//
//  The program reads and writes the values of the "static const" lines below, so
//  keep their form. The formulas are repeated in src/Program/LcdEffect.cs, which
//  draws the header of the window.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

// Constant buffer that Windows Terminal fills in (layout and names are fixed).
cbuffer PixelShaderSettings : register(b0)
{
    float  Time;         // Seconds since the shader was loaded, not used
    float  Scale;        // Display scale (1.0 = 100 %)
    float2 Resolution;   // Size of the complete characters in pixels; the texture is a bit larger
    float4 Background;   // Background color of the terminal
};

Texture2D    shaderTexture : register(t0);
SamplerState samplerState  : register(s0);

// ----------------------------------------------------------------------------
//  Tunable parameters - edit these to taste, or use "Terminal Effects"
// ----------------------------------------------------------------------------
static const float  LCD_INVERT    = 0;      // 0 = dark dots on light glass, 1 = inverted display: light dots on dark
static const float  LCD_BRIGHTNESS = 1.00;  // Ambient light falling on the display
static const float  LCD_CONTRAST  = 1.00;   // Like the contrast wheel: below 1 lit dots fade, above 1 unlit dots darken too
static const float  LCD_TEXT_GAIN = 2.00;   // How quickly colored or dim text reaches the full dot color
static const float3 LCD_GLASS     = float3(0.639, 0.667, 0.600); // Glass color. Yellow-green STN: ~ (0.60, 0.68, 0.30)
static const float3 LCD_INK       = float3(0.149, 0.157, 0.235); // Color of lit dots
static const float3 LCD_UNLIT     = float3(0.910, 0.960, 1.030); // Tint of unlit dots relative to the glass
static const float  LCD_GRID      = 0.80;   // Visibility of the unlit dots. 0 = off
static const float  LCD_SHADOW    = 0.22;   // Shadow the lit dots cast on the reflector behind the glass
static const float  LCD_SHADOW_OFFSET = 1.4;// Distance of that shadow, in logical pixels
static const float  LCD_BEZEL     = 0.30;   // Shade of the bezel along the top and left edges
static const float  LCD_GRAIN     = 0.012;  // Fine, static texture of the reflector

// Type of display, which must match the font of the profile:
// 0 = pocket computer (WT LCD 5x7), 1 = portable (WT LCD 6x8), 2 and 3 = DOS laptop
// (WT LCD 8x8 Single and Double), 4 = late laptop (WT LCD 8x16)
static const float  LCD_DISPLAY = 0;

// Font size in points, as set in the profile. Only used to line up the unlit
// dots with the characters, so change it when you change the font size.
static const float  LCD_FONT_SIZE = 19.20;

// Distance of the text from the edge of the display in mm. Terminal keeps this distance
// itself ("padding" of the profile), here it only moves the shade of the bezel outwards.
static const float  LCD_MARGIN = 4.0;

// ----------------------------------------------------------------------------
//  Utilities
// ----------------------------------------------------------------------------

// Distance between dots and size of a character cell, measured in units of the gap
// between two dots, exactly like the glyphs of the fonts
float2 dotPitch()
{
    bool pocket = LCD_DISPLAY < 0.5, dos = LCD_DISPLAY > 1.5 && LCD_DISPLAY < 3.5;
    return float2(5.0, pocket ? 8.0 : dos ? 10.0 : 5.0);
}
float2 cellUnits()
{
    return dotPitch() * float2(LCD_DISPLAY < 1.5 ? 6.0 : 8.0, LCD_DISPLAY > 3.5 ? 16.0 : 8.0);
}

// Size of a character cell in pixels. The cell is as high as the font size; at 96 dpi
// one point is 4/3 pixels. Terminal rounds the size to whole pixels. Where the rounding
// is in doubt, for example at 42.5 pixels, the area of the complete characters
// (Resolution) decides: it holds a whole number of cells.
float2 cellSize()
{
    float2 size  = cellUnits();
    float  px    = LCD_FONT_SIZE * 4.0 / 3.0 * Scale;
    float2 guess = max(floor(px * float2(size.x / size.y, 1.0) + 0.5), 1.0);
    float2 cell  = guess;
    [unroll] for (int axis = 0; axis < 2; axis++)
    {
        float r = Resolution[axis], g = guess[axis];
        if (abs(fmod(r, g)) >= 0.5)
        {
            if (abs(fmod(r, g + 1.0)) < 0.5)                  cell[axis] = g + 1.0;
            else if (g > 1.5 && abs(fmod(r, g - 1.0)) < 0.5)  cell[axis] = g - 1.0;
        }
    }
    return cell;
}

// Largest difference of two colors in one channel
float colorDistance(float3 a, float3 b)
{
    float3 d = abs(a - b);
    return max(d.r, max(d.g, d.b));
}

// How different two colors are, from 0 to 1, with the gain for colored and dim text
float inkBetween(float3 a, float3 b)
{
    return saturate((colorDistance(a, b) - 0.03) * LCD_TEXT_GAIN);
}

// Background color of the character cell that contains a pixel: the color that most of
// four points near the corners of the cell have. A tie goes to the color closer to the
// background of the terminal. Characters rarely reach more than two of these corners.
float3 cellBackground(int2 p, float2 cell)
{
    float2 origin = floor((float2(p) + 0.5) / cell) * cell;
    float2 inset  = min(float2(1.0, 1.0), floor(cell / 4.0));
    float2 far    = cell - 1.0 - inset;
    float3 s[4];
    [unroll] for (int i = 0; i < 4; i++)
        s[i] = shaderTexture.Load(int3(int2(origin + float2((i % 2) != 0 ? far.x : inset.x, (i / 2) != 0 ? far.y : inset.y)), 0)).rgb;
    float3 back = Background.rgb;
    float  bestVotes = 0.0, bestDistance = 2.0;
    [unroll] for (int a = 0; a < 4; a++)
    {
        float votes = 0.0;
        [unroll] for (int b = 0; b < 4; b++)
            votes += colorDistance(s[a], s[b]) < 0.02 ? 1.0 : 0.0;
        float dist = colorDistance(s[a], Background.rgb);
        if (votes > bestVotes || (votes == bestVotes && dist < bestDistance))
        {
            bestVotes = votes; bestDistance = dist; back = s[a];
        }
    }
    return back;
}

// Brightness of a color as the eye sees it
float luminance(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

// How strongly a pixel is "lit". Plain text: its distance from the background color,
// which works with dark and light color schemes. On a colored background the text is
// measured against the background of its cell, so that the two always look different:
// - a background with a strong contrast to that of the terminal, as in reverse video,
//   highlighted menu items and focused buttons, lights all dots of the cell, and the
//   text switches them off, like on a real LCD
// - any other colored background, as in menus, menu bars, status bars and selections,
//   appears as a light shade, with the text fully lit on top of it
float inkAt(int2 p)
{
    float3 c = shaderTexture.Load(int3(p, 0)).rgb;
    float  plain = inkBetween(c, Background.rgb);
    if (!all(float2(p) < Resolution))
        return plain;
    float3 back = cellBackground(p, cellSize());
    float  shade = inkBetween(back, Background.rgb);
    if (shade <= 0.0)
        return plain;
    float text = inkBetween(c, back);
    if (abs(luminance(back) - luminance(Background.rgb)) > 0.35)
        return 1.0 - text;
    return text + (1.0 - text) * 0.3 * shade;
}

// 1 inside one of the dots of a character cell, 0 in the gaps
float dotMask(float2 pos)
{
    bool pocket = LCD_DISPLAY < 0.5;
    float2 pitch = dotPitch();
    float2 size  = cellUnits();
    float2 cell  = cellSize();
    float2 u = frac(pos / cell) * size;
    if (pocket)     // 5x7 dots with a gap between the characters, the others have one large grid
    {
        u -= float2(3.0, 5.0);
        if (u.x < 0.0 || u.y < 0.0 || u.x >= 25.0 || u.y >= 56.0)
            return 0.0;
    }
    u = fmod(u, pitch);
    return (u.x < pitch.x - 1.0 && u.y < pitch.y - 1.0) ? 1.0 : 0.0;
}

// ----------------------------------------------------------------------------
//  Main: the color of one pixel of the window
// ----------------------------------------------------------------------------
float4 main(float4 pos : SV_POSITION, float2 tex : TEXCOORD) : SV_TARGET
{
    // 1. Is there text at this pixel?
    int2  p   = int2(pos.xy);
    float ink = inkAt(p);

    // Only complete characters have dots, the rest of the window is plain glass
    float dots = all(pos.xy < Resolution) ? dotMask(pos.xy) : 0.0;

    // 2. An inverted display has the colors of glass and dots swapped
    float3 glass = lerp(LCD_GLASS, LCD_INK, LCD_INVERT);
    float3 lit   = lerp(LCD_INK, LCD_GLASS, LCD_INVERT);

    // 3. Glass with faintly visible unlit dots
    float3 unlit = lerp(glass * LCD_UNLIT, lerp(glass, lit, 0.1), LCD_INVERT);
    float3 color = lerp(glass, unlit, dots * LCD_GRID);
    color = lerp(color, lit, dots * 0.5 * saturate(LCD_CONTRAST - 1.0));

    // 4. The dots sit above the reflector, so they cast a soft, offset shadow (light dots do not)
    float off  = LCD_SHADOW_OFFSET * Scale;
    float step = max(0.5 * Scale, 1.0);
    float shadow = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
        [unroll] for (int x = -1; x <= 1; x++)
            shadow += inkAt(int2(pos.xy - off + float2(x, y) * step));
    color *= 1.0 - LCD_SHADOW * (1.0 - LCD_INVERT) * saturate(LCD_CONTRAST) * shadow / 9.0;

    // 5. Lit dots
    color = lerp(color, lit, ink * saturate(LCD_CONTRAST));

    // 6. Shade of the bezel, strongest at the top
    float2 edge = exp(-(pos.xy / Scale + LCD_MARGIN * 96.0 / 25.4) / float2(7.0, 13.0));
    color *= 1.0 - LCD_BEZEL * saturate(edge.y + 0.6 * edge.x);

    // 7. Ambient light
    color *= LCD_BRIGHTNESS;

    // 8. Static texture (interleaved gradient noise)
    float n = frac(52.9829189 * frac(dot(floor(pos.xy), float2(0.06711056, 0.00583715))));
    color += (n - 0.5) * LCD_GRAIN;

    return float4(saturate(color), 1.0);
}
