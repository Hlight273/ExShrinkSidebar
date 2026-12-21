![ExShrinkSidebar](docs/images/banner-en.png)

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong>
</p>

<p align="center">
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-0078D4">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-512BD4">
  <a href="https://github.com/Hlight273/ExShrinkSidebar/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/Hlight273/ExShrinkSidebar?label=Release"></a>
  <a href="docs/AIContextAndCodingWorkflow.md"><img alt="AI-Assisted" src="https://img.shields.io/badge/AI--Assisted-526375"></a>
</p>

Move the pointer to the edge of your screen to open **ExShrinkSidebar**. Launch an app, open a folder, or do both with one click. Move away and the sidebar slides out of sight.

<p align="center">
  <a href="https://github.com/Hlight273/ExShrinkSidebar/releases/latest">Download</a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="https://github.com/Hlight273/ExShrinkSidebar/issues">Report an issue</a>
</p>

## Preview

<p align="center">
  <img width="596" src="docs/images/sidebar-en.png" alt="Horizontal sidebar">
</p>

| Action editor · Dark | Light theme · Chinese UI |
| :---: | :---: |
| ![Combined action](docs/images/editor-en.png) | ![Light theme](docs/images/appearance.png) |

The examples use app screenshots with edited labels and status indicators.

## Features

- **Dock on any edge.** Drag either handle to a screen edge. Right-click a handle to switch displays or center the sidebar.
- **Combine actions.** Open your project folder and launch your editor with one click. Steps start in order without waiting for the previous app to exit.
- **Switch profiles.** Keep separate shortcuts for work and personal use. Switch profiles from the system tray, reorder actions at the same level, or copy them between profiles.
- **Choose your appearance and language.** Use the editor title bar to switch between light and dark themes or between English and Simplified Chinese.

## Download and install

On Windows x64, download either ZIP, extract it, and run `ExShrinkSidebar.exe`.

| Edition | Download | Requirements |
| --- | --- | --- |
| **Full (recommended)** | [ExShrinkSidebar-Windows.zip](https://github.com/Hlight273/ExShrinkSidebar/releases/latest/download/ExShrinkSidebar-Windows.zip) | Includes the runtime. |
| Lite | [ExShrinkSidebar-Windows-Lite.zip](https://github.com/Hlight273/ExShrinkSidebar/releases/latest/download/ExShrinkSidebar-Windows-Lite.zip) | Requires [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0) |

Both editions share the same settings.

## Quick start

Open **Edit Script** on the sidebar and click **Add action**. Choose a type from the dropdown and give the shortcut a name.

- **Open Folder** opens a directory in File Explorer. Click the sliders on the right and enter a path such as `D:\Photos` in **Folder Path**.
- **Execute** opens an app or file. To launch Calculator, enter `calc.exe` in **Execution Target**. Leave **Arguments** blank.
- **Notepad** launches Windows Notepad without opening a file. To open a specific file, choose **Execute** instead. Set **Execution Target** to `notepad.exe` and **Arguments** to the file path, for example `"D:\notes.txt"`.
- **Combined Action** runs several actions from one shortcut. To open two folders together, click the **+** on the group row twice. Set both steps to **Open Folder** and choose a different folder for each. Drag the steps to change their order.

Click **Confirm** after editing parameters, then **Save** in the main editor. Only the group appears on the sidebar, not its individual steps.

[Docking, profiles, and known limitations (Chinese)](docs/UsageAndRelease.md)

## Development

<details>
<summary>Build from source on Windows</summary>

Install the .NET 8 SDK, the Windows SDK, and the .NET desktop development workload for Visual Studio or Build Tools. Open Visual Studio Developer PowerShell at the repository root:

```powershell
msbuild ExShrinkSidebar.sln /restore /p:Configuration=Debug
```

The project uses COM references. Use the full MSBuild instead of `dotnet build` or `dotnet run`. Launch the newly built executable under `artifacts/bin/`.

[Build outputs](docs/UsageAndRelease.md#工程目录) · [Packaging and releases](docs/UsageAndRelease.md#打包与发布) · [Debug UI checks](docs/DebugUiAcceptance.md) (Chinese)

</details>

This project uses AI assistance in its [development workflow](docs/AIContextAndCodingWorkflow.md).

## Documentation (Chinese)

[Changelog](docs/CHANGELOG.md) · [Architecture](docs/FrameworkArchitecture.md) · [Project conventions](docs/ARCHITECTURE.md) · [Specifications](openspec/README.md) · [Contributor guidelines](AGENTS.md)
