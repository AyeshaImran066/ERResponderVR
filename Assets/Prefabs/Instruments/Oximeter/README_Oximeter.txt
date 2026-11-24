Pulse oximeter (Maheen)

Scripts:  Assets/Scripts/Oximeter/  (PulseOximeter, PatientOximetry, IOximetrySource)
Builder:  Assets/Editor/Maheen/OximeterBuilder.cs
Prefab:   Assets/Prefabs/Instruments/Oximeter/PulseOximeter.prefab (generated, do not edit by hand)
Test:     Assets/Scenes/Test/Test_Maheen.unity (generated)

Menu: Tools > ER Responder > Maheen > 1. Build Oximeter Prefab / 2. Build Test Scene / 3. Check Oximeter Prefab / 4. Build Everything

Using it on a patient: drag PulseOximeter.prefab onto the trolley. Put PatientOximetry on the
patient root (the parent of Socket_Fingertip) and set SpO2 and pulse, or implement
IOximetrySource on the shared patient vitals component instead. With neither, it shows 98 % / 76 bpm.
For logging: PulseOximeter.onReadingShown(spo2, pulse) fires once each time it is clipped on.
