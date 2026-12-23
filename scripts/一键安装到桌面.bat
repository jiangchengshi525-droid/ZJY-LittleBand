@echo off
rem LittleBand v6.32
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
if not defined LOCALAPPDATA (
 echo [错误] 无法确定本地应用目录。
 pause
 exit /b 1
)
set "DST=%LOCALAPPDATA%\LittleBand6"
set "problem=缺少 LittleBand6.exe，请完整解压后再安装。"
if not exist "%~dp0LittleBand6.exe" goto failed
if exist "%~dp0LittleBand6.exe\" goto failed
set "problem=缺少 使用说明.txt，请完整解压后再安装。"
if not exist "%~dp0使用说明.txt" goto failed
if exist "%~dp0使用说明.txt\" goto failed
set "problem=缺少 卸载小小乐队.bat，请完整解压后再安装。"
if not exist "%~dp0卸载小小乐队.bat" goto failed
if exist "%~dp0卸载小小乐队.bat\" goto failed
set "problem=无法关闭安装目录中的旧程序，请从托盘退出后重试。"
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; foreach($p in (Get-Process -Name LittleBand6 -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq (Join-Path $env:DST 'LittleBand6.exe') })){ if($p.HasExited){continue}; [void]$p.CloseMainWindow(); if(!$p.WaitForExit(3000) -and !$p.HasExited){ Stop-Process -InputObject $p -Force; if(!$p.WaitForExit(3000)){throw 'Process still running'} } }"
if errorlevel 1 goto failed
if exist "%DST%\" goto ready
set "problem=创建安装目录失败。"
mkdir "%DST%"
if errorlevel 1 goto failed
:ready
set "problem=目标位置存在同名文件夹，无法复制 LittleBand6.exe。"
if exist "%DST%\LittleBand6.exe\" goto failed
set "problem=复制 LittleBand6.exe 失败，请检查磁盘空间和写入权限。"
copy /y "%~dp0LittleBand6.exe" "%DST%\LittleBand6.exe" >nul
if errorlevel 1 goto failed
set "problem=目标位置存在同名文件夹，无法复制 使用说明.txt。"
if exist "%DST%\使用说明.txt\" goto failed
set "problem=复制 使用说明.txt 失败，请检查磁盘空间和写入权限。"
copy /y "%~dp0使用说明.txt" "%DST%\使用说明.txt" >nul
if errorlevel 1 goto failed
set "problem=目标位置存在同名文件夹，无法复制 卸载小小乐队.bat。"
if exist "%DST%\卸载小小乐队.bat\" goto failed
set "problem=复制 卸载小小乐队.bat 失败，请检查磁盘空间和写入权限。"
copy /y "%~dp0卸载小小乐队.bat" "%DST%\卸载小小乐队.bat" >nul
if errorlevel 1 goto failed
set "problem=创建桌面和开始菜单快捷方式失败。"
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; $ws=New-Object -ComObject WScript.Shell; $exe=Join-Path $env:DST 'LittleBand6.exe'; foreach($folder in @('Desktop','Programs')){ $file=Join-Path ([Environment]::GetFolderPath($folder)) '小小乐队.lnk'; $s=$ws.CreateShortcut($file); $s.TargetPath=$exe; $s.WorkingDirectory=$env:DST; $s.Arguments=''; $s.IconLocation=$exe+',0'; $s.Save(); if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw 'Shortcut missing'} }"
if errorlevel 1 goto failed
set "problem=读取开机自启选项失败。"
choice /c YN /m "是否添加开机自启快捷方式？Y 添加，N 跳过"
if errorlevel 3 goto failed
if errorlevel 2 goto launch
if not errorlevel 1 goto failed
set "problem=创建开机自启快捷方式失败。"
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; $ws=New-Object -ComObject WScript.Shell; $exe=Join-Path $env:DST 'LittleBand6.exe'; foreach($folder in @('Startup')){ $file=Join-Path ([Environment]::GetFolderPath($folder)) '小小乐队.lnk'; $s=$ws.CreateShortcut($file); $s.TargetPath=$exe; $s.WorkingDirectory=$env:DST; $s.Arguments=''; $s.IconLocation=$exe+',0'; $s.Save(); if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw 'Shortcut missing'} }"
if errorlevel 1 goto failed
:launch
set "problem=启动失败，请检查安装目录。"
start "" "%DST%\LittleBand6.exe"
if errorlevel 1 goto failed
echo 安装完成，已发送启动请求。
exit /b 0
:failed
echo [错误] %problem%
pause
exit /b 1

