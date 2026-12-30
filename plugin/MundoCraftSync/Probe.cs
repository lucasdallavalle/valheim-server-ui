using System;
using System.Reflection;
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Bootstrap;
[BepInPlugin("local.qa.sync","Sync QA","1.0.0")]
[BepInDependency("local.mundo.craftsync")]
public sealed class Probe:BaseUnityPlugin {
 const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
 float previous; string lastRule;
 bool scanned;
 void Check(){
 if(scanned||!ObjectDB.instance||!ZNetScene.instance||ObjectDB.instance.m_items.Count<100)return;
 scanned=true;
 var cfg=Chainloader.PluginInfos["MidnightsFX.ValheimArmory"].Instance.Config;
 foreach(var kv in cfg){
 if(kv.Key.Key!="CarapaceKnife-slash" && kv.Key.Key!="QueenHealthRegen" && kv.Key.Key!="CarapaceKnife-primary_attack_adrenaline") continue;
 foreach(var tag in kv.Value.Description.Tags){
 string props="";
 foreach(var p in tag.GetType().GetProperties())if(p.Name.Contains("Admin")||p.Name.Contains("Sync")) props+=p.Name+"="+p.GetValue(tag,null);
 Logger.LogInfo("TAG "+kv.Key.Key+" "+tag+" "+props);
 }
 }
 foreach(var obj in ObjectDB.instance.m_items){
 if(!obj)continue;
 var item=obj.GetComponent<ItemDrop>(); if(!item)continue;
 var w=item.m_itemData.m_shared;
 if(obj.name.ToLower().Contains("queen")||obj.name=="SwordIron"||obj.name=="SpearFlint"||obj.name=="KnifeBlackMetal"||obj.name=="THSwordKrom"){
 Logger.LogInfo("ITEM "+obj.name+" D="+w.m_damages.GetTotalDamage()+" step="+w.m_damagesPerLevel.GetTotalDamage()+" HP="+MundoCraftSync.Bonus(obj.name,true)+" MP="+MundoCraftSync.Bonus(obj.name,false)+" gain="+w.m_attack.m_attackAdrenaline+"/"+w.m_secondaryAttack.m_attackAdrenaline+" block="+w.m_blockAdrenaline+" parry="+w.m_perfectBlockAdrenaline);
 }
 }
 Logger.LogInfo("SCAN DONE");
 }
 void Update(){
 Check();
 var plugin=Chainloader.PluginInfos["local.mundo.craftsync"].Instance;
 var sync=plugin.GetType().GetField("sync",flags).GetValue(plugin);
 var range=(ConfigEntry<float>)plugin.GetType().GetField("range",flags).GetValue(plugin);
 var rule = MundoCraftSync.Gain("SwordIron", Skills.SkillType.Swords,false,false)+"/"+MundoCraftSync.Gain("SwordIron", Skills.SkillType.Swords,false,true)+"/"+MundoCraftSync.Gain("SpearFlint", Skills.SkillType.Spears,false,true);
 if(previous==range.Value && rule==lastRule)return;
 lastRule=rule;
 if(MundoCraftSync.Gain("VASwordQueen", Skills.SkillType.Swords,false,false)!=-1)throw new Exception("Armory override");
 previous=range.Value;
 var t=sync.GetType();
 foreach(bool admin in new bool[]{false,true}){
 var raw=(ZPackage)t.GetMethod("CreateFullSyncPackageUncached",flags).Invoke(sync,new object[]{admin});
 var p=new ZPackage(raw.GetArray());
 p.ReadByte();
 var msg=t.GetMethod("ReadConfigsFromPackage",flags).Invoke(sync,new object[]{p,true,false});
 var values=(IDictionary)msg.GetType().GetField("configValues",flags).GetValue(msg);
 bool valid=false; int rules=0;
 foreach(DictionaryEntry kv in values){
 var e=(ConfigEntryBase)kv.Key.GetType().GetProperty("BaseConfig",flags).GetValue(kv.Key,null);
 if(e.Definition.Section=="VanillaAdrenaline"){
 if(!Object.Equals(e.BoxedValue,kv.Value))throw new Exception("Mismatch "+e.Definition.Key);
 rules++;
 }
 if(e==range && (float)kv.Value==previous)valid=true;
 if(e.Definition.Section=="Hot Keys")throw new Exception("Local key sent");
 }
 if(!valid || values.Count!=39 || rules!=21)throw new Exception("Invalid sync "+values.Count);
 Logger.LogInfo("ROUNDTRIP OK admin="+admin+" range="+previous+" entries="+values.Count+" rule="+rule);
 }
 }
}
