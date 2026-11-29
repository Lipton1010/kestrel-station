# Kestrel Station: A Learn-to-Code Mystery

Use Python to investigate a mysterious transmission, check the station's records, and write a mystery of your own. The first chapter is **The Receiver**.

## Play on Windows

Download both parts of the Windows archive from [GitHub Releases](https://github.com/Lipton1010/kestrel-station/releases/latest). Put both files in the same folder, then use [7-Zip](https://www.7-zip.org/) to extract the file ending in `.7z.001`.

Open **Kestrel Station/Kestrel Station.exe**. Keep its folder together. The Windows x64 build contains its own .NET and Python runtimes and works offline.

Change the words in the editor and press **Run** (Ctrl+Enter). **Help** reveals one hint at a time. **Save & leave** keeps unfinished code. The window close button saves too. Player progress is stored in `%LOCALAPPDATA%\Kestrel Station\radio-save.json`.

After dating the transmission, choose the operator or the archive, investigate one lead with Python, and decide what to do with the evidence. Your choice leaves a lead for the next case. Continue into the records room to repair a boarding checker. In the shutdown investigation, compare the ferry records, test a repeatable rule, and decide what happens to the exhibit. The finale lets you write and export a standalone mystery with two endings and a tool of your own.

The game opens full screen. F11 switches between full screen and windowed mode. Open **Desk log** to change music and effects independently or export your earned Python tool.

Open **Notebook** from the radio or **Field notebook** later in the season. The notebook keeps your clues, personal notes and searchable lessons as topics unlock. The field desk can look up passages from those lessons and the evidence you have earned.

After a failed run, **Get a nudge** uses your actual diagnostic or failed check to find a short hint. The BF16 LFM3-1.7B model loads locally on demand. You can cancel a reply and keep playing. The same notebook works with the field desk closed.

**Save .py** exports your record checker, investigation tool, or finished mystery. **Open saved .py in Python** opens a script you select in the bundled ordinary Python interpreter. At its interactive prompt, type `exit()` to close the window.

## Build the Windows edition

Use the .NET 10 SDK on Windows. From the project directory, publish the desktop host:

    dotnet publish src/Kestrel.csproj -c Release -r win-x64 --self-contained true -o "Kestrel Station"

Extract the [official CPython 3.15.2 Windows x64 embeddable ZIP](https://www.python.org/downloads/release/python-3152/) directly into `Kestrel Station/python`. Its SHA-256 is `d012f3aa29cf07436dae8aea1fec0fd195c2612a0b059b1f915ae0afb9ad1f62`. Include the .NET license and third-party notices alongside the app, and keep Python's license in its runtime folder. This build used SDK 10.0.303 and the 10.0.11 runtime packs.

The optional `--self-test <receipt-path>` launch argument runs the packaged interpreter and save checks. Supply a path in an existing test directory. The test writes its own save underneath that directory.

## Scene artwork

The Windows edition plays pre-rendered pixel-art scenes offline. Krea 2 Turbo FP8 and the e-n-v-y 128-grid adapter produced the original radio desk, records annex, shutdown, and finale plates. Three.js frames the plates and adds the receiver’s carrier light for the contact and log scenes. The operator scene moves closer to the same receiver.

To regenerate the base frames, install `three@0.187.0` in a scratch directory, then run the renderer with the path to Edge or Chrome:

    node art-source/render.mjs "<scratch>" "<output directory>" "<Chromium executable>"

The checked-in frames include additional artwork used by the desktop build. Publish copies these assets automatically.
