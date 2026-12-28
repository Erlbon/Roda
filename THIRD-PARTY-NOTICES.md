# Third-party notices

Roda is a fork of Cairo Desktop (Apache License 2.0, see `LICENSE`). Code that Roda ports from other projects keeps
the notice of its licence here. Each entry names where the code went in Roda.

## Jost (SIL Open Font License 1.1)

Source: https://github.com/indestructible-type/Jost, version 3.710, the static weights as Google Fonts serves them
(Light, Regular, Medium, SemiBold, Bold, Italic). Roda's typeface since 11 Dec 2026 (2720, 2721): in
`src/Roda.Common/Fonts`, built into Roda.Common.dll. Copyright 2020 The Jost Project Authors. The licence's full text is
`src/Roda.Common/Fonts/Jost-OFL.txt`, which is also copied beside the program. The fonts are not changed and are not sold
on their own; the name Jost is the font's, not Roda's.

## Atkinson Hyperlegible Next (SIL Open Font License 1.1)

Source: https://github.com/googlefonts/atkinson-hyperlegible-next, version 2.001, the static weights as Google Fonts
serves them (Regular, Medium, SemiBold, Bold, Italic). Made by the Braille Institute of America. Roda's face for text at
11 px and below since 11 Dec 2026 (2725): in `src/Roda.Common/Fonts`, built into Roda.Common.dll. Copyright 2020-2024 The
Atkinson Hyperlegible Next Project Authors. The licence's full text is `src/Roda.Common/Fonts/AtkinsonHyperlegibleNext-OFL.txt`,
which is also copied beside the program. The fonts are not changed and are not sold on their own; the name is the font's,
not Roda's.

## Atkinson Hyperlegible Mono (SIL Open Font License 1.1)

Source: https://github.com/googlefonts/atkinson-hyperlegible-next-mono, the static TTFs in `fonts/ttf` (Regular, Bold,
Italic, Bold Italic). Made by the Braille Institute of America. Roda's fixed-width face for terminals and code since
20 Dec 2026 (3904A): in `src/Roda.Common/Fonts`, built into Roda.Common.dll. Copyright 2020-2024 The Atkinson Hyperlegible
Mono Project Authors. The licence's full text is `src/Roda.Common/Fonts/AtkinsonHyperlegibleMono-OFL.txt`, which is also
copied beside the program. The fonts are not changed and are not sold on their own; the name is the font's, not Roda's.

## Noto Emoji (SIL Open Font License 1.1)

Source: Google Fonts, the family Noto Emoji at weight 300 (Light), version 3.006, the static file Google's font server
(`fonts.gstatic.com`) delivers; the family and its licence are in https://github.com/google/fonts, `ofl/notoemoji`.
Made by Google. The pictures of Roda's emoji panel since 24 Dec 2026 (4270A), drawn in one colour that follows the theme:
in `src/Roda.Common/Fonts`, built into Roda.Common.dll in the desktop build. Copyright 2013 Google LLC. The licence's full
text is `src/Roda.Common/Fonts/NotoEmoji-OFL.txt`, which is also copied beside the program. The font is not changed and is
not sold on its own; the name Noto Emoji is the font's, not Roda's.

## ManagedShell (Apache 2.0)

Source: https://github.com/cairoshell/ManagedShell (NuGet package `ManagedShell`). Used across Roda's shell, menu bar,
taskbar, and dynamic desktop projects. Its licence is the Apache License 2.0, the same text as Roda's own `LICENSE`. It
names no copyright holder and has no NOTICE file.

## NABIZ (MIT)

