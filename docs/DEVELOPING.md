# Roda for developers

Back to the [README](../README.md).

Roda is written in C# (.NET 10, WPF) on top of [ManagedShell](https://github.com/cairoshell/ManagedShell). The program is
`Roda.exe`.

## Build Roda

You need Windows, Git and the .NET 10 SDK or later.

1. Get the code and its submodules (the Spokes and `openlogi-net`):

   ```powershell
   git clone --recurse-submodules https://github.com/Erlbon/Roda.git
   ```

2. Go to the `src` folder:

   ```powershell
   cd Roda\src
   ```

3. Build:

   ```powershell
   dotnet publish "Roda\Roda.csproj" -c Release -f net10.0-windows -r win-x64 --self-contained -o publish-x64
   ```

4. Run `publish-x64\Roda.exe`.

To run the tests, use this command in the `src` folder:

```powershell
dotnet test Roda.sln -c Release -p:Platform=x64
```

You can work on the PC while the tests run: you see no window of theirs, and they do not take the keyboard. Keep it so
in a new test:

- A window becomes active when something in it gets the focus, even if the window is not shown. Windows can then put it
  in front. Make the window as `KeyWindow` in `Roda.Settings.Tests\IconFrameTests.cs` does.
- `HwndSource` makes a visible window, unless you give it `WindowStyle = 0`.

`Installer\Roda_x64.nsi` makes the installer, with NSIS. `.github/workflows/build.yml` has the full release build.

At every release, go through [the open code map](open-code-map.md) for the parts the release changed: their lines, the
numbers in its table, and the date at its top.

## RodaPE

RodaPE is the Roda build that runs as the desktop of [Ianitor](https://github.com/Erlbon/Ianitor), a Windows PE rescue
stick. It keeps its settings on the stick, and it leaves out what a rescue system does not need.

Ianitor builds it when it needs a newer one; Roda's own builds and releases leave it out. To build it, add
`-p:RodaPE=true` to the build command.

Notes: [the window bar](rodape-taskbar.md) and [the keyboard](rodape-keyboard.md).

## Where Roda keeps its files

- An installed Roda keeps everything in the Roda folder (`C:\Roda` by default). Roda itself is in `System`. Each account's
  settings are in `Home\<account>`.
- A Roda that runs from another place, such as a test build, uses `%LOCALAPPDATA%\Roda` and `%APPDATA%\Roda`. This stops
  when an installed Roda has moved those files.
- RodaPE keeps those two places on the stick.
- If the new files are missing, Roda reads Cairo's old ones once: `%LOCALAPPDATA%\Cairo Desktop`, `CairoAppConfig.xml` and
  `CairoStacksConfig.xml`.

## Where the code comes from

Roda is a fork of the [Cairo Desktop Environment](https://github.com/cairoshell/cairoshell) v0.4.434. Cairo's own README is
in [cairo-readme.md](cairo-readme.md).

- A file from Cairo that Roda changed says so in a comment, such as "RodaPE change" or "Roda change".
- A new file says so in its header, such as "RodaPE addition" or "Roda addition".

## Plans and decisions

[ROADMAP.md](ROADMAP.md) has the plans, and [design.md](design.md) has the design rules. Both are working notes.
