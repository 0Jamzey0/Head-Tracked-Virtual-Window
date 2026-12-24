# Results

The tables and PNG pictures were written by the program itself. How to create them again: main `README.md`, section 5.
The program writes all files into one folder; for this package they were sorted into the folders below.

| Path | Content |
|---|---|
| `selftest.txt` | 18 automatic checks with measured error and allowed limit |
| `simulated_tracking/tracking_summary.csv` | Table I of the paper. `roi` = with or without following the face with a crop |
| `simulated_tracking/calibration.csv` | Hidden true webcam values and the values found by calibration |
| `simulated_tracking/lighting.csv` | Detection and error for darker and darker pictures (1 = normal) |
| `simulated_tracking/face_lost.csv` | Behaviour when the face disappears from 2 s to 4 s |
| `simulated_tracking/series/` | True, measured and smoothed eye position for every picture |
| `perspective/perspective_analytic.csv` | Calculated error of the three methods for six depths |
| `perspective/perspective_rendered*.csv` | Error measured in really rendered pictures |
| `performance/` | Frame rate, latency and computer data |
| `live_webcam_test/` | Second live session, the one reported in the paper (numbers only, no webcam pictures) |
| `design_comparison/` | Development tests: crop held in place or re-centred, four crop sizes |
| `screenshots/` | Scenes, methods and eye positions; `Program_with_panels.png` shows the interface. The two JPG files were put together from program pictures for the paper and slides |

Meaning of the columns: `rmse` = typical 3D position error; `jitter` = change of the error from one picture to the
next (shaking); `lag` = delay added by smoothing; `n/a` = the face was not found, so there is nothing to measure.

The files in `design_comparison` were made during development, before the stricter face check (score of at least 0.68)
was added and with older smoothing values. That is why they contain values for "Chin cut off", while the final version
rejects those pictures, and why the smoothed errors differ slightly from `tracking_summary.csv`. The final program has
no option to create this folder again.

`live_performance.csv` and `flash_latency.csv`: program latency and the measured webcam + display delay.

`live_log.csv` starts with eight calibration attempts of 45 pictures. The program refused the first three because the
viewer sat at only about 30 cm, and the next four because of movement. It accepted the eighth.