Source: https://github.com/Alperendmr/NABIZ-Advanced-Task-Manager, commit `6e851f4`, `Hardware.cs` (class `DiskPdh`).
In Roda: `src/Roda.InfoStamp/DiskLoad.cs` (the busiest disk's active time from the performance counters, for the Tasks
menu's disk graph, 21 Dec 2026).

```
MIT License

Copyright (c) 2026 Alperen

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Captura (MIT)

Source: https://github.com/MathewSachin/Captura, `src/Captura/Windows/RegionPickerWindow.xaml.cs`.
In Roda: `src/Roda.ScreenGrab/RegionPickerWindow.cs` (the screen grabber's crop picker, 4 Dec 2026); since 11 Dec 2026
in Spoke-Fanum, `Spokes/Spoke-Fanum/src/Fanum.Engine/RegionPickerWindow.cs`, which Roda carries.

```
MIT License

Copyright (c) 2020 Mathew Sachin

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
the Software, and to permit persons to whom the Software is furnished to do so,
subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## WSA-Next (MIT)

Source: https://github.com/wesmar/wsa-next, commit `fad5007`, `src/apk/AppManifest.cpp`, `src/apk/Bundle.cpp` and `src/net/Downloader.cpp`.
In Roda: `src/Roda.Machines/ApkFile.cs` (reading an Android app file's package, version and name, 11 Dec 2026);
`src/Roda.Common/Updates/DownloadRules.cs` and the download in `ReleaseFetch.cs` (going on after a break and trying again, 11 Dec 2026).

```
MIT License

Copyright (c) 2026 Marek Wesołowski (wesmar)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Microsoft PowerToys (MIT)

Source: https://github.com/microsoft/PowerToys, `src/modules/PowerOCR/PowerOCR/Services/ScreenCaptureService.cs`
(Text Extractor). In Roda: `src/Roda.ScreenGrab/ScreenSnapshot.cs` (the screen capture, 4 Dec 2026).
Also `src/modules/PowerOCR/PowerOCR/Helpers/OcrExtensions.cs` and `ImageMethods.cs` (Text Extractor's reading with
Windows.Media.Ocr: enlarging small grabs, joining Chinese and Japanese words without spaces). In Roda:
`src/Roda.ScreenGrab/GrabText.cs` and the text extractor's rules in `GrabLogic.cs` (9 Dec 2026). Since 11 Dec 2026
all three are in Spoke-Fanum, `Spokes/Spoke-Fanum/src/Fanum.Engine/`, which Roda carries.

```
The MIT License

Copyright (c) Microsoft Corporation. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## QRCoder (MIT)

Source: https://github.com/Shane32/QRCoder, the NuGet package QRCoder 1.9.0, used as it is (not changed).
In Roda: `src/Roda.Machines/Phone.cs`, `PhonePairing.QrModules` (the Phone room's pairing code, 2743A, 11 Dec 2026).

```
The MIT License (MIT)

Copyright (c) 2013-2025 Raffael Herrmann
Copyright (c) 2024-2025 Shane Krueger

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
the Software, and to permit persons to whom the Software is furnished to do so,
subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS
FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## iCal.NET (MIT) and the library it brings

Source: https://github.com/ical-org/ical.net, the NuGet package Ical.Net 5.2.4, used as it is (not changed). In Roda:
`src/Roda.Clock/IcsCalendar.cs` reads the clock's calendar files and iCal addresses with their repeating events
(24 Dec 2026). It brings NodaTime 3.2.2 (Apache 2.0, https://github.com/nodatime/nodatime), which lands beside
`Roda.exe`; its NOTICE file says:

```
This product includes ports of software developed by
Joda.org (http://www.joda.org/).

(Portions of Noda Time were derived from Joda Time 1.6.0; Joda Time
1.6.0 is copyright 2001-2009 Stephen Colebourne.)
```

```
The MIT License (MIT)

Copyright © Douglas Day, Rian Stockbower, ical-org Project

Permission is hereby granted, free of charge, to any person
obtaining a copy of this software and associated documentation
files (the "Software"), to deal in the Software without
restriction, including without limitation the rights to use,
copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following
conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES
OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT
HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR
OTHER DEALINGS IN THE SOFTWARE.
```

## Spoke-Aliquid (Apache 2.0)

Source: https://github.com/Erlbon/Spoke-Aliquid, in `Spokes/Spoke-Aliquid` (a git submodule). Provides the NTFS
file-search engine (`Aliquid.Engine`), `RodaFind.exe`, and `RodaSearchHost.exe`.

## Spoke-Fanum (Apache 2.0) and the libraries it brings

Source: https://github.com/Erlbon/Spoke-Fanum, in `Spokes/Spoke-Fanum` (a git submodule). Roda's starting
copy of the screen grabber (`fanum.exe`, `Fanum.Engine`), carrying adapted Captura and PowerToys notices above and shipping `Sdcb.SimdCodecs.Png` and
`Sdcb.SimdCodecs.Webp` (MIT, Copyright (c) 2026 sdcb, https://github.com/sdcb/SimdCodecs), and its text reader:
`Sdcb.SimdPaddleOCR` (Apache 2.0, Copyright (c) 2026 Sdcb.PaddleOCR contributors, https://github.com/sdcb/SimdPaddleOCR)
with models from PaddleOCR (Apache 2.0, Copyright (c) 2016 PaddlePaddle Authors,
https://github.com/PaddlePaddle/PaddleOCR). They land beside `Roda.exe`.
Their notices are in `Spokes/Spoke-Fanum/THIRD-PARTY-NOTICES.md`.

## Monitorian (MIT)

Source: https://github.com/emoacht/Monitorian. Roda's reading and setting of each screen's brightness (the second way of
reaching a monitor through the raw brightness code, and the retry of a failed DDC talk) follows Monitorian's
`MonitorConfiguration` and `MSMonitor`, rewritten: `src/Roda.ActionCentre/ScreenMonitors.cs` (15 Dec 2026, 3131).

```
The MIT License (MIT)

Copyright (c) 2017 emoacht

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## DisplayProfileManager (MIT)

Source: https://github.com/zac15987/DisplayProfileManager. Roda's reading and setting of a screen's scale (the two calls
Windows does not document, and the steps a scale is counted in), and that a change of places and resolutions goes to Windows
as one list of all the screens, follow DisplayProfileManager's `DpiHelper` and `DisplayConfigHelper`, rewritten:
`src/Roda.ActionCentre/WindowsScreens.cs` (25 Dec 2026, 4276A).

```
MIT License

Copyright (c) 2025 zac15987

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## WattsLeft (MIT)

Source: https://github.com/veloxity343/WattsLeft. Roda's reading of the battery of Bluetooth mice and keyboards from the
level Windows records (the two device properties, and telling a keyboard or mouse from the device's other parts) follows
WattsLeft's `BluetoothSource` and `BluetoothDevices`, rewritten: `src/Roda.MenuBarExtensions/BluetoothBatteries.cs`
(15 Dec 2026, 3130; desktop build only).

```
MIT License

Copyright (c) 2026 rcheong

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## OpenLogi.net (MIT) and the libraries it brings

Source: https://github.com/loxsmoke/openlogi-net, in `ThirdParty/openlogi-net` (a git submodule, pinned to v0.31.0).
Roda builds its `OpenLogi.Core`, `OpenLogi.HidPP` and `OpenLogi.Hid` projects to talk to Logitech mice and keyboards
over HID++ (`src/Roda.MenuBarExtensions/LogitechDevices.cs`, 12 Dec 2026; desktop build only). They bring HidSharp
2.6.4 (Apache 2.0, Copyright 2010-2025 James F. Bellinger, http://software.seekye.com/hidsharp) and Tomlyn 0.17.0
(BSD-2-Clause, Copyright Alexandre Mutel, https://github.com/xoofx/Tomlyn), which land beside `Roda.exe`. Not
affiliated with Logitech.

```
MIT License

Copyright (c) 2026 LoxSmoke

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Spoke-Capio (Apache 2.0) and the libraries it brings

Source: https://github.com/Erlbon/Spoke-Capio, in `Spokes/Spoke-Capio` (a git submodule). The programs engine
(`capio.exe`, a program of its own beside `Roda.exe` since 23 Dec 2026; desktop build only). Spoke-Capio adapts code from UniGetUI (MIT) and ships Devolutions.Pinget.Core
and Devolutions.Psign.Core (both MIT), which land beside Roda.exe. Their notices are in
`Spokes/Spoke-Capio/THIRD-PARTY-NOTICES.md` (distributed beside Roda.exe as `THIRD-PARTY-NOTICES-Capio.md`).

## Spoke-Vigil (Apache 2.0) and the libraries it brings

Source: https://github.com/Erlbon/Spoke-Vigil, in `Spokes/Spoke-Vigil` (a git submodule). The checks behind "Check this
PC" (`Spoke.Vigil.Core`, 13 Dec 2026; desktop build only). It ships Eric Zimmerman's Registry (MIT) and, through it,
Serilog (Apache 2.0) and System.Text.Encoding.CodePages (MIT), which land beside `Roda.exe`. Its notices are in
`Spokes/Spoke-Vigil/THIRD-PARTY-NOTICES.md` (distributed beside Roda.exe as `THIRD-PARTY-NOTICES-Vigil.md`).

## Spoke-Otium (Apache 2.0)

Source: https://github.com/Erlbon/Spoke-Otium, in `Spokes/Spoke-Otium` (a git submodule). The console games in the Games
room (`otium.exe`, a program of its own beside `Roda.exe` since 22 Dec 2026; desktop build only). Its game names come from libretro-database (CC BY-SA 4.0); its
notices are in `Spokes/Spoke-Otium/THIRD-PARTY-NOTICES.md`.

ares (https://github.com/ares-emulator/ares, ISC), which starts the games, is not part of Roda: the Spokes page fetches it
from ares's own releases when the person says yes, and Roda starts it as a program of its own.

ScummVM (https://www.scummvm.org, GPL-3.0), which starts the ScummVM games, is not part of Roda either: the Spokes page
fetches it from downloads.scummvm.org when the person says yes, checks it against the checksum published beside it, and
Roda starts it as a program of its own.

The web games on the LittleJS and Puzzles tabs are not part of Roda either: the Spokes page fetches them from
https://github.com/Erlbon/Roda-Games when the person says yes. They are LittleJS Arcade by Frank Force (MIT) and Simon
Tatham's Portable Puzzle Collection (MIT); each package carries its licences and credits.

## Spoke-Aedilis (Apache 2.0)

Source: https://github.com/Erlbon/Spoke-Aedilis, in `Spokes/Spoke-Aedilis` (a git submodule). The administration tools:
the Services and Events pages behind the Services and Event Viewer lines of the power tools menu (`aedilis.exe`, a
program of its own beside `Roda.exe` since 24 Dec 2026; desktop build only). It brings System.Management and
System.Diagnostics.EventLog (both MIT, Microsoft) and the typeface Jost (SIL Open Font License 1.1); its notices are in
`Spokes/Spoke-Aedilis/THIRD-PARTY-NOTICES.md`.

## SDL3 (zlib)

Source: https://github.com/libsdl-org/SDL, release 3.4.22. `SDL3.dll` comes with Roda beside `Roda.exe`, unchanged from
SDL's own Windows x64 release (3331A), and reads the pads for the Games room (3330A). Its licence is beside it as
`LICENSE-SDL3.txt`. The zlib licence: "This software is provided 'as-is', without any express or implied warranty. In
no event will the authors be held liable for any damages arising from the use of this software. Permission is granted
to anyone to use this software for any purpose, including commercial applications, and to alter it and redistribute
it freely, subject to the following restrictions: 1. The origin of this software must not be misrepresented; you must
not claim that you wrote the original software. If you use this software in a product, an acknowledgment in the
product documentation would be appreciated but is not required. 2. Altered source versions must be plainly marked as
such, and must not be misrepresented as being the original software. 3. This notice may not be removed or altered from
any source distribution." Copyright (C) 1997-2026 Sam Lantinga.

## NVorbis (MIT)

Source: https://github.com/NVorbis/NVorbis, release 0.10.5, unchanged. `NVorbis.dll` comes with Spoke-Otium and decodes the
Ogg music of ScummVM games for the Games room (4224A).

```
MIT License

Copyright (c) 2020 Andrew Ward

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Microsoft.Web.WebView2 (Microsoft WebView2 SDK License)

Source: https://www.nuget.org/packages/Microsoft.Web.WebView2. Used by `src/Roda.FeatureDesktops` for Web page feature
desktops. Distributed under the Microsoft WebView2 SDK license terms.

## Markdig (BSD-2-Clause)

Source: https://github.com/xoofx/markdig. Used by `src/Roda.FeatureDesktops` (`AnswerPage.cs`) to draw the formatted
answers in the AI rooms.

```
Copyright (c) 2016-2026, Alexandre Mutel
All rights reserved.

Redistribution and use in source and binary forms, with or without modification
, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## wireless-regdb (ISC)

Source: the Linux wireless regulatory database, https://git.kernel.org/pub/scm/linux/kernel/git/wens/wireless-regdb.git,
`db.txt` as of commit `412d41068c46` (24 Nov 2026), read through its mirror https://github.com/sailfishos-mirror/wireless-regdb.
Data, not code: which countries share the EU/EEA 5 and 6 GHz rules, and the 5 and 6 GHz ranges and radar (DFS) ranges
for that group and the US. In Roda: `src/Roda.MenuBarExtensions/NetworkLogic.cs`, the Wi-Fi scanner's channel
suggestions (13 Dec 2026, 3038B).

```
Copyright (c) 2008, Luis R. Rodriguez <mcgrof@gmail.com>
Copyright (c) 2008, Johannes Berg <johannes@sipsolutions.net>
Copyright (c) 2008, Michael Green <Michael.Green@Atheros.com>

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## SyncClipboard (MIT)

Source: https://github.com/Jeric-X/SyncClipboard, commit `749bf86` (`NativeClipboardAccess`, `ClipboardChangeTokenSource`,
`ClipboardOwnerFilterHelper`, `ImageCache`, `WindowsForegroundWindowWatcher`, and Windows clipboard privacy/owner
inspection patterns; none of SyncClipboard's LGPL native dependencies `SharpHook` or `Magick.NET` are used).
In Roda: `src/Roda.Clipboard/ClipboardSyncPrimitives.cs`, `src/Roda.Clipboard/ClipboardPrivacyFilter.cs`,
`src/Roda.Clipboard/PreviewImageCache.cs`, `src/Roda.MenuBarExtensions/Clipboard/WindowsClipboardInterop.cs`,
`src/Roda.MenuBarExtensions/Clipboard/WindowsClipboardMonitor.cs`, and
`src/Roda.MenuBarExtensions/Clipboard/ForegroundWindowTracker.cs` (13 Dec 2026; desktop build only).

```
MIT License

Copyright (c) 2022 JericX

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```


## RoyalTerminal (MIT) — managed VT & ConPTY slice in Spoke-Struo and Spoke-Quadrum

Source: https://github.com/royalapplications/RoyalTerminal, commit `c6e37fa` (v0.7.1), pure-managed VT and PTY slice
(`RoyalTerminal.Terminal`, `RoyalTerminal.Terminal.Vt.Managed`, `RoyalTerminal.Terminal.Vt.Default`,
`RoyalTerminal.Unicode`, `RoyalTerminal.Sixel`, `RoyalTerminal.Terminal.Pty.Windows`, `RoyalTerminal.Terminal.Pty.Unix`,
`RoyalTerminal.Terminal.Pty.Platform`, and `RoyalTerminal.Terminal.Transport.Pty`; none of RoyalTerminal's native
`libghostty-vt`, Avalonia, SkiaSharp, HarfBuzz, or `SSH.NET` dependencies are used).
In Roda's Spokes: `Spokes/Spoke-Struo/src/Roda.TerminalCore/Upstream` (embedded interactive CLI terminal host, 13 Dec
2026) and `Spoke-Quadrum/src/Roda.TerminalCore/Upstream` (embedded SSH/WSL terminal inside Quadrum's Roda chrome bar,
13 Dec 2026).

This slice also carries upstream MIT-compatible algorithms and data noted in `Upstream/THIRD-PARTY-NOTICES.txt`:
- Ghostty (`https://github.com/ghostty-org/ghostty`, MIT, Copyright (c) 2024 Mitchell Hashimoto, Ghostty contributors)
  and Zig 0.16.0 (`https://github.com/ziglang/zig`, MIT, Copyright (c) Zig contributors) — snapshot storage/hash/CRC32C
  algorithms and X11 color data.
- Avalonia (`https://github.com/AvaloniaUI/Avalonia`, MIT) — Unicode data accessor adaptation in `UnicodeData.cs`.
- Unicode Character Database 18.0.0 (`https://www.unicode.org/license.txt`, Unicode License v3, Copyright © 2026
  Unicode, Inc.) — in `Unicode18Data.Generated.cs`.

```
MIT License

Copyright (c) 2026 Royal Apps

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Devolutions.MsRdpEx (MIT)

Source: https://github.com/Devolutions/MsRdpEx. In Spoke-Quadrum, the remote desktop (RDP) part hosts Windows' own RDP
control through this NuGet package (version 2026.11.12), not copied code
(`Spoke-Quadrum/src/Quadrum/Rdp/RdpSessionHost.cs`). Not affiliated with it.

```
MIT License

Copyright (c) Devolutions Inc.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## MarcusW.VncClient (MIT)

Source: https://github.com/MarcusWichelmann/MarcusW.VncClient. In Spoke-Quadrum, the VNC part uses this NuGet package
(version 1.0.0-alpha4), not copied code (`Spoke-Quadrum/src/Quadrum/Vnc`). Not affiliated with it.

```
MIT License

Copyright (c) Marcus Wichelmann and contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## OpenUU (MIT)

Source: https://github.com/onekb/OpenUU. In Spoke-Quadrum, the native media code (`native/openuu_win_media.cpp` and
`openuu_win_media.h`, built into `quadrum_media.dll`), the host's audio streamer (`HostAudioStreamer.cs`) and
`VideoDisplayRenderer` are adapted from it.

```
MIT License

Copyright (c) 2026 onekb

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## RDPilot (MIT)

Source: https://github.com/ErnieBernie10/RDPilot. In Spoke-Quadrum, the keyboard hook that sends Windows keys to the
remote computer in full screen follows the pattern of `RDPilot.Client/Services/WindowsKeyboardGrab.cs`
(`Spoke-Quadrum/src/Quadrum/Win32/FullscreenKeyboardHook.cs`).

```
MIT License

Copyright (c) 2026 RDPilot contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## PowerPlanHub (MIT)

Source: https://github.com/neonekki/PowerPlanHub. The plan editor's way of reading and writing every setting of a
Windows power plan through powrprof.dll, and of finding which settings exist (the registry's PowerSettings tree for the
list, powrprof for names, ranges and values), follows its `Services/PowerApi.cs` (`src/Roda.Common/PowerSettings.cs`,
18 Dec 2026). Not affiliated with it.

```
MIT License

Copyright (c) 2026 neonekki

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Tabler Icons (MIT)

Source: https://github.com/tabler/tabler-icons, version 3.59.0 (the outline set). The yin-yang drawing (ring, S-curve and two
dots) is used as it is for the light/dark button, in `src/Roda.Common/Icons/Thin.xaml`, `Icon.LightDark` and
`Icon.LightDarkBar` (16 Dec 2026).

```
MIT License

Copyright (c) 2020-2026 Paweł Kuna

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
## Bulk Crap Uninstaller (Apache 2.0)

Source: https://github.com/BCUninstaller/Bulk-Crap-Uninstaller, version 6.3, the folder `source/UninstallTools/Junk`. Copyright 2017
Marcin Szeniak. In Roda: `src/Roda.AppGrabber/LeftoverSearch.cs` (25 Dec 2026, 4278A) uses its list of the registry values that hold a
program's folder, with a few names added, and looks one step down in a maker's folder as it does. The rest is Roda's own. Its licence is
the Apache License 2.0, the same text as Roda's own `LICENSE`. Its NOTICE file says that it is a free open-source project hosted on
GitHub, with Marcin Szeniak as project manager and lead developer, at https://github.com/Klocman/Bulk-Crap-Uninstaller. Nothing of its
folder ObjectListView (GPL 3.0) is used.

## Emojibase (MIT)

Source: https://github.com/milesj/emojibase, `packages/data/nb/compact.raw.json` and `packages/data/en/compact.raw.json`
as of commit 8527c935c8a4aaa87e6c2baaed0b34a2835e2822 (16 Oct 2026). The emoji's names and search words in Norwegian and
in English, for Roda's emoji panel since 24 Dec 2026 (4270A): in `src/Roda.Common/Emoji`, built into Roda.Common.dll in
the desktop build. The files are not changed.

```
MIT License

Copyright (c) 2017-2019 Miles Johnson

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
## ThreeFingerDragOnWindows and WinRust (MIT)

Sources: https://github.com/ClementGre/ThreeFingerDragOnWindows, the folder `touchpad`, and https://github.com/HuhDept/WinRust,
`plugins/topbar/src` (`swipes.rs`, `gesture.rs`, `ptp.rs` and the folder `touchpad`; the project may be used under the MIT licence or
the Apache License 2.0, and Roda uses it under the MIT licence). In Roda since 27 Dec 2026 (4279A), written anew in C#: how a
touchpad's fingers are read through Windows' raw input (`src/Roda/Services/TouchpadReader.cs`, `src/Roda.Common/TouchpadSwipes.cs`),
and how Windows' own swipes are set aside and put back (`src/Roda.Common/WindowsSwipes.cs`, `src/Roda/Services/TouchpadSwipeService.cs`).

```
MIT License

Copyright (c) 2022 Clément Grennerat
Copyright (c) 2026 Lemxy

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Wood textures for Wood Light and Wood Dark (CC0 1.0)

The wood grain in `Resources/woodLight*.jpg` and `Resources/woodDark*.jpg` is made from two photographed veneers released under CC0 1.0 (public domain dedication), rotated, colour-graded and overlaid by Roda: "Okoume Veneer" and "Sapele Veneer" from Poly Haven (polyhaven.com), 1K diffuse maps. No attribution is required; it is given here as a courtesy.
