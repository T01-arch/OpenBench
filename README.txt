# OpenBench

A bare-bones C# workbench for Windows. 
It has an Eclipse inspired layout.

You must install the .net SDK yourself. And point
it to the main folder, for example "C:\Program Files\dotnet\sdk"

```
+------------------+-------------------------------+-----------+
| Package Explorer |  Program.cs | Class1.cs |     |  Outline  |
|                  |                               |           |
|                  |   editor (line numbers,       |           |
|                  |   Eclipse colours)            |           |
+------------------+-------------------------------+-----------+
| Problems | Console                                            |
+---------------------------------------------------------------+
```

Pure .NET and WinForms. No NuGet packages, 
no third-party controls. 

## What it does (rough draft, v0.10B)

- **Projects** (`.obproj`, plain JSON): New, Open, Recent, drag and drop.
- **C# editor**: syntax colouring, line numbers, auto-indent, Tab = 4 spaces, Ctrl+/ to comment lines,
  Find (Ctrl+F / F3), Go to Line (Ctrl+L), and its own undo/redo.
- **Include list**: references to NuGet packages, DLLs and other projects, plus a *global usings* list
  (Project > References & Usings).
- **Target settings**: target framework (net6.0 up to the newest SDK you have, plus netstandard),
  C# language version, output type (Exe / WinExe / Library), nullable, unsafe, Windows Forms.
- **SDK location**: Window > Preferences, set the SDK folder (default `C:\Program Files\dotnet\sdk`).
  OpenBench lists every SDK it finds there and uses the `dotnet.exe` next to it. You can pin an
  exact SDK per project or globally (written to `global.json`).
- **Build / Run**: Ctrl+B builds, Ctrl+F11 builds and runs (console apps open in their own window).
  Errors and warnings appear under Problems; double-click to jump to the line.
- **Plugins**: Notepad++ style, see below.

Under the hood every build writes a normal SDK-style `<Name>.csproj` next to the `.obproj`, so a
project made in OpenBench also opens in `dotnet` or Visual Studio.

## Compiling OpenBench

You need any .NET SDK **8.0 or newer** (you already have several in `C:\Program Files\dotnet\sdk`).
Open a terminal in `F:\OpenBench`.

Quick run while developing:

```bat
dotnet run --project src\OpenBench\OpenBench.csproj
```

Build everything (Debug):

```bat
dotnet build OpenBench.sln
```

Release build into `F:\OpenBench\publish`, including the sample plugin:

```bat
build.cmd
```

`build.cmd` runs these two commands, if you'd rather type them yourself:

```bat
dotnet publish src\OpenBench\OpenBench.csproj -c Release -r win-x64 --self-contained false -o publish
dotnet build src\Plugins\SamplePlugin\SamplePlugin.csproj -c Release -o publish\plugins\SamplePlugin
```

Then start `publish\OpenBench.exe`.

Options:

- **No .NET runtime on the target PC**: use `--self-contained true` (bigger output, about 150 MB).
- **Newer framework**: add `-p:TargetFramework=net10.0-windows` to the build or publish command, or
  change `<TargetFramework>` in `src\OpenBench\OpenBench.csproj`.
- **Force a specific SDK to build OpenBench itself**: run `dotnet --list-sdks`, then
  `dotnet new globaljson --sdk-version 8.0.xxx` in `F:\OpenBench`.

## Writing a plugin

Plugins install the same way Notepad++ plugins do:

```
OpenBench.exe
plugins\
    MyPlugin\
        MyPlugin.dll        <- folder name and DLL name must match
        (any DLLs MyPlugin needs)
```

Plugin settings go in `%APPDATA%\OpenBench\plugins\Config` (`host.PluginConfigDirectory`).
Each plugin loads in its own context, so plugins can ship their own versions of dependencies.
Restart OpenBench after adding or removing a plugin. Plugins > Plugin Manager shows what loaded and why
something didn't.

Minimal plugin:

1. `dotnet new classlib -n MyPlugin`
2. Reference the API without copying it:

   ```xml
   <ItemGroup>
     <Reference Include="OpenBench.PluginApi">
       <HintPath>F:\OpenBench\publish\OpenBench.PluginApi.dll</HintPath>
       <Private>false</Private>
     </Reference>
   </ItemGroup>
   ```

3. Implement `IOpenBenchPlugin`:

   ```csharp
   using OpenBench.PluginApi;

   public sealed class MyPlugin : IOpenBenchPlugin
   {
       private IOpenBenchHost _host = null!;
       public string Name => "My Plugin";
       public string Version => "1.0";
       public string Author => "Me";
       public string Description => "Says hello.";

       public void Initialize(IOpenBenchHost host) => _host = host;

       public IEnumerable<PluginCommand> GetCommands()
       {
           yield return new PluginCommand("Say hello", () => _host.ShowMessage("Hello!"), "Ctrl+Alt+H");
       }

       public void Shutdown() { }
   }
   ```

4. Copy `MyPlugin.dll` to `plugins\MyPlugin\MyPlugin.dll`.

What a plugin can use (`IOpenBenchHost`): the active document's path, text and selection (read and
replace), open a file, the project's file list, write to the Console, show a message, and events
for document opened/saved/switched and build started/finished. See `src\Plugins\SamplePlugin` for a
working example.

## Folder layout

```
OpenBench.sln
build.cmd
src\
  OpenBench.PluginApi\   the plugin contract (IOpenBenchPlugin, IOpenBenchHost)
  OpenBench\             the IDE
    GlobalUsings.cs      every using for the app, in one place
    Program.cs           entry point + splash screen (SplashForm.cs)
    Assets\              OpenBench.ico (app, window and splash icon)
    MainForm.cs          window, menus, explorer, outline, problems, console
    Editor\              CodeEditor (colouring, gutter, undo) and OutlineParser
    Dialogs\             New Project, Project Properties, Preferences, Plugin Manager
    Models\              BenchProject (.obproj)
    Services\            SDK discovery, csproj generation + dotnet build, plugin loading
  Plugins\SamplePlugin\  example plugin
```

## Known limits of this draft

- The editor is a RichTextBox. Fine for normal source files; colouring is skipped above ~400 KB
  and slows down on very large files. `Editor\CodeEditor.cs` is the one class to replace if you
  want code folding or IntelliSense later.
- The outline is regex based, not a real parser.....
- No debugger. Run starts the program with `dotnet run`argument being parsed.
- Plugins can't be unloaded or reloaded without restarting. <-- sorry but its version 0.10 so whatever


Bite me its free. 
Kind regards Ed, 
Also just made for anyone who hates paying subscriptions...

