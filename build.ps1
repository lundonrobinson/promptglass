# Builds, tests and zips PromptGlass with the compiler that ships in Windows. No SDK or packages needed.
param([string]$Out = "$PSScriptRoot\dist")
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force $Out | Out-Null

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Hlsl {
  [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IBlob { [PreserveSig] IntPtr Ptr(); [PreserveSig] IntPtr Size(); }
  [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
  static extern int D3DCompile(byte[] src, IntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint f1, uint f2, out IBlob code, out IBlob errors);
  static byte[] Bytes(IBlob b) { var a = new byte[(int)b.Size()]; Marshal.Copy(b.Ptr(), a, 0, a.Length); return a; }
  public static byte[] Compile(byte[] src) {
    IBlob code, err;
    int hr = D3DCompile(src, (IntPtr)src.Length, "glass.hlsl", IntPtr.Zero, IntPtr.Zero, "main", "ps_3_0", 1u << 15, 0, out code, out err);
    if (hr != 0) throw new Exception(err == null ? "D3DCompile 0x" + hr.ToString("X") : System.Text.Encoding.ASCII.GetString(Bytes(err)));
    return Bytes(code);
  }
}
'@
[IO.File]::WriteAllBytes("$Out\glass.ps", [Hlsl]::Compile([IO.File]::ReadAllBytes("$PSScriptRoot\src\glass.hlsl")))

$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll' | ForEach-Object { "/r:$fw\$_" }
$common = @('/nologo','/optimize+','/platform:x64','/warnaserror+',"/win32manifest:$PSScriptRoot\src\app.manifest","/resource:$Out\glass.ps,glass.ps","/resource:$PSScriptRoot\src\widget.xaml,widget.xaml","/resource:$PSScriptRoot\src\improve.md,improve.md") + $refs + (Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object FullName)
& "$fw\csc.exe" /target:winexe "/win32icon:$PSScriptRoot\src\app.ico" "/out:$Out\PromptGlass.exe" @common
if ($LASTEXITCODE) { throw 'compile failed' }
& "$fw\csc.exe" /target:exe /main:Tests "/out:$Out\tests.exe" @common (Get-ChildItem "$PSScriptRoot\tests\*.cs" | ForEach-Object FullName)
if ($LASTEXITCODE) { throw 'test compile failed' }
& "$Out\tests.exe"
if ($LASTEXITCODE) { throw 'tests failed' }
Compress-Archive -Force "$Out\PromptGlass.exe", "$PSScriptRoot\LICENSE", "$PSScriptRoot\docs\Start here.txt" "$Out\PromptGlass.zip"
