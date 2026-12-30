import re,json,sys,pathlib,hashlib
def cfg(root,name):
 return dict(re.findall(r'^([^#\n][^\n]*?) = ([^\n]+)$',(root/name).read_text(),re.M))
root=pathlib.Path(sys.argv[1])
def check(test,msg):
 if not test: raise ValueError(msg)
edits=json.load(open('changes.json'))
arm='MidnightsFX.ValheimArmory.cfg'
a=cfg(root,arm)
for k,(old,new) in edits.items():
 check(k in a and float(a[k])==float(new),(k,a.get(k),new))
if len(sys.argv)>2:
 base=cfg(pathlib.Path(sys.argv[2]),arm)
 check({k for k in a if base.get(k)!=a[k]}==set(edits) and len(a)==len(base),'unexpected changes')
for name,values in {"CarapaceKnife":[100,5],"CarapaceSword":[135,8],"DualCarapaceSword":[130,8],"PincerGreatsword":[165,10],"PincerGreatbow":[105,7],"AntlerSword":[30,6],"DualAntlerSword":[30,6],"VineMace":[48],"DualVineMace":[48],"BonerotSword":[75],"DualBonerotSword":[75],"BonerotAxe":[85],"Bonerotdualaxes":[85],"DragonfrostAxe":[100],"DragonfrostDualaxes":[100],"DragonfrostSpear":[95],"GoblinKingsKnuckles":[92],"GoblinKingGreatsword":[135],"DreadfireSword":[180],"DualDreadfireSword":[180],"DreadfireGreatsword":[210],"DreadfireSpear":[180],"DraugrClaw":[175],"JotunsDualaxes":[135],"Jotunbattleaxe":[145],"CrystalAxe":[95],"Crystaldualaxes":[95],"Silverknives":[68]}.items():
 for j,t in enumerate(values):
  x=sum(float(a.get(name+'-'+d+('_per_level' if j else ''),0)) for d in 'pierce slash blunt spirit fire frost lightning poison'.split())
  check(t==x,(name,t,x))
check(cfg(root,'TastyChickenLegs.DropMoreLoot.cfg')['Lock Configuration']=='On','lock')
check(cfg(root,'aedenthorn.CraftFromContainers.cfg')['ContainerRange']=='50','range')
cs=cfg(root,'local.mundo.craftsync.cfg')
check(all(cs[k]==v for k,v in dict(RequireClients='true',QueenKnifeHealthBonus='0.15',QueenWeaponEitrBonus='0.3',VanillaAdrenaline='true').items()),'sync')
check('+ dev.crystal.properportals.Portal' in (root/'shudnal.ConditionalConfigSync/ConditionalConfigSync.SyncPolicy.cfg').read_text().splitlines(),'portals')
print('OK',len(edits),'edits',sum(k.endswith('-primary_attack_adrenaline') for k in edits),'attack rules, 28 damage checks, sync checks')
