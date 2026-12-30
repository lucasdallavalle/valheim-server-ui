import hashlib, pathlib, zipfile
P=pathlib.Path
profile=P("MundoFeraDimais-v22.r2z")
with zipfile.ZipFile(P("release")/profile) as z,zipfile.ZipFile(profile,"w",compression=8) as dest:
 for name in z.namelist():
  dest.writestr(name,z.read(name))
note="""MundoFeraDimais v22 - Atualização obrigatória
Feche o jogo. Quem usa o perfil v21 pode mantê-lo. Para uma instalação nova, importe o arquivo MundoFeraDimais-v22.r2z no gerenciador de mods primeiro.
Abra a pasta do perfil que vai usar. Extraia a pasta BepInEx deste ZIP na raiz do perfil e substitua MundoCraftSync.dll. Mantenha uma única cópia.
Confira o caminho BepInEx/plugins/Local-MundoCraftSync/MundoCraftSync.dll
Abra o jogo com mods. Confira no BepInEx/LogOutput.log se aparece Mundo Craft Sync 1.1.0.
Ao conectar, a VPS envia as regras de combate e dos baús. A DLL é obrigatória mesmo se você importou o perfil novo.
"""
path=P('MundoCraftSync-1.1.0-Cliente.zip')
dll='BepInEx/plugins/Local-MundoCraftSync/MundoCraftSync.dll'
with zipfile.ZipFile(path,'w',compression=8) as z:
 z.write('MundoCraftSync.dll',dll)
 z.writestr('LEIA-ME.txt',note.encode('utf-8-sig'))
with zipfile.ZipFile(path) as z: assert z.read(dll)==P("MundoCraftSync.dll").read_bytes()
for p in [path,profile]:
 with zipfile.ZipFile(p) as z: assert z.testzip() is None
 print(p,hashlib.sha256(p.read_bytes()).hexdigest())
