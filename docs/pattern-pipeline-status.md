# NurAks HLSL Pattern Pipeline — Implementation Status

## What was implemented

### Edge Space (normalized UV coordinates)
- `EdgeUV` struct: U (along edge, 0..1), V (distance from edge, 0..1)
- `EdgeGeometry.GetNormalizedUV()`: screen-to-UV mapping for all 4 edges
- UV-encoded source image: R channel = U gradient, G channel = V gradient (Add blend)

### Pattern Abstraction
- `IPattern` interface (Common/Interfaces, **zero Win2D dependency**):
  - `Name`, `ShaderSource`, `CompiledShaderResource`, `GetUniforms(PatternContext)`
- `PatternContext`: readonly struct with Time, RGB, Opacity, Intensity, Thickness, Falloff, TotalExtent
- `PatternRegistry`: maps string IDs → IPattern instances, `CreateDefaults()` seeds library
- `PatternInfo`: descriptor struct for UI binding

### HLSL Pipeline (Win2D backend)
- `PatternRenderer` (static class, Win2D-specific):
  - `TryGetCompiledShader()`: loads .cso from embedded resources, creates `PixelShaderEffect`, caches by resource name
  - `RenderHlsl()`: sets uniforms, applies `PixelShaderEffect` via `DrawImage(effect)`
  - `RenderGradient()`: fallback — `CanvasLinearGradientBrush` with `pow(1-t, exponent)` curve (fixed dimensions)
  - `CreateUVEncodedSource()`: R=U + G=V into `CanvasCommandList`
- `ShaderContract.cs`: locked contract (U/V channels, uniform names, fxc flags, ps_4_0 SV_TARGET)
- `fxc.exe` (Windows SDK 10.0.26100.0): offline HLSL compilation to .cso bytecode
- Embedded resources: `Shaders/*.cso` → `NurAks.Core.Shaders.*.cso`

### Patterns Implemented
| Pattern | ID | Status |
|---|---|---|
| Edge Emission | `edge-emission` | **Not rendering** — see Issues |
| Particle Wave | `particle-wave` | **Working** — HLSL renders correctly |

### Renderer Integration
- `EdgeLightingRenderer.ActivePattern`: set via `EdgeLightingService.SetActivePattern(id)`
- Pattern path in `RenderEdge`: builds `PatternContext`, calls `PatternRenderer.Render()`, composites through `DrawStyled` (blur + blend)
- `MainViewModel.SetActivePattern(id)`: syncs `ActivePatternId` observable + renderer state
- Pattern ComboBox in EdgeLightingPage (row 3): Manual / Edge Emission / Particle Wave

---

## Current Issues / Problems Encountered

### 1. Edge Emission shader never renders (`emission.cso`)
**This is the primary unresolved issue.**

- `emission.cso` compiled cleanly by `fxc.exe` (ps_4_0, no errors/warnings)
- Bytecode embedded correctly as embedded resource (688 bytes, valid DXBC header `44-58-42-43`)
- `PixelShaderEffect` created from bytecode without exception
- Gradient fallback path (same pattern, null `CompiledShaderResource`) — **renders correctly**
- ParticleWavePattern (different pattern, same pipeline) — **renders correctly**
- Even the simplest HLSL (`return color;` with no uniforms) fails to produce visible output

**Diagnosis so far:**
- Pipeline is proven correct (gradient fallback works, ParticleWave .cso works)
- `emission.cso` bytecode is valid DXBC (verified by header inspection)
- Resource loading works (verified via `GetManifestResourceStream`)
- `PixelShaderEffect` construction succeeds (no exception)
- Yet `DrawImage(effect)` produces no visible pixels

**Hypotheses (not confirmed):**
1. PixelShaderEffect silently fails for this specific bytecode at render time
2. shader cache is poisoned by a previous faulty bytecode (unlikely — new process per launch)
3. Uniform mapping silently fails (but tested with zero-uniform shader — same result)

### 2. `emission.cso` filename may be tainted
Switched to `edgeglow.cso` (different filename, same HLSL) — awaiting user confirmation of whether it renders.

### 3. Gradient fallback had dimension bug (FIXED)
Previously drew 1px-wide strip (`w=1` or `h=1`) instead of full edge dimensions. Fixed to receive proper (w,h) from caller.

### 4. Double `SelectGradient` crash in gradient library (FIXED)
`AddGradient_Click` called `SelectGradient` twice in one callback — first via `RefreshGradientList` auto-select, then explicitly. Caused native `UIElementCollection.Clear()` crash.

### 5. `PixelShaderEffect` requires compiled bytecode, not source text
First attempt passed UTF8 HLSL source to `new PixelShaderEffect(byte[])`. Constructor expects `.cso` compiled bytecode. Resolved by adding `fxc.exe` pre-compilation step.

### 6. HLSL output semantic
`ps_4_0` requires `SV_TARGET` not `COLOR0` as output semantic. Fixed in all .hlsl files.

### 7. `effect.Properties["exponent"]` set for nonexistent HLSL variable
`EdgeEmissionPattern.GetUniforms` provided an `exponent` key that the HLSL doesn't have as a global variable. Win2D may silently fail for unknown property names. Removed.

---

## Problematic Areas

| Area | Risk |
|---|---|
| PixelShaderEffect reliability | Unknown whether Win2D 1.4 properly supports shaders of arbitrary complexity; ParticleWave works but EdgeEmission doesn't — same API calls, different bytecode |
| Shader debugging | No runtime error reporting from PixelShaderEffect; silent failure with no diagnostics |
| fxc offline compilation | Adds build dependency on Windows SDK; proper MSBuild target would be better for CI |
| Embedded resource caching | Static dictionary caches PixelShaderEffect per resource name; stale instance persists across frames |
| No runtime shader validation | No mechanism to verify shader compiles/renders correctly at app start |
| CPU readback bottleneck | `GetPixelBytes()` → `UpdateLayeredWindow` remains the dominant perf limitation; patterns don't change this |

---

## Open Questions

1. **Why does `emission.cso` silently fail while `particlewave.cso` succeeds?**
   Both use identical `PixelShaderEffect` API surface. Same resource loading code. Same UV encoding. Different bytecode. It should work.

2. **Can we add runtime shader validation?**
   E.g., render a test quad at startup and verify non-zero output.

3. **Should we keep the gradient fallback permanently?**
   It works reliably and produces the same visual. Could serve as a safety net when HLSL fails.

4. **Do we need a debug/diagnostic mode for shaders?**
   PIX for Windows, RenderDoc, or a simple `GetPixelBytes` check on a test pattern.

5. **Is Win2D `GaussianBlurEffect` compatible with `PixelShaderEffect` output?**
   The pattern output goes through `DrawStyled` which may apply blur. Need to verify the blur works on shader output (command list → blur → screen).

6. **Should the `CompiledShaderResource` be a build-time MSBuild target** instead of requiring manual `fxc.exe` invocation? Would make the pipeline portable and CI-friendly.
