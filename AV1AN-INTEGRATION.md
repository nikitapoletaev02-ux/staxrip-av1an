# Av1an integration branch

This branch adds an optional Av1an backend to StaxRip.

## Current scope

- Project-level Av1an on/off toggle beside the video encoder controls.
- Separate global Av1an settings page.
- Legacy Av1an v0 CLI integration for StaxRip x264, x265, SVT-AV1 variants, AOMEnc and rav1e profiles.
- Requires an active VapourSynth script and passes the StaxRip-generated `.vpy` directly to Av1an; the script owns source selection and explicit plugin loading. The main Av1an toggle is marked unavailable for AviSynth projects.
- Does not pass Av1an's `-m/--chunk-method` option: legacy Av1an uses it when opening a video file itself, not when consuming an existing VapourSynth script.
- VapourSynth script input.
- StaxRip's own chunk encoding is bypassed while Av1an is enabled.
- Av1an writes to the selected encoder's normal output path using FFmpeg concatenation, allowing the existing StaxRip muxing step to continue.
- The selected encoder package directory and StaxRip's resolved FFmpeg package directory are placed first in the Av1an process PATH, in that order. Av1an uses FFmpeg for pixel-format conversion when the VapourSynth input bit depth differs from its output pipe format.
- The exact StaxRip FrameServer frame-rate numerator and denominator are passed to SVT-AV1 (`--fps-num` / `--fps-denom`) unless the encoder profile already specifies them, so IVF chunk headers retain the source timing. Av1an's own `--progress` flag is used without duplicating the encoder-profile switch.
- VMAF Target Quality mode is enabled by default for SVT-AV1 profiles in Quality/CRF mode. Av1an probes each scene chunk and selects a separate CRF to reach the configured VMAF score/range (default 96-98). The adapter explicitly supplies the selected profile CRF even when StaxRip would normally omit a default-valued parameter. When supported by the installed Av1an CLI, probe encodes copy the final encoder parameters so the VMAF search reflects the actual encode settings; older CLIs use `--probe-slow` when available.
- After Av1an finishes, the adapter validates and corrects the final IVF header's frame-rate numerator/denominator and total frame count using the exact active StaxRip FrameServer `ServerInfo`. This protects the final MKV timing when scene IVF metadata is inherited incorrectly from an individual chunk.
- Target Quality currently supports SVT-AV1 profiles in Quality/CRF rate-control mode. Before encoding, StaxRip checks that its selected FFmpeg build exposes `libvmaf` and stops with a clear message if not. Probe count, probing rate and optional probe resolution are configurable in Tools > Settings > Av1an. The feature is ignored for other Av1an encoders; they continue using their selected fixed quality/rate-control parameters.

The Av1an executable is an external dependency. Set its path under Tools > Settings > Av1an, or leave av1an.exe when it is available in PATH.

## Known limitations

- The initial adapter targets the legacy Av1an v0 command-line interface. The newer California Condor CLI has a different configuration interface and is not wired up by this branch yet.
- The legacy CLI consumes VapourSynth scripts directly. AviSynth projects are rejected with an explanatory error rather than being sent through an unsupported path.
- StaxRip NVEncC, QSVEncC, VCEEncC, FFmpeg-only profiles and vvenc are not legacy Av1an v0 backends. They remain available with Av1an switched off.
- Av1an's v0 CLI supports up to two passes. Three-pass x264/x265 profiles are rejected.
- Target Quality is currently limited to SVT-AV1 Quality/CRF profiles and VMAF. Other metrics are not enabled in the StaxRip UI because legacy Av1an requires additional metric-specific VapourSynth plugins and chunk-method validation; the integration intentionally omits Av1an's chunk-method override for its prebuilt StaxRip VapourSynth script.
- Av1an must be installed with its required runtime dependencies. Source plugins loaded explicitly by the StaxRip `.vpy` script do not need to be separately auto-detected by Av1an's startup plugin probe.

## Build

The GitHub Actions workflow builds the x64 Release configuration on Windows and uploads a binary update overlay for an existing StaxRip v2.52.6 x64 portable folder. It is not a full standalone distribution and does not bundle the Av1an executable or StaxRip's external Apps packages. Close StaxRip and extract the update over an existing v2.52.6 x64 folder after making a backup.
