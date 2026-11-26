# logitech-webcam-led-control

**Turn the activity LED of a Logitech webcam (C920 and others) off, on or back to auto on Windows. No Logitech software, no drivers, no admin rights.**

`ledctl` is a small, dependency-free command-line tool. It reads and writes the hidden **UVC extension unit (XU)** controls and other KS properties of any USB webcam through DirectShow (`IKsControl` / `IKsTopologyInfo`). It can also list every control a camera exposes, so you can use it to explore other webcams too.

Typical uses:
- **Turn off the webcam light** because it reflects in glasses, windows or the stream (OBS, Zoom, Teams …).
- **Privacy check:** find out whether software on your PC can silence the "camera in use" LED of *your* webcam.
- **Reverse engineering** of vendor-specific UVC extension units on Windows.

> ⚠️ **Privacy note.** On the Logitech C920, the LED is purely software-controlled. Any program running as a normal user can switch it off while recording, even in the middle of a running stream (see [test results](#test-results-logitech-c920)). **Do not rely on the LED as a privacy indicator.** Use a lens cover or unplug the camera when you are not using it.

---

## Quick start (Logitech C920)

```bat
build.bat            :: builds ledctl.exe (only needed once)
led.bat status       :: show current LED setting
led.bat off          :: LED stays off, even while the camera is streaming
led.bat on           :: LED always on, even when the camera is idle
led.bat auto         :: default: LED on while streaming
```

If `led.bat` reports an error, your camera may use a different node number. See [Finding the right node](#finding-the-right-node).

---

## Build

Requirements: Windows with .NET Framework 4.x (preinstalled on Windows 10/11). The C# compiler `csc.exe` that ships with the framework is enough. Visual Studio and the .NET SDK are not needed.

```bat
build.bat
```

or manually:

```bat
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /out:ledctl.exe ledctl.cs
```

That compiler only supports **C# 5**. If you change the code, avoid `$"..."` interpolation, expression-bodied members (`=>`), `nameof` and `out var`.

---

## Usage

```
ledctl list [deviceFilter]
ledctl get  <setGuid> <id> <node> [deviceFilter]
ledctl set  <setGuid> <id> <node> <hexbytes> [deviceFilter]
```

| Argument | Meaning |
|---|---|
| `deviceFilter` | Part of the camera's name, e.g. `C920`. Without it, the first video capture device is used. |
| `setGuid` | Property set GUID or extension unit GUID, e.g. `{FFE52D21-8030-4E2C-82D9-F587D00540BD}` |
| `id` | Property ID. For an extension unit this is the UVC control selector. |
| `node` | Node index in the KS topology (see `list`). `-1` = filter level (no node). |
| `hexbytes` | Raw data as hex without separators, e.g. `0100010003`. The length must match the control's length. |

Exit codes: `0` OK · `2` usage · `3` camera not found · `4` no `IKsControl` · `5` GET failed · `6` SET failed · `9` exception

### `list`: show everything (read-only)

```bat
ledctl list C920 > discovery.txt
```

Prints:
1. property sets supported at filter level (`KSPROPERTY_TYPE_SETSUPPORT`)
2. Logitech's driver property set `PROPSETID_LOGITECH_PUBLIC1`, if the Logitech driver exposes it
3. all topology nodes with type, name and the property sets each node supports
4. for every extension unit (`KSNODETYPE_DEV_SPECIFIC`): every readable selector 0–32 with its length and current value

On Windows, **selector 0** of an XU returns the unit's descriptor: 16 GUID bytes, then `bNumControls`, `bNrInPins`, `baSourceID`, `bControlSize`, `bmControls`, `iExtension`.

### `get`: read a value

```bat
ledctl get {FFE52D21-8030-4E2C-82D9-F587D00540BD} 9 6 C920
```
```
GET OK 0103010003
```

### `set`: write a value

```bat
ledctl set {FFE52D21-8030-4E2C-82D9-F587D00540BD} 9 6 0100010003 C920
```
```
BEFORE 0103010003
SET 0100010003 hr=0x00000000
AFTER 0100010003
```

`set` always prints the previous value (`BEFORE`), so you can write it back.

---

## Logitech C920 LED control

| | |
|---|---|
| Extension unit | `{FFE52D21-8030-4E2C-82D9-F587D00540BD}` (Logitech "peripheral" XU) |
| Selector | `9`, 5 bytes |
| Node | `6` on the test system (may differ, see below) |
| Mode byte | 2nd byte (index 1) |

| Mode | Mode byte | Full value |
|---|---|---|
| off | `00` | `0100010003` |
| on | `01` | `0101010003` |
| auto (default) | `03` | `0103010003` |

The meaning of the other bytes is undocumented. To be safe, read the current value first and change only the mode byte.

### Finding the right node

Node numbers depend on the camera's descriptor and can differ between models and firmware versions. Run

```bat
ledctl list C920
```

and look for the node that reports the set `{FFE52D21-8030-4E2C-82D9-F587D00540BD}`. Then put that number into `NODE=` in `led.bat`.

### Other extension units found on the C920

| Node | GUID | Notes |
|---|---|---|
| 2 | `{23E49ED0-1178-4F31-AE52-D2FB8A8D3B48}` | Logitech; selector 10 = firmware tag (`PYTHON_V2B`) |
| 3 | `{69678EE4-410F-40DB-A850-7420D7D8240E}` | Logitech; selector 6 = VID/PID/revision |
| 4 | `{1F5D4CA9-DE11-4487-840D-50933C8EC8D1}` | Logitech (video) |
| 5 | `{49E40215-F434-47FE-B158-0E885023E51B}` | Logitech; on newer models e.g. field of view |
| 6 | `{FFE52D21-8030-4E2C-82D9-F587D00540BD}` | Logitech peripheral: **LED (selector 9)**, microphone on/off (selector 0x10, model-dependent) |
| 7 | `{A29E7641-DE04-47E3-8B2B-F4341AFF003B}` | UVC H.264 extension |

### Test results (Logitech C920)

Tested on Windows 11 (build 26200) with a Logitech HD Pro Webcam C920 (`046D:082D`, rev 0.11), Logitech driver 1.4.40, running as a normal user:

| Scenario | LED | Image |
|---|---|---|
| Recording in auto mode (DirectShow, Media Foundation, ffmpeg; 160×120 to 1920×1080 MJPG; single-frame grabs) | on | ok |
| Same recordings with mode `off` | **off** | ok, fully exposed |
| Mode `off` set **while** another process is streaming | turns off immediately | ok |
| Mode `on` while the camera is idle | **on** | – |

In auto mode, the LED came on for every capture, including single-frame grabs (first frame after ~0.9–1.2 s). The LED never lagged behind the first frame.

Not tested yet: whether mode `off` survives unplugging the camera or a reboot. Results for other models are welcome. Please open an issue with your `ledctl list` output.

---

## How it works

1. The camera is located via `ICreateDevEnum` (`CLSID_VideoInputDeviceCategory`) and bound as a DirectShow filter (`IMoniker::BindToObject`).
2. The filter exposes `IKsControl`. `KsProperty` is called with a `KSPROPERTY` (filter level) or `KSP_NODE` + `KSPROPERTY_TYPE_TOPOLOGY` (node level).
3. The required buffer size is queried first with an empty buffer (`ERROR_MORE_DATA`).
4. Windows' `usbvideo.sys` translates XU property requests directly into UVC `GET_CUR` / `SET_CUR` requests to the device.

`ledctl` opens its own filter instance, so it works while another application is using the camera.

## Related

- Linux: `uvcdynctrl` / `guvcview` with Logitech XU mappings. The C920 LED mapping (XU `ffe52d21…`, selector 9) was first discussed on the linux-uvc-devel mailing list in 2013.

## Disclaimer

Use this only on cameras you own or are authorized to configure. Writing wrong values to vendor extension units can change camera behaviour. Unplugging the camera usually restores the defaults. Provided as-is, without warranty.
