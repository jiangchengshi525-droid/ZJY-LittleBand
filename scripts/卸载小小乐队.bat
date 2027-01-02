@echo off
rem LittleBand v6.38.1
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
if not defined LOCALAPPDATA (
 echo [错误] 无法确定本地应用目录。
 pause
 exit /b 1
)
set "DST=%LOCALAPPDATA%\LittleBand6"
set "problem=无法关闭安装目录中的旧程序，请从托盘退出后重试。"
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; foreach($p in (Get-Process -Name LittleBand6 -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq (Join-Path $env:DST 'LittleBand6.exe') })){ if($p.HasExited){continue}; [void]$p.CloseMainWindow(); if(!$p.WaitForExit(3000) -and !$p.HasExited){ Stop-Process -InputObject $p -Force; if(!$p.WaitForExit(3000)){throw 'Process still running'} } }"
if errorlevel 1 goto failed
set "problem=清理快捷方式或开机自启项失败。"
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; $ws=New-Object -ComObject WScript.Shell; $exe=Join-Path $env:DST 'LittleBand6.exe'; foreach($folder in @('Desktop','Programs','Startup')){ $file=Join-Path ([Environment]::GetFolderPath($folder)) '小小乐队.lnk'; if((Test-Path -LiteralPath $file -PathType Leaf) -and ($ws.CreateShortcut($file).TargetPath -ieq $exe)){Remove-Item -LiteralPath $file -Force} }; $run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; if(Test-Path -LiteralPath $run){$value=(Get-Item -LiteralPath $run).GetValue('LittleBand6'); if($value -ieq $exe -or $value -ieq ([string][char]34+$exe+[char]34)){Remove-ItemProperty -LiteralPath $run -Name LittleBand6}}"
if errorlevel 1 goto failed
set "problem=无法切换到本地应用目录。"
cd /d "%LOCALAPPDATA%"
if errorlevel 1 goto failed
set "problem=清理安装文件失败，请检查文件权限。"
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; foreach($name in @('LittleBand6.exe','使用说明.txt','error.txt')){ $file=Join-Path $env:DST $name; if(Test-Path -LiteralPath $file -PathType Leaf){Remove-Item -LiteralPath $file -Force} }"
if errorlevel 1 goto failed
(
 if exist "%DST%\卸载小小乐队.bat" if not exist "%DST%\卸载小小乐队.bat\" (
  del /f /q "%DST%\卸载小小乐队.bat"
  if exist "%DST%\卸载小小乐队.bat" (
   echo [错误] 无法移除卸载脚本。
   pause
   exit /b 1
  )
 )
 if exist "%DST%\" rmdir "%DST%" 2>nul
 if exist "%DST%\" echo 安装目录仍有其他内容或正在使用，已保留目录及剩余文件。
 echo 卸载完成。
 pause
 exit /b 0
)
:failed
echo [错误] %problem%
pause
exit /b 1

