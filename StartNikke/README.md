# StartNikke

One program that starts the EpinelPS server, waits until it answers, then opens EpinelPSLauncher. Windows only.

Put `StartNikke.exe` in the folder that holds the `EpinelPS` and `EpinelPSLauncher` folders. It asks for administrator rights once and passes them on to both programs. The server is started with `--headless`, which skips its own update question. If another program uses port 443 or 80, it says which one.

Build, from this folder:

    C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /platform:x64 /optimize /win32manifest:app.manifest /r:System.Windows.Forms.dll /r:System.Drawing.dll StartNikke.cs
