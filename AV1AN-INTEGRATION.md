# Av1an integration branch

This branch adds an optional Av1an backend to StaxRip.

## Current scope

- Project-level Av1an on/off toggle beside the video encoder controls.
- Separate global Av1an settings page.
- Legacy Av1an v0 CLI integration for StaxRip x264, x265, SVT-AV1 variants, AOMEnc and rav1e profiles.
- Automatic chunk-method detection by default, with explicit LSMASH, FFMS2, Hybrid, BestSource, Select and Segment choices.
- VapourSynth script input.
- StaxRip's own chunk encoding is bypassed while Av1an is enabled.
- Av1an writes to the selected encoder's normal output path using FFmpeg concatenation, allowing the existing StaxRip muxing step to continue.
- The selected encoder package directory is placed first in the Av1an process PATH.

The Av1an executable is an external dependency. Set its path under Tools > Settings > Av1an, or leave av1an.exe when it is available in PATH.

## Known limitations

- The initial adapter targets the legacy Av1an v0 command-line interface. The newer California Condor CLI has a different configuration interface and is not wired up by this branch yet.
- The legacy CLI consumes VapourSynth scripts directly. AviSynth projects are rejected with an explanatory error rather than being sent through an unsupported path.
- StaxRip NVEncC, QSVEncC, VCEEncC, FFmpeg-only profiles and vvenc are not legacy Av1an v0 backends. They remain available with Av1an switched off.
- Av1an's v0 CLI supports up to two passes. Three-pass x264/x265 profiles are rejected.
- Av1an must be installed with its required runtime dependencies and the selected VapourSynth chunking plugin.

## Build

The GitHub Actions workflow builds the x64 Release configuration on Windows and uploads a binary update overlay for an existing StaxRip v2.52.6 x64 portable folder. It is not a full standalone distribution and does not bundle the Av1an executable or StaxRip's external Apps packages. Close StaxRip and extract the update over an existing v2.52.6 x64 folder after making a backup.
