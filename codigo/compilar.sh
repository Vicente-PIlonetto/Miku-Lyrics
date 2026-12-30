# builds MikuLyrics.exe with the compiler from the .NET SDK, against the .NET Framework that ships with Windows
cd "$(dirname "$0")"; F=C:/Windows/Microsoft.NET/Framework64/v4.0.30319; M=C:/Windows/System32/WinMetadata; CSC=$(ls -d "/c/Program Files/dotnet/sdk/"*/Roslyn/bincore/csc.dll | tail -1)
dotnet "$(cygpath -w "$CSC")" -nologo -noconfig -nostdlib+ -target:winexe -platform:x64 -optimize+ -utf8output -nowarn:1701,1702 -out:../MikuLyrics.exe -win32manifest:app.manifest -win32icon:$([ -f icone.ico ] && echo icone.ico || echo miku.ico) \
 -r:$F/mscorlib.dll -r:$F/System.dll -r:$F/System.Core.dll -r:$F/System.Drawing.dll -r:$F/System.Windows.Forms.dll -r:$F/System.Web.Extensions.dll -r:$F/System.Runtime.dll -r:$F/System.Runtime.InteropServices.WindowsRuntime.dll -r:$F/System.Threading.Tasks.dll \
 -r:$M/Windows.Foundation.winmd -r:$M/Windows.Media.winmd -r:$M/Windows.Storage.winmd -r:webview2/Microsoft.Web.WebView2.Core.dll -r:webview2/Microsoft.Web.WebView2.WinForms.dll App.cs Som.cs Musica.cs \
 && cp webview2/*.dll MikuLyrics.exe.config ../ && echo compilado
