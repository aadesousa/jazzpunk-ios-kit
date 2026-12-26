# Jazzpunk on iPhone: build kit

Builds an iPhone app from **your own Windows copy** of *Jazzpunk: Director's Cut*. The game was made with Unity 4.7 for computers and
consoles. This kit converts it into a Unity 2022.3 project that runs on a phone, using your files on your computer.

- **Unofficial.** Not connected with, or approved by, Necrophone Games, Adult Swim Games, Unity or Apple.
- **No game files and no game code are in this repository, and no app is distributed.** You need to own the game (Steam, Windows version) and
  build the app yourself.
- **The app you build contains the game. Do not share it, the project or the Xcode project.**
- **A game controller is required.** There are no touch controls.
- **It runs on a real iPhone.** The first level and the start of the second have been played there and were very stable. Later levels have only been
  tested on a PC so far, see [What works, and what is untested](#what-works-and-what-is-untested). Please report any surprises.

The steps, in short: check your copy of the game (step 2), convert it on Linux or WSL (step 3), let Unity make an Xcode project (step 4), let a
Mac make the app (step 5), install it and play (step 6).

## What you need

| | Exact version | Notes |
|---|---|---|
| Jazzpunk: Director's Cut | the Windows version from Steam | checked file by file; other versions are refused |
| iPhone | iOS 14 or newer | only one phone has been tried, with iOS 27 |
| Game controller | Bluetooth or USB-C: Xbox, PlayStation, Backbone or another MFi controller | required; only a Backbone One has been tried |
| A way to install the app | Xcode with your Apple ID, or a sideloading program (SideStore, AltStore, Sideloadly) for the unsigned IPA | see step 5 |
| Linux, or Windows 11 with WSL | Ubuntu 24.04 tested | 16 GB of memory (or 8 GB plus 10 GB of swap). macOS should work too but is untested |
| Python | 3.9 or newer | nothing to install besides Python itself |
| .NET SDK | 10.0 | |
| ffmpeg | 5.1 or newer, with libx264 | |
| AssetRipper | **2.0.0** exactly | |
| Unity | **2022.3.62f3** exactly, with *iOS Build Support* | Windows or Mac; the free Personal licence is enough |
| Mac with Xcode | **26.x**. Not 27 | with Xcode 27 this Unity's apps do not start on iOS 27 |
| Free disk space | 15 GB for the conversion, 25 GB for Unity's project, 15 GB on the Mac | plus Unity (about 9 GB) and Xcode |

## Step 1: get the tools (Linux or WSL)

On Windows, open PowerShell once and run `wsl --install -d Ubuntu-24.04`, restart, and open *Ubuntu*. Everything in steps 1 to 3 is typed there.

```bash
sudo apt update
sudo apt install -y git python3 ffmpeg curl xz-utils libicu-dev

curl -fsSLO https://dot.net/v1/dotnet-install.sh
bash dotnet-install.sh --channel 10.0
export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"

mkdir -p ~/assetripper
curl -fL -o ~/assetripper.tar.xz https://github.com/AssetRipper/AssetRipper/releases/download/2.0.0/AssetRipper_linux_x64.tar.xz
echo "6f5d4352d36795b944243eb3ec790ec37dbca6d6756e52605bc8616e042d384e  $HOME/assetripper.tar.xz" | sha256sum -c
tar -xJf ~/assetripper.tar.xz -C ~/assetripper
```

Then download this kit (green *Code* button, or `git clone`) and go into its folder.

## Step 2: check your copy of the game

Find the folder with `jazzpunk.exe`: in Steam, right-click the game, *Manage > Browse local files*. It may be in a folder called `windows` in there.
In WSL, `C:\Program Files (x86)\Steam` is `/mnt/c/Program Files (x86)/Steam`.

```bash
GAME="/mnt/c/Program Files (x86)/Steam/steamapps/common/Jazzpunk/windows"   # change this to your folder
python3 jazz.py check --game "$GAME"
```

It must say `the right version`. The game folder is only read, never changed.

## Step 3: convert it to a Unity project

```bash
python3 jazz.py all --game "$GAME" --ripper ~/assetripper/AssetRipper.GUI.Free --work ~/jazz-work
```

This took 5 minutes on a fast desktop PC; allow an hour on an older laptop. It does the following. If something fails, fix it and run the same command again: finished steps are skipped.

| Step | What happens | Result in `~/jazz-work` |
|---|---|---|
| `check` | compares your files with the known version | |
| `export` | AssetRipper reads the game's data | `export` |
| `patch` | compiles the port and rewrites the game's compiled code to call it; no source code is produced | `patched` |
| `movies` | 15 movies become H.264 | `movies` |
| `project` | builds the Unity 2022.3 project | `project` |
| `verify` | checks every reference and script | |

At the end it must say `problems: 0`, `0 unknown` and `checks: passed`.

If Unity runs on Windows, move the project to a Windows disk (Unity is slow and unreliable inside WSL):

```bash
cp -r ~/jazz-work/project /mnt/c/JazzProject
```

## Step 4: Unity makes the Xcode project

Install Unity Hub, sign in, activate a licence (the free Personal one), and install **2022.3.62f3** from the
[archive](https://unity.com/releases/editor/archive) with the module **iOS Build Support**.

Windows (PowerShell):

```powershell
$u = "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"
Start-Process -Wait $u '-batchmode -accept-apiupdate -projectPath C:\JazzProject -buildTarget iOS -executeMethod JazzPort.JazzMenu.BuildBatch -logFile C:\JazzProject\unity.log'
Get-Content C:\JazzProject\JazzReport.txt, C:\JazzProject\JazzBuildReport.txt
```

Mac (Terminal):

```bash
/Applications/Unity/Hub/Editor/2022.3.62f3/Unity.app/Contents/MacOS/Unity -batchmode -accept-apiupdate -projectPath ~/jazz-work/project \
  -buildTarget iOS -executeMethod JazzPort.JazzMenu.BuildBatch -logFile ~/jazz-work/unity.log
cat ~/jazz-work/project/JazzReport.txt ~/jazz-work/project/JazzBuildReport.txt
```

The first run imports everything and compresses all pictures. It took 32 minutes on a fast desktop PC; a slower one may need hours. A second run took
12 minutes. Add `-jazzFast` before `-logFile` for quicker compression with slightly rougher pictures; size and memory use stay the same. The first line of `JazzBuildReport.txt` must say `Succeeded`. The result is the
folder `XcodeProject` inside the project.

You can also open the project in Unity and use the menu *Jazzpunk > 1. Prepare and check the project*, then *2. Build for iPhone*.

## Step 5: the Mac makes the app

Copy `XcodeProject` and this kit to the Mac. Start Xcode once so that it installs its iOS parts, then choose **one** of these.

**A. With your own Apple ID, straight from Xcode.** Open `XcodeProject/Unity-iPhone.xcodeproj`. Click *Unity-iPhone* at the top left, then
*Signing & Capabilities* and choose your team. Change the bundle identifier to something of your own, such as `com.yourname.jazz`. Choose your iPhone at the
top and press Run. On the phone, allow the developer under *Settings > General > VPN & Device Management*, and turn on *Developer Mode* if it asks.

**B. An unsigned IPA for a sideloading program** such as SideStore, AltStore or Sideloadly:

```bash
./tools/build_ipa.sh ~/XcodeProject ~/Jazzpunk.ipa
```

Give the IPA to the sideloading program, which signs it with your Apple ID.

With a free Apple ID the app stops after 7 days and has to be signed again. Your saves stay if you install over the old app. The IPA contains the game: keep it to yourself.

## Step 6: play

Install the app (step 5), then connect a Bluetooth or USB-C controller (Xbox, PlayStation, Backbone or any other MFi controller). Without one, the game asks for it.

| | |
|---|---|
| Left stick, right stick | walk, look |
| A | use, talk, pick up |
| B | leave, put back |
| X | jump |
| Y | next item |
| Right trigger | use the item in your hand |

The game's menus are worked with the controller, as on a PC with an Xbox controller. Vibration: the phone vibrates in place of the controller.
Switch it in the game's controller options with Y.

## Where the game files go on the phone

Nowhere: there is nothing to copy to the phone. The game's data is converted on your computer and built into the app, which is why the app must
not be shared.

What the app keeps in its own folder, which the Files app shows under *On My iPhone > Jazzpunk*:

| File | What it is |
|---|---|
| `JazzpunkSettings.txt` | settings and saves |
| `SaveGameScreens` | pictures the game takes for its saves |
| `Jazzpunk-log.txt` | a readable log; `Jazzpunk-log-previous.txt` is the run before |

Deleting the app deletes these too.

## What works, and what is untested

Tested on a real iPhone (one phone: an iPhone with the A19 Pro chip, iOS 27 and a Backbone One controller; an early test build, played by the
owner of this repository):

- the first level and the beginning of the second: no problems, and very stable

Tested in a Windows build made from the same converted project, played with a simulated controller:

- the story levels from the first station to the credits, one level at a time, with helper commands and shortcuts here and there
- all 15 movies
- picking up and using things, talking, menus, saving, sound effects, speech and music
- every script and every reference in the converted project is checked automatically

Also tested: the iPhone app builds and has the right contents (64-bit, iOS 14 or newer, controller support).

This guide itself: steps 1 to 3 were followed word for word from a fresh copy of this kit. The project it made then went through step 4 (Unity on Windows)
and step 5 B (`tools/build_ipa.sh` on a Mac), and gave a complete IPA. Step 5 A, Unity on a Mac, and steps 1 to 3 on WSL or macOS have not been tried.

Not tested:

- **on a real iPhone**: anything after the beginning of the second level, long sessions, and every movie. Saving and vibration have not been
  reported on yet
- iPads, other iPhones and other controllers
- one unbroken playthrough

## Known problems

Different from the original:

- Phones have no Steam. All Steam functions return nothing: no achievements, no cloud saves.
- **The DLC (Flavour Nexus) stays locked.** The game asks Steam whether you own it, and there is no Steam. The kit does not change that
  check, does not convert the DLC's own files, and will not get an option for it.
- PlayStation rumble became phone vibration. Switch it in the controller options with Y.
- The lighting code and many shaders were rewritten or translated by machine. Small differences in look are likely. One noise effect
  (`Hidden/NoiseAndGrainDX11`) has no replacement, and light probes of five levels are not carried over.

Other things to know:

- **D-pad in menus.** On the one controller tried, the d-pad only registered "up" in menus. The same happened in an official iOS game with that
  controller, so the cause is the controller or iOS, not this kit. The left stick works in menus.
- **Xcode 27 does not work.** Apps made by this Unity version with the iOS 27 SDK do not start. `tools/build_ipa.sh` stops unless Xcode is 26.
- With a free Apple ID the app stops after 7 days and has to be signed again.
- More in [Common errors](#common-errors).

## Reporting a problem

Open an [issue](https://github.com/aadesousa/jazzpunk-ios-kit/issues). Say which step failed and the exact message, or for a problem in the game:
your iPhone model, iOS version and controller, where in the game it happened, and attach `Jazzpunk-log.txt` from the app's folder.
**Never post game files, the converted project, the Xcode project or the app, and do not ask for them.**

## Common errors

| You see | What to do |
|---|---|
| `this is not the version of the game the kit was made for` | Let Steam verify the files and remove mods. The Mac, Linux and console versions do not work. |
| `AssetRipper ended or did not answer`, or your computer kills it | Not enough memory. Close other programs or add swap. In WSL, put `[wsl2]`, `memory=12GB` and `swap=16GB` on three lines in `C:\Users\<you>\.wslconfig`, then run `wsl --shutdown`. |
| `AssetRipper does not answer on port 18777` | Something else uses the port. Add `--port 18999`. |
| `Couldn't find a valid ICU package` | `sudo apt install libicu-dev` |
| `the .NET 10 SDK is needed` in a new terminal | Run the `export DOTNET_ROOT=...` line again. |
| `Unrecognized option 'fps_mode'` | ffmpeg is older than 5.1. |
| Unity ends at once, and the log mentions a licence | Open Unity Hub and activate a licence first. |
| `is iOS Build Support installed?` | Add the module in Unity Hub (*Installs > gear > Add modules*). |
| `Destroying assets is not permitted` in `JazzBuildReport.txt`, but the first line says `Succeeded` | Known and harmless: six such lines are normal. |
| Xcode: `Permission denied` for a script or `il2cpp` | The project came from Windows. `tools/build_ipa.sh` repairs that. For way A, run in `XcodeProject`: `chmod -R u+x *.sh usymtool* process_symbols* Il2CppOutputProject/IL2CPP/build` |
| Xcode: `iOS 26.x is not installed` | `xcodebuild -downloadPlatform iOS` |
| The app closes at once on the phone | See `Jazzpunk-log.txt` in the Files app and report it with your phone model and iOS version. |

## For developers

- `Assets/JazzPort/Runtime`: what the game's code is redirected to. Any method in `Compat.cs` called `Type_Method` replaces Unity 4's `Type.Method` automatically.
- `tools/JazzPatch`: rewrites the compiled assemblies (Mono.Cecil). `tools/build_project.py`: rewrites Unity 4 data. `tools/translate_shaders.py`: turns the
  shaders in your export into HLSL, in your project only.
- `compilecheck`: compiles the port without Unity, against small stand-ins, and tests the logic. `check_shaders.py` needs Microsoft's DXC.
- `tools/check_values.py`: compares the converted levels with the raw level files. It needs `pip install UnityPy` and the output of `JazzPatch layout`.
- A Windows test build: Unity arguments `-buildTarget Win64 -executeMethod JazzPort.JazzMenu.WindowsBatch -jazzWindows`. Started with `-jazzTest steps.txt`
  it plays by itself; the steps are listed in `JazzTest.cs` and `JazzWalk.cs`.

## Licence and credits

MIT for the code in this repository, see [LICENSE](LICENSE). The game is not covered.

The kit builds on these projects. None of them is included; details and licences are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

- [AssetRipper](https://github.com/AssetRipper/AssetRipper) 2.0.0 reads the game's data
- [Mono.Cecil](https://github.com/jbevain/cecil) rewrites the game's compiled code, and [Roslyn](https://github.com/dotnet/roslyn) compiles the port
- [FFmpeg](https://ffmpeg.org) with x264 converts the movies
- Unity 2022.3 and Xcode make the app. The lit shaders are modelled on Unity's built-in shaders (MIT)
- *Jazzpunk: Director's Cut* is by Necrophone Games, published by Adult Swim Games
