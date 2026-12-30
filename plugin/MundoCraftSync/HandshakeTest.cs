using System;
using System.Reflection;
using System.Runtime.Serialization;
using ConditionalConfigSync;
using Sync=ConditionalConfigSync.ConditionalConfigSync;
class Test {
 static void Check(bool required, ModRequirementMode mode,bool expected){
  var sync=(Sync)FormatterServices.GetUninitializedObject(typeof(Sync));
  sync.ModRequirementMode=mode;
  var v=(VersionCheck)FormatterServices.GetUninitializedObject(typeof(VersionCheck));
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  typeof(VersionCheck).GetField("configSync",flags).SetValue(v,sync);
  v.ModRequired=required;
  bool result=(bool)typeof(VersionCheck).GetMethod("ShouldSendClientHandshake",flags).Invoke(v,null);
  System.Console.WriteLine("required={0}, mode={1}, handshake={2}",required,mode,result);
  if(result!=expected)throw new Exception("handshake mismatch");
 }
 static void Main(){Check(false,ModRequirementMode.Fixed,false);Check(false,ModRequirementMode.Conditional,true);Check(true,ModRequirementMode.Fixed,true);}
}
