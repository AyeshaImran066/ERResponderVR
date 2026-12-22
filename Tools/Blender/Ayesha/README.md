# Patient model

`patient_model.py` makes the patient used in every room: two heads (man and woman), arms with hands,
short and long hair, a beard, a hospital gown and a blanket, about 14,000 triangles in total. It writes

- `Assets/Models/Ayesha/Patient.fbx`
- `Assets/Textures/Ayesha/PatientSkin.png`, `PatientSkin_Normal.png`, `PatientHair.png`, `BlanketWeave.png`

You only need this to **change** the model. The results are in the repo, so the project opens without Blender.

## Source and licence

The bodies come from Blender Studio's **Human Base Meshes** bundle v1.4.1, assets "Body Male - Realistic" and
"Body Female - Realistic" by **Dan Ulrich**, licence **CC0** (free to use and change, no credit required; we
credit it anyway). The pose, hair, beard, gown, blanket and textures are made by the script.

Download (51 MB, not in the repo):
<https://download.blender.org/demo/asset-bundles/human-base-meshes/human-base-meshes-bundle-v1.4.1.zip>

## Run it

Made with Blender 5.2. Takes about half a minute.

```
blender -b --disable-autoexec --python patient_model.py -- <path>/human_base_meshes_bundle.blend <path to this repo>
```

Add a folder as a third argument to also save `preview.blend` there, with lights and materials, for a quick look.

Then in Unity: **Tools > ER Responder > Ayesha > 9. Patient Model**. It puts the new meshes into
`PatientAvatar.prefab` in place, so all rooms update by themselves.

## What must not move

The sockets, eyes and wound are placed for this pose. If you change the model, keep (prefab space, metres,
+Y up from the mattress, +Z to the head):

| What | Where |
|---|---|
| Eyeball centres | (±0.035, 0.191, 0.640) |
| Index fingertip under the oximeter socket | about (0.23, 0.07, -0.31) |
| Top of the forearm, under the Trauma Bay wound | 0.115 high at (0.25, -0.01) |

The skin colour, hair colour, gown colour, and which head, long hair or beard is shown are chosen per patient by
`PatientAppearance`.
