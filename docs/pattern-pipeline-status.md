# NurAks HLSL Pattern Pipeline — Final Status

## Resolved

### Root Cause: Win2D PixelShaderEffect input count
`PixelShaderEffect` rejects `Source1` when the HLSL uses `float4 main(float4 input : COLOR0)` — Win2D counts this as a 0-input shader despite the `COLOR0` input parameter.

**Error:** `ArgumentException: Source1 must be null when using this pixel shader (shader inputs: 0)`

**Fix:** All HLSL shaders now use a generative (0-input) pattern:
```hlsl
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float u = pos.x * uvScale.x;  // UV from pixel position
    float v = pos.y * uvScale.y;
    ...
}
```
`uvScale` = (1/width, 1/height) is passed as a uniform by PatternRenderer. The effect is drawn after a `FillRectangle` establishes command list bounds. No `Source1` is set — compatible with 0-input shaders.

## What Works

| Component | Status |
|---|---|
| Edge Space (EdgeUV, GetNormalizedUV) | Implemented |
| IPattern / PatternContext | Implemented, backend-agnostic |
| PatternRegistry | Implemented |
| PatternRenderer (gradient fallback) | Working |
| PatternRenderer (HLSL via .cso + PixelShaderEffect) | Fixed — SV_POSITION generative |
| EdgeEmissionPattern | Working (gradient + HLSL) |
| ParticleWavePattern | Working (HLSL) |
| Pattern ComboBox UI | Working |
| Pattern switching (registry → renderer) | Working |
| HCR color source → pattern | Working |
| Animation (time → HLSL uniform) | Working |

## HLSL Compilation

- Tool: `fxc.exe` (Windows SDK 10.0.26100.0)
- Profile: `ps_4_0`, entry `main`, output `SV_TARGET`
- Output: `.cso` embedded as `NurAks.Core.Shaders.*.cso`
- Files: `emission.hlsl`, `particlewave.hlsl` in `src/NurAks.Core/Shaders/`

## Architecture

```
PatternRegistry  →  IPattern (GetUniforms, CompiledShaderResource)
                         ↓
EdgeLightingRenderer.RenderEdge
    ↓
PatternRenderer.Render
    ├── TryGetCompiledShader → PixelShaderEffect (cached) → DrawImage(effect)
    └── RenderGradient (CanvasLinearGradientBrush fallback)
    ↓
DrawStyled (blur + blend compositing)
    ↓
CanvasRenderTarget → GetPixelBytes → UpdateLayeredWindow → desktop
```

## Deferred / Future

- MSBuild fxc target for auto-compilation
- Runtime shader validation at startup
- DirectSwapChain present (instead of CPU readback)
- DPI scaling applied to pattern output
