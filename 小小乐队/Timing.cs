using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;
partial class Band{
 static bool measuring;
 static string report;
 List<double> gaps=new List<double>(),costs=new List<double>();
 Stopwatch watch=new Stopwatch();
 double previous,nextHit;
 bool changed, group;
 static string Stats(List<double> values, bool intervals=false){
  values.Sort();int n=values.Count;if(n==0)return "none";
  double sum=0;foreach(double v in values)sum+=v;
  return String.Format("n={0}, p50={1:F2}, p95={2:F2}, max={3:F2} ms, mean={4:F3} ms",n,values[n/2],values[(int)(n*.95)],values[n-1],sum/n) + (intervals ? String.Format(", FPS={0:F6}",1000.0*n/sum) : "");
 }
 void Sample(){
  if(!watch.IsRunning)watch.Start();
  double now=watch.Elapsed.TotalMilliseconds;
  if(previous>0)gaps.Add(now-previous);previous=now;
  if(now>2500&&!changed){
   File.WriteAllText(report,"typing intervals "+Stats(gaps,true)+" work "+Stats(costs)+Environment.NewLine);
   gaps.Clear();costs.Clear();changed=true;Switch(1);
  }else if(now<2400&&now>nextHit){Hit(true);nextHit=now+108;}
  if(!wide)Tick();Relay();
  costs.Add(watch.Elapsed.TotalMilliseconds-now);
  if(now>8100 && !group){File.AppendAllText(report,"relay intervals "+Stats(gaps,true)+" work "+Stats(costs)+Environment.NewLine);
   group=true; SetEnsemble(6,false); gaps.Clear(); costs.Clear(); previous=0;
  } else if(group && now>nextHit) {Hit(true);nextHit=now+108;}
  if(now>12100) {
   File.AppendAllText(report,"ensemble6 intervals "+Stats(gaps,true)+" work "+Stats(costs));
   Close();
  }
 }
}



