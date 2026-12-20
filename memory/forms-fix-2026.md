---
name: vs2026-forms-fix
description: Fixed WinForms project to load correctly in Visual Studio 2026
metadata:
  type: feedback
---

## VS 2026 Forms Loading Fix (2026-12-19)

**Problem**: The original csproj was using old Visual Studio 2013-era format (ToolsVersion="12.0") with non-portable paths and configuration, causing the Windows Forms designer to fail in VS 2026.

**Solution**: Converted to modern SDK-style project format while maintaining .NET Framework 4.8.1 compatibility.

### Changes Made

1. **Converted to Microsoft.NET.Sdk.WindowsDesktop**
   - Replaced old ToolsVersion="12.0" format
   - Removed non-portable SharpDevelop paths
   - Set `UseWindowsForms=true` for WinForms support

2. **Fixed Resource Handling**
   - Set `EnableDefaultEmbeddedResourceItems=false` (SDK auto-discovers .resx files)
   - Set `GenerateResourceUsePreserializedResources=true` (for binary resources in .resx)
   - Added `System.Resources.Extensions` NuGet reference for binary resource support

3. **Fixed Assembly Info**
   - Set `GenerateAssemblyInfo=false` (use existing AssemblyInfo.cs instead of auto-generation to avoid duplicate attributes)

4. **Simplified Configurations**
   - Removed x86/x64/AnyCPU confusion → uses AnyCPU only
   - Cleaned up platform-specific output paths
   - Kept Debug/Release configurations

5. **File Copying**
   - Include files now copy to output directory via SDK globbing pattern
   - PostBuildEvent still runs as backup for compatibility

6. **.gitignore Added**
   - Excludes .vs/ folder (repo noise from VS metadata)
   - Excludes build artifacts

### How to Apply

For future .NET migrations or new projects:
- Use SDK-style csproj format: `<Project Sdk="Microsoft.NET.Sdk.WindowsDesktop">`
- For WinForms: `<UseWindowsForms>true</UseWindowsForms>`
- Disable default embedded resource generation if explicitly listing .resx files
- Set `GenerateAssemblyInfo=false` when using legacy AssemblyInfo.cs

### Why This Matters

- VS 2026 is built on modern .NET tooling and doesn't understand legacy csproj formats
- The old format was from SharpDevelop (a different IDE) with Windows-specific absolute paths
- SDK-style projects are the modern standard and work with current Visual Studio versions

### Build Status

✅ Project builds successfully: `dotnet build INVedit.csproj`
✅ Output directory contains all necessary files (exe, include/, items.txt)
✅ System.Resources.Extensions included for binary resource support
✅ Forms designer should now load in VS 2026
