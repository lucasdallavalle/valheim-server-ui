using System;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
class Check {
 static void Main(string[] paths){
  var a=Assembly.LoadFrom(paths[0]);
  var t=a.GetType("ValheimUI.Agent.FishRain",true);
  var rain=Activator.CreateInstance(t,true);
  var test=Assembly.LoadFrom(paths[1]);
  var mod=test.GetType("MundoFish");
  const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
  const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
  var n=t.GetField("Count",fields);
  var f=t.GetField("Forge",fields);
  mod.GetField("countField",flags).SetValue(null,n);
  mod.GetField("forgeField",flags).SetValue(null,f);
  var log=mod.GetField("log",flags);log.SetValue(null,Activator.CreateInstance(log.FieldType));
  var all=new HashSet<string>();
  var rnd=new Random(42);
  int total=0;
  for(int i=1;i<=200;i++){
   n.SetValue(rain,i);f.SetValue(rain,false);
   object[] args={rain,null};
   mod.GetMethod("LimitRain",flags).Invoke(null,args);
   var items=(Array)t.GetMethod("Draw",fields).Invoke(rain,new object[]{rnd});
   if(items.Length!=(i+9)/10 || items.Length>20)throw new Exception("count");
   foreach(var item in items){
    all.Add((string)item.GetType().GetField("Prefab",fields).GetValue(item));total++;
   }
   mod.GetMethod("RestorePlan",flags).Invoke(null,args);
   if((int)n.GetValue(rain)!=i || (bool)f.GetValue(rain))throw new Exception("restore");
  }
  if(!all.SetEquals(new[]{"Fish4_cave","Fish9","Fish12","Fish11","Fish10"}))throw new Exception("species");
  Console.WriteLine("Agent Draw OK, samples="+total+" species="+string.Join(",",all));
 }
}
