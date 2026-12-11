# Third-party notices

Spoke-Fanum is licensed under the Apache License 2.0 (see `LICENSE`). It adapts code from the projects below. Each
entry keeps the notice of its licence and names where the code is in Spoke-Fanum. The code came to Spoke-Fanum from
Roda (`src/Roda.ScreenGrab`) on 11 Dec 2026.

## Captura (MIT)

Source: https://github.com/MathewSachin/Captura, `src/Captura/Windows/RegionPickerWindow.xaml.cs`.
In Spoke-Fanum: `src/Fanum.Engine/RegionPickerWindow.cs` (the screen grabber's crop picker, written in Roda on 4 Dec 2026).

```
MIT License

Copyright (c) 2020 Mathew Sachin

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
(Text Extractor). In Spoke-Fanum: `src/Fanum.Engine/ScreenSnapshot.cs` (the screen capture, written in Roda on 4 Dec 2026).
Also `src/modules/PowerOCR/PowerOCR/Helpers/OcrExtensions.cs` and `ImageMethods.cs` (Text Extractor's reading with
Windows.Media.Ocr: enlarging small grabs, joining Chinese and Japanese words without spaces). In Spoke-Fanum:
`src/Fanum.Engine/GrabText.cs` and the text extractor's rules in `GrabLogic.cs` (written in Roda on 9 Dec 2026).

```
The MIT License

Copyright (c) Microsoft Corporation. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```
