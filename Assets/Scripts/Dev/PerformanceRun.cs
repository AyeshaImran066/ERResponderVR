using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace ERResponder.Dev
{
    /// <summary>
    /// Profiling pass for the report (Maheen's week 4 task). Start a Windows build with
    /// <c>ERResponderVR.exe -erProfile</c>: it turns off vsync, stands at a few viewpoints in each room,
    /// records frame time (CPU and GPU), draw calls, SetPass calls, triangles and garbage per frame for
    /// a few seconds each, writes ERProfile.md and ERProfile.csv next to the .exe and quits.
    /// It does nothing unless that argument is given.
    /// </summary>
    public class PerformanceRun : MonoBehaviour
    {
        struct Station { public string room, name; public Vector3 stand; public Vector3 look; }

        static readonly Station[] k_Stations =
        {
            new Station { room = "Triage Bay", name = "Start, facing the door", stand = new Vector3(0, 0, 0), look = new Vector3(0, 1.2f, 3) },
            new Station { room = "Triage Bay", name = "Aisle, facing all four beds", stand = new Vector3(0, 0, 0.9f), look = new Vector3(0, 0.9f, -3) },
            new Station { room = "Triage Bay", name = "Instrument trolley", stand = new Vector3(0, 0, -2.0f), look = new Vector3(0, 0.8f, -2.9f) },
            new Station { room = "Corridor", name = "Middle, facing the Trauma Bay", stand = new Vector3(0, 0, 2.4f), look = new Vector3(0, 1.2f, 8) },
            new Station { room = "Trauma Bay", name = "Work position at the bed", stand = new Vector3(0.75f, 0, 6.55f), look = new Vector3(0.1f, 0.85f, 6.6f) },
            new Station { room = "Trauma Bay", name = "Doorway, whole room", stand = new Vector3(0, 0, 4.4f), look = new Vector3(0, 1.0f, 7.5f) },
        };

        const float k_Warmup = 1.5f, k_Measure = 5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void MaybeStart()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("-erProfile")) return;
            var go = new GameObject("PerformanceRun");
            DontDestroyOnLoad(go);
            go.AddComponent<PerformanceRun>();
        }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSeconds(4f); // rooms load additively

            var rig = FindAnyObjectByType<XROrigin>();
            var cam = Camera.main;
            if (rig == null || cam == null) { Debug.LogError("[Profile] No rig or camera"); Application.Quit(1); yield break; }

            var draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            var timings = new FrameTiming[1];

            var rows = new List<string[]>();
            foreach (var st in k_Stations)
            {
                // Stand there, at eye height 1.6 m, looking at the target.
                rig.transform.position = st.stand;
                cam.transform.localPosition = new Vector3(0, 1.6f - rig.CameraFloorOffsetObject.transform.localPosition.y, 0);
                cam.transform.rotation = Quaternion.LookRotation(st.look - (st.stand + Vector3.up * 1.6f), Vector3.up);
                yield return new WaitForSeconds(k_Warmup);

                var frame = new List<float>(); var cpu = new List<float>(); var gpu = new List<float>();
                var dc = new List<long>(); var sp = new List<long>(); var tr = new List<long>(); var gcs = new List<long>();
                float end = Time.unscaledTime + k_Measure;
                while (Time.unscaledTime < end)
                {
                    yield return null;
                    frame.Add(Time.unscaledDeltaTime * 1000f);
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                    {
                        if (timings[0].cpuFrameTime > 0) cpu.Add((float)timings[0].cpuFrameTime);
                        if (timings[0].gpuFrameTime > 0) gpu.Add((float)timings[0].gpuFrameTime);
                    }
                    if (draw.Valid) dc.Add(draw.LastValue);
                    if (setPass.Valid) sp.Add(setPass.LastValue);
                    if (tris.Valid) tr.Add(tris.LastValue);
                    if (gc.Valid) gcs.Add(gc.LastValue);
                }
                frame.Sort();
                rows.Add(new[]
                {
                    st.room, st.name, frame.Count.ToString(),
                    F(frame.Average()), F(frame[(int)(frame.Count * 0.95f)]), F(1000f / frame.Average(), 0),
                    cpu.Count > 0 ? F(cpu.Average()) : "n/a", gpu.Count > 0 ? F(gpu.Average()) : "n/a",
                    dc.Count > 0 ? ((long)dc.Average()).ToString() : "n/a", sp.Count > 0 ? ((long)sp.Average()).ToString() : "n/a",
                    tr.Count > 0 ? ((long)tr.Average()).ToString("N0", CultureInfo.InvariantCulture) : "n/a",
                    gcs.Count > 0 ? ((long)gcs.Average()).ToString() : "n/a",
                });
                Debug.Log("[Profile] " + string.Join(" | ", rows[rows.Count - 1]));
            }
            draw.Dispose(); setPass.Dispose(); tris.Dispose(); gc.Dispose();

            Write(rows);
            Application.Quit(0);
        }

        static void Write(List<string[]> rows)
        {
            string dir = Path.GetDirectoryName(Application.dataPath); // next to the .exe
            var header = new[] { "Room", "View", "Frames", "Frame avg (ms)", "Frame 95th pct (ms)", "FPS avg", "CPU (ms)", "GPU (ms)",
                                 "Draw calls", "SetPass calls", "Triangles", "GC bytes/frame" };
            File.WriteAllLines(Path.Combine(dir, "ERProfile.csv"),
                new[] { string.Join(",", header) }.Concat(rows.Select(r => string.Join(",", r.Select(c => c.Replace(",", ""))))));

            var md = new StringBuilder();
            md.AppendLine($"Device: {SystemInfo.deviceModel}, {SystemInfo.processorType}, {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), " +
                          $"{SystemInfo.systemMemorySize / 1024f:F0} GB RAM. Resolution {Screen.width}x{Screen.height}, vsync off, Unity {Application.unityVersion}.");
            md.AppendLine();
            md.AppendLine("| " + string.Join(" | ", header) + " |");
            md.AppendLine("|" + string.Concat(header.Select(_ => "---|")));
            foreach (var r in rows) md.AppendLine("| " + string.Join(" | ", r) + " |");
            File.WriteAllText(Path.Combine(dir, "ERProfile.md"), md.ToString());
            Debug.Log($"[Profile] Wrote {Path.Combine(dir, "ERProfile.md")}");
        }

        static string F(float v, int decimals = 2) => v.ToString(decimals == 0 ? "0" : "0.00", CultureInfo.InvariantCulture);
    }
}
