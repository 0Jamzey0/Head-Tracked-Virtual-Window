# External assets

These files are already inside `Unity_Project/Assets/VirtualWindow`. They are repeated here so that all external
material is easy to find. Nothing else has to be downloaded by hand; Unity fetches its own packages.

| File | Used for | Source | Licence |
|---|---|---|---|
| `blaze_face_short_range.onnx` | Finding the face and eyes | https://huggingface.co/unity/inference-engine-blaze-face (`models/`), original by Google MediaPipe | Apache 2.0, https://www.apache.org/licenses/LICENSE-2.0 |
| `anchors.csv` | The 896 fixed reference points of that network | same page (`data/`) | Apache 2.0 |
| `astronaut.png` | Face for the simulated camera | https://github.com/scikit-image/scikit-image/blob/v0.22.0/skimage/data/astronaut.png, original by NASA (Eileen Collins) | Public domain |

The files were not modified. No 3D models or scenes were downloaded: the scenes, textures, special meshes (ring, cone,
disc) and two shaders are the project's own code; basic shapes and the Standard shader are built into Unity.
