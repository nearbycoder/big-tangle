# Building Big Tangle

You need Unity 7000.0.0b1 with the build support for the platforms you want, and a POSIX shell. Blender, Python and ffmpeg are only needed to change the art, the sounds or the website's clips.

```sh
tools/unity.sh BigTangle.EditorTools.Setup.Run     # makes the scene, materials and settings. Run it after changing models or shaders, too
tools/build.sh web linux windows mac android ios   # any of them. Players end up in build/players
tools/package.sh                                   # archives and SHA256SUMS.txt in build/release
tools/site.sh                                      # website with the game under play/ in build/site
```

`tools/unity.sh` finds the editor in Unity Hub's folder. Set `UNITY` to use another one.

| Platform | Notes |
| --- | --- |
| Web | WebGL 2, WebAssembly 2023. The data file is packed with gzip and unpacked by the page, so any plain file server will do. |
| Linux, Windows | 64-bit, CoreCLR (the new .NET runtime in Unity 7). |
| Mac | Apple silicon only: Unity 7 has no Intel players. CoreCLR. Not signed. |
| Android | ARM64, API 26 and later. The key is made on the first build in `~/.config/big-tangle/signing`. Keep it: updates need the same one. |
| iOS | Makes an Xcode project. [The iOS workflow](../.github/workflows/ios.yml) compiles the one in a release on a Mac. Sign it with your own team to put it on a phone. |

## Testing

No Mac or Android phone at hand: `gh workflow run try.yml -f tag=v1.0.0` starts both apps of a release on GitHub's machines and keeps pictures of them.

`tools/play.sh <scenario>` starts the game without a window, lets the test pilot play and saves pictures in `build/shots`. `tools/play.sh play` is a whole playthrough and prints a diary: when each chore was done, what was bought, what was in the bank.

| Variable | |
| --- | --- |
| `BT_STOP=cat` | stop after this chore |
| `BT_FROM=hose` | begin at this chore, with the things one typically owns by then |
| `BT_SEE=1` | take pictures on the way |
| `BT_FPS=20`, `BT_LIMIT` | simulated frame rate, and the longest the run may take in seconds |

## The art and the sounds

```sh
blender -b --python art/models/tools.py            # each file in art/models writes its models into the Unity project
uv run --with numpy,scipy python audio/sfx.py      # all effects, audio/music.py the music
tools/play.sh site && tools/pictures.sh            # the website's pictures
```
