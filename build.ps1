# Tao MayInWiFi.exe bang trinh bien dich C# cua Visual Studio (co san tren may GitHub Actions)
$ErrorActionPreference = 'Stop'
$v = (Get-Content "$PSScriptRoot\VERSION").Trim()
Set-Content "$PSScriptRoot\Version.g.cs" "[assembly: System.Reflection.AssemblyVersion(`"$v.0`")]`n[assembly: System.Reflection.AssemblyTitle(`"May in WiFi - Canon LBP2900`")]"
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& $vs -nologo -noconfig -nostdlib -langversion:7.3 -target:winexe -platform:anycpu -optimize -win32manifest:"$PSScriptRoot\app.manifest" `
  -out:"$PSScriptRoot\MayInWiFi.exe" -r:$fw\mscorlib.dll -r:$fw\System.dll -r:$fw\System.Core.dll -r:$fw\System.Drawing.dll `
  -r:$fw\System.Windows.Forms.dll -r:$fw\System.Web.Extensions.dll -r:$fw\System.Security.dll "$PSScriptRoot\Program.cs" "$PSScriptRoot\Key.cs" "$PSScriptRoot\Updater.cs" "$PSScriptRoot\Version.g.cs"
if ($LASTEXITCODE) { exit $LASTEXITCODE }
