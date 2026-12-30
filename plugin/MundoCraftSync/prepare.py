import json, re, pathlib, hashlib
p=pathlib.Path("server/BepInEx/config")
f=p/"MidnightsFX.ValheimArmory.cfg"
data=f.read_text()
edits=json.load(open("changes.json"))
def read(data):
 return dict(re.findall(r"^([^#\n][^\n]*?) = ([^\n]+)$",data,re.M))
for key,(before,after) in edits.items():
 data,n=re.subn("^"+re.escape(key+" = "+before)+"$",key+" = "+after,data,flags=re.M)
 assert n==1,(key,n)
new=read(data)
assert {k for k,v in read(f.read_text()).items() if new.get(k)!=v}==set(edits)
f.write_text(data)
with (p/"local.mundo.craftsync.cfg").open("a") as out:
 out.write("\n[Balance22]\nQueenKnifeHealthBonus = 0.15\nQueenWeaponEitrBonus = 0.3\nVanillaAdrenaline = true\n")
f=p/"TastyChickenLegs.DropMoreLoot.cfg"
assert f.read_text().count("Lock Configuration = Off")==1
f.write_text(f.read_text().replace("Lock Configuration = Off","Lock Configuration = On"))
with (p/"shudnal.ConditionalConfigSync/ConditionalConfigSync.SyncPolicy.cfg").open("a") as out:
 out.write("\n+ dev.crystal.properportals.Portal\n")
print("validated changes",len(edits))
