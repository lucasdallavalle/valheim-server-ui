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
  var filter=mod.GetMethod("ApplyProgress",flags);
  for(int stage=0;stage<=2;stage++){
  var all=new HashSet<string>();
  var draw=t.GetMethod("Draw",fields);
  int total=0;
  for(int i=1;i<=200;i++){
   n.SetValue(rain,i);f.SetValue(rain,false);
   var original=(Array)draw.Invoke(rain,new object[]{new Random(i)});
   object[] args={rain,null};
   mod.GetMethod("LimitRain",flags).Invoke(null,args);
   var items=(Array)draw.Invoke(rain,new object[]{new Random(i)});
   filter.Invoke(null,new object[]{items,stage>=1,stage>=2,new Random(513+i)});
   if(items.Length!=Math.Min(i,20))throw new Exception("count");
   if(i<=20){
    for(int j=0;j<i;j++){
     foreach(var field in new[]{"Prefab","Quality"}){
      var prop=items.GetValue(j).GetType().GetField(field,fields);
      string id=(string)items.GetValue(j).GetType().GetField("Prefab",fields).GetValue(items.GetValue(j));
      string old=(string)items.GetValue(j).GetType().GetField("Prefab",fields).GetValue(original.GetValue(j));
      if(stage<1 && id=="Fish11" || stage<2 && id=="Fish10")throw new Exception("Locked species");
      if(field=="Prefab" && (stage<1 && old=="Fish11" || stage<2 && old=="Fish10"))continue;
      if(!Equals(prop.GetValue(items.GetValue(j)),prop.GetValue(original.GetValue(j))))throw new Exception("Changed eligible draw");
     }
    }
   }
   else foreach(var item in items){
    all.Add((string)item.GetType().GetField("Prefab",fields).GetValue(item));total++;
   }
   mod.GetMethod("RestorePlan",flags).Invoke(null,args);
   if((int)n.GetValue(rain)!=i || (bool)f.GetValue(rain))throw new Exception("restore");
  }
  var expected=new HashSet<string>{"Fish4_cave","Fish9","Fish12"};
  if(stage>=1)expected.Add("Fish11");
  if(stage>=2)expected.Add("Fish10");
  if(!all.SetEquals(expected))throw new Exception("species");
  Console.WriteLine("Agent Draw OK, eligible catches preserved, overflow samples="+total+" species="+string.Join(",",all));
 }
 }
}
