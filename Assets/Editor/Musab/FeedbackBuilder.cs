// Adds haptic, sound and marker feedback to the BP machine prefab and to the sockets in Test_Musab.
// Runs automatically when Tools > ER Responder > Musab > 3. Build Everything rebuilds them.
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static class FeedbackBuilder
{
    [MusabBPMachineStep]
    public static void AddToBPMachine(GameObject root)
    {
        var machine = root.GetComponent<BPMachine>();
        var audio = root.GetComponent<AudioSource>();
        machine.audioSource = audio;
        machine.pumpClip = MusabBuildUtil.Clip("BulbPump.wav");
        machine.readingClip = MusabBuildUtil.Clip("ReadingBeep.wav");

        var feedback = root.AddComponent<BPMachineFeedback>();
        var bulb = root.GetComponentInChildren<BPBulb>(true);
        feedback.bulb = bulb != null ? bulb.GetComponent<XRGrabInteractable>() : null;
        feedback.audioSource = audio;
        feedback.wrongClip = MusabBuildUtil.Clip("WrongBuzz.wav");
    }

    [MusabTestSceneStep(10)]
    public static void AddSocketIndicators()
    {
        var markerMat = MusabBuildUtil.Mat("SocketMarker", new Color(0.62f, 0.64f, 0.67f), 0.2f);
        foreach (var socket in Object.FindObjectsByType<InstrumentSocket>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (socket.GetComponent<SocketIndicator>() != null) continue;

            // Small opaque marker (no transparency, per the project rules).
            var marker = MusabBuildUtil.Shape(PrimitiveType.Sphere, "Marker", socket.transform,
                Vector3.zero, Vector3.one * 0.022f, markerMat);

            var indicator = socket.gameObject.AddComponent<SocketIndicator>();
            indicator.marker = marker.GetComponent<Renderer>();
            indicator.audioSource = MusabBuildUtil.AddAudio(socket.gameObject, true);
            indicator.snapClip = MusabBuildUtil.Clip("Snap.wav");
            indicator.wrongClip = MusabBuildUtil.Clip("WrongBuzz.wav");
        }
    }
}
