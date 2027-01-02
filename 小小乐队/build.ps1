param([ValidateSet('LittleBand6.exe','Baseline.exe')][string]$OutputName='LittleBand6.exe')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$files=@(Get-ChildItem -LiteralPath '../音乐桌宠六人组' -File -Filter '*.png' | Sort-Object Name)
if($files.Count -ne 6){throw 'Expected six PNGs'}
$res=for($i=0;$i -lt 6;$i++){"/resource:../音乐桌宠六人组/$($files[$i].Name),pet$i"}
for($i=0;$i -lt 6;$i++){
 foreach($pair in @('盘腿形态,petform','坐栏形态,sitbarform','坐栏形态反,sitbaraltform','盘腿动物,petanimal','坐栏动物,sitbaranimal','坐栏动物反,sitbaraltanimal','盘腿寿星,petbstar','坐栏寿星,sitbarbstar','坐栏寿星反,sitbaraltbstar','盘腿派对,petparty','坐栏派对,sitbarparty','坐栏派对反,sitbaraltparty','盘腿围巾,petcny','坐栏围巾,sitbarcny','坐栏围巾反,sitbaraltcny','盘腿圣诞,petxmas','拎起,lift','坐栏,sitbar','坐栏反,sitbaralt','坐栏圣诞,sitbarxmas','坐栏圣诞反,sitbaraltxmas','打盹,sleep','顶趴,peektop','左趴,peekleft','右趴,peekright')){
  $dir,$tag=$pair.Split(',')
  $path="../$dir/$i.png"
  if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "角色 $i 缺少停靠插画 $path"}
  $res+="/resource:$path,$tag$i"
 }
 $res+="/resource:../站姿/$i.png,stand$i"
 $res+="/resource:../侧走/$i.png,side$i"
 $res+="/resource:../侧走B/$i.png,sideb$i"
 $res+="/resource:../接班/$i.png,walk$i"
 $res+="/resource:../回头/$i.png,look$i"
 $vdir="../过渡视频帧/$i"
 if(!(Test-Path -LiteralPath $vdir -PathType Container)){ throw "角色 $i 缺少过渡视频帧目录 $vdir，请补齐 20 张 PNG。" }
 $vframes=@(Get-ChildItem -LiteralPath $vdir -File -Force -Filter '*.png' | Sort-Object Name)
 $expected=@(0..19 | ForEach-Object { 'frame_{0:D2}.png' -f $_ })
 if (($vframes.Name -join ',') -cne ($expected -join ',')) {
  throw "角色 $i 的 $vdir 必须恰好包含 frame_00.png 至 frame_19.png 的连续 20 张 PNG，请检查缺帧、编号或多余图片。"
 }
 for($k=0;$k -lt $vframes.Count;$k++){
  $tag="vid${i}_"+$k.ToString('00')
  $res+="/resource:$vdir/$($vframes[$k].Name),$tag"
 }
 $wdir="../走路视频帧/$i"
 if(!(Test-Path -LiteralPath $wdir -PathType Container)){ throw "角色 $i 缺少走路视频帧目录 $wdir，请补齐 16 张 PNG。" }
 $wframes=@(Get-ChildItem -LiteralPath $wdir -File -Force -Filter '*.png' | Sort-Object Name)
 $expected=@(0..15 | ForEach-Object { 'frame_{0:D2}.png' -f $_ })
 if (($wframes.Name -join ',') -cne ($expected -join ',')) {
  throw "角色 $i 的 $wdir 必须恰好包含 frame_00.png 至 frame_15.png 的连续 16 张 PNG，请检查缺帧、编号或多余图片。"
 }
 for($k=0;$k -lt $wframes.Count;$k++){
  $res+="/resource:$wdir/$($wframes[$k].Name),wvid${i}_$($k.ToString('00'))"
 }
}
$res+="/resource:../配饰/hat_xmas.png,acc_xmas"
$res+="/resource:../配饰/scarf_cny.png,acc_cny"
$res+="/resource:../配饰/hat_party.png,acc_party"
$res+="/resource:../配饰/crown_bstar.png,acc_bstar"
foreach($prop in 'umbrella','earmuffs','popsicle','coffee','lamp'){
 $res+="/resource:../配饰/prop_$prop.png,prop_$prop"
}
$options=@(
 '/nologo','/langversion:5','/win32icon:band.ico','/target:winexe','/platform:x64','/optimize+','/codepage:65001',"/out:$OutputName",
 "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",
 '/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll'
)
$sources='Band.cs','BandMate.cs','Extras.cs','Stage.cs','Timing.cs','Features.cs','Companion.cs','Tools.cs','Living.cs','Utility.cs'
$rsp=Join-Path ([IO.Path]::GetTempPath()) ("LittleBand-{0}.rsp" -f [guid]::NewGuid())
try {
 $lines=@($options + $res + $sources | ForEach-Object { '"'+$_+'"' })
 [IO.File]::WriteAllLines($rsp,[string[]]$lines,[Text.UTF8Encoding]::new($true))
 & "$fx\csc.exe" "@$rsp"
 if($LASTEXITCODE){throw 'Build failed'}
} finally {
 if(Test-Path -LiteralPath $rsp){Remove-Item -LiteralPath $rsp -Force}
}
