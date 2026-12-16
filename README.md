<p align="center"><img src="assets/icon.png" width="160" height="160" alt="Pearl, a small white moth, looks out of a ball of twine"></p>

<h1 align="center">Big Tangle</h1>

<p align="center"><em>Population 212. Home of the World's Largest Ball of Twine.<br>Today you start pulling it apart.</em></p>

<p align="center">
  <strong><a href="https://nearbycoder.github.io/big-tangle/play/">Play in your browser</a></strong> ·
  <a href="https://nearbycoder.github.io/big-tangle/">Website and trailer</a> ·
  <a href="https://github.com/nearbycoder/big-tangle/releases/latest">Downloads</a>
</p>

[![The ball of twine at golden hour, with the town around it](site/pictures/hero.webp)](https://nearbycoder.github.io/big-tangle/play/)

A first-person game about unwinding a roadside attraction, one strand at a time, until you find out what it was wound around. Snip a strap, pull it off, dig through wool and Christmas lights and garden hose, sell it all by the basket, and spend the money on a bigger rake. Cats will help. The ball will not. One player, about ninety minutes to the first of two endings.

The ball is solid. Every hole you dig keeps its shape, all the way through if you like, and everything you take off makes the rest tighter.

## Play

[The browser version](https://nearbycoder.github.io/big-tangle/play/) is the complete game and runs on computers, phones and tablets with a current browser. [The downloads](https://github.com/nearbycoder/big-tangle/releases/latest) come with SHA-256 checksums.

| | |
| --- | --- |
| Windows | 64-bit. Unzip it and run `BigTangle.exe`. It isn't signed, so Windows may ask: More info, then Run anyway. |
| Mac | Apple silicon. Not notarised: open it once, then allow it under System Settings, Privacy & Security. |
| Linux | 64-bit, Vulkan or OpenGL. Unpack it and run `BigTangle.x86_64`. |
| Android | Android 8 or later, 64-bit ARM. Install the APK. |
| iPhone and iPad | Open [the browser version](https://nearbycoder.github.io/big-tangle/play/) in Safari, tap Share, then Add to Home Screen. The release also has the Xcode project and an unsigned IPA, which have to be signed before they can be installed. |

## Controls

| | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Walk, look | W A S D, mouse | Sticks |
| Snip, dig, swat, throw | Left button | RT |
| Pull a strap, gather yarn | Right button | LT |
| Use, talk, sell, pick up | E | X |
| Jump | Space | A |
| Run | Shift | Click the left stick |
| Velcro Boots | R | Y |
| Swap what's in your hand | Q or the wheel | RB |
| Notebook | Tab | View |
| Pause | Esc | Menu |

On a touch screen you walk with your left thumb, look with your right, and everything else has a button. Text size, camera shake, look speed, field of view and inverted look are in the settings.

## How it is made

Unity 7 (7000.0.0b1) with the Universal Render Pipeline. Nothing in the game is downloaded or bought:

- The ball is a field of 80 × 80 × 80 cells. Digging changes the field, Burst jobs build the surface again, and one shader draws every strand of twine, wool, hose and cable from its position alone. There are no textures.
- The models are Python scripts for Blender in [art/](art), coloured per vertex.
- The music and every sound are made from scratch by Python scripts in [audio/](audio).

| Folder | What is in it |
| --- | --- |
| [game/](game) | The Unity project. Open it with the version in `ProjectSettings/ProjectVersion.txt`. |
| [art/](art), [audio/](audio) | Scripts that make the models and the sounds |
| [tools/](tools) | Build, package, test and publish from the command line |
| [site/](site) | The website |
| [docs/](docs) | [What the game is](docs/Design.md), [how the code fits together](docs/Code.md), [how to build it](docs/Build.md) |

```sh
tools/unity.sh BigTangle.EditorTools.Setup.Run   # once after cloning: makes the scene, the materials and the settings
tools/play.sh play                               # a bot plays the whole game and writes a diary
tools/build.sh linux web                         # players in build/players
```

## Licence

[MIT](LICENSE), code, models and sounds alike. The fonts are Bungee, Overpass and Pacifico, under the SIL Open Font License; the licence texts are next to them in `game/Assets/Resources/UI/Fonts`.
