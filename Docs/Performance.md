# Performance (profiling pass)

Measured on 8 December 2026 with the profiling run built into the project (`PerformanceRun`). It stands at six viewpoints across the three rooms and records 5 seconds at each.

**How to repeat it:** Tools → ER Responder → Finish → 6. Build Windows (profiling), then run `Builds/WindowsProfile/ERResponderVR.exe -erProfile`. It writes `ERProfile.md` and `ERProfile.csv` next to the .exe and quits.

Device: HP ENVY x360 Convertible 13-bd1xxx (HP), 11th Gen Intel(R) Core(TM) i7-1195G7 @ 2.90GHz, Intel(R) Iris(R) Xe Graphics (Direct3D11), 16 GB RAM. Resolution 1920x1080, vsync off, Unity 6000.3.24f1.

## Release build

| Room | View | Frames | Frame avg (ms) | Frame 95th pct (ms) | FPS avg | CPU (ms) | GPU (ms) | Draw calls | SetPass calls | Triangles | GC bytes/frame |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Triage Bay | Start, facing the door | 736 | 6.80 | 8.47 | 147 | 6.79 | 5.89 | 149 | 15 | 29,104 | n/a |
| Triage Bay | Aisle, facing all four beds | 615 | 8.14 | 8.64 | 123 | 8.14 | 7.16 | 188 | 20 | 29,964 | n/a |
| Triage Bay | Instrument trolley | 538 | 9.30 | 9.97 | 108 | 9.31 | 8.26 | 94 | 15 | 6,198 | n/a |
| Corridor | Middle, facing the Trauma Bay | 669 | 7.48 | 7.86 | 134 | 7.48 | 6.56 | 159 | 15 | 32,212 | n/a |
| Trauma Bay | Work position at the bed | 516 | 9.69 | 10.32 | 103 | 9.69 | 8.64 | 94 | 17 | 25,924 | n/a |
| Trauma Bay | Doorway, whole room | 692 | 7.23 | 7.84 | 138 | 7.23 | 6.31 | 132 | 16 | 30,816 | n/a |

**Target:** 90 fps, which is 11.1 ms per frame. Every viewpoint meets it on average and at the 95th percentile. The slowest is the Trauma Bay work position: 9.7 ms average and 10.3 ms at the 95th percentile.

## Development build (for comparison)

The development build adds profiler and debug overhead. The Triage Bay aisle view goes from 8.1 ms in the release build to 11.5 ms here. GC bytes/frame is only measured in development builds. The ~100–170 bytes it shows come from the profiling script's own lists, not from the game.

| Room | View | Frames | Frame avg (ms) | Frame 95th pct (ms) | FPS avg | CPU (ms) | GPU (ms) | Draw calls | SetPass calls | Triangles | GC bytes/frame |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Triage Bay | Start, facing the door | 764 | 6.55 | 8.70 | 153 | 6.54 | 5.67 | 150 | 16 | 29,106 | 120 |
| Triage Bay | Aisle, facing all four beds | 437 | 11.45 | 14.27 | 87 | 11.45 | 8.83 | 189 | 21 | 29,966 | 107 |
| Triage Bay | Instrument trolley | 541 | 9.25 | 15.22 | 108 | 9.27 | 7.93 | 95 | 16 | 6,200 | 170 |
| Corridor | Middle, facing the Trauma Bay | 641 | 7.80 | 8.40 | 128 | 7.80 | 6.88 | 160 | 16 | 32,214 | 143 |
| Trauma Bay | Work position at the bed | 509 | 9.84 | 10.45 | 102 | 9.84 | 8.81 | 95 | 18 | 25,926 | 92 |
| Trauma Bay | Doorway, whole room | 662 | 7.56 | 8.01 | 132 | 7.56 | 6.61 | 133 | 17 | 30,818 | 139 |

## What was done for performance

| Rule from the conventions | Status |
|---|---|
| Baked lightmaps for static geometry | All three rooms baked together with the CPU progressive lightmapper (Tools → ER Responder → Finish → 2): 10 texels/m, 1024 px max, non-directional, about 30 s on this laptop |
| Light probes for moving objects | Probe grids in the Triage Bay (Maheen's builder) and the Trauma Bay (Sana's builder) light the patients, hands and instruments |
| At most one real-time light, no real-time shadows | The room lights are baked only. The penlight is the only real-time light, with shadows off |
| Occlusion culling | Baked with all rooms loaded and ER_Persistent active, exactly as at runtime (Tools → ER Responder → Finish → 3). Walls and curtains are occluders |
| Static batching | All room geometry is marked Batching Static |
| Polygon and texture budgets | All within budget; see `Budgets.md` |
| Opaque UI, no large transparent surfaces | Bedside boxes, monitors, pause menu and ending screen all use opaque backgrounds |

## Limits of this measurement

- **Desktop, not headset:** this is one 1920×1080 view on a laptop's integrated graphics (Intel Iris Xe), not the stereo rendering on a Quest. Rendering two eyes roughly doubles the GPU time, and a Quest's mobile GPU is slower.
- **CPU is the limit here:** the frame times are CPU-bound (CPU time ≈ frame time), and the GPU time sits about 1 ms lower in every view.
- **Repeat on the headset:** once a headset is available, profile again on the device with the Unity Profiler connected to an Android build.
