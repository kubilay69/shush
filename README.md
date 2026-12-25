# <img src="docs/icon.png" width="40" alt=""> Shush

**A small Windows app that asks loud gamers, nicely, to be quieter.**

Kids shout when they play. Shush listens to how loud the room is, and when it stays above the limit it shows a funny message on top of the game and reads it aloud. The interface is in English and Turkish.

![A warning](docs/warning1-en.png)

| The meter | The settings |
| --- | --- |
| ![Meter](docs/meter-en.png) | ![Settings](docs/settings-en.png) |

<sub>The pictures show sample data.</sub>

## What it does

- **Warns in steps.** The first warning is friendly, the second is serious, and from the third within 10 minutes the grown-ups are "on their way".
- **Has a limit for every hour.** For example 75 dB by day, 68 in the evening and 60 at night, with softer night messages.
- **Doesn't interrupt the game.** The message never takes the keyboard focus. Games in exclusive full screen may cover it, but the voice still works.
- **Ignores a single shout.** It has to be loud for 1.5 seconds on average, and there is a pause after each warning. You can change both.
- **Says what you want.** *Settings → Edit messages* opens the list in Notepad.

## Privacy

- Shush uses the microphone **only to measure loudness**. Ten times a second it turns the sound into one number and throws the sound away. It never saves audio.
- It has no network code: nothing is sent anywhere.
- It keeps a history of its warnings (time, dB and message) in a text file on your own computer.
- It is not hidden. Its icon is always next to the clock. Please tell the people in the room that it is there.

## Get it

**[Download Shush.exe](https://github.com/kubilay69/shush/releases/latest/download/Shush.exe)** and start it. It needs Windows 10 or 11, asks before it installs itself for your user account, and needs no administrator rights.

The file is not signed, so Windows may say *"Windows protected your PC"* or *"unknown publisher"*. If you trust it, choose *More info → Run anyway*. If you would rather not, build it yourself: download this repository (*Code → Download ZIP*), unpack it, double-click `build.bat` and start `bin\Shush.exe`. That takes a few seconds and needs nothing but Windows.

To update, download the new version and start it. Your settings stay.

To run it without installing: `Shush.exe --portable`

If the meter stays at 0, open Windows *Settings → Privacy & security → Microphone* and turn on **Let desktop apps access your microphone**.

## Set the right level

A PC microphone is not a real sound level meter, so the numbers are **approximate**. Open the settings and change *Calibration* until a quiet room shows about 35-40 dB and normal talking 55-60 dB. Don't use Shush to judge whether noise is harmful to hearing.

## Voice

Shush uses a voice that is already installed in Windows. If there is none for your language, it plays a chime and shows the message. You can add voices in Windows under *Settings → Time & language → Speech*.

## Remove it

*Settings → Uninstall* stops Shush and its automatic start, then opens its folder (`%LOCALAPPDATA%\Shush`) so you can delete it.

## For developers

C# on the .NET Framework that comes with Windows, with no other dependencies. `test.bat` runs the tests with simulated sound.

| File | What is in it |
| --- | --- |
| `src/Microphone.cs` | Reads the microphone, keeps only the loudness |
| `src/NoiseMonitor.cs` | Decides when to warn |
| `src/Speaker.cs` | Chime and Windows voice |
| `src/Settings.cs`, `src/Messages.cs`, `src/Strings.cs` | Settings, messages, translations |
| `src/Windows.cs`, `src/App.cs`, `src/Installer.cs` | Windows, tray icon, installation |
| `messages/` | The built-in messages, one file per language |

## License

[MIT](LICENSE)
